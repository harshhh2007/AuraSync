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
    public class DynamicIslandEngine : ILyricsRenderer
    {
        private enum WidgetType
        {
            Progress,
            Location,
            Expressive,
            Message,
            Notification,
            Waveform
        }

        private AnimationIntelligenceContext? intelligence;
        public void UpdateIntelligence(AnimationIntelligenceContext context) => intelligence = context;
        private AnalyzedLyricWord? SemanticWord(string line, int index) =>
            intelligence?.Lyrics.Text == line && index >= 0 && index < intelligence.Lyrics.Words.Count
                ? intelligence.Lyrics.Words[index] : null;
        private readonly Canvas canvas;

        private readonly AdvancedMotionEngine motion =
            new();

        private readonly List<TextBlock> words =
            new();

        private readonly List<Rectangle> audioBars =
            new();

        private readonly List<FrameworkElement> retiring =
            new();

        private LyricsStyleSettings settings = new();

        private FrameworkElement? activeVisual;

        private Border? widget;

        private Border? progressFill;

        private Border? progressTrack;

        private TextBlock? timerText;

        private TextBlock? nextLabel;

        private LyricTimingFrame? latestFrame;

        private WidgetType currentWidget;

        private Color widgetColor;

        private string currentText = "";

        private string nextText = "";

        private int lineIndex = -1;

        private int sequence;

        private int revealedCount;

        private int activeWord = -1;

        private double phase;

        private double size = 48;

        private double visualWidth = 400;

        private double energy;

        private bool disposed;

        public LyricsStyle Style =>
            LyricsStyle.DynamicIsland;

        public DynamicIslandEngine(Canvas canvas)
        {
            this.canvas = canvas;
        }

        public void UpdateSettings(
            LyricsStyleSettings settings)
        {
            if (disposed)
                return;

            this.settings = settings;

            canvas.Opacity =
                Math.Clamp(settings.Opacity, 0, 1);

            motion.Speed =
                settings.AnimationSpeed;

            motion.Intensity =
                settings.AnimationIntensity;

            motion.EnableAnimations =
                settings.EnableAnimations;

            motion.EnableMotionBlur = true;

            if (!string.IsNullOrWhiteSpace(currentText))
            {
                BuildComposition(
                    currentWidget,
                    false);

                if (latestFrame != null)
                    ApplyTiming(latestFrame, false);
            }
        }

        public void Render(
            string currentLyric,
            string nextLyric,
            bool animate = true)
        {
            if (disposed)
                return;

            bool changed =
                currentText != currentLyric;

            currentText = currentLyric ?? "";

            nextText = nextLyric ?? "";

            if (string.IsNullOrWhiteSpace(currentText))
            {
                Clear();
                return;
            }

            if (!changed &&
                activeVisual != null &&
                animate)
            {
                if (nextLabel != null)
                    nextLabel.Text = nextText;

                return;
            }

            if (changed)
            {
                sequence++;

                latestFrame = null;

                currentWidget =
                    SelectWidget(currentText);
            }

            BuildComposition(
                currentWidget,
                animate && changed);
        }

        private WidgetType SelectWidget(string text)
        {
            if (intelligence?.Lyrics.Text == text)
            {
                var a = intelligence.Lyrics;
                switch (a.PrimaryConcept)
                {
                    case VisualConcept.Location: case VisualConcept.Travel: return WidgetType.Location;
                    case VisualConcept.Message: case VisualConcept.PhoneCall: return WidgetType.Message;
                    case VisualConcept.Heart: case VisualConcept.BrokenHeart: return WidgetType.Expressive;
                    case VisualConcept.Music: case VisualConcept.Dance: return WidgetType.Waveform;
                    case VisualConcept.Time: return WidgetType.Progress;
                    case VisualConcept.Stars: case VisualConcept.Moon: case VisualConcept.Sun:
                    case VisualConcept.Fire: case VisualConcept.Dreams: case VisualConcept.Light: return WidgetType.Notification;
                }
                if (a.Emotion == LyricEmotion.Heartbreak) return WidgetType.Expressive;
            }
            string value = text.ToLowerInvariant();

            if (ContainsAny(
                value,
                "home", "road", "way", "place",
                "where", "city", "street",
                "travel", "safar", "raasta"))
            {
                return WidgetType.Location;
            }

            if (ContainsAny(
                value,
                "say", "tell", "call", "hello",
                "talk", "message", "reply",
                "listen", "suno"))
            {
                return WidgetType.Message;
            }

            if (ContainsAny(
                value,
                "heart", "love", "forever",
                "everything", "world",
                "dil", "ishq", "pyaar"))
            {
                return WidgetType.Expressive;
            }

            if (ContainsAny(
                value,
                "star", "moon", "night",
                "dream", "fire", "light",
                "sky", "chaand"))
            {
                return WidgetType.Notification;
            }

            return (WidgetType)(sequence % 6);
        }

        private static bool ContainsAny(
            string text,
            params string[] values)
        {
            foreach (string value in values)
            {
                if (text.Contains(value))
                    return true;
            }

            return false;
        }

        private Color GetWidgetColor(
            WidgetType type)
        {
            if (!settings.UseAutomaticAccent)
                return settings.AccentColor;

            return type switch
            {
                WidgetType.Progress =>
                    Color.FromRgb(74, 222, 128),

                WidgetType.Location =>
                    Color.FromRgb(96, 165, 250),

                WidgetType.Expressive =>
                    Color.FromRgb(251, 191, 36),

                WidgetType.Message =>
                    Color.FromRgb(59, 130, 246),

                WidgetType.Notification =>
                    Color.FromRgb(250, 204, 21),

                _ => settings.AccentColor
            };
        }

        private static SolidColorBrush Brush(
            Color color)
        {
            return new SolidColorBrush(color);
        }

        private SolidColorBrush Tint(
            byte alpha)
        {
            return Brush(Color.FromArgb(
                alpha,
                widgetColor.R,
                widgetColor.G,
                widgetColor.B));
        }

        private TextBlock CreateText(
            string text,
            double fontSize,
            Color color,
            FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,

                FontFamily =
                    new FontFamily(settings.FontFamily),

                FontSize = Math.Max(8, fontSize),

                Foreground = Brush(color),

                FontWeight = weight,

                TextWrapping = TextWrapping.Wrap,

                TextAlignment = TextAlignment.Center,

                HorizontalAlignment =
                    HorizontalAlignment.Center,

                MaxWidth = visualWidth - 24
            };
        }

        private Border CreateWidget(
            double radius,
            byte tint = 25)
        {
            var result = new Border
            {
                Background = Brush(
                    Color.FromArgb(
                        242, 20, 20, 29)),

                BorderBrush = Tint(tint),

                BorderThickness =
                    new Thickness(1),

                CornerRadius =
                    new CornerRadius(radius),

                Padding =
                    new Thickness(
                        size * 0.4,
                        size * 0.25,
                        size * 0.4,
                        size * 0.25),

                HorizontalAlignment =
                    HorizontalAlignment.Center
            };

            if (settings.EnableGlow)
            {
                result.Effect = new DropShadowEffect
                {
                    Color = widgetColor,

                    BlurRadius = Math.Clamp(
                        settings.GlowIntensity * 0.5,
                        0, 45),

                    ShadowDepth = 0,

                    Opacity = 0.35
                };
            }

            widget = result;

            return result;
        }

        private StackPanel CreatePanel()
        {
            return new StackPanel
            {
                Orientation = Orientation.Vertical,

                HorizontalAlignment =
                    HorizontalAlignment.Center
            };
        }

        private WrapPanel CreateWords(
            double multiplier = 1,
            bool expressive = false)
        {
            var panel = new WrapPanel
            {
                Orientation =
                    Orientation.Horizontal,

                HorizontalAlignment =
                    HorizontalAlignment.Center,

                MaxWidth = visualWidth - 30
            };

            string[] tokens = currentText.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < tokens.Length; i++)
            {
                bool emphasis =
                    expressive &&
                    (SemanticWord(currentText, i)?.IsEmphasized ?? (tokens[i].Length >= 5 || i == tokens.Length - 1));

                var word = CreateText(
                    tokens[i],

                    size * multiplier *
                    (emphasis ? 1.3 : 1),

                    settings.TextColor,

                    emphasis
                        ? FontWeights.Black
                        : FontWeights.SemiBold);

                word.Margin =
                    new Thickness(
                        size * 0.07,
                        2,
                        size * 0.07,
                        2);

                word.VerticalAlignment =
                    VerticalAlignment.Center;

                // Hidden words reserve layout space.
                // This avoids abrupt layout jumps.

                word.Opacity =
                    settings.EnableAnimations ? 0 : 1;

                words.Add(word);

                panel.Children.Add(word);
            }

            return panel;
        }

        private void BuildComposition(
            WidgetType type,
            bool animate)
        {
            if (canvas.ActualWidth <= 0 ||
                canvas.ActualHeight <= 0)
            {
                return;
            }

            RetireCurrent(animate);

            words.Clear();

            audioBars.Clear();

            widget = null;

            progressFill = null;

            progressTrack = null;

            timerText = null;

            nextLabel = null;

            revealedCount = 0;

            activeWord = -1;

            size = Math.Clamp(
                settings.FontSize, 12, 150);

            visualWidth = Math.Min(
                canvas.ActualWidth * 0.82,
                size * 12);

            visualWidth = Math.Max(
                100, visualWidth);

            widgetColor = GetWidgetColor(type);

            StackPanel root = CreatePanel();

            root.MaxWidth = visualWidth;

            FrameworkElement composition =
                type switch
                {
                    WidgetType.Progress =>
                        BuildProgressWidget(),

                    WidgetType.Location =>
                        BuildLocationWidget(),

                    WidgetType.Expressive =>
                        BuildExpressiveWidget(),

                    WidgetType.Message =>
                        BuildMessageWidget(),

                    WidgetType.Notification =>
                        BuildNotificationWidget(),

                    _ => BuildWaveformWidget()
                };

            root.Children.Add(composition);

            if (settings.ShowNextLyric &&
                !string.IsNullOrWhiteSpace(nextText))
            {
                nextLabel = CreateText(
                    nextText,
                    size * 0.35,
                    settings.TextColor,
                    FontWeights.Normal);

                nextLabel.Opacity = 0.35;

                nextLabel.Margin =
                    new Thickness(0, 16, 0, 0);

                root.Children.Add(nextLabel);
            }

            activeVisual = root;

            PlaceVisual(root);

            if (animate &&
                settings.EnableAnimations)
            {
                motion.SpringEnter(
                    root,
                    MotionDirection.Bottom,
                    size * 1.3,
                    550,
                    0,
                    0.82);
            }

            if (!settings.EnableAnimations)
            {
                foreach (TextBlock word in words)
                    word.Opacity = 1;

                revealedCount = words.Count;
            }
        }

        // ==========================================
        // 1. PROGRESS PILL
        // ==========================================

        private FrameworkElement BuildProgressWidget()
        {
            StackPanel root = CreatePanel();

            root.Children.Add(
                CreateWords(0.85));

            Border pill = CreateWidget(
                size,
                100);

            pill.Background = Tint(55);

            pill.Margin =
                new Thickness(0, 14, 0, 0);

            var row = new StackPanel
            {
                Orientation =
                    Orientation.Horizontal,

                VerticalAlignment =
                    VerticalAlignment.Center
            };

            if (settings.EnableDecorations)
            {
                var icon = CreateText(
                    "♫",
                    size * 0.6,
                    widgetColor,
                    FontWeights.Bold);

                icon.Margin =
                    new Thickness(0, 0, 14, 0);

                row.Children.Add(icon);
            }

            progressTrack = new Border
            {
                Width = Math.Max(
                    50,
                    Math.Min(
                        visualWidth * 0.48,
                        size * 5)),

                Height = Math.Max(
                    4, size * 0.13),

                Background = Tint(45),

                CornerRadius =
                    new CornerRadius(size),

                VerticalAlignment =
                    VerticalAlignment.Center,

                ClipToBounds = true
            };

            progressFill = new Border
            {
                Width = 0,

                Background = Brush(widgetColor),

                CornerRadius =
                    new CornerRadius(size),

                HorizontalAlignment =
                    HorizontalAlignment.Left
            };

            progressTrack.Child = progressFill;

            row.Children.Add(progressTrack);

            timerText = CreateText(
                "0:00",
                size * 0.3,
                widgetColor,
                FontWeights.SemiBold);

            timerText.Margin =
                new Thickness(14, 0, 0, 0);

            timerText.VerticalAlignment =
                VerticalAlignment.Center;

            row.Children.Add(timerText);

            pill.Child = row;

            root.Children.Add(pill);

            return root;
        }

        // ==========================================
        // 2. LOCATION CARD
        // ==========================================

        private FrameworkElement BuildLocationWidget()
        {
            Border card = CreateWidget(
                size * 0.45,
                65);

            StackPanel root = CreatePanel();

            if (settings.EnableDecorations)
            {
                double width =
                    visualWidth * 0.75;

                double height =
                    size * 2.2;

                var map = new Canvas
                {
                    Width = width,

                    Height = height,

                    Background = Brush(
                        Color.FromRgb(38, 54, 62)),

                    ClipToBounds = true
                };

                var mapBorder = new Border
                {
                    CornerRadius =
                        new CornerRadius(size * 0.25),

                    Child = map,

                    Margin =
                        new Thickness(0, 0, 0, 12)
                };

                var random = new Random(73);

                // Simulated roads.

                for (int i = 0; i < 12; i++)
                {
                    double x =
                        random.NextDouble() * width;

                    var road = new Polyline
                    {
                        Stroke = Brush(
                            Color.FromRgb(
                                85, 104, 112)),

                        StrokeThickness = 2,

                        Opacity = 0.65,

                        Points = new PointCollection
                        {
                            new Point(x, 0),

                            new Point(
                                x + width * 0.1,
                                height * 0.4),

                            new Point(
                                x - width * 0.05,
                                height)
                        }
                    };

                    map.Children.Add(road);
                }

                for (int i = 1; i <= 5; i++)
                {
                    var road = new Line
                    {
                        X1 = 0,

                        Y1 = height * i / 6,

                        X2 = width,

                        Y2 = height * i / 6 - 12,

                        Stroke = Brush(
                            Color.FromRgb(
                                76, 94, 104)),

                        StrokeThickness = 2
                    };

                    map.Children.Add(road);
                }

                Point[] route =
                {
                    new Point(
                        width * 0.1,
                        height * 0.8),

                    new Point(
                        width * 0.35,
                        height * 0.55),

                    new Point(
                        width * 0.58,
                        height * 0.65),

                    new Point(
                        width * 0.72,
                        height * 0.25)
                };

                for (int i = 0;
                     i < route.Length - 1;
                     i++)
                {
                    var segment = new Line
                    {
                        Stroke = Brush(widgetColor),

                        StrokeThickness = 4,

                        StrokeStartLineCap =
                            PenLineCap.Round,

                        StrokeEndLineCap =
                            PenLineCap.Round
                    };

                    map.Children.Add(segment);

                    motion.DrawLine(
                        segment,
                        route[i],
                        route[i + 1],
                        350,
                        i * 180);
                }

                Point destination =
                    route[route.Length - 1];

                var pin = new Ellipse
                {
                    Width = 15,

                    Height = 15,

                    Fill = Brush(widgetColor),

                    Stroke = Brushes.White,

                    StrokeThickness = 2
                };

                Canvas.SetLeft(
                    pin,
                    destination.X - 7.5);

                Canvas.SetTop(
                    pin,
                    destination.Y - 7.5);

                map.Children.Add(pin);

                motion.SpringEnter(
                    pin,
                    MotionDirection.Top,
                    18,
                    450,
                    450,
                    0.3);

                root.Children.Add(mapBorder);
            }

            var label = CreateText(
                "DESTINATION",
                size * 0.24,
                widgetColor,
                FontWeights.Bold);

            label.Margin =
                new Thickness(0, 0, 0, 6);

            root.Children.Add(label);

            root.Children.Add(
                CreateWords(0.72));

            card.Child = root;

            return card;
        }

        // ==========================================
        // 3. EXPRESSIVE CARD
        // ==========================================

        private FrameworkElement BuildExpressiveWidget()
        {
            Border card = CreateWidget(
                size * 0.4,
                70);

            StackPanel root = CreatePanel();

            if (settings.EnableDecorations)
            {
                var header = new Grid
                {
                    Width = visualWidth * 0.72,

                    Margin =
                        new Thickness(0, 0, 0, 15)
                };

                var brand = CreateText(
                    "✦ AURASYNC",
                    size * 0.25,
                    widgetColor,
                    FontWeights.Bold);

                brand.HorizontalAlignment =
                    HorizontalAlignment.Left;

                header.Children.Add(brand);

                var circles = new Canvas
                {
                    Width = 44,

                    Height = 24,

                    HorizontalAlignment =
                        HorizontalAlignment.Right
                };

                var first = new Ellipse
                {
                    Width = 24,

                    Height = 24,

                    Fill = Brushes.IndianRed
                };

                var second = new Ellipse
                {
                    Width = 24,

                    Height = 24,

                    Fill = Brush(widgetColor),

                    Opacity = 0.85
                };

                Canvas.SetLeft(first, 0);

                Canvas.SetLeft(second, 15);

                circles.Children.Add(first);

                circles.Children.Add(second);

                header.Children.Add(circles);

                root.Children.Add(header);
            }

            root.Children.Add(
                CreateWords(0.9, true));

            var divider = new Border
            {
                Height = 3,

                Background = Tint(160),

                CornerRadius =
                    new CornerRadius(3),

                Margin =
                    new Thickness(0, 12, 0, 0)
            };

            root.Children.Add(divider);

            card.Child = root;

            return card;
        }

        // ==========================================
        // 4. MESSAGE BUBBLE
        // ==========================================

        private FrameworkElement BuildMessageWidget()
        {
            StackPanel root = CreatePanel();

            if (settings.EnableDecorations)
            {
                var header = CreateText(
                    "●  MESSAGE",
                    size * 0.25,
                    widgetColor,
                    FontWeights.Bold);

                header.Margin =
                    new Thickness(0, 0, 0, 10);

                root.Children.Add(header);
            }

            Border bubble = CreateWidget(
                size * 0.55,
                80);

            bubble.Background = Brush(
                Color.FromRgb(25, 105, 225));

            bubble.CornerRadius =
                new CornerRadius(
                    size * 0.5,
                    size * 0.5,
                    size * 0.12,
                    size * 0.5);

            bubble.Child =
                CreateWords(0.82);

            root.Children.Add(bubble);

            return root;
        }

        // ==========================================
        // 5. NOTIFICATION
        // ==========================================

        private FrameworkElement BuildNotificationWidget()
        {
            StackPanel root = CreatePanel();

            if (settings.EnableDecorations)
            {
                string symbol = "✦";

                string text =
                    currentText.ToLowerInvariant();

                if (ContainsAny(
                    text, "heart", "love", "dil"))
                {
                    symbol = "♥";
                }
                else if (ContainsAny(
                    text, "moon", "night", "chaand"))
                {
                    symbol = "☾";
                }
                else if (ContainsAny(
                    text, "fire", "light"))
                {
                    symbol = "ϟ";
                }

                var icon = CreateText(
                    symbol,
                    size * 1.25,
                    widgetColor,
                    FontWeights.Bold);

                var iconBox = new Border
                {
                    Width = size * 1.9,

                    Height = size * 1.9,

                    CornerRadius =
                        new CornerRadius(size * 0.55),

                    Background = Tint(40),

                    Child = icon,

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    Margin =
                        new Thickness(0, 0, 0, 15)
                };

                icon.VerticalAlignment =
                    VerticalAlignment.Center;

                root.Children.Add(iconBox);

                motion.SpringEnter(
                    iconBox,
                    MotionDirection.Center,
                    0,
                    600,
                    0,
                    0.35,
                    -15);
            }

            root.Children.Add(
                CreateWords(0.9, true));

            return root;
        }

        // ==========================================
        // 6. WAVEFORM
        // ==========================================

        private FrameworkElement BuildWaveformWidget()
        {
            StackPanel root = CreatePanel();

            root.Children.Add(
                CreateWords(0.85));

            Border pill = CreateWidget(
                size,
                85);

            pill.Margin =
                new Thickness(0, 14, 0, 0);

            var bars = new StackPanel
            {
                Orientation =
                    Orientation.Horizontal,

                Height = size * 0.85,

                HorizontalAlignment =
                    HorizontalAlignment.Center
            };

            for (int i = 0; i < 25; i++)
            {
                var bar = new Rectangle
                {
                    Width =
                        Math.Max(2, size * 0.065),

                    Height =
                        Math.Max(3, size * 0.12),

                    RadiusX = 3,

                    RadiusY = 3,

                    Fill = Brush(widgetColor),

                    Margin =
                        new Thickness(
                            size * 0.04, 0,
                            size * 0.04, 0),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

                audioBars.Add(bar);

                bars.Children.Add(bar);
            }

            pill.Child = bars;

            root.Children.Add(pill);

            return root;
        }

        // ==========================================
        // SYNCHRONIZED WORD ANIMATIONS
        // ==========================================

        public void UpdateTiming(
            LyricTimingFrame frame)
        {
            if (disposed || !frame.HasLyrics)
                return;

            bool newLine =
                frame.LineIndex != lineIndex;

            bool sameText =
                currentText == frame.CurrentLyric;

            latestFrame = frame;

            if (newLine)
            {
                // Handles repeated identical lyric lines.

                if (sameText &&
                    lineIndex >= 0 &&
                    revealedCount > 0)
                {
                    sequence++;

                    currentWidget =
                        SelectWidget(frame.CurrentLyric);

                    BuildComposition(
                        currentWidget,
                        true);
                }

                lineIndex = frame.LineIndex;
            }

            if (!sameText)
            {
                Render(
                    frame.CurrentLyric,
                    frame.NextLyric,
                    true);

                latestFrame = frame;
            }

            ApplyTiming(frame, true);
        }

        private void ApplyTiming(
            LyricTimingFrame frame,
            bool animate)
        {
            int target = Math.Clamp(
                frame.RevealedWordCount,
                0,
                words.Count);

            // Support seeking backward.

            if (target < revealedCount)
            {
                for (int i = target;
                     i < words.Count;
                     i++)
                {
                    motion.Stop(words[i]);

                    words[i].Opacity = 0;
                }

                revealedCount = target;

                activeWord = -1;
            }

            for (int i = revealedCount;
                 i < target;
                 i++)
            {
                TextBlock word = words[i];

                bool emphasized =
                    (SemanticWord(frame.CurrentLyric, i)?.IsEmphasized ?? false) ||
                    (i < frame.Words.Count && frame.Words[i].IsEmphasized);

                if (animate &&
                    settings.EnableAnimations &&
                    i == target - 1)
                {
                    motion.SpringEnter(
                        word,
                        MotionDirection.Bottom,
                        emphasized ? 35 : 18,
                        emphasized ? 420 : 280,
                        0,
                        emphasized ? 0.5 : 0.85,
                        emphasized ? -4 : 0);
                }
                else
                {
                    motion.Stop(word);

                    word.Opacity = 1;
                }
            }

            revealedCount = target;

            if (activeWord != frame.ActiveWordIndex)
            {
                if (activeWord >= 0 &&
                    activeWord < words.Count)
                {
                    words[activeWord].Foreground =
                        Brush(settings.TextColor);

                    motion.ScaleTo(
                        words[activeWord],
                        1,
                        180);
                }

                activeWord =
                    frame.ActiveWordIndex;

                if (activeWord >= 0 &&
                    activeWord < words.Count)
                {
                    words[activeWord].Foreground =
                        Brush(widgetColor);
                }
            }

            if (!settings.EnableAnimations)
            {
                foreach (TextBlock word in words)
                    word.Opacity = 1;
            }

            if (progressFill != null &&
                progressTrack != null)
            {
                progressFill.Width =
                    progressTrack.Width *
                    Math.Clamp(
                        frame.LineProgress,
                        0, 1);
            }

            if (timerText != null)
            {
                TimeSpan remaining =
                    frame.EndTime - frame.Position;

                if (remaining < TimeSpan.Zero)
                    remaining = TimeSpan.Zero;

                timerText.Text =
                    $"{(int)remaining.TotalMinutes}:" +
                    $"{remaining.Seconds:00}";
            }
        }

        // ==========================================
        // AUDIO REACTIVITY
        // ==========================================

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (disposed)
                return;

            var mood = SharedMusicMotion.Match(intelligence, music);
            double target =
                music.IsPlaying &&
                settings.EnableAnimations
                    ? Math.Clamp(
                        mood?.Energy ?? music.Energy, 0, 1)
                    : 0;

            if (!music.IsPlaying || !settings.EnableAnimations) energy = 0;
            energy +=
                (target - energy) * 0.25;

            if (music.IsPlaying && settings.EnableAnimations) phase +=
                0.35 *
                Math.Clamp(
                    settings.AnimationSpeed,
                    0.1, 5);

            for (int i = 0;
                 i < audioBars.Count;
                 i++)
            {
                double frequency =
                    i < 8
                    ? (mood?.Bass ?? music.Bass)
                    : i < 17
                    ? (mood?.Mid ?? music.Mid)
                    : (mood?.Treble ?? music.Treble);

                frequency = Math.Clamp(
                    frequency, 0, 1);

                double wave = Math.Abs(
                    Math.Sin(
                        phase + i * 0.65));

                double height =
                    size *
                    (0.12 +
                     energy * wave *
                     (0.25 + frequency * 0.45));

                audioBars[i].Height +=
                    (height -
                     audioBars[i].Height) * 0.35;
            }

            if (widget?.Effect
                is DropShadowEffect glow)
            {
                glow.Opacity = Math.Clamp(
                    0.25 + energy * 0.45,
                    0, 1);
            }
        }

        // ==========================================
        // LAYOUT AND PERSISTENT TRANSITIONS
        // ==========================================

        private void PlaceVisual(
            FrameworkElement visual)
        {
            double width =
                canvas.ActualWidth;

            double height =
                canvas.ActualHeight;

            visual.Measure(
                new Size(
                    width * 0.85,
                    double.PositiveInfinity));

            double fit = Math.Min(
                1,

                Math.Min(
                    width * 0.85 /
                    Math.Max(
                        1,
                        visual.DesiredSize.Width),

                    height * 0.75 /
                    Math.Max(
                        1,
                        visual.DesiredSize.Height)));

            visual.LayoutTransform =
                new ScaleTransform(fit, fit);

            visual.Measure(
                new Size(
                    double.PositiveInfinity,
                    double.PositiveInfinity));

            double w =
                visual.DesiredSize.Width;

            double h =
                visual.DesiredSize.Height;

            double x = Math.Clamp(
                width * settings.PositionX - w / 2,
                0,
                Math.Max(0, width - w));

            double y = Math.Clamp(
                height * settings.PositionY - h / 2,
                0,
                Math.Max(0, height - h));

            Canvas.SetLeft(visual, x);

            Canvas.SetTop(visual, y);

            canvas.Children.Add(visual);

            Panel.SetZIndex(visual, 10);
        }

        private void RetireCurrent(bool animate)
        {
            retiring.RemoveAll(
                item =>
                    !canvas.Children.Contains(item));

            if (activeVisual == null)
                return;

            FrameworkElement previous =
                activeVisual;

            activeVisual = null;

            Panel.SetZIndex(previous, 0);

            if (animate &&
                settings.EnableAnimations)
            {
                retiring.Add(previous);

                motion.Exit(
                    previous,
                    canvas,
                    MotionDirection.Top,
                    Math.Max(60, size * 2),
                    420);
            }
            else
            {
                motion.Stop(previous);

                canvas.Children.Remove(previous);
            }

            // Limit overlapping outgoing widgets.

            while (retiring.Count > 2)
            {
                FrameworkElement oldest =
                    retiring[0];

                motion.Stop(oldest);

                canvas.Children.Remove(oldest);

                retiring.RemoveAt(0);
            }
        }

        public void Clear()
        {
            if (activeVisual != null)
                motion.Stop(activeVisual);

            foreach (FrameworkElement item in retiring)
                motion.Stop(item);

            foreach (TextBlock word in words)
                motion.Stop(word);

            canvas.Children.Clear();

            retiring.Clear();

            words.Clear();

            audioBars.Clear();

            activeVisual = null;

            widget = null;

            progressFill = null;

            progressTrack = null;

            timerText = null;

            nextLabel = null;

            latestFrame = null;

            intelligence = null;
            currentText = "";

            nextText = "";

            lineIndex = -1;

            sequence = 0;

            revealedCount = 0;

            activeWord = -1;

            energy = 0;

            phase = 0;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            Clear();

            disposed = true;
        }
    }
}