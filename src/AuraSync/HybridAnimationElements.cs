using System;
using System.Linq;

namespace AuraSync
{
    // Composes existing renderer primitives; does not instantiate competing renderers.
    internal static class HybridAnimationElements
    {
        public static void Enrich(AnimationScenePlan scene, MusicMoodResult music)
        {
            bool celestial = scene.Concept is VisualConcept.Stars or VisualConcept.Moon or VisualConcept.Sky;
            bool energetic = music.Energy >= 0.65;
            var focus = scene.Words.OrderByDescending(w => w.IsEmphasized)
                .ThenByDescending(w => w.Importance).FirstOrDefault();
            if (focus != null)
            {
                focus.Treatment = celestial ? TypographyTreatment.Glowing : energetic ? TypographyTreatment.Bold : focus.Treatment;
                if (energetic && focus.EntranceMotion == SceneMotion.Fade)
                    focus.EntranceMotion = SceneMotion.Spring;
            }
            if (celestial)
            {
                // Connect adjacent words using the renderer's existing endpoint convention.
                for (int i = 1; i < Math.Min(scene.Words.Count, 7); i++)
                {
                    var a = scene.Words[i - 1]; var b = scene.Words[i];
                    if (scene.Objects.Any(o => o.Type == SceneObjectType.ConnectionLine && o.LinkedWordIndex == b.Index)) continue;
                    scene.Objects.Add(new SceneObjectPlan
                    {
                        Id = "hybrid-link-" + i, Type = SceneObjectType.ConnectionLine,
                        Motion = SceneMotion.Draw, X = a.X, Y = a.Y,
                        Width = b.X - a.X, Height = b.Y - a.Y,
                        LinkedWordIndex = b.Index, Color = scene.SecondaryColor,
                        Opacity = 0.35, DurationMilliseconds = 450,
                        DelayMilliseconds = b.RevealDelayMilliseconds
                    });
                }
            }
            // Add only a bounded atmospheric layer, using the existing particle primitive.
            int existing = scene.Objects.Count(o => o.Type == SceneObjectType.Particle);
            int target = energetic ? 8 : celestial ? 6 : 3;
            var random = new Random(unchecked(scene.Seed ^ 0x51A7));
            for (int i = existing; i < target; i++)
            {
                bool left = i % 2 == 0;
                scene.Objects.Add(new SceneObjectPlan
                {
                    Id = "hybrid-particle-" + i, Type = SceneObjectType.Particle,
                    Motion = energetic ? SceneMotion.Rise : SceneMotion.Float,
                    X = left ? 0.04 + random.NextDouble() * 0.07 : 0.89 + random.NextDouble() * 0.07,
                    Y = 0.15 + random.NextDouble() * 0.70,
                    Width = 0.008, Height = 0.008, Opacity = 0.35,
                    Color = scene.SecondaryColor, SecondaryColor = scene.PrimaryColor,
                    ReactToBeat = energetic, DurationMilliseconds = 500,
                    DelayMilliseconds = i * 45
                });
            }
            scene.ParticleCount = scene.Objects.Count(o => o.Type == SceneObjectType.Particle);
        }
    }
}
