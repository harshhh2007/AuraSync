
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace AuraSync
{
    public class MusicDetectionService
    {
        private GlobalSystemMediaTransportControlsSessionManager?
            manager;

        private string previousTrack = "";
        private AlbumArtworkPalette? cachedArtwork;
        private BitmapSource? cachedCover;
        private static readonly ConditionalWeakTable<MusicInfo, BitmapSource> MusicCovers = new();

        internal static BitmapSource? CoverFor(MusicInfo? music) =>
            music != null && MusicCovers.TryGetValue(music, out var cover) ? cover : null;
        private int artworkAttempts;
        private DateTimeOffset retryArtworkAt;

        private Color cachedTheme =
            MusicThemeEngine.DefaultColor;

        public async Task InitializeAsync()
        {
            manager =
                await GlobalSystemMediaTransportControlsSessionManager
                    .RequestAsync();
        }

        public async Task<MusicInfo?> GetCurrentMusicAsync()
        {
            if (manager == null)
                await InitializeAsync();
            if (manager == null) return null;

            var session = manager.GetCurrentSession();

            if (session == null ||
                session.GetPlaybackInfo().PlaybackStatus !=
                GlobalSystemMediaTransportControlsSessionPlaybackStatus
                    .Playing)
            {
                foreach (var item in manager.GetSessions())
                {
                    if (item.GetPlaybackInfo().PlaybackStatus ==
                        GlobalSystemMediaTransportControlsSessionPlaybackStatus
                            .Playing)
                    {
                        session = item;
                        break;
                    }
                }
            }

            if (session == null)
            { previousTrack = ""; cachedArtwork = null; cachedCover = null; return null; }

            var media =
                await session.TryGetMediaPropertiesAsync();

            var playback = session.GetPlaybackInfo();

            var timeline = session.GetTimelineProperties();

            bool isPlaying =
                playback.PlaybackStatus ==
                GlobalSystemMediaTransportControlsSessionPlaybackStatus
                    .Playing;

            TimeSpan position = timeline.Position;

            if (isPlaying)
            {
                var elapsed =
                    DateTimeOffset.UtcNow -
                    timeline.LastUpdatedTime;

                double rate =
                    playback.PlaybackRate ?? 1.0;

                if (elapsed > TimeSpan.Zero)
                {
                    position += TimeSpan.FromSeconds(
                        elapsed.TotalSeconds * rate);
                }
            }

            TimeSpan duration =
                timeline.EndTime - timeline.StartTime;

            position -= timeline.StartTime;

            if (position < TimeSpan.Zero)
                position = TimeSpan.Zero;

            if (duration > TimeSpan.Zero &&
                position > duration)
            {
                position = duration;
            }

            string track =
                $"{media.Title}|{media.Artist}|" +
                $"{media.AlbumTitle}|" +
                $"{session.SourceAppUserModelId}";

            if (track != previousTrack)
            {
                previousTrack = track;
                cachedArtwork = null;
                cachedCover = null;
                cachedTheme = MusicThemeEngine.DefaultColor;
                artworkAttempts = 0;
                retryArtworkAt = DateTimeOffset.MinValue;
            }
            // Some media sessions publish a small thumbnail before their final artwork.
            // Retry small/missing art at most five times, not every metadata poll.
            if ((cachedCover == null || Math.Min(cachedCover.PixelWidth, cachedCover.PixelHeight) < 1440) && artworkAttempts < 5 && DateTimeOffset.UtcNow >= retryArtworkAt)
            {
                artworkAttempts++;
                retryArtworkAt = DateTimeOffset.UtcNow.AddSeconds(2);
                try
                {
                    if (media.Thumbnail != null)
                    {
                        var artwork = await LoadArtworkAsync(media.Thumbnail);
                        if (artwork != null && (cachedCover == null ||
                            Math.Min(artwork.PixelWidth, artwork.PixelHeight) > Math.Min(cachedCover.PixelWidth, cachedCover.PixelHeight) ||
                            (Math.Min(artwork.PixelWidth, artwork.PixelHeight) == Math.Min(cachedCover.PixelWidth, cachedCover.PixelHeight) &&
                             (long)artwork.PixelWidth * artwork.PixelHeight > (long)cachedCover.PixelWidth * cachedCover.PixelHeight)))
                        {
                            cachedCover = artwork;
                            cachedArtwork = AlbumArtworkPalette.Extract(artwork);
                            if (cachedArtwork != null)
                                cachedTheme = cachedArtwork.Primary;
                        }
                    }
                }
                catch (Exception)
                {
                    if (cachedCover == null) cachedTheme = MusicThemeEngine.DefaultColor;
                }
            }

            var music = new MusicInfo
            {
                Title = media.Title,

                Artist = media.Artist,

                Album = media.AlbumTitle,

                Source =
                    session.SourceAppUserModelId,

                IsPlaying = isPlaying,

                Position = position,

                Duration = duration,

                ThemeColor = cachedTheme
            };
            AlbumArtworkPalette.Attach(music,cachedArtwork);
            if (cachedCover != null) MusicCovers.Add(music, cachedCover);
            return music;
        }

        private async Task<BitmapSource?> LoadArtworkAsync(
            IRandomAccessStreamReference thumbnail)
        {
            using var stream =
                await thumbnail.OpenReadAsync();

            if (stream.Size == 0 ||
                stream.Size > 48_000_000)
            {
                return null;
            }

            using var reader =
                new DataReader(
                    stream.GetInputStreamAt(0));

            uint length =
                await reader.LoadAsync(
                    (uint)stream.Size);

            byte[] bytes = new byte[length];

            reader.ReadBytes(bytes);

            // Decode and freeze away from the render dispatcher; native resolution
            // is retained through 4096 px, with a bounded safety ceiling for huge images.
            return await Task.Run(() => DecodeArtwork(bytes));
        }

        private static BitmapSource? DecodeArtwork(byte[] bytes)
        {
            using var memory = new MemoryStream(bytes, writable: false);
            using var metadata = new MemoryStream(bytes, writable: false);
            var decoder = BitmapDecoder.Create(metadata, BitmapCreateOptions.DelayCreation,
                BitmapCacheOption.None);
            if (decoder.Frames.Count == 0) return null;
            int width = decoder.Frames[0].PixelWidth, height = decoder.Frames[0].PixelHeight;
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384) return null;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            if (Math.Max(width, height) > 4096)
            {
                if (width >= height) bitmap.DecodePixelWidth = 4096;
                else bitmap.DecodePixelHeight = 4096;
            }
            bitmap.StreamSource = memory;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
