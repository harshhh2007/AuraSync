
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AuraSync
{
    public class LyricsService
    {
        private static readonly HttpClient client = new()
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        private readonly Dictionary<string, List<LyricLine>>
            cache = new();

        public async Task<List<LyricLine>> GetLyricsAsync(
            MusicInfo music,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(music.Title))
                return new List<LyricLine>();

            string key =
                $"{music.Title}|{music.Artist}|{music.Duration.TotalSeconds}";

            if (cache.TryGetValue(key, out var cached))
                return cached;

            string title =
                Uri.EscapeDataString(music.Title);

            string artist =
                Uri.EscapeDataString(music.Artist);

            string album =
                Uri.EscapeDataString(music.Album);

            string url =
                "https://lrclib.net/api/get" +
                $"?track_name={title}" +
                $"&artist_name={artist}" +
                $"&album_name={album}";

            if (music.Duration.TotalSeconds > 0)
            {
                url +=
                    $"&duration={(int)music.Duration.TotalSeconds}";
            }

            using var request =
                new HttpRequestMessage(HttpMethod.Get, url);

            request.Headers.UserAgent.ParseAdd(
                "AuraSync/0.1");

            using var response =
                await client.SendAsync(
                    request, cancellationToken);

            if (response.StatusCode ==
                System.Net.HttpStatusCode.NotFound)
            {
                return new List<LyricLine>();
            }

            response.EnsureSuccessStatusCode();

            string json =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            using var document =
                JsonDocument.Parse(json);

            if (!document.RootElement.TryGetProperty(
                "syncedLyrics", out var property))
            {
                return new List<LyricLine>();
            }

            if (property.ValueKind != JsonValueKind.String)
                return new List<LyricLine>();

            string lyrics = property.GetString() ?? "";

            var result = ParseLyrics(lyrics);

            if (result.Count > 0)
                cache[key] = result;

            return result;
        }

        private List<LyricLine> ParseLyrics(string lyrics)
        {
            var result = new List<LyricLine>();

            var pattern = new Regex(
                @"\[(\d+):(\d+(?:\.\d+)?)\]");

            foreach (string line in lyrics.Split('\n'))
            {
                var matches = pattern.Matches(line);

                if (matches.Count == 0)
                    continue;

                string text =
                    pattern.Replace(line, "").Trim();

                foreach (Match match in matches)
                {
                    double minutes = double.Parse(
                        match.Groups[1].Value,
                        CultureInfo.InvariantCulture);

                    double seconds = double.Parse(
                        match.Groups[2].Value,
                        CultureInfo.InvariantCulture);

                    result.Add(new LyricLine
                    {
                        Time = TimeSpan.FromSeconds(
                            minutes * 60 + seconds),

                        Text = text
                    });
                }
            }

            return result
                .OrderBy(line => line.Time)
                .ToList();
        }
    }
}
