using System;
using System.Windows.Controls;

namespace AuraSync
{
    public sealed class GenerativeAnimationEngine
        : IDisposable
    {
        private readonly IntelligentLyricsAnalyzer
            lyricsAnalyzer = new();

        private readonly MusicMoodAnalyzer
            musicAnalyzer = new();

        private readonly AdaptiveAnimationDirector
            director = new();

        private readonly DynamicSceneComposer composer = new();
        private readonly GenerativeMusicResponse musicResponse = new();

        private readonly ProceduralSceneGenerator
            generator;

        private LyricsStyleSettings settings = new();

        private LyricAnalysisResult?
            currentAnalysis;

        private string currentTrack = "";

        private string previousLyric = "";

        private string currentLyric = "";

        private int currentLineIndex = -1;

        private long currentLineStart = -1;

        private bool disposed;
        private bool fullyGenerative;
        private double previousPlayback = -1;

        public LyricAnalysisResult? CurrentAnalysis
            => currentAnalysis;

        private MusicMoodResult? sharedMood;
        public MusicMoodResult CurrentMusicMood
            => sharedMood ?? musicAnalyzer.Current;

        public AnimationScenePlan? CurrentScene
            => composer.Current ?? director.CurrentScene;

        public GenerativeAnimationEngine(
            Canvas canvas)
        {
            generator =
                new ProceduralSceneGenerator(canvas);
        }

        // ==========================================
        // SETTINGS
        // ==========================================

        public void UpdateSettings(
            LyricsStyleSettings newSettings)
        {
            if (disposed)
                return;

            bool modeChanged = fullyGenerative != (newSettings.SelectionMode == LyricsSelectionMode.FullyGenerative);
            settings = newSettings;
            fullyGenerative = settings.SelectionMode == LyricsSelectionMode.FullyGenerative;
            if (modeChanged) Reset();

            generator.UpdateSettings(settings);
        }

        // ==========================================
        // LIVE GENERATIVE PIPELINE
        // ==========================================

        public void Update(
            LyricTimingFrame timing,
            MusicAnalysisInfo music,
            string trackKey = "", AnimationIntelligenceContext? intelligence = null)
        {
            if (disposed)
                return;

            if (string.IsNullOrWhiteSpace(trackKey))
            {
                trackKey =
                    $"{music.Title}|{music.Artist}";
            }

            if (currentTrack != trackKey)
            {
                Reset();

                currentTrack = trackKey;
            }

            sharedMood = SharedMusicMotion.Match(intelligence, music);

            if (!music.IsPlaying)
            {
                musicResponse.Reset();
                if (sharedMood == null) musicAnalyzer.Analyze(
                    music, currentAnalysis);

                return;
            }

            if (!timing.HasLyrics ||
                string.IsNullOrWhiteSpace(
                    timing.CurrentLyric))
            {
                if (currentAnalysis != null || currentLineIndex >= 0)
                {
                    generator.Clear();
                    musicResponse.Reset();
                    composer.BreakContinuity();
                    director.Reset();
                    currentAnalysis = null;
                    currentLineIndex = -1;
                    currentLineStart = -1;
                    currentLyric = previousLyric = "";
                    previousPlayback = -1;
                }

                if (sharedMood == null) musicAnalyzer.Analyze(music);

                return;
            }

            double position = timing.Position.TotalMilliseconds;
            if (fullyGenerative && previousPlayback >= 0 &&
                (position < previousPlayback || position - previousPlayback > 500))
            {
                musicResponse.Reset();
                composer.BreakContinuity();
                director.Reset();
                generator.Clear();
                currentAnalysis = null;
                currentLineIndex = -1;
                currentLineStart = -1;
                currentLyric = previousLyric = "";
            }
            previousPlayback = position;

            bool newLine =

                currentAnalysis == null ||

                currentLineIndex !=
                    timing.LineIndex ||

                currentLineStart !=
                    timing.StartTime.Ticks ||

                currentLyric !=
                    timing.CurrentLyric;

            bool sharedMatches = intelligence != null && intelligence.TrackKey == trackKey &&
                intelligence.Lyrics.Text == timing.CurrentLyric && intelligence.Timing?.LineIndex == timing.LineIndex &&
                intelligence.Timing?.StartTime == timing.StartTime;

            if (newLine)
            {
                bool consecutive =
                    currentLineIndex >= 0 && timing.LineIndex ==
                    currentLineIndex + 1;

                previousLyric =
                    consecutive
                        ? currentLyric
                        : "";

                currentLyric =
                    timing.CurrentLyric;

                currentLineIndex =
                    timing.LineIndex;

                currentLineStart =
                    timing.StartTime.Ticks;

                currentAnalysis =
                    sharedMatches ? intelligence!.Lyrics : lyricsAnalyzer.Analyze(

                        currentLyric,

                        previousLyric,

                        timing.NextLyric);
            }

            // Analyze the audio continuously,
            // without reanalyzing the lyric text.

            MusicMoodResult mood = sharedMood ??
                musicAnalyzer.Analyze(

                    music,

                    currentAnalysis);

            // Generate a new scene only when
            // the lyric identity changes.

            AnimationScenePlan scene =
                director.Generate(

                    currentAnalysis!,

                    mood,

                    timing,

                    trackKey,

                    settings.AccentColor);

            if (fullyGenerative)
                scene = composer.Compose(scene, mood);

            // Keep composition stable; adapt only the live renderer input.
            if (fullyGenerative)
                mood = musicResponse.Update(position, mood);

            // Update persistent visual elements.

            generator.Render(

                scene,

                timing,

                mood);
        }

        // ==========================================
        // TRACK RESET
        // ==========================================

        public void Reset()
        {
            if (disposed) return;
            previousPlayback = -1;
            currentTrack = "";

            currentLyric = "";

            previousLyric = "";

            currentLineIndex = -1;

            currentLineStart = -1;

            currentAnalysis = null;
            sharedMood = null;

            musicAnalyzer.Reset();

            director.Reset();
            composer.Reset();
            musicResponse.Reset();

            generator.Clear();
        }

        public void Clear()
        {
            Reset();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            currentAnalysis = null;
            sharedMood = null;
            currentTrack = currentLyric = previousLyric = "";
            generator.Dispose();

            director.Reset();
            composer.Reset();
            musicResponse.Reset();

            musicAnalyzer.Reset();
        }
    }
}