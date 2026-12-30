using System;

namespace AuraSync
{
    // One playback-clock-driven envelope per scene renderer, not per object.
    public sealed class MusicDrivenMotionEngine
    {
        public double Energy { get; private set; }
        public double Bass { get; private set; }
        public double Treble { get; private set; }
        public double Beat { get; private set; }
        public double Drop { get; private set; }
        public double Build { get; private set; }
        public double Anticipation { get; private set; }
        public double Phase { get; private set; }
        public double Activity { get; private set; }
        private double tempo = 100;
        private double lastBeat = -1;
        private double lastPosition = -1;
        private bool wasBeat, wasDrop;

        private static double Unit(double x) => double.IsFinite(x) ? Math.Clamp(x, 0, 1) : 0;
        private static double Smooth(double a, double b, double dt, double tau)
            => a + (b-a)*AnimationMotionMath.Response(dt,tau);

        public void Reset()
        {
            Energy = Bass = Treble = Beat = Drop = Build = Anticipation = Phase = Activity = 0;
            tempo = 100;
            lastBeat = lastPosition = -1;
            wasBeat = wasDrop = false;
        }

        public void Update(double position, MusicMoodResult music)
        {
            if (!double.IsFinite(position)) return;
            double dt = lastPosition < 0 ? 0 : position-lastPosition;
            if (dt < 0 || dt > 500) { Reset(); dt = 0; }
            bool first = lastPosition < 0;
            lastPosition = position;
            bool signal = music.IsPlaying && music.HasAudioSignal;
            double e = signal ? Unit(music.Energy) : 0;
            double b = signal ? Unit(music.Bass) : 0;
            double t = signal ? Unit(music.Treble) : 0;
            if (first) { Energy=e; Bass=b; Treble=t; Activity=signal?1:0; }
            if (!music.IsPlaying) { Beat = Drop = Anticipation = Build = 0; wasBeat = wasDrop = false; return; }
            Energy = Smooth(Energy,e,dt,e>Energy?85:260);
            Bass = Smooth(Bass,b,dt,b>Bass?45:190);
            Treble = Smooth(Treble,t,dt,100);
            Activity = Smooth(Activity,signal?1:0,dt,220);
            if (double.IsFinite(music.BPM) && music.BPM >= 40 && music.BPM <= 240)
                tempo = Smooth(tempo,music.BPM,dt,700);
            Phase = (Phase + dt/1000 * tempo/60 * 2*Math.PI) % (2*Math.PI);
            Beat *= Math.Exp(-dt/145);
            Drop *= Math.Exp(-dt/420);
            if (signal && music.IsBeat && !wasBeat && (lastBeat<0 || position-lastBeat>=110))
            {
                Beat = Math.Max(Beat,Unit(music.BeatStrength));
                lastBeat = position;
            }
            if (signal && music.IsDrop && !wasDrop) Drop=1;
            wasBeat = signal && music.IsBeat;
            wasDrop = signal && music.IsDrop;
            Build = Smooth(Build,signal && music.IsBuildUp ? 1:0,dt,signal && music.IsBuildUp?500:250);
            double interval = 60000/tempo;
            double since = position-lastBeat;
            Anticipation = signal && lastBeat>=0 && since>=interval*.78 && since<=interval
                ? Math.Sin((since/interval-.78)/.22*Math.PI/2)*.25 : 0;
        }

        public double IntensityFactor => Math.Clamp(.45 + .55*Activity + .22*Energy + .18*Build + .20*Drop,.45,1.6);
        public double Pulse => Math.Clamp((Beat + .35*Drop + Anticipation)*Activity,0,1.4);
    }
}
