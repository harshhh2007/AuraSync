using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AuraSync
{
    public sealed class DynamicWidgetEngine : Viewbox
    {
        private readonly Canvas surface;

        private readonly SceneObjectType type;

        private readonly Color accent;

        private readonly TextBlock lyricText;

        private readonly TextBlock timerText;

        private readonly Rectangle[] bars =
            new Rectangle[18];

        private readonly ScaleTransform[] barScales =
            new ScaleTransform[18];

        private readonly Ellipse[] dots =
            new Ellipse[3];

        private readonly Line[] routeLines =
            new Line[3];

        private readonly Point[] route =
        {
            new Point(28, 112),
            new Point(100, 72),
            new Point(190, 92),
            new Point(272, 30)
        };

        private readonly Ellipse marker;

        private readonly Ellipse ring;

        private readonly ScaleTransform ringScale =
            new(1, 1);

        private readonly ScaleTransform progressScale =
            new(0, 1);

        private readonly RotateTransform clockRotation =
            new();

        private readonly ScaleTransform contentScale =
            new(1, 1);

        private readonly Canvas content;

        private string currentLyric = "";

        private int lastRevealedCount = -1;

        private double smoothedEnergy;

        private double lastPosition = -1;

        private double beatEnvelope;

        private const double DesignWidth = 320;

        private const double DesignHeight = 160;

        // ==========================================
        // SUPPORTED WIDGETS
        // ==========================================

        public static bool Supports(SceneObjectType type)
        {
            return type switch
            {
                SceneObjectType.MapRoute => true,
                SceneObjectType.MessageBubble => true,
                SceneObjectType.PhoneWidget => true,
                SceneObjectType.Clock => true,
                SceneObjectType.MemoryCard => true,
                SceneObjectType.AudioWave => true,
                SceneObjectType.ProgressBar => true,
                _ => false
            };
        }

        // ==========================================
        // CONSTRUCTOR
        // ==========================================

        public DynamicWidgetEngine(
            SceneObjectPlan plan,
            double width,
            double height)
        {
            type = plan.Type;
            accent = plan.Color;

            Width = Math.Max(1, width);
            Height = Math.Max(1, height);

            Stretch = Stretch.Uniform;

            IsHitTestVisible = false;

            surface = new Canvas
            {
                Width = DesignWidth,
                Height = DesignHeight,
                ClipToBounds = true,
                IsHitTestVisible = false
            };

            Child = surface;

            content = new Canvas
            {
                Width = DesignWidth,
                Height = DesignHeight,
                RenderTransform = contentScale,
                RenderTransformOrigin =
                    new Point(0.5, 0.5)
            };

            surface.Children.Add(content);

            lyricText = new TextBlock
            {
                Width = 272,
                FontSize = 18,
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                MaxHeight = 72,
                ClipToBounds = true
            };

            timerText = new TextBlock
            {
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };

            marker = new Ellipse
            {
                Width = 14,
                Height = 14,
                Fill = Brush(accent),
                Stroke = Brushes.White,
                StrokeThickness = 2
            };

            ring = new Ellipse
            {
                Width = 64,
                Height = 64,
                Stroke = Brush(accent),
                StrokeThickness = 2,
                RenderTransform = ringScale,
                RenderTransformOrigin =
                    new Point(0.5, 0.5)
            };

            Build();
        }

        // ==========================================
        // VISUAL HELPERS
        // ==========================================

        private static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);

            if (brush.CanFreeze)
                brush.Freeze();

            return brush;
        }

        private Color Tint(byte alpha)
        {
            return Color.FromArgb(
                alpha,
                accent.R,
                accent.G,
                accent.B);
        }

        private void Place(
            FrameworkElement element,
            double x,
            double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);

            content.Children.Add(element);
        }

        private Rectangle AddRectangle(
            double x,
            double y,
            double width,
            double height,
            double radius,
            Color color)
        {
            var rectangle = new Rectangle
            {
                Width = width,
                Height = height,
                RadiusX = radius,
                RadiusY = radius,
                Fill = Brush(color)
            };

            Place(rectangle, x, y);

            return rectangle;
        }

        private Ellipse AddCircle(
            double x,
            double y,
            double size,
            Color color)
        {
            var ellipse = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = Brush(color)
            };

            Place(ellipse, x, y);

            return ellipse;
        }

        private Line AddLine(
            double x1,
            double y1,
            double x2,
            double y2,
            Color color,
            double thickness)
        {
            var line = new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,

                Stroke = Brush(color),
                StrokeThickness = thickness,

                StrokeStartLineCap =
                    PenLineCap.Round,

                StrokeEndLineCap =
                    PenLineCap.Round
            };

            content.Children.Add(line);

            return line;
        }

        private TextBlock AddText(
            string text,
            double x,
            double y,
            double size,
            Color color)
        {
            var block = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = Brush(color),
                FontWeight = FontWeights.SemiBold
            };

            Place(block, x, y);

            return block;
        }

        // ==========================================
        // BUILD WIDGET
        // ==========================================

        private void Build()
        {
            AddRectangle(
                4, 4, 312, 152, 28,
                Color.FromRgb(20, 21, 29));

            AddRectangle(
                8, 8, 304, 144, 24,
                Tint(20));

            switch (type)
            {
                case SceneObjectType.MapRoute:
                    BuildMap();
                    break;

                case SceneObjectType.MessageBubble:
                    BuildMessage();
                    break;

                case SceneObjectType.PhoneWidget:
                    BuildPhone();
                    break;

                case SceneObjectType.Clock:
                    BuildClock();
                    break;

                case SceneObjectType.MemoryCard:
                    BuildMemory();
                    break;

                case SceneObjectType.AudioWave:
                    BuildWaveform();
                    break;

                case SceneObjectType.ProgressBar:
                    BuildProgress();
                    break;
            }
        }

        // ==========================================
        // 1. MAP WIDGET
        // ==========================================

        private void BuildMap()
        {
            AddRectangle(
                14, 14, 292, 132, 20,
                Color.FromRgb(29, 47, 42));

            Color road =
                Color.FromRgb(60, 81, 73);

            for (int i = 0; i < 6; i++)
            {
                double x = 25 + i * 50;

                AddLine(
                    x, 20,
                    x + 12, 140,
                    road, 6);
            }

            for (int i = 0; i < 4; i++)
            {
                double y = 32 + i * 32;

                AddLine(
                    20, y,
                    300, y - 12,
                    road, 7);
            }

            for (int i = 0; i < routeLines.Length; i++)
            {
                Point start = route[i];
                Point end = route[i + 1];

                AddLine(
                    start.X,
                    start.Y,
                    end.X,
                    end.Y,
                    Tint(65),
                    5);

                routeLines[i] = AddLine(
                    start.X,
                    start.Y,
                    start.X,
                    start.Y,
                    accent,
                    5);
            }

            AddCircle(
                route[3].X - 10,
                route[3].Y - 10,
                20,
                accent);

            AddCircle(
                route[3].X - 4,
                route[3].Y - 4,
                8,
                Colors.White);

            Place(marker, 21, 105);

            AddRectangle(
                18, 18, 112, 26, 13,
                Color.FromRgb(20, 29, 25));

            AddText(
                "JOURNEY",
                34, 23, 12,
                Colors.White);
        }

        // ==========================================
        // 2. MESSAGE WIDGET
        // ==========================================

        private void BuildMessage()
        {
            AddRectangle(
                18, 16, 108, 30, 15,
                Color.FromRgb(48, 49, 61));

            AddText(
                "Message",
                34, 22, 13,
                Colors.White);

            AddRectangle(
                18, 54, 284, 86, 22,
                Tint(100));

            Place(lyricText, 24, 60);

            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = AddCircle(
                    132 + i * 20,
                    91,
                    9,
                    Colors.White);
            }
        }

        // ==========================================
        // 3. PHONE WIDGET
        // ==========================================

        private void BuildPhone()
        {
            Place(ring, 18, 20);

            AddCircle(
                24, 26, 52,
                Tint(90));

            AddCircle(
                41, 34, 18,
                Colors.White);

            AddRectangle(
                36, 55, 28, 16, 8,
                Colors.White);

            AddText(
                "CALLING",
                96, 23, 13,
                accent);

            AddText(
                "Connecting...",
                96, 44, 22,
                Colors.White);

            AddCircle(
                218, 100, 38,
                Color.FromRgb(239, 68, 68));

            AddCircle(
                266, 100, 38,
                Color.FromRgb(34, 197, 94));

            AddText(
                "×",
                230, 101, 24,
                Colors.White);

            AddText(
                "☎",
                273, 105, 20,
                Colors.White);

            lyricText.Width = 188;
            lyricText.FontSize = 14;
            lyricText.MaxHeight = 44;

            Place(lyricText, 20, 91);
        }

        // ==========================================
        // 4. CLOCK WIDGET
        // ==========================================

        private void BuildClock()
        {
            const double cx = 70;
            const double cy = 80;

            var clock = AddCircle(
                18, 28, 104,
                Color.FromRgb(35, 36, 46));

            clock.Stroke = Brush(accent);
            clock.StrokeThickness = 2;

            for (int i = 0; i < 12; i++)
            {
                double angle =
                    i * Math.PI / 6;

                AddLine(
                    cx + Math.Sin(angle) * 39,
                    cy + Math.Cos(angle) * 39,
                    cx + Math.Sin(angle) * 45,
                    cy + Math.Cos(angle) * 45,
                    Colors.White,
                    2);
            }

            AddLine(
                cx, cy,
                cx + 19, cy - 12,
                Colors.White, 4);

            Line hand = AddLine(
                cx, cy,
                cx, cy - 34,
                accent, 3);

            clockRotation.CenterX = cx;
            clockRotation.CenterY = cy;

            hand.RenderTransform =
                clockRotation;

            AddCircle(
                cx - 4,
                cy - 4,
                8,
                accent);

            AddText(
                "TIME REMAINING",
                142, 38, 12,
                accent);

            timerText.FontSize = 34;

            Place(timerText, 142, 61);
        }

        // ==========================================
        // 5. MEMORY WIDGET
        // ==========================================

        private void BuildMemory()
        {
            AddRectangle(
                18, 16, 284, 34, 12,
                Tint(65));

            AddText(
                "MEMORIES",
                34, 23, 15,
                Colors.White);

            lyricText.FontSize = 20;

            Place(lyricText, 24, 62);
        }

        // ==========================================
        // 6. WAVEFORM WIDGET
        // ==========================================

        private void BuildWaveform()
        {
            AddText(
                "NOW PLAYING",
                22, 16, 12,
                accent);

            for (int i = 0; i < bars.Length; i++)
            {
                Rectangle bar = AddRectangle(
                    20 + i * 16,
                    44,
                    9,
                    94,
                    4.5,
                    accent);

                var scale =
                    new ScaleTransform(1, 0.1);

                bar.RenderTransformOrigin =
                    new Point(0.5, 0.5);

                bar.RenderTransform = scale;

                bars[i] = bar;

                barScales[i] = scale;
            }
        }

        // ==========================================
        // 7. PROGRESS WIDGET
        // ==========================================

        private void BuildProgress()
        {
            AddText(
                "LYRIC PROGRESS",
                22, 20, 12,
                accent);

            Place(timerText, 242, 17);

            AddRectangle(
                22, 64, 276, 13, 6.5,
                Tint(40));

            Rectangle fill = AddRectangle(
                22, 64, 276, 13, 6.5,
                accent);

            fill.RenderTransformOrigin =
                new Point(0, 0.5);

            fill.RenderTransform =
                progressScale;

            lyricText.FontSize = 16;
            lyricText.MaxHeight = 52;

            Place(lyricText, 24, 91);
        }

        // ==========================================
        // LIVE PLAYBACK UPDATE
        // ==========================================

        public void Update(
            LyricTimingFrame timing,
            MusicMoodResult music,
            LyricsStyleSettings settings)
        {
            double position =
                timing.Position.TotalMilliseconds;

            double age = Math.Max(
                0,
                (timing.Position -
                 timing.StartTime).TotalMilliseconds);

            double duration = Math.Max(
                1,
                (timing.EndTime -
                 timing.StartTime).TotalMilliseconds);

            double progress = Math.Clamp(
                age / duration, 0, 1);

            double rawDelta = lastPosition < 0
                ? 0
                : position - lastPosition;

            bool seek =
                rawDelta < 0 ||
                rawDelta > 500;

            double delta = Math.Clamp(
                rawDelta, 0, 100);

            lastPosition = position;

            if (seek)
            {
                beatEnvelope = 0;
                smoothedEnergy = music.Energy;
                lastRevealedCount = -1;
            }

            bool animate =
                settings.EnableAnimations;

            double energy =
                Math.Clamp(music.Energy, 0, 1);

            double smoothing =
                1 - Math.Exp(-delta / 100);

            smoothedEnergy +=
                (energy - smoothedEnergy) *
                smoothing;

            if (music.IsBeat)
            {
                beatEnvelope = Math.Max(
                    beatEnvelope,
                    Math.Clamp(
                        music.BeatStrength, 0, 1));
            }

            if (music.IsDrop)
                beatEnvelope = 1;

            beatEnvelope *=
                Math.Exp(-delta / 180);

            double intensity = Math.Clamp(
                settings.AnimationIntensity *
                music.AnimationIntensity,
                0, 2);

            double time = age / 1000.0;

            double entrance = animate
                ? SmoothStep(
                    Math.Clamp(age / 350, 0, 1))
                : 1;

            double pulse = animate
                ? beatEnvelope * 0.035 * intensity
                : 0;

            contentScale.ScaleX =
                0.88 + entrance * 0.12 + pulse;

            contentScale.ScaleY =
                contentScale.ScaleX;

            switch (type)
            {
                case SceneObjectType.MapRoute:

                    UpdateMap(
                        animate ? progress : 1);

                    break;

                case SceneObjectType.MessageBubble:

                    UpdateMessage(
                        timing,
                        time,
                        animate);

                    break;

                case SceneObjectType.PhoneWidget:

                    UpdatePhone(
                        time,
                        intensity,
                        animate);

                    UpdateLyric(timing, animate);

                    break;

                case SceneObjectType.Clock:

                    UpdateClock(
                        progress,
                        duration - age,
                        animate);

                    break;

                case SceneObjectType.MemoryCard:

                    UpdateLyric(timing, animate);

                    break;

                case SceneObjectType.AudioWave:

                    UpdateWaveform(
                        music,
                        time,
                        intensity,
                        animate);

                    break;

                case SceneObjectType.ProgressBar:

                    progressScale.ScaleX =
                        progress;

                    UpdateTimer(duration - age);

                    UpdateLyric(timing, animate);

                    break;
            }
        }

        // ==========================================
        // ROUTE ANIMATION
        // ==========================================

        private void UpdateMap(double progress)
        {
            double segmentProgress =
                progress * routeLines.Length;

            Point markerPosition = route[0];

            for (int i = 0; i < routeLines.Length; i++)
            {
                double p = Math.Clamp(
                    segmentProgress - i,
                    0, 1);

                Point start = route[i];
                Point end = route[i + 1];

                double x =
                    start.X + (end.X - start.X) * p;

                double y =
                    start.Y + (end.Y - start.Y) * p;

                routeLines[i].X2 = x;
                routeLines[i].Y2 = y;

                routeLines[i].Opacity =
                    p > 0 ? 1 : 0;

                if (p > 0)
                {
                    markerPosition =
                        new Point(x, y);
                }
            }

            Canvas.SetLeft(
                marker,
                markerPosition.X - marker.Width / 2);

            Canvas.SetTop(
                marker,
                markerPosition.Y - marker.Height / 2);
        }

        // ==========================================
        // MESSAGE ANIMATION
        // ==========================================

        private void UpdateMessage(
            LyricTimingFrame timing,
            double time,
            bool animate)
        {
            UpdateLyric(timing, animate);

            bool typing =
                animate &&
                timing.RevealedWordCount == 0;

            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].Opacity = typing
                    ? 0.3 + 0.7 *
                        (
                            0.5 + 0.5 *
                            Math.Sin(time * 7 - i)
                        )
                    : 0;
            }
        }

        // ==========================================
        // PHONE ANIMATION
        // ==========================================

        private void UpdatePhone(
            double time,
            double intensity,
            bool animate)
        {
            double cycle = animate
                ? (time * 1.4) % 1
                : 0;

            double scale =
                1 + cycle * 0.35 +
                (animate
                    ? beatEnvelope * 0.12 * intensity
                    : 0);

            ringScale.ScaleX = scale;
            ringScale.ScaleY = scale;

            ring.Opacity = animate
                ? 0.8 * (1 - cycle)
                : 0.5;
        }

        // ==========================================
        // CLOCK ANIMATION
        // ==========================================

        private void UpdateClock(
            double progress,
            double remaining,
            bool animate)
        {
            clockRotation.Angle =
                animate ? progress * 360 : 0;

            UpdateTimer(remaining);
        }

        private void UpdateTimer(double remaining)
        {
            int seconds = (int)Math.Ceiling(
                Math.Max(0, remaining) / 1000);

            string value =
                (seconds / 60).ToString(
                    CultureInfo.InvariantCulture) +
                ":" +
                (seconds % 60).ToString("00");

            if (timerText.Text != value)
                timerText.Text = value;
        }

        // ==========================================
        // MUSIC REACTIVE WAVEFORM
        // ==========================================

        private void UpdateWaveform(
            MusicMoodResult music,
            double time,
            double intensity,
            bool animate)
        {
            for (int i = 0; i < bars.Length; i++)
            {
                double frequencyEnergy;

                if (i < 6)
                    frequencyEnergy = music.Bass;
                else if (i < 12)
                    frequencyEnergy = music.Mid;
                else
                    frequencyEnergy = music.Treble;

                frequencyEnergy = Math.Clamp(
                    frequencyEnergy, 0, 1);

                double oscillation =
                    0.55 + 0.45 *
                    Math.Sin(
                        time * (5 + i * 0.35) +
                        i * 1.4);

                double height = animate
                    ? 0.08 +
                        frequencyEnergy *
                        oscillation * 0.7 +
                        smoothedEnergy * 0.2 +
                        beatEnvelope * 0.1 * intensity
                    : 0.35;

                barScales[i].ScaleY =
                    Math.Clamp(height, 0.08, 1);

                bars[i].Opacity =
                    0.45 +
                    barScales[i].ScaleY * 0.55;
            }
        }

        // ==========================================
        // WORD SYNCHRONIZATION
        // ==========================================

        private void UpdateLyric(
            LyricTimingFrame timing,
            bool animate)
        {
            if (currentLyric != timing.CurrentLyric)
            {
                currentLyric = timing.CurrentLyric;

                lastRevealedCount = -1;
            }

            int count = animate
                ? Math.Clamp(
                    timing.RevealedWordCount,
                    0,
                    timing.Words.Count)
                : timing.Words.Count;

            if (count == lastRevealedCount)
                return;

            lastRevealedCount = count;

            if (!animate)
            {
                lyricText.Text = currentLyric;
                return;
            }

            if (count == 0)
            {
                lyricText.Text = "";
                return;
            }

            var words = new string[count];

            for (int i = 0; i < count; i++)
            {
                words[i] = timing.Words[i].Text;
            }

            lyricText.Text =
                string.Join(" ", words);
        }

        private static double SmoothStep(double value)
        {
            value = Math.Clamp(value, 0, 1);

            return value * value *
                (3 - 2 * value);
        }
    }
}