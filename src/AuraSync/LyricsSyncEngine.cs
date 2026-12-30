using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraSync
{
    public class LyricsSyncEngine
    {
        private List<LyricLine> lyrics = new();

        private readonly WordTimingEngine wordTiming =
            new();

        private int cachedLineIndex = -1;

        private TimeSpan cachedEndTime;

        private IReadOnlyList<TimedLyricWord>
            cachedWords =
                Array.Empty<TimedLyricWord>();

        public bool HasLyrics =>
            lyrics.Count > 0;

        public void SetLyrics(List<LyricLine> lines)
        {
            lyrics = lines
                .OrderBy(line => line.Time)
                .ToList();

            ResetWordCache();
        }

        public void Clear()
        {
            lyrics.Clear();

            ResetWordCache();
        }

        private void ResetWordCache()
        {
            cachedLineIndex = -1;

            cachedEndTime = TimeSpan.Zero;

            cachedWords =
                Array.Empty<TimedLyricWord>();
        }

        public int GetCurrentIndex(
            TimeSpan position)
        {
            int left = 0;

            int right = lyrics.Count - 1;

            int result = -1;

            while (left <= right)
            {
                int middle =
                    left + (right - left) / 2;

                if (lyrics[middle].Time <= position)
                {
                    result = middle;

                    left = middle + 1;
                }
                else
                {
                    right = middle - 1;
                }
            }

            return result;
        }

        public string GetCurrentLyric(
            TimeSpan position)
        {
            int index =
                GetCurrentIndex(position);

            if (index < 0)
                return "";

            return lyrics[index].Text;
        }

        public string GetNextLyric(
            TimeSpan position)
        {
            int index =
                GetCurrentIndex(position) + 1;

            if (index >= lyrics.Count)
                return "";

            return lyrics[index].Text;
        }

        public TimeSpan GetLineEndTime(
            int index,
            TimeSpan songDuration)
        {
            if (index < 0 ||
                index >= lyrics.Count)
            {
                return TimeSpan.Zero;
            }

            TimeSpan start =
                lyrics[index].Time;

            for (int i = index + 1;
                 i < lyrics.Count;
                 i++)
            {
                if (lyrics[i].Time > start)
                    return lyrics[i].Time;
            }

            TimeSpan estimatedEnd =
                start + TimeSpan.FromSeconds(4);

            if (songDuration > start &&
                songDuration < estimatedEnd)
            {
                return songDuration;
            }

            return estimatedEnd;
        }

        public LyricTimingFrame GetTimingFrame(
            TimeSpan position,
            TimeSpan songDuration)
        {
            int index =
                GetCurrentIndex(position);

            if (index < 0)
            {
                return new LyricTimingFrame
                {
                    Position = position
                };
            }

            LyricLine line =
                lyrics[index];

            TimeSpan start =
                line.Time;

            TimeSpan end =
                GetLineEndTime(
                    index,
                    songDuration);

            if (end <= start)
            {
                end = start +
                    TimeSpan.FromMilliseconds(100);
            }

            if (cachedLineIndex != index ||
                cachedEndTime != end)
            {
                cachedLineIndex = index;

                cachedEndTime = end;

                cachedWords =
                    wordTiming.BuildWords(
                        line.Text,
                        start,
                        end);
            }

            double duration =
                (end - start).TotalMilliseconds;

            double elapsed =
                (position - start)
                .TotalMilliseconds;

            double lineProgress =
                Math.Clamp(
                    elapsed / duration,
                    0,
                    1);

            int activeWord =
                wordTiming.GetActiveWordIndex(
                    cachedWords,
                    position);

            double wordProgress = 0;

            if (activeWord >= 0 &&
                activeWord < cachedWords.Count)
            {
                wordProgress =
                    wordTiming.GetWordProgress(
                        cachedWords[activeWord],
                        position);
            }

            string next =
                index + 1 < lyrics.Count
                ? lyrics[index + 1].Text
                : "";

            return new LyricTimingFrame
            {
                LineIndex = index,

                CurrentLyric = line.Text,

                NextLyric = next,

                StartTime = start,

                EndTime = end,

                Position = position,

                LineProgress = lineProgress,

                ActiveWordIndex = activeWord,

                RevealedWordCount =
                    Math.Clamp(
                        activeWord + 1,
                        0,
                        cachedWords.Count),

                WordProgress = wordProgress,

                Words = cachedWords
            };
        }
    }
}