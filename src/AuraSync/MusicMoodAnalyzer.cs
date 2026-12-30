using System;
using System.Diagnostics;
using System.Windows.Media;

namespace AuraSync
{
    public sealed class MusicMoodAnalyzer
    {
        private readonly Stopwatch clock =
            Stopwatch.StartNew();

        private string currentTrack = "";

        private double lastUpdateTime;

        private double lastBeatTime = -10;

        private double lastDropTime = -10;

        private double lastBuildUpTime = -10;

        private double smoothedEnergy;

        private double longTermEnergy;

        private double smoothedBass;

        private double smoothedMid;

        private double smoothedTreble;

        private double smoothedBpm;

        private double previousBeatStrength;

        private double analysisDuration;

        private double candidateDuration;

        private double buildUpDuration;

        private MusicMood stableMood =
            MusicMood.Unknown;

        private MusicMood candidateMood =
            MusicMood.Unknown;

        private bool initialized;

        public MusicMoodResult Current
        {
            get;
            private set;
        } = new();

        // ==========================================
        // MAIN ANALYSIS
        // ==========================================

        public MusicMoodResult Analyze(
            MusicAnalysisInfo music,
            LyricAnalysisResult? lyrics = null)
        {
            ArgumentNullException.ThrowIfNull(music);

            string track =
                $"{music.Title}|{music.Artist}";

            if (track != currentTrack)
            {
                Reset();

                currentTrack = track;
            }

            double now =
                clock.Elapsed.TotalSeconds;

            double deltaTime =
                initialized
                    ? Math.Clamp(
                        now - lastUpdateTime,
                        0,
                        0.25)
                    : 1.0 / 30.0;

            lastUpdateTime = now;

            initialized = true;

            if (!music.IsPlaying)
            {
                previousBeatStrength = 0;

                buildUpDuration = 0;

                Current = new MusicMoodResult
                {
                    Mood = stableMood,

                    IsPlaying = false,

                    EnergyLevel =
                        MusicEnergyLevel.Silent,

                    AnimationSpeed = 0.5,

                    AnimationIntensity = 0,

                    ParticleIntensity = 0,

                    GlowIntensity = 0
                };

                return Current;
            }

            double energy =
                Normalize(music.Energy);

            double bass =
                Normalize(music.Bass);

            double mid =
                Normalize(music.Mid);

            double treble =
                Normalize(music.Treble);

            double beatStrength =
                Normalize(music.BeatStrength);

            // Fast smoothing responds to the
            // current musical phrase.

            smoothedEnergy = Smooth(
                smoothedEnergy,
                energy,
                deltaTime,
                0.35);

            smoothedBass = Smooth(
                smoothedBass,
                bass,
                deltaTime,
                0.25);

            smoothedMid = Smooth(
                smoothedMid,
                mid,
                deltaTime,
                0.35);

            smoothedTreble = Smooth(
                smoothedTreble,
                treble,
                deltaTime,
                0.35);

            // Slow smoothing provides a baseline
            // for detecting changes in energy.

            longTermEnergy = Smooth(
                longTermEnergy,
                energy,
                deltaTime,
                4.0);

            UpdateBpm(
                music.BPM,
                deltaTime);

            bool hasAudioSignal =
                energy > 0.005 ||
                bass > 0.005 ||
                mid > 0.005 ||
                treble > 0.005;

            if (hasAudioSignal)
                analysisDuration += deltaTime;

            double energyTrend =
                Math.Clamp(
                    smoothedEnergy -
                    longTermEnergy,
                    -1,
                    1);

            bool isBeat = DetectBeat(
                beatStrength,
                now);

            bool isBuildUp = DetectBuildUp(
                energyTrend,
                deltaTime,
                now);

            bool isDrop = DetectDrop(
                energy,
                bass,
                isBeat,
                now);

            MusicMood detectedMood =
                DetectMood(
                    music,
                    lyrics,
                    hasAudioSignal);

            UpdateStableMood(
                detectedMood,
                deltaTime);

            var result = new MusicMoodResult
            {
                Mood = stableMood,

                IsPlaying = true,

                HasAudioSignal =
                    hasAudioSignal,

                BPM = smoothedBpm,

                Energy = smoothedEnergy,

                Bass = smoothedBass,

                Mid = smoothedMid,

                Treble = smoothedTreble,

                BeatStrength = beatStrength,

                EnergyTrend = energyTrend,

                IsBeat = isBeat,

                IsBuildUp = isBuildUp,

                IsDrop = isDrop,

                EnergyLevel =
                    GetEnergyLevel(
                        smoothedEnergy),

                BeatIntervalMilliseconds =
                    smoothedBpm > 0
                        ? 60000 / smoothedBpm
                        : 600,

                Confidence =
                    CalculateConfidence(
                        hasAudioSignal)
            };

            ConfigureAnimation(
                result,
                lyrics);

            Current = result;

            return result;
        }

