namespace AuraSync
{
    // Treat analysis results as read-only; owned by the shared engine.
    public sealed class AnimationIntelligenceContext
    {
        public LyricAnalysisResult Lyrics { get; }
        public MusicMoodResult Music { get; }
        public LyricTimingFrame? Timing { get; }
        public LyricsStyle Style { get; }
        public string TrackKey { get; }
        public AnimationIntelligenceContext(LyricAnalysisResult lyrics, MusicMoodResult music,
            LyricTimingFrame? timing, LyricsStyle style, string trackKey)
        {
            Lyrics = lyrics; Music = music; Timing = timing; Style = style; TrackKey = trackKey;
        }
    }
}
