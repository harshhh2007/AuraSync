using System;
using System.Diagnostics;

namespace AuraSync
{
    // UI-thread owned clock. All positions are in milliseconds.
    internal sealed class SynchronizedPlaybackClock
    {
        private readonly Stopwatch timer = Stopwatch.StartNew();
        private double anchor, observedAt, correction;
        private bool initialized, playing;
        private const double SeekThreshold = 500;
        private const double CorrectionRate = 0.20;

        private double Estimate(double now)
        {
            double elapsed = playing ? Math.Max(0, now - observedAt) : 0;
            double adjustment = Math.Clamp(correction,
                -elapsed * CorrectionRate, elapsed * CorrectionRate);
            return Math.Max(0, anchor + elapsed + adjustment);
        }

        public TimeSpan Position => TimeSpan.FromMilliseconds(Estimate(timer.Elapsed.TotalMilliseconds));

        public void Observe(TimeSpan position, bool isPlaying)
        {
            double now = timer.Elapsed.TotalMilliseconds;
            double reported = Math.Max(0, position.TotalMilliseconds);
            double predicted = Estimate(now);
            double error = reported - predicted;
            if (!initialized || playing != isPlaying || !isPlaying || Math.Abs(error) >= SeekThreshold)
            {
                anchor = reported;
                correction = 0;
            }
            else
            {
                anchor = predicted;
                correction = Math.Abs(error) < 20 ? 0 : error;
            }
            observedAt = now;
            playing = isPlaying;
            initialized = true;
        }

        public void Reset()
        {
            anchor = correction = 0;
            observedAt = timer.Elapsed.TotalMilliseconds;
            initialized = playing = false;
        }

        public void Stop()
        {
            anchor = Estimate(timer.Elapsed.TotalMilliseconds);
            correction = 0;
            playing = false;
        }
    }
}