        // ==========================================
        // MUSIC MOOD CLASSIFICATION
        // ==========================================

        private MusicMood DetectMood(
            MusicAnalysisInfo music,
            LyricAnalysisResult? lyrics,
            bool hasAudioSignal)
        {
            if (!hasAudioSignal &&
                analysisDuration < 0.5)
            {
                return MusicMood.Unknown;
            }

            double energy = smoothedEnergy;

            double bass = smoothedBass;

            double treble = smoothedTreble;

            double bpm = smoothedBpm;

            LyricEmotion emotion =
                lyrics?.Emotion ??
                LyricEmotion.Neutral;

            bool reliableLyrics =
                lyrics != null &&
                lyrics.Confidence >= 0.45;

            string genre =
                (music.Genre ?? "")
                    .ToLowerInvariant();

            // High-energy music.

            if (energy > 0.78 &&
                bass > 0.65)
            {
                if (reliableLyrics &&
                    emotion == LyricEmotion.Happy)
                {
                    return MusicMood.Energetic;
                }

                return MusicMood.Aggressive;
            }

            if (energy > 0.65 ||
                (bpm >= 140 && energy > 0.45))
            {
                return MusicMood.Energetic;
            }

            // Use lyrics to distinguish moods
            // with similar audio characteristics.

            if (reliableLyrics)
            {
                switch (emotion)
                {
                    case LyricEmotion.Romantic:

                        return MusicMood.Romantic;

                    case LyricEmotion.Heartbreak:
                    case LyricEmotion.Sad:
                    case LyricEmotion.Lonely:

                        return energy < 0.55
                            ? MusicMood.Melancholic
                            : MusicMood.Dramatic;

                    case LyricEmotion.Dreamy:

                        return MusicMood.Dreamy;

                    case LyricEmotion.Happy:
                    case LyricEmotion.Hopeful:

                        return MusicMood.Uplifting;

                    case LyricEmotion.Mysterious:

                        return MusicMood.Mysterious;

                    case LyricEmotion.Angry:

                        return energy > 0.5
                            ? MusicMood.Aggressive
                            : MusicMood.Dramatic;

                    case LyricEmotion.Nostalgic:

                        return MusicMood.Melancholic;

                    case LyricEmotion.Energetic:

                        return energy > 0.35
                            ? MusicMood.Energetic
                            : MusicMood.Uplifting;
                }
            }

            // Optional genre information.

            if (genre.Contains("lofi") ||
                genre.Contains("lo-fi") ||
                genre.Contains("ambient"))
            {
                return MusicMood.Dreamy;
            }

            if (genre.Contains("classical") ||
                genre.Contains("orchestral"))
            {
                return MusicMood.Dramatic;
            }

            // Audio-only fallback.

            if (energy < 0.15)
                return MusicMood.Calm;

            if (energy < 0.3)
                return MusicMood.Dreamy;

            if (energy > 0.4 &&
                treble > 0.55)
            {
                return MusicMood.Uplifting;
            }

            if (bass > 0.55 &&
                treble < 0.25)
            {
                return MusicMood.Mysterious;
            }

            if (bpm > 0 &&
                bpm < 80 &&
                energy < 0.4)
            {
                return MusicMood.Calm;
            }

            return MusicMood.Unknown;
        }

        // ==========================================
        // MOOD STABILITY
        // ==========================================

