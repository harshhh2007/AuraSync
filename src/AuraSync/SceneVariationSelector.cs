using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraSync
{
    // Bounded history of composition choices, updated only for new scene identities.
    internal sealed class SceneVariationSelector
    {
        private readonly Queue<int> recent = new();
        private readonly Dictionary<string, int> choices = new(StringComparer.Ordinal);
        private readonly Queue<string> keys = new();

        public void Reset()
        {
            recent.Clear(); choices.Clear(); keys.Clear();
        }

        public int Select(AnimationScenePlan scene, MusicMoodResult music)
        {
            if (choices.TryGetValue(scene.SceneId, out int cached)) return cached;
            double energy = double.IsFinite(music.Energy) ? Math.Clamp(music.Energy, 0, 1) : 0;
            int preferred = energy >= .65 ? 2 : energy <= .30 ? 1 : 3;
            var random = new Random(unchecked(scene.Seed ^ (int)(energy * 100) * 397));
            int best = 0;
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                double score = random.NextDouble() + (i == preferred ? .65 : 0)
                    - recent.Count(v => v == i) * 1.4;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            recent.Enqueue(best);
            if (recent.Count > 3) recent.Dequeue();
            choices.Add(scene.SceneId, best); keys.Enqueue(scene.SceneId);
            if (keys.Count > 128) choices.Remove(keys.Dequeue());
            return best;
        }

        public void ApplyMotion(AnimationScenePlan scene, MusicMoodResult music, int variant)
        {
            bool energetic = music.Energy >= .65;
            foreach (var word in scene.Words)
            {
                // Preserve explicitly semantic motion (burn, fall, shatter, etc.).
                if (!word.IsEmphasized || word.EntranceMotion != SceneMotion.Fade) continue;
                if (energetic && variant == 2) word.EntranceMotion = SceneMotion.Spring;
                else if (variant == 3) word.EntranceMotion = SceneMotion.Rise;
                else if (variant == 1) word.EntranceMotion = SceneMotion.Dissolve;
            }
            foreach (var obj in scene.Objects.Where(o => o.Type == SceneObjectType.Particle))
            {
                if (obj.Motion != SceneMotion.Float && obj.Motion != SceneMotion.Rise) continue;
                if (variant == 1) obj.Motion = SceneMotion.Float;
                else if (variant == 2 && energetic) obj.Motion = SceneMotion.Rise;
                else if (variant == 3) obj.Motion = SceneMotion.Fall;
            }
        }
    }
}
