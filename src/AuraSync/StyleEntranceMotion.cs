using System;
using System.Windows.Media.Animation;

namespace AuraSync
{
    internal sealed class StyleEntranceMotion
    {
        internal double X, Y, Scale = 1, DurationFactor = 1;
        internal bool Spring;
        internal static StyleEntranceMotion Create(LyricsStyle style, LyricAnalysisResult? lyric,
            AnimationIntelligenceContext? context, double intensity)
        {
            var p = new StyleEntranceMotion();
            double strength = style switch {
                LyricsStyle.Minimalist => .18, LyricsStyle.Karaoke => .25,
                LyricsStyle.DreamyLofi => .45, LyricsStyle.Cinematic => .65,
                LyricsStyle.ChatBubble => .45, LyricsStyle.FloatingCards => .7,
                _ => 1 };
            double a = Math.Clamp(intensity, 0, 3) * strength;
            p.Y = 18 * a;
            switch (lyric?.PrimaryAction)
            {
                case LyricAction.Falling: p.Y = -32*a; break;
                case LyricAction.Rising: case LyricAction.Growing: p.Y = 32*a; break;
                case LyricAction.Flying: p.X = -25*a; p.Y = 18*a; break;
                case LyricAction.Running: case LyricAction.Walking: case LyricAction.Searching:
                    p.X = -30*a; p.Y = 0; break;
                case LyricAction.Breaking: p.Scale = 1+.09*a; p.X = 12*a; break;
                case LyricAction.Exploding: case LyricAction.Dancing:
                    p.Scale = 1-.12*a; p.Spring = true; break;
                case LyricAction.Floating: case LyricAction.Fading: case LyricAction.Waiting:
                    p.Y = 8*a; p.DurationFactor = 1.25; break;
            }
            switch (lyric?.Emotion)
            {
                case LyricEmotion.Sad: case LyricEmotion.Lonely: case LyricEmotion.Nostalgic:
                case LyricEmotion.Heartbreak: p.DurationFactor *= 1.2; p.Spring = false; break;
                case LyricEmotion.Happy: case LyricEmotion.Energetic:
                    p.DurationFactor *= .85; p.Spring = true; p.Scale -= .06*a; break;
                case LyricEmotion.Dreamy: case LyricEmotion.Romantic:
                    p.DurationFactor *= 1.15; p.Spring = false; break;
            }
            if (context?.Music is { IsPlaying: true, HasAudioSignal: true, IsDrop: true })
            { p.Scale -= .08*a; p.DurationFactor *= .85; }
            if (style == LyricsStyle.Minimalist || style == LyricsStyle.Karaoke || style == LyricsStyle.DreamyLofi)
                p.Spring = false;
            if (style == LyricsStyle.NeonCyberpunk) { p.X = 0; p.Y = 0; }
            p.Scale = Math.Clamp(p.Scale, .72, 1.22);
            p.DurationFactor = Math.Clamp(p.DurationFactor, .65, 1.6);
            return p;
        }
        internal DoubleAnimation Animate(double from, double to, double milliseconds, bool spring = false)
            => new DoubleAnimation { From = from, To = to,
                Duration = TimeSpan.FromMilliseconds(Math.Clamp(milliseconds, 60, 1600)),
                FillBehavior = FillBehavior.Stop,
                EasingFunction = spring ? (IEasingFunction)new BackEase { Amplitude = .25, EasingMode = EasingMode.EaseOut }
                    : new CubicEase { EasingMode = EasingMode.EaseOut } };
    }
}