        private void UpdateStableMood(
            MusicMood detectedMood,
            double deltaTime)
        {
            if (detectedMood == stableMood)
            {
                candidateMood = detectedMood;

                candidateDuration = 0;

                return;
            }

            if (detectedMood != candidateMood)
            {
                candidateMood = detectedMood;

                candidateDuration = 0;

                return;
            }

            candidateDuration += deltaTime;

            double requiredDuration =
                stableMood == MusicMood.Unknown
                    ? 0.8
                    : 2.0;

            if (candidateDuration >=
                requiredDuration)
            {
                stableMood = candidateMood;

                candidateDuration = 0;
            }
        }

        // ==========================================
        // BEAT AND BPM ANALYSIS
        // ==========================================

        private void UpdateBpm(
            double bpm,
            double deltaTime)
        {
            if (!double.IsFinite(bpm) ||
                bpm < 40 ||
                bpm > 240)
            {
                return;
            }

            if (smoothedBpm <= 0)
            {
                smoothedBpm = bpm;

                return;
            }

            smoothedBpm = Smooth(
                smoothedBpm,
                bpm,
                deltaTime,
                2.0);
        }

        private bool DetectBeat(
            double strength,
            double now)
        {
            bool risingEdge =
                strength >= 0.55 &&
                previousBeatStrength < 0.55;

            double minimumInterval =
                smoothedBpm > 0
                    ? Math.Clamp(
                        60 / smoothedBpm * 0.45,
                        0.15,
                        0.4)
                    : 0.2;

            bool beat =
                risingEdge &&

                now - lastBeatTime >=
                    minimumInterval;

            previousBeatStrength = strength;

            if (beat)
                lastBeatTime = now;

            return beat;
        }

        // ==========================================
        // BUILDUP DETECTION
        // ==========================================

        private bool DetectBuildUp(
            double trend,
            double deltaTime,
            double now)
        {
            if (analysisDuration < 3)
                return false;

            if (trend > 0.10 &&
                smoothedEnergy > 0.35)
            {
                buildUpDuration += deltaTime;
            }
            else
            {
                buildUpDuration = Math.Max(
                    0,
                    buildUpDuration -
                    deltaTime * 2);
            }

            bool building =
                buildUpDuration >= 0.7;

            if (building)
                lastBuildUpTime = now;

            return building;
        }

        // ==========================================
        // DROP DETECTION
        // ==========================================

        private bool DetectDrop(
            double energy,
            double bass,
            bool isBeat,
            double now)
        {
            if (analysisDuration < 3)
                return false;

            bool recentBuildUp =
                now - lastBuildUpTime < 3;

            bool suddenIncrease =
                energy - longTermEnergy > 0.22;

            bool strongBass =
                bass > 0.65;

            bool cooldownComplete =
                now - lastDropTime > 2.5;

            bool drop =
                isBeat &&
                recentBuildUp &&
                suddenIncrease &&
                strongBass &&
                cooldownComplete;

            if (drop)
            {
                lastDropTime = now;

                buildUpDuration = 0;

                lastBuildUpTime = -10;
            }

            return drop;
        }

        // ==========================================
        // GENERATIVE ANIMATION PARAMETERS
        // ==========================================

