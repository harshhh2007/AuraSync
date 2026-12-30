using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AuraSync
{
    public class ConstellationEngine : ILyricsRenderer
    {
        private readonly Canvas canvas;

        private readonly List<Ellipse> stars = new();

        private readonly List<Line> connections = new();
        private sealed class Edge
        {
            public Line Visual = null!;
            public Point Start, End;
            public int RevealIndex;
            public double Progress;
        }
        private readonly List<Edge> edges = new();
        private double connectionEnergy;
        private double connectionBeat;
        private const int MaxEdges = 64;

        private readonly List<TextBlock> lyricWords = new();

        private LyricsStyleSettings settings = new();

        private AnimationIntelligenceContext? intelligence;
        public void UpdateIntelligence(AnimationIntelligenceContext context) => intelligence = context;
        private AnalyzedLyricWord? SemanticWord(string line, int index) =>
            intelligence?.Lyrics.Text == line && index >= 0 && index < intelligence.Lyrics.Words.Count
                ? intelligence.Lyrics.Words[index] : null;
        private string currentText = "";
        private string nextText = "";

        private double phase;
        private double motionAge, motionEnergy, motionBass, motionBeat;
        private double motionPosition = -1;
        private double transitionAge;
        private readonly Dictionary<FrameworkElement, Vector> entryOffsets = new();
        private readonly Dictionary<FrameworkElement, TranslateTransform> translations = new();
        private readonly Dictionary<Point, Vector> nodeOffsets = new();
        private readonly Dictionary<TextBlock, Point> wordAnchors = new();
        private readonly Dictionary<Ellipse, Point> starAnchors = new();
        private readonly Dictionary<FrameworkElement, Point> oldPositions = new();
        private sealed class CelestialNode
        {
            public Canvas Visual = null!;
            public Ellipse Anchor = null!;
            public ScaleTransform Scale = new(1, 1);
            public int WordIndex;
            public double Reveal;
        }
        private readonly List<CelestialNode> celestialNodes = new();
        private const int MaxCelestialNodes = 6;
        private readonly List<TextBlock> retainedWords = new();
        private readonly List<Ellipse> retainedStars = new();
        private readonly Dictionary<TextBlock, Ellipse> wordStars = new();
        private int lastLineIndex = -1;
        private double lastPosition = -1;
        private bool disposed;
        private bool timingOwnsReveal;
        private int lastHighlighted = -1;
        private string trackTitle = "", trackArtist = "";
        private Brush? accentBrush, textBrush;
        private const int MaxRetainedWords = 3;

        public LyricsStyle Style =>
            LyricsStyle.Constellation;

        public ConstellationEngine(Canvas canvas)
        {
            this.canvas = canvas;
            canvas.SizeChanged += OnSizeChanged;
        }

        public void UpdateSettings(
            LyricsStyleSettings settings)
        {
            if (disposed) return;
            this.settings = settings;
            accentBrush = FrozenBrush(settings.AccentColor);
            textBrush = FrozenBrush(settings.TextColor);
            lastHighlighted = -1;

            canvas.Opacity =
                Math.Clamp(settings.Opacity, 0, 1);

            if (!string.IsNullOrWhiteSpace(currentText))
            {
                Render(currentText, nextText, false);
            }
        }

        public void Render(
            string currentLyric,
            string nextLyric,
            bool animate = true)
        {
            if (disposed) return;
            if (string.IsNullOrWhiteSpace(currentLyric)) { Clear(); return; }
            if (animate && currentText == currentLyric && nextText == nextLyric && lyricWords.Count > 0) return;
            timingOwnsReveal = false;
            lastHighlighted = -1;
            bool retain = animate && settings.EnableAnimations && currentText != currentLyric;
            var candidates = new List<TextBlock>();
            if (retain)
            {
                foreach (var word in lyricWords)
                    if (word.Opacity >= 0.5) candidates.Add(word);
                candidates.Sort((a, b) => b.Text.Length.CompareTo(a.Text.Length));
            }
            oldPositions.Clear();
            foreach (var word in candidates)
            {
                oldPositions[word] = DisplayPosition(word);
                if (wordStars.TryGetValue(word, out var oldStar))
                    oldPositions[oldStar] = DisplayPosition(oldStar);
            }
            entryOffsets.Clear(); translations.Clear(); wordAnchors.Clear(); starAnchors.Clear(); nodeOffsets.Clear();
            transitionAge = 0;
            retainedWords.Clear();
            retainedStars.Clear();
            foreach (var word in candidates)
            {
                if (retainedWords.Count >= MaxRetainedWords) break;
                word.BeginAnimation(UIElement.OpacityProperty, null);
                word.Opacity = 0.42;
                word.FontSize = Math.Max(8, word.FontSize * 0.65);
                word.Effect = null;
                retainedWords.Add(word);
                if (wordStars.TryGetValue(word, out var star))
                {
                    star.Opacity = 0.42;
                    retainedStars.Add(star);
                }
            }
            wordStars.Clear();
            currentText = currentLyric;
            nextText = nextLyric;

            StopWordAnimations();
            celestialNodes.Clear();
            canvas.Children.Clear();

            stars.Clear();
            connections.Clear();
            edges.Clear();
            lyricWords.Clear();

            if (string.IsNullOrWhiteSpace(currentLyric))
                return;

            double width = canvas.ActualWidth;
            double height = canvas.ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            string[] words = currentLyric.Split(
                new[] { ' ', '\t', '\r', '\n' },

                StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
                return;

            var random =
                new Random(currentLyric.GetHashCode());

            Color accent = settings.AccentColor;

            double areaWidth = width * 0.78;
            double areaHeight = height * 0.55;
            // Reserve a separate band above the active constellation for history.
            if (retainedWords.Count > 0) areaHeight = height * 0.40;

            double left = Math.Clamp(
                width * settings.PositionX -
                areaWidth / 2,

                width * 0.03,

                width - areaWidth - width * 0.03);

            double top = Math.Clamp(
                height * settings.PositionY -
                areaHeight / 2,

                height * 0.05,

                Math.Max(height * 0.05, height * (settings.ShowNextLyric ? 0.80 : 0.95) - areaHeight));

            if (retainedWords.Count > 0)
            {
                top = Math.Clamp(top, height * 0.30, height * 0.40);
                for (int i = 0; i < retainedWords.Count; i++)
                {
                    var word = retainedWords[i];
                    double x = left + areaWidth * (i + 0.5) / retainedWords.Count;
                    word.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    double maxWidth = areaWidth / retainedWords.Count * 0.85;
                    if (word.DesiredSize.Height > height * 0.12)
                    {
                        word.FontSize = Math.Max(0.1, word.FontSize * height * 0.12 / word.DesiredSize.Height);
                        word.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    }
                    if (word.DesiredSize.Width > maxWidth)
                    {
                        word.FontSize *= maxWidth / word.DesiredSize.Width;
                        word.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    }
                    Canvas.SetLeft(word, x - word.DesiredSize.Width / 2);
                    Canvas.SetTop(word, Math.Max(0, height * 0.23 - word.DesiredSize.Height - 8));
                    Panel.SetZIndex(word, 2);
                    canvas.Children.Add(word);
                    wordAnchors[word] = new Point(x, height * 0.23);
                    RegisterMotion(word);
                }
                for (int i = 0; i < retainedStars.Count; i++)
                {
                    var star = retainedStars[i];
                    double x = left + areaWidth * (i + 0.5) / retainedWords.Count;
                    Canvas.SetLeft(star, x - star.Width / 2);
                    Canvas.SetTop(star, height * 0.23 - star.Height / 2);
                    canvas.Children.Add(star);
                    stars.Add(star);
                    starAnchors[star] = new Point(x, height * 0.23);
                    RegisterMotion(star);
                }
            }

            // Fit measured labels into a staggered, organic constellation.
            int columns = Math.Min(words.Length, Math.Max(1,
                (int)Math.Ceiling(Math.Sqrt(words.Length * areaWidth / Math.Max(1, areaHeight)))));
            int rows = (int)Math.Ceiling(words.Length / (double)columns);
            double cellWidth = areaWidth / columns;
            double cellHeight = areaHeight / rows;
            var points = new List<Point>();
            var occupied = new List<Rect>();
            var fontSizes = new List<double>();
            var font = new FontFamily(settings.FontFamily);
            double gap = Math.Min(12, cellHeight * 0.12);
            for (int i = 0; i < words.Length; i++)
            {
                bool highlight = SemanticWord(currentText, i)?.IsEmphasized ?? (words[i].Length >= 5 || i == words.Length - 1);
                var probe = new TextBlock { Text = words[i], FontFamily = font,
                    FontWeight = highlight ? FontWeights.Bold : FontWeights.Normal,
                    FontSize = Math.Max(0.1, Math.Min(settings.FontSize * (highlight ? 1.15 : 0.65), cellHeight * 0.35)) };
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double fit = Math.Min(1, Math.Min(cellWidth * 0.72 / Math.Max(1, probe.DesiredSize.Width),
                    cellHeight * 0.42 / Math.Max(1, probe.DesiredSize.Height)));
                probe.FontSize = Math.Max(0.1, probe.FontSize * fit);
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                fontSizes.Add(probe.FontSize);
                double w = probe.DesiredSize.Width, h = probe.DesiredSize.Height;
                int row = i / columns, col = i % columns;
                int rowCount = Math.Min(columns, words.Length - row * columns);
                double cx = left + (areaWidth - rowCount * cellWidth) / 2 + (col + 0.5) * cellWidth;
                double cy = top + (row + 0.65) * cellHeight;
                Point chosen = new Point(cx, cy);
                // Search around the reserved cell, keeping a safe fallback.
                for (int attempt = 0; attempt < 25; attempt++)
                {
                    double x = cx + (random.NextDouble() - 0.5) * cellWidth * 0.24;
                    double y = cy + (random.NextDouble() - 0.5) * cellHeight * 0.22;
                    if (attempt == 24) { x = cx; y = cy; }
                    var bounds = new Rect(x - w / 2 - 3, y - h - gap - 3, w + 6, h + gap + 10);
                    bool valid = bounds.Left >= left && bounds.Right <= left + areaWidth &&
                        bounds.Top >= top && bounds.Bottom <= top + areaHeight;
                    foreach (var other in occupied) if (other.IntersectsWith(bounds)) { valid = false; break; }
                    if (!valid && attempt < 24) continue;
                    chosen = new Point(x, y);
                    occupied.Add(bounds);
                    break;
                }
                points.Add(chosen);
            }

            // Connect lyric stars

            if (settings.EnableDecorations)
            {
                BuildConnections(points, accent, animate);

                // Additional decorative stars

                for (int i = 0; i < 24; i++)
                {
                    double x = width *
                        (0.06 + random.NextDouble() * 0.88);

                    double y = height *
                        (0.08 + random.NextDouble() * 0.84);

                    if (occupied.Exists(r => r.Contains(new Point(x, y)))) continue;
                    AddStar(
                        x,
                        y,
                        1.5 + random.NextDouble() * 2.5,
                        accent,
                        0.25);
                }
            }

            // Render individual words

            for (int i = 0; i < words.Length; i++)
            {
                Point point = points[i];

                bool highlight =
                    SemanticWord(currentText, i)?.IsEmphasized ?? (words[i].Length >= 5 || i == words.Length - 1);

                double size = fontSizes[i];

                var word = new TextBlock
                {
                    Text = words[i],

                    FontSize = size,

                    FontFamily = new FontFamily(
                        settings.FontFamily),

                    FontWeight = highlight
                        ? FontWeights.Bold
                        : FontWeights.Normal,

                    Foreground = new SolidColorBrush(
                        highlight
                            ? accent
                            : settings.TextColor),

                    TextAlignment =
                        TextAlignment.Center,

                    RenderTransformOrigin =
                        new Point(0.5, 0.5)
                };

                word.Measure(new Size(
                    double.PositiveInfinity,
                    double.PositiveInfinity));

                double maxWordWidth =
                    cellWidth * 0.8;

                if (word.DesiredSize.Width >
                    maxWordWidth)
                {
                    word.FontSize *=
                        maxWordWidth /
                        word.DesiredSize.Width;

                    word.Measure(new Size(
                        double.PositiveInfinity,
                        double.PositiveInfinity));
                }

                if (settings.EnableGlow)
                {
                    word.Effect = new DropShadowEffect
                    {
                        Color = highlight
                            ? accent
                            : Colors.Black,

                        BlurRadius = Math.Clamp(
                            settings.GlowIntensity * 0.4,
                            0, 40),

                        ShadowDepth = 0,

                        Opacity = 0.65
                    };
                }

                Canvas.SetLeft(
                    word,
                    point.X -
                    word.DesiredSize.Width / 2);

                Canvas.SetTop(
                    word,
                    point.Y -
                    word.DesiredSize.Height - gap);

                canvas.Children.Add(word);

                lyricWords.Add(word);
                wordAnchors[word] = point;
                RegisterMotion(word);
                Panel.SetZIndex(word, 2);

                if (settings.EnableDecorations)
                {
                    AddStar(
                        point.X,
                        point.Y,
                        highlight ? 7 : 4,
                        accent,
                        1);
                    wordStars[word] = stars[stars.Count - 1];
                    starAnchors[wordStars[word]] = point;
                    RegisterMotion(wordStars[word]);
                    AddCelestial(word.Text, i, point, wordStars[word],
                        Math.Min(36, Math.Min(cellWidth * 0.28, cellHeight * 0.23)),
                        accent, animate);
                }

                if (animate &&
                    settings.EnableAnimations)
                {
                    AnimateWord(word, i);
                }
            }

            // Next lyric preview

            if (settings.ShowNextLyric &&
                !string.IsNullOrWhiteSpace(nextLyric))
            {
                var next = new TextBlock
                {
                    Text = nextLyric,

                    FontSize = Math.Min(
                        settings.FontSize * 0.4,
                        height * 0.04),

                    FontFamily =
                        new FontFamily(
                            settings.FontFamily),

                    Foreground =
                        new SolidColorBrush(
                            settings.TextColor),

                    Opacity = 0.35,

                    TextAlignment =
                        TextAlignment.Center,

                    TextWrapping =
                        TextWrapping.Wrap,

                    MaxWidth = width * 0.75
                };

                next.Measure(new Size(
                    width * 0.75,
                    double.PositiveInfinity));

                Canvas.SetLeft(
                    next,
                    (width -
                    next.DesiredSize.Width) / 2);

                Canvas.SetTop(
                    next,
                    Math.Min(
                        height * 0.85,
                        height -
                        next.DesiredSize.Height));

                canvas.Children.Add(next);
            }
            ApplyMotion();
        }

        private void BuildConnections(List<Point> points, Color color, bool animate)
        {
            // Each new node joins the closest earlier node, avoiding cycles.
            for (int i = 1; i < points.Count && edges.Count < MaxEdges; i++)
            {
                int best = 0;
                double score = double.PositiveInfinity;
                for (int j = 0; j < i; j++)
                {
                    double cost = (points[i] - points[j]).Length;
                    foreach (var edge in edges)
                        if (Crosses(points[j], points[i], edge.Start, edge.End)) cost += 10000;
                    if (cost < score) { score = cost; best = j; }
                }
                AddConnection(points[best], points[i], color, animate, i);
            }
            foreach (var star in retainedStars)
            {
                if (edges.Count >= MaxEdges || points.Count == 0) break;
                var start = new Point(Canvas.GetLeft(star) + star.Width / 2,
                    Canvas.GetTop(star) + star.Height / 2);
                int best = 0;
                double score = double.PositiveInfinity;
                for (int i = 0; i < points.Count; i++)
                {
                    double cost = (points[i] - start).Length;
                    foreach (var edge in edges)
                        if (Crosses(start, points[i], edge.Start, edge.End)) cost += 10000;
                    if (cost < score) { score = cost; best = i; }
                }
                AddConnection(start, points[best], color, animate, best);
            }
        }

        private static bool Crosses(Point a, Point b, Point c, Point d)
        {
            double ab1 = Vector.CrossProduct(b - a, c - a);
            double ab2 = Vector.CrossProduct(b - a, d - a);
            double cd1 = Vector.CrossProduct(d - c, a - c);
            double cd2 = Vector.CrossProduct(d - c, b - c);
            return ab1 * ab2 < 0 && cd1 * cd2 < 0;
        }

        private void AddConnection(Point start, Point end, Color color, bool animate, int revealIndex)
        {
            double progress = animate && settings.EnableAnimations ? 0 : 1;
            var line = new Line
            {
                X1 = start.X, Y1 = start.Y,
                X2 = start.X + (end.X - start.X) * progress,
                Y2 = start.Y + (end.Y - start.Y) * progress,
                Stroke = new SolidColorBrush(color), StrokeThickness = 0.8,
                Opacity = progress * 0.3, IsHitTestVisible = false,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            Panel.SetZIndex(line, -1);
            connections.Add(line);
            edges.Add(new Edge { Visual = line, Start = start, End = end,
                RevealIndex = revealIndex, Progress = progress });
            canvas.Children.Add(line);
        }

        private void UpdateConnections(LyricTimingFrame frame)
        {
            foreach (var edge in edges)
            {
                double p = 1;
                if (settings.EnableAnimations && edge.RevealIndex >= 0 && edge.RevealIndex < frame.Words.Count)
                {
                    var word = frame.Words[edge.RevealIndex];
                    double duration = Math.Max(1, Math.Min(450 / Math.Clamp(settings.AnimationSpeed, 0.1, 5),
                        (word.EndTime - word.StartTime).TotalMilliseconds));
                    p = Math.Clamp((frame.Position - word.StartTime).TotalMilliseconds / duration, 0, 1);
                }
                edge.Progress = p * p * (3 - 2 * p);
                
            }
            RefreshConnectionBrightness();
        }

        private void RefreshConnectionBrightness()
        {
            foreach (var edge in edges)
            {
                edge.Visual.Opacity = Math.Clamp(edge.Progress * (0.25 + connectionEnergy * 0.3 + connectionBeat * 0.2), 0, 1);
                edge.Visual.StrokeThickness = 0.8 + connectionBeat * edge.Progress * 0.5;
            }
        }

        private void AddStar(
            double x,
            double y,
            double size,
            Color color,
            double opacity)
        {
            var star = new Ellipse
            {
                Width = size,

                Height = size,

                Fill = new SolidColorBrush(color),

                Opacity = opacity,

                RenderTransformOrigin =
                    new Point(0.5, 0.5),

                RenderTransform =
                    new ScaleTransform(1, 1)
            };

            if (settings.EnableGlow)
            {
                star.Effect = new DropShadowEffect
                {
                    Color = color,

                    BlurRadius = Math.Clamp(
                        settings.GlowIntensity * 0.35,
                        0, 35),

                    ShadowDepth = 0,

                    Opacity = 0.8
                };
            }

            Canvas.SetLeft(star, x - size / 2);
            Canvas.SetTop(star, y - size / 2);

            stars.Add(star);

            canvas.Children.Add(star);
        }

        private void AddCelestial(string text, int index, Point point,
            Ellipse anchor, double size, Color color, bool animate)
        {
            if (celestialNodes.Count >= MaxCelestialNodes || size < 8) return;
            string key = text.Trim(' ', '.', ',', '!', '?', ';', ':', '\'', '"').ToLowerInvariant();
            bool star = key is "star" or "stars" or "starlight" or "tara" or "taare" or "तारे";
            bool moon = key is "moon" or "moonlight" or "chand" or "chaand" or "चाँद";
            bool sun = key is "sun" or "sunshine" or "suraj" or "सूरज";
            var concept = SemanticWord(currentText, index)?.Concept;
            if (concept == VisualConcept.Stars) { star = true; moon = sun = false; }
            else if (concept == VisualConcept.Moon) { moon = true; star = sun = false; }
            else if (concept == VisualConcept.Sun) { sun = true; star = moon = false; }
            if (!star && !moon && !sun) return;
            var visual = new Canvas { Width = 100, Height = 100, IsHitTestVisible = false };
            var halo = new Ellipse { Width = 96, Height = 96,
                Fill = new RadialGradientBrush(Color.FromArgb(85, color.R, color.G, color.B),
                    Color.FromArgb(0, color.R, color.G, color.B)) };
            Canvas.SetLeft(halo, 2); Canvas.SetTop(halo, 2); visual.Children.Add(halo);
            var brush = new SolidColorBrush(color);
            if (star)
            {
                visual.Children.Add(new Path { Fill = brush, Data = Geometry.Parse(
                    "M 50,8 Q 54,46 92,50 Q 54,54 50,92 Q 46,54 8,50 Q 46,46 50,8 Z") });
            }
            else if (moon)
            {
                visual.Children.Add(new Path { Fill = brush, Data = Geometry.Parse(
                    "M 65,13 A 38,38 0 1 0 83,75 A 34,34 0 0 1 65,13 Z") });
            }
            else
            {
                var disk = new Ellipse { Width = 46, Height = 46, Fill = brush };
                Canvas.SetLeft(disk, 27); Canvas.SetTop(disk, 27); visual.Children.Add(disk);
                for (int j = 0; j < 8; j++)
                {
                    double a = j * Math.PI / 4;
                    visual.Children.Add(new Line { X1 = 50 + 31 * Math.Cos(a), Y1 = 50 + 31 * Math.Sin(a),
                        X2 = 50 + 43 * Math.Cos(a), Y2 = 50 + 43 * Math.Sin(a),
                        Stroke = brush, StrokeThickness = 4, StrokeEndLineCap = PenLineCap.Round });
                }
            }
            var box = new Viewbox { Width = size, Height = size, Child = visual, IsHitTestVisible = false };
            var holder = new Canvas { Width = size, Height = size, IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5) };
            holder.Children.Add(box);
            var node = new CelestialNode { Visual = holder, Anchor = anchor, WordIndex = index,
                Reveal = animate && settings.EnableAnimations ? 0 : 1 };
            holder.RenderTransform = node.Scale;
            Canvas.SetLeft(holder, point.X - size / 2); Canvas.SetTop(holder, point.Y - size / 2);
            Panel.SetZIndex(holder, 1);
            canvas.Children.Add(holder); celestialNodes.Add(node);
            RegisterMotion(holder);
            ApplyCelestial(node);
        }

        private void ApplyCelestial(CelestialNode node)
        {
            double p = node.Reveal;
            double pulse = settings.EnableAnimations ? 0.12 * connectionBeat * Math.Clamp(settings.AnimationIntensity, 0, 3) : 0;
            node.Scale.ScaleX = node.Scale.ScaleY = 0.35 + 0.65 * p + pulse * p;
            node.Visual.Opacity = p;
            node.Anchor.Opacity = (settings.EnableAnimations && node.WordIndex < lyricWords.Count
                ? lyricWords[node.WordIndex].Opacity : 1) * (1 - p);
        }

        private void UpdateCelestial(LyricTimingFrame frame)
        {
            foreach (var node in celestialNodes)
            {
                double p = 1;
                if (settings.EnableAnimations && node.WordIndex < frame.Words.Count)
                {
                    var word = frame.Words[node.WordIndex];
                    double age = (frame.Position - word.StartTime).TotalMilliseconds;
                    double duration = Math.Max(1, Math.Min(420 / Math.Clamp(settings.AnimationSpeed, 0.1, 5),
                        (word.EndTime - word.StartTime).TotalMilliseconds));
                    p = Math.Clamp(age / duration, 0, 1);
                }
                node.Reveal = p * p * (3 - 2 * p);
                node.Anchor.Opacity = settings.EnableAnimations && node.WordIndex < lyricWords.Count
                    ? lyricWords[node.WordIndex].Opacity : 1;
                ApplyCelestial(node);
            }
        }

        private void AnimateWord(
            TextBlock word,
            int index)
        {
            double speed = Math.Clamp(
                settings.AnimationSpeed,
                0.1, 5);

            var fade = new DoubleAnimation
            {
                From = 0,

                To = 1,

                BeginTime =
                    TimeSpan.FromMilliseconds(
                        Math.Min(index * 65, 450)
                        / speed),

                Duration =
                    TimeSpan.FromMilliseconds(
                        500 / speed)
            };

            word.Opacity = 0;

            word.BeginAnimation(
                UIElement.OpacityProperty,
                fade);
        }

        private static Brush FrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private void StopWordAnimations()
        {
            foreach (var word in lyricWords)
                word.BeginAnimation(UIElement.OpacityProperty, null);
        }

        // Progressive word highlighting

        public void UpdateProgress(double progress)
        {
            if (disposed) return;
            progress = Math.Clamp(progress, 0, 1);

            int highlighted = (int)Math.Floor(
                lyricWords.Count * progress);

            if (highlighted == lastHighlighted) return;
            lastHighlighted = highlighted;
            accentBrush ??= FrozenBrush(settings.AccentColor);
            textBrush ??= FrozenBrush(settings.TextColor);
            for (int i = 0; i < lyricWords.Count; i++)
                lyricWords[i].Foreground = i < highlighted ? accentBrush : textBrush;
        }

        // Live audio-reactive constellation

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (disposed) return;
            string title = music.Title ?? "", artist = music.Artist ?? "";
            if (!string.IsNullOrWhiteSpace(title))
            {
                if (trackTitle.Length > 0 && (trackTitle != title || trackArtist != artist))
                    Clear();
                trackTitle = title;
                trackArtist = artist;
            }
            var mood = SharedMusicMotion.Match(intelligence, music);
            double speed = Math.Clamp(settings.AnimationSpeed * SharedMusicMotion.Speed(intelligence), 0.1, 5);

            phase = motionAge * speed * 2;

            double energy =
                music.IsPlaying &&
                settings.EnableAnimations

                ? Math.Clamp((mood?.Energy ?? music.Energy), 0, 1)

                : 0;

            double beat =
                music.IsPlaying &&
                settings.EnableAnimations

                ? Math.Clamp(
                    (mood?.BeatStrength ?? music.BeatStrength), 0, 1)

                : 0;

            double intensity = Math.Clamp(
                settings.AnimationIntensity,
                0, 3);

            for (int i = 0; i < stars.Count; i++)
            {
                double wave =
                    (Math.Sin(phase + i * 0.7) + 1)
                    / 2;

                if ((stars[i].RenderTransform is TransformGroup group ? group.Children[0] : stars[i].RenderTransform) is ScaleTransform scale)
                {
                    double pulse =
                        1 + (energy * wave * 0.3 +
                        beat * 0.25) * intensity;

                    scale.ScaleX = pulse;
                    scale.ScaleY = pulse;
                }
            }

            motionEnergy = music.IsPlaying && settings.EnableAnimations ? energy : 0;
            motionBass = music.IsPlaying && settings.EnableAnimations ? Math.Clamp((mood?.Bass ?? music.Bass), 0, 1) : 0;
            motionBeat = beat;
            connectionEnergy = energy;
            connectionBeat = beat;
            foreach (var node in celestialNodes) ApplyCelestial(node);
            RefreshConnectionBrightness();
        }

        public void UpdateTiming(LyricTimingFrame frame)
        {
            if (disposed) return;
            if (!frame.HasLyrics) { Clear(); return; }
            double position = frame.Position.TotalMilliseconds;
            bool seek = lastPosition >= 0 && (position < lastPosition || position - lastPosition > 500);
            bool nonAdjacent = lastLineIndex >= 0 && frame.LineIndex != lastLineIndex && frame.LineIndex != lastLineIndex + 1;
            if (seek || nonAdjacent)
                Render(frame.CurrentLyric, frame.NextLyric, false);
            else if (currentText != frame.CurrentLyric || nextText != frame.NextLyric || lyricWords.Count == 0)
                Render(frame.CurrentLyric, frame.NextLyric, true);
            if (!timingOwnsReveal)
            {
                StopWordAnimations();
                timingOwnsReveal = true;
            }
            double dt = motionPosition < 0 || seek || nonAdjacent ? 0 : Math.Clamp(position - motionPosition, 0, 100);
            motionPosition = position;
            if (seek || nonAdjacent) { motionAge = 0; transitionAge = 10000; }
            motionAge += dt / 1000;
            transitionAge += dt;
            lastPosition = position;
            lastLineIndex = frame.LineIndex;
            UpdateProgress(frame.LineProgress);
            if (settings.EnableAnimations)
            {
                for (int i = 0; i < lyricWords.Count && i < frame.Words.Count; i++)
                {
                    var word = lyricWords[i];
                    double p = Math.Clamp((frame.Position - frame.Words[i].StartTime).TotalMilliseconds / 120, 0, 1);
                    word.Opacity = p;
                    if (wordStars.TryGetValue(word, out var star)) star.Opacity = p;
                }
            }
            UpdateConnections(frame);
            UpdateCelestial(frame);
            ApplyMotion();
        }

        private static Point DisplayPosition(FrameworkElement element)
        {
            var p = new Point(Canvas.GetLeft(element), Canvas.GetTop(element));
            if (element.RenderTransform is TransformGroup group)
                foreach (var t in group.Children)
                    if (t is TranslateTransform shift) p += new Vector(shift.X, shift.Y);
            return p;
        }

        private void RegisterMotion(FrameworkElement element)
        {
            var shift = new TranslateTransform();
            var group = new TransformGroup();
            if (element.RenderTransform is ScaleTransform scale) group.Children.Add(scale);
            group.Children.Add(shift);
            element.RenderTransform = group;
            translations[element] = shift;
            if (oldPositions.TryGetValue(element, out var old))
                entryOffsets[element] = old - new Point(Canvas.GetLeft(element), Canvas.GetTop(element));
        }

        private Vector Offset(Point p)
        {
            if (!settings.EnableAnimations) return new Vector();
            double intensity = Math.Clamp(settings.AnimationIntensity, 0, 3);
            double t = motionAge * Math.Clamp(settings.AnimationSpeed, 0.1, 5);
            double amplitude = Math.Min(7, (2 + motionEnergy * 3) * intensity);
            double zoom = Math.Min(0.025, (motionBass * 0.012 + motionBeat * 0.008) * intensity);
            return new Vector(Math.Sin(t * 1.4 + p.X * 0.013) * amplitude + (p.X - canvas.ActualWidth * settings.PositionX) * zoom,
                Math.Cos(t * 1.1 + p.Y * 0.017) * amplitude + (p.Y - canvas.ActualHeight * settings.PositionY) * zoom);
        }

        private void Move(FrameworkElement element, Vector offset, double remaining)
        {
            if (!translations.TryGetValue(element, out var shift)) return;
            if (entryOffsets.TryGetValue(element, out var entry)) offset += entry * remaining;
            shift.X = offset.X; shift.Y = offset.Y;
        }

        private void ApplyMotion()
        {
            double p = settings.EnableAnimations ? Math.Clamp(transitionAge / (550 / Math.Clamp(settings.AnimationSpeed, 0.1, 5)), 0, 1) : 1;
            double remaining = 1 - p * p * (3 - 2 * p);
            nodeOffsets.Clear();
            foreach (var pair in wordAnchors) Move(pair.Key, Offset(pair.Value), remaining);
            foreach (var pair in starAnchors)
            {
                var offset = Offset(pair.Value);
                Move(pair.Key, offset, remaining);
                var shift = translations[pair.Key];
                nodeOffsets[pair.Value] = new Vector(shift.X, shift.Y);
            }
            foreach (var node in celestialNodes)
                if (starAnchors.TryGetValue(node.Anchor, out var anchor)) Move(node.Visual, nodeOffsets[anchor], 0);
            foreach (var edge in edges)
            {
                var a = edge.Start + (nodeOffsets.TryGetValue(edge.Start, out var start) ? start : Offset(edge.Start));
                var b = edge.End + (nodeOffsets.TryGetValue(edge.End, out var end) ? end : Offset(edge.End));
                edge.Visual.X1 = a.X; edge.Visual.Y1 = a.Y;
                edge.Visual.X2 = a.X + (b.X - a.X) * edge.Progress;
                edge.Visual.Y2 = a.Y + (b.Y - a.Y) * edge.Progress;
            }
            if (p >= 1) entryOffsets.Clear();
            oldPositions.Clear();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!disposed && !string.IsNullOrWhiteSpace(currentText))
                Render(currentText, nextText, false);
        }

        public void Clear()
        {
            StopWordAnimations();
            timingOwnsReveal = false;
            lastHighlighted = -1;
            trackTitle = trackArtist = "";
            intelligence = null;
            currentText = "";
            nextText = "";
            retainedWords.Clear();
            retainedStars.Clear();
            wordStars.Clear();
            lastPosition = -1;
            lastLineIndex = -1;
            phase = 0;
            motionAge = transitionAge = motionEnergy = motionBass = motionBeat = 0;
            motionPosition = -1;
            entryOffsets.Clear(); translations.Clear(); wordAnchors.Clear(); starAnchors.Clear(); nodeOffsets.Clear(); oldPositions.Clear();
            connectionEnergy = connectionBeat = 0;

            stars.Clear();
            connections.Clear();
            edges.Clear();
            lyricWords.Clear();

            StopWordAnimations();
            celestialNodes.Clear();
            canvas.Children.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            canvas.SizeChanged -= OnSizeChanged;
            Clear();
        }
    }
}