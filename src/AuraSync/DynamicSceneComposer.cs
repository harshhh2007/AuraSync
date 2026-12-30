using System;
using System.Linq;
using System.Collections.Generic;

namespace AuraSync
{
    // Stable per-line composition; live motion remains the renderer's responsibility.
    public sealed class DynamicSceneComposer
    {
        public AnimationScenePlan? Current { get; private set; }
        private readonly SceneVariationSelector variation = new();
        public void Reset() { Current = null; variation.Reset(); }
        public void BreakContinuity() { Current = null; }

        public AnimationScenePlan Compose(AnimationScenePlan source, MusicMoodResult music)
        {
            string key = source.SceneId + "|fully-composed";
            if (Current?.SceneId == key) return Current;
            var scene = CopyScene(source);
            scene.SceneId = key;
            int variant = variation.Select(source, music);
            var random = new Random(unchecked(source.Seed ^ ((variant + 1) * 7919)));
            bool energetic = music.Energy > 0.65;
            var widgets = scene.Objects.Where(o => IsWidget(o.Type)).ToList();
            var symbols = scene.Objects.Where(o => !IsWidget(o.Type) &&
                o.Type != SceneObjectType.Particle && o.Type != SceneObjectType.ConnectionLine &&
                o.Type != SceneObjectType.GlowRing).ToList();
            bool split = widgets.Count > 0 || symbols.Count > 0;
            bool left = random.Next(2) == 0;
            // Reserve separate bands for text and semantic objects.
            int count = scene.Words.Count;
            int columns = Math.Max(1, Math.Min(4, (int)Math.Ceiling(Math.Sqrt(count * 1.6))));
            if (variant == 1) columns = Math.Max(1, columns - 1);
            if (variant == 2) columns = Math.Min(4, columns + 1);
            int rows = Math.Max(1, (count + columns - 1) / columns);
            double top = split ? 0.10 : 0.16;
            double bottom = split ? 0.48 : 0.84;
            for (int i = 0; i < count; i++)
            {
                var word = scene.Words[i];
                int row = i / columns;
                int rowCount = Math.Min(columns, count - row * columns);
                word.X = 0.10 + 0.80 * ((i % columns + 0.5) / rowCount);
                word.Y = top + (bottom - top) * ((row + 0.5) / rows);
                if (variant == 3 && rowCount > 1)
                    word.Y += Math.Sin((i % columns + 0.5) * Math.PI / rowCount) * 0.025;
                if (word.IsEmphasized)
                    word.Scale *= variant == 2 ? 1.12 : variant == 1 ? 0.94 : 1.04;
                if (!split && energetic && rows > 1)
                    word.Y += Math.Sin(i * 1.3) * 0.025;
                word.Scale = Math.Clamp(word.Scale, 0.55, count > 12 ? 0.95 : 1.45);
                word.Rotation = energetic && !split ? Math.Clamp(word.Rotation, -8, 8) : 0;
            }
            // One primary widget: the renderer expands widgets to a minimum readable size.
            foreach (var extra in widgets.Skip(1)) scene.Objects.Remove(extra);
            if (widgets.Count > 0)
            {
                var widget = widgets[0];
                widget.X = 0.5; widget.Y = 0.75;
                widget.Width = 0.38; widget.Height = 0.20;
                // Keep a small semantic companion beside the primary widget.
                foreach (var symbol in symbols.Skip(1)) scene.Objects.Remove(symbol);
                if (symbols.Count > 0)
                {
                    var companion = symbols[0];
                    companion.X = left ? 0.14 : 0.86;
                    companion.Y = 0.75;
                    companion.Width = 0.10;
                    companion.Height = 0.14;
                }
            }
            else
            {
                int n = Math.Min(4, symbols.Count);
                foreach (var extra in symbols.Skip(n)) scene.Objects.Remove(extra);
                for (int i = 0; i < n; i++)
                {
                    var obj = symbols[i];
                    obj.X = 0.12 + 0.76 * ((i + 0.5) / n);
                    if (!left) obj.X = 1 - obj.X;
                    obj.Y = 0.72 + (variant == 3 || energetic ? Math.Sin(i * 2.0) * 0.035 : 0);
                    if (variant == 1) obj.Y += 0.025;
                    if (variant == 2) obj.Y -= 0.025;
                    obj.Width = Math.Clamp(obj.Width, 0.06, Math.Min(0.28, 0.70 / n));
                    obj.Height = Math.Clamp(obj.Height, 0.06, 0.25);
                }
            }
            foreach (var line in scene.Objects.Where(o => o.Type == SceneObjectType.ConnectionLine))
            {
                int i = scene.Words.FindIndex(w => w.Index == line.LinkedWordIndex);
                if (i <= 0) continue;
                var a = scene.Words[i-1]; var b = scene.Words[i];
                line.X = a.X; line.Y = a.Y; line.Width = b.X-a.X; line.Height = b.Y-a.Y;
            }
            HybridAnimationElements.Enrich(scene, music);
            variation.ApplyMotion(scene, music, variant);
            SceneContinuityPlanner.Apply(Current, scene, music);
            Current = scene;
            return scene;
        }
        private static bool IsWidget(SceneObjectType type) => type is
            SceneObjectType.MapRoute or SceneObjectType.MessageBubble or SceneObjectType.PhoneWidget or
            SceneObjectType.Clock or SceneObjectType.MemoryCard or SceneObjectType.AudioWave or SceneObjectType.ProgressBar;
        private static AnimationScenePlan CopyScene(AnimationScenePlan source) => new()
        {
            SceneId = source.SceneId,
                Lyric = source.Lyric,
                LineIndex = source.LineIndex,
                Seed = source.Seed,
                Layout = source.Layout,
                Transition = source.Transition,
                Emotion = source.Emotion,
                Concept = source.Concept,
                Action = source.Action,
                Mood = source.Mood,
                Energy = source.Energy,
                BPM = source.BPM,
                AnimationSpeed = source.AnimationSpeed,
                AnimationIntensity = source.AnimationIntensity,
                MovementDistance = source.MovementDistance,
                GlowIntensity = source.GlowIntensity,
                ParticleIntensity = source.ParticleIntensity,
                TransitionMilliseconds = source.TransitionMilliseconds,
                DurationMilliseconds = source.DurationMilliseconds,
                ParticleCount = source.ParticleCount,
                ContinuePreviousScene = source.ContinuePreviousScene,
                ReactToBeats = source.ReactToBeats,
                PrimaryColor = source.PrimaryColor,
                SecondaryColor = source.SecondaryColor,
                TextColor = source.TextColor,
            Words = source.Words.Select(CopyWord).ToList(),
            Objects = source.Objects.Select(CopyObject).ToList()
        };
        private static SceneWordPlan CopyWord(SceneWordPlan source) => new()
        {
            Text = source.Text,
                Index = source.Index,
                X = source.X,
                Y = source.Y,
                Scale = source.Scale,
                Rotation = source.Rotation,
                Importance = source.Importance,
                IsEmphasized = source.IsEmphasized,
                FontFamily = source.FontFamily,
                Treatment = source.Treatment,
                EntranceMotion = source.EntranceMotion,
                Color = source.Color,
                RevealDelayMilliseconds = source.RevealDelayMilliseconds,
                RevealDurationMilliseconds = source.RevealDurationMilliseconds
        };
        private static SceneObjectPlan CopyObject(SceneObjectPlan source) => new()
        {
            Id = source.Id,
                Type = source.Type,
                Motion = source.Motion,
                X = source.X,
                Y = source.Y,
                Width = source.Width,
                Height = source.Height,
                Rotation = source.Rotation,
                Opacity = source.Opacity,
                Scale = source.Scale,
                Glow = source.Glow,
                DelayMilliseconds = source.DelayMilliseconds,
                DurationMilliseconds = source.DurationMilliseconds,
                ReactToBeat = source.ReactToBeat,
                Persistent = source.Persistent,
                LinkedWordIndex = source.LinkedWordIndex,
                Color = source.Color,
                SecondaryColor = source.SecondaryColor
        };
    }
}