        private void ConfigureAnimation(
            MusicMoodResult result,
            LyricAnalysisResult? lyrics)
        {
            double energy = result.Energy;

            double emotionIntensity =
                Normalize(
                    lyrics?.EmotionalIntensity
                    ?? 0.3);

            switch (result.Mood)
            {
                case MusicMood.Calm:

                    result.MotionStyle =
                        MusicMotionStyle.Floating;

                    result.AnimationSpeed = 0.65;

                    result.MovementDistance = 20;

                    result.RotationIntensity = 0.2;

                    result.ParticleIntensity = 0.15;

                    result.SuggestedColor =
                        Color.FromRgb(
                            147, 197, 253);

                    break;

                case MusicMood.Dreamy:

                    result.MotionStyle =
                        MusicMotionStyle.Floating;

                    result.AnimationSpeed = 0.75;

                    result.MovementDistance = 35;

                    result.RotationIntensity = 0.4;

                    result.ParticleIntensity = 0.65;

                    result.SuggestedColor =
                        Color.FromRgb(
                            192, 132, 252);

                    break;

                case MusicMood.Romantic:

                    result.MotionStyle =
                        MusicMotionStyle.Flowing;

                    result.AnimationSpeed = 0.85;

                    result.MovementDistance = 40;

                    result.RotationIntensity = 0.5;

                    result.ParticleIntensity = 0.45;

                    result.SuggestedColor =
                        Color.FromRgb(
                            251, 113, 133);

                    break;

                case MusicMood.Melancholic:

                    result.MotionStyle =
                        MusicMotionStyle.Smooth;

                    result.AnimationSpeed = 0.6;

                    result.MovementDistance = 25;

                    result.RotationIntensity = 0.15;

                    result.ParticleIntensity = 0.3;

                    result.SuggestedColor =
                        Color.FromRgb(
                            96, 165, 250);

                    break;

                case MusicMood.Uplifting:

                    result.MotionStyle =
                        MusicMotionStyle.Spring;

                    result.AnimationSpeed = 1.15;

                    result.MovementDistance = 55;

                    result.RotationIntensity = 0.7;

                    result.ParticleIntensity = 0.6;

                    result.SuggestedColor =
                        Color.FromRgb(
                            250, 204, 21);

                    break;

                case MusicMood.Energetic:

                    result.MotionStyle =
                        MusicMotionStyle.Spring;

                    result.AnimationSpeed = 1.4;

                    result.MovementDistance = 75;

                    result.RotationIntensity = 1.2;

                    result.ParticleIntensity = 0.8;

                    result.SuggestedColor =
                        Color.FromRgb(
                            74, 222, 128);

                    break;

                case MusicMood.Aggressive:

                    result.MotionStyle =
                        MusicMotionStyle.Impact;

                    result.AnimationSpeed = 1.65;

                    result.MovementDistance = 95;

                    result.RotationIntensity = 1.6;

                    result.ParticleIntensity = 0.9;

                    result.SuggestedColor =
                        Color.FromRgb(
                            249, 115, 22);

                    break;

                case MusicMood.Dramatic:

                    result.MotionStyle =
                        MusicMotionStyle.Cinematic;

                    result.AnimationSpeed = 0.95;

                    result.MovementDistance = 65;

                    result.RotationIntensity = 0.4;

                    result.ParticleIntensity = 0.45;

                    result.SuggestedColor =
                        Color.FromRgb(
                            248, 113, 113);

                    break;

                case MusicMood.Mysterious:

                    result.MotionStyle =
                        MusicMotionStyle.Flowing;

                    result.AnimationSpeed = 0.8;

                    result.MovementDistance = 45;

                    result.RotationIntensity = 0.6;

                    result.ParticleIntensity = 0.55;

                    result.SuggestedColor =
                        Color.FromRgb(
                            129, 140, 248);

                    break;

                default:

                    result.MotionStyle =
                        MusicMotionStyle.Smooth;

                    result.AnimationSpeed = 1;

                    result.MovementDistance = 40;

                    result.RotationIntensity = 0.5;

                    result.ParticleIntensity = 0.3;

                    result.SuggestedColor =
                        Colors.White;

                    break;
            }

            // Adjust the mood profile using
            // actual musical energy.

            result.AnimationSpeed *=
                0.75 + energy * 0.65;

            result.AnimationIntensity =
                Math.Clamp(
                    0.45 +
                    energy * 0.9 +
                    emotionIntensity * 0.35,
                    0.3,
                    2.0);

            result.MovementDistance *=
                0.6 + energy * 0.8;

            result.GlowIntensity =
                Math.Clamp(
                    0.2 +
                    energy * 0.5 +
                    result.Treble * 0.3,
                    0,
                    1);

            result.TypographyScale =
                1 +
                energy * 0.15 +
                emotionIntensity * 0.12;

            // Tempo-aware transitions.

            result.TransitionMilliseconds =
                Math.Clamp(
                    result.BeatIntervalMilliseconds *
                    0.8 /
                    Math.Max(
                        0.3,
                        result.AnimationSpeed),
                    150,
                    1200);

            // Gradually increase movement
            // during musical buildups.

            if (result.IsBuildUp)
            {
                result.AnimationIntensity *= 1.15;

                result.ParticleIntensity *= 1.2;

                result.GlowIntensity *= 1.15;
            }

            // Short impact on detected beats.

            if (result.IsBeat)
            {
                result.TypographyScale +=
                    result.BeatStrength * 0.12;
            }

            // Stronger impact on estimated drops.

            if (result.IsDrop)
            {
                result.MotionStyle =
                    MusicMotionStyle.Impact;

                result.AnimationIntensity *= 1.4;

                result.MovementDistance *= 1.3;

                result.ParticleIntensity = 1;

                result.TypographyScale += 0.2;
            }

            // Keep values within safe limits.

            result.AnimationSpeed =
                Math.Clamp(
                    result.AnimationSpeed,
                    0.3,
                    2.5);

            result.AnimationIntensity =
                Math.Clamp(
                    result.AnimationIntensity,
                    0,
                    3);

            result.ParticleIntensity =
                Normalize(
                    result.ParticleIntensity);

            result.GlowIntensity =
                Normalize(
                    result.GlowIntensity);

            result.MovementDistance =
                Math.Clamp(
                    result.MovementDistance,
                    0,
                    150);

            result.TypographyScale =
                Math.Clamp(
                    result.TypographyScale,
                    1,
                    1.6);

            if (!result.HasAudioSignal)
            {
                result.ParticleIntensity *= 0.25;

                result.AnimationIntensity *= 0.5;

                result.GlowIntensity *= 0.4;
            }
        }

