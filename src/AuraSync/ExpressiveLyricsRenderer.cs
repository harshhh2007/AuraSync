using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace AuraSync
{
    public class ExpressiveLyricsRenderer : ILyricsRenderer
    {
        private readonly Canvas canvas;

        private LyricsStyleSettings settings = new();

        private AnimationIntelligenceContext? intelligence;
        private LyricAnalysisResult? Semantic => intelligence?.Lyrics.Text == currentText ? intelligence.Lyrics : null;
        public void UpdateIntelligence(AnimationIntelligenceContext context) => intelligence = context;
        private string currentText = "";
        private string nextText = "";

        private FrameworkElement? activeVisual;

        private ScaleTransform? audioScale;

        private TranslateTransform? floatingTransform;

        private TextBlock? emojiVisual;

        private double phase;
        private double smoothedEnergy;

        public LyricsStyle Style { get; }

        public ExpressiveLyricsRenderer(
            Canvas canvas,
            LyricsStyle style)
        {
            this.canvas = canvas;
            Style = style;
        }

        public void UpdateSettings(
            LyricsStyleSettings settings)
        {
            this.settings = settings;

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
            currentText = currentLyric;
            nextText = nextLyric;

            canvas.Children.Clear();

            activeVisual = null;
            audioScale = null;
            floatingTransform = null;
            emojiVisual = null;

            if (string.IsNullOrWhiteSpace(currentLyric))
                return;

            if (canvas.ActualWidth <= 0 ||
                canvas.ActualHeight <= 0)
                return;

            FrameworkElement visual = Style switch
            {
                LyricsStyle.EmojiLyrics =>
                    BuildEmojiLyrics(currentLyric),

                LyricsStyle.FloatingCards =>
                    BuildFloatingCards(currentLyric),

                LyricsStyle.ChatBubble =>
                    BuildChatBubble(currentLyric),

                _ => BuildEmojiLyrics(currentLyric)
            };

            activeVisual = visual;

            PlaceVisual(visual);

            if (animate && settings.EnableAnimations)
            {
                AnimateEntrance(visual);
            }
        }

        // Shared text creation

        private TextBlock CreateText(
            string text,
            double size,
            Color color,
            FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,

                FontSize = Math.Max(8, size),

                FontFamily =
                    new FontFamily(settings.FontFamily),

                FontWeight = weight,

                Foreground =
                    new SolidColorBrush(color),

                TextAlignment =
                    TextAlignment.Center,

                TextWrapping =
                    TextWrapping.Wrap,

                MaxWidth =
                    Math.Max(
                        50,
                        canvas.ActualWidth * 0.7),

                HorizontalAlignment =
                    HorizontalAlignment.Center,

                RenderTransformOrigin =
                    new Point(0.5, 0.5)
            };
        }

        private StackPanel CreatePanel()
        {
            return new StackPanel
            {
                Orientation =
                    Orientation.Vertical,

                MaxWidth = Math.Max(
                    50,
                    canvas.ActualWidth * 0.8),

                HorizontalAlignment =
                    HorizontalAlignment.Center
            };
        }

        private SolidColorBrush CreateAccentBrush(
            byte opacity)
        {
            Color accent = settings.AccentColor;

            return new SolidColorBrush(
                Color.FromArgb(
                    opacity,
                    accent.R,
                    accent.G,
                    accent.B));
        }

        private void ApplyGlow(
            FrameworkElement element)
        {
            if (!settings.EnableGlow)
                return;

            element.Effect = new DropShadowEffect
            {
                Color = settings.AccentColor,

                BlurRadius = Math.Clamp(
                    settings.GlowIntensity * 0.5,
                    0, 50),

                ShadowDepth = 0,

                Opacity = 0.5
            };
        }

        // Select symbols based on lyric keywords

        private string SelectEmoji(string lyric)
        {
            if (Semantic is { } analysis)
            {
                if (analysis.Emotion == LyricEmotion.Heartbreak) return "💔";
                return analysis.PrimaryConcept switch
                {
                    VisualConcept.BrokenHeart => "💔", VisualConcept.Heart => "❤️",
                    VisualConcept.Stars or VisualConcept.Dreams or VisualConcept.Sky => "✨",
                    VisualConcept.Moon => "🌙", VisualConcept.Sun => "☀️",
                    VisualConcept.Fire => "🔥", VisualConcept.Rain => "🌧",
                    VisualConcept.Ocean => "🌊", VisualConcept.Travel or VisualConcept.Location => "📍",
                    VisualConcept.PhoneCall => "📞", VisualConcept.Message => "💬",
                    VisualConcept.Time => "🕒", VisualConcept.Flowers => "🌸",
                    VisualConcept.Music or VisualConcept.Dance => "🎶", VisualConcept.Tears => "😢",
                    _ => analysis.Emotion switch { LyricEmotion.Happy => "😊", LyricEmotion.Sad or LyricEmotion.Lonely => "😢", LyricEmotion.Romantic => "❤️", _ => "✦" }
                };
            }
            string text = lyric.ToLowerInvariant();

            if (text.Contains("love") ||
                text.Contains("heart") ||
                text.Contains("pyaar") ||
                text.Contains("pyar") ||
                text.Contains("ishq") ||
                text.Contains("dil"))
            {
                return "❤️";
            }

            if (text.Contains("sad") ||
                text.Contains("cry") ||
                text.Contains("tears") ||
                text.Contains("broken") ||
                text.Contains("alone") ||
                text.Contains("dard"))
            {
                return "💔";
            }

            if (text.Contains("night") ||
                text.Contains("moon") ||
                text.Contains("raat") ||
                text.Contains("chaand"))
            {
                return "🌙";
            }

            if (text.Contains("star") ||
                text.Contains("dream") ||
                text.Contains("sky") ||
                text.Contains("sapna"))
            {
                return "✨";
            }

            if (text.Contains("fire") ||
                text.Contains("burn") ||
                text.Contains("heat"))
            {
                return "🔥";
            }

            if (text.Contains("rain") ||
                text.Contains("baarish"))
            {
                return "🌧";
            }

            if (text.Contains("dance") ||
                text.Contains("party"))
            {
                return "🎶";
            }

            if (text.Contains("happy") ||
                text.Contains("smile") ||
                text.Contains("khushi"))
            {
                return "😊";
            }

            return "✦";
        }

        // STYLE 11 — EMOJI LYRICS

        private FrameworkElement BuildEmojiLyrics(
            string text)
        {
            var panel = CreatePanel();

            double size =
                Math.Max(12, settings.FontSize);

            if (settings.EnableDecorations)
            {
                emojiVisual = new TextBlock
                {
                    Text = SelectEmoji(text),

                    FontFamily =
                        new FontFamily(
                            "Segoe UI Emoji"),

                    FontSize = size * 1.25,

                    Foreground =
                        new SolidColorBrush(
                            settings.AccentColor),

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    Margin =
                        new Thickness(0, 0, 0, 12),

                    RenderTransformOrigin =
                        new Point(0.5, 0.5),

                    RenderTransform =
                        new ScaleTransform(1, 1)
                };

                ApplyGlow(emojiVisual);

                panel.Children.Add(emojiVisual);
            }

            var words = text.Split(
                new[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);

            var wrap = new WrapPanel
            {
                HorizontalAlignment =
                    HorizontalAlignment.Center,

                MaxWidth =
                    canvas.ActualWidth * 0.75
            };

            for (int i = 0; i < words.Length; i++)
            {
                bool highlight =
                    Semantic is { } analysis && analysis.Words.Count == words.Length
                    ? analysis.Words[i].IsEmphasized
                    : i == words.Length - 1 || words[i].Length >= 6;

                var word = CreateText(
                    words[i],

                    size * (highlight ? 1.2 : 0.85),

                    highlight
                        ? settings.AccentColor
                        : settings.TextColor,

                    highlight
                        ? FontWeights.Bold
                        : FontWeights.Medium);

                word.Margin =
                    new Thickness(7, 3, 7, 3);

                wrap.Children.Add(word);
            }

            panel.Children.Add(wrap);

            if (settings.EnableDecorations)
            {
                var decoration = CreateText(
                    "✧    ✦    ✧",
                    size * 0.45,
                    settings.AccentColor,
                    FontWeights.Normal);

                decoration.Margin =
                    new Thickness(0, 12, 0, 0);

                panel.Children.Add(decoration);
            }

            AddNextLyric(panel);

            return panel;
        }

        // STYLE 12 — FLOATING CARDS

        private FrameworkElement BuildFloatingCards(
            string text)
        {
            var panel = CreatePanel();

            double size =
                Math.Max(12, settings.FontSize);

            var content = new StackPanel
            {
                Orientation =
                    Orientation.Vertical
            };

            if (settings.EnableDecorations)
            {
                var heading = CreateText(
                    Semantic?.PrimaryConcept switch { VisualConcept.Memories => "MEMORIES", VisualConcept.Travel or VisualConcept.Location => "JOURNEY", VisualConcept.Time => "TIME", _ => "♫  NOW PLAYING" },
                    size * 0.28,
                    settings.AccentColor,
                    FontWeights.SemiBold);

                heading.Margin =
                    new Thickness(0, 0, 0, 12);

                content.Children.Add(heading);
            }

            var lyric = CreateText(
                text,
                size,
                settings.TextColor,
                FontWeights.Bold);

            content.Children.Add(lyric);

            var card = new Border
            {
                Background =
                    new SolidColorBrush(
                        Color.FromArgb(
                            235, 20, 20, 30)),

                BorderBrush =
                    CreateAccentBrush(180),

                BorderThickness =
                    new Thickness(1),

                CornerRadius =
                    new CornerRadius(20),

                Padding =
                    new Thickness(30, 22, 30, 22),

                Child = content,

                Margin =
                    new Thickness(15),

                RenderTransformOrigin =
                    new Point(0.5, 0.5),

                RenderTransform =
                    new RotateTransform(
                        -4 * settings.RotationIntensity)
            };

            ApplyGlow(card);

            panel.Children.Add(card);

            if (settings.ShowNextLyric &&
                !string.IsNullOrWhiteSpace(nextText))
            {
                var next = CreateText(
                    nextText,
                    size * 0.48,
                    settings.TextColor,
                    FontWeights.Normal);

                next.Opacity = 0.65;

                var nextCard = new Border
                {
                    Background =
                        CreateAccentBrush(55),

                    BorderBrush =
                        CreateAccentBrush(100),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(14),

                    Padding =
                        new Thickness(22, 12, 22, 12),

                    Child = next,

                    HorizontalAlignment =
                        HorizontalAlignment.Right,

                    Margin =
                        new Thickness(35, 8, 0, 0),

                    RenderTransformOrigin =
                        new Point(0.5, 0.5),

                    RenderTransform =
                        new RotateTransform(
                            4 * settings.RotationIntensity)
                };

                panel.Children.Add(nextCard);
            }

            return panel;
        }

        // STYLE 13 — CHAT BUBBLE

        private FrameworkElement BuildChatBubble(
            string text)
        {
            double size =
                Math.Max(12, settings.FontSize);

            var panel = CreatePanel();

            panel.MinWidth = Math.Min(
                canvas.ActualWidth * 0.75,
                size * 8);

            var current = CreateText(
                text,
                size * 0.85,
                settings.TextColor,
                FontWeights.SemiBold);

            current.TextAlignment =
                TextAlignment.Left;

            var currentBubble = new Border
            {
                Background =
                    new SolidColorBrush(
                        Color.FromArgb(
                            235, 35, 35, 45)),

                BorderBrush =
                    CreateAccentBrush(100),

                BorderThickness =
                    new Thickness(1),

                CornerRadius =
                    new CornerRadius(
                        22, 22, 22, 5),

                Padding =
                    new Thickness(22, 14, 22, 14),

                Child = current,

                HorizontalAlignment =
                    HorizontalAlignment.Left,

                Margin =
                    new Thickness(0, 0, 35, 12)
            };

            ApplyGlow(currentBubble);

            panel.Children.Add(currentBubble);

            if (settings.ShowNextLyric &&
                !string.IsNullOrWhiteSpace(nextText))
            {
                var next = CreateText(
                    nextText,
                    size * 0.65,
                    settings.TextColor,
                    FontWeights.Medium);

                next.TextAlignment =
                    TextAlignment.Right;

                var nextBubble = new Border
                {
                    Background =
                        CreateAccentBrush(120),

                    BorderBrush =
                        CreateAccentBrush(200),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(
                            22, 22, 5, 22),

                    Padding =
                        new Thickness(22, 14, 22, 14),

                    Child = next,

                    HorizontalAlignment =
                        HorizontalAlignment.Right,

                    Margin =
                        new Thickness(35, 0, 0, 12),

                    Opacity = 0.65
                };

                panel.Children.Add(nextBubble);
            }

            if (settings.EnableDecorations)
            {
                var typing = CreateText(
                    Semantic?.PrimaryConcept == VisualConcept.PhoneCall ? "☎" : "●  ●  ●",
                    size * 0.25,
                    settings.AccentColor,
                    FontWeights.Normal);

                var typingBubble = new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromArgb(
                                180, 30, 30, 40)),

                    CornerRadius =
                        new CornerRadius(15),

                    Padding =
                        new Thickness(15, 8, 15, 8),

                    Child = typing,

                    HorizontalAlignment =
                        HorizontalAlignment.Left
                };

                panel.Children.Add(typingBubble);
            }

            return panel;
        }

        private void AddNextLyric(
            StackPanel panel)
        {
            if (!settings.ShowNextLyric ||
                string.IsNullOrWhiteSpace(nextText))
                return;

            var next = CreateText(
                nextText,
                settings.FontSize * 0.42,
                settings.TextColor,
                FontWeights.Normal);

            next.Opacity = 0.4;

            next.Margin =
                new Thickness(0, 18, 0, 0);

            panel.Children.Add(next);
        }

        // Positioning and screen fitting

        private void PlaceVisual(
            FrameworkElement visual)
        {
            double width = canvas.ActualWidth;
            double height = canvas.ActualHeight;

            visual.Measure(new Size(
                width * 0.85,
                double.PositiveInfinity));

            double w = visual.DesiredSize.Width;
            double h = visual.DesiredSize.Height;

            double fit = Math.Min(
                1,
                Math.Min(
                    width * 0.85 / Math.Max(1, w),
                    height * 0.8 / Math.Max(1, h)));

            visual.LayoutTransform =
                new ScaleTransform(fit, fit);

            visual.Measure(new Size(
                double.PositiveInfinity,
                double.PositiveInfinity));

            w = visual.DesiredSize.Width;
            h = visual.DesiredSize.Height;

            audioScale =
                new ScaleTransform(1, 1);

            floatingTransform =
                new TranslateTransform();

            var transforms =
                new TransformGroup();

            transforms.Children.Add(audioScale);

            transforms.Children.Add(
                floatingTransform);

            visual.RenderTransform = transforms;

            visual.RenderTransformOrigin =
                new Point(0.5, 0.5);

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
        }

        // Entrance animation

        private void AnimateEntrance(
            FrameworkElement visual)
        {
            double speed = Math.Clamp(
                settings.AnimationSpeed * SharedMusicMotion.Speed(intelligence),
                0.1, 5);

            double intensity = Math.Clamp(
                settings.AnimationIntensity * SharedMusicMotion.Intensity(intelligence),
                0, 3);

            double duration = Style switch
            {
                LyricsStyle.EmojiLyrics => 350,

                LyricsStyle.FloatingCards => 550,

                LyricsStyle.ChatBubble => 280,

                _ => 350
            };

            var motion = StyleEntranceMotion.Create(Style, Semantic, intelligence, intensity);
            duration *= motion.DurationFactor;

            var fade = new DoubleAnimation
            {
                From = 0,
                To = 1,

                Duration =
                    TimeSpan.FromMilliseconds(
                        duration / speed),

                EasingFunction =
                    new QuadraticEase
                    {
                        EasingMode =
                            EasingMode.EaseOut
                    }
            };

            if (visual.RenderTransform is TransformGroup entranceGroup)
            {
                var entranceScale = new ScaleTransform(1, 1);
                var entranceMove = new TranslateTransform();
                entranceGroup.Children.Add(entranceScale);
                entranceGroup.Children.Add(entranceMove);
                double ms = duration / speed;
                entranceScale.BeginAnimation(ScaleTransform.ScaleXProperty, motion.Animate(motion.Scale, 1, ms, motion.Spring));
                entranceScale.BeginAnimation(ScaleTransform.ScaleYProperty, motion.Animate(motion.Scale, 1, ms, motion.Spring));
                entranceMove.BeginAnimation(TranslateTransform.XProperty, motion.Animate(motion.X, 0, ms));
                entranceMove.BeginAnimation(TranslateTransform.YProperty, motion.Animate(motion.Y, 0, ms));
            }

            visual.BeginAnimation(
                UIElement.OpacityProperty,
                fade);


        }

        // Live music-reactive animations

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (activeVisual == null ||
                audioScale == null)
                return;

            var mood = SharedMusicMotion.Match(intelligence, music);
            if (!settings.EnableAnimations || mood?.HasAudioSignal == false ||
                !music.IsPlaying)
            {
                smoothedEnergy = 0;
                audioScale.ScaleX = 1;
                audioScale.ScaleY = 1;

                if (floatingTransform != null)
                {
                    floatingTransform.X = 0;
                    floatingTransform.Y = 0;
                }

                if (emojiVisual?.RenderTransform
                    is ScaleTransform idleEmoji)
                {
                    idleEmoji.ScaleX = 1;
                    idleEmoji.ScaleY = 1;
                }

                return;
            }

            double energy =
                SharedMusicMotion.Unit(mood?.Energy ?? music.Energy);

            double beat =
                SharedMusicMotion.Unit(mood?.BeatStrength ?? music.BeatStrength);

            double intensity =
                Math.Clamp(
                    settings.AnimationIntensity * SharedMusicMotion.Intensity(intelligence),
                    0, 3);

            double speed =
                Math.Clamp(
                    settings.AnimationSpeed * SharedMusicMotion.Speed(intelligence),
                    0.1, 5);

            smoothedEnergy +=
                (energy - smoothedEnergy) * 0.2;

            phase = (phase + 0.08 * speed) % (2 * Math.PI);

            double pulse = Style switch
            {
                LyricsStyle.EmojiLyrics =>
                    beat * 0.06,

                LyricsStyle.FloatingCards =>
                    smoothedEnergy * 0.035,

                LyricsStyle.ChatBubble =>
                    beat * 0.025,

                _ => 0
            };

            double accent = mood?.IsDrop == true ? 0.035 : mood?.IsBuildUp == true ? 0.015 : 0;
            double scale = 1 + Math.Clamp((pulse + accent) * intensity, 0, 0.22);

            audioScale.ScaleX = scale;
            audioScale.ScaleY = scale;

            if (Style == LyricsStyle.FloatingCards &&
                floatingTransform != null)
            {
                floatingTransform.Y =
                    Math.Sin(phase) *
                    8 *
                    intensity *
                    smoothedEnergy;
            }

            if (Style == LyricsStyle.EmojiLyrics &&
                emojiVisual?.RenderTransform
                    is ScaleTransform emojiScale)
            {
                double emojiPulse =
                    1 + beat * 0.25 * intensity;

                emojiScale.ScaleX = emojiPulse;
                emojiScale.ScaleY = emojiPulse;
            }
        }

        public void Clear()
        {
            intelligence = null;
            currentText = "";
            nextText = "";

            activeVisual = null;
            audioScale = null;
            floatingTransform = null;
            emojiVisual = null;

            smoothedEnergy = 0;
            phase = 0;

            canvas.Children.Clear();
        }

        public void Dispose()
        {
            Clear();
        }
    }
}