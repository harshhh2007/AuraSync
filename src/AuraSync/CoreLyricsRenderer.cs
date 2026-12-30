using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace AuraSync
{
    public class CoreLyricsRenderer : ILyricsRenderer
    {
        private readonly Canvas canvas;

        private LyricsStyleSettings settings = new();

        private readonly List<TextBlock> karaokeWords = new();

        private AnimationIntelligenceContext? intelligence;
        private LyricAnalysisResult? Semantic => intelligence?.Lyrics.Text == currentText ? intelligence.Lyrics : null;
        public void UpdateIntelligence(AnimationIntelligenceContext context) => intelligence = context;
        private string currentText = "";
        private string nextText = "";

        private FrameworkElement? activeVisual;

        private ScaleTransform? audioScale;

        private double smoothedEnergy;

        public LyricsStyle Style { get; }

        public CoreLyricsRenderer(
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
            karaokeWords.Clear();

            activeVisual = null;
            audioScale = null;

            if (string.IsNullOrWhiteSpace(currentLyric))
                return;

            if (canvas.ActualWidth <= 0 ||
                canvas.ActualHeight <= 0)
                return;

            FrameworkElement visual = Style switch
            {
                LyricsStyle.Cinematic =>
                    BuildCinematic(currentLyric),

                LyricsStyle.Minimalist =>
                    BuildMinimalist(currentLyric),

                LyricsStyle.HipHop =>
                    BuildHipHop(currentLyric),

                LyricsStyle.NeonCyberpunk =>
                    BuildCyberpunk(currentLyric),

                LyricsStyle.DreamyLofi =>
                    BuildLofi(currentLyric),

                LyricsStyle.Karaoke =>
                    BuildKaraoke(currentLyric),

                LyricsStyle.KineticCollage =>
                    BuildCollage(currentLyric),

                _ => BuildMinimalist(currentLyric)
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
            string font,
            Color color,
            FontWeight weight,
            bool italic = false)
        {
            var block = new TextBlock
            {
                Text = text,

                FontSize = Math.Max(8, size),

                FontFamily = new FontFamily(font),

                FontWeight = weight,

                FontStyle = italic
                    ? FontStyles.Italic
                    : FontStyles.Normal,

                Foreground =
                    new SolidColorBrush(color),

                TextAlignment =
                    TextAlignment.Center,

                TextWrapping =
                    TextWrapping.Wrap,

                HorizontalAlignment =
                    HorizontalAlignment.Center,

                MaxWidth =
                    Math.Max(
                        50,
                        canvas.ActualWidth * 0.78),

                Margin = new Thickness(4),

                RenderTransformOrigin =
                    new Point(0.5, 0.5)
            };

            if (settings.EnableGlow)
            {
                block.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,

                    BlurRadius = Math.Clamp(
                        settings.GlowIntensity * 0.4,
                        0, 40),

                    ShadowDepth = 2,

                    Opacity = 0.8
                };
            }

            return block;
        }

        private StackPanel CreatePanel()
        {
            return new StackPanel
            {
                Orientation = Orientation.Vertical,

                HorizontalAlignment =
                    HorizontalAlignment.Center,

                MaxWidth = Math.Max(
                    50,
                    canvas.ActualWidth * 0.8)
            };
        }

        private string[] GetWords(string text)
        {
            return text.Split(
                new[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
        }

        private int MainStart(string[] words)
        {
            int start = Math.Max(0, words.Length - 2);
            if (Semantic is { } analysis && analysis.Words.Count == words.Length)
            {
                for (int i = Math.Max(0, words.Length - 4); i < words.Length; i++)
                    if (analysis.Words[i].IsEmphasized) return i;
            }
            return start;
        }

        private string GetMainWords(string[] words)
        {
            if (words.Length <= 2)
                return string.Join(" ", words);

            return string.Join(
                " ",
                words,
                MainStart(words),
                words.Length - MainStart(words));
        }

        private string GetIntroWords(string[] words)
        {
            if (words.Length <= 2)
                return "";

            return string.Join(
                " ",
                words,
                0,
                MainStart(words));
        }

        private void AddNextLyric(StackPanel panel)
        {
            if (!settings.ShowNextLyric ||
                string.IsNullOrWhiteSpace(nextText))
                return;

            var next = CreateText(
                nextText,
                settings.FontSize * 0.42,
                settings.FontFamily,
                settings.TextColor,
                FontWeights.Normal);

            next.Opacity = 0.35;

            next.Margin =
                new Thickness(0, 18, 0, 0);

            panel.Children.Add(next);
        }

        // STYLE 02 — CINEMATIC

        private FrameworkElement BuildCinematic(
            string text)
        {
            var panel = CreatePanel();

            var words = GetWords(text);

            string intro = GetIntroWords(words);

            string main = GetMainWords(words);

            if (!string.IsNullOrWhiteSpace(intro))
            {
                panel.Children.Add(
                    CreateText(
                        intro.ToUpperInvariant(),
                        settings.FontSize * 0.48,
                        "Georgia",
                        settings.TextColor,
                        FontWeights.Normal));
            }

            panel.Children.Add(
                CreateText(
                    main.ToUpperInvariant(),
                    settings.FontSize * 1.65,
                    "Georgia",
                    settings.AccentColor,
                    FontWeights.Normal));

            if (settings.EnableDecorations)
            {
                panel.Children.Add(new Border
                {
                    Width = settings.FontSize * 3,

                    Height = 1,

                    Background =
                        new SolidColorBrush(
                            settings.AccentColor),

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    Margin =
                        new Thickness(0, 15, 0, 0)
                });
            }

            AddNextLyric(panel);

            return panel;
        }

        // STYLE 03 — MINIMALIST

        private FrameworkElement BuildMinimalist(
            string text)
        {
            var panel = CreatePanel();

            panel.Children.Add(
                CreateText(
                    text,
                    settings.FontSize,
                    settings.FontFamily,
                    settings.TextColor,
                    FontWeights.Medium));

            AddNextLyric(panel);

            return panel;
        }

        // STYLE 04 — HIP-HOP / RAP

        private FrameworkElement BuildHipHop(
            string text)
        {
            var panel = CreatePanel();

            var words = GetWords(text);

            string intro = GetIntroWords(words);

            string main = GetMainWords(words);

            if (!string.IsNullOrWhiteSpace(intro))
            {
                var first = CreateText(
                    intro.ToUpperInvariant(),
                    settings.FontSize * 1.15,
                    "Impact",
                    settings.TextColor,
                    FontWeights.Black);

                first.RenderTransform =
                    new RotateTransform(
                        -5 * settings.RotationIntensity);

                panel.Children.Add(first);
            }

            var mainText = CreateText(
                main.ToUpperInvariant(),
                settings.FontSize * 1.4,
                "Impact",
                Colors.Black,
                FontWeights.Black);

            var highlight = new Border
            {
                Background =
                    new SolidColorBrush(
                        settings.AccentColor),

                Padding =
                    new Thickness(20, 6, 20, 6),

                Margin =
                    new Thickness(10),

                Child = mainText,

                HorizontalAlignment =
                    HorizontalAlignment.Center,

                RenderTransformOrigin =
                    new Point(0.5, 0.5),

                RenderTransform =
                    new RotateTransform(
                        4 * settings.RotationIntensity)
            };

            panel.Children.Add(highlight);

            AddNextLyric(panel);

            return panel;
        }

        // STYLE 05 — NEON CYBERPUNK

        private FrameworkElement BuildCyberpunk(
            string text)
        {
            var panel = CreatePanel();

            var words = GetWords(text);

            string intro = GetIntroWords(words);

            string main = GetMainWords(words);

            if (!string.IsNullOrWhiteSpace(intro))
            {
                panel.Children.Add(
                    CreateText(
                        intro.ToUpperInvariant(),
                        settings.FontSize * 0.6,
                        "Consolas",
                        settings.TextColor,
                        FontWeights.Bold));
            }

            var layers = new Grid();

            var ghost = CreateText(
                main.ToUpperInvariant(),
                settings.FontSize * 1.5,
                "Consolas",
                Color.FromRgb(255, 0, 150),
                FontWeights.Black);

            ghost.Opacity = 0.65;

            ghost.RenderTransform =
                new TranslateTransform(4, 2);

            var front = CreateText(
                main.ToUpperInvariant(),
                settings.FontSize * 1.5,
                "Consolas",
                settings.AccentColor,
                FontWeights.Black);

            if (settings.EnableGlow)
            {
                front.Effect = new DropShadowEffect
                {
                    Color = settings.AccentColor,

                    BlurRadius = Math.Clamp(
                        settings.GlowIntensity * 0.6,
                        0, 60),

                    ShadowDepth = 0,

                    Opacity = 1
                };
            }

            layers.Children.Add(ghost);
            layers.Children.Add(front);

            panel.Children.Add(layers);

            if (settings.EnableDecorations)
            {
                panel.Children.Add(
                    CreateText(
                        "━━  ◇  ━━",
                        settings.FontSize * 0.4,
                        "Consolas",
                        settings.AccentColor,
                        FontWeights.Normal));
            }

            AddNextLyric(panel);

            return panel;
        }

        // STYLE 06 — DREAMY / LOFI

        private FrameworkElement BuildLofi(
            string text)
        {
            var panel = CreatePanel();

            var words = GetWords(text);

            string intro = GetIntroWords(words);

            string main = GetMainWords(words);

            if (settings.EnableDecorations)
            {
                panel.Children.Add(
                    CreateText(
                        "✧       ✦       ✧",
                        settings.FontSize * 0.45,
                        "Segoe UI Symbol",
                        settings.AccentColor,
                        FontWeights.Normal));
            }

            if (!string.IsNullOrWhiteSpace(intro))
            {
                panel.Children.Add(
                    CreateText(
                        intro,
                        settings.FontSize * 0.75,
                        "Georgia",
                        settings.TextColor,
                        FontWeights.Normal,
                        true));
            }

            panel.Children.Add(
                CreateText(
                    main,
                    settings.FontSize * 1.4,
                    "Georgia",
                    settings.AccentColor,
                    FontWeights.Normal,
                    true));

            AddNextLyric(panel);

            return panel;
        }

        // STYLE 07 — KARAOKE

        private FrameworkElement BuildKaraoke(
            string text)
        {
            var panel = CreatePanel();

            var words = GetWords(text);

            var wrap = new WrapPanel
            {
                HorizontalAlignment =
                    HorizontalAlignment.Center,

                MaxWidth = Math.Max(
                    50,
                    canvas.ActualWidth * 0.78)
            };

            foreach (string word in words)
            {
                var block = CreateText(
                    word,
                    settings.FontSize,
                    settings.FontFamily,
                    settings.TextColor,
                    FontWeights.Bold);

                karaokeWords.Add(block);

                wrap.Children.Add(block);
            }

            panel.Children.Add(wrap);

            AddNextLyric(panel);

            return panel;
        }

        // Estimated or actual progress can be
        // supplied by the synchronization engine.

        public void UpdateKaraokeProgress(
            double progress)
        {
            if (Style != LyricsStyle.Karaoke)
                return;

            progress = Math.Clamp(progress, 0, 1);

            int highlighted =
                (int)Math.Floor(
                    karaokeWords.Count * progress);

            for (int i = 0;
                i < karaokeWords.Count;
                i++)
            {
                karaokeWords[i].Foreground =
                    new SolidColorBrush(
                        i < highlighted
                        ? settings.AccentColor
                        : settings.TextColor);
            }
        }

        // STYLE 08 — KINETIC COLLAGE

        private FrameworkElement BuildCollage(
            string text)
        {
            var words = GetWords(text);

            var panel = CreatePanel();

            var wrap = new WrapPanel
            {
                MaxWidth = Math.Max(
                    50,
                    canvas.ActualWidth * 0.75),

                HorizontalAlignment =
                    HorizontalAlignment.Center
            };

            var random =
                new Random(text.GetHashCode());

            for (int i = 0; i < words.Length; i++)
            {
                bool highlight = Semantic is { } analysis && analysis.Words.Count == words.Length
                    ? analysis.Words[i].IsEmphasized : i % 3 == 1;

                double size = settings.FontSize *
                    (highlight
                        ? 1.6
                        : 0.65 +
                          random.NextDouble() * 0.55);

                var block = CreateText(
                    highlight
                        ? words[i].ToUpperInvariant()
                        : words[i],

                    size,

                    i % 2 == 0
                        ? "Georgia"
                        : "Segoe UI Black",

                    highlight
                        ? settings.AccentColor
                        : settings.TextColor,

                    highlight
                        ? FontWeights.Black
                        : FontWeights.Bold,

                    i % 4 == 0);

                block.Margin =
                    new Thickness(10, 8, 10, 8);

                block.RenderTransform =
                    new RotateTransform(
                        random.Next(-12, 13) *
                        settings.RotationIntensity);

                wrap.Children.Add(block);
            }

            panel.Children.Add(wrap);

            if (settings.EnableDecorations)
            {
                panel.Children.Add(
                    CreateText(
                        "✦    ◇    ✦",
                        settings.FontSize * 0.5,
                        "Segoe UI Symbol",
                        settings.AccentColor,
                        FontWeights.Normal));
            }

            AddNextLyric(panel);

            return panel;
        }

        // Screen positioning and automatic fitting

        private void PlaceVisual(
            FrameworkElement visual)
        {
            double width = canvas.ActualWidth;

            double height = canvas.ActualHeight;

            visual.Measure(new Size(
                width * 0.85,
                double.PositiveInfinity));

            double visualWidth =
                visual.DesiredSize.Width;

            double visualHeight =
                visual.DesiredSize.Height;

            double fit = Math.Min(
                1,
                Math.Min(
                    width * 0.85 /
                    Math.Max(1, visualWidth),

                    height * 0.8 /
                    Math.Max(1, visualHeight)));

            var fitScale =
                new ScaleTransform(fit, fit);

            audioScale =
                new ScaleTransform(1, 1);

            var translation =
                new TranslateTransform();

            var transforms =
                new TransformGroup();

            transforms.Children.Add(fitScale);

            transforms.Children.Add(audioScale);

            transforms.Children.Add(translation);

            visual.RenderTransform = transforms;

            visual.RenderTransformOrigin =
                new Point(0.5, 0.5);

            double fittedWidth =
                visualWidth * fit;

            double fittedHeight =
                visualHeight * fit;

            double centerX = Math.Clamp(
                width * settings.PositionX,

                fittedWidth / 2,

                width - fittedWidth / 2);

            double centerY = Math.Clamp(
                height * settings.PositionY,

                fittedHeight / 2,

                height - fittedHeight / 2);

            Canvas.SetLeft(
                visual,
                centerX - visualWidth / 2);

            Canvas.SetTop(
                visual,
                centerY - visualHeight / 2);

            canvas.Children.Add(visual);
        }

        // Style-specific entrance animations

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
                LyricsStyle.HipHop => 180,

                LyricsStyle.NeonCyberpunk => 220,

                LyricsStyle.DreamyLofi => 650,

                LyricsStyle.Cinematic => 600,

                LyricsStyle.KineticCollage => 350,

                _ => 300
            };

            var motion = StyleEntranceMotion.Create(Style, Semantic, intelligence, intensity);
            duration *= motion.DurationFactor;

            var fade = new DoubleAnimation
            {
                From = 0,

                To = 1,

                Duration = TimeSpan.FromMilliseconds(
                    duration / speed),

                EasingFunction = new QuadraticEase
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

            if (visual.RenderTransform
                is not TransformGroup transforms)
                return;

            var translation =
                transforms.Children[2]
                    as TranslateTransform;

            if (translation == null)
                return;

            if (Style == LyricsStyle.NeonCyberpunk)
            {
                var glitch =
                    new DoubleAnimationUsingKeyFrames();

                glitch.Duration =
                    TimeSpan.FromMilliseconds(
                        250 / speed);

                double[] offsets =
                {
                    -12, 8, -5, 4, 0
                };

                for (int i = 0;
                    i < offsets.Length;
                    i++)
                {
                    glitch.KeyFrames.Add(
                        new DiscreteDoubleKeyFrame(
                            offsets[i] * intensity,

                            KeyTime.FromTimeSpan(
                                TimeSpan.FromMilliseconds(
                                    i * 50 / speed))));
                }

                translation.BeginAnimation(
                    TranslateTransform.XProperty,
                    glitch);
            }
        }

        // Live audio-reactive effects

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
                return;
            }

            double target = SharedMusicMotion.Unit(mood?.Energy ?? music.Energy);

            smoothedEnergy +=
                (target - smoothedEnergy) * 0.2;

            double intensity = Math.Clamp(
                settings.AnimationIntensity * SharedMusicMotion.Intensity(intelligence),
                0, 3);

            double pulse = Style switch
            {
                LyricsStyle.HipHop =>
                    SharedMusicMotion.Unit(mood?.BeatStrength ?? music.BeatStrength) * 0.12,

                LyricsStyle.NeonCyberpunk =>
                    smoothedEnergy * 0.025 + SharedMusicMotion.Unit(mood?.Treble ?? music.Treble) * 0.015,

                LyricsStyle.DreamyLofi =>
                    smoothedEnergy * 0.025,

                LyricsStyle.KineticCollage =>
                    SharedMusicMotion.Unit(mood?.Bass ?? music.Bass) * 0.07,

                LyricsStyle.Cinematic => smoothedEnergy * 0.018,
                LyricsStyle.Minimalist => smoothedEnergy * 0.008,
                LyricsStyle.Karaoke => smoothedEnergy * 0.012,
                _ => 0
            };

            double accent = mood?.IsDrop == true ? 0.035 : mood?.IsBuildUp == true ? 0.015 : 0;
            double scale = 1 + Math.Clamp((pulse + accent) * intensity, 0, 0.22);

            audioScale.ScaleX = scale;

            audioScale.ScaleY = scale;
        }

        public void Clear()
        {
            intelligence = null;
            currentText = "";

            nextText = "";

            activeVisual = null;

            audioScale = null;

            smoothedEnergy = 0;

            karaokeWords.Clear();

            canvas.Children.Clear();
        }

        public void Dispose()
        {
            Clear();
        }
    }
}