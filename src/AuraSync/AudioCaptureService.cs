
using System;
using System.Diagnostics;
using System.Threading;
using NAudio.Wave;

namespace AuraSync
{
    public class AudioCaptureService : IDisposable
    {
        private WasapiLoopbackCapture? capture;

        private readonly AudioSpectrumAnalyzer analyzer =
            new();

        private volatile float audioLevel;

        private long lastAudioTime;

        private bool HasRecentAudio =>
            Stopwatch.GetElapsedTime(
                Interlocked.Read(ref lastAudioTime))
                .TotalMilliseconds < 300;

        public double AudioLevel =>
            HasRecentAudio ? audioLevel : 0;

        public double BassLevel =>
            HasRecentAudio ? analyzer.BassLevel : 0;

        public double MidLevel =>
            HasRecentAudio ? analyzer.MidLevel : 0;

        public double TrebleLevel =>
            HasRecentAudio ? analyzer.TrebleLevel : 0;

        public double BeatLevel =>
            HasRecentAudio ? analyzer.BeatLevel : 0;

        public void Start()
        {
            if (capture != null)
                return;

            capture = new WasapiLoopbackCapture();

            capture.DataAvailable += OnDataAvailable;

            capture.StartRecording();
        }

        private void OnDataAvailable(
            object? sender, WaveInEventArgs e)
        {
            var current = capture;

            if (current == null)
                return;

            var format = current.WaveFormat;

            if (format.BitsPerSample != 32)
                return;

            bool isFloat =
                format.Encoding == WaveFormatEncoding.IeeeFloat ||
                (format is WaveFormatExtensible extensible &&
                 extensible.SubFormat ==
                 new Guid("00000003-0000-0010-8000-00aa00389b71"));

            if (!isFloat)
                return;

            int channels = format.Channels;
            int frameSize = format.BlockAlign;

            double sum = 0;
            int sampleCount = 0;

            for (int i = 0;
                 i + frameSize <= e.BytesRecorded;
                 i += frameSize)
            {
                float mono = 0;

                for (int channel = 0;
                     channel < channels;
                     channel++)
                {
                    float sample =
                        BitConverter.ToSingle(
                            e.Buffer, i + channel * 4);

                    if (!float.IsFinite(sample))
                        sample = 0;

                    mono += sample;

                    sum += sample * sample;
                    sampleCount++;
                }

                mono /= channels;

                analyzer.AddSample(
                    mono, format.SampleRate);
            }

            if (sampleCount > 0)
            {
                double rms =
                    Math.Sqrt(sum / sampleCount);

                audioLevel = (float)Math.Clamp(
                    rms * 4, 0, 1);

                Interlocked.Exchange(
                    ref lastAudioTime,
                    Stopwatch.GetTimestamp());
            }
        }

        public void Stop()
        {
            if (capture == null)
                return;

            capture.DataAvailable -= OnDataAvailable;

            capture.StopRecording();
            capture.Dispose();

            capture = null;
            audioLevel = 0;

            Interlocked.Exchange(ref lastAudioTime, 0);
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
