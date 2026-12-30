using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace AuraSync
{
    public sealed class PersistentSceneEngine
    {
        public sealed class PersistentMatch
        {
            public SceneObjectPlan Source { get; set; } = null!;

            public SceneObjectPlan Target { get; set; } = null!;

            public FrameworkElement Element { get; set; } = null!;

            public Rect SourceBounds { get; set; }

            public double SourceOpacity { get; set; }
        }

        private readonly Dictionary<
            SceneObjectPlan,
            PersistentMatch> matches = new();

        private readonly HashSet<SceneObjectPlan>
            usedSources = new();

        public int MatchCount => matches.Count;

        private const int MaxPersistentObjects = 16;

        // ==========================================
        // PREPARE SCENE CONTINUITY
        // ==========================================

        public void Prepare(
            AnimationScenePlan? previous,
            AnimationScenePlan current,
            IReadOnlyDictionary<
                SceneObjectPlan,
                FrameworkElement> existingObjects)
        {
            Clear();

            if (previous == null)
                return;

            if (current.LineIndex !=
                previous.LineIndex + 1)
            {
                return;
            }

            if (!current.ContinuePreviousScene &&
                current.Transition !=
                    SceneTransition.Continue)
            {
                return;
            }

            foreach (SceneObjectPlan target
                in current.Objects)
            {
                if (matches.Count >=
                    MaxPersistentObjects)
                {
                    break;
                }

                if (!CanPersist(target))
                    continue;

                SceneObjectPlan? bestSource = null;

                FrameworkElement? bestElement = null;

                Rect bestBounds = Rect.Empty;

                double bestScore =
                    double.NegativeInfinity;

                foreach (SceneObjectPlan source
                    in previous.Objects)
                {
                    if (!CanPersist(source))
                        continue;

                    if (usedSources.Contains(source))
                        continue;

                    if (source.Type != target.Type)
                        continue;

                    if (!existingObjects.TryGetValue(
                        source, out var element))
                    {
                        continue;
                    }

                    if (element.Visibility !=
                            Visibility.Visible ||
                        element.Opacity < 0.15)
                    {
                        continue;
                    }

                    Rect bounds = GetBounds(element);

                    if (bounds.IsEmpty)
                        continue;

                    double score =
                        CalculateScore(source, target);

                    if (score > bestScore)
                    {
                        bestScore = score;

                        bestSource = source;

                        bestElement = element;

                        bestBounds = bounds;
                    }
                }

                if (bestSource == null ||
                    bestElement == null)
                {
                    continue;
                }

                if (bestScore < 0.5)
                    continue;

                usedSources.Add(bestSource);

                matches[target] = new PersistentMatch
                {
                    Source = bestSource,

                    Target = target,

                    Element = bestElement,

                    SourceBounds = bestBounds,

                    SourceOpacity =
                        bestElement.Opacity
                };
            }
        }

        // ==========================================
        // OBJECT ELIGIBILITY
        // ==========================================

        private static bool CanPersist(
            SceneObjectPlan obj)
        {
            if (!obj.Persistent)
                return false;

            if (obj.Opacity < 0.15)
                return false;

            return obj.Type switch
            {
                SceneObjectType.Star => true,

                SceneObjectType.Moon => true,

                SceneObjectType.Sun => true,

                SceneObjectType.Cloud => true,

                SceneObjectType.Heart => true,

                SceneObjectType.Flower => true,

                SceneObjectType.Wing => true,

                SceneObjectType.AbstractShape => true,

                _ => false
            };
        }

        // ==========================================
        // MATCH SCORING
        // ==========================================

        private static double CalculateScore(
            SceneObjectPlan source,
            SceneObjectPlan target)
        {
            double dx = source.X - target.X;

            double dy = source.Y - target.Y;

            double distance =
                Math.Sqrt(dx * dx + dy * dy);

            double sizeDifference =
                Math.Abs(
                    source.Width - target.Width) +

                Math.Abs(
                    source.Height - target.Height);

            double colorDifference =
                (
                    Math.Abs(
                        source.Color.R - target.Color.R) +

                    Math.Abs(
                        source.Color.G - target.Color.G) +

                    Math.Abs(
                        source.Color.B - target.Color.B)
                ) / 765.0;

            double score = 3;

            score -= distance * 3;

            score -= sizeDifference * 2;

            score -= colorDifference;

            if (source.Id == target.Id)
                score += 2;

            if (source.Motion == target.Motion)
                score += 0.5;

            return score;
        }

        // ==========================================
        // RETRIEVE MATCH
        // ==========================================

        public bool TryTake(
            SceneObjectPlan target,
            out PersistentMatch? match)
        {
            if (matches.TryGetValue(
                target, out var result))
            {
                matches.Remove(target);

                match = result;

                return true;
            }

            match = null;

            return false;
        }

        // ==========================================
        // VISUAL REUSE
        // ==========================================

        public static FrameworkElement Reparent(
            PersistentMatch match,
            Canvas destination)
        {
            FrameworkElement element =
                match.Element;

            if (element.Parent is Panel oldParent)
            {
                oldParent.Children.Remove(element);
            }

            element.Visibility =
                Visibility.Visible;

            destination.Children.Add(element);

            return element;
        }

        // ==========================================
        // BOUNDS
        // ==========================================

        private static Rect GetBounds(
            FrameworkElement element)
        {
            double x = Canvas.GetLeft(element);

            double y = Canvas.GetTop(element);

            double width = element.Width;

            double height = element.Height;

            if (!double.IsFinite(x) ||
                !double.IsFinite(y) ||
                !double.IsFinite(width) ||
                !double.IsFinite(height) ||
                width <= 0 ||
                height <= 0)
            {
                return Rect.Empty;
            }

            return new Rect(
                x,
                y,
                width,
                height);
        }

        // ==========================================
        // TRANSITION INTERPOLATION
        // ==========================================

        public static Rect InterpolateBounds(
            Rect source,
            Rect target,
            double progress)
        {
            progress = SmoothStep(progress);

            return new Rect(
                Lerp(source.X, target.X, progress),

                Lerp(source.Y, target.Y, progress),

                Math.Max(
                    1,
                    Lerp(
                        source.Width,
                        target.Width,
                        progress)),

                Math.Max(
                    1,
                    Lerp(
                        source.Height,
                        target.Height,
                        progress)));
        }

        public static double InterpolateOpacity(
            double source,
            double target,
            double progress)
        {
            return Math.Clamp(
                Lerp(
                    source,
                    target,
                    SmoothStep(progress)),
                0,
                1);
        }

        private static double Lerp(
            double source,
            double target,
            double progress)
        {
            return source +
                (target - source) * progress;
        }

        private static double SmoothStep(
            double progress)
        {
            progress = Math.Clamp(
                progress, 0, 1);

            return progress *
                progress *
                (3 - 2 * progress);
        }

        // ==========================================
        // CLEANUP
        // ==========================================

        public void Clear()
        {
            matches.Clear();

            usedSources.Clear();
        }
    }
}