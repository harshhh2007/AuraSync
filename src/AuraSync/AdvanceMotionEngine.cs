using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AuraSync
{
    public enum MotionDirection
    {
        Left,
        Right,
        Top,
        Bottom,
        Center
    }

    public sealed class MotionTransforms
    {
        public ScaleTransform Scale { get; } =
            new ScaleTransform(1, 1);

        public RotateTransform Rotation { get; } =
            new RotateTransform();

        public TranslateTransform Translation { get; } =
            new TranslateTransform();

        public TransformGroup Group { get; } =
            new TransformGroup();

        public MotionTransforms()
        {
            Group.Children.Add(Scale);

            Group.Children.Add(Rotation);

            Group.Children.Add(Translation);
        }
    }

    public sealed class AdvancedMotionEngine
    {
        public double Speed { get; set; } = 1;

        public double Intensity { get; set; } = 1;

        public bool EnableAnimations { get; set; } = true;

        public bool EnableMotionBlur { get; set; } = true;

        private static readonly DependencyProperty
            MotionTransformsProperty =
                DependencyProperty.RegisterAttached(
                    "MotionTransforms",
                    typeof(MotionTransforms),
                    typeof(AdvancedMotionEngine),
                    new PropertyMetadata(null));

        // Attach reusable transforms to an element.

        public MotionTransforms Prepare(
            FrameworkElement element)
        {
            if (element.GetValue(MotionTransformsProperty)
                is MotionTransforms existing &&
                ReferenceEquals(
                    element.RenderTransform,
                    existing.Group))
            {
                return existing;
            }

            var transforms = new MotionTransforms();

            element.RenderTransformOrigin =
                new Point(0.5, 0.5);

            element.RenderTransform =
                transforms.Group;

            element.SetValue(
                MotionTransformsProperty,
                transforms);

            return transforms;
        }

        private double SafeSpeed =>
            Math.Clamp(Speed, 0.1, 5);

        private double SafeIntensity =>
            Math.Clamp(Intensity, 0, 3);

        private Duration GetDuration(double milliseconds)
        {
            return new Duration(
                TimeSpan.FromMilliseconds(
                    Math.Max(1, milliseconds) /
                    SafeSpeed));
        }

        private TimeSpan GetDelay(double milliseconds)
        {
            return TimeSpan.FromMilliseconds(
                Math.Max(0, milliseconds) /
                SafeSpeed);
        }

        // Smooth animation helper.

        private void AnimateValue(
            Animatable target,
            DependencyProperty property,
            double to,
            double duration = 400,
            double delay = 0,
            IEasingFunction? easing = null,
            double? from = null)
        {
            double start =
                from ??
                (double)target.GetValue(property);

            target.BeginAnimation(property, null);

            target.SetValue(property, to);

            if (!EnableAnimations)
                return;

            var animation = new DoubleAnimation
            {
                From = start,

                To = to,

                Duration = GetDuration(duration),

                BeginTime = GetDelay(delay),

                FillBehavior = FillBehavior.Stop,

                EasingFunction =
                    easing ?? new CubicEase
                    {
                        EasingMode =
                            EasingMode.EaseOut
                    }
            };

            if (delay > 0)
            {
                target.SetValue(property, start);

                animation.Completed += (_, _) =>
                {
                    target.SetValue(property, to);
                };
            }

            target.BeginAnimation(
                property,
                animation,
                HandoffBehavior.SnapshotAndReplace);
        }

        // Opacity animation.

        public void Fade(
            FrameworkElement element,
            double from,
            double to,
            double duration = 350,
            double delay = 0)
        {
            from = Math.Clamp(from, 0, 1);

            to = Math.Clamp(to, 0, 1);

            element.BeginAnimation(
                UIElement.OpacityProperty,
                null);

            if (!EnableAnimations)
            {
                element.Opacity = to;
                return;
            }

            element.Opacity = from;

            var animation = new DoubleAnimation
            {
                From = from,

                To = to,

                Duration = GetDuration(duration),

                BeginTime = GetDelay(delay),

                FillBehavior = FillBehavior.HoldEnd,

                EasingFunction = new CubicEase
                {
                    EasingMode =
                        EasingMode.EaseOut
                }
            };

            element.BeginAnimation(
                UIElement.OpacityProperty,
                animation);
        }

        // Spring easing with controlled overshoot.

        public IEasingFunction CreateSpring(
            double amplitude = 0.6)
        {
            return new BackEase
            {
                Amplitude =
                    Math.Clamp(amplitude, 0, 2),

                EasingMode =
                    EasingMode.EaseOut
            };
        }

        // Smooth entrance animation.

        public void SpringEnter(
            FrameworkElement element,
            MotionDirection direction =
                MotionDirection.Bottom,
            double distance = 60,
            double duration = 650,
            double delay = 0,
            double startScale = 0.75,
            double rotation = 0)
        {
            var motion = Prepare(element);

            distance *= SafeIntensity;

            double x = 0;
            double y = 0;

            switch (direction)
            {
                case MotionDirection.Left:
                    x = -distance;
                    break;

                case MotionDirection.Right:
                    x = distance;
                    break;

                case MotionDirection.Top:
                    y = -distance;
                    break;

                case MotionDirection.Bottom:
                    y = distance;
                    break;
            }

            double scale = Math.Clamp(
                1 - (1 - startScale) *
                SafeIntensity,
                0.1,
                2);

            motion.Translation.X = x;

            motion.Translation.Y = y;

            motion.Scale.ScaleX = scale;

            motion.Scale.ScaleY = scale;

            motion.Rotation.Angle =
                rotation * SafeIntensity;

            Fade(
                element,
                0,
                1,
                duration * 0.65,
                delay);

            AnimateValue(
                motion.Translation,
                TranslateTransform.XProperty,
                0,
                duration,
                delay,
                CreateSpring(),
                x);

            AnimateValue(
                motion.Translation,
                TranslateTransform.YProperty,
                0,
                duration,
                delay,
                CreateSpring(),
                y);

            AnimateValue(
                motion.Scale,
                ScaleTransform.ScaleXProperty,
                1,
                duration,
                delay,
                CreateSpring(0.8),
                scale);

            AnimateValue(
                motion.Scale,
                ScaleTransform.ScaleYProperty,
                1,
                duration,
                delay,
                CreateSpring(0.8),
                scale);

            AnimateValue(
                motion.Rotation,
                RotateTransform.AngleProperty,
                0,
                duration,
                delay,
                CreateSpring(0.3));

            BlurIn(
                element,
                12,
                duration * 0.7,
                delay);
        }

        // Animate a word into the composition.

        public void RevealWord(
            FrameworkElement word,
            int index,
            bool emphasized = false,
            double stagger = 75)
        {
            MotionDirection direction =
                (index % 4) switch
                {
                    0 => MotionDirection.Bottom,

                    1 => MotionDirection.Left,

                    2 => MotionDirection.Top,

                    _ => MotionDirection.Right
                };

            SpringEnter(
                word,

                direction,

                emphasized ? 85 : 40,

                emphasized ? 700 : 450,

                index * stagger,

                emphasized ? 0.35 : 0.85,

                emphasized ? -8 : 0);
        }

        // Move a persistent element.

        public void MoveTo(
            FrameworkElement element,
            double x,
            double y,
            double duration = 500,
            bool spring = true)
        {
            var motion = Prepare(element);

            IEasingFunction easing =
                spring
                    ? CreateSpring()
                    : new CubicEase
                    {
                        EasingMode =
                            EasingMode.EaseInOut
                    };

            AnimateValue(
                motion.Translation,
                TranslateTransform.XProperty,
                x,
                duration,
                0,
                easing);

            AnimateValue(
                motion.Translation,
                TranslateTransform.YProperty,
                y,
                duration,
                0,
                easing);
        }

        // Animate scale without recreating the element.

        public void ScaleTo(
            FrameworkElement element,
            double scale,
            double duration = 400)
        {
            var motion = Prepare(element);

            scale = Math.Max(0.05, scale);

            AnimateValue(
                motion.Scale,
                ScaleTransform.ScaleXProperty,
                scale,
                duration,
                0,
                CreateSpring());

            AnimateValue(
                motion.Scale,
                ScaleTransform.ScaleYProperty,
                scale,
                duration,
                0,
                CreateSpring());
        }

        // Smooth rotation.

        public void RotateTo(
            FrameworkElement element,
            double angle,
            double duration = 500)
        {
            var motion = Prepare(element);

            AnimateValue(
                motion.Rotation,
                RotateTransform.AngleProperty,
                angle,
                duration,
                0,
                CreateSpring(0.3));
        }

        // Animate movement along a curved path.

        public void FollowCurve(
            FrameworkElement element,
            Point start,
            Point control1,
            Point control2,
            Point end,
            double duration = 800)
        {
            var motion = Prepare(element);

            motion.Translation.BeginAnimation(
                TranslateTransform.XProperty,
                null);

            motion.Translation.BeginAnimation(
                TranslateTransform.YProperty,
                null);

            motion.Translation.X = end.X;

            motion.Translation.Y = end.Y;

            if (!EnableAnimations)
                return;

            var figure = new PathFigure
            {
                StartPoint = start,

                IsClosed = false
            };

            figure.Segments.Add(
                new BezierSegment(
                    control1,
                    control2,
                    end,
                    true));

            var geometry = new PathGeometry();

            geometry.Figures.Add(figure);

            var animationX =
                new DoubleAnimationUsingPath
                {
                    PathGeometry = geometry,

                    Source =
                        PathAnimationSource.X,

                    Duration =
                        GetDuration(duration),

                    FillBehavior =
                        FillBehavior.Stop
                };

            var animationY =
                new DoubleAnimationUsingPath
                {
                    PathGeometry = geometry,

                    Source =
                        PathAnimationSource.Y,

                    Duration =
                        GetDuration(duration),

                    FillBehavior =
                        FillBehavior.Stop
                };

            motion.Translation.BeginAnimation(
                TranslateTransform.XProperty,
                animationX);

            motion.Translation.BeginAnimation(
                TranslateTransform.YProperty,
                animationY);
        }

        // Beat-driven pulse.

        public void BeatPulse(
            FrameworkElement element,
            double strength,
            double amount = 0.15,
            double duration = 280)
        {
            if (!EnableAnimations)
                return;

            var motion = Prepare(element);

            strength = Math.Clamp(
                strength, 0, 1);

            double peak =
                1 + strength *
                amount * SafeIntensity;

            double currentX =
                motion.Scale.ScaleX;

            double currentY =
                motion.Scale.ScaleY;

            DoubleAnimationUsingKeyFrames
                CreatePulse(double start)
            {
                var animation =
                    new DoubleAnimationUsingKeyFrames
                    {
                        Duration =
                            GetDuration(duration),

                        FillBehavior =
                            FillBehavior.Stop
                    };

                animation.KeyFrames.Add(
                    new LinearDoubleKeyFrame(
                        start,
                        KeyTime.FromPercent(0)));

                animation.KeyFrames.Add(
                    new EasingDoubleKeyFrame(
                        peak,
                        KeyTime.FromPercent(0.25),
                        new CubicEase
                        {
                            EasingMode =
                                EasingMode.EaseOut
                        }));

                animation.KeyFrames.Add(
                    new EasingDoubleKeyFrame(
                        1,
                        KeyTime.FromPercent(1),
                        new CubicEase
                        {
                            EasingMode =
                                EasingMode.EaseOut
                        }));

                return animation;
            }

            motion.Scale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                null);

            motion.Scale.BeginAnimation(
                ScaleTransform.ScaleYProperty,
                null);

            motion.Scale.ScaleX = 1;

            motion.Scale.ScaleY = 1;

            motion.Scale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                CreatePulse(currentX));

            motion.Scale.BeginAnimation(
                ScaleTransform.ScaleYProperty,
                CreatePulse(currentY));
        }

        // Continuous floating movement.

        public void Float(
            FrameworkElement element,
            double distance = 10,
            double duration = 1800)
        {
            if (!EnableAnimations)
                return;

            var motion = Prepare(element);

            double movement =
                distance * SafeIntensity;

            var animation = new DoubleAnimation
            {
                From = -movement,

                To = movement,

                Duration = GetDuration(duration),

                AutoReverse = true,

                RepeatBehavior =
                    RepeatBehavior.Forever,

                EasingFunction = new SineEase
                {
                    EasingMode =
                        EasingMode.EaseInOut
                }
            };

            motion.Translation.BeginAnimation(
                TranslateTransform.YProperty,
                animation);
        }

        // Smooth blur reveal.

        public void BlurIn(
            FrameworkElement element,
            double radius = 12,
            double duration = 350,
            double delay = 0)
        {
            if (!EnableAnimations ||
                !EnableMotionBlur)
                return;

            // Preserve existing glow and shadow effects.
            // Use a separate wrapper for combined effects.

            if (element.Effect != null)
                return;

            var blur = new BlurEffect
            {
                Radius = Math.Clamp(
                    radius * SafeIntensity,
                    0, 40),

                RenderingBias =
                    RenderingBias.Performance
            };

            element.Effect = blur;

            var animation = new DoubleAnimation
            {
                From = blur.Radius,

                To = 0,

                Duration = GetDuration(duration),

                BeginTime = GetDelay(delay),

                FillBehavior = FillBehavior.Stop,

                EasingFunction = new CubicEase
                {
                    EasingMode =
                        EasingMode.EaseOut
                }
            };

            animation.Completed += (_, _) =>
            {
                if (ReferenceEquals(
                    element.Effect, blur))
                {
                    element.Effect = null;
                }
            };

            blur.BeginAnimation(
                BlurEffect.RadiusProperty,
                animation);
        }

        // Morph a widget's width and height.

        public void MorphWidget(
            Border widget,
            double width,
            double height,
            double cornerRadius,
            double duration = 550)
        {
            double startWidth =
                widget.ActualWidth > 0
                    ? widget.ActualWidth
                    : width;

            double startHeight =
                widget.ActualHeight > 0
                    ? widget.ActualHeight
                    : height;

            widget.BeginAnimation(
                FrameworkElement.WidthProperty,
                null);

            widget.BeginAnimation(
                FrameworkElement.HeightProperty,
                null);

            widget.BeginAnimation(
                Border.CornerRadiusProperty,
                null);

            CornerRadius startRadius =
                widget.CornerRadius;

            widget.Width = Math.Max(1, width);

            widget.Height = Math.Max(1, height);

            widget.CornerRadius =
                new CornerRadius(
                    Math.Max(0, cornerRadius));

            if (!EnableAnimations)
                return;

            var widthAnimation =
                new DoubleAnimation
                {
                    From = startWidth,

                    To = widget.Width,

                    Duration =
                        GetDuration(duration),

                    FillBehavior =
                        FillBehavior.Stop,

                    EasingFunction =
                        CreateSpring(0.35)
                };

            var heightAnimation =
                new DoubleAnimation
                {
                    From = startHeight,

                    To = widget.Height,

                    Duration =
                        GetDuration(duration),

                    FillBehavior =
                        FillBehavior.Stop,

                    EasingFunction =
                        CreateSpring(0.35)
                };

            widget.BeginAnimation(
                FrameworkElement.WidthProperty,
                widthAnimation);

            widget.BeginAnimation(
                FrameworkElement.HeightProperty,
                heightAnimation);

            var radiusAnimation =
                new CornerRadiusMotionAnimation
                {
                    From = startRadius,

                    To = widget.CornerRadius,

                    Duration =
                        GetDuration(duration),

                    FillBehavior =
                        FillBehavior.Stop
                };

            widget.BeginAnimation(
                Border.CornerRadiusProperty,
                radiusAnimation);
        }

        // Progressive constellation connection.

        public void DrawLine(
            Line line,
            Point start,
            Point end,
            double duration = 450,
            double delay = 0)
        {
            line.X1 = start.X;

            line.Y1 = start.Y;

            line.X2 = end.X;

            line.Y2 = end.Y;

            if (!EnableAnimations)
                return;

            line.X2 = start.X;

            line.Y2 = start.Y;

            var xAnimation = new DoubleAnimation
            {
                From = start.X,

                To = end.X,

                Duration = GetDuration(duration),

                BeginTime = GetDelay(delay),

                EasingFunction = new CubicEase
                {
                    EasingMode =
                        EasingMode.EaseOut
                }
            };

            var yAnimation = new DoubleAnimation
            {
                From = start.Y,

                To = end.Y,

                Duration = GetDuration(duration),

                BeginTime = GetDelay(delay),

                EasingFunction = new CubicEase
                {
                    EasingMode =
                        EasingMode.EaseOut
                }
            };

            line.BeginAnimation(
                Line.X2Property,
                xAnimation);

            line.BeginAnimation(
                Line.Y2Property,
                yAnimation);
        }

        // Smooth exit and removal from the canvas.

        public void Exit(
            FrameworkElement element,
            Panel parent,
            MotionDirection direction =
                MotionDirection.Top,
            double distance = 45,
            double duration = 350)
        {
            if (!EnableAnimations)
            {
                parent.Children.Remove(element);
                return;
            }

            var motion = Prepare(element);

            double x = motion.Translation.X;

            double y = motion.Translation.Y;

            distance *= SafeIntensity;

            switch (direction)
            {
                case MotionDirection.Left:
                    x -= distance;
                    break;

                case MotionDirection.Right:
                    x += distance;
                    break;

                case MotionDirection.Top:
                    y -= distance;
                    break;

                case MotionDirection.Bottom:
                    y += distance;
                    break;
            }

            MoveTo(
                element,
                x,
                y,
                duration,
                false);

            ScaleTo(
                element,
                0.85,
                duration);

            var fade = new DoubleAnimation
            {
                From = element.Opacity,

                To = 0,

                Duration = GetDuration(duration),

                EasingFunction = new CubicEase
                {
                    EasingMode =
                        EasingMode.EaseIn
                }
            };

            fade.Completed += (_, _) =>
            {
                Stop(element);

                if (parent.Children.Contains(element))
                {
                    parent.Children.Remove(element);
                }
            };

            element.BeginAnimation(
                UIElement.OpacityProperty,
                fade);
        }

        // Stop continuous animations.

        public void Stop(FrameworkElement element)
        {
            element.BeginAnimation(
                UIElement.OpacityProperty,
                null);

            if (element.GetValue(MotionTransformsProperty)
                is MotionTransforms motion)
            {
                motion.Scale.BeginAnimation(
                    ScaleTransform.ScaleXProperty,
                    null);

                motion.Scale.BeginAnimation(
                    ScaleTransform.ScaleYProperty,
                    null);

                motion.Rotation.BeginAnimation(
                    RotateTransform.AngleProperty,
                    null);

                motion.Translation.BeginAnimation(
                    TranslateTransform.XProperty,
                    null);

                motion.Translation.BeginAnimation(
                    TranslateTransform.YProperty,
                    null);
            }

            if (element.Effect is BlurEffect blur)
            {
                blur.BeginAnimation(
                    BlurEffect.RadiusProperty,
                    null);

                element.Effect = null;
            }

            if (element is Border border)
            {
                border.BeginAnimation(
                    FrameworkElement.WidthProperty,
                    null);

                border.BeginAnimation(
                    FrameworkElement.HeightProperty,
                    null);

                border.BeginAnimation(
                    Border.CornerRadiusProperty,
                    null);
            }

            if (element is Line line)
            {
                line.BeginAnimation(
                    Line.X2Property,
                    null);

                line.BeginAnimation(
                    Line.Y2Property,
                    null);
            }
        }
    }

    // WPF does not include a built-in
    // CornerRadiusAnimation class.

    public sealed class CornerRadiusMotionAnimation
        : AnimationTimeline
    {
        public static readonly DependencyProperty
            FromProperty =
                DependencyProperty.Register(
                    nameof(From),
                    typeof(CornerRadius),
                    typeof(CornerRadiusMotionAnimation),
                    new PropertyMetadata(
                        new CornerRadius(0)));

        public static readonly DependencyProperty
            ToProperty =
                DependencyProperty.Register(
                    nameof(To),
                    typeof(CornerRadius),
                    typeof(CornerRadiusMotionAnimation),
                    new PropertyMetadata(
                        new CornerRadius(0)));

        public CornerRadius From
        {
            get => (CornerRadius)GetValue(FromProperty);

            set => SetValue(FromProperty, value);
        }

        public CornerRadius To
        {
            get => (CornerRadius)GetValue(ToProperty);

            set => SetValue(ToProperty, value);
        }

        public override Type TargetPropertyType =>
            typeof(CornerRadius);

        protected override Freezable CreateInstanceCore()
        {
            return new CornerRadiusMotionAnimation();
        }

        public override object GetCurrentValue(
            object defaultOriginValue,
            object defaultDestinationValue,
            AnimationClock animationClock)
        {
            double progress =
                animationClock.CurrentProgress ?? 0;

            progress =
                1 - Math.Pow(1 - progress, 3);

            double Interpolate(double a, double b)
            {
                return a + (b - a) * progress;
            }

            return new CornerRadius(
                Interpolate(
                    From.TopLeft,
                    To.TopLeft),

                Interpolate(
                    From.TopRight,
                    To.TopRight),

                Interpolate(
                    From.BottomRight,
                    To.BottomRight),

                Interpolate(
                    From.BottomLeft,
                    To.BottomLeft));
        }
    }
}