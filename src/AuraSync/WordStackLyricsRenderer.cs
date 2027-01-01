using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync;

// Original word-stack choreography: upcoming words approach from above;
// the focused word settles in place, then drops forward in a bounded trail.
internal sealed class WordStackLyricsRenderer : ILyricsRenderer
{
    private readonly Canvas canvas;
    private readonly WordStackSurface surface;
    private bool disposed;
    public LyricsStyle Style => LyricsStyle.WordStack;
    public WordStackLyricsRenderer(Canvas canvas)
    {
        this.canvas = canvas;
        surface = new WordStackSurface { IsHitTestVisible = false, ClipToBounds = true };
        canvas.Children.Add(surface);
        canvas.SizeChanged += Resize;
        Resize(null!, null!);
    }
    private void Resize(object sender,SizeChangedEventArgs e)
    {
        if(!disposed) surface.Resize(canvas.ActualWidth,canvas.ActualHeight);
    }
    public void Render(string currentLyric,string nextLyric,bool animate=true)
    {
        // The sync engine owns word identity, including repeated lines and seeks.
        if(!disposed && string.IsNullOrWhiteSpace(currentLyric)) surface.Clear();
    }
    public void UpdateSettings(LyricsStyleSettings settings) { if(!disposed)surface.Settings(settings); }
    public void UpdateAudio(MusicAnalysisInfo music) { } // Do not let arbitrary audio peaks move word timing.
    public void UpdateTiming(LyricTimingFrame frame) { if(!disposed)surface.Timing(frame); }
    public void Clear() { if(!disposed)surface.Clear(); }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true; canvas.SizeChanged-=Resize;
        canvas.Children.Remove(surface);surface.Clear();
    }

    private sealed class WordStackSurface : FrameworkElement
    {
        private static readonly Point Origin = new(0,0);
        private readonly Dictionary<string,WordVisual> cache = new(StringComparer.Ordinal);
        private readonly MatrixTransform[] transforms = new MatrixTransform[9];
        private LyricsStyleSettings settings = new();
        private LyricTimingFrame? frame;
        private WordVisual? current,upcoming,far,outgoing;
        private string outgoingText="",lastNext="";
        private int line=-1,index=-1,count;
        private double width,height,dpi=1,baseSize=48,phase=1;
        private bool transition,dirty=true;
        private int transformIndex;
        private string font="";
        private double fontSize;
        private Color inkColor;
        private bool decorations;
        private SolidColorBrush ink = Brushes.White;
        private Pen? outline,halo;

        internal WordStackSurface()
        {
            for(int i=0;i<transforms.Length;i++)transforms[i]=new MatrixTransform();
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        }
        private static double Safe(double x,double fallback)=>double.IsFinite(x)?x:fallback;
        private static SolidColorBrush Brush(Color c,double opacity=1)
        {
            var b=new SolidColorBrush(c){Opacity=WordStackMotion.Unit(opacity)};b.Freeze();return b;
        }
        private static Pen Pen(Color c,double alpha,double weight)
        {
            var p=new Pen(Brush(c,alpha),weight){LineJoin=PenLineJoin.Round};p.Freeze();return p;
        }
        private static string Symbol(string word)
        {
            string token=word.Trim(' ','.',',','!','?',':',';','\'','"','(',')','…','।').ToLowerInvariant();
            // Small monochrome symbols for direct meaning, not random decorations.
            return token switch
            {
                "cry" or "tears" or "tear" or "crying" or "rain" or "बारिश" or "आँसू" or "aansu" => "drop",
                "love" or "heart" or "प्यार" or "दिल" or "ishq" => "heart",
                "star" or "stars" or "तारे" => "star",
                "fire" or "flame" or "आग" => "spark",
                "moon" or "चाँद" => "moon",
                _ => ""
            };
        }
        private static Geometry MakeSymbol(string symbol)
        {
            // Original monochrome vector icons in a 24 x 24 coordinate space.
            string path=symbol switch
            {
                "drop"=>"M12,1 C9,7 3,13 3,17 C3,23 21,25 21,17 C21,13 15,7 12,1 Z",
                "heart"=>"M12,22 C6,17 1,13 1,7 C1,1 9,0 12,6 C15,0 23,1 23,7 C23,13 18,17 12,22 Z",
                "star"=>"M12,0 L15,9 24,12 15,15 12,24 9,15 0,12 9,9 Z",
                "spark"=>"M13,0 L4,14 11,14 9,24 21,9 14,9 Z",
                "moon"=>"M16,1 A11,11 0 1 0 23,18 A10,10 0 0 1 16,1 Z",
                _=>""
            };
            if(path.Length==0)return Geometry.Empty;
            var g=Geometry.Parse(path);if(g.CanFreeze)g.Freeze();return g;
        }
        private sealed class WordVisual
        {
            internal readonly string Raw;
            internal readonly FormattedText Text;
            internal readonly Geometry Ink,SymbolInk;
            internal readonly double Width,Height,IconSize,IconGap;
            internal WordVisual(string raw,FormattedText text,Geometry ink,Geometry symbol,double size)
            {
                Raw=raw;Text=text;Ink=ink;SymbolInk=symbol;
                IconSize=symbol==Geometry.Empty?0:size*.36;IconGap=IconSize>0?size*.13:0;
                Width=Math.Max(1,text.WidthIncludingTrailingWhitespace)+IconSize+IconGap;
                Height=Math.Max(1,text.Height);
            }
        }
        private void ResetCache()
        {
            cache.Clear();dirty=true;
            current=upcoming=far=outgoing=null;
        }
        internal void Resize(double w,double h)
        {
            w=Math.Max(0,Safe(w,0));h=Math.Max(0,Safe(h,0));
            double d=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if(w==width&&h==height&&Math.Abs(d-dpi)<.01)return;
            width=w;height=h;dpi=d;Width=w;Height=h;ResetCache();Rebuild();InvalidateVisual();
        }
        internal void Settings(LyricsStyleSettings value)
        {
            settings=value;
            string f=string.IsNullOrWhiteSpace(value.FontFamily)?"Segoe UI":value.FontFamily;
            double fs=Math.Clamp(Safe(value.FontSize,48),8,150);
            if(font!=f||fontSize!=fs||inkColor!=value.TextColor||decorations!=value.EnableDecorations||outline==null)
            {
                font=f;fontSize=fs;inkColor=value.TextColor;decorations=value.EnableDecorations;
                ink=Brush(inkColor);
                outline=Pen(Colors.Black,.68,1.5);
                halo=Pen(inkColor,.35,2.5);
                ResetCache();Rebuild();
            }
            if(!settings.EnableAnimations){phase=1;transition=false;outgoing=null;outgoingText="";}
            InvalidateVisual();
        }
        private WordVisual? Get(string raw)
        {
            if(string.IsNullOrWhiteSpace(raw)||width<8||height<8)return null;
            if(cache.TryGetValue(raw,out var v))return v;
            if(cache.Count>=96)cache.Clear();
            var family=new FontFamily(string.IsNullOrWhiteSpace(font)?"Segoe UI":font);
            var face=new Typeface(family,FontStyles.Normal,FontWeights.ExtraBold,FontStretches.Normal);
            double size=baseSize;
            var symbol=decorations?MakeSymbol(Symbol(raw)):Geometry.Empty;
            FormattedText F(double s)=>new(raw,CultureInfo.CurrentUICulture,Direction(raw),face,s,ink,dpi);
            var ft=F(size);
            double fullWidth=ft.WidthIncludingTrailingWhitespace+(symbol==Geometry.Empty?0:size*.49);
            double limit=Math.Max(1,width*.77);
            if(fullWidth>limit){size=Math.Max(1,size*limit/fullWidth);ft=F(size);}
            // Cached outline/shape used for cheap directional afterimages.
            var geometry=ft.BuildGeometry(Origin);if(geometry.CanFreeze)geometry.Freeze();
            v=new WordVisual(raw,ft,geometry,symbol,size);cache[raw]=v;return v;
        }
        private static FlowDirection Direction(string word)
        {
            foreach(char c in word)
                if(char.IsLetter(c))return c>='\u0590'&&c<='\u08ff'?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            return FlowDirection.LeftToRight;
        }
        private void Rebuild()
        {
            if(frame==null||width<8||height<8)return;
            baseSize=Math.Max(8,Math.Min(Math.Clamp(fontSize*2.15,16,190),height*.19));
            int i=frame.ActiveWordIndex;
            if(i<0||i>=frame.Words.Count)return;
            current=Get(frame.Words[i].Text);
            string[] nextLine=frame.NextLyric.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            string Ahead(int offset)
            {
                int n=i+offset;
                return n<frame.Words.Count?frame.Words[n].Text:
                    n-frame.Words.Count<nextLine.Length?nextLine[n-frame.Words.Count]:"";
            }
            upcoming=Get(Ahead(1));far=Get(Ahead(2));outgoing=Get(outgoingText);
            lastNext=frame.NextLyric;dirty=false;
        }
        internal void Timing(LyricTimingFrame value)
        {
            if(!value.HasLyrics||value.ActiveWordIndex<0||value.ActiveWordIndex>=value.Words.Count)
            {Clear();return;}
            int newIndex=value.ActiveWordIndex;
            bool changed=line!=value.LineIndex||index!=newIndex||
                frame?.StartTime!=value.StartTime;
            bool showTransition=settings.EnableAnimations&&settings.AnimationIntensity>0;
            if(changed)
            {
                bool sequential=WordStackMotion.Sequential(line,index,count,value.LineIndex,newIndex)
                    && frame!=null && value.Position>=frame.Position &&
                    (value.Position-frame.Position).TotalSeconds<.5;
                transition=showTransition&&sequential;
                outgoingText=transition?current?.Raw??"":"";
                line=value.LineIndex;index=newIndex;count=value.Words.Count;
            }
            frame=value;
            bool relayout=changed||dirty||lastNext!=value.NextLyric;
            if(relayout)Rebuild();
            TimedLyricWord word=value.Words[index];
            double nextPhase=transition&&showTransition?WordStackMotion.Phase(
                (value.Position-word.StartTime).TotalSeconds,(word.EndTime-word.StartTime).TotalSeconds,settings.AnimationSpeed):1;
            bool phaseChanged=Math.Abs(phase-nextPhase)>.0001;
            phase=nextPhase;
            if(phase>=1){outgoing=null;outgoingText="";transition=false;}
            if(relayout||phaseChanged||dirty)InvalidateVisual();
        }
        internal void Clear()
        {
            frame=null;current=upcoming=far=outgoing=null;line=index=-1;count=0;
            phase=1;transition=false;outgoingText=lastNext="";InvalidateVisual();
        }
        private void Draw(DrawingContext dc,WordVisual? word,double x,double y,double scale,double stretch,
            double shear,double opacity,bool trail=false)
        {
            if(word==null||opacity<=.002||scale<=0||transformIndex>=transforms.Length)return;
            Matrix m=Matrix.Identity;
            m.Translate(-word.Width*.5,-word.Height*.5);
            m.Scale(scale,scale*stretch);
            if(shear!=0)m.Skew(shear,0);
            m.Translate(x,y);
            MatrixTransform matrix=transforms[transformIndex++];matrix.Matrix=m;
            dc.PushOpacity(WordStackMotion.Unit(opacity));dc.PushTransform(matrix);
            if(trail)
            {
                if(!word.Ink.Bounds.IsEmpty)dc.DrawGeometry(ink,null,word.Ink);
                else dc.DrawText(word.Text,Origin);
            }
            else
            {
                if(settings.EnableGlow&&settings.GlowIntensity>0)
                {
                    dc.PushOpacity(WordStackMotion.Unit(settings.GlowIntensity/100)*AdaptiveQualityEngine.GlowMultiplier);
                    dc.DrawGeometry(null,halo,word.Ink);dc.Pop();
                }
                dc.DrawGeometry(null,outline,word.Ink);
                dc.DrawText(word.Text,Origin);
            }
            if(word.IconSize>0)
            {
                double factor=word.IconSize/24;
                // Icon is transformed with the same word, never detached from it.
                dc.PushTransform(new MatrixTransform(factor,0,0,factor,word.Text.WidthIncludingTrailingWhitespace+word.IconGap,(word.Height-word.IconSize)*.5));
                dc.DrawGeometry(ink,null,word.SymbolInk);dc.Pop();
            }
            dc.Pop();dc.Pop();
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if(current==null||width<8||height<8)return;
            transformIndex=0;
            double strength=settings.EnableAnimations?WordStackMotion.Unit(settings.AnimationIntensity):0;
            double e=WordStackMotion.Ease(phase), pulse=WordStackMotion.Trail(phase)*strength;
            double gap=Math.Min(baseSize*.94,height*.135);
            double x=Math.Clamp(WordStackMotion.Unit(settings.PositionX)*width,width*.12,width*.88);
            double y=Math.Clamp(WordStackMotion.Unit(settings.PositionY)*height,height*.33,height*.77);
            dc.PushOpacity(WordStackMotion.Unit(settings.Opacity));
            if(settings.ShowNextLyric)
            {
                Draw(dc,far,x,y-gap*(2.1+.72*(1-e)),.33,1,0,.32*e);
                Draw(dc,upcoming,x,y-gap*(1+.95*(1-e)),WordStackMotion.Mix(.33,.51,e),1,0,WordStackMotion.Mix(.32,.68,e));
            }
            if(outgoing!=null&&phase<1&&strength>0)
            {
                double drop=gap*(1.48*e)*strength;
                double scale=1+.53*e*strength;
                double alpha=(1-e)*(1-.25*e);
                int copies=AdaptiveQualityEngine.GlowMultiplier>.8?3:AdaptiveQualityEngine.GlowMultiplier>.5?2:1;
                for(int i=copies;i>=1;i--)
                    Draw(dc,outgoing,x,y+drop-gap*.16*i*pulse,scale,1+.68*pulse,5*pulse,alpha*.10*pulse,true);
                Draw(dc,outgoing,x,y+drop,scale,1+.80*pulse,5*pulse,alpha);
            }
            bool fromPreview=settings.ShowNextLyric&&transition;
            double startScale=fromPreview ? .51 : .88;
            double mainScale=WordStackMotion.Mix(startScale,1,e)+.035*pulse;
            double rise=fromPreview?gap*(1-e)*strength:gap*.12*(1-e)*strength;
            Draw(dc,current,x,y-rise,mainScale,1+.055*pulse,-2*pulse,WordStackMotion.Mix(.68,1,e));
            dc.Pop();
        }
    }
}
