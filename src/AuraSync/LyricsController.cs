using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

namespace AuraSync
{
    public class LyricsController : IDisposable
    {
        private readonly LyricsService service =
            new();

        private readonly LyricsSyncEngine sync =
            new();

        private readonly LyricsOverlay overlay =
            new();

        private readonly SynchronizedPlaybackClock playbackClock =
            new();

        private CancellationTokenSource? cancellation;

        private MusicInfo? currentMusic;

        private MusicAnalysisInfo latestAudio =
            new();


        private string currentTrack = "";

        private bool disposed;

        private bool enabled = true;

        private bool loading;
        private AlbumBackgroundMode backgroundMode;

        private bool automaticSelectionPending;

        private double accumulatedEnergy;

        private double accumulatedBass;

        private double accumulatedMid;

        private double accumulatedTreble;

        private int analysisSamples;

        public double OffsetMilliseconds
        {
            get; set;
        }

        public string Status
        {
            get; private set;
        } = "Waiting for music";

        public LyricsStyle ActiveStyle =>
            overlay.ActiveStyle;

        public LyricsSelectionMode SelectionMode =>
            overlay.SelectionMode;

        public LyricTimingFrame CurrentTimingFrame
        {
            get; private set;
        } = new();

        public event Action<LyricsStyle>?
            StyleChanged;

        public event Action<LyricTimingFrame>?
            TimingFrameUpdated;

        public void RefreshDisplayTarget() => overlay.RefreshDisplayTarget();

        public bool IsOverlayVisible => overlay.IsVisible;

        public event System.Windows.DependencyPropertyChangedEventHandler OverlayVisibilityChanged
        {
            add => overlay.IsVisibleChanged += value;
            remove => overlay.IsVisibleChanged -= value;
        }

        public LyricsController()
        {
            overlay.StyleChanged +=
                OnOverlayStyleChanged;
        }

        private void OnOverlayStyleChanged(
            LyricsStyle style)
        {
            if (!disposed)
                StyleChanged?.Invoke(style);
        }

        public bool Enabled
        {
            get => enabled;

            set
            {
                if (enabled == value || disposed)
                    return;

                enabled = value;

                if (!enabled)
                {
                    ResetTrack();

                    currentMusic = null;

                    Status = "Lyrics disabled";
                }
                else
                {
                    Status = "Waiting for music";
                }
            }
        }

        public LyricsStyle[] GetAvailableStyles()
        {
            return overlay.GetAvailableStyles();
        }

        public void SelectManualStyle(
            LyricsStyle style)
        {
            if (disposed)
                return;

            automaticSelectionPending = false;

            overlay.SelectManualStyle(style);
        }

        public void EnableAutomaticMode()
        {
            if (disposed)
                return;

            overlay.EnableAutomaticMode();

            ResetAutomaticAnalysis();
        }

        public void EnableShuffleMode()
        {
            if (disposed)
                return;

            automaticSelectionPending = false;

            overlay.EnableShuffleMode();
        }

        public void EnableFullyGenerativeMode()
        {
            if (disposed) return;
            automaticSelectionPending = false;
            overlay.EnableFullyGenerativeMode();
        }

        public void ShuffleNow()
        {
            if (!disposed && SelectionMode != LyricsSelectionMode.FullyGenerative)
                overlay.ShuffleNow();
        }

        public void UpdateAccent(Color color)
        {
            if (!disposed)
                overlay.UpdateAccent(color);
        }

        public void UpdateStyle(
            Color color,
            double fontSize)
        {
            if (!disposed)
            {
                overlay.UpdateStyle(
                    color,
                    fontSize);
            }
        }

        internal void SetBackgroundMode(AlbumBackgroundMode mode)
        {
            if (disposed || backgroundMode == mode) return;
            bool changedPresentation = mode.IsCoverOnly() != backgroundMode.IsCoverOnly();
            backgroundMode = mode;
            if (changedPresentation)
            {
                ResetTrack(); // Cancel any in-flight lyric request; the next metadata poll resumes correctly.
                currentMusic = null;
            }
            overlay.SetBackgroundMode(mode);
        }

        public void SetBackgroundTransparency(double percent)
        {
            if (!disposed) overlay.SetBackgroundTransparency(percent);
        }

        public void UpdateVisualSettings(Action<LyricsStyleSettings> update)
        {
            if (!disposed) overlay.UpdateVisualSettings(update);
        }

        public void ApplyStyleSettings(
            LyricsStyleSettings settings)
        {
            if (disposed)
                return;

            overlay.ApplyStyleSettings(settings);

            if (settings.SelectionMode ==
                LyricsSelectionMode.Automatic)
            {
                ResetAutomaticAnalysis();
            }
            else
                automaticSelectionPending = false;
        }

