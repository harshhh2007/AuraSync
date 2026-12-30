using System;

namespace AuraSync
{
    // Per-engine response; never mutate the shared intelligence snapshot.
    public sealed class GenerativeMusicResponse
    {
        private readonly MusicDrivenMotionEngine motion = new();
        public void Reset() => motion.Reset();
        private static double Safe(double value, double fallback) => double.IsFinite(value) ? value : fallback;
        public MusicMoodResult Update(double position, MusicMoodResult source)
        {
            motion.Update(position, source);
            bool active = source.IsPlaying && source.HasAudioSignal;
            double tempo = Math.Clamp(Safe(source.BPM, 100), 40, 240);
            if (source.BPM < 40 || !double.IsFinite(source.BPM)) tempo = 100;
            double speed = active ? Math.Clamp(0.85 + (tempo - 100) / 400 + motion.Energy * 0.18, 0.65, 1.35) : 1;
            double intensity = active ? Math.Clamp(0.85 + motion.Bass * 0.18 + motion.Build * 0.12 + motion.Drop * 0.18, 0.85, 1.33) : 1;
            return new MusicMoodResult
            {
                Mood = source.Mood, MotionStyle = source.MotionStyle, EnergyLevel = source.EnergyLevel,
                IsPlaying = source.IsPlaying, HasAudioSignal = source.HasAudioSignal,
                IsBeat = source.IsBeat, IsBuildUp = source.IsBuildUp, IsDrop = source.IsDrop,
                BPM = source.BPM, Energy = motion.Energy, Bass = motion.Bass, Mid = source.Mid,
                Treble = motion.Treble, BeatStrength = source.BeatStrength,
                EnergyTrend = source.EnergyTrend, BeatIntervalMilliseconds = source.BeatIntervalMilliseconds,
                AnimationSpeed = Math.Clamp(Safe(source.AnimationSpeed, 1) * speed, 0.35, 2.2),
                AnimationIntensity = Math.Clamp(Safe(source.AnimationIntensity, 1) * intensity, 0, 2.2),
                MovementDistance = Math.Clamp(Safe(source.MovementDistance, 40) * (active ? 0.9 + motion.Bass * 0.25 + motion.Treble * 0.10 : 1), 0, 120),
                RotationIntensity = source.RotationIntensity, ParticleIntensity = source.ParticleIntensity,
                GlowIntensity = source.GlowIntensity, TransitionMilliseconds = source.TransitionMilliseconds,
                TypographyScale = source.TypographyScale, Confidence = source.Confidence, SuggestedColor = source.SuggestedColor
            };
        }
    }
}
