using System;
using System.Windows.Controls;

namespace AuraSync
{
    public sealed class GenerativeLyricsRenderer
        : ILyricsRenderer
    {
        private readonly Canvas canvas;

        private readonly GenerativeAnimationEngine engine;

        private LyricsStyleSettings settings = new();

        private MusicAnalysisInfo latestMusic = new();

        private LyricTimingFrame? latestTiming;

        private string currentLyric = "";

        private string nextLyric = "";

        private bool disposed;
        private AnimationIntelligenceContext? intelligence;
        public void UpdateIntelligence(AnimationIntelligenceContext context) => intelligence = context;

        public LyricsStyle Style =>
            LyricsStyle.GenerativeAI;

        public LyricAnalysisResult? CurrentAnalysis =>
            engine.CurrentAnalysis;

        public MusicMoodResult CurrentMusicMood =>
            engine.CurrentMusicMood;

        public AnimationScenePlan? CurrentScene =>
            engine.CurrentScene;

        public GenerativeLyricsRenderer(Canvas canvas)
        {
            this.canvas = canvas;

            engine = new GenerativeAnimationEngine(canvas);

            canvas.Opacity = 1;
        }

        // ==========================================
        // SETTINGS
        // ==========================================

        public void UpdateSettings(
            LyricsStyleSettings newSettings)
        {
            if (disposed)
                return;

            settings = newSettings;

            // The procedural generator controls
            // its own scene opacity.

            canvas.Opacity = 1;

            engine.UpdateSettings(settings);
        }

        // ==========================================
        // LYRIC CONTENT
        // ==========================================

        public void Render(
            string current,
            string next,
            bool animate = true)
        {
            if (disposed)
                return;

            current ??= "";

            next ??= "";

            if (currentLyric != current)
            {
                latestTiming = null;
            }

            currentLyric = current;

            nextLyric = next;

            if (string.IsNullOrWhiteSpace(currentLyric))
            {
                Clear();
            }

            // Do not rebuild the canvas here.
            // UpdateTiming drives the generative engine.
        }

        // ==========================================
        // LIVE MUSIC ANALYSIS
        // ==========================================

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (disposed)
                return;

            latestMusic = music;

            // Cache audio information.
            // Rendering occurs in UpdateTiming so that
            // the scene is not updated twice per frame.
        }

        // ==========================================
        // SYNCHRONIZED LYRIC TIMING
        // ==========================================

        public void UpdateTiming(
            LyricTimingFrame frame)
        {
            if (disposed)
                return;

            latestTiming = frame;

            if (!frame.HasLyrics ||
                string.IsNullOrWhiteSpace(
                    frame.CurrentLyric))
            {
                engine.Clear();

                return;
            }

            currentLyric = frame.CurrentLyric;

            nextLyric = frame.NextLyric;

            if (!latestMusic.IsPlaying)
                return;

            string trackKey =
                $"{latestMusic.Title}|" +
                $"{latestMusic.Artist}";

            engine.Update(
                frame,
                latestMusic,
                trackKey, intelligence);
        }

        // ==========================================
        // CLEANUP
        // ==========================================

        public void Clear()
        {
            if (disposed)
                return;

            currentLyric = "";

            nextLyric = "";

            latestTiming = null;
            intelligence = null;

            engine.Clear();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            latestTiming = null;

            engine.Dispose();
        }
    }
}