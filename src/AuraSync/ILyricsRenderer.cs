using System;

namespace AuraSync
{
    public interface ILyricsRenderer : IDisposable
    {
        LyricsStyle Style { get; }

        void Render(
            string currentLyric,
            string nextLyric,
            bool animate = true);

        void UpdateSettings(
            LyricsStyleSettings settings);

        void UpdateAudio(
            MusicAnalysisInfo music);

        void UpdateTiming(
            LyricTimingFrame frame)
        {
        }

        void UpdateIntelligence(AnimationIntelligenceContext context) { }

        void Clear();
    }
}