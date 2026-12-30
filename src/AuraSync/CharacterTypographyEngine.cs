using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync
{
    public sealed class CharacterTypographyEngine
    {
        private sealed class CharacterNode
        {
            public TextBlock Element = null!;

            public ScaleTransform Scale = new(1, 1);

            public RotateTransform Rotation = new();

            public TranslateTransform Translation = new();

            public double Phase;

            public double DirectionX;

            public double DirectionY;
        }

        private readonly List<CharacterNode>
            characters = new();

        private readonly CharacterAnimationPlan plan;

        public Canvas Visual { get; }

        public CharacterTypographyEngine(
            TextBlock template,
            CharacterAnimationPlan animationPlan,
            int seed)
        {
            plan = animationPlan;

            Visual = new Canvas
            {
                Width = Math.Max(
                    1, template.DesiredSize.Width),

                Height = Math.Max(
                    1, template.DesiredSize.Height),

                IsHitTestVisible = false,

                ClipToBounds = false
            };

            BuildCharacters(template, seed);
        }

        public static bool CanAnimate(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (text.Length < 2 || text.Length > 24)
                return false;

            // Preserve complex-script shaping.
            // Unsupported words use normal typography.

            foreach (char character in text)
            {
                if (character > 127)
                    return false;
            }

            return true;
        }

        private void BuildCharacters(
            TextBlock template,
            int seed)
        {
            var random = new Random(seed);

            var enumerator =
                StringInfo.GetTextElementEnumerator(
                    template.Text);

            double positionX = 0;

            while (enumerator.MoveNext())
            {
                string character =
                    enumerator.GetTextElement();

                var text = new TextBlock
                {
                    Text = character,

                    FontFamily = template.FontFamily,

                    FontSize = template.FontSize,

                    FontWeight = template.FontWeight,

                    FontStyle = template.FontStyle,

                    FontStretch = template.FontStretch,

                    Foreground = template.Foreground,

                    IsHitTestVisible = false,

                    Opacity = 0
                };

                text.Measure(
                    new Size(
                        double.PositiveInfinity,
                        double.PositiveInfinity));

                var node = new CharacterNode
                {
                    Element = text,

                    Phase =
                        random.NextDouble() *
                        Math.PI * 2,

                    DirectionX =
                        random.NextDouble() * 2 - 1,

                    DirectionY =
                        random.NextDouble() * 2 - 1
                };

                var transforms =
                    new TransformGroup();

                transforms.Children.Add(node.Scale);

                transforms.Children.Add(node.Rotation);

                transforms.Children.Add(
                    node.Translation);

                text.RenderTransform = transforms;

                text.RenderTransformOrigin =
                    new Point(0.5, 0.5);

                Canvas.SetLeft(text, positionX);

                Canvas.SetTop(
                    text,

                    Math.Max(
                        0,

                        (Visual.Height -
                         text.DesiredSize.Height) / 2));

                positionX += text.DesiredSize.Width;

                Visual.Children.Add(text);

                characters.Add(node);
            }

            Visual.Width = Math.Max(1, positionX);

            Visual.Measure(
                new Size(
                    double.PositiveInfinity,
                    double.PositiveInfinity));
        }

        public void Update(
            double ageMilliseconds,
            double durationMilliseconds,
            MusicMoodResult music,
            LyricsStyleSettings settings,
            double beatEnvelope)
        {
            int count = characters.Count;

            if (count == 0)
                return;

            bool enabled = settings.EnableAnimations;

            double duration = Math.Max(
                1, durationMilliseconds);

            double progress = Math.Clamp(
                ageMilliseconds / duration,
                0, 1);

            double energy = Math.Clamp(
                music.Energy, 0, 1);

            double intensity = Math.Clamp(
                plan.Intensity *
                settings.AnimationIntensity *
                (0.6 + energy * 0.6),
                0, 3);

            double distance = Math.Clamp(
                plan.Distance * intensity,
                0, 120);

            double time =
                Math.Max(0, ageMilliseconds) / 1000;

            double beat = Math.Clamp(
                beatEnvelope, 0, 1);

            for (int i = 0; i < count; i++)
            {
                CharacterNode node = characters[i];

                if (ageMilliseconds < 0)
                {
                    node.Element.Opacity = 0;
                    continue;
                }

                if (!enabled)
                {
                    Apply(node, 0, 0, 1, 0, 1);
                    continue;
                }

                double indexProgress =
                    count <= 1
                        ? 0
                        : i / (double)(count - 1);

                double delay =
                    indexProgress * plan.Stagger;

                double localProgress = Math.Clamp(
                    (progress - delay) /
                    Math.Max(0.01, 1 - plan.Stagger),
                    0, 1);

                double eased =
                    EaseOut(localProgress);

                double remaining = 1 - eased;

                double x = 0;

                double y = 0;

                double scale = 1;

                double rotation = 0;

                double opacity = eased;

                switch (plan.Motion)
                {
                    case CharacterMotion.Scatter:

                        x =
                            node.DirectionX *
                            distance * remaining;

                        y =
                            node.DirectionY *
                            distance * remaining;

                        rotation =
                            node.DirectionX *
                            plan.Rotation *
                            remaining;

                        scale = 0.5 + eased * 0.5;

                        break;

                    case CharacterMotion.Wave:

                        y =
                            Math.Sin(
                                time * 3 + i * 0.65)
                            * 6 * intensity * eased;

                        y += distance * remaining;

                        break;

                    case CharacterMotion.Fall:

                        y = -distance * remaining;

                        rotation =
                            node.DirectionX *
                            15 * remaining;

                        break;

                    case CharacterMotion.Rise:

                        y = distance * remaining;

                        break;

                    case CharacterMotion.Float:

                        y =
                            Math.Sin(
                                time * 1.8 + i * 0.5)
                            * 4 * intensity * eased;

                        y += 15 * remaining;

                        break;

                    case CharacterMotion.Impact:

                        scale =
                            0.35 +
                            Spring(localProgress) * 0.65;

                        y = 10 * remaining;

                        break;

                    case CharacterMotion.Shake:

                        x =
                            Math.Sin(
                                time * 45 + node.Phase)
                            * 8 *
                            intensity *
                            remaining;

                        rotation =
                            Math.Sin(
                                time * 30 + node.Phase)
                            * 12 * remaining;

                        break;

                    case CharacterMotion.Spring:

                        scale =
                            0.65 +
                            Spring(localProgress) * 0.35;

                        y =
                            distance *
                            (1 - Spring(localProgress));

                        break;

                    case CharacterMotion.Typewriter:

                        opacity =
                            progress >= delay ? 1 : 0;

                        break;

                    case CharacterMotion.Dissolve:

                        opacity = localProgress;

                        scale =
                            0.9 + eased * 0.1;

                        break;

                    case CharacterMotion.Burn:

                        y =
                            -Math.Abs(
                                Math.Sin(
                                    time * 4 +
                                    node.Phase))
                            * 5 * intensity * eased;

                        scale = 0.7 + eased * 0.3;

                        break;

                    case CharacterMotion.Elegant:

                        y = 12 * remaining;

                        scale = 0.95 + eased * 0.05;

                        break;

                    default:

                        y = 8 * remaining;

                        break;
                }

                if (plan.ReactToBeat)
                {
                    scale *=
                        1 + beat * 0.08 * intensity;
                }

                rotation *=
                    settings.RotationIntensity;

                Apply(
                    node,
                    x,
                    y,
                    scale,
                    rotation,
                    opacity);
            }
        }

        private static void Apply(
            CharacterNode node,
            double x,
            double y,
            double scale,
            double rotation,
            double opacity)
        {
            node.Translation.X = x;

            node.Translation.Y = y;

            node.Scale.ScaleX =
                Math.Clamp(scale, 0.05, 2.5);

            node.Scale.ScaleY =
                node.Scale.ScaleX;

            node.Rotation.Angle = rotation;

            node.Element.Opacity =
                Math.Clamp(opacity, 0, 1);
        }

        private static double EaseOut(double value)
        {
            value = Math.Clamp(value, 0, 1);

            return 1 - Math.Pow(1 - value, 3);
        }

        private static double Spring(double value)
        {
            value = Math.Clamp(value, 0, 1);

            const double overshoot = 1.70158;

            double x = value - 1;

            return 1 +
                (overshoot + 1) * x * x * x +
                overshoot * x * x;
        }
    }
}