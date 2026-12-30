namespace AuraSync
{
    public enum CharacterMotion
    {
        Fade,
        Scatter,
        Wave,
        Fall,
        Rise,
        Float,
        Impact,
        Shake,
        Spring,
        Typewriter,
        Dissolve,
        Burn,
        Elegant
    }

    public sealed class CharacterAnimationPlan
    {
        public CharacterMotion Motion { get; set; }

        public double Stagger { get; set; } = 0.35;

        public double Distance { get; set; } = 35;

        public double Rotation { get; set; } = 15;

        public double Intensity { get; set; } = 1;

        public bool ReactToBeat { get; set; }

        public bool ContinuousMotion { get; set; }
    }
}