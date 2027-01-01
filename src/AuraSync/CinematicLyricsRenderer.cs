using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync;

// One retained drawing surface; cached glyphs and particle samples, no additional timers.
internal sealed class CinematicLyricsRenderer : ILyricsRenderer
{
    internal static bool Supports(LyricsStyle style) => style is LyricsStyle.GravityLyrics or
        LyricsStyle.LiquidGlassTypography or LyricsStyle.ParticleMorph or LyricsStyle.InfiniteDepth or LyricsStyle.SemanticCinema;
    private readonly Canvas canvas;
    private readonly Scene surface;
    private bool disposed;
    public LyricsStyle Style { get; }
    public CinematicLyricsRenderer(Canvas canvas,LyricsStyle style)
    {
        this.canvas=canvas;Style=style;
        surface=new Scene(style){IsHitTestVisible=false,ClipToBounds=true};
        canvas.Children.Add(surface);canvas.SizeChanged+=Resized;Resized(null!,null!);
    }
    private void Resized(object sender,SizeChangedEventArgs e)
    {if(!disposed)surface.Resize(canvas.ActualWidth,canvas.ActualHeight);}
    public void Render(string currentLyric,string nextLyric,bool animate=true)
    {if(!disposed&&string.IsNullOrWhiteSpace(currentLyric))surface.Clear();}
    public void UpdateSettings(LyricsStyleSettings settings){if(!disposed)surface.Settings(settings);}
    public void UpdateAudio(MusicAnalysisInfo music){if(!disposed)surface.Audio(music);}
    public void UpdateTiming(LyricTimingFrame frame){if(!disposed)surface.Timing(frame);}
    public void Clear(){if(!disposed)surface.Clear();}
    public void Dispose(){if(disposed)return;disposed=true;canvas.SizeChanged-=Resized;canvas.Children.Remove(surface);surface.Clear();}