        private void ResetAutomaticAnalysis()
        {
            accumulatedEnergy = 0;

            accumulatedBass = 0;

            accumulatedMid = 0;

            accumulatedTreble = 0;

            analysisSamples = 0;

            automaticSelectionPending =
                overlay.SelectionMode ==
                    LyricsSelectionMode.Automatic;
        }

        private MusicAnalysisInfo CreateMusicAnalysis()
        {
            bool playing =
                currentMusic?.IsPlaying == true;

            return new MusicAnalysisInfo
            {
                Title =
                    currentMusic?.Title ?? "",

                Artist =
                    currentMusic?.Artist ?? "",

                IsPlaying = playing,

                BPM =
                    playing ? latestAudio.BPM : 0,

                Energy =
                    playing ? latestAudio.Energy : 0,

                Bass =
                    playing ? latestAudio.Bass : 0,

                Mid =
                    playing ? latestAudio.Mid : 0,

                Treble =
                    playing ? latestAudio.Treble : 0,

                BeatStrength =
                    playing
                    ? latestAudio.BeatStrength
                    : 0
            };
        }

        public void UpdateAudio(
            MusicAnalysisInfo analysis)
        {
            if (disposed || !enabled || backgroundMode.IsCoverOnly())
                return;

            latestAudio = analysis;

            MusicAnalysisInfo musicAnalysis =
                CreateMusicAnalysis();

            overlay.UpdateAudio(musicAnalysis);

            UpdateAutomaticSelection(
                musicAnalysis);

        }

        public void RenderVisualFrame()
        {
            if (disposed || !enabled || currentMusic?.IsPlaying != true) return;
            if (!backgroundMode.IsCoverOnly() && !loading) UpdatePlaybackFrame();
            // Use the existing frame loop; hidden, paused and static backgrounds do no work.
            if (backgroundMode.IsCinematic()) overlay.AdvanceBackdrop(latestAudio);
        }

        private void UpdateAutomaticSelection(
            MusicAnalysisInfo analysis)
        {
            if (!automaticSelectionPending ||

                overlay.SelectionMode !=
                    LyricsSelectionMode.Automatic ||

                !analysis.IsPlaying ||

                analysis.Energy < 0.005)
            {
                return;
            }

            accumulatedEnergy +=
                analysis.Energy;

            accumulatedBass +=
                analysis.Bass;

            accumulatedMid +=
                analysis.Mid;

            accumulatedTreble +=
                analysis.Treble;

            analysisSamples++;

            if (analysisSamples < 90)
                return;

            var averagedAnalysis =
                new MusicAnalysisInfo
                {
                    Title = analysis.Title,

                    Artist = analysis.Artist,

                    IsPlaying = true,

                    BPM = analysis.BPM,

                    Energy =
                        accumulatedEnergy /
                        analysisSamples,

                    Bass =
                        accumulatedBass /
                        analysisSamples,

                    Mid =
                        accumulatedMid /
                        analysisSamples,

                    Treble =
                        accumulatedTreble /
                        analysisSamples,

                    BeatStrength =
                        analysis.BeatStrength
                };

            overlay.UpdateAudio(
                averagedAnalysis);

            overlay.EnableAutomaticMode();

            automaticSelectionPending = false;
        }

        public void UpdateLyricProgress(
            double progress)
        {
            if (!disposed && enabled)
            {
                overlay.UpdateLyricProgress(
                    progress);
            }
        }

        private void UpdatePlaybackPosition(
            MusicInfo music)
        {
            playbackClock.Observe(music.Position, music.IsPlaying);
        }

        private TimeSpan GetEstimatedPosition()
        {
            TimeSpan position = playbackClock.Position;

            if (currentMusic != null &&
                currentMusic.Duration >
                    TimeSpan.Zero &&
                position > currentMusic.Duration)
            {
                position =
                    currentMusic.Duration;
            }

            position +=
                TimeSpan.FromMilliseconds(
                    double.IsFinite(OffsetMilliseconds)
                        ? Math.Clamp(OffsetMilliseconds, -86400000, 86400000)
                        : 0);

            if (position < TimeSpan.Zero)
                position = TimeSpan.Zero;

            return position;
        }

