using System.Windows.Controls;

namespace AuraSync
{
    public class KineticLyricsRenderer : ILyricsRenderer
    {
        private readonly Canvas canvas;
        private double previousPosition = -1;
        private bool disposed;

        private readonly KineticTypographyEngine engine;

        public LyricsStyle Style =>
            LyricsStyle.RomanticAesthetic;

        public KineticLyricsRenderer(Canvas canvas)
        {
            this.canvas = canvas;

            engine =
                new KineticTypographyEngine(canvas);
        }

        public void UpdateIntelligence(AnimationIntelligenceContext context)
        {
            if (!disposed) engine.UpdateIntelligence(context);
        }

        public void Render(
            string currentLyric,
            string nextLyric,
            bool animate = true)
        {
            if (disposed) return;
            engine.Render(
                currentLyric,
                animate);
        }

        public void UpdateSettings(
            LyricsStyleSettings settings)
        {
            if (disposed) return;
            canvas.Opacity = System.Math.Clamp(settings.Opacity, 0, 1);
            engine.UpdateMotionSettings(settings);

            engine.UpdateStyle(
                settings.TextColor,
                settings.FontSize);

            engine.UpdateAccent(
                settings.AccentColor);
        }

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (!disposed) engine.UpdateAudio(music);
        }

        public void UpdateTiming(LyricTimingFrame frame)
        {
            if (disposed) return;
            double position = frame.Position.TotalMilliseconds;
            bool seek = previousPosition >= 0 && (position < previousPosition || position - previousPosition > 500);
            previousPosition = position;
            if (!frame.HasLyrics) { Clear(); return; }
            if (seek) engine.Render(frame.CurrentLyric, false);
        }

        public void Clear()
        {
            if (disposed) return;
            previousPosition = -1;
            engine.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            engine.Dispose();
        }
    }
}