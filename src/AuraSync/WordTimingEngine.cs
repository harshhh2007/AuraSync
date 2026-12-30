using System;
using System.Collections.Generic;

namespace AuraSync
{
    public sealed class TimedLyricWord
    {
        public string Text { get; set; } = "";

        public int Index { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public bool IsEmphasized { get; set; }
    }

    public sealed class LyricTimingFrame
    {
        public int LineIndex { get; set; } = -1;

        public string CurrentLyric { get; set; } = "";

        public string NextLyric { get; set; } = "";

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public TimeSpan Position { get; set; }

        public double LineProgress { get; set; }

        public double WordProgress { get; set; }

        public int ActiveWordIndex { get; set; } = -1;

        public int RevealedWordCount { get; set; }

        public IReadOnlyList<TimedLyricWord> Words
        {
            get; set;
        } = Array.Empty<TimedLyricWord>();

        public bool HasLyrics =>
            LineIndex >= 0 &&
            Words.Count > 0;
    }

    public sealed class WordTimingEngine
    {
        private static readonly HashSet<string> SmallWords =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "a", "an", "the", "is", "am",
                "are", "in", "on", "at", "to",
                "of", "and", "or", "but", "it",
                "i", "we", "he", "she", "they",
                "ka", "ki", "ke", "hai", "ho"
            };

        public IReadOnlyList<TimedLyricWord> BuildWords(
            string text,
            TimeSpan start,
            TimeSpan end)
        {
            var result = new List<TimedLyricWord>();

            if (string.IsNullOrWhiteSpace(text))
                return result;

            string[] words = text.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
                return result;

            double duration = Math.Max(
                1,
                (end - start).TotalMilliseconds);

            var weights = new double[words.Length];

            double totalWeight = 0;

            for (int i = 0; i < words.Length; i++)
            {
                string clean = words[i].Trim(
                    '.', ',', '!', '?', ':', ';',
                    '"', '\'');

                double weight = Math.Clamp(
                    Math.Sqrt(
                        Math.Max(1, clean.Length)),
                    1,
                    4);

                if (words[i].EndsWith(","))
                    weight *= 1.15;

                if (words[i].EndsWith(".") ||
                    words[i].EndsWith("!"))
                {
                    weight *= 1.2;
                }

                weights[i] = weight;

                totalWeight += weight;
            }

            double elapsed = 0;

            for (int i = 0; i < words.Length; i++)
            {
                double wordDuration =
                    duration *
                    weights[i] /
                    totalWeight;

                TimeSpan wordStart =
                    start +
                    TimeSpan.FromMilliseconds(elapsed);

                elapsed += wordDuration;

                TimeSpan wordEnd =
                    i == words.Length - 1
                    ? end
                    : start +
                      TimeSpan.FromMilliseconds(elapsed);

                result.Add(new TimedLyricWord
                {
                    Text = words[i],

                    Index = i,

                    StartTime = wordStart,

                    EndTime = wordEnd,

                    IsEmphasized =
                        ShouldEmphasize(
                            words[i],
                            i,
                            words.Length)
                });
            }

            return result;
        }

        private static bool ShouldEmphasize(
            string word,
            int index,
            int count)
        {
            string clean = word.Trim(
                '.', ',', '!', '?', ':', ';',
                '"', '\'');

            if (SmallWords.Contains(clean))
                return false;

            return clean.Length >= 5 ||
                   index == count - 1;
        }

        public int GetActiveWordIndex(
            IReadOnlyList<TimedLyricWord> words,
            TimeSpan position)
        {
            int result = -1;

            for (int i = 0; i < words.Count; i++)
            {
                if (position >= words[i].StartTime)
                    result = i;
                else
                    break;
            }

            return result;
        }

        public double GetWordProgress(
            TimedLyricWord word,
            TimeSpan position)
        {
            double duration =
                (word.EndTime -
                 word.StartTime).TotalMilliseconds;

            if (duration <= 0)
                return 1;

            double elapsed =
                (position -
                 word.StartTime).TotalMilliseconds;

            return Math.Clamp(
                elapsed / duration,
                0,
                1);
        }
    }
}