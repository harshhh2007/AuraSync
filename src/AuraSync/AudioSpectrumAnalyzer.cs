
using System;
using NAudio.Dsp;

namespace AuraSync
{
    public class AudioSpectrumAnalyzer
    {
        private const int FftSize = 2048;
        private const int FftPower = 11;

        private readonly Complex[] buffer =
            new Complex[FftSize];

        private int position;

        private volatile float bassLevel;
        private volatile float midLevel;
        private volatile float trebleLevel;
        private volatile float beatLevel;

        private double averageBass;

        public double BassLevel => bassLevel;
        public double MidLevel => midLevel;
        public double TrebleLevel => trebleLevel;
        public double BeatLevel => beatLevel;

        public void AddSample(float sample, int sampleRate)
        {
            buffer[position].X =
                sample * (float)
                FastFourierTransform.HannWindow(
                    position, FftSize);

            buffer[position].Y = 0;

            position++;

            if (position >= FftSize)
            {
                Analyze(sampleRate);
                position = 0;
            }
        }

        private void Analyze(int sampleRate)
        {
            FastFourierTransform.FFT(
                true, FftPower, buffer);

            double bass = 0;
            double mid = 0;
            double treble = 0;

            for (int i = 1; i < FftSize / 2; i++)
            {
                double frequency =
                    i * (double)sampleRate / FftSize;

                double magnitude = Math.Sqrt(
                    buffer[i].X * buffer[i].X +
                    buffer[i].Y * buffer[i].Y);

                if (frequency >= 20 &&
                    frequency < 250)
                {
                    bass += magnitude;
                }
                else if (frequency >= 250 &&
                         frequency < 4000)
                {
                    mid += magnitude;
                }
                else if (frequency >= 4000 &&
                         frequency <= 16000)
                {
                    treble += magnitude;
                }
            }

            bassLevel = (float)Math.Clamp(
                bass * 5, 0, 1);

            midLevel = (float)Math.Clamp(
                mid * 3, 0, 1);

            trebleLevel = (float)Math.Clamp(
                treble * 3, 0, 1);

            averageBass =
                averageBass * 0.92 + bass * 0.08;

            bool beat =
                bass > averageBass * 1.5 &&
                bass > 0.015;

            beatLevel = beat
                ? 1f
                : beatLevel * 0.75f;
        }
    }
}