        // ==========================================
        // ENERGY CLASSIFICATION
        // ==========================================

        private static MusicEnergyLevel GetEnergyLevel(
            double energy)
        {
            if (energy < 0.015)
                return MusicEnergyLevel.Silent;

            if (energy < 0.15)
                return MusicEnergyLevel.VeryLow;

            if (energy < 0.35)
                return MusicEnergyLevel.Low;

            if (energy < 0.6)
                return MusicEnergyLevel.Medium;

            if (energy < 0.85)
                return MusicEnergyLevel.High;

            return MusicEnergyLevel.Extreme;
        }

        private double CalculateConfidence(
            bool hasAudioSignal)
        {
            if (!hasAudioSignal ||
                stableMood == MusicMood.Unknown)
            {
                return 0;
            }

            double durationConfidence =
                Math.Clamp(
                    analysisDuration / 5,
                    0,
                    1);

            double tempoConfidence =
                smoothedBpm > 0
                    ? 0.2
                    : 0;

            return Math.Clamp(
                durationConfidence * 0.8 +
                tempoConfidence,
                0,
                1);
        }

        // ==========================================
        // TIME-BASED SMOOTHING
        // ==========================================

        private static double Smooth(
            double current,
            double target,
            double deltaTime,
            double timeConstant)
        {
            double factor =
                1 - Math.Exp(
                    -deltaTime /
                    Math.Max(
                        0.001,
                        timeConstant));

            return current +
                (target - current) * factor;
        }

        private static double Normalize(
            double value)
        {
            if (!double.IsFinite(value))
                return 0;

            return Math.Clamp(
                value,
                0,
                1);
        }

        // ==========================================
        // RESET BETWEEN SONGS
        // ==========================================

        public void Reset()
        {
            currentTrack = "";

            lastUpdateTime = 0;

            lastBeatTime = -10;

            lastDropTime = -10;

            lastBuildUpTime = -10;

            smoothedEnergy = 0;

            longTermEnergy = 0;

            smoothedBass = 0;

            smoothedMid = 0;

            smoothedTreble = 0;

            smoothedBpm = 0;

            previousBeatStrength = 0;

            analysisDuration = 0;

            candidateDuration = 0;

            buildUpDuration = 0;

            stableMood = MusicMood.Unknown;

            candidateMood = MusicMood.Unknown;

            initialized = false;

            clock.Restart();

            Current = new MusicMoodResult();
        }
    }
}