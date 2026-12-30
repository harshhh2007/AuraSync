using System;
using System.Linq;

namespace AuraSync
{
    public sealed class SceneMorphMatch
    {
        public SceneObjectPlan Source { get; }

        public SceneObjectPlan Target { get; }

        public SceneMorphMatch(
            SceneObjectPlan source,
            SceneObjectPlan target)
        {
            Source = source;

            Target = target;
        }
    }

    public sealed class SceneMorphMatcher
    {
        public SceneMorphMatch? FindMatch(
            AnimationScenePlan? previous,
            AnimationScenePlan current)
        {
            if (previous == null)
                return null;

            if (current.LineIndex !=
                previous.LineIndex + 1)
            {
                return null;
            }

            if (current.Transition !=
                    SceneTransition.Morph &&
                current.Transition !=
                    SceneTransition.Continue)
            {
                return null;
            }

            var sources = previous.Objects
                .Where(IsEligible)
                .ToArray();

            var targets = current.Objects
                .Where(IsEligible)
                .ToArray();

            SceneMorphMatch? bestMatch = null;

            double bestScore =
                double.NegativeInfinity;

            foreach (SceneObjectPlan source
                in sources)
            {
                foreach (SceneObjectPlan target
                    in targets)
                {
                    if (source.Type == target.Type)
                        continue;

                    double score =
                        CalculateScore(source, target);

                    if (score > bestScore)
                    {
                        bestScore = score;

                        bestMatch =
                            new SceneMorphMatch(
                                source,
                                target);
                    }
                }
            }

            return bestMatch;
        }

        private static bool IsEligible(
            SceneObjectPlan obj)
        {
            return obj.Type !=
                    SceneObjectType.Particle &&

                obj.Type !=
                    SceneObjectType.ConnectionLine &&

                obj.Type !=
                    SceneObjectType.GlowRing &&

                obj.Width >= 0.08 &&

                obj.Height >= 0.08 &&

                obj.Opacity > 0.1 &&

                MorphGeometryLibrary.IsSupported(
                    obj.Type);
        }

        private static double CalculateScore(
            SceneObjectPlan source,
            SceneObjectPlan target)
        {
            double dx = source.X - target.X;

            double dy = source.Y - target.Y;

            double distance = Math.Sqrt(
                dx * dx + dy * dy);

            double size =
                source.Width * source.Height +
                target.Width * target.Height;

            double score =
                size * 5 - distance;

            score +=
                source.Opacity +
                target.Opacity;

            if (IsCelestial(source.Type) &&
                IsCelestial(target.Type))
            {
                score += 2;
            }

            if (source.Persistent ||
                target.Persistent)
            {
                score += 0.5;
            }

            return score;
        }

        private static bool IsCelestial(
            SceneObjectType type)
        {
            return type ==
                    SceneObjectType.Star ||

                type ==
                    SceneObjectType.Moon ||

                type ==
                    SceneObjectType.Sun ||

                type ==
                    SceneObjectType.Cloud;
        }
    }
}