using System;
using System.Globalization;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync
{
    // One retained WPF surface. Moving ribbons are clipped to the real lyric
    // glyph ink, so animation fills the letters rather than floating behind them.
    // Playback timing drives the words; elapsed render time drives decorative motion.
    internal sealed class LiquidMotionLyricsRenderer : ILyricsRenderer
    {
        private readonly Canvas canvas;
        private readonly FlowSurface surface;
        private bool disposed;
        public LyricsStyle Style => LyricsStyle.LiquidMotion;
        public LiquidMotionLyricsRenderer(Canvas canvas)
        {
            this.canvas=canvas;
            surface=new FlowSurface { IsHitTestVisible=false,ClipToBounds=true };
            canvas.Children.Add(surface);
            canvas.SizeChanged+=CanvasSizeChanged;
            Resize();
        }
        private void CanvasSizeChanged(object sender,SizeChangedEventArgs e)=>Resize();
        private void Resize()
        {
            if(!disposed)surface.Resize(canvas.ActualWidth,canvas.ActualHeight);
        }
        public void Render(string currentLyric,string nextLyric,bool animate=true)
        { if(!disposed)surface.SetLyrics(currentLyric,nextLyric,animate); }
        public void UpdateSettings(LyricsStyleSettings settings)
        { if(!disposed)surface.SetSettings(settings); }
        public void UpdateAudio(MusicAnalysisInfo music)
        { if(!disposed)surface.SetAudio(music); }
        public void UpdateTiming(LyricTimingFrame frame)
        { if(!disposed)surface.SetTiming(frame); }
        public void Clear(){if(!disposed)surface.ClearLyrics();}
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;canvas.SizeChanged-=CanvasSizeChanged;
            canvas.Children.Remove(surface);
            surface.ClearLyrics();
        }

        private sealed class FlowSurface : FrameworkElement
        {
            private static readonly Point Origin=new(0,0);
            private const int MaxWordRanges=64;
            private const int MaxGlints=18;
            private LyricsStyleSettings settings=new();
            private string currentText="",nextText="",previousText="";
            private FlowLine? current,previous;
            private FormattedText? next;
            private double width,height,dpi=1,layoutFontSize;
            private string layoutFont="";
            private bool hasTiming,animateEntrance;
            private double flowTime,transitionElapsed,entrance=1,wordProgress;
            private long lastFrameTick;
            private int activeWord=-1;
            private double bass,energy,treble,targetBass,targetEnergy,targetTreble;
            private double lastPosition=double.NaN;
            private Color faceColor=Colors.White,firstColor=Colors.SkyBlue,
                secondColor=Colors.MediumPurple,thirdColor=Colors.Cyan;
            private bool paletteReady;
            private Brush textBrush=Brushes.White,baseInk=Brushes.White,
                ribbonInkA=Brushes.White,ribbonInkB=Brushes.White,
                sweepInk=Brushes.White,glintInk=Brushes.White,
                wordInk=Brushes.White,nextInk=Brushes.White;
            private Pen? contrastPen,glowPen,edgePen;

            private static double Safe(double v,double fallback)=>double.IsFinite(v)?v:fallback;
            private static double Unit(double v)=>Math.Clamp(Safe(v,0),0,1);
            private static double Ease(double v){v=Unit(v);return v*v*v*(10+v*(-15+6*v));}
            private static double Mod(double v,double period)=>((v%period)+period)%period;
            private static SolidColorBrush BrushOf(Color color,double opacity=1)
            {
                var result=new SolidColorBrush(color){Opacity=Unit(opacity)};result.Freeze();return result;
            }
            private static Pen PenOf(Color color,double opacity,double thickness)
            {
                var result=new Pen(BrushOf(color,opacity),thickness){LineJoin=PenLineJoin.Round};
                result.Freeze();return result;
            }
            private static LinearGradientBrush Gradient(Color a,Color b,Color c,double opacity=1)
            {
                var brush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.92,1),Opacity=Unit(opacity)};
                brush.GradientStops.Add(new GradientStop(a,0));brush.GradientStops.Add(new GradientStop(b,.49));
                brush.GradientStops.Add(new GradientStop(c,1));brush.Freeze();return brush;
            }
            private static Color Mix(Color a,Color b,double f)=>AlbumArtworkPalette.Mix(a,b,Unit(f));
            private static FlowDirection Direction(string value)
            {
                foreach(char c in value)
                    if(char.IsLetter(c))
                        return (c>='\u0590'&&c<='\u08ff')||(c>='\ufb1d'&&c<='\ufefc')
                            ?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
                return FlowDirection.LeftToRight;
            }

            // Geometry and wave contours are cached per fitted line. Only bounded
            // transforms, clip rectangles, opacity and positions vary per frame.
            private sealed class FlowLine
            {
                public FormattedText Text {get;}
                public Geometry Ink {get;}
                public Rect Bounds {get;}
                public Geometry WaveA {get;}
                public Geometry WaveB {get;}
                public double Period {get;}
                public double Width {get;}
                public double Height=>Text.Height;
                public double Size {get;}
                public FlowDirection Direction {get;}
                public MatchCollection Words {get;}
                public Geometry?[] WordClips {get;}
                public readonly MatrixTransform Placement=new();
                public readonly TranslateTransform WaveShiftA=new(),WaveShiftB=new();
                public readonly RectangleGeometry WordReveal=new();
                public readonly Point[] Glints=new Point[MaxGlints];
                public FlowLine(string value,FormattedText text,Geometry ink,double size,double width)
                {
                    Text=text;Ink=ink;Bounds=ink.Bounds;Size=size;Width=width;Direction=FlowSurface.Direction(value);
                    Words=Regex.Matches(value,@"\S+");
                    int count=Math.Min(Words.Count,MaxWordRanges);
                    WordClips=new Geometry?[count];
                    for(int i=0;i<count;i++)
                    {
                        Match word=Words[i];
                        try
                        {
                            Geometry? clip=text.BuildHighlightGeometry(Origin,word.Index,word.Length);
                            if(clip!=null&&!clip.Bounds.IsEmpty)
                            {if(clip.CanFreeze)clip.Freeze();WordClips[i]=clip;}
                        }
                        catch(ArgumentException){}
                        catch(InvalidOperationException){}
                    }
                    Period=Math.Clamp(size*3.4,70,300);
                    WaveA=BuildRibbon(Bounds,Period,size,.44,.32,.18);
                    WaveB=BuildRibbon(Bounds,Period,size,.76,.15,.24);
                    int seed=17;foreach(char c in value)seed=unchecked(seed*31+c);
                    var random=new Random(seed);
                    for(int i=0;i<Glints.Length;i++)Glints[i]=new Point(random.NextDouble(),random.NextDouble());
                }
                public bool MatchesWord(int index,string value)=>index>=0&&index<Words.Count&&
                    string.Equals(Words[index].Value,value,StringComparison.Ordinal);
            }

            // Repeated, curved bands cover every visible row. The geometry spans
            // extra periods at both ends so modulo motion loops with no seam.
            private static Geometry BuildRibbon(Rect b,double period,double size,double level,double thickness,double phase)
            {
                if(b.IsEmpty||b.Width<=0||b.Height<=0)return Geometry.Empty;
                double pitch=Math.Max(9,size*1.19);
                int rows=Math.Clamp((int)Math.Ceiling(b.Height/pitch),1,8);
                double left=b.Left-period*2,right=b.Right+period*2;
                int steps=Math.Clamp((int)Math.Ceiling((right-left)/period*8),8,96);
                var g=new StreamGeometry();
                using(var context=g.Open())
                {
                    for(int row=0;row<rows;row++)
                    {
                        double center=b.Top+Math.Min(b.Height*.94,pitch*(row+level));
                        double amplitude=Math.Min(pitch*.17,b.Height*.28);
                        double k=Math.PI*2/period;
                        double Wave(double x)=>center+Math.Sin((x-b.Left)*k+phase*Math.PI*2)*amplitude;
                        double Slope(double x)=>Math.Cos((x-b.Left)*k+phase*Math.PI*2)*amplitude*k;
                        void Curve(double x0,double x1,double offset)
                        {
                            double d=(x1-x0)/3;
                            context.BezierTo(new Point(x0+d,Wave(x0)+offset+Slope(x0)*d),
                                new Point(x1-d,Wave(x1)+offset-Slope(x1)*d),
                                new Point(x1,Wave(x1)+offset),true,false);
                        }
                        double band=Math.Max(2,pitch*thickness);
                        context.BeginFigure(new Point(left,Wave(left)-band*.5),true,true);
                        for(int i=1;i<=steps;i++)
                        {
                            double x=left+(right-left)*i/steps;
                            Curve(left+(right-left)*(i-1)/steps,x,-band*.5);
                        }
                        context.LineTo(new Point(right,Wave(right)+band*.5),true,false);
                        for(int i=steps-1;i>=0;i--)
                        {
                            double x=left+(right-left)*i/steps;
                            Curve(left+(right-left)*(i+1)/steps,x,band*.5);
                        }
                    }
                }
                g.Freeze();return g;
            }

            private string FontName=>string.IsNullOrWhiteSpace(settings.FontFamily)?"Segoe UI":settings.FontFamily;
            private double FontSizeValue=>Math.Clamp(Safe(settings.FontSize,48),8,150);
            private Typeface TypefaceFor()=>new(new FontFamily(FontName),FontStyles.Normal,FontWeights.ExtraBold,FontStretches.Normal);
            private FormattedText Format(string text,double size,double maxWidth,Brush brush)
            {
                return new FormattedText(text,CultureInfo.CurrentUICulture,Direction(text),TypefaceFor(),size,brush,dpi)
                {
                    MaxTextWidth=Math.Max(1,maxWidth),TextAlignment=TextAlignment.Center,Trimming=TextTrimming.None
                };
            }
            private FlowLine? BuildLine(string text)
            {
                if(string.IsNullOrWhiteSpace(text)||width<8||height<8)return null;
                double available=Math.Max(1,Math.Min(width*.86,width-24));
                double size=Math.Clamp(FontSizeValue*1.08,8,Math.Max(8,height*.20));
                double maxHeight=Math.Max(12,height*.32);
                var ft=Format(text,size,available,textBrush);
                for(int i=0;i<10&&ft.Height>maxHeight&&size>8;i++)
                {
                    size=Math.Max(8,size*.81);ft=Format(text,size,available,textBrush);
                }
                double natural=Math.Clamp(ft.WidthIncludingTrailingWhitespace+5,
                    Math.Min(available,Math.Max(16,size*1.4)),available);
                ft=Format(text,size,natural,textBrush);
                if(ft.Height>maxHeight)
                {ft.MaxTextHeight=Math.Max(size*1.4,maxHeight);ft.Trimming=TextTrimming.CharacterEllipsis;}
                Geometry ink=Geometry.Empty;
                try {ink=ft.BuildGeometry(Origin);if(ink.CanFreeze)ink.Freeze();}
                catch(ArgumentException){}
                catch(InvalidOperationException){}
                return new FlowLine(text,ft,ink,size,natural);
            }
            private void BuildNext()
            {
                next=null;
                if(string.IsNullOrWhiteSpace(nextText)||width<8||height<8)return;
                double size=Math.Clamp(FontSizeValue*.47,8,Math.Max(8,height*.09));
                next=Format(nextText,size,Math.Max(1,width*.78),nextInk);
                next.MaxTextHeight=Math.Max(size*1.4,height*.16);next.Trimming=TextTrimming.CharacterEllipsis;
            }
            private void Rebuild()
            {
                layoutFont=FontName;layoutFontSize=FontSizeValue;
                current=BuildLine(currentText);
                previous=animateEntrance?BuildLine(previousText):null;
                BuildNext();InvalidateVisual();
            }

            private void UpdatePalette(bool force=false)
            {
                AlbumArtworkPalette? album=AlbumArtworkPalette.ForSettings(settings);
                Color face=album?.LyricText??settings.TextColor;
                Color a=album?.Primary??settings.AccentColor;
                Color b=album?.Secondary??Mix(a,face,.62);
                Color c=album?.Tertiary??Mix(a,Colors.White,.70);
                if(!force&&paletteReady&&face==faceColor&&a==firstColor&&b==secondColor&&c==thirdColor)return;
                paletteReady=true;faceColor=face;firstColor=a;secondColor=b;thirdColor=c;
                Color high=AlbumArtworkPalette.Readable(Mix(face,c,.35),.79);
                Color low=AlbumArtworkPalette.Readable(Mix(face,a,.62),.39);
                Color middle=AlbumArtworkPalette.Readable(Mix(face,b,.50),.54);
                textBrush=BrushOf(AlbumArtworkPalette.Readable(face,.55));
                baseInk=Gradient(high,middle,low);
                ribbonInkA=Gradient(AlbumArtworkPalette.Readable(a,.53),
                    AlbumArtworkPalette.Readable(b,.72),high,.82);
                ribbonInkB=Gradient(high,AlbumArtworkPalette.Readable(c,.76),middle,.72);
                var sheen=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,255,255),0));
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(28,255,255,255),.28));
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(200,255,255,255),.50));
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(28,255,255,255),.72));
                sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,255,255),1));sheen.Freeze();sweepInk=sheen;
                glintInk=BrushOf(high,.88);wordInk=BrushOf(high,.40);nextInk=BrushOf(AlbumArtworkPalette.Readable(face,.55),.63);
                contrastPen=PenOf(Colors.Black,.76,1.3);
                glowPen=PenOf(Mix(a,high,.42),.22,Math.Clamp(FontSizeValue*.085,1.5,7));
                edgePen=PenOf(Mix(face,Colors.White,.65),.32,.65);
                current?.Text.SetForegroundBrush(textBrush);previous?.Text.SetForegroundBrush(textBrush);
                next?.SetForegroundBrush(nextInk);
            }

            public void Resize(double w,double h)
            {
                w=Math.Max(0,Safe(w,0));h=Math.Max(0,Safe(h,0));
                double newDpi=Math.Max(1,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                if(w==width&&h==height&&Math.Abs(newDpi-dpi)<.01)return;
                width=w;height=h;dpi=newDpi;Width=w;Height=h;Rebuild();
            }
            public void SetSettings(LyricsStyleSettings value)
            {
                settings=value;
                if(!settings.EnableAnimations){animateEntrance=false;entrance=1;previous=null;previousText="";}
                UpdatePalette();
                if(layoutFont!=FontName||layoutFontSize!=FontSizeValue)
                {UpdatePalette(true);Rebuild();}
                else InvalidateVisual();
            }
            public void SetLyrics(string value,string upcoming,bool animate)
            {
                value??="";upcoming??="";
                if(string.IsNullOrWhiteSpace(value)){ClearLyrics();return;}
                if(currentText==value&&nextText==upcoming)return;
                if(currentText!=value)
                {
                    animateEntrance=animate&&settings.EnableAnimations;
                    previousText=animateEntrance?currentText:"";
                    previous=animateEntrance?current:null;
                    currentText=value;current=BuildLine(currentText);
                    hasTiming=false;activeWord=-1;wordProgress=0;transitionElapsed=0;entrance=animateEntrance?0:1;
                }
                nextText=upcoming;BuildNext();InvalidateVisual();
            }
            public void SetAudio(MusicAnalysisInfo music)
            {
                targetBass=music.IsPlaying?Unit(music.Bass):0;
                targetEnergy=music.IsPlaying?Unit(music.Energy):0;
                targetTreble=music.IsPlaying?Unit(music.Treble):0;
            }
            public void SetTiming(LyricTimingFrame frame)
            {
                if(!frame.HasLyrics||frame.CurrentLyric!=currentText||current==null)return;
                double t=Safe(frame.Position.TotalSeconds,0);
                long now=Stopwatch.GetTimestamp();
                double dt=lastFrameTick==0?.016:Math.Clamp((now-lastFrameTick)/(double)Stopwatch.Frequency,0,.085);
                lastFrameTick=now;
                bool seek=double.IsFinite(lastPosition)&&Math.Abs(t-lastPosition)>.65;
                double smooth=1-Math.Exp(-Math.Max(.001,dt)/.18);
                bass+=(targetBass-bass)*smooth;energy+=(targetEnergy-energy)*smooth;treble+=(targetTreble-treble)*smooth;
                lastPosition=t;
                int word=frame.Words.Count==current.Words.Count?frame.ActiveWordIndex:-1;
                if(word<0||word>=current.WordClips.Length||!current.MatchesWord(word,frame.Words[word].Text))word=-1;
                bool changed=!hasTiming||word!=activeWord||wordProgress!=Unit(frame.WordProgress);
                wordProgress=!seek&&hasTiming&&word==activeWord?Math.Max(wordProgress,Unit(frame.WordProgress)):Unit(frame.WordProgress);
                activeWord=word;hasTiming=true;
                double speed=Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
                double duration=Math.Max(.025,(frame.EndTime-frame.StartTime).TotalSeconds);
                double transition=Math.Max(.018,Math.Min(.92/speed,duration*.70));
                if(settings.EnableAnimations)flowTime+=dt*speed;
                transitionElapsed+=dt;
                if(seek){animateEntrance=false;previous=null;previousText="";}
                entrance=animateEntrance?Ease(transitionElapsed/transition):1;
                if(entrance>=1){previous=null;previousText="";animateEntrance=false;}
                if((settings.EnableAnimations&&Safe(settings.AnimationIntensity,1)>0)||changed)InvalidateVisual();
            }
            public void ClearLyrics()
            {
                currentText=nextText=previousText="";current=previous=null;next=null;
                hasTiming=animateEntrance=false;entrance=1;activeWord=-1;wordProgress=flowTime=transitionElapsed=0;lastFrameTick=0;
                lastPosition=double.NaN;
                bass=energy=treble=targetBass=targetEnergy=targetTreble=0;InvalidateVisual();
            }

            private void DrawInnerFlow(DrawingContext dc,FlowLine line,double t,double motion,bool live)
            {
                Rect b=line.Bounds;
                if(b.IsEmpty||b.Width<=0||b.Height<=0)
                {dc.DrawText(line.Text,Origin);return;}
                if(settings.EnableGlow&&settings.GlowIntensity>0)
                {
                    dc.PushOpacity(Unit(settings.GlowIntensity/100)*AdaptiveQualityEngine.GlowMultiplier);
                    dc.DrawGeometry(null,glowPen,line.Ink);dc.Pop();
                }
                dc.DrawGeometry(null,contrastPen,line.Ink);
                // Preserve glyphs that WPF cannot outline (e.g. some emoji).
                dc.DrawText(line.Text,Origin);
                dc.PushClip(line.Ink);
                dc.DrawRectangle(baseInk,null,b);
                // Counter-flowing crests and a moving streak, all inside letter ink.
                // Audio modulates a bounded offset, not absolute-time velocity;
                // otherwise late-song energy changes would jump across many periods.
                double phase=motion>0?Mod(t*64+(energy*7+bass*4)*motion,line.Period):line.Period*.21;
                line.WaveShiftA.X=phase-line.Period;
                line.WaveShiftA.Y=Math.Sin(t*1.42)*line.Size*.07*motion-bass*line.Size*.10*motion;
                line.WaveShiftB.X=-phase+line.Period*.32;
                line.WaveShiftB.Y=Math.Cos(t*1.09)*line.Size*.085*motion;
                dc.PushTransform(line.WaveShiftA);dc.DrawGeometry(ribbonInkA,null,line.WaveA);dc.Pop();
                dc.PushTransform(line.WaveShiftB);dc.DrawGeometry(ribbonInkB,null,line.WaveB);dc.Pop();
                double beam=Math.Clamp(b.Width*.19,24,220);
                double sweep=motion>0?Mod(t*82+12*treble*motion,b.Width+beam*2)-beam:b.Width*.40;
                dc.DrawRectangle(sweepInk,null,new Rect(b.Left+sweep,b.Top,beam,b.Height));
                if(settings.EnableDecorations&&live)
                {
                    int count=Math.Clamp((int)Math.Ceiling(MaxGlints*AdaptiveQualityEngine.ParticleMultiplier),4,MaxGlints);
                    for(int i=0;i<count;i++)
                    {
                        Point seed=line.Glints[i];
                        double travel=Mod(seed.X+(t*.075*(.6+seed.Y))*motion,1);
                        double x=b.Left+travel*b.Width;
                        double y=b.Top+(.1+.8*seed.Y+Math.Sin(t*.57+i)*.08*motion)*b.Height;
                        double twinkle=(.27+.55*(.5+.5*Math.Sin(t*2.1+i*2.4))*motion)*Math.Min(1,Math.Min(travel,1-travel)*12);
                        double r=Math.Clamp(line.Size*(.015+.017*seed.Y),.7,2.6);
                        dc.PushOpacity(twinkle);dc.DrawEllipse(glintInk,null,new Point(x,y),r,r);dc.Pop();
                    }
                }
                // Word progress is a secondary light layer, not an opaque fill.
                // The ribbons keep running through both highlighted and unhighlighted letters.
                if(live&&activeWord>=0&&activeWord<line.WordClips.Length&&line.WordClips[activeWord] is Geometry word)
                {
                    Rect r=word.Bounds;
                    if(!r.IsEmpty&&r.Width>0&&r.Height>0)
                    {
                        double p=Unit(wordProgress);
                        double x=line.Direction==FlowDirection.RightToLeft?r.Right-r.Width*p:r.Left;
                        if(p>0)
                        {
                            line.WordReveal.Rect=new Rect(x,r.Top,r.Width*p,r.Height);
                            dc.PushClip(word);dc.PushClip(line.WordReveal);
                            dc.DrawRectangle(wordInk,null,r);dc.Pop();dc.Pop();
                        }
                    }
                }
                dc.Pop();
                dc.DrawGeometry(null,edgePen,line.Ink);
            }

            private void DrawLine(DrawingContext dc,FlowLine line,double x,double y,
                double opacity,double scale,double angle,double t,double motion,bool live)
            {
                if(opacity<=.001)return;
                Matrix transform=Matrix.Identity;
                transform.ScaleAt(scale,scale,line.Width*.5,line.Height*.5);
                transform.RotateAt(angle,line.Width*.5,line.Height*.5);
                transform.Translate(x,y);line.Placement.Matrix=transform;
                dc.PushOpacity(Unit(opacity));dc.PushTransform(line.Placement);
                DrawInnerFlow(dc,line,t,motion,live);dc.Pop();dc.Pop();
            }

            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                if(current==null||width<8||height<8||Unit(settings.Opacity)<=0)return;
                double newDpi=Math.Max(1,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                if(Math.Abs(newDpi-dpi)>.01){dpi=newDpi;Rebuild();}
                FlowLine? line=current;if(line==null)return;
                double motion=settings.EnableAnimations?Math.Clamp(Safe(settings.AnimationIntensity,1),0,2):0;
                double t=motion>0&&hasTiming?flowTime:0;
                double e=motion>0&&hasTiming?entrance:1;
                double margin=Math.Min(24,Math.Min(width,height)*.035);
                bool showNext=settings.ShowNextLyric&&next!=null;
                double nextGap=Math.Clamp(line.Size*.65,18,50);
                double nextH=showNext?next!.Height+nextGap:0;
                double lift=Math.Min(42,line.Height*.48)*Math.Min(1,motion);
                double leftLim=Math.Min(margin,Math.Max(0,(width-line.Width)*.5));
                double x=Math.Clamp(Unit(settings.PositionX)*width-line.Width*.5,leftLim,Math.Max(leftLim,width-line.Width-leftLim));
                double topLim=margin;
                double bottomLim=Math.Max(topLim,height-line.Height-nextH-margin-lift);
                double y=Math.Clamp(Unit(settings.PositionY)*height-line.Height*.5,topLim,bottomLim);
                dc.PushOpacity(Unit(settings.Opacity));
                if(previous!=null&&e<1&&motion>0)
                {
                    double px=Math.Clamp(x+line.Width*.5-previous.Width*.5,0,Math.Max(0,width-previous.Width));
                    double py=y+(line.Height-previous.Height)*.5-e*Math.Min(70,previous.Height*.85+18);
                    DrawLine(dc,previous,px,py,(1-e),1-.025*e,0,t,motion,false);
                }
                double angle=1.15*(1-e)*Math.Min(1,Math.Max(0,Safe(settings.RotationIntensity,1)))*Math.Min(1,motion);
                DrawLine(dc,line,x,y+(1-e)*lift,previous!=null?e:.12+.88*e,1-.025*(1-e),angle,t,motion,true);
                if(showNext)
                {
                    double nx=Math.Clamp(x+line.Width*.5-next!.MaxTextWidth*.5,0,Math.Max(0,width-next.MaxTextWidth));
                    dc.PushOpacity(.48+.22*e);dc.DrawText(next,new Point(nx,y+line.Height+nextGap));dc.Pop();
                }
                dc.Pop();
            }
        }
    }
}
