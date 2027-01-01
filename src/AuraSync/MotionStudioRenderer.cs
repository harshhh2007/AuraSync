using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync;

// Same deterministic keyframe evaluator powers the editor preview and live lyrics.
internal sealed class MotionStudioRenderer : ILyricsRenderer
{
    private readonly Canvas canvas;
    private readonly StudioSurface surface;
    private bool disposed;
    public LyricsStyle Style=>LyricsStyle.MotionStudio;
    public MotionStudioRenderer(Canvas target)
    {
        canvas=target;surface=new StudioSurface{IsHitTestVisible=false,ClipToBounds=true};
        canvas.Children.Add(surface);canvas.SizeChanged+=Resize;Resize(null!,null!);
    }
    private void Resize(object sender,SizeChangedEventArgs e){if(!disposed){surface.Width=Math.Max(0,canvas.ActualWidth);surface.Height=Math.Max(0,canvas.ActualHeight);surface.InvalidateVisual();}}
    public void Render(string currentLyric,string nextLyric,bool animate=true){if(!disposed)surface.SetText(currentLyric);}
    public void UpdateSettings(LyricsStyleSettings settings){if(!disposed)surface.SetStyle(settings);}
    public void UpdateAudio(MusicAnalysisInfo music){}
    public void UpdateTiming(LyricTimingFrame frame)
    {
        if(disposed)return;
        if(!frame.HasLyrics){surface.SetText("");return;}
        surface.SetText(frame.CurrentLyric);
        surface.SetFrame(MotionStudioStore.Current,frame.LineProgress*100);
    }
    public void Clear(){if(!disposed)surface.SetText("");}
    public void Dispose(){if(disposed)return;disposed=true;canvas.SizeChanged-=Resize;canvas.Children.Remove(surface);}
}
internal sealed class StudioSurface : FrameworkElement
{
    private static readonly Brush BackdropInk=CreateBackdropInk();
    private static Brush CreateBackdropInk(){var b=new SolidColorBrush(Color.FromRgb(13,14,22));b.Freeze();return b;}
    private readonly RotateTransform bgRotation=new();
    private readonly MatrixTransform poseTransform=new();
    private MotionStudioPreset preset=MotionStudioStore.Default();
    private LyricsStyleSettings settings=new();
    private FormattedText? shape;
    private Geometry? glyph;
    private string text="",font="";
    private double progress,layoutWidth,layoutHeight,lastDpi,lastFontSize;
    private Color previousColor;
    private Brush ink=Brushes.White;
    private Pen? contrast;
    private Brush background1=Brushes.Transparent,background2=Brushes.Transparent;
    internal bool ShowBackdrop {get;set;}
    internal StudioSurface(){ClipToBounds=true;IsHitTestVisible=false;SetPalette(null);}
    internal void SetText(string value){value??="";if(text==value)return;text=value;shape=null;InvalidateVisual();}
    internal void SetStyle(LyricsStyleSettings value)
    {
        settings=value;
        if(font!=value.FontFamily||lastFontSize!=value.FontSize||previousColor!=value.TextColor){shape=null;glyph=null;}
        InvalidateVisual();
    }
    internal void SetPalette(AlbumArtworkPalette? palette)
    {
        background1=Blob(palette?.Primary??Color.FromRgb(124,75,218),.60);
        background2=Blob(palette?.Secondary??Color.FromRgb(236,67,141),.44);
        InvalidateVisual();
    }
    internal static Brush Blob(Color c,double alpha)
    {
        var b=new RadialGradientBrush{RadiusX=.5,RadiusY=.5};
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255*alpha),c.R,c.G,c.B),0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0,c.R,c.G,c.B),1));b.Freeze();return b;
    }
    internal void SetFrame(MotionStudioPreset value,double pct)
    {if(ReferenceEquals(preset,value)&&Math.Abs(progress-pct)<.001)return;preset=value;progress=pct;InvalidateVisual();}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double w=ActualWidth,h=ActualHeight;if(w<4||h<4)return;
        if(ShowBackdrop)
        {
            dc.DrawRectangle(BackdropInk,null,new Rect(0,0,w,h));
            StudioPose bg=MotionStudioStore.Evaluate(preset.Background,progress);
            dc.PushOpacity(WordStackMotion.Unit(bg.Opacity));
            bgRotation.Angle=bg.Rotation;bgRotation.CenterX=w*.5;bgRotation.CenterY=h*.5;dc.PushTransform(bgRotation);
            dc.DrawEllipse(background1,null,new Point(bg.X*w,bg.Y*h),Math.Max(1,w*.67*bg.Scale),Math.Max(1,h*.72*bg.Scale));
            dc.DrawEllipse(background2,null,new Point((1-bg.X)*w,(1-bg.Y)*h),Math.Max(1,w*.55*bg.Scale),Math.Max(1,h*.62*bg.Scale));
            dc.Pop();dc.Pop();
        }
        if(string.IsNullOrWhiteSpace(text))return;
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        string family=string.IsNullOrWhiteSpace(settings.FontFamily)?"Segoe UI":settings.FontFamily;
        double size=Math.Max(8,Math.Min(Math.Clamp(settings.FontSize,8,150),h*.23));
        if(shape==null||layoutWidth!=w||layoutHeight!=h||lastDpi!=dpi||font!=family||lastFontSize!=settings.FontSize||previousColor!=settings.TextColor)
        {
            font=family;lastFontSize=settings.FontSize;previousColor=settings.TextColor;layoutWidth=w;layoutHeight=h;lastDpi=dpi;
            var brush=new SolidColorBrush(settings.TextColor);brush.Freeze();ink=brush;
            contrast=new Pen(Brushes.Black,1.5);contrast.Freeze();
            shape=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(new FontFamily(family),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),size,ink,dpi)
            {MaxTextWidth=w*.82,TextAlignment=TextAlignment.Center};
            glyph=shape.BuildGeometry(new Point(0,0));if(glyph.CanFreeze)glyph.Freeze();
        }
        StudioPose p=settings.EnableAnimations&&settings.AnimationIntensity>0?MotionStudioStore.Evaluate(preset.Lyrics,progress):new(.5,.5,1,0,1);
        // Position sliders remain useful as an offset on the custom normalized path.
        double x=Math.Clamp(p.X+settings.PositionX-.5,0,1)*w,y=Math.Clamp(p.Y+settings.PositionY-.5,0,1)*h;
        Matrix m=Matrix.Identity;m.Translate(-shape.MaxTextWidth*.5,-shape.Height*.5);m.Scale(p.Scale,p.Scale);m.Rotate(p.Rotation);m.Translate(x,y);
        poseTransform.Matrix=m;dc.PushOpacity(WordStackMotion.Unit(p.Opacity*settings.Opacity));dc.PushTransform(poseTransform);
        if(settings.EnableGlow&&settings.GlowIntensity>0&&glyph!=null)
        {dc.PushOpacity(WordStackMotion.Unit(settings.GlowIntensity/100)*.32*AdaptiveQualityEngine.GlowMultiplier);dc.DrawGeometry(null,contrast,glyph);dc.Pop();}
        dc.DrawText(shape,new Point(0,0));dc.Pop();dc.Pop();
    }
}
