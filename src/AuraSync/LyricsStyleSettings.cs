using System.Windows.Media;

namespace AuraSync
{
    public class LyricsStyleSettings
    {
        public LyricsSelectionMode SelectionMode
        {
            get;
            set;
        } = LyricsSelectionMode.Manual;

        public LyricsStyle SelectedStyle
        {
            get;
            set;
        } = LyricsStyle.RomanticAesthetic;

        public Color TextColor
        {
            get;
            set;
        } = Colors.White;

        public Color AccentColor
        {
            get;
            set;
        } = Color.FromRgb(255, 52, 105);

        public double FontSize
        {
            get;
            set;
        } = 48;

        public string FontFamily
        {
            get;
            set;
        } = "Segoe UI";

        public double Opacity
        {
            get;
            set;
        } = 1.0;

        public double AnimationSpeed
        {
            get;
            set;
        } = 1.0;

        public double AnimationIntensity
        {
            get;
            set;
        } = 1.0;

        public double RotationIntensity
        {
            get;
            set;
        } = 1.0;

        public double GlowIntensity
        {
            get;
            set;
        } = 50;

        public double PositionX
        {
            get;
            set;
        } = 0.5;

        public double PositionY
        {
            get;
            set;
        } = 0.5;

        public bool EnableDecorations
        {
            get;
            set;
        } = true;

        public bool EnableAnimations
        {
            get;
            set;
        } = true;

        public bool EnableGlow
        {
            get;
            set;
        } = true;

        public bool ShowNextLyric
        {
            get;
            set;
        } = true;

        public bool UseAutomaticAccent
        {
            get;
            set;
        } = true;
    }
}