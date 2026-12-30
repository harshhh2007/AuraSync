using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AuraSync
{
    internal sealed class ColorWheelWindow : Window
    {
        const int N = 240;
        static BitmapSource? wheel;
        double hue, saturation, brightness;
        readonly Ellipse marker = new() { Width=14, Height=14, Stroke=Brushes.White, StrokeThickness=2, IsHitTestVisible=false };
        readonly Border preview = new() { Height=40, CornerRadius=new CornerRadius(10), BorderBrush=new SolidColorBrush(Color.FromArgb(105,255,255,255)), BorderThickness=new Thickness(1) };
        readonly TextBlock valueLabel = new() { HorizontalAlignment=HorizontalAlignment.Center, FontFamily=new FontFamily("Consolas"), Margin=new Thickness(0,0,0,12) };
        Color? lastPublished;
        readonly Action<Color> changed;
        static Color Hsv(double h,double s,double v)
        {
            double f=h/60, c=v*s, x=c*(1-Math.Abs(f%2-1)), m=v-c;
            var (r,g,b)=((int)f%6) switch {0=>(c,x,0d),1=>(x,c,0d),2=>(0d,c,x),3=>(0d,x,c),4=>(x,0d,c),_=>(c,0d,x)};
            return Color.FromRgb((byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
        }
        static BitmapSource Wheel()
        {
            if(wheel!=null) return wheel;
            var pixels=new byte[N*N*4];
            for(int y=0;y<N;y++) for(int x=0;x<N;x++) {
                double dx=(x+.5-N/2.0)/(N/2.0), dy=(y+.5-N/2.0)/(N/2.0), s=Math.Sqrt(dx*dx+dy*dy);
                if(s>1) continue;
                var c=Hsv((Math.Atan2(dy,dx)*180/Math.PI+360)%360,s,1); int i=(y*N+x)*4;
                pixels[i]=c.B; pixels[i+1]=c.G; pixels[i+2]=c.R; pixels[i+3]=255;
            }
            wheel=BitmapSource.Create(N,N,96,96,PixelFormats.Bgra32,null,pixels,N*4); wheel.Freeze(); return wheel;
        }
        public ColorWheelWindow(Window owner,Color initial,Action<Color> onChanged)
        {
            Owner=owner; Topmost=owner.Topmost; changed=onChanged; Title="Choose color"; Width=360; SizeToContent=SizeToContent.Height; ResizeMode=ResizeMode.NoResize; WindowStartupLocation=WindowStartupLocation.CenterOwner; ShowInTaskbar=false;
            Background=new SolidColorBrush(Color.FromRgb(22,29,44)); Foreground=Brushes.White;
            if(owner is MainWindow main) main.StylePhase23Dialog(this);
            double r=initial.R/255d,g=initial.G/255d,b=initial.B/255d; brightness=Math.Max(r,Math.Max(g,b)); double d=brightness-Math.Min(r,Math.Min(g,b)); saturation=brightness==0?0:d/brightness;
            hue=d==0?0:((brightness==r?(g-b)/d:brightness==g?2+(b-r)/d:4+(r-g)/d)*60+360)%360;
            var panel=new StackPanel { Margin=new Thickness(0) };
            var shell = new Border { Margin=new Thickness(18), Padding=new Thickness(20), CornerRadius=new CornerRadius(24), BorderThickness=new Thickness(1), Child=panel };
            if(TryFindResource("GlassCard") is Style card) shell.Style=card;
            Content=shell;
            panel.Children.Add(new TextBlock { Text="Color palette", FontSize=23, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,16) });
            var canvas=new Canvas { Width=N, Height=N, HorizontalAlignment=HorizontalAlignment.Center, Background=Brushes.Transparent, ClipToBounds=true };
            canvas.Children.Add(new Image { Source=Wheel(), Width=N,Height=N,IsHitTestVisible=false }); canvas.Children.Add(marker); panel.Children.Add(canvas);
            void Pick(Point p) { double dx=p.X-N/2d,dy=p.Y-N/2d; hue=(Math.Atan2(dy,dx)*180/Math.PI+360)%360; saturation=Math.Min(1,Math.Sqrt(dx*dx+dy*dy)/(N/2d)); if(brightness==0) brightness=1; slider.Value=brightness; Refresh(true); }
            // Slider is initialized before mouse handlers are attached.
            panel.Children.Add(new TextBlock { Text="Brightness", Margin=new Thickness(0,12,0,4) });
            slider=new Slider { Minimum=0,Maximum=1,Value=brightness,SmallChange=.01,LargeChange=.1 }; panel.Children.Add(slider);
            preview.Margin=new Thickness(0,12,0,8); panel.Children.Add(preview); panel.Children.Add(valueLabel);
            var close=new Button { Content="Done", Padding=new Thickness(12,7,12,7), IsDefault=true };
            if(TryFindResource("GlassPrimaryButton") is Style primary) close.Style=primary; close.Click+=(_,_)=>Close(); panel.Children.Add(close);
            canvas.MouseLeftButtonDown+=(_,e)=>{canvas.CaptureMouse(); Pick(e.GetPosition(canvas));};
            canvas.MouseMove+=(_,e)=>{if(canvas.IsMouseCaptured && e.LeftButton==MouseButtonState.Pressed) Pick(e.GetPosition(canvas));};
            canvas.MouseLeftButtonUp+=(_,_)=>canvas.ReleaseMouseCapture();
            slider.ValueChanged+=(_,_)=>{brightness=slider.Value; Refresh(true);}; Refresh(false);
        }
        readonly Slider slider;
        void Refresh(bool publish) { double a=hue*Math.PI/180; Canvas.SetLeft(marker,N/2d+Math.Cos(a)*saturation*N/2d-7); Canvas.SetTop(marker,N/2d+Math.Sin(a)*saturation*N/2d-7); var c=Hsv(hue,saturation,brightness); preview.Background=new SolidColorBrush(c); valueLabel.Text=$"#{c.R:X2}{c.G:X2}{c.B:X2}"; if(publish && lastPublished!=c) { lastPublished=c; changed(c); } }
    }
}
