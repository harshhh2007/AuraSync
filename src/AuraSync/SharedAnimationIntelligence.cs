namespace AuraSync
{
    public sealed class SharedAnimationIntelligence
    {
        private readonly IntelligentLyricsAnalyzer semantic = new();
        private readonly MusicMoodAnalyzer mood = new();
        private string current = "", previous = "", next = "", track = "";
        private LyricAnalysisResult lyrics = new();
        private MusicMoodResult music = new();
        private LyricTimingFrame? timing;
        private LyricTimingFrame? previousFrame;
        public void SetLyrics(string text, string upcoming)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                current = previous = next = "";
                timing = previousFrame = null;
                lyrics = new();
                return;
            }
            if (current == text && next == upcoming) return;
            if (current != text) { previous = current; timing = null; }
            current = text; next = upcoming;
            lyrics = semantic.Analyze(current, previous, next);
        }
        public void UpdateAudio(MusicAnalysisInfo frame)
        {
            string key = string.IsNullOrWhiteSpace(frame.Title) ? "" : $"{frame.Title}|{frame.Artist}";
            if (track != key)
            {
                Reset(); track = key;
            }
            music = mood.Analyze(frame, lyrics);
        }
        public void UpdateTiming(LyricTimingFrame frame)
        {
            if (previousFrame != null && (frame.Position < previousFrame.Position ||
                (frame.Position - previousFrame.Position).TotalMilliseconds > 500 ||
                (frame.LineIndex != previousFrame.LineIndex && frame.LineIndex != previousFrame.LineIndex + 1)))
            {
                current = frame.CurrentLyric; next = frame.NextLyric; previous = "";
                lyrics = semantic.Analyze(current, previous, next);
            }
            SetLyrics(frame.CurrentLyric, frame.NextLyric);
            timing = previousFrame = frame;
        }
        public AnimationIntelligenceContext Snapshot(LyricsStyle style) =>
            new(lyrics, music, timing, style, track);
        public void Reset()
        {
            current = previous = next = track = "";
            lyrics = new(); music = new(); timing = previousFrame = null; mood.Reset();
        }
    }
}