        private void UpdatePlaybackFrame()
        {
            if (disposed ||
                !enabled ||
                loading ||
                currentMusic == null)
                return;

            if (!currentMusic.IsPlaying ||
                !sync.HasLyrics)
            {
                overlay.DismissLyrics();

                if (sync.HasLyrics)
                    Status = "Lyrics paused";

                return;
            }

            TimeSpan position =
                GetEstimatedPosition();

            LyricTimingFrame frame =
                sync.GetTimingFrame(
                    position,
                    currentMusic.Duration);

            CurrentTimingFrame = frame;

            if (!frame.HasLyrics ||
                string.IsNullOrWhiteSpace(
                    frame.CurrentLyric))
            {
                overlay.DismissLyrics();

                overlay.UpdateLyrics("", "");
                overlay.UpdateTiming(frame);

                Status =
                    "Waiting for next lyric";

                return;
            }

            overlay.PresentLyrics();

            overlay.UpdateLyrics(
                frame.CurrentLyric,
                frame.NextLyric);

            // Phase 12.3:
            // Send complete word timing to the renderer.

            overlay.UpdateTiming(frame);

            // Preserve compatibility with the
            // existing Karaoke and Constellation.

            double progress =
                frame.Words.Count > 0

                ? Math.Clamp(
                    (frame.ActiveWordIndex +
                     frame.WordProgress) /
                    frame.Words.Count,
                    0,
                    1)

                : 0;

            overlay.UpdateLyricProgress(
                progress);

            TimingFrameUpdated?.Invoke(frame);

            Status = "Lyrics synchronized";
        }

        private void ResetTrack()
        {
            cancellation?.Cancel();

            cancellation?.Dispose();

            cancellation = null;

            currentTrack = "";

            loading = false;

            playbackClock.Reset();

            sync.Clear();

            CurrentTimingFrame = new();

            latestAudio = new();

            ResetAutomaticAnalysis();

            overlay.ClearLyrics();

            overlay.DismissLyrics(true);
            overlay.SetBackgroundMusic(null);
        }

        public async Task UpdateAsync(
            MusicInfo? music)
        {
            if (disposed || !enabled)
                return;

            if (music == null ||
                string.IsNullOrWhiteSpace(
                    music.Title))
            {
                currentMusic = null;

                ResetTrack();

                overlay.OnTrackChanged(
                    new MusicAnalysisInfo());

                overlay.UpdateAudio(
                    new MusicAnalysisInfo());

                Status = "Waiting for music";

                return;
            }

            // Album-only presentation does not need synced lyrics or lyric retrieval.
            if (backgroundMode.IsCoverOnly())
            {
                currentMusic = music;
                overlay.SetBackgroundMusic(music);
                if (music.IsPlaying) overlay.PresentLyrics();
                else overlay.DismissLyrics();
                Status = music.IsPlaying ? "Album artwork only" : "Artwork paused";
                return;
            }

            string track =
                $"{music.Title}|{music.Artist}|" +
                $"{music.Album}|{music.Source}|" +
                $"{Math.Round(
                    music.Duration.TotalSeconds)}";

            if (track != currentTrack)
            {
                ResetTrack();

                currentTrack = track;

                currentMusic = music;
                overlay.SetBackgroundMusic(music);

                UpdatePlaybackPosition(music);

                overlay.OnTrackChanged(
                    CreateMusicAnalysis());

                cancellation =
                    new CancellationTokenSource();

                var token =
                    cancellation.Token;

                loading = true;

                Status = "Fetching lyrics...";

                try
                {
                    var lyrics =
                        await service.GetLyricsAsync(
                            music,
                            token);

                    if (token.IsCancellationRequested ||
                        disposed ||
                        !enabled)
                        return;

                    sync.SetLyrics(lyrics);

                    Status =
                        sync.HasLyrics
                        ? "Lyrics synchronized"
                        : "Synced lyrics unavailable";
                }
                catch (OperationCanceledException)
                {
                    if (!token.IsCancellationRequested &&
                        !disposed)
                    {
                        Status =
                            "Lyrics request timed out";
                    }

                    return;
                }
                catch (Exception)
                {
                    if (!token.IsCancellationRequested &&
                        !disposed)
                    {
                        Status =
                            "Unable to retrieve lyrics";
                    }

                    return;
                }
                finally
                {
                    if (!token.IsCancellationRequested &&
                        !disposed)
                    {
                        loading = false;
                    }
                }

                UpdatePlaybackFrame();

                return;
            }

            currentMusic = music;
            overlay.SetBackgroundMusic(music);

            UpdatePlaybackPosition(music);

            overlay.OnTrackChanged(
                CreateMusicAnalysis());

            if (loading)
                return;

            UpdatePlaybackFrame();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            playbackClock.Stop();

            cancellation?.Cancel();

            cancellation?.Dispose();

            overlay.StyleChanged -=
                OnOverlayStyleChanged;

            overlay.Close();
        }
    }
}