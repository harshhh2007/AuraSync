using System.Windows.Media;

namespace AuraSync
{
    public enum MusicMood
    {
        Unknown,
        Calm,
        Dreamy,
        Romantic,
        Melancholic,
        Uplifting,
        Energetic,
        Aggressive,
        Dramatic,
        Mysterious
    }

    public enum MusicMotionStyle
    {
        Smooth,
        Floating,
        Flowing,
        Spring,
        Impact,
        Glitch,
        Cinematic,
        Pulse
    }

    public enum MusicEnergyLevel
    {
        Silent,
        VeryLow,
        Low,
        Medium,
        High,
        Extreme
    }

    public sealed class MusicMoodResult
    {
        public MusicMood Mood { get; set; }
            = MusicMood.Unknown;

        public MusicMotionStyle MotionStyle { get; set; }
            = MusicMotionStyle.Smooth;

        public MusicEnergyLevel EnergyLevel { get; set; }
            = MusicEnergyLevel.Silent;

        public bool IsPlaying { get; set; }

        public bool HasAudioSignal { get; set; }

        public bool IsBeat { get; set; }

        public bool IsBuildUp { get; set; }

        public bool IsDrop { get; set; }

        public double BPM { get; set; }

        public double Energy { get; set; }

        public double Bass { get; set; }

        public double Mid { get; set; }

        public double Treble { get; set; }

        public double BeatStrength { get; set; }

        public double EnergyTrend { get; set; }

        public double BeatIntervalMilliseconds
        {
            get; set;
        } = 600;

        public double AnimationSpeed
        {
            get; set;
        } = 1;

        public double AnimationIntensity
        {
            get; set;
        } = 1;

        public double MovementDistance
        {
            get; set;
        } = 40;

        public double RotationIntensity
        {
            get; set;
        } = 1;

        public double ParticleIntensity
        {
            get; set;
        } = 0.3;

        public double GlowIntensity
        {
            get; set;
        } = 0.5;

        public double TransitionMilliseconds
        {
            get; set;
        } = 500;

        public double TypographyScale
        {
            get; set;
        } = 1;

        public double Confidence { get; set; }

        public Color SuggestedColor
        {
            get; set;
        } = Colors.White;
    }
}