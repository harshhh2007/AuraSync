using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Media;
using System.Windows.Threading;

namespace AuraSync
{
    public class LightingAnimationEngine : IDisposable
    {
        private readonly DispatcherTimer timer;

        private readonly Stopwatch clock = new();

        private readonly AudioCaptureService audio =
            new();

        private readonly Queue<double> beatIntervals =
            new();

        private double smoothedLevel;
        private double lastVisual=-1, nextVisual;
        private TimeSpan lastRenderingTime=TimeSpan.MinValue;
        private int targetFps=60;
        private readonly FrameBudgetGovernor budget=new();
        private bool idle;
        public bool AdaptiveFps {get;set;}=true;
        public bool BatteryLimited {get;set;}
        public Func<bool>? HasActiveLyrics {get;set;}
        public int EffectiveFps => budget.Effective;
        public double ObservedFps => budget.ObservedFps;
        public double FrameWorkMs => budget.WorkMs;
        public event Action? LyricsVisualFrame;
        public bool VisualsEnabled {get;set;}=true;
        public int TargetFps {get=>targetFps;set{int fps=Math.Clamp(value,30,1000);if(fps!=targetFps){targetFps=fps;nextVisual=0;}}}
        private MusicAnalysisInfo snapshot=new();
        private double visualDelta=.033;
        private readonly AdvancedBorderLighting advanced = new();
        public string TrackKey { get; set; } = "";
        public void SetPalette(string mode, Color first, Color second, Color third) { advanced.PaletteMode=mode; advanced.First=first; advanced.Second=second; advanced.Third=third; }
        public string SelectionMode { get; set; } = "Manual";
        public event Action<BorderLightingFrame>? BorderFrameUpdated;

        private double lastBeatTime = -1;

        private double estimatedBpm;

        private bool previousBeat;

        private bool disposed;

        public string Mode { get; set; } = "Static";

        public double Speed { get; set; } = 50;

        public double Sensitivity { get; set; } = 70;

        public Color BaseColor { get; set; } =
            Color.FromRgb(255, 52, 105);

        public double AudioLevel =>
            audio.AudioLevel;

        public double BassLevel =>
            audio.BassLevel;

        public double MidLevel =>
            audio.MidLevel;

        public double TrebleLevel =>
            audio.TrebleLevel;

        public double BeatLevel =>
            audio.BeatLevel;

        public double EstimatedBPM =>
            estimatedBpm;

        public event Action<Color, double>?
            FrameUpdated;

        public event Action<MusicAnalysisInfo>?
            AudioFrameUpdated;

        public LightingAnimationEngine()
        {
            timer = new DispatcherTimer
            {
                Interval =
                    TimeSpan.FromMilliseconds(33)
            };

            timer.Tick += (_, _) =>
                SampleAudio();
        }

        public void Start()
        {
            if (disposed || timer.IsEnabled)
                return;

            ResetMusicAnalysis();
            snapshot=new MusicAnalysisInfo();

            clock.Restart();

            audio.Start();

            timer.Start();
            lastVisual=-1; nextVisual=0; lastRenderingTime=TimeSpan.MinValue; budget.Reset(); idle=false;
            CompositionTarget.Rendering += RenderVisual;
        }

        public void Stop()
        {
            CompositionTarget.Rendering -= RenderVisual;
            timer.Stop();

            clock.Stop();

            audio.Stop();

            ResetMusicAnalysis();
        }

        public void ResetMusicAnalysis()
        {
            beatIntervals.Clear();

            estimatedBpm = 0;

            lastBeatTime = -1;

            previousBeat = false;
            smoothedLevel = 0;
            advanced.Reset();
        }

        private void RenderVisual(object? sender, EventArgs args)
        {
            if (disposed || !timer.IsEnabled  ) { lastVisual=-1; nextVisual=0; return; }
            if(args is not RenderingEventArgs render || render.RenderingTime==lastRenderingTime)return;
            lastRenderingTime=render.RenderingTime;
            double now=clock.Elapsed.TotalSeconds;
            if (!VisualsEnabled && HasActiveLyrics?.Invoke()==false)
            {
                if(!idle){idle=true;budget.Reset();lastVisual=-1;nextVisual=0;}
                return;
            }
            if(idle){idle=false;lastVisual=-1;nextVisual=0;budget.Reset();}
            if(budget.Configure(targetFps,AdaptiveFps,BatteryLimited))nextVisual=0;
            AdaptiveQualityEngine.TargetFps=budget.Effective;
            AdaptiveQualityEngine.BatteryLimited=BatteryLimited;
            double interval=1.0/budget.Effective;
            // Schedule against the compositor clock; update animation itself
            // using elapsed wall time. Skip missed deadlines instead of catching up.
            double compositionTime=render.RenderingTime.TotalSeconds;
            const double tolerance=.0005;
            if(nextVisual>0 && compositionTime+tolerance<nextVisual)return;
            if(nextVisual<=0) nextVisual=compositionTime+interval;
            else
            {
                double elapsed=Math.Max(0,compositionTime+tolerance-nextVisual);
                nextVisual+=(Math.Floor(elapsed/interval)+1)*interval;
            }
            visualDelta=lastVisual<0?interval:Math.Clamp(now-lastVisual,0,.1);lastVisual=now;
            long begin=Stopwatch.GetTimestamp();
            int before=budget.Effective;
            try { RenderAcceptedFrame(); }
            finally
            {
                if(budget.Observe(now,(Stopwatch.GetTimestamp()-begin)*1000d/Stopwatch.Frequency))
                {
                    if(before!=budget.Effective){nextVisual=0;AdaptiveQualityEngine.TargetFps=budget.Effective;}
                    if(AdaptiveFps)AdaptiveQualityEngine.Observe(true,budget.ObservedFps);
                }
            }
        }

        private void RenderAcceptedFrame()
        {
            LyricsVisualFrame?.Invoke();
            if (!VisualsEnabled) return;
            double time =
                clock.Elapsed.TotalSeconds;

            double speed =
                0.2 + Speed / 50.0;

            double intensity = 1;

            Color color = BaseColor;

            double energy=snapshot.Energy, bass=snapshot.Bass, mid=snapshot.Mid, treble=snapshot.Treble, beat=snapshot.BeatStrength;

            switch (Mode)
            {
                case "Breathing":

                    intensity =
                        0.25 + 0.75 *
                        (Math.Sin(
                            time * speed * 2) + 1)
                        / 2;

                    break;

                case "Pulse":

                    intensity =
                        0.25 + 0.75 *
                        Math.Pow(
                            Math.Max(
                                0,
                                Math.Sin(
                                    time * speed * 6)),
                            4);

                    break;

                case "RGB":

                    color = FromHue(
                        (time * speed * 60) % 360);

                    break;

                case "Audio Reactive":

                    intensity = Smooth(energy);

                    break;

                case "Bass Sync":

                    intensity = Smooth(bass);

                    break;

                case "Beat Sync":

                    intensity = Smooth(beat);

                    break;

                case "Spectrum RGB":

                    color = Color.FromRgb(
                        (byte)(
                            Math.Clamp(bass, 0, 1)
                            * 255),

                        (byte)(
                            Math.Clamp(mid, 0, 1)
                            * 255),

                        (byte)(
                            Math.Clamp(treble, 0, 1)
                            * 255));

                    intensity = Smooth(
                        Math.Max(
                            bass,
                            Math.Max(mid, treble)));

                    break;
            }

            FrameUpdated?.Invoke(color, intensity);
            BorderFrameUpdated?.Invoke(advanced.Update(Mode, SelectionMode, TrackKey,
                time, Speed, Sensitivity, BaseColor, color, intensity,
                energy, bass, mid, treble, beat, estimatedBpm));

        }

        private void SampleAudio()
        {
            if(disposed)return;
            double energy=audio.AudioLevel,bass=audio.BassLevel,mid=audio.MidLevel,treble=audio.TrebleLevel,beat=audio.BeatLevel;
            UpdateBeatAnalysis(clock.Elapsed.TotalSeconds,beat,energy);
            snapshot=new MusicAnalysisInfo { Energy=energy,Bass=bass,Mid=mid,Treble=treble,BeatStrength=beat,BPM=estimatedBpm,IsPlaying=energy>.005 };
            AudioFrameUpdated?.Invoke(snapshot);
        }

        private void UpdateBeatAnalysis(
            double time,
            double strength,
            double energy)
        {
            if (energy < 0.005)
            {
                if (lastBeatTime >= 0 &&
                    time - lastBeatTime > 3)
                {
                    ResetMusicAnalysis();
                }

                return;
            }

            bool currentBeat =
                strength >= 0.85;

            if (currentBeat && !previousBeat)
            {
                if (lastBeatTime < 0)
                {
                    lastBeatTime = time;
                }
                else
                {
                    double interval =
                        time - lastBeatTime;

                    if (interval >= 0.25)
                    {
                        if (interval <= 1.5)
                        {
                            beatIntervals.Enqueue(
                                interval);

                            while (
                                beatIntervals.Count > 12)
                            {
                                beatIntervals.Dequeue();
                            }

                            CalculateBPM();
                        }
                        else
                        {
                            beatIntervals.Clear();

                            estimatedBpm = 0;
                        }

                        lastBeatTime = time;
                    }
                }
            }

            previousBeat = currentBeat;
        }

        private void CalculateBPM()
        {
            if (beatIntervals.Count < 3)
                return;

            double[] intervals =
                beatIntervals
                    .OrderBy(value => value)
                    .ToArray();

            int middle =
                intervals.Length / 2;

            double median =
                intervals.Length % 2 == 0
                ? (intervals[middle - 1] +
                   intervals[middle]) / 2
                : intervals[middle];

            if (median <= 0)
                return;

            double bpm = 60 / median;

            while (bpm < 65)
                bpm *= 2;

            while (bpm > 180)
                bpm /= 2;

            estimatedBpm =
                estimatedBpm <= 0
                ? bpm
                : estimatedBpm * 0.85 +
                  bpm * 0.15;
        }

        private double Smooth(double level)
        {
            double target =
                Math.Clamp(
                    level * Sensitivity / 50.0,
                    0,
                    1);

            double smoothing =
                1-Math.Pow(target > smoothedLevel ? .35 : .85, visualDelta/.033);

            smoothedLevel +=
                (target - smoothedLevel) *
                smoothing;

            return 0.05 +
                smoothedLevel * 0.95;
        }

        private static Color FromHue(double hue)
        {
            double x =
                1 - Math.Abs(
                    (hue / 60) % 2 - 1);

            (double r, double g, double b) =
                hue switch
                {
                    < 60 =>
                        (1.0, x, 0.0),

                    < 120 =>
                        (x, 1.0, 0.0),

                    < 180 =>
                        (0.0, 1.0, x),

                    < 240 =>
                        (0.0, x, 1.0),

                    < 300 =>
                        (x, 0.0, 1.0),

                    _ =>
                        (1.0, 0.0, x)
                };

            return Color.FromRgb(
                (byte)(r * 255),

                (byte)(g * 255),

                (byte)(b * 255));
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            Stop();

            audio.Dispose();
        }
    }
}