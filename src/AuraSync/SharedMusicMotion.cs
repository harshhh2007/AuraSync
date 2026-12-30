using System;

namespace AuraSync
{
    internal static class SharedMusicMotion
    {
        internal static double Unit(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
        internal static double Speed(AnimationIntelligenceContext? context) =>
            context?.Music is { IsPlaying: true, HasAudioSignal: true } m && double.IsFinite(m.AnimationSpeed)
                ? Math.Clamp(m.AnimationSpeed, 0.6, 1.7) : 1;
        internal static double Intensity(AnimationIntelligenceContext? context) =>
            context?.Music is { IsPlaying: true, HasAudioSignal: true } m && double.IsFinite(m.AnimationIntensity)
                ? Math.Clamp(m.AnimationIntensity, 0.45, 1.8) : 1;
        internal static MusicMoodResult? Match(AnimationIntelligenceContext? context, MusicAnalysisInfo music) =>
            context != null && context.TrackKey == $"{music.Title}|{music.Artist}" && context.Music.IsPlaying == music.IsPlaying
                ? context.Music : null;
    }
}
