using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace AuraSync
{
    public sealed class AdaptiveAnimationDirector
    {
        private AnimationScenePlan? previousScene;

        private AnimationScenePlan? currentScene;

        private string currentTrack = "";

        private string currentSceneKey = "";

        private readonly Queue<SceneLayout>
            recentLayouts = new();

        public AnimationScenePlan? CurrentScene
            => currentScene;

        // ==========================================
        // GENERATE SCENE
        // ==========================================

        public AnimationScenePlan Generate(
            LyricAnalysisResult lyrics,
            MusicMoodResult music,
            LyricTimingFrame timing,
            string trackKey = "",
            Color? accentColor = null)
        {
            ArgumentNullException.ThrowIfNull(lyrics);
            ArgumentNullException.ThrowIfNull(music);
            ArgumentNullException.ThrowIfNull(timing);

            trackKey ??= "";

            if (currentTrack != trackKey)
            {
                Reset();

                currentTrack = trackKey;
            }

            string sceneKey =
                $"{trackKey}|{timing.LineIndex}|" +
                $"{timing.StartTime.Ticks}|{lyrics.Text}";

            // Never regenerate the entire scene
            // on every audio frame.

            if (currentScene != null &&
                currentSceneKey == sceneKey)
            {
                return currentScene;
            }

            int seed = CreateSeed(sceneKey);

            var random = new Random(seed);

            double duration = Math.Max(
                100,
                (timing.EndTime -
                 timing.StartTime).TotalMilliseconds);

            Color primaryColor =
                SelectPrimaryColor(
                    lyrics,
                    music,
                    accentColor);

            Color secondaryColor =
                CreateSecondaryColor(
                    primaryColor,
                    lyrics.Emotion);

            var scene = new AnimationScenePlan
            {
                SceneId = sceneKey,

                LineIndex = timing.LineIndex,

                Lyric = lyrics.Text,

                Seed = seed,

                Emotion = lyrics.Emotion,

                Concept = lyrics.PrimaryConcept,

                Action = lyrics.PrimaryAction,

                Mood = music.Mood,

                Energy = music.Energy,

                BPM = music.BPM,

                PrimaryColor = primaryColor,

                SecondaryColor = secondaryColor,

                TextColor = Colors.White,

                AnimationSpeed =
                    music.AnimationSpeed,

                AnimationIntensity =
                    music.AnimationIntensity,

                MovementDistance =
                    music.MovementDistance,

                GlowIntensity =
                    music.GlowIntensity,

                ParticleIntensity =
                    music.ParticleIntensity,

                DurationMilliseconds = duration,

                TransitionMilliseconds =
                    Math.Clamp(
                        music.TransitionMilliseconds,
                        80,
                        Math.Min(1200, duration)),

                ReactToBeats = true
            };

            scene.ContinuePreviousScene =
                ShouldContinueScene(
                    scene,
                    previousScene);

            scene.Layout = SelectLayout(
                lyrics,
                music,
                scene.ContinuePreviousScene,
                random);

            scene.Transition =
                SelectTransition(
                    lyrics,
                    music,
                    scene.ContinuePreviousScene);

            scene.ParticleCount =
                CalculateParticleCount(
                    music,
                    lyrics);

            GenerateTypography(
                scene,
                lyrics,
                music,
                timing,
                random);

            GenerateConceptObjects(
                scene,
                lyrics,
                music,
                random);

            GenerateDecorations(
                scene,
                music,
                random);

            RememberLayout(scene.Layout);

            previousScene = scene;

            currentScene = scene;

            currentSceneKey = sceneKey;

            return scene;
        }

        // ==========================================
        // SELECT SCENE COMPOSITION
        // ==========================================

        private SceneLayout SelectLayout(
            LyricAnalysisResult lyrics,
            MusicMoodResult music,
            bool continuation,
            Random random)
        {
            if (continuation &&
                previousScene != null)
            {
                return previousScene.Layout;
            }

            switch (lyrics.PrimaryConcept)
            {
                case VisualConcept.Stars:
                case VisualConcept.Moon:
                case VisualConcept.Sky:

                    return SceneLayout.Connected;

                case VisualConcept.PhoneCall:

                    return SceneLayout.Widget;

                case VisualConcept.Message:

                    return SceneLayout.Conversation;

                case VisualConcept.Travel:
                case VisualConcept.Location:
                case VisualConcept.Time:
                case VisualConcept.Memories:

                    return SceneLayout.Widget;

                case VisualConcept.Ocean:
                case VisualConcept.Rain:

                    return SceneLayout.Wave;

                case VisualConcept.Dreams:

                    return SceneLayout.Floating;
            }

            switch (lyrics.PrimaryAction)
            {
                case LyricAction.Falling:
                case LyricAction.Flying:
                case LyricAction.Rising:

                    return SceneLayout.Diagonal;

                case LyricAction.Exploding:
                case LyricAction.Breaking:

                    return SceneLayout.Scattered;

                case LyricAction.Connecting:

                    return SceneLayout.Connected;

                case LyricAction.Floating:

                    return SceneLayout.Floating;
            }

            SceneLayout[] candidates;

            if (music.Energy > 0.75)
            {
                candidates = new[]
                {
                    SceneLayout.Diagonal,
                    SceneLayout.Scattered,
                    SceneLayout.Stacked,
                    SceneLayout.Centered
                };
            }
            else if (music.Mood ==
                         MusicMood.Dreamy ||

                     music.Mood ==
                         MusicMood.Calm)
            {
                candidates = new[]
                {
                    SceneLayout.Floating,
                    SceneLayout.Orbital,
                    SceneLayout.Wave,
                    SceneLayout.Centered
                };
            }
            else if (lyrics.Emotion ==
                         LyricEmotion.Romantic)
            {
                candidates = new[]
                {
                    SceneLayout.Stacked,
                    SceneLayout.Orbital,
                    SceneLayout.Centered,
                    SceneLayout.Floating
                };
            }
            else
            {
                candidates = new[]
                {
                    SceneLayout.Centered,
                    SceneLayout.Stacked,
                    SceneLayout.Diagonal,
                    SceneLayout.Floating
                };
            }

            var available = candidates
                .Where(x =>
                    !recentLayouts.Contains(x))
                .ToArray();

            if (available.Length == 0)
                available = candidates;

            return available[
                random.Next(available.Length)];
        }

        // ==========================================
        // SCENE CONTINUITY
        // ==========================================

        private static bool ShouldContinueScene(
            AnimationScenePlan current,
            AnimationScenePlan? previous)
        {
            if (previous == null)
                return false;

            if (current.LineIndex !=
                previous.LineIndex + 1)
            {
                return false;
            }

            bool sameConcept =
                current.Concept !=
                    VisualConcept.Abstract &&

                current.Concept ==
                    previous.Concept;

            bool similarEnergy =
                Math.Abs(
                    current.Energy -
                    previous.Energy) < 0.35;

            bool celestialSequence =
                IsCelestial(current.Concept) &&
                IsCelestial(previous.Concept);

            bool emotionalSequence =
                current.Emotion ==
                    previous.Emotion &&

                current.Emotion !=
                    LyricEmotion.Neutral &&

                current.Concept ==
                    VisualConcept.Abstract &&

                previous.Concept ==
                    VisualConcept.Abstract;

            return similarEnergy &&
                (sameConcept ||
                 celestialSequence ||
                 emotionalSequence);
        }

        private static bool IsCelestial(
            VisualConcept concept)
        {
            return concept == VisualConcept.Stars ||
                   concept == VisualConcept.Moon ||
                   concept == VisualConcept.Sky ||
                   concept == VisualConcept.Dreams;
        }

        // ==========================================
        // TRANSITION SELECTION
        // ==========================================

        private static SceneTransition
            SelectTransition(
                LyricAnalysisResult lyrics,
                MusicMoodResult music,
                bool continuation)
        {
            if (music.IsDrop)
                return SceneTransition.Impact;

            if (continuation)
                return SceneTransition.Continue;

            if (lyrics.PrimaryAction ==
                    LyricAction.Breaking ||

                lyrics.PrimaryAction ==
                    LyricAction.Exploding)
            {
                return SceneTransition.Scatter;
            }

            if (lyrics.PrimaryAction ==
                    LyricAction.Fading)
            {
                return SceneTransition.Dissolve;
            }

            if (music.Energy > 0.8)
                return SceneTransition.Impact;

            if (music.Energy > 0.6)
                return SceneTransition.Zoom;

            if (music.Mood ==
                    MusicMood.Melancholic)
            {
                return SceneTransition.Dissolve;
            }

            if (lyrics.PrimaryConcept !=
                    VisualConcept.Abstract)
            {
                return SceneTransition.Morph;
            }

            return SceneTransition.CrossFade;
        }

        // ==========================================
        // GENERATE TYPOGRAPHY
        // ==========================================

        private void GenerateTypography(
            AnimationScenePlan scene,
            LyricAnalysisResult lyrics,
            MusicMoodResult music,
            LyricTimingFrame timing,
            Random random)
        {
            int count = lyrics.Words.Count;

            if (count == 0)
                return;

            int columns = Math.Min(
                5,
                Math.Max(
                    1,
                    (int)Math.Ceiling(
                        Math.Sqrt(count * 1.5))));

            int rows = (int)Math.Ceiling(
                count / (double)columns);

            for (int i = 0; i < count; i++)
            {
                AnalyzedLyricWord word =
                    lyrics.Words[i];

                var plan = new SceneWordPlan
                {
                    Text = word.Text,

                    Index = word.Index,

                    Importance = word.Importance,

                    IsEmphasized =
                        word.IsEmphasized,

                    Color =
                        word.IsEmphasized
                            ? scene.PrimaryColor
                            : scene.TextColor,

                    Scale = Math.Clamp(
                        0.85 +
                        word.Importance * 0.65 +
                        (word.IsEmphasized
                            ? 0.25
                            : 0),
                        0.7,
                        1.8),

                    Treatment =
                        SelectTypography(
                            lyrics,
                            music,
                            word),

                    EntranceMotion =
                        SelectWordMotion(
                            word,
                            lyrics,
                            music),

                    RevealDurationMilliseconds =
                        Math.Clamp(
                            scene.TransitionMilliseconds
                                * 0.75,
                            80,
                            800)
                };

                plan.FontFamily =
                    SelectFont(plan.Treatment);

                ApplyWordPosition(
                    plan,
                    scene.Layout,
                    i,
                    count,
                    columns,
                    rows,
                    random);

                if (i < timing.Words.Count)
                {
                    plan.RevealDelayMilliseconds =
                        Math.Max(
                            0,
                            (timing.Words[i].StartTime -
                             timing.StartTime)
                                .TotalMilliseconds);

                    double wordDuration =
                        (timing.Words[i].EndTime -
                         timing.Words[i].StartTime)
                            .TotalMilliseconds;

                    plan.RevealDurationMilliseconds =
                        Math.Min(
                            plan.RevealDurationMilliseconds,
                            Math.Max(60, wordDuration));
                }
                else
                {
                    plan.RevealDelayMilliseconds =
                        i * scene.DurationMilliseconds /
                        count;
                }

                if (music.Energy > 0.65 &&
                    word.IsEmphasized)
                {
                    plan.Rotation +=
                        (random.NextDouble() - 0.5) *
                        12 *
                        music.RotationIntensity;
                }

                scene.Words.Add(plan);
            }
        }

        // ==========================================
        // WORD POSITIONING
        // ==========================================

        private static void ApplyWordPosition(
            SceneWordPlan word,
            SceneLayout layout,
            int index,
            int count,
            int columns,
            int rows,
            Random random)
        {
            double progress =
                count <= 1
                    ? 0.5
                    : index / (double)(count - 1);

            int row = index / columns;

            int column = index % columns;

            int wordsInRow = Math.Min(
                columns,
                count - row * columns);

            double gridX =
                wordsInRow <= 1
                    ? 0.5
                    : 0.18 +
                      column /
                      (double)(wordsInRow - 1)
                      * 0.64;

            double gridY =
                rows <= 1
                    ? 0.5
                    : 0.32 +
                      row /
                      (double)(rows - 1)
                      * 0.36;

            switch (layout)
            {
                case SceneLayout.Centered:

                    word.X = gridX;
                    word.Y = gridY;

                    break;

                case SceneLayout.Stacked:

                    word.X = gridX;

                    word.Y =
                        rows <= 1
                            ? 0.5
                            : 0.28 +
                              row /
                              (double)(rows - 1)
                              * 0.44;

                    break;

                case SceneLayout.Scattered:

                    word.X = gridX +
                        (random.NextDouble() - 0.5)
                        * 0.12;

                    word.Y = gridY +
                        (random.NextDouble() - 0.5)
                        * 0.16;

                    word.Rotation =
                        random.Next(-12, 13);

                    break;

                case SceneLayout.Orbital:

                    double angle =
                        index * Math.PI * 2 /
                        Math.Max(1, count)
                        - Math.PI / 2;

                    word.X =
                        0.5 + Math.Cos(angle) * 0.28;

                    word.Y =
                        0.5 + Math.Sin(angle) * 0.20;

                    break;

                case SceneLayout.Connected:

                    word.X = gridX;

                    word.Y = gridY +
                        Math.Sin(index * 1.7) * 0.12;

                    break;

                case SceneLayout.Diagonal:

                    word.X = gridX;

                    word.Y = gridY +
                        (progress - 0.5) * 0.20;

                    word.Rotation = -5;

                    break;

                case SceneLayout.Wave:

                    word.X = gridX;

                    word.Y = gridY +
                        Math.Sin(progress *
                            Math.PI * 2) * 0.10;

                    break;

                case SceneLayout.Floating:

                    word.X = gridX;

                    word.Y = gridY +
                        (random.NextDouble() - 0.5)
                        * 0.13;

                    word.Rotation =
                        random.Next(-4, 5);

                    break;

                case SceneLayout.Widget:

                    word.X = gridX;

                    word.Y =
                        0.26 +
                        (gridY - 0.32) * 0.6;

                    break;

                case SceneLayout.Conversation:

                    word.X = gridX;

                    word.Y =
                        0.36 +
                        (gridY - 0.32) * 0.65;

                    break;
            }

            if (count == 1)
            {
                word.X = 0.5;
                word.Y = 0.5;
            }

            word.X = Math.Clamp(
                word.X, 0.10, 0.90);

            word.Y = Math.Clamp(
                word.Y, 0.15, 0.85);
        }

        // ==========================================
        // TYPOGRAPHY STYLE
        // ==========================================

        private static TypographyTreatment
            SelectTypography(
                LyricAnalysisResult lyrics,
                MusicMoodResult music,
                AnalyzedLyricWord word)
        {
            if (music.Energy > 0.75)
            {
                return word.IsEmphasized
                    ? TypographyTreatment.Bold
                    : TypographyTreatment.Outline;
            }

            if (lyrics.Emotion ==
                    LyricEmotion.Romantic)
            {
                return word.IsEmphasized
                    ? TypographyTreatment.Handwritten
                    : TypographyTreatment.Elegant;
            }

            if (music.Mood == MusicMood.Dreamy)
            {
                return word.IsEmphasized
                    ? TypographyTreatment.Glowing
                    : TypographyTreatment.Minimal;
            }

            if (music.Mood ==
                    MusicMood.Melancholic ||

                music.Mood ==
                    MusicMood.Dramatic)
            {
                return TypographyTreatment.Cinematic;
            }

            return word.IsEmphasized
                ? TypographyTreatment.Bold
                : TypographyTreatment.Normal;
        }

        private static string SelectFont(
            TypographyTreatment treatment)
        {
            return treatment switch
            {
                TypographyTreatment.Elegant
                    => "Georgia",

                TypographyTreatment.Handwritten
                    => "Segoe Script",

                TypographyTreatment.Bold
                    => "Arial Black",

                TypographyTreatment.Outline
                    => "Impact",

                TypographyTreatment.Cinematic
                    => "Times New Roman",

                TypographyTreatment.Minimal
                    => "Segoe UI Light",

                TypographyTreatment.Glowing
                    => "Segoe UI Semibold",

                _ => "Segoe UI"
            };
        }

        // ==========================================
        // WORD MOTION
        // ==========================================

        private static SceneMotion SelectWordMotion(
            AnalyzedLyricWord word,
            LyricAnalysisResult lyrics,
            MusicMoodResult music)
        {
            LyricAction action =
                word.Action != LyricAction.None
                    ? word.Action
                    : lyrics.PrimaryAction;

            if (word.IsEmphasized)
            {
                switch (action)
                {
                    case LyricAction.Falling:
                        return SceneMotion.Fall;

                    case LyricAction.Rising:
                        return SceneMotion.Rise;

                    case LyricAction.Flying:
                        return SceneMotion.Fly;

                    case LyricAction.Breaking:
                        return SceneMotion.Shatter;

                    case LyricAction.Burning:
                        return SceneMotion.Burn;

                    case LyricAction.Floating:
                        return SceneMotion.Float;

                    case LyricAction.Exploding:
                        return SceneMotion.Burst;

                    case LyricAction.Fading:
                        return SceneMotion.Dissolve;

                    case LyricAction.Growing:
                        return SceneMotion.Expand;

                    case LyricAction.Connecting:
                        return SceneMotion.Draw;

                    case LyricAction.Dancing:
                        return SceneMotion.Spring;
                }
            }

            if (music.IsDrop &&
                word.IsEmphasized)
            {
                return SceneMotion.Burst;
            }

            return music.MotionStyle switch
            {
                MusicMotionStyle.Floating
                    => SceneMotion.Float,

                MusicMotionStyle.Flowing
                    => SceneMotion.Flow,

                MusicMotionStyle.Spring
                    => SceneMotion.Spring,

                MusicMotionStyle.Impact
                    => word.IsEmphasized
                        ? SceneMotion.Expand
                        : SceneMotion.Spring,

                MusicMotionStyle.Glitch
                    => SceneMotion.Shake,

                MusicMotionStyle.Pulse
                    => SceneMotion.Pulse,

                MusicMotionStyle.Cinematic
                    => SceneMotion.Fade,

                _ => SceneMotion.Fade
            };
        }

        // ==========================================
        // SEMANTIC OBJECT GENERATION
        // ==========================================

        private void GenerateConceptObjects(
            AnimationScenePlan scene,
            LyricAnalysisResult lyrics,
            MusicMoodResult music,
            Random random)
        {
            var concepts = new List<VisualConcept>();

            if (lyrics.PrimaryConcept !=
                VisualConcept.Abstract)
            {
                concepts.Add(
                    lyrics.PrimaryConcept);
            }

            foreach (var concept in lyrics.Concepts)
            {
                if (concept !=
                        VisualConcept.Abstract &&

                    !concepts.Contains(concept))
                {
                    concepts.Add(concept);
                }
            }

            // Limit semantic objects so that
            // the scene does not become cluttered.

            int conceptLimit =
                music.Energy > 0.7 ? 3 : 2;

            foreach (VisualConcept concept
                in concepts.Take(conceptLimit))
            {
                // Do not create an ordinary heart
                // beside a broken heart.

                if (concept == VisualConcept.Heart &&
                    concepts.Contains(
                        VisualConcept.BrokenHeart))
                {
                    continue;
                }

                SceneObjectType type =
                    MapConcept(concept);

                SceneMotion motion =
                    MapObjectMotion(
                        concept,
                        music);

                int objectCount =
                    GetObjectCount(
                        concept,
                        music);

                for (int i = 0;
                    i < objectCount;
                    i++)
                {
                    double size =
                        objectCount == 1
                            ? 0.22
                            : 0.04 +
                              random.NextDouble()
                              * 0.07;

                    var obj = new SceneObjectPlan
                    {
                        Id =
                            $"{concept}_{i}",

                        Type = type,

                        Motion = motion,

                        Width = size,

                        Height = size,

                        Color = scene.PrimaryColor,

                        SecondaryColor =
                            scene.SecondaryColor,

                        Glow =
                            scene.GlowIntensity,

                        ReactToBeat =
                            music.Energy > 0.25,

                        Persistent =
                            IsCelestial(concept) ||

                            concept ==
                                VisualConcept.Heart,

                        Opacity =
                            objectCount == 1
                                ? 0.85
                                : 0.35 +
                                  random.NextDouble()
                                  * 0.55,

                        DurationMilliseconds =
                            Math.Clamp(
                                scene.TransitionMilliseconds
                                * 1.5,
                                150,
                                1500),

                        DelayMilliseconds =
                            i * 45
                    };

                    PositionObject(
                        obj,
                        scene,
                        concept,
                        i,
                        objectCount,
                        random);

                    // Link semantic objects to the
                    // word that introduces them.

                    var linkedWord = lyrics.Words
                        .FirstOrDefault(x =>
                            x.Concept == concept);

                    if (linkedWord != null)
                    {
                        obj.LinkedWordIndex =
                            linkedWord.Index;

                        var wordPlan = scene.Words
                            .FirstOrDefault(x =>
                                x.Index ==
                                linkedWord.Index);

                        if (wordPlan != null)
                        {
                            obj.DelayMilliseconds +=
                                wordPlan
                                    .RevealDelayMilliseconds;
                        }
                    }

                    scene.Objects.Add(obj);
                }
            }

            if (scene.Layout ==
                SceneLayout.Connected)
            {
                GenerateConnections(scene);
            }
        }

        // ==========================================
        // CONCEPT MAPPING
        // ==========================================

        private static SceneObjectType MapConcept(
            VisualConcept concept)
        {
            return concept switch
            {
                VisualConcept.Heart
                    => SceneObjectType.Heart,

                VisualConcept.BrokenHeart
                    => SceneObjectType.BrokenHeart,

                VisualConcept.Stars
                    => SceneObjectType.Star,

                VisualConcept.Moon
                    => SceneObjectType.Moon,

                VisualConcept.Sun
                    => SceneObjectType.Sun,

                VisualConcept.Sky
                    => SceneObjectType.Cloud,

                VisualConcept.Rain
                    => SceneObjectType.Rain,

                VisualConcept.Fire
                    => SceneObjectType.Flame,

                VisualConcept.Ocean
                    => SceneObjectType.Wave,

                VisualConcept.Travel
                    => SceneObjectType.MapRoute,

                VisualConcept.Location
                    => SceneObjectType.LocationPin,

                VisualConcept.Message
                    => SceneObjectType.MessageBubble,

                VisualConcept.PhoneCall
                    => SceneObjectType.PhoneWidget,

                VisualConcept.Time
                    => SceneObjectType.Clock,

                VisualConcept.Memories
                    => SceneObjectType.MemoryCard,

                VisualConcept.Music
                    => SceneObjectType.AudioWave,

                VisualConcept.Dance
                    => SceneObjectType.MusicNote,

                VisualConcept.Dreams
                    => SceneObjectType.Star,

                VisualConcept.Darkness
                    => SceneObjectType.AbstractShape,

                VisualConcept.Light
                    => SceneObjectType.GlowRing,

                VisualConcept.Tears
                    => SceneObjectType.Rain,

                VisualConcept.Flowers
                    => SceneObjectType.Flower,

                VisualConcept.Wings
                    => SceneObjectType.Wing,

                VisualConcept.Lightning
                    => SceneObjectType.Lightning,

                VisualConcept.Celebration
                    => SceneObjectType.Particle,

                _ => SceneObjectType.AbstractShape
            };
        }

        private static SceneMotion MapObjectMotion(
            VisualConcept concept,
            MusicMoodResult music)
        {
            return concept switch
            {
                VisualConcept.Heart
                    => SceneMotion.Pulse,

                VisualConcept.BrokenHeart
                    => SceneMotion.Shatter,

                VisualConcept.Stars
                    => SceneMotion.Float,

                VisualConcept.Moon
                    => SceneMotion.Rise,

                VisualConcept.Sun
                    => SceneMotion.Expand,

                VisualConcept.Rain
                    => SceneMotion.Fall,

                VisualConcept.Tears
                    => SceneMotion.Fall,

                VisualConcept.Fire
                    => SceneMotion.Burn,

                VisualConcept.Ocean
                    => SceneMotion.Flow,

                VisualConcept.Travel
                    => SceneMotion.Draw,

                VisualConcept.Location
                    => SceneMotion.Spring,

                VisualConcept.Message
                    => SceneMotion.Typewriter,

                VisualConcept.PhoneCall
                    => SceneMotion.Pulse,

                VisualConcept.Time
                    => SceneMotion.Orbit,

                VisualConcept.Memories
                    => SceneMotion.Dissolve,

                VisualConcept.Music
                    => SceneMotion.Pulse,

                VisualConcept.Dance
                    => SceneMotion.Spring,

                VisualConcept.Wings
                    => SceneMotion.Fly,

                VisualConcept.Lightning
                    => SceneMotion.Burst,

                VisualConcept.Flowers
                    => SceneMotion.Expand,

                VisualConcept.Celebration
                    => SceneMotion.Burst,

                _ => music.Energy > 0.6
                    ? SceneMotion.Spring
                    : SceneMotion.Float
            };
        }

        private static int GetObjectCount(
            VisualConcept concept,
            MusicMoodResult music)
        {
            return concept switch
            {
                VisualConcept.Stars
                    => 5 + (int)(music.Energy * 5),

                VisualConcept.Dreams
                    => 4,

                VisualConcept.Rain
                    => 12,

                VisualConcept.Tears
                    => 6,

                VisualConcept.Flowers
                    => 3,

                VisualConcept.Celebration
                    => 8,

                VisualConcept.Heart
                    => music.Energy > 0.5 ? 3 : 1,

                _ => 1
            };
        }

        // ==========================================
        // OBJECT POSITIONING
        // ==========================================

        private static void PositionObject(
            SceneObjectPlan obj,
            AnimationScenePlan scene,
            VisualConcept concept,
            int index,
            int count,
            Random random)
        {
            if (scene.Layout == SceneLayout.Widget ||
                scene.Layout ==
                    SceneLayout.Conversation)
            {
                obj.X = 0.5;
                obj.Y = 0.62;

                obj.Width = 0.38;
                obj.Height = 0.24;

                return;
            }

            if (concept == VisualConcept.Rain ||
                concept == VisualConcept.Tears)
            {
                obj.X =
                    0.08 +
                    random.NextDouble() * 0.84;

                obj.Y =
                    random.NextDouble() * 0.8;

                obj.Width = 0.004;

                obj.Height = 0.08;

                obj.Rotation = 12;

                return;
            }

            if (count == 1)
            {
                obj.X = 0.5;
                obj.Y = 0.5;

                obj.Opacity = 0.35;

                obj.Width = 0.32;
                obj.Height = 0.32;

                return;
            }

            double angle =
                index * Math.PI * 2 /
                count;

            double radiusX =
                0.30 +
                random.NextDouble() * 0.10;

            double radiusY =
                0.22 +
                random.NextDouble() * 0.08;

            obj.X =
                0.5 +
                Math.Cos(angle) * radiusX;

            obj.Y =
                0.5 +
                Math.Sin(angle) * radiusY;

            obj.Rotation =
                random.Next(-20, 21);

            obj.X = Math.Clamp(
                obj.X, 0.05, 0.95);

            obj.Y = Math.Clamp(
                obj.Y, 0.05, 0.95);
        }

        // ==========================================
        // CONSTELLATION CONNECTIONS
        // ==========================================

        private static void GenerateConnections(
            AnimationScenePlan scene)
        {
            for (int i = 1;
                i < scene.Words.Count;
                i++)
            {
                SceneWordPlan previous =
                    scene.Words[i - 1];

                SceneWordPlan current =
                    scene.Words[i];

                double dx =
                    current.X - previous.X;

                double dy =
                    current.Y - previous.Y;

                scene.Objects.Add(
                    new SceneObjectPlan
                    {
                        Id = $"connection_{i}",

                        Type =
                            SceneObjectType
                                .ConnectionLine,

                        Motion = SceneMotion.Draw,

                        X = previous.X,

                        Y = previous.Y,

                        // For connection objects,
                        // width and height represent
                        // normalized endpoint offsets.

                        Width = dx,

                        Height = dy,

                        Color =
                            scene.SecondaryColor,

                        Opacity = 0.45,

                        Glow =
                            scene.GlowIntensity,

                        LinkedWordIndex =
                            current.Index,

                        DelayMilliseconds =
                            current
                                .RevealDelayMilliseconds,

                        DurationMilliseconds =
                            Math.Clamp(
                                current
                                    .RevealDurationMilliseconds,
                                80,
                                500),

                        Persistent = true
                    });
            }
        }

        // ==========================================
        // PROCEDURAL DECORATIONS
        // ==========================================

        private static void GenerateDecorations(
            AnimationScenePlan scene,
            MusicMoodResult music,
            Random random)
        {
            for (int i = 0;
                i < scene.ParticleCount;
                i++)
            {
                double size =
                    0.003 +
                    random.NextDouble() * 0.009;

                scene.Objects.Add(
                    new SceneObjectPlan
                    {
                        Id = $"particle_{i}",

                        Type =
                            SceneObjectType.Particle,

                        Motion =
                            music.IsDrop
                                ? SceneMotion.Burst
                                : music.Energy > 0.7
                                    ? SceneMotion.Rise
                                    : SceneMotion.Float,

                        X =
                            0.06 +
                            random.NextDouble()
                            * 0.88,

                        Y =
                            0.08 +
                            random.NextDouble()
                            * 0.84,

                        Width = size,

                        Height = size,

                        Color =
                            i % 3 == 0
                                ? scene.SecondaryColor
                                : scene.PrimaryColor,

                        Opacity =
                            0.15 +
                            random.NextDouble()
                            * 0.45,

                        Glow =
                            scene.GlowIntensity * 0.5,

                        ReactToBeat =
                            i % 3 == 0,

                        DelayMilliseconds =
                            random.Next(0, 300),

                        DurationMilliseconds =
                            random.Next(800, 2500)
                    });
            }

            if (music.Energy > 0.6 ||
                music.IsDrop)
            {
                scene.Objects.Add(
                    new SceneObjectPlan
                    {
                        Id = "energy_ring",

                        Type =
                            SceneObjectType.GlowRing,

                        Motion =
                            SceneMotion.Expand,

                        X = 0.5,

                        Y = 0.5,

                        Width = 0.48,

                        Height = 0.48,

                        Color = scene.PrimaryColor,

                        Opacity = 0.2,

                        Glow =
                            scene.GlowIntensity,

                        ReactToBeat = true,

                        DurationMilliseconds = 600
                    });
            }
        }

        private static int CalculateParticleCount(
            MusicMoodResult music,
            LyricAnalysisResult lyrics)
        {
            double intensity =
                music.ParticleIntensity * 0.7 +
                lyrics.EmotionalIntensity * 0.3;

            int count =
                4 + (int)(intensity * 24);

            if (music.IsDrop)
                count += 10;

            return Math.Clamp(
                count,
                0,
                40);
        }

        // ==========================================
        // ADAPTIVE COLOR PALETTE
        // ==========================================

        private static Color SelectPrimaryColor(
            LyricAnalysisResult lyrics,
            MusicMoodResult music,
            Color? accent)
        {
            Color semanticColor =
                lyrics.PrimaryConcept switch
                {
                    VisualConcept.Heart
                        => Color.FromRgb(
                            251, 113, 133),

                    VisualConcept.BrokenHeart
                        => Color.FromRgb(
                            244, 63, 94),

                    VisualConcept.Stars
                        => Color.FromRgb(
                            192, 132, 252),

                    VisualConcept.Moon
                        => Color.FromRgb(
                            191, 219, 254),

                    VisualConcept.Fire
                        => Color.FromRgb(
                            249, 115, 22),

                    VisualConcept.Ocean
                        => Color.FromRgb(
                            34, 211, 238),

                    VisualConcept.Rain
                        => Color.FromRgb(
                            96, 165, 250),

                    VisualConcept.Sun
                        => Color.FromRgb(
                            250, 204, 21),

                    VisualConcept.Message
                        => Color.FromRgb(
                            59, 130, 246),

                    VisualConcept.PhoneCall
                        => Color.FromRgb(
                            34, 197, 94),

                    VisualConcept.Lightning
                        => Color.FromRgb(
                            253, 224, 71),

                    _ => music.SuggestedColor
                };

            Color color = Blend(
                semanticColor,
                music.SuggestedColor,
                0.25);

            if (accent.HasValue)
            {
                color = Blend(
                    color,
                    accent.Value,
                    0.20);
            }

            return color;
        }

        private static Color CreateSecondaryColor(
            Color primary,
            LyricEmotion emotion)
        {
            Color target =
                emotion switch
                {
                    LyricEmotion.Romantic
                        => Colors.HotPink,

                    LyricEmotion.Sad
                        => Colors.LightBlue,

                    LyricEmotion.Heartbreak
                        => Colors.MediumPurple,

                    LyricEmotion.Dreamy
                        => Colors.MediumPurple,

                    LyricEmotion.Angry
                        => Colors.OrangeRed,

                    LyricEmotion.Happy
                        => Colors.Gold,

                    LyricEmotion.Energetic
                        => Colors.Cyan,

                    _ => Colors.White
                };

            return Blend(
                primary,
                target,
                0.55);
        }

        private static Color Blend(
            Color first,
            Color second,
            double amount)
        {
            amount = Math.Clamp(
                amount, 0, 1);

            return Color.FromRgb(
                (byte)Math.Round(
                    first.R +
                    (second.R - first.R) * amount),

                (byte)Math.Round(
                    first.G +
                    (second.G - first.G) * amount),

                (byte)Math.Round(
                    first.B +
                    (second.B - first.B) * amount));
        }

        // ==========================================
        // DETERMINISTIC SCENE SEED
        // ==========================================

        private static int CreateSeed(
            string value)
        {
            unchecked
            {
                uint hash = 2166136261;

                foreach (char character in value)
                {
                    hash ^= character;

                    hash *= 16777619;
                }

                return (int)(hash & 0x7FFFFFFF);
            }
        }

        // ==========================================
        // LAYOUT HISTORY
        // ==========================================

        private void RememberLayout(
            SceneLayout layout)
        {
            recentLayouts.Enqueue(layout);

            while (recentLayouts.Count > 3)
                recentLayouts.Dequeue();
        }

        // ==========================================
        // RESET
        // ==========================================

        public void Reset()
        {
            previousScene = null;

            currentScene = null;

            currentTrack = "";

            currentSceneKey = "";

            recentLayouts.Clear();
        }
    }
}