using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync
{
    // One drawing surface, one playback clock, a bounded real-message history.
    internal sealed class MotionChatRenderer : ILyricsRenderer
    {
        internal static bool IsChatStyle(LyricsStyle s) => s is LyricsStyle.ChatBubble or
            LyricsStyle.ConversationPro or LyricsStyle.DepthChat or LyricsStyle.RomanticChat or
            LyricsStyle.KineticChat or LyricsStyle.MinimalChat;
        private readonly Canvas canvas;
        private readonly ChatSurface surface;
        private bool disposed;
        public LyricsStyle Style { get; }
        public MotionChatRenderer(Canvas canvas, LyricsStyle style)
        {
            this.canvas=canvas; Style=style;
            surface=new ChatSurface(style){IsHitTestVisible=false,ClipToBounds=true};
            canvas.Children.Add(surface); canvas.SizeChanged+=SizeChanged; Resize();
        }
        private void SizeChanged(object sender, SizeChangedEventArgs e)=>Resize();
        private void Resize()=>surface.Resize(canvas.ActualWidth,canvas.ActualHeight);
        public void Render(string currentLyric,string nextLyric,bool animate=true)
        { if(!disposed)surface.SetLyrics(currentLyric,nextLyric,animate); }
        public void UpdateSettings(LyricsStyleSettings settings)
        { if(!disposed)surface.SetSettings(settings); }
        public void UpdateAudio(MusicAnalysisInfo music) { }
        public void UpdateTiming(LyricTimingFrame frame)
        { if(!disposed)surface.SetTiming(frame); }
        public void Clear(){if(!disposed)surface.Clear();}
        public void Dispose()
        {
            if(disposed)return; disposed=true;
            canvas.SizeChanged-=SizeChanged; canvas.Children.Remove(surface);
        }

        private sealed class ChatSurface : FrameworkElement
        {
            private const int Capacity=5;
            private const double Gap=13;
            private readonly LyricsStyle style;
            private readonly List<Message> messages=new();
            private readonly double[] tops=new double[Capacity];
            private LyricsStyleSettings settings=new();
            private string next="";
            private FormattedText? preview;
            private int serial, lastIndex=-1;
            private TimeSpan lastStart;
            private bool awaitingFrame, animate;
            private double entrance=1, wordProgress;
            private int active=-1;
            private bool validTiming;
            private double lane, dpi=1;
            private static readonly Point Origin=new(0,0);
            private static readonly Brush Shadow=Freeze(new SolidColorBrush(Color.FromArgb(45,0,0,0)));
            private static readonly Pen Outline=Freeze(new Pen(new SolidColorBrush(Color.FromArgb(65,255,255,255)),1));
            private bool Minimal=>style==LyricsStyle.MinimalChat;
            private bool Liquid=>style==LyricsStyle.ConversationPro;
            private bool Depth=>style==LyricsStyle.DepthChat;
            private bool Romantic=>style==LyricsStyle.RomanticChat;
            private bool Kinetic=>style==LyricsStyle.KineticChat;
            public ChatSurface(LyricsStyle style){this.style=style;}
            private static T Freeze<T>(T item) where T:Freezable {if(item.CanFreeze)item.Freeze();return item;}
            private static double Safe(double x,double fallback)=>double.IsFinite(x)?x:fallback;
            private static double Unit(double x)=>Math.Clamp(Safe(x,0),0,1);
            private static Color Mix(Color a,Color b,double k)=>Color.FromRgb(
                (byte)(a.R+(b.R-a.R)*k),(byte)(a.G+(b.G-a.G)*k),(byte)(a.B+(b.B-a.B)*k));
            private static Brush Solid(Color c)=>Freeze(new SolidColorBrush(c));
            private static Brush Gradient(Color a,Color b,double opacity=1)=>Freeze(new LinearGradientBrush(a,b,78){Opacity=opacity});
            private double PadX=>Minimal?12:Kinetic?17:Romantic?22:19;
            private double PadY=>Minimal?8:Romantic?17:15;
            private static FlowDirection Direction(string text)
            {
                foreach(char c in text)
                {
                    if(c>=0x0590&&c<=0x08FF)return FlowDirection.RightToLeft;
                    if(char.IsLetter(c))return FlowDirection.LeftToRight;
                }
                return FlowDirection.LeftToRight;
            }
            private FormattedText Format(string text,double size,double width,Brush brush,FontWeight weight)
            {
                string family=string.IsNullOrWhiteSpace(settings.FontFamily)?"Segoe UI":settings.FontFamily;
                if(Romantic&&family=="Segoe UI")family="Georgia";
                var result=new FormattedText(text,CultureInfo.CurrentUICulture,Direction(text),
                   new Typeface(new FontFamily(family),Romantic?FontStyles.Italic:FontStyles.Normal,weight,FontStretches.Normal),size,brush,dpi)
                   {MaxTextWidth=Math.Max(1,width),Trimming=TextTrimming.None};
                return result;
            }
            private sealed class Message
            {
                public readonly string Text;
                public readonly bool Right;
                public readonly MotionMeaningResult Meaning;
                public FormattedText? TextLayout, AccentLayout, Symbol;
                public Geometry? Shape, Prefix, Word;
                public readonly MatrixTransform Movement=new();
                public readonly RectangleGeometry Reveal=new();
                public Brush Fill=Brushes.Transparent;
                public double Width, Height, TextHeight, TextWidth, SymbolWidth, Radius;
                public int ClipIndex=int.MinValue;
                public Match[] Tokens;
                public Message(string text,bool right,MotionMeaningResult meaning)
                {Text=text;Right=right;Meaning=meaning;Tokens=Regex.Matches(text,@"\S+").Cast<Match>().ToArray();}
                public void UpdateClips(int index)
                {
                    if(ClipIndex==index||TextLayout==null)return;
                    ClipIndex=index; Prefix=Word=null;
                    if(index<0||index>=Tokens.Length)return;
                    int start=Tokens[index].Index;
                    if(start>0)Prefix=TextLayout.BuildHighlightGeometry(Origin,0,start);
                    Word=TextLayout.BuildHighlightGeometry(Origin,start,Tokens[index].Length);
                    if(Prefix?.CanFreeze==true)Prefix.Freeze();
                    if(Word?.CanFreeze==true)Word.Freeze();
                }
            }
            public void Resize(double w,double h)
            {
                w=Math.Max(0,Safe(w,0));h=Math.Max(0,Safe(h,0));
                if(Width==w&&Height==h)return;
                Width=w;Height=h;Rebuild();
            }
            public void SetSettings(LyricsStyleSettings value)
            {settings=value;if(!settings.EnableAnimations)entrance=1;Rebuild();}
            private void Add(string text,bool animated)
            {
                string previous=messages.Count>0?messages[^1].Text:"";
                messages.Add(new Message(text,serial++%2==0,MotionLyricSemantics.Analyze(text,previous,next)));
                if(messages.Count>Capacity)messages.RemoveAt(0);
                animate=animated&&settings.EnableAnimations;entrance=animate?0:1;
                validTiming=false;active=-1;wordProgress=0;awaitingFrame=true;Rebuild();
            }
            public void SetLyrics(string current,string upcoming,bool animated)
            {
                if(string.IsNullOrWhiteSpace(current)){Clear();return;}
                bool nextChanged=next!=upcoming;
                next=upcoming??"";
                if(messages.Count==0||messages[^1].Text!=current)Add(current,animated);
                else if(nextChanged)Rebuild();
            }
            public void SetTiming(LyricTimingFrame frame)
            {
                if(!frame.HasLyrics||messages.Count==0||messages[^1].Text!=frame.CurrentLyric)return;
                if(!awaitingFrame&&lastIndex>=0&&(lastIndex!=frame.LineIndex||lastStart!=frame.StartTime))
                    Add(frame.CurrentLyric,settings.EnableAnimations);
                awaitingFrame=false;lastIndex=frame.LineIndex;lastStart=frame.StartTime;
                Message m=messages[^1];
                int old=active;double oldWord=wordProgress,oldEntrance=entrance;bool oldValid=validTiming;
                active=frame.ActiveWordIndex;
                validTiming=frame.Words.Count==m.Tokens.Length&&active>=0&&active<m.Tokens.Length&&
                    frame.Words[active].Text==m.Tokens[active].Value;
                if(!validTiming)active=-1;
                wordProgress=Unit(frame.WordProgress);
                double duration=(Kinetic ? .24:Romantic ? .68:Liquid ? .53:Minimal ? .30:Depth ? .50:.43)/Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
                entrance=animate?Unit((frame.Position-frame.StartTime).TotalSeconds/duration):1;
                m.UpdateClips(active);
                if(old!=active||oldWord!=wordProgress||oldEntrance!=entrance||oldValid!=validTiming)InvalidateVisual();
            }
            public void Clear()
            {messages.Clear();preview=null;next="";serial=0;lastIndex=-1;awaitingFrame=false;active=-1;validTiming=false;entrance=1;InvalidateVisual();}
            private void Rebuild()
            {
                preview=null;
                if(Width<40||Height<40){InvalidateVisual();return;}
                dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
                lane=Math.Min(Math.Max(120,Width*.53),Math.Min(850,Width-32));
                double bubbleMax=Math.Max(25,lane*.86-2*PadX);
                double size=Math.Clamp(Safe(settings.FontSize,48)*.78,8,Math.Max(8,Math.Min(88,Height*.10)));
                var weight=Kinetic?FontWeights.ExtraBold:Minimal||Romantic?FontWeights.Normal:FontWeights.SemiBold;
                AlbumArtworkPalette? artwork=AlbumArtworkPalette.ForSettings(settings);
                Color theme=artwork?.Primary ?? settings.AccentColor;
                if(Romantic&&artwork==null)theme=Mix(theme,Color.FromRgb(238,153,183),.45);
                foreach(Message m in messages)
                {
                    double localSize=size;
                    Brush textBrush=Solid(settings.TextColor), accentBrush=Solid(artwork?.LyricAccent ?? Mix(theme,settings.TextColor,.58));
                    var layout=Format(m.Text,localSize,bubbleMax,textBrush,weight);
                    double maxHeight=Math.Max(18,Height*.24);
                    for(int i=0;i<10&&layout.Height>maxHeight&&localSize>8;i++)
                    {localSize=Math.Max(8,localSize*.81);layout=Format(m.Text,localSize,bubbleMax,textBrush,weight);}
                    m.Symbol=null;m.SymbolWidth=0;
                    if(Romantic&&settings.EnableDecorations&&!string.IsNullOrEmpty(m.Meaning.Symbol))
                    {
                        m.Symbol=new FormattedText(m.Meaning.Symbol,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                            new Typeface("Segoe UI Emoji"),Math.Max(11,localSize*.72),accentBrush,dpi);
                        m.SymbolWidth=m.Symbol.Width+10;
                    }
                    double available=Math.Max(16,bubbleMax-m.SymbolWidth);
                    m.TextWidth=Math.Clamp(layout.WidthIncludingTrailingWhitespace+2,Math.Min(available,24),available);
                    m.TextLayout=Format(m.Text,localSize,m.TextWidth,textBrush,weight);
                    m.AccentLayout=Format(m.Text,localSize,m.TextWidth,accentBrush,weight);
                    if(m.TextLayout.Height>maxHeight)
                    {
                        m.TextLayout.MaxTextHeight=m.AccentLayout.MaxTextHeight=Math.Max(localSize*1.4,maxHeight);
                        m.TextLayout.Trimming=m.AccentLayout.Trimming=TextTrimming.CharacterEllipsis;
                    }
                    m.TextHeight=m.TextLayout.Height;
                    m.Width=m.TextWidth+2*PadX+m.SymbolWidth;
                    m.Height=Math.Max(m.TextHeight,m.Symbol?.Height??0)+2*PadY;
                    m.Radius=Math.Min(Minimal?9:Kinetic?12:Romantic?28:Liquid?24:19,m.Height*.46);
                    m.Shape=BubbleShape(m.Width,m.Height,m.Radius,m.Right,!Minimal);
                    Color bubbleTint=m.Right?theme:(artwork?.Secondary??Color.FromRgb(32,33,43));
                    Color baseColor=Mix(Color.FromRgb(19,20,34),bubbleTint,Minimal ? .19 : .36);
                    m.Fill=Minimal?Solid(baseColor):Gradient(Mix(baseColor,Colors.White,Liquid ? .22:Romantic ? .13:.08),Mix(baseColor,Colors.Black,.20),Liquid ? .76:.96);
                    m.ClipIndex=int.MinValue;m.UpdateClips(m==messages[^1]?active:-1);
                }
                if(settings.ShowNextLyric&&!string.IsNullOrWhiteSpace(next))
                    preview=Format(next,Math.Max(8,size*.54),lane,Solid(settings.TextColor),FontWeights.Normal);
                if(preview!=null){preview.MaxTextHeight=Math.Max(12,Height*.10);preview.Trimming=TextTrimming.CharacterEllipsis;}
                InvalidateVisual();
            }
            // A continuous rounded silhouette with a soft curved message tail.
            private static Geometry BubbleShape(double w,double h,double r,bool right,bool tail)
            {
                if(!tail)return Freeze(new RectangleGeometry(new Rect(0,0,w,h),r,r));
                var g=new StreamGeometry();
                using(var c=g.Open())
                {
                    c.BeginFigure(new Point(r,0),true,true);
                    c.LineTo(new Point(w-r,0),true,false);
                    c.QuadraticBezierTo(new Point(w,0),new Point(w,r),true,false);
                    c.LineTo(new Point(w,h-r),true,false);
                    if(right)
                    {
                        c.QuadraticBezierTo(new Point(w+1,h-6),new Point(w+9,h+1),true,false);
                        c.QuadraticBezierTo(new Point(w-5,h+1),new Point(w-r,h),true,false);
                    }
                    else c.QuadraticBezierTo(new Point(w,h),new Point(w-r,h),true,false);
                    c.LineTo(new Point(r,h),true,false);
                    if(!right)
                    {
                        c.QuadraticBezierTo(new Point(5,h+1),new Point(-9,h+1),true,false);
                        c.QuadraticBezierTo(new Point(-1,h-6),new Point(0,h-r),true,false);
                    }
                    else c.QuadraticBezierTo(new Point(0,h),new Point(0,h-r),true,false);
                    c.LineTo(new Point(0,r),true,false);
                    c.QuadraticBezierTo(new Point(0,0),new Point(r,0),true,false);
                }
                return Freeze(g);
            }
            private static double Ease(double x)=>1-Math.Pow(1-Unit(x),3);
            // Small critically damped-style overshoot; elapsed media time, not frame count.
            private static double Spring(double x)
            {x=Unit(x);return x>=1?1:1-Math.Exp(-7*x)*Math.Cos(8*x);}
            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                if(messages.Count==0||Width<40||Height<40||messages[^1].TextLayout==null)return;
                if(Math.Abs(VisualTreeHelper.GetDpi(this).PixelsPerDip-dpi)>.01)Rebuild();
                double intensity=settings.EnableAnimations?Math.Clamp(Safe(settings.AnimationIntensity,1),0,2):0;
                double p=intensity>0?entrance:1, settle=Ease(p), spring=Spring(p);
                Message current=messages[^1];
                double x=Math.Clamp(Unit(settings.PositionX)*Width-lane/2,16,Math.Max(16,Width-lane-16));
                double bottom=Math.Clamp(Unit(settings.PositionY)*Height+current.Height*.5,current.Height+12,
                    Math.Max(current.Height+12,Height-16-(preview?.Height??0)-(preview==null?0:16)));
                double y=bottom-current.Height;
                dc.PushOpacity(Unit(settings.Opacity));
                // Draw oldest first; their previous position was lower by one
                // incoming bubble. Slide the entire thread as one composition.
                tops[messages.Count-1]=y;
                for(int i=messages.Count-2;i>=0;i--)tops[i]=tops[i+1]-Gap-messages[i].Height;
                for(int i=0;i<messages.Count;i++)
                {
                    Message m=messages[i];int age=messages.Count-1-i;bool live=age==0;
                    double yy=tops[i]+(live?0:(current.Height+Gap)*(1-settle));
                    if(live)yy+=Math.Min(42,current.Height*.55)*(1-spring)*intensity;
                    double xx=m.Right?x+lane-m.Width:x;
                    if(live)xx+=(m.Right?1:-1)*(Kinetic?55:Minimal?5:Romantic?15:24)*(1-spring)*intensity;
                    double alpha=live?(.18+.82*settle):Math.Max(.14,.81-age*.15);
                    if(age==Capacity-1)alpha*=1-settle;
                    if(yy<12)alpha*=Unit((yy+m.Height-4)/Math.Max(1,m.Height));
                    if(yy+m.Height<0||alpha<=0)continue;
                    double scale=live?1-(Kinetic ? .13:.075)*(1-spring)*Math.Min(1.8,intensity):1;
                    double expansion=live&&Liquid?1-.18*(1-spring)*Math.Min(1.8,intensity):scale;
                    double rotation=Math.Clamp(Safe(settings.RotationIntensity,1),0,2);
                    var matrix=Matrix.Identity;
                    matrix.ScaleAt(expansion,scale,m.Right?m.Width:0,m.Height);
                    if(live&&Depth)matrix.Skew(12*(1-spring)*intensity*rotation,0);
                    if(live&&Kinetic)matrix.RotateAt(-2.2*(1-spring)*intensity*rotation,m.Width/2,m.Height/2);
                    matrix.Translate(xx,yy);
                    m.Movement.Matrix=matrix;
                    dc.PushOpacity(Unit(alpha));dc.PushTransform(m.Movement);
                    DrawMessage(dc,m,live,settle,intensity);
                    dc.Pop();dc.Pop();
                }
                if(preview!=null)
                {
                    dc.PushOpacity(.36*settle);
                    dc.DrawText(preview,new Point(x+(lane-preview.Width)/2,bottom+15));dc.Pop();
                }
                dc.Pop();
            }
            private void DrawMessage(DrawingContext dc,Message m,bool live,double settle,double intensity)
            {
                if(m.Shape==null||m.TextLayout==null)return;
                if(settings.EnableDecorations)
                {
                    if(!Minimal)
                    {
                        int layers=Depth?Math.Clamp((int)(5*AdaptiveQualityEngine.GlowMultiplier),1,5):1;
                        for(int layer=layers;layer>=1;layer--)
                        {
                            dc.PushTransform(new TranslateTransform(Depth?layer*.8:0,Depth?layer*1.25:4));
                            dc.DrawGeometry(Shadow,null,m.Shape);dc.Pop();
                        }
                    }
                    dc.DrawGeometry(m.Fill,Minimal?null:Outline,m.Shape);
                    if(Liquid)
                    {
                        dc.PushOpacity(live? .48:.25);
                        dc.DrawRoundedRectangle(null,Outline,new Rect(4,4,Math.Max(1,m.Width-8),Math.Max(1,m.Height-8)),
                            Math.Max(2,m.Radius-4),Math.Max(2,m.Radius-4));dc.Pop();
                    }
                    if(Liquid&&live&&settings.EnableGlow&&settings.GlowIntensity>0)
                    {
                        dc.PushOpacity(.30*AdaptiveQualityEngine.GlowMultiplier*Unit(settings.GlowIntensity/100));
                        dc.DrawGeometry(null,Outline,m.Shape);dc.Pop();
                    }
                }
                dc.PushTransform(new TranslateTransform(PadX,PadY));
                if(live&&validTiming&&m.AccentLayout!=null)
                {
                    // Quiet future words, completed words solid, active word
                    // revealed on its own actual shaped text geometry.
                    dc.PushOpacity(.36);dc.DrawText(m.TextLayout,Origin);dc.Pop();
                    if(m.Prefix!=null){dc.PushClip(m.Prefix);dc.DrawText(m.TextLayout,Origin);dc.Pop();}
                    if(m.Word!=null)
                    {
                        dc.PushClip(m.Word);dc.DrawText(m.AccentLayout,Origin);
                        Rect r=m.Word.Bounds;
                        if(!r.IsEmpty&&r.Width>0&&r.Height>0&&wordProgress>0)
                        {
                            double width=r.Width*wordProgress;
                            double left=Direction(m.Text)==FlowDirection.RightToLeft?r.Right-width:r.Left;
                            m.Reveal.Rect=new Rect(left,r.Top,width,r.Height);
                            dc.PushClip(m.Reveal);
                            dc.DrawText(m.TextLayout,Origin);dc.Pop();
                        }
                        dc.Pop();
                    }
                }
                else dc.DrawText(m.TextLayout,Origin);
                if(m.Symbol!=null&&settings.EnableDecorations)
                {
                    dc.PushOpacity(live?settle:1);dc.DrawText(m.Symbol,new Point(m.TextWidth+10,Math.Max(0,(m.TextHeight-m.Symbol.Height)*.5)));dc.Pop();
                }
                dc.Pop();
            }
        }
    }
}