    private sealed class Scene : FrameworkElement
    {
        private static readonly Point Zero=new(0,0);
        private readonly LyricsStyle style;
        private LyricsStyleSettings settings=new();
        private LyricTimingFrame? frame;
        private TextShape? current,prior,next;
        private string raw="",priorRaw="",nextRaw="",font="";
        private double w,h,dpi=1,fontSize,phase=1,t,bass,energy,targetBass,targetEnergy,lastTime;
        private int lastLine=-1,lastWord=-1,lastCount;
        private bool transition,dirty=true;
        private Color face=Colors.White,accent=Colors.SkyBlue,third=Colors.MediumPurple;
        private SolidColorBrush ink=Brushes.White,accentInk=Brushes.White,particleInk=Brushes.White,depthInk=Brushes.White;
        private Brush glass=Brushes.White,sheen=Brushes.White;
        private Pen? outline,glow,starPen;
        private MotionMeaningResult meaning;
        private FormattedText? semanticSymbol;
        private readonly Random rand=new(4721);
        private readonly Point[] seeds=new Point[48];
        private readonly MatrixTransform[] poses=new MatrixTransform[24];
        private int poseIndex;
        private bool WordMode=>style is LyricsStyle.GravityLyrics or LyricsStyle.InfiniteDepth;
        private static double Unit(double x)=>WordStackMotion.Unit(x);
        private static double Safe(double x,double fallback)=>double.IsFinite(x)?x:fallback;
        private bool Animated=>settings.EnableAnimations&&Safe(settings.AnimationIntensity,0)>0;
        private double Strength=>Animated?Math.Clamp(Safe(settings.AnimationIntensity,1),0,1.5):0;
        internal Scene(LyricsStyle style)
        {
            this.style=style;
            for(int i=0;i<poses.Length;i++)poses[i]=new MatrixTransform();
            for(int i=0;i<seeds.Length;i++)seeds[i]=new Point(rand.NextDouble(),rand.NextDouble());
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        }
        private static SolidColorBrush Solid(Color c,double alpha=1)
        {var b=new SolidColorBrush(c){Opacity=Unit(alpha)};b.Freeze();return b;}
        private static Pen Stroke(Color c,double alpha,double width)
        {var p=new Pen(Solid(c,alpha),width){LineJoin=PenLineJoin.Round};p.Freeze();return p;}
        private static LinearGradientBrush Gradient(Color a,Color b,Color c,double opacity)
        {
            var result=new LinearGradientBrush{StartPoint=new Point(.1,0),EndPoint=new Point(.85,1),Opacity=Unit(opacity)};
            result.GradientStops.Add(new GradientStop(a,0));result.GradientStops.Add(new GradientStop(b,.43));
            result.GradientStops.Add(new GradientStop(c,1));result.Freeze();return result;
        }
        private void Palette()
        {
            ink=Solid(face);accentInk=Solid(accent);particleInk=Solid(AlbumArtworkPalette.Mix(accent,Colors.White,.35));
            depthInk=Solid(AlbumArtworkPalette.Mix(accent,Colors.Black,.55));
            glass=Gradient(AlbumArtworkPalette.Mix(face,Colors.White,.82),AlbumArtworkPalette.Mix(accent,face,.60),AlbumArtworkPalette.Mix(third,Colors.White,.25),.84);
            var highlight=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.35)};
            highlight.GradientStops.Add(new GradientStop(Colors.Transparent,0));
            highlight.GradientStops.Add(new GradientStop(Color.FromArgb(185,255,255,255),.5));
            highlight.GradientStops.Add(new GradientStop(Colors.Transparent,1));highlight.Freeze();sheen=highlight;
            outline=Stroke(Colors.Black,.65,1.8);glow=Stroke(face,.38,2.8);starPen=Stroke(accent,.32,.85);
        }
        internal void Resize(double width,double height)
        {
            double d=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if(w==width&&h==height&&Math.Abs(d-dpi)<.01)return;
            w=Math.Max(0,Safe(width,0));h=Math.Max(0,Safe(height,0));dpi=Math.Max(1,d);Width=w;Height=h;dirty=true;Rebuild();InvalidateVisual();
        }
        internal void Settings(LyricsStyleSettings value)
        {
            settings=value;
            string family=string.IsNullOrWhiteSpace(value.FontFamily)?"Segoe UI":value.FontFamily;
            double fs=Math.Clamp(Safe(value.FontSize,48),8,150);
            Color newThird=AlbumArtworkPalette.ForSettings(value)?.Tertiary??value.AccentColor;
            if(outline==null||face!=value.TextColor||accent!=value.AccentColor||third!=newThird||font!=family||fontSize!=fs)
            {
                font=family;fontSize=fs;face=value.TextColor;accent=value.AccentColor;third=newThird;Palette();dirty=true;Rebuild();
            }
            if(!Animated){transition=false;phase=1;prior=null;priorRaw="";}
            InvalidateVisual();
        }
        internal void Audio(MusicAnalysisInfo value)
        {targetBass=value.IsPlaying?Unit(value.Bass):0;targetEnergy=value.IsPlaying?Unit(value.Energy):0;}
        private sealed class TextShape
        {
            internal FormattedText Text {get;}
            internal Geometry Glyph {get;}
            internal Point[] Samples {get;}
            internal double Width=>Math.Max(1,Text.MaxTextWidth);
            internal double Height=>Math.Max(1,Text.Height);
            internal TextShape(FormattedText text,Geometry glyph,Point[] samples){Text=text;Glyph=glyph;Samples=samples;}
        }
        private static FlowDirection Direction(string value)
        {
            foreach(char c in value)if(char.IsLetter(c))return c>='\u0590'&&c<='\u08ff'?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            return FlowDirection.LeftToRight;
        }
        private TextShape? Shape(string value,bool preview=false)
        {
            if(string.IsNullOrWhiteSpace(value)||w<8||h<8)return null;
            double size=Math.Max(8,Math.Min(fontSize*(preview ? .52 : WordMode ? 1.95 : 1.27),h*(WordMode ? .19 : .125)));
            FormattedText Layout(double sizeValue)
            {
                return new FormattedText(value,CultureInfo.CurrentUICulture,Direction(value),
                    new Typeface(new FontFamily(string.IsNullOrEmpty(font)?"Segoe UI":font),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
                    sizeValue,ink,dpi){MaxTextWidth=Math.Max(1,w*.82),TextAlignment=TextAlignment.Center};
            }
            var text=Layout(size);
            if(text.Height>h*.35)text=Layout(Math.Max(4,size*h*.35/text.Height));
            Geometry glyph=text.BuildGeometry(Zero);
            if(glyph.CanFreeze)glyph.Freeze();
            var points=new List<Point>();
            if(style==LyricsStyle.ParticleMorph&&!preview&&!glyph.Bounds.IsEmpty)
            {
                // Deterministic samples of actual letter ink; bounded cost per line.
                Rect b=glyph.Bounds;var random=new Random(MotionLyricSemantics.StableSeed(value));
                Geometry flattened=glyph.GetFlattenedPathGeometry(.9,ToleranceType.Absolute);
                for(int attempt=0;attempt<1200&&points.Count<160;attempt++)
                {
                    var p=new Point(b.X+random.NextDouble()*b.Width,b.Y+random.NextDouble()*b.Height);
                    if(flattened.FillContains(p))points.Add(p);
                }
            }
            return new TextShape(text,glyph,points.ToArray());
        }
        private void Rebuild()
        {
            if(frame==null||w<8||h<8)return;
            current=Shape(raw);prior=Shape(priorRaw);next=Shape(nextRaw,true);
            semanticSymbol=style==LyricsStyle.SemanticCinema&&!string.IsNullOrEmpty(meaning.Symbol)?
                new FormattedText(meaning.Symbol,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI Emoji"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),
                    Math.Clamp(fontSize*.68,15,44),accentInk,dpi):null;
            dirty=false;
        }
        internal void Timing(LyricTimingFrame value)
        {
            if(!value.HasLyrics||value.ActiveWordIndex<0||value.ActiveWordIndex>=value.Words.Count){Clear();return;}
            int word=value.ActiveWordIndex;
            int identity=WordMode?word:-1;
            bool changed=lastLine!=value.LineIndex||lastWord!=identity||frame?.StartTime!=value.StartTime;
            double pos=Safe(value.Position.TotalSeconds,0),dt=frame==null ? .016 : Math.Clamp(pos-lastTime,0,.10);
            bool seek=frame!=null&&(pos<lastTime-.001||pos-lastTime>.5);
            double smoothing=1-Math.Exp(-dt/.16);bass+=(targetBass-bass)*smoothing;energy+=(targetEnergy-energy)*smoothing;
            lastTime=pos;if(Animated)t+=dt*Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
            if(changed)
            {
                bool adjacent=WordMode?WordStackMotion.Sequential(lastLine,lastWord,lastCount,value.LineIndex,word):
                    (lastLine>=0&&value.LineIndex==lastLine+1);
                transition=Animated&&adjacent&&!seek&&current!=null;
                priorRaw=transition?raw:"";
                raw=WordMode?value.Words[word].Text:value.CurrentLyric;
                lastLine=value.LineIndex;lastWord=identity;lastCount=value.Words.Count;
                meaning=MotionLyricSemantics.Analyze(value.CurrentLyric,"",value.NextLyric);
            }
            if(seek){transition=false;priorRaw="";prior=null;}
            string upcoming=WordMode&&word+1<value.Words.Count?value.Words[word+1].Text:
                WordMode?FirstWord(value.NextLyric):value.NextLyric;
            bool relayout=changed||dirty||upcoming!=nextRaw||seek;
            nextRaw=upcoming;frame=value;
            if(relayout)Rebuild();
            double start=WordMode?value.Words[word].StartTime.TotalSeconds:value.StartTime.TotalSeconds;
            double end=WordMode?value.Words[word].EndTime.TotalSeconds:value.EndTime.TotalSeconds;
            double duration=Math.Max(.001,Math.Min((WordMode ? .40 : .82)/Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3),(end-start)*.75));
            phase=transition&&Animated?Unit((pos-start)/duration):1;
            if(phase>=1){prior=null;priorRaw="";transition=false;}
            if(Animated||relayout)InvalidateVisual();
        }
        private static string FirstWord(string value)
        {var words=value.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);return words.Length>0?words[0]:"";}
        internal void Clear(){frame=null;current=prior=next=null;raw=priorRaw=nextRaw="";lastLine=lastWord=-1;lastCount=0;semanticSymbol=null;t=0;phase=1;transition=false;bass=energy=targetBass=targetEnergy=0;InvalidateVisual();}
        private void DrawShape(DrawingContext dc,TextShape? shape,double x,double y,double scale,double angle,double opacity,bool isGlass=false,bool extrusion=false)
        {
            if(shape==null||opacity<=.002||scale<=0||poseIndex>=poses.Length)return;
            Matrix m=Matrix.Identity;m.Translate(-shape.Width*.5,-shape.Height*.5);m.Scale(scale,scale);m.Rotate(angle);m.Translate(x,y);
            var pose=poses[poseIndex++];pose.Matrix=m;
            dc.PushTransform(pose);dc.PushOpacity(Unit(opacity));
            if(extrusion&&!shape.Glyph.Bounds.IsEmpty)
            {
                int layers=AdaptiveQualityEngine.GlowMultiplier>.8?5:3;
                for(int j=layers;j>=1;j--)
                {
                    dc.PushTransform(new TranslateTransform(j*1.4,j*1.8));dc.DrawGeometry(depthInk,null,shape.Glyph);dc.Pop();
                }
            }
            if(settings.EnableGlow&&settings.GlowIntensity>0)
            {
                dc.PushOpacity(Unit(settings.GlowIntensity/100)*AdaptiveQualityEngine.GlowMultiplier);
                dc.DrawGeometry(null,glow,shape.Glyph);dc.Pop();
            }
            dc.DrawGeometry(null,outline,shape.Glyph);
            if(isGlass&&!shape.Glyph.Bounds.IsEmpty)
            {
                dc.DrawText(shape.Text,Zero);
                dc.DrawGeometry(glass,null,shape.Glyph);
                if(Animated)
                {
                    Rect b=shape.Glyph.Bounds;double band=Math.Max(14,b.Width*.27);
                    double shift=((t*100)%(b.Width+band*2))-band;
                    dc.PushClip(shape.Glyph);dc.DrawRectangle(sheen,null,new Rect(b.X+shift,b.Y,band,b.Height));dc.Pop();
                }
                dc.DrawGeometry(null,StrokeThin,shape.Glyph);
            }
            else dc.DrawText(shape.Text,Zero);
            dc.Pop();dc.Pop();
        }
        private static readonly Pen StrokeThin=Stroke(Colors.White,.46,.72);
        private void Particles(DrawingContext dc,double x,double y,double e)
        {
            if(current==null||prior==null||phase>=1||!settings.EnableDecorations)return;
            var a=prior.Samples;var b=current.Samples;if(a.Length==0||b.Length==0)return;
            int count=Math.Clamp((int)(Math.Max(a.Length,b.Length)*AdaptiveQualityEngine.ParticleMultiplier),1,200);
            double arc=Math.Sin(Math.PI*e);
            for(int i=0;i<count;i++)
            {
                Point from=a[i%a.Length],to=b[i%b.Length];
                double px=WordStackMotion.Mix(from.X-prior.Width*.5,to.X-current.Width*.5,e);
                double py=WordStackMotion.Mix(from.Y-prior.Height*.5,to.Y-current.Height*.5,e);
                Point seed=seeds[i%seeds.Length];
                double radius=1.0+seed.Y*1.3;
                dc.PushOpacity(.65*arc+.12);
                dc.DrawEllipse(particleInk,null,new Point(x+px+(seed.X-.5)*54*arc,y+py+(seed.Y-.5)*66*arc),radius,radius);
                dc.Pop();
            }
        }
        private void Semantic(DrawingContext dc,double x,double y,double textHeight)
        {
            if(!settings.EnableDecorations||meaning.Meaning==MotionMeaning.Neutral)return;
            double radius=Math.Clamp(Math.Min(w,h)*.25,45,280);
            double motion=Strength;
            int count=Math.Clamp((int)(24*AdaptiveQualityEngine.ParticleMultiplier),6,24);
            dc.PushOpacity(.45);
            switch(meaning.Meaning)
            {
                case MotionMeaning.Rain:
                    for(int i=0;i<count;i++){Point s=seeds[i];double px=x+(s.X-.5)*radius*2;double py=y-radius+((s.Y+(t*.23)*motion)%1)*radius*2;dc.DrawLine(starPen,new Point(px,py),new Point(px-6,py+18));}break;
                case MotionMeaning.Sky:
                case MotionMeaning.Lonely:
                    for(int i=0;i<count;i++){Point s=seeds[i];Point p=new(x+(s.X-.5)*radius*2,y+(s.Y-.5)*radius*1.7);dc.PushOpacity(.4+.6*(.5+.5*Math.Sin(t*1.4*motion+i)));dc.DrawEllipse(particleInk,null,p,1.3,1.3);dc.Pop();}break;
                case MotionMeaning.Anger:
                case MotionMeaning.Conflict:
                    for(int i=0;i<count;i++){Point s=seeds[i];double py=y+radius*.5-((s.Y+t*.14*motion)%1)*radius;dc.DrawEllipse(accentInk,null,new Point(x+(s.X-.5)*radius*1.8,py),1.5,2.6);}break;
                default:
                    for(int i=0;i<Math.Min(9,count);i++){double angle=i*Math.PI*2/9+t*.18*motion;dc.DrawEllipse(particleInk,null,new Point(x+Math.Cos(angle)*radius,y+Math.Sin(angle)*radius*.55),1.7,1.7);}break;
            }
            dc.Pop();
            if(semanticSymbol!=null&&textHeight>0)
                dc.DrawText(semanticSymbol,new Point(x-semanticSymbol.Width*.5,y+textHeight*.65+12));
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);if(current==null||w<8||h<8)return;
            poseIndex=0;double e=WordStackMotion.Ease(phase),m=Strength;
            double x=Math.Clamp(Unit(settings.PositionX)*w,w*.12,w*.88),y=Math.Clamp(Unit(settings.PositionY)*h,h*.23,h*.77);
            double lift=Math.Clamp(current.Height*.8,20,100),motion=Math.Min(1,m);
            double rotation=Math.Clamp(Safe(settings.RotationIntensity,1),0,2);
            dc.PushOpacity(Unit(settings.Opacity));
            switch(style)
            {
                case LyricsStyle.GravityLyrics:
                    // Damped bounce on entry, then a restrained bass impact.
                    double bounce=Math.Sin(phase*Math.PI*2.4)*Math.Pow(1-phase,2)*lift*.36*motion;
                    DrawShape(dc,prior,x,y+lift*e*1.1,1+.22*e,-6*e*motion*rotation,1-e);
                    DrawShape(dc,current,x,y-lift*(1-e)*1.2+bounce,1+.035*bass*motion,-8*(1-e)*motion*rotation,.22+.78*e);
                    break;
                case LyricsStyle.LiquidGlassTypography:
                    DrawShape(dc,prior,x,y-lift*.45*e,1-.05*e,0,1-e,true);
                    DrawShape(dc,current,x,y+lift*.35*(1-e)+Math.Sin(t*.8)*2*motion,.95+.05*e,0,e,true);
                    break;
                case LyricsStyle.ParticleMorph:
                    DrawShape(dc,prior,x,y,1+.03*e,0,1-e);
                    Particles(dc,x,y,e);
                    DrawShape(dc,current,x,y,.97+.03*e,0,e);
                    break;
                case LyricsStyle.InfiniteDepth:
                    DrawShape(dc,prior,x,y+lift*.48*e,1+.6*e*motion,3*e*motion*rotation,1-e,false,true);
                    DrawShape(dc,current,x,y-lift*.5*(1-e),.36+.64*e,-4*(1-e)*motion*rotation,.18+.82*e,false,true);
                    break;
                case LyricsStyle.SemanticCinema:
                    Semantic(dc,x,y,current.Height);
                    DrawShape(dc,prior,x,y-lift*.50*e,1-.04*e,0,1-e);
                    DrawShape(dc,current,x,y+lift*.28*(1-e),.95+.05*e,0,e);
                    break;
            }
            if(settings.ShowNextLyric&&next!=null)
            {
                double gap=style==LyricsStyle.SemanticCinema?fontSize*1.30:fontSize*.32;
                DrawShape(dc,next,x,Math.Min(h-next.Height*.5-6,y+current.Height*.56+next.Height*.5+gap),1,0,.52);
            }
            dc.Pop();
        }
    }
}
