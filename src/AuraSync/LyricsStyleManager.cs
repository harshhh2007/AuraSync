using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace AuraSync
{
    public class LyricsStyleManager : IDisposable
    {
        private readonly Canvas canvas;
        private readonly SharedAnimationIntelligence intelligence = new();

        public AnimationIntelligenceContext Intelligence => intelligence.Snapshot(ActiveStyle);

        private void PublishIntelligence()
        {
            // The new engine analyzes each line once locally; skip unused
            // per-frame intelligence snapshots for its renderers.
            if(!UsesMotionRenderer) activeRenderer?.UpdateIntelligence(Intelligence);
        }
        internal bool UsesMotionRenderer => activeRenderer is Phase22LyricsRenderer or MotionChatRenderer or GenerativeLyricsDirector or Solid3DLyricsRenderer or LiquidMotionLyricsRenderer or WordStackLyricsRenderer or CinematicLyricsRenderer or MotionStudioRenderer;

        private readonly AutomaticStyleSelector
            automaticSelector = new();

        private readonly Random random = new();

        private readonly Dictionary<
            LyricsStyle,
            Func<Canvas, ILyricsRenderer>>
            renderers = new();

        private ILyricsRenderer? activeRenderer;

        private LyricsStyleSettings settings = new();

        private MusicAnalysisInfo? latestMusic;

        private LyricTimingFrame? latestTiming;

        private LyricsSelectionMode previousMode =
            LyricsSelectionMode.Manual;

        private string currentLyric = "";
        private string previousActualLyric = "";

        private string nextLyric = "";

        private string currentTrack = "";
        private string playbackTrack = "";
        private LyricTimingFrame? previousPlaybackFrame;

        private void AcceptAudio(MusicAnalysisInfo music)
        {
            string key = string.IsNullOrWhiteSpace(music.Title) ? "" : $"{music.Title}|{music.Artist}";
            if (key != playbackTrack)
            {
                playbackTrack = key;
                currentLyric = nextLyric = previousActualLyric = "";
                latestTiming = previousPlaybackFrame = null;
                intelligence.Reset();
                activeRenderer?.Clear();
            }
            latestMusic = music;
            intelligence.UpdateAudio(music);
            PublishIntelligence();
        }

        private bool disposed;

        public LyricsStyle ActiveStyle
        {
            get;
            private set;
        } = LyricsStyle.RomanticAesthetic;

        public LyricsStyleSettings Settings =>
            settings;

        public event Action<LyricsStyle>?
            StyleChanged;

        // ==========================================
        // INITIALIZATION
        // ==========================================

        public LyricsStyleManager(Canvas canvas)
        {
            this.canvas = canvas;

            // All saved style IDs now use the common Motion Lyrics drawing engine.
            RegisterPhase22Styles();

            SwitchStyle(
                LyricsStyle.RomanticAesthetic);
        }

        private void RegisterPhase22Styles()
        {
            foreach (LyricsStyle value in Phase22LyricsRenderer.Styles)
            {
                LyricsStyle style = value;
                RegisterRenderer(style, target => style == LyricsStyle.MotionStudio
                    ? (ILyricsRenderer)new MotionStudioRenderer(target)
                    : CinematicLyricsRenderer.Supports(style)
                    ? (ILyricsRenderer)new CinematicLyricsRenderer(target,style)
                    : style==LyricsStyle.WordStack
                    ? (ILyricsRenderer)new WordStackLyricsRenderer(target)
                    : style==LyricsStyle.LiquidMotion
                    ? (ILyricsRenderer)new LiquidMotionLyricsRenderer(target)
                    : style==LyricsStyle.Solid3D
                    ? (ILyricsRenderer)new Solid3DLyricsRenderer(target)
                    : style==LyricsStyle.GenerativeAI
                    ? (ILyricsRenderer)new GenerativeLyricsDirector(target)
                    : MotionChatRenderer.IsChatStyle(style)
                    ? (ILyricsRenderer)new MotionChatRenderer(target, style)
                    : new Phase22LyricsRenderer(target, style));
            }
        }

        // ==========================================
        // RENDERER REGISTRATION
        // ==========================================

        public void RegisterRenderer(
            LyricsStyle style,
            Func<Canvas, ILyricsRenderer> factory)
        {
            if (!disposed)
            {
                renderers[style] = factory;
            }
        }

        public LyricsStyle[] GetAvailableStyles()
        {
            return renderers.Keys
                .OrderBy(style => (int)style)
                .ToArray();
        }

        public bool IsStyleAvailable(
            LyricsStyle style)
        {
            return renderers.ContainsKey(style);
        }

        // ==========================================
        // DISPLAY NAMES
        // ==========================================

        public static string GetStyleName(
            LyricsStyle style)
        {
            return style switch
            {
                LyricsStyle.RomanticAesthetic =>
                    "Romantic Aesthetic",

                LyricsStyle.Cinematic =>
                    "Cinematic",

                LyricsStyle.Minimalist =>
                    "Minimalist",

                LyricsStyle.HipHop =>
                    "Hip-Hop / Rap",

                LyricsStyle.NeonCyberpunk =>
                    "Neon Cyberpunk",

                LyricsStyle.DreamyLofi =>
                    "Dreamy / Lofi",

                LyricsStyle.Karaoke =>
                    "Karaoke",

                LyricsStyle.KineticCollage =>
                    "Kinetic Collage",

                LyricsStyle.DynamicIsland =>
                    "Dynamic Island",

                LyricsStyle.Constellation =>
                    "Constellation",

                LyricsStyle.EmojiLyrics =>
                    "Emoji Lyrics",

                LyricsStyle.FloatingCards =>
                    "Floating Cards",

                LyricsStyle.ChatBubble =>
                    "Modern Chat",

                LyricsStyle.GenerativeAI =>
                    "Generative AI (Adaptive)",

                LyricsStyle.GlassVerse => "Glass Verse",
                LyricsStyle.AuroraKaraoke => "Aurora Karaoke",
                LyricsStyle.VelvetCinema => "Velvet Cinema",
                LyricsStyle.EchoType => "Echo Type",
                LyricsStyle.OrbitVerse => "Orbit Verse",
                LyricsStyle.PrismCascade => "Prism Cascade",
                LyricsStyle.Typewriter => "Typewriter",
                LyricsStyle.FocusFlow => "Focus Flow",
                LyricsStyle.PulseTypography => "Pulse Typography",
                LyricsStyle.HorizonScroll => "Horizon Scroll",

                LyricsStyle.MotionDepth => "3D Kinetic",
                LyricsStyle.MotionGraphicsPro => "Motion Graphics Pro",
                LyricsStyle.ConversationPro => "Liquid Chat",
                LyricsStyle.SemanticEmoji => "Semantic Emoji",
                LyricsStyle.Liquid3D => "Liquid 3D",
                LyricsStyle.ParticleVerse => "Particle Verse",
                LyricsStyle.DepthChat => "3D Chat",
                LyricsStyle.RomanticChat => "Romantic Chat",
                LyricsStyle.KineticChat => "Kinetic Chat",
                LyricsStyle.MinimalChat => "Minimal Chat",
                LyricsStyle.Solid3D => "Solid 3D • Mesh Lyrics",
                LyricsStyle.LiquidMotion => "Liquid Motion • Inner Flow",
                LyricsStyle.WordStack => "Word Stack • Depth Drop",
                LyricsStyle.GravityLyrics => "Gravity Lyrics",
                LyricsStyle.LiquidGlassTypography => "Liquid Glass Typography",
                LyricsStyle.ParticleMorph => "Particle Morph",
                LyricsStyle.InfiniteDepth => "Infinite Depth",
                LyricsStyle.SemanticCinema => "Semantic Cinema",
                LyricsStyle.MotionStudio => "Motion Studio",

                _ => style.ToString()
            };
        }

        // ==========================================
        // SETTINGS
        // ==========================================

        public void UpdateSettings(
            LyricsStyleSettings newSettings)
        {
            if (disposed)
                return;

            bool modeChanged =
                previousMode !=
                newSettings.SelectionMode;

            settings = newSettings;

            previousMode =
                settings.SelectionMode;

            ILyricsRenderer? previousRenderer =
                activeRenderer;

            if (settings.SelectionMode ==
                LyricsSelectionMode.Manual)
            {
                SwitchStyle(
                    settings.SelectedStyle);
            }
            else if (settings.SelectionMode == LyricsSelectionMode.FullyGenerative)
            {
                SwitchStyle(LyricsStyle.GenerativeAI);
            }
            else if (modeChanged)
            {
                currentTrack = "";

                if (latestMusic != null)
                {
                    OnTrackChanged(latestMusic);
                }
            }

            // A newly created renderer has already
            // received settings inside SwitchStyle.

            if (ReferenceEquals(
                previousRenderer,
                activeRenderer))
            {
                activeRenderer?.UpdateSettings(
                    settings);

                RestoreTiming();
            }
        }

        // ==========================================
        // MANUAL MODE
        // ==========================================

        public void SelectManualStyle(
            LyricsStyle style)
        {
            if (disposed ||
                !IsStyleAvailable(style))
            {
                return;
            }

            settings.SelectionMode =
                LyricsSelectionMode.Manual;

            previousMode =
                LyricsSelectionMode.Manual;

            settings.SelectedStyle = style;

            SwitchStyle(style);
        }

        // ==========================================
        // AUTOMATIC MODE
        // ==========================================

        public void EnableAutomaticMode()
        {
            if (disposed)
                return;

            settings.SelectionMode =
                LyricsSelectionMode.Automatic;

            previousMode =
                LyricsSelectionMode.Automatic;

            currentTrack = "";

            if (latestMusic != null)
            {
                OnTrackChanged(latestMusic);
            }
        }

        // ==========================================
        // SHUFFLE MODE
        // ==========================================

        public void EnableFullyGenerativeMode()
        {
            if (disposed) return;
            settings.SelectionMode = LyricsSelectionMode.FullyGenerative;
            previousMode = LyricsSelectionMode.FullyGenerative;
            currentTrack = "";
            SwitchStyle(LyricsStyle.GenerativeAI);
        }

        public void EnableShuffleMode()
        {
            if (disposed)
                return;

            settings.SelectionMode =
                LyricsSelectionMode.Shuffle;

            previousMode =
                LyricsSelectionMode.Shuffle;

            currentTrack = "";

            if (latestMusic != null &&
                latestMusic.IsPlaying &&
                !string.IsNullOrWhiteSpace(
                    latestMusic.Title))
            {
                OnTrackChanged(latestMusic);
            }
            else
            {
                SelectRandomStyle();
            }
        }

        // ==========================================
        // TRACK CHANGE
        // ==========================================

        public void OnTrackChanged(
            MusicAnalysisInfo music)
        {
            if (disposed)
                return;

            AcceptAudio(music);

            if (string.IsNullOrWhiteSpace(
                music.Title))
            {
                currentTrack = "";

                activeRenderer?.UpdateAudio(music);

                return;
            }

            if (!music.IsPlaying)
            {
                activeRenderer?.UpdateAudio(music);

                return;
            }

            string track =
                $"{music.Title}|{music.Artist}";

            if (track == currentTrack)
            {
                activeRenderer?.UpdateAudio(music);

                return;
            }

            currentTrack = track;

            switch (settings.SelectionMode)
            {
                case LyricsSelectionMode.Manual:

                    SwitchStyle(
                        settings.SelectedStyle);

                    break;

                case LyricsSelectionMode.Automatic:

                    SelectAutomaticStyle(music);

                    break;

                case LyricsSelectionMode.FullyGenerative:
                    SwitchStyle(LyricsStyle.GenerativeAI);
                    break;

                case LyricsSelectionMode.Shuffle:

                    SelectRandomStyle();

                    break;
            }

            activeRenderer?.UpdateAudio(music);
        }

        // ==========================================
        // AUTOMATIC STYLE SELECTION
        // ==========================================

        private void SelectAutomaticStyle(
            MusicAnalysisInfo music)
        {
            LyricsStyle recommended = automaticSelector.SelectStyle(music);

            // Keep existing selection as a fallback. New styles are selected
            // by the same measured audio features; no network or AI service.
            if (music.IsPlaying && music.Energy >= .005)
            {
                if (music.Energy > .83 && music.Bass > .58) recommended = LyricsStyle.MotionDepth;
                else if (music.BPM >= 155 && music.Energy > .65) recommended = LyricsStyle.MotionGraphicsPro;
                else if (music.Energy > .58 && music.Treble > .66) recommended = LyricsStyle.ParticleVerse;
                else if (music.Treble > music.Mid + .28) recommended = LyricsStyle.PrismCascade;
                else if (music.BPM >= 140 && music.Energy > .48) recommended = LyricsStyle.Typewriter;
                else if (music.Energy > .64) recommended = LyricsStyle.AuroraKaraoke;
                else if (music.Bass > music.Treble + .22) recommended = LyricsStyle.EchoType;
                else if (music.Energy < .16) recommended = LyricsStyle.VelvetCinema;
                else if (music.Energy < .29) recommended = LyricsStyle.HorizonScroll;
                else if (music.Treble > music.Mid + .10) recommended = LyricsStyle.OrbitVerse;
                else if (music.Mid > .48) recommended = LyricsStyle.FocusFlow;
                else if (music.BPM >= 95 && music.BPM < 125) recommended = LyricsStyle.GlassVerse;
            }

            if (!IsStyleAvailable(recommended))
            {
                recommended =
                    LyricsStyle.RomanticAesthetic;
            }

            SwitchStyle(recommended);
        }

        // ==========================================
        // RANDOM STYLE SELECTION
        // ==========================================

        private void SelectRandomStyle()
        {
            var available = renderers.Keys
                .Where(style =>
                    style != ActiveStyle && style != LyricsStyle.MotionStudio)
                .ToArray();

            if (available.Length == 0)
                return;

            SwitchStyle(
                available[
                    random.Next(available.Length)]);
        }

        public void ShuffleNow()
        {
            if (disposed || settings.SelectionMode == LyricsSelectionMode.FullyGenerative)
                return;

            SelectRandomStyle();

            if (settings.SelectionMode ==
                LyricsSelectionMode.Manual)
            {
                settings.SelectedStyle =
                    ActiveStyle;
            }
        }

        // ==========================================
        // SWITCH ACTIVE RENDERER
        // ==========================================

        public void SwitchStyle(
            LyricsStyle style)
        {
            if (disposed)
                return;

            if (settings.SelectionMode == LyricsSelectionMode.FullyGenerative)
                style = LyricsStyle.GenerativeAI;

            if (!renderers.TryGetValue(
                style,
                out var factory))
            {
                style =
                    LyricsStyle.RomanticAesthetic;

                factory = renderers[style];
            }

            if (activeRenderer != null &&
                ActiveStyle == style)
            {
                return;
            }

            activeRenderer?.Dispose();

            canvas.Children.Clear();

            // Prevent opacity settings from the
            // previous renderer affecting the next.

            canvas.Opacity = 1;

            activeRenderer = factory(canvas);

            ActiveStyle = style;
            PublishIntelligence();

            activeRenderer.UpdateSettings(
                settings);

            // Music must be supplied before restoring
            // the current lyric timing.

            if (latestMusic != null)
            {
                activeRenderer.UpdateAudio(
                    latestMusic);
            }

            if (!string.IsNullOrWhiteSpace(
                currentLyric))
            {
                // A manual change to a history style should not look empty
                // until the next verse. Prime only the real adjacent lyric.
                bool historyStyle=MotionChatRenderer.IsChatStyle(style)||
                    style is LyricsStyle.FocusFlow or LyricsStyle.HorizonScroll or LyricsStyle.FloatingCards;
                if(historyStyle&&!string.IsNullOrWhiteSpace(previousActualLyric)&&previousActualLyric!=currentLyric)
                    activeRenderer.Render(previousActualLyric,currentLyric,false);
                activeRenderer.Render(currentLyric,nextLyric,false);
            }

            RestoreTiming();

            StyleChanged?.Invoke(
                ActiveStyle);
        }

        // ==========================================
        // LYRIC RENDERING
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

            if (currentLyric == current &&
                nextLyric == next)
            {
                return;
            }

            if (currentLyric != current)
            {
                previousActualLyric=string.IsNullOrWhiteSpace(current)?"":currentLyric;
                latestTiming = null;
            }

            currentLyric = current;

            nextLyric = next;
            intelligence.SetLyrics(current, next);
            PublishIntelligence();

            activeRenderer?.Render(
                current,
                next,
                animate &&
                settings.EnableAnimations);
        }

        // ==========================================
        // REFRESH
        // ==========================================

        public void Refresh()
        {
            if (disposed)
                return;

            PublishIntelligence();
            activeRenderer?.Render(
                currentLyric,
                nextLyric,
                false);

            RestoreTiming();
        }

        // ==========================================
        // LIVE AUDIO
        // ==========================================

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (disposed)
                return;

            AcceptAudio(music);

            activeRenderer?.UpdateAudio(music);
        }

        // ==========================================
        // SYNCHRONIZED WORD TIMING
        // ==========================================

        public void UpdateTiming(
            LyricTimingFrame frame)
        {
            if (disposed)
                return;

            if (!frame.HasLyrics || string.IsNullOrWhiteSpace(frame.CurrentLyric))
            {
                bool hadLyrics = currentLyric.Length != 0 || latestTiming != null;
                currentLyric = nextLyric = previousActualLyric = "";
                latestTiming = previousPlaybackFrame = null;
                intelligence.SetLyrics("", "");
                if (hadLyrics) activeRenderer?.Clear();
                PublishIntelligence();
                return;
            }

            var previous = previousPlaybackFrame;
            bool discontinuity = previous != null &&
                (frame.Position < previous.Position ||
                 (frame.Position - previous.Position).TotalMilliseconds > 500 ||
                 (frame.LineIndex != previous.LineIndex && frame.LineIndex != previous.LineIndex + 1));
            bool repeated = previous != null &&
                (frame.LineIndex != previous.LineIndex || frame.StartTime != previous.StartTime) &&
                frame.CurrentLyric == previous.CurrentLyric;
            if(discontinuity)previousActualLyric="";
            else if(previous!=null&&frame.LineIndex==previous.LineIndex+1)
                previousActualLyric=previous.CurrentLyric;
            bool contentChanged = currentLyric != frame.CurrentLyric || nextLyric != frame.NextLyric;
            currentLyric = frame.CurrentLyric;
            nextLyric = frame.NextLyric;
            latestTiming = previousPlaybackFrame = frame;
            intelligence.UpdateTiming(frame);
            if (discontinuity || (repeated && activeRenderer is not MotionChatRenderer && activeRenderer is not GenerativeLyricsDirector && activeRenderer is not WordStackLyricsRenderer && activeRenderer is not CinematicLyricsRenderer))
                activeRenderer?.Clear();
            PublishIntelligence();
            if (discontinuity || repeated || contentChanged)
                activeRenderer?.Render(currentLyric, nextLyric, !discontinuity && settings.EnableAnimations);
            if ((discontinuity || repeated) && latestMusic != null)
                activeRenderer?.UpdateAudio(latestMusic);
            activeRenderer?.UpdateTiming(frame);
        }

        private void RestoreTiming()
        {
            if (latestTiming != null &&
                latestTiming.CurrentLyric ==
                    currentLyric)
            {
                activeRenderer?.UpdateTiming(
                    latestTiming);
            }
        }

        // ==========================================
        // LEGACY PROGRESS SUPPORT
        // ==========================================

        public void UpdateKaraokeProgress(
            double progress)
        {
            if (disposed)
                return;

            if (activeRenderer
                is CoreLyricsRenderer core)
            {
                core.UpdateKaraokeProgress(
                    progress);
            }

            if (activeRenderer
                is ConstellationEngine constellation)
            {
                constellation.UpdateProgress(
                    progress);
            }
        }

        // ==========================================
        // CLEAR
        // ==========================================

        public void Clear()
        {
            if (disposed)
                return;

            currentLyric = previousActualLyric = "";

            nextLyric = "";

            currentTrack = playbackTrack = "";
            previousPlaybackFrame = null;

            latestTiming = null;

            latestMusic = null;
            intelligence.Reset();

            activeRenderer?.Clear();
        }

        // ==========================================
        // DISPOSE
        // ==========================================

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            activeRenderer?.Dispose();

            activeRenderer = null;
            previousPlaybackFrame = null;

            latestTiming = null;

            latestMusic = null;
            intelligence.Reset();

            renderers.Clear();

            canvas.Children.Clear();
        }
    }
}