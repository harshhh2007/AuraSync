using System;
using System.Windows.Media;
namespace AuraSync
{
    public sealed class BorderLightingFrame
    {
        public const int Count = 128;
        public Color[] Colors { get; } = new Color[Count];
        public bool Advanced { get; internal set; }
        public Color LegacyColor { get; internal set; }
        public double LegacyIntensity { get; internal set; }
    }
    internal sealed class AdvancedBorderLighting
    {
        // Append to the UI separately: the existing 20 selector indices stay intact.
        internal static readonly string[] NewStyles =
        {
            "Liquid Aurora", "Plasma Flow", "Electric Storm", "Neon Chase",
            "Cosmic Energy", "Solar Flare", "Prism Shift", "Heartbeat",
            "Dual Orbit", "Liquid Chrome"
        };
        internal static readonly string[] Styles = {
            "Aurora Flow", "RGB Wave", "Neon Pulse", "Electric Lightning",
            "Comet Trail", "Liquid Flow", "Bass Explosion", "Spectrum",
            "Corner Pulse", "Fire & Ice", "Breathing Glow",
            "Liquid Aurora", "Plasma Flow", "Electric Storm", "Neon Chase",
            "Cosmic Energy", "Solar Flare", "Prism Shift", "Heartbeat",
            "Dual Orbit", "Liquid Chrome", "Generative Lighting"
        };
        private readonly BorderLightingFrame frame = new();
        private readonly Color[] previous = new Color[BorderLightingFrame.Count];
        private readonly Random random = new();
        private double last = -1, phase, energy, bass, mid, treble, beat, baseline, transition = 1;
        private string active = "", track = "", selection = "", chosen = "Aurora Flow";
        private double nextChoice;
        private bool priorBeat;
        private static double U(double x) => double.IsFinite(x) ? Math.Clamp(x,0,1) : 0;
        private static double Wave(double x) => .5+.5*Math.Sin(x*2*Math.PI);
        private static double Sqr(double x) => x*x;
        // Wrapped Gaussian: a soft, seamless travelling ribbon rather than a dot.
        private static double Ribbon(double x, double center, double width)
            => Math.Exp(-Sqr(Dist(x,center)/width));
        private static double Fraction(double x) => x-Math.Floor(x);
        private static readonly Color Aqua = Color.FromRgb(30,255,205);
        private static readonly Color Violet = Color.FromRgb(143,72,255);
        private static readonly Color Rose = Color.FromRgb(255,73,166);
        private static readonly Color Indigo = Color.FromRgb(64,79,245);
        private static readonly Color Ice = Color.FromRgb(141,221,255);
        private static readonly Color Amber = Color.FromRgb(255,172,52);
        private static readonly Color ChromeDark = Color.FromRgb(80,105,145);
        private static readonly Color ChromeLight = Color.FromRgb(235,247,255);
        private static double Dist(double a,double b) { double d=Math.Abs(a-b)%1; return Math.Min(d,1-d); }
        private static double Smooth(double a,double b,double dt,double tau) => a+(b-a)*(1-Math.Exp(-dt/tau));
        private static Color Mix(Color a,Color b,double t) { t=U(t); return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t)); }
        private static Color Hue(double h) { h=(h%1+1)%1; double x=h*6; int k=(int)x; byte v=(byte)((x-k)*255); byte w=(byte)(255-v); return k switch {0=>Color.FromRgb(255,v,0),1=>Color.FromRgb(w,255,0),2=>Color.FromRgb(0,255,v),3=>Color.FromRgb(0,w,255),4=>Color.FromRgb(v,0,255),_=>Color.FromRgb(255,0,w)}; }
        private static Color Bright(Color c,double v) => Color.FromArgb((byte)(255*U(v)),c.R,c.G,c.B);
        private (string mode,Color first,Color second,Color third) lastPalette;
        public string PaletteMode { get; set; } = "Style Colors";
        public Color First { get; set; } = Colors.DeepSkyBlue;
        public Color Second { get; set; } = Colors.MediumPurple;
        public Color Third { get; set; } = Colors.HotPink;
        public void Reset() { last=-1; energy=bass=mid=treble=beat=baseline=0; priorBeat=false; nextChoice=0; }
        public BorderLightingFrame Update(string mode,string select,string key,double time,double speed,double sensitivity,Color accent,Color legacy,double legacyIntensity,double e,double b,double m,double t,double hit,double bpm)
        {
            double dt=last<0? .033:Math.Clamp(time-last,0,.1); last=time;
            double gain=Math.Clamp(sensitivity/50,0,2);
            energy=Smooth(energy,U(e*gain),dt,.18); bass=Smooth(bass,U(b*gain),dt,.10); mid=Smooth(mid,U(m*gain),dt,.15); treble=Smooth(treble,U(t*gain),dt,.12);
            baseline=Smooth(baseline,energy,dt,2); bool edge=hit>=.85; beat=Math.Max(beat*Math.Exp(-dt/.20),edge&&!priorBeat?U(hit*gain):0); priorBeat=edge;
            phase=(phase+dt*(.08+Math.Clamp(speed,0,100)/150)*(bpm>=40&&bpm<=240?bpm/100:1))%1000;
            bool changed=key!=track||select!=selection; track=key; selection=select;
            if(select=="Shuffle" && changed) { string old=chosen; do { chosen=Styles[random.Next(Styles.Length-1)]; } while(chosen==old); }
            if(select=="Automatic" && (changed||time>=nextChoice))
            {
                // Slow selection cadence avoids distracting rapid style changes.
                chosen=energy<.08?"Breathing Glow":
                    energy<.17?"Liquid Chrome":
                    energy>.90&&bass>.70?"Bass Explosion":
                    energy>.75&&bass>.55?"Solar Flare":
                    treble>mid+.32?"Electric Lightning":
                    treble>mid+.17?"Electric Storm":
                    bass>treble+.32?"Neon Pulse":
                    bass>treble+.20?"Heartbeat":
                    mid>.55?"Plasma Flow":
                    bpm>=130?"Neon Chase":
                    energy<.35?"Cosmic Energy":
                    treble>.50?"Prism Shift":
                    bpm>=90?"Dual Orbit":
                    mid<.20?"Aurora Flow":"Liquid Aurora";
                nextChoice=time+10;
            }
            string style=select=="Fully Generative"?"Generative Lighting":select=="Manual"?mode:chosen;
            bool isAdvanced=Array.IndexOf(Styles,style)>=0;
            if(PaletteMode=="Single Color") legacy=First; frame.LegacyColor=legacy; frame.LegacyIntensity=legacyIntensity;
            if(!isAdvanced && PaletteMode=="Style Colors") { frame.Advanced=false; active=""; return frame; }
            var paletteKey=(PaletteMode,First,Second,Third);
            bool paletteChanged=!paletteKey.Equals(lastPalette); lastPalette=paletteKey;
            if(active!=style||paletteChanged) { Array.Copy(frame.Colors,previous,previous.Length); if(active=="") for(int i=0;i<previous.Length;i++) previous[i]=Bright(legacy,legacyIntensity); active=style; transition=0; }
            transition=Math.Min(1,transition+dt/.45); frame.Advanced=true;
            for(int i=0;i<frame.Colors.Length;i++) {
                double x=(double)i/frame.Colors.Length, w=Wave(x*3-phase), v=.3+.7*energy; Color c=accent;
                double palettePosition=x-phase;
                if(!isAdvanced) { c=legacy; v=legacyIntensity; }
                switch(style) {
                    case "Aurora Flow": c=Mix(Color.FromRgb(25,220,170),Color.FromRgb(125,70,255),Wave(x*2-phase)); v=.25+.65*w+.1*beat; break;
                    case "RGB Wave": c=Hue(x-phase); v=.65+.35*beat; break;
                    case "Neon Pulse": c=Mix(accent,Colors.White,beat*.5); v=.18+.55*Wave(x*2-phase)+.45*beat; break;
                    case "Electric Lightning": c=Mix(Colors.DeepSkyBlue,Colors.White,Math.Pow(Wave(x*17-phase*5),8)); v=.12+.8*Math.Pow(Wave(x*17-phase*5),7)*(.35+.65*treble)+.3*beat; break;
                    case "Comet Trail": c=Mix(accent,Colors.White,Math.Pow(1-Dist(x,phase),12)); v=.06+.94*Math.Exp(-Dist(x,phase)*18); break;
                    case "Liquid Flow": double trail=(phase-x)%1; if(trail<0)trail+=1; double head=Math.Exp(-trail*12); double ribbon=Math.Exp(-Math.Pow((trail-.16)/.13,2)); c=Mix(accent,Colors.Cyan,.25+.65*ribbon); v=.36+.48*head+.25*ribbon+.12*beat; break;
                    case "Bass Explosion": c=Mix(Colors.OrangeRed,Colors.Gold,bass); v=.12+.75*beat*Math.Pow(Wave(x*4-phase),2)+.45*bass; break;
                    case "Spectrum": c=Hue(x*.85); v=.1+.9*(x<.333?bass:x<.666?mid:treble); break;
                    case "Corner Pulse": v=.1+.9*Math.Pow(Wave(x*4),10)*(.3+.7*beat); break;
                    case "Fire & Ice": c=Mix(Colors.OrangeRed,Colors.DeepSkyBlue,Wave(x-phase)); v=.3+.6*w+.1*beat; break;
                    case "Breathing Glow": v=.15+.7*Wave(phase*.7)+.15*energy; break;
                    // 21.1 — Liquid Aurora / Plasma Flow
                    case "Liquid Aurora":
                    {
                        double curtain=Wave(2*x-phase+.17*Wave(x+phase*.5));
                        double silk=Wave(3*x+phase*.5);
                        c=Mix(Mix(Aqua,Violet,curtain),Rose,.30*silk);
                        v=.46+.32*curtain+.10*silk+.09*energy+.09*beat;
                        palettePosition=x-phase+.12*Wave(2*x+phase*.5);
                        break;
                    }
                    case "Plasma Flow":
                    {
                        double a=Wave(3*x-phase);
                        double b2=Wave(2*x+phase*.5);
                        double fusion=a*b2;
                        c=Mix(Mix(Indigo,Rose,a),Aqua,.62*b2);
                        v=.43+.32*fusion+.13*Math.Max(a,b2)+.13*bass+.09*beat;
                        palettePosition=x-phase+.16*(a-b2);
                        break;
                    }
                    // 21.2 — Electric Storm / Neon Chase
                    case "Electric Storm":
                    {
                        double charge=Sqr(Wave(5*x-phase*2+.2*Wave(x+phase)));
                        double filament=Sqr(Wave(9*x+phase));
                        c=Mix(Mix(Indigo,Ice,charge),Colors.White,.32*filament*treble);
                        v=.44+.24*charge+.16*filament+.12*treble+.09*beat;
                        palettePosition=x-phase+.09*Wave(3*x+phase);
                        break;
                    }
                    case "Neon Chase":
                    {
                        double chaseHead=Ribbon(x,phase,.18);
                        double chaseTail=Ribbon(x,phase-.24,.24);
                        c=Mix(Mix(Violet,Rose,chaseTail),Aqua,.86*chaseHead);
                        v=.42+.43*chaseHead+.13*chaseTail+.10*beat;
                        palettePosition=x-phase;
                        break;
                    }
                    // 21.3 — Cosmic Energy / Solar Flare
                    case "Cosmic Energy":
                    {
                        double nebula=Wave(2*x+phase*.25);
                        double drift=Wave(3*x-phase*.5+.12*nebula);
                        c=Mix(Mix(Indigo,Violet,nebula),Ice,.52*drift);
                        v=.46+.25*nebula+.17*drift+.10*energy;
                        palettePosition=x+phase*.25+.13*drift;
                        break;
                    }
                    case "Solar Flare":
                    {
                        double crest=Ribbon(x,phase,.20);
                        double corona=Wave(2*x-phase+.12*Wave(x+phase));
                        c=Mix(Mix(Colors.OrangeRed,Amber,corona),Colors.LightYellow,.60*crest);
                        v=.44+.28*crest+.13*corona+.14*bass+.10*beat;
                        palettePosition=x-phase+.10*corona;
                        break;
                    }
                    // 21.4 — Prism Shift / Heartbeat
                    case "Prism Shift":
                    {
                        double refraction=Wave(3*x+phase*.5);
                        c=Hue(x-phase*.5+.10*refraction);
                        v=.54+.22*refraction+.13*treble+.08*beat;
                        palettePosition=x-phase*.5+.10*refraction;
                        break;
                    }
                    case "Heartbeat":
                    {
                        // Audio beat envelope, not a synthetic strobe.
                        double spreading=Wave(2*x-phase);
                        c=Mix(Rose,Colors.LightPink,.35*spreading+.35*beat);
                        v=.45+.20*spreading+.15*bass+.16*beat;
                        palettePosition=x-phase*.5;
                        break;
                    }
                    // 21.5 — Dual Orbit / Liquid Chrome
                    case "Dual Orbit":
                    {
                        double one=Ribbon(x,phase,.18);
                        double two=Ribbon(x,.5-phase,.18);
                        double blend=(two+.12)/(one+two+.24);
                        c=Mix(Aqua,Rose,blend);
                        v=.42+.42*Math.Max(one,two)+.09*energy+.09*beat;
                        palettePosition=x-phase+.15*(one-two);
                        break;
                    }
                    case "Liquid Chrome":
                    {
                        double metal=Wave(2*x-phase*.5+.22*Wave(x+phase*.25));
                        double specular=Sqr(Sqr(Wave(3*x+phase*.5)));
                        c=Mix(Mix(ChromeDark,ChromeLight,metal),Ice,.28*specular);
                        v=.48+.28*metal+.18*specular+.07*energy;
                        palettePosition=x-phase*.5+.16*metal;
                        break;
                    }
                    case "Generative Lighting": double build=U((energy-baseline)*4); c=Mix(accent,Hue(x*.5+phase*.1+treble*.3),.25+.65*energy); v=.15+.45*Wave(x*(2+Math.Round(mid*4))-phase)+.25*bass+.35*beat+.2*build; break;
                }
                double p=Fraction(palettePosition);
                if(PaletteMode=="Single Color") c=First;
                else if(PaletteMode=="Dual Color") c=Mix(First,Second,Wave(p));
                else if(PaletteMode=="Multicolor"||PaletteMode=="Album Artwork") { double q=p*3; c=q<1?Mix(First,Second,q):q<2?Mix(Second,Third,q-1):Mix(Third,First,q-2); }
                Color target=Bright(c,Math.Max(.36,v));
                if(transition>=1) { frame.Colors[i]=target; continue; }
                Color old=previous[i]; double f=transition*transition*(3-2*transition);
                Color mixed=Mix(old,target,f); mixed.A=(byte)(old.A+(target.A-old.A)*f); frame.Colors[i]=mixed;
            }
            return frame;
        }
    }
}
