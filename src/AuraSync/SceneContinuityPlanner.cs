using System;
using System.Linq;

namespace AuraSync
{
    internal static class SceneContinuityPlanner
    {
        private static bool PersistentType(SceneObjectType t) => t is
            SceneObjectType.Star or SceneObjectType.Moon or SceneObjectType.Sun or
            SceneObjectType.Cloud or SceneObjectType.Heart or SceneObjectType.Flower or
            SceneObjectType.Wing or SceneObjectType.AbstractShape;

        public static void Apply(AnimationScenePlan? previous, AnimationScenePlan scene, MusicMoodResult music)
        {
            // Mark eligible objects even on the first line so the next line can reuse them.
            foreach (var obj in scene.Objects)
                if (PersistentType(obj.Type) && obj.Opacity >= .15) obj.Persistent = true;
            if (previous == null || scene.LineIndex != previous.LineIndex + 1)
            {
                scene.ContinuePreviousScene = false;
                if (scene.Transition == SceneTransition.Continue) scene.Transition = SceneTransition.CrossFade;
                return;
            }
            double energy = double.IsFinite(music.Energy) ? Math.Clamp(music.Energy, 0, 1) : 0;
            bool sharedShape = scene.Objects.Any(o => o.Persistent && PersistentType(o.Type) &&
                previous.Objects.Any(p => p.Persistent && p.Type == o.Type));
            bool related = scene.Concept == previous.Concept && scene.Concept != VisualConcept.Abstract;
            bool impact = music.IsDrop || scene.Transition == SceneTransition.Impact || scene.Transition == SceneTransition.Scatter;
            if (!impact && sharedShape)
            {
                scene.ContinuePreviousScene = true;
                scene.Transition = SceneTransition.Continue;
            }
            else if (!impact && related)
            {
                scene.ContinuePreviousScene = true;
                scene.Transition = SceneTransition.Morph;
            }
            else if (impact)
            {
                scene.ContinuePreviousScene = false;
            }
            double duration = (impact ? 220 : 650 - 300 * energy);
            scene.TransitionMilliseconds = Math.Clamp(Math.Min(duration, scene.DurationMilliseconds * .45), 100, 650);
        }
    }
}
