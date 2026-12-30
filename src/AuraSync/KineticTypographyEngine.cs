using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace AuraSync
{
    public class KineticTypographyEngine
    {
        private readonly Canvas canvas;
        private readonly List<UIElement> retiring = new();
        private readonly Dictionary<string, Queue<Point>> previousWords = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<UIElement, string> activeWords = new();
        private int transitionVersion;

        private void RemoveRetiring()
        {
            transitionVersion++;
            foreach (var child in retiring)
            {
                StopVisualAnimations(child);
                canvas.Children.Remove(child);
            }
            retiring.Clear();
        }

        private void BeginTransition()
        {
            RemoveRetiring();
            previousWords.Clear();
            int version = transitionVersion;
            foreach (UIElement child in canvas.Children)
            {
                if (activeWords.TryGetValue(child, out string? word) && child.Opacity > .5)
                {
                    if (!previousWords.TryGetValue(word, out var positions))
                        previousWords[word] = positions = new Queue<Point>();
                    positions.Enqueue(new Point(Canvas.GetLeft(child), Canvas.GetTop(child)));
                }
                retiring.Add(child);
            }
            activeWords.Clear();
            reactive.Clear();
            foreach (var child in retiring)
            {
                Panel.SetZIndex(child, -1);
                var fade = new DoubleAnimation(child.Opacity, 0,
                    TimeSpan.FromMilliseconds(260 / animationSpeed));
                fade.Completed += (_, _) =>
                {
                    if (version != transitionVersion) return;
                    StopVisualAnimations(child);
                    canvas.Children.Remove(child);
                    retiring.Remove(child);
                };
                child.BeginAnimation(UIElement.OpacityProperty, fade);
            }
        }

        private void TrackWord(UIElement visual, string text)
        {
            activeWords[visual] = text;
            if (!previousWords.TryGetValue(text, out var positions) || positions.Count == 0) return;
            Point from = positions.Dequeue();
            double x = Canvas.GetLeft(visual), y = Canvas.GetTop(visual);
            if (!double.IsFinite(from.X) || !double.IsFinite(from.Y)) return;
            var duration = TimeSpan.FromMilliseconds(380 / animationSpeed);
            visual.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(from.X, x, duration)
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
            visual.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(from.Y, y, duration)
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
        }

        private readonly List<(ScaleTransform Scale, TranslateTransform Move, bool Accent, bool Letter, int Index)> reactive = new();
        private readonly System.Diagnostics.Stopwatch audioClock = System.Diagnostics.Stopwatch.StartNew();
        private double lastAudio = -1, energy, bass, treble, beat, trend, phase;
        private double intensity = 1, animationSpeed = 1;
        private bool animationsEnabled = true, decorationsEnabled = true, glowEnabled = true;
        private double glowIntensity = 50;
        private bool disposed;

        public void UpdateMotionSettings(LyricsStyleSettings settings)
        {
            double glow = double.IsFinite(settings.GlowIntensity) ? Math.Clamp(settings.GlowIntensity, 0, 100) : 50;
            bool rebuild = animationsEnabled != settings.EnableAnimations || decorationsEnabled != settings.EnableDecorations || glowEnabled != settings.EnableGlow || glowIntensity != glow;
            glowEnabled = settings.EnableGlow;
            glowIntensity = glow;
            animationsEnabled = settings.EnableAnimations;
            decorationsEnabled = settings.EnableDecorations;
            intensity = double.IsFinite(settings.AnimationIntensity) ? Math.Clamp(settings.AnimationIntensity, 0, 3) : 1;
            animationSpeed = double.IsFinite(settings.AnimationSpeed) ? Math.Clamp(settings.AnimationSpeed, .1, 5) : 1;
            if (rebuild && !string.IsNullOrWhiteSpace(currentText)) Render(currentText, false);
            if (!animationsEnabled) ResetMotion();
        }

        private static double Unit(double v) => double.IsFinite(v) ? Math.Clamp(v, 0, 1) : 0;
        private static double Smooth(double a, double b, double dt, double tau) => a + (b-a)*(1-Math.Exp(-dt/tau));

        private void RegisterMotion(UIElement element, bool accent, bool letter = false)
        {
            var group = new TransformGroup();
            group.Children.Add(element.RenderTransform);
            var scale = new ScaleTransform(1, 1);
            var move = new TranslateTransform();
            group.Children.Add(scale);
            group.Children.Add(move);
            element.RenderTransform = group;
            reactive.Add((scale, move, accent, letter, reactive.Count));
        }

        public void UpdateAudio(MusicAnalysisInfo music)
        {
            if (disposed) return;
            double now = audioClock.Elapsed.TotalMilliseconds;
            double dt = lastAudio < 0 ? 33 : Math.Clamp(now-lastAudio, 0, 100);
            lastAudio = now;
            if (!animationsEnabled || !music.IsPlaying) { ResetMotion(); return; }
            var mood = SharedMusicMotion.Match(intelligence, music);
            double e = Unit(mood?.Energy ?? music.Energy);
            energy = Smooth(energy,e,dt,140);
            trend = Smooth(trend,e,dt,900);
            bass = Smooth(bass,Unit((mood?.Bass ?? music.Bass)),dt,100);
            treble = Smooth(treble,Unit((mood?.Treble ?? music.Treble)),dt,130);
            beat = Math.Max(Unit((mood?.BeatStrength ?? music.BeatStrength)),beat*Math.Exp(-dt/160));
            double bpm = double.IsFinite((mood?.BPM ?? music.BPM)) && (mood?.BPM ?? music.BPM) >= 40 && (mood?.BPM ?? music.BPM) <= 240 ? (mood?.BPM ?? music.BPM) : 100;
            phase = (phase + dt/1000*bpm/60*2*Math.PI*animationSpeed) % (2*Math.PI);
            double buildup = Math.Max(0,energy-trend);
            foreach (var node in reactive)
            {
                double strength = node.Accent ? 1 : .45;
                double pulse = node.Letter ? 0 : (bass*.035+beat*.045+buildup*.04)*strength*intensity;
                node.Scale.ScaleX = node.Scale.ScaleY = 1 + Math.Min(.18,pulse);
                node.Move.Y = Math.Sin(phase+node.Index*.65)*intensity*(node.Letter ? treble*.8 : energy*1.2);
            }
        }

        private void ResetMotion()
        {
            energy = bass = treble = beat = trend = phase = 0;
            foreach (var node in reactive)
            {
                node.Scale.ScaleX = node.Scale.ScaleY = 1;
                node.Move.X = node.Move.Y = 0;
            }
        }

        private static readonly HashSet<string> CommonWords = new(StringComparer.OrdinalIgnoreCase)
        { "a", "an", "the", "and", "or", "to", "of", "in", "on", "is", "it", "i", "you", "we", "me", "my", "your", "ka", "ki", "ke", "hai", "aur" };

        private enum SemanticMotion { Default, Fall, Rise, Scatter, Burn, Pulse, Run, Fade, Dream, Burst, Wait }

        private static readonly Dictionary<string, SemanticMotion> Meanings = BuildMeanings();

        private static Dictionary<string, SemanticMotion> BuildMeanings()
        {
            var map = new Dictionary<string, SemanticMotion>(StringComparer.OrdinalIgnoreCase);
            void Add(SemanticMotion motion, string words)
            {
                foreach (string word in words.Split(' ')) map[word] = motion;
            }
            Add(SemanticMotion.Fall, "fall falling fell drop dropping girna girte गिरना गिरते");
            Add(SemanticMotion.Rise, "fly flying rise rising soar udna udte उड़ना उड़ते");
            Add(SemanticMotion.Scatter, "break breaking broken shatter shattered toot टूटना टूटे");
            Add(SemanticMotion.Burn, "burn burning fire flame jalna aag आग जलना");
            Add(SemanticMotion.Pulse, "love heart heartbeat pyaar pyar dil ishq प्यार दिल इश्क");
            Add(SemanticMotion.Run, "run running race rush bhaagna दौड़ना");
            Add(SemanticMotion.Fade, "fade fading disappear disappearing vanish");
            Add(SemanticMotion.Dream, "dream dreams dreaming float floating sapna sapne सपना सपने");
            Add(SemanticMotion.Burst, "explode exploding burst explosion");
            Add(SemanticMotion.Wait, "wait waiting rukna intezar इंतजार इंतज़ार");
            return map;
        }

        private static SemanticMotion GetMeaning(string text)
        {
            string token = text.Trim('!', '?', '.', ',', ':', ';', '\"', '\'', '(', ')', '।');
            return Meanings.TryGetValue(token, out var motion) ? motion : SemanticMotion.Default;
        }

        private static void SemanticEntrance(SemanticMotion motion, int index, int count,
            double distance, ref double dx, ref double dy, ref double angle,
            ref double startScale, ref double duration, ref double delay)
        {
            double spread = index - (count - 1) * 0.5;
            switch (motion)
            {
                case SemanticMotion.Fall: dx = 0; dy = -distance; angle = 0; break;
                case SemanticMotion.Rise: dx = 0; dy = distance; angle = 0; duration = 650; break;
                case SemanticMotion.Scatter: dx = Math.Sin(index * 2.4 + 1) * distance; dy = Math.Cos(index * 2.4 + 1) * distance; angle = Math.Sin(index * 2.4 + 1) * 35; duration = 650; break;
                case SemanticMotion.Burn: dx = Math.Sin(index * 2.1) * distance * .2; dy = distance * .7; angle = 0; startScale = .85; duration = 550; break;
                case SemanticMotion.Pulse: dx = dy = angle = 0; startScale = 1.18; duration = 600; break;
                case SemanticMotion.Run: dx = -distance * 1.4; dy = angle = 0; duration = 280; break;
                case SemanticMotion.Fade: dx = dy = angle = 0; startScale = 1; duration = 850; break;
                case SemanticMotion.Dream: dx = Math.Sin(index * .8) * distance * .35; dy = distance * .45; angle = 0; duration = 900; break;
                case SemanticMotion.Burst: dx = spread * distance / Math.Max(1, count * .5); dy = Math.Sin(index * 2.4) * distance; angle = 0; startScale = 1.35; duration = 550; break;
                case SemanticMotion.Wait: dx = dy = angle = 0; startScale = .95; delay += 180 + index * 35; duration = 800; break;
            }
        }

        private readonly string[] fonts =
        {
            "Segoe UI",
            "Segoe UI Black",
            "Georgia",
            "Arial",
            "Segoe UI Semibold"
        };

        private Color baseColor = Colors.White;

        private Color accentColor =
            Color.FromRgb(255, 52, 105);

        private double baseFontSize = 48;

        private AnimationIntelligenceContext? intelligence;
        public void UpdateIntelligence(AnimationIntelligenceContext context) => intelligence = context;
        private AnalyzedLyricWord? SemanticWord(string line, int index) =>
            intelligence?.Lyrics.Text == line && index >= 0 && index < intelligence.Lyrics.Words.Count
                ? intelligence.Lyrics.Words[index] : null;
        private string currentText = "";

        public KineticTypographyEngine(Canvas canvas)
        {
            this.canvas = canvas;
            canvas.SizeChanged += OnSizeChanged;
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!disposed && !string.IsNullOrWhiteSpace(currentText)) Render(currentText, false);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            canvas.SizeChanged -= OnSizeChanged;
            Clear();
        }

        // Update lyrics font size and primary color

        public void UpdateStyle(
            Color color, double fontSize)
        {
            if (baseColor == color &&
                baseFontSize == fontSize)
            {
                return;
            }

            baseColor = color;

            baseFontSize = double.IsFinite(fontSize) ? Math.Clamp(fontSize, 8, 180) : 48;

            if (!string.IsNullOrWhiteSpace(currentText))
            {
                Render(currentText, false);
            }
        }

        // Update automatic music theme accent

        public void UpdateAccent(Color color)
        {
            if (accentColor == color)
                return;

            accentColor = color;

            if (!string.IsNullOrWhiteSpace(currentText))
            {
                Render(currentText, false);
            }
        }

        // Render kinetic typography

        public void Render(
            string text, bool animate = true)
        {
            if (disposed) return;
            text ??= "";
            animate = animate && animationsEnabled;
            if (animate && text == currentText && activeWords.Count > 0) return;
            bool transition = animate && !string.IsNullOrWhiteSpace(text) &&
                !string.IsNullOrWhiteSpace(currentText) && activeWords.Count > 0;
            currentText = text;
            if (transition) BeginTransition(); else ClearVisuals();

            if (string.IsNullOrWhiteSpace(text))
                return;

            double width = canvas.ActualWidth;

            double height = canvas.ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            string[] words = text.Split(
                new[] { ' ', '\t', '\n', '\r' },
                StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
                return;


            var rows =
                new List<List<TextBlock>>();

            var row = new List<TextBlock>();

            double maxWidth = width * 0.78;

            double rowWidth = 0;

            double spacing = Math.Clamp(baseFontSize * 0.28, 4, 50);

            Color accent = accentColor;
            int emphasisIndex = 0;
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < words.Length; i++)
            {
                string token = words[i].Trim('!', '?', '.', ',', ':', ';', '\"');
                double score = CommonWords.Contains(token) ? -5 : Math.Min(token.Length, 12);
                if (GetMeaning(words[i]) != SemanticMotion.Default) score += 8;
                if (i == words.Length - 1) score += 0.5;
                var semantic = SemanticWord(text, i);
                if (semantic != null) score = semantic.Importance * 20 + (semantic.IsEmphasized ? 10 : 0);
                if (score > bestScore) { bestScore = score; emphasisIndex = i; }
            }

            // Choose a deterministic composition without changing lyric order.
            var meaning = GetMeaning(words[emphasisIndex]);
            if (intelligence?.Lyrics.Text == text)
                meaning = intelligence.Lyrics.PrimaryAction switch
                {
                    LyricAction.Falling => SemanticMotion.Fall,
                    LyricAction.Rising => SemanticMotion.Rise,
                    LyricAction.Breaking => SemanticMotion.Scatter,
                    LyricAction.Burning => SemanticMotion.Burn,
                    LyricAction.Connecting => SemanticMotion.Pulse,
                    LyricAction.Running => SemanticMotion.Run,
                    LyricAction.Fading => SemanticMotion.Fade,
                    LyricAction.Floating => SemanticMotion.Dream,
                    LyricAction.Exploding => SemanticMotion.Burst,
                    LyricAction.Waiting => SemanticMotion.Wait,
                    _ => meaning
                };
            bool diagonal = meaning == SemanticMotion.Fall || meaning == SemanticMotion.Rise || meaning == SemanticMotion.Run;
            bool stacked = words.Length >= 3 && words.Length <= 12 && !diagonal;
            bool cinematic = meaning == SemanticMotion.Dream || meaning == SemanticMotion.Fade || meaning == SemanticMotion.Wait;
            double rowGap = baseFontSize * (cinematic ? .48 : .35);
            double layoutWidth = maxWidth * (diagonal ? .76 : 1);
            if (cinematic) spacing *= 1.15;

            // Create individual lyric words

            for (int i = 0; i < words.Length; i++)
            {
                bool highlight =
                    i == emphasisIndex;

                double size = highlight
                    ? baseFontSize * (stacked ? 1.85 : 1.35)
                    : baseFontSize *
                        (CommonWords.Contains(words[i]) ? 0.78 : 0.95);

                var word = new TextBlock
                {
                    Text = words[i],

                    FontSize = size,

                    FontFamily = new FontFamily(
                        highlight ? fonts[1] : cinematic ? fonts[2] : fonts[0]),

                    FontWeight = highlight
                        ? FontWeights.Black
                        : FontWeights.SemiBold,

                    Foreground = new SolidColorBrush(
                        highlight ? accent : baseColor),

                    RenderTransformOrigin =
                        new Point(0.5, 0.5),

                    Effect = glowEnabled && glowIntensity > 0 ? new DropShadowEffect
                    {
                        Color = Colors.Black,

                        BlurRadius = Math.Clamp(glowIntensity * .36, 0, 36),

                        ShadowDepth = 2,

                        Opacity = 0.85,
                        RenderingBias = RenderingBias.Performance
                    } : null
                };

                word.Measure(new Size(
                    double.PositiveInfinity,
                    double.PositiveInfinity));

                // Prevent very long words from
                // exceeding the available layout area

                if (word.DesiredSize.Width > layoutWidth)
                {
                    word.FontSize *=
                        layoutWidth / word.DesiredSize.Width;

                    word.Measure(new Size(
                        double.PositiveInfinity,
                        double.PositiveInfinity));
                }

                double wordWidth =
                    word.DesiredSize.Width + spacing;

                // Wrap words into multiple rows

                if ((rowWidth + word.DesiredSize.Width > layoutWidth || (stacked && highlight)) &&
                    row.Count > 0)
                {
                    rows.Add(row);

                    row = new List<TextBlock>();

                    rowWidth = 0;
                }

                row.Add(word);

                rowWidth += wordWidth;
                if (stacked && highlight)
                {
                    rows.Add(row);
                    row = new List<TextBlock>();
                    rowWidth = 0;
                }
            }

            if (row.Count > 0)
                rows.Add(row);

            // Calculate total typography height

            double totalHeight = 0;

            foreach (var line in rows)
            {
                totalHeight += GetRowHeight(line)
                    + rowGap;
            }

            // Scale down unusually long lyrics

            double layoutScale = Math.Min(
                1,
                height * 0.64 /
                Math.Max(1, totalHeight));

            double y =
                (height - (totalHeight - rowGap) * layoutScale) / 2;

            int animationIndex = 0;
            int animatedCharacters = 0;
            int rowIndex = 0;

            // Position and animate each word

            foreach (var line in rows)
            {
                double lineWidth = 0;

                foreach (var word in line)
                {
                    lineWidth +=
                        word.DesiredSize.Width + spacing;
                }

                lineWidth -= spacing;

                double x =
                    (width - lineWidth * layoutScale) / 2;

                if (diagonal && rows.Count > 1)
                {
                    double t = rowIndex / (double)(rows.Count - 1) - .5;
                    double direction = meaning == SemanticMotion.Rise ? -1 : 1;
                    x += direction * t * width * .16;
                    x = Math.Clamp(x, width * .05, Math.Max(width * .05, width * .95 - lineWidth * layoutScale));
                }
                double lineHeight =
                    GetRowHeight(line);

                foreach (var word in line)
                {
                    double angle = 0;

                    var scale = new ScaleTransform(
                        layoutScale,
                        layoutScale);

                    var rotation =
                        new RotateTransform(angle);

                    var translation =
                        new TranslateTransform();

                    var transforms =
                        new TransformGroup();

                    transforms.Children.Add(scale);

                    transforms.Children.Add(rotation);

                    transforms.Children.Add(translation);

                    word.RenderTransform = transforms;

                    double wordWidth =
                        word.DesiredSize.Width;

                    double wordHeight =
                        word.DesiredSize.Height;

                    Canvas.SetLeft(
                        word,
                        x - wordWidth *
                        (1 - layoutScale) / 2);

                    Canvas.SetTop(
                        word,
                        y +
                        (lineHeight * layoutScale -
                        wordHeight) / 2);

                    bool split = animate && CanSplit(word.Text) &&
                        animatedCharacters + word.Text.Length <= 120;
                    if (split)
                    {
                        AddAnimatedLetters(word, animationIndex, layoutScale);
                        animatedCharacters += word.Text.Length;
                    }
                    else { canvas.Children.Add(word); RegisterMotion(word, word.FontWeight == FontWeights.Black); TrackWord(word, word.Text); }

                    if (animate && !split)
                    {
                        AnimateWord(
                            word,
                            scale,
                            translation,
                            animationIndex,
                            layoutScale);
                    }

                    x +=
                        (wordWidth + spacing) *
                        layoutScale;

                    animationIndex++;
                }

                y +=
                    (lineHeight +
                    rowGap) *
                    layoutScale;
                rowIndex++;
            }

            // Keep hearts for romantic lyrics rather than every composition.
            if (!decorationsEnabled || !Array.Exists(words, w => GetMeaning(w) == SemanticMotion.Pulse)) return;

            AddHeart(
                width * 0.13,
                height * 0.32,
                baseFontSize * 0.45,
                accent,
                -15, animate);

            AddHeart(
                width * 0.84,
                height * 0.65,
                baseFontSize * 0.65,
                accent,
                15, animate);
        }

        // Keep complex scripts and shaped glyph clusters intact.
        private static bool CanSplit(string text)
        {
            if (text.Length < 2 || text.Length > 24) return false;
            foreach (char c in text)
                if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                      (c >= '0' && c <= '9'))) return false;
            return true;
        }

        private void AddAnimatedLetters(TextBlock word, int index, double layoutScale)
        {
            double width = word.DesiredSize.Width;
            double height = word.DesiredSize.Height;
            var group = new Canvas
            {
                Width = width, Height = height,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(layoutScale, layoutScale),
                Effect = word.Effect
            };
            Canvas.SetLeft(group, Canvas.GetLeft(word));
            Canvas.SetTop(group, Canvas.GetTop(word));
            var letters = new List<TextBlock>();
            double total = 0;
            foreach (char c in word.Text)
            {
                var letter = new TextBlock
                {
                    Text = c.ToString(), FontFamily = word.FontFamily,
                    FontSize = word.FontSize, FontWeight = word.FontWeight,
                    Foreground = word.Foreground,
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                letter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                total += letter.DesiredSize.Width;
                letters.Add(letter);
            }
            // Normalize advances to the measured original word width.
            double ratio = width / Math.Max(1, total);
            double x = 0;
            for (int i = 0; i < letters.Count; i++)
            {
                var letter = letters[i];
                double advance = letter.DesiredSize.Width * ratio;
                Canvas.SetLeft(letter, x + (advance - letter.DesiredSize.Width) / 2);
                Canvas.SetTop(letter, (height - letter.DesiredSize.Height) / 2);
                x += advance;
                var scale = new ScaleTransform(ratio, 1);
                var rotate = new RotateTransform();
                var move = new TranslateTransform();
                var transforms = new TransformGroup();
                transforms.Children.Add(scale);
                transforms.Children.Add(rotate);
                transforms.Children.Add(move);
                letter.RenderTransform = transforms;
                group.Children.Add(letter);
                RegisterMotion(letter, false, true);
                double delay = Math.Min(index * 45, 350) + i * 24;
                double distance = Math.Clamp(word.FontSize * 0.65, 10, 55);
                int mode = index % 4;
                double dx = mode == 2 ? Math.Sin(i * 2.4 + index) * distance : 0;
                double dy = mode == 0 ? distance : mode == 1 ?
                    Math.Sin(i * 0.9) * distance : mode == 2 ?
                    Math.Cos(i * 2.4 + index) * distance : -distance;
                double angle = mode == 2 ? Math.Sin(i * 2.4) * 28 : 0;
                double startScale = .72, duration = 420;
                var meaning = GetMeaning(word.Text);
                SemanticEntrance(meaning, i, letters.Count, distance, ref dx, ref dy,
                    ref angle, ref startScale, ref duration, ref delay);
                AnimateLetterProperty(letter, UIElement.OpacityProperty, 0, 1, delay,
                    meaning == SemanticMotion.Fade || meaning == SemanticMotion.Wait ? duration : 240);
                AnimateLetterProperty(move, TranslateTransform.XProperty, dx, 0, delay, duration);
                AnimateLetterProperty(move, TranslateTransform.YProperty, dy, 0, delay, duration);
                AnimateLetterProperty(rotate, RotateTransform.AngleProperty, angle, 0, delay, duration);
                AnimateLetterProperty(scale, ScaleTransform.ScaleXProperty,
                    ratio * startScale, ratio, delay, duration, true);
                AnimateLetterProperty(scale, ScaleTransform.ScaleYProperty,
                    startScale, 1, delay, duration, true);
            }
            canvas.Children.Add(group);
            RegisterMotion(group, word.FontWeight == FontWeights.Black);
            TrackWord(group, word.Text);
        }

        private void AnimateLetterProperty(DependencyObject target,
            DependencyProperty property, double from, double to,
            double delay, double duration, bool elastic = false)
        {
            target.SetValue(property, from);
            var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(duration / animationSpeed))
            {
                BeginTime = TimeSpan.FromMilliseconds(delay / animationSpeed),
                EasingFunction = elastic ? (IEasingFunction)new BackEase
                { Amplitude = 0.35, EasingMode = EasingMode.EaseOut } :
                    new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            if (target is UIElement element) element.BeginAnimation(property, animation);
            else if (target is Animatable animatable) animatable.BeginAnimation(property, animation);
        }

        // Calculate maximum height of a row

        private static double GetRowHeight(
            List<TextBlock> row)
        {
            double height = 0;

            foreach (var word in row)
            {
                height = Math.Max(
                    height,
                    word.DesiredSize.Height);
            }

            return height;
        }

        // Individual word entrance animations

        private void AnimateWord(
            TextBlock word,
            ScaleTransform scale,
            TranslateTransform translation,
            int index,
            double targetScale)
        {
            var meaning = GetMeaning(word.Text);
            if (meaning != SemanticMotion.Default)
            {
                double dx = 0, dy = 0, angle = 0, startScale = .9, duration = 450;
                double semanticDelay = Math.Min(index * 45, 350);
                SemanticEntrance(meaning, 0, 1, Math.Clamp(word.FontSize * .65, 10, 55),
                    ref dx, ref dy, ref angle, ref startScale, ref duration, ref semanticDelay);
                AnimateLetterProperty(word, UIElement.OpacityProperty, 0, 1, semanticDelay, duration);
                AnimateLetterProperty(translation, TranslateTransform.XProperty, dx, 0, semanticDelay, duration);
                AnimateLetterProperty(translation, TranslateTransform.YProperty, dy, 0, semanticDelay, duration);
                AnimateLetterProperty(scale, ScaleTransform.ScaleXProperty, targetScale * startScale, targetScale, semanticDelay, duration);
                AnimateLetterProperty(scale, ScaleTransform.ScaleYProperty, targetScale * startScale, targetScale, semanticDelay, duration);
                return;
            }

            TimeSpan delay =
                TimeSpan.FromMilliseconds(
                    Math.Min(index * 45, 350) / animationSpeed);

            // Fade animation

            var fade = new DoubleAnimation
            {
                From = 0,

                To = 1,

                Duration =
                    TimeSpan.FromMilliseconds(300 / animationSpeed),

                BeginTime = delay
            };

            // Zoom animation

            var zoom = new DoubleAnimation
            {
                From = targetScale * (index % 3 == 0 ? 0.72 : 0.90),

                To = targetScale,

                Duration =
                    TimeSpan.FromMilliseconds(450 / animationSpeed),

                BeginTime = delay,

                EasingFunction = new BackEase
                {
                    Amplitude = 0.4,

                    EasingMode =
                        EasingMode.EaseOut
                }
            };

            // Slide animation

            var slide = new DoubleAnimation
            {
                From = index % 3 == 0 ? 25 : index % 3 == 1 ? -18 : 0,

                To = 0,

                Duration =
                    TimeSpan.FromMilliseconds(400 / animationSpeed),

                BeginTime = delay,

                EasingFunction = new QuadraticEase
                {
                    EasingMode =
                        EasingMode.EaseOut
                }
            };

            word.Opacity = 0;

            word.BeginAnimation(
                UIElement.OpacityProperty,
                fade);

            scale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                zoom);

            scale.BeginAnimation(
                ScaleTransform.ScaleYProperty,
                zoom);

            translation.BeginAnimation(
                TranslateTransform.YProperty,
                slide);
        }

        // Create animated decorative hearts

        private void AddHeart(
            double x,
            double y,
            double size,
            Color color,
            double angle, bool animate)
        {
            var heart = new TextBlock
            {
                Text = "♥",

                FontSize = size,

                FontFamily =
                    new FontFamily("Segoe UI Symbol"),

                Foreground =
                    new SolidColorBrush(color),

                RenderTransformOrigin =
                    new Point(0.5, 0.5)
            };

            var scale =
                new ScaleTransform(1, 1);

            var transforms =
                new TransformGroup();

            transforms.Children.Add(scale);

            transforms.Children.Add(
                new RotateTransform(angle));

            heart.RenderTransform = transforms;

            Canvas.SetLeft(heart, x);

            Canvas.SetTop(heart, y);

            canvas.Children.Add(heart);
            RegisterMotion(heart, true);

            if (!animate) return;

            // Continuous heart pulse animation

            var pulse = new DoubleAnimation
            {
                From = 0.85,

                To = 1.15,

                Duration =
                    TimeSpan.FromMilliseconds(850 / animationSpeed),

                AutoReverse = true,

                RepeatBehavior =
                    RepeatBehavior.Forever,

                EasingFunction = new SineEase
                {
                    EasingMode =
                        EasingMode.EaseInOut
                }
            };

            scale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                pulse);

            scale.BeginAnimation(
                ScaleTransform.ScaleYProperty,
                pulse);
        }

        private static void StopVisualAnimations(UIElement child)
        {
            child.BeginAnimation(UIElement.OpacityProperty, null);
            child.BeginAnimation(Canvas.LeftProperty, null);
            child.BeginAnimation(Canvas.TopProperty, null);
            StopTransformAnimations(child.RenderTransform);
            if (child is Panel panel)
                foreach (UIElement nested in panel.Children) StopVisualAnimations(nested);
        }

        private static void StopTransformAnimations(Transform transform)
        {
            if (transform == null || transform.IsFrozen) return;
            if (transform is TransformGroup group)
                foreach (Transform nested in group.Children) StopTransformAnimations(nested);
            else if (transform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
            else if (transform is TranslateTransform move)
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                move.BeginAnimation(TranslateTransform.YProperty, null);
            }
            else if (transform is RotateTransform rotate)
                rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        }

        private void ClearVisuals()
        {
            RemoveRetiring();
            previousWords.Clear();
            activeWords.Clear();
            foreach (UIElement child in canvas.Children) StopVisualAnimations(child);
            canvas.Children.Clear();
            reactive.Clear();
        }

        // Clear all lyrics and decorations

        public void Clear()
        {
            intelligence = null;
            currentText = "";
            ResetMotion();
            lastAudio = -1;
            ClearVisuals();
        }
    }
}