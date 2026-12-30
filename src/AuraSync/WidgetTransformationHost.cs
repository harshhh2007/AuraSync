using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync
{
    // Retains the outer visual while exchanging its inner widget content.
    public sealed class WidgetTransformationHost : Grid
    {
        private readonly Border shell;
        private readonly Grid content;
        private readonly SolidColorBrush background;
        private DynamicWidgetEngine active;
        private DynamicWidgetEngine? outgoing;
        private Rect from, to;
        private Color fromColor, toColor;
        private double fromRadius, toRadius;
        private double fromOpacity, toOpacity, duration;
        private double delay, revealDuration;
        private bool transforming;
        public SceneObjectType WidgetType { get; private set; }
        public bool IsTransforming => transforming;

        public WidgetTransformationHost(SceneObjectPlan plan, Rect bounds)
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            WidgetType = plan.Type;
            background = new SolidColorBrush(Tint(plan.Color));
            shell = new Border { Background = background,
                CornerRadius = new CornerRadius(Radius(plan.Type)) };
            Children.Add(shell);
            content = new Grid { Margin = new Thickness(3) };
            Children.Add(content);
            active = CreateContent(plan);
            content.Children.Add(active);
            to = bounds;
            toOpacity = Math.Clamp(plan.Opacity, 0, 1);
            delay = Math.Max(0, plan.DelayMilliseconds);
            revealDuration = Math.Max(80, plan.DurationMilliseconds);
            ApplyBounds(bounds);
            Opacity = 0;
        }

        private static DynamicWidgetEngine CreateContent(SceneObjectPlan plan)
        {
            var widget = new DynamicWidgetEngine(plan, 320, 160);
            widget.Width = double.NaN;
            widget.Height = double.NaN;
            widget.HorizontalAlignment = HorizontalAlignment.Stretch;
            widget.VerticalAlignment = VerticalAlignment.Stretch;
            return widget;
        }

        public void TransformTo(SceneObjectPlan plan, Rect bounds,
            double milliseconds)
        {
            // Interrupt an unfinished transition without accumulating visuals.
            if (outgoing != null) content.Children.Remove(outgoing);
            outgoing = active;
            outgoing.Opacity = 1;
            active = CreateContent(plan);
            active.Opacity = 0;
            content.Children.Add(active);
            from = new Rect(Canvas.GetLeft(this), Canvas.GetTop(this), Width, Height);
            to = bounds;
            fromColor = background.Color;
            toColor = Tint(plan.Color);
            fromRadius = shell.CornerRadius.TopLeft;
            toRadius = Radius(plan.Type);
            fromOpacity = Opacity;
            toOpacity = Math.Clamp(plan.Opacity, 0, 1);
            duration = Math.Max(1, milliseconds);
            WidgetType = plan.Type;
            transforming = true;
        }

        public void Update(LyricTimingFrame timing, MusicMoodResult music,
            LyricsStyleSettings settings)
        {
            double age = Math.Max(0, (timing.Position - timing.StartTime).TotalMilliseconds);
            active.Update(timing, music, settings);
            if (transforming)
            {
                double p = settings.EnableAnimations ? Math.Clamp(age / duration, 0, 1) : 1;
                double e = p * p * (3 - 2 * p);
                ApplyBounds(new Rect(Lerp(from.X,to.X,e), Lerp(from.Y,to.Y,e),
                    Lerp(from.Width,to.Width,e), Lerp(from.Height,to.Height,e)));
                background.Color = Color.FromArgb(255,
                    (byte)Math.Round(Lerp(fromColor.R,toColor.R,e)),
                    (byte)Math.Round(Lerp(fromColor.G,toColor.G,e)),
                    (byte)Math.Round(Lerp(fromColor.B,toColor.B,e)));
                shell.CornerRadius = new CornerRadius(Lerp(fromRadius,toRadius,e));
                active.Opacity = e;
                if (outgoing != null) outgoing.Opacity = 1-e;
                Opacity = Lerp(fromOpacity,toOpacity,e);
                if (p >= 1)
                {
                    if (outgoing != null) content.Children.Remove(outgoing);
                    outgoing = null;
                    transforming = false;
                    delay = 0;
                    revealDuration = 1;
                }
                return;
            }
            double speed = Math.Clamp(settings.AnimationSpeed * music.AnimationSpeed, 0.1, 5);
            double progress = settings.EnableAnimations
                ? Math.Clamp((age-delay)/Math.Max(1,revealDuration/speed),0,1) : 1;
            Opacity = toOpacity * (1-Math.Pow(1-progress,3));
        }

        private void ApplyBounds(Rect bounds)
        {
            Canvas.SetLeft(this,bounds.X);
            Canvas.SetTop(this,bounds.Y);
            Width = Math.Max(1,bounds.Width);
            Height = Math.Max(1,bounds.Height);
        }
        private static double Lerp(double a,double b,double p) => a+(b-a)*p;
        private static Color Tint(Color c) => Color.FromRgb(
            (byte)(20+c.R*0.18),(byte)(20+c.G*0.18),(byte)(26+c.B*0.18));
        private static double Radius(SceneObjectType type) => type switch
        {
            SceneObjectType.ProgressBar => 30,
            SceneObjectType.MessageBubble => 24,
            SceneObjectType.PhoneWidget => 28,
            SceneObjectType.MapRoute => 16,
            _ => 20
        };
    }
}
