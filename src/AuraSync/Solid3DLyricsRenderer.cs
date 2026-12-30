using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace AuraSync
{
    // True perspective-rendered glyph solids. There is a single existing FPS
    // clock; per-frame work updates transforms and lights, not mesh vertices.
    internal sealed class Solid3DLyricsRenderer : ILyricsRenderer
    {
        private readonly Canvas canvas;
        private readonly Canvas host=new(){IsHitTestVisible=false,ClipToBounds=true};
        private readonly Viewport3D viewport=new(){IsHitTestVisible=false,ClipToBounds=true};
        private readonly TextBlock upcoming=new(){TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,IsHitTestVisible=false};
        private readonly PerspectiveCamera camera=new(){Position=new Point3D(0,0,8),LookDirection=new Vector3D(0,0,-1),
            UpDirection=new Vector3D(0,1,0),FieldOfView=42,NearPlaneDistance=.05,FarPlaneDistance=1000};
        private readonly Model3DGroup stage=new(),solid=new(),lights=new();
        private readonly AxisAngleRotation3D yaw=new(new Vector3D(0,1,0),0),pitch=new(new Vector3D(1,0,0),0),roll=new(new Vector3D(0,0,1),0);
        private readonly TranslateTransform3D push=new();
        private readonly ScaleTransform3D scale=new(1,1,1);
        private readonly DirectionalLight key=new(Colors.White,new Vector3D(-.4,-.5,-1));
        private readonly DirectionalLight rim=new(Color.FromRgb(160,175,205),new Vector3D(.8,.3,-.7));
        private GeometryModel3D? capModel,wallModel;
        private GlyphSolidMesh.Result? mesh;
        private Phase22LyricsRenderer? fallback;
        private LyricsStyleSettings settings=new();
        private MusicAnalysisInfo? audio;
        private LyricTimingFrame? timing;
        private string current="",next="";
        private bool animate,disposed;
        private double energy,targetEnergy,previousPosition=double.NaN;
        private double lastWidth,lastHeight,dpi;
        private string meshFont="";
        private double meshFontSize;
        private const double Unit=48;
        public LyricsStyle Style=>LyricsStyle.Solid3D;
        public Solid3DLyricsRenderer(Canvas canvas)
        {
            this.canvas=canvas;
            var transforms=new Transform3DGroup();
            transforms.Children.Add(scale);transforms.Children.Add(new RotateTransform3D(pitch));
            transforms.Children.Add(new RotateTransform3D(yaw));transforms.Children.Add(new RotateTransform3D(roll));
            transforms.Children.Add(push);solid.Transform=transforms;
            lights.Children.Add(new AmbientLight(Color.FromRgb(125,125,125)));
            lights.Children.Add(key);lights.Children.Add(rim);
            stage.Children.Add(lights);stage.Children.Add(solid);
            viewport.Camera=camera;viewport.Children.Add(new ModelVisual3D{Content=stage});
            host.Children.Add(viewport);host.Children.Add(upcoming);canvas.Children.Add(host);
            canvas.SizeChanged+=SizeChanged;Resize();
        }
        private static double Safe(double v,double fallback)=>double.IsFinite(v)?v:fallback;
        private static double U(double v)=>Math.Clamp(Safe(v,0),0,1);
        private static double Ease(double v)=>1-Math.Pow(1-U(v),3);
        private void SizeChanged(object sender,SizeChangedEventArgs args)=>Resize();
        private void Resize()
        {
            if(disposed)return;
            double w=Math.Max(0,canvas.ActualWidth),h=Math.Max(0,canvas.ActualHeight);
            host.Width=w;host.Height=h;
            double newDpi=VisualTreeHelper.GetDpi(canvas).PixelsPerDip;
            if(w==lastWidth&&h==lastHeight&&Math.Abs(newDpi-dpi)<.01)return;
            lastWidth=w;lastHeight=h;dpi=newDpi;Rebuild();
        }
        private static FlowDirection Direction(string value)
        {
            foreach(char c in value)
                if(char.IsLetter(c))return c>='\u0590'&&c<='\u08ff'?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            return FlowDirection.LeftToRight;
        }
        private FormattedText Format(double size,double width)
        {
            string family=string.IsNullOrWhiteSpace(settings.FontFamily)?"Segoe UI":settings.FontFamily;
            return new FormattedText(current,CultureInfo.CurrentUICulture,Direction(current),
                new Typeface(new FontFamily(family),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
                size,Brushes.White,Math.Max(1,dpi))
                {TextAlignment=TextAlignment.Center,MaxTextWidth=Math.Max(1,width),Trimming=TextTrimming.None};
        }
        private Material Surface(Color color,double shine)
        {
            var group=new MaterialGroup();
            group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
            group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb((byte)(settings.EnableGlow?Math.Clamp(settings.GlowIntensity+45,45,145):35),240,245,255)),shine));
            group.Freeze();return group;
        }
        private void ApplyMaterials()
        {
            if(capModel==null||wallModel==null)return;
            AlbumArtworkPalette? palette=AlbumArtworkPalette.ForSettings(settings);
            Color face=palette?.LyricText??settings.TextColor;
            Color side=AlbumArtworkPalette.Mix(palette?.Primary??settings.AccentColor,Colors.Black,.25);
            capModel.Material=capModel.BackMaterial=Surface(face,65);
            wallModel.Material=wallModel.BackMaterial=Surface(side,32);
            rim.Color=palette?.Secondary??settings.AccentColor;
        }
        private void Rebuild()
        {
            if(disposed)return;
            solid.Children.Clear();mesh=null;capModel=wallModel=null;
            if(string.IsNullOrWhiteSpace(current)||lastWidth<48||lastHeight<48)
            {host.Visibility=Visibility.Collapsed;return;}
            try
            {
                // Complex/color emoji outlines and exceptionally long lines may
                // exceed the finite mesh budget. They use readable 2D fallback.
                if(current.Length>150||current.Any(char.IsSurrogate)) {UseFallback();return;}
                double size=Math.Clamp(Safe(settings.FontSize,48),8,Math.Max(8,Math.Min(150,lastHeight*.16)));
                double width=Math.Max(12,lastWidth*.67);
                var text=Format(size,width);
                double maxHeight=lastHeight*.28;
                for(int i=0;i<8&&text.Height>maxHeight&&size>8;i++)
                {size=Math.Max(8,size*.8);text=Format(size,width);}
                if(text.Height>maxHeight){UseFallback();return;}
                Geometry ink=text.BuildGeometry(new Point(0,0));
                mesh=GlyphSolidMesh.Build(ink,Unit,size/Unit*.19);
                if(mesh==null){UseFallback();return;}
                fallback?.Dispose();fallback=null;
                meshFont=settings.FontFamily;meshFontSize=settings.FontSize;
                capModel=new GeometryModel3D{Geometry=mesh.Caps};
                wallModel=new GeometryModel3D{Geometry=mesh.Walls};
                solid.Children.Add(capModel);solid.Children.Add(wallModel);ApplyMaterials();
                host.Visibility=Visibility.Visible;
                Layout();
                Animate(timing);
            }
            catch(ArgumentException){UseFallback();}
            catch(InvalidOperationException){UseFallback();}
            catch(OverflowException){UseFallback();}
        }
        private void Layout()
        {
            if(mesh==null)return;
            double w=Math.Min(lastWidth-12,Math.Max(76,mesh.Bounds.Width*1.55+70));
            double h=Math.Min(lastHeight*.72,Math.Max(76,mesh.Bounds.Height*2.6+76));
            viewport.Width=w;viewport.Height=h;
            double z=w/(2*Math.Tan(camera.FieldOfView*Math.PI/360)*Unit);
            camera.Position=new Point3D(0,0,Math.Max(1.5,z));camera.FarPlaneDistance=Math.Max(100,z+40);
            upcoming.Text=settings.ShowNextLyric?next:"";
            upcoming.Foreground=new SolidColorBrush(settings.TextColor);
            upcoming.FontFamily=new FontFamily(string.IsNullOrWhiteSpace(settings.FontFamily)?"Segoe UI":settings.FontFamily);
            upcoming.FontSize=Math.Max(8,Safe(settings.FontSize,48)*.43);
            upcoming.Width=Math.Min(lastWidth-12,Math.Max(w,Math.Min(lastWidth*.75,600)));
            upcoming.MaxHeight=Math.Max(12,lastHeight*.15);
            upcoming.Opacity=.48;
            upcoming.Measure(new Size(upcoming.Width,upcoming.MaxHeight));
            double nextHeight=string.IsNullOrWhiteSpace(upcoming.Text)?0:upcoming.DesiredSize.Height+5;
            double x=Math.Clamp(U(settings.PositionX)*lastWidth-w/2,6,Math.Max(6,lastWidth-w-6));
            double y=Math.Clamp(U(settings.PositionY)*lastHeight-h/2,6,Math.Max(6,lastHeight-h-nextHeight-6));
            Canvas.SetLeft(viewport,x);Canvas.SetTop(viewport,y);
            // Preview follows actual glyph position rather than the viewport's full padding.
            double previewY=Math.Min(lastHeight-nextHeight-3,y+h*.5+mesh.Bounds.Height*.65+18);
            Canvas.SetLeft(upcoming,Math.Clamp(x+(w-upcoming.Width)*.5,6,Math.Max(6,lastWidth-upcoming.Width-6)));
            Canvas.SetTop(upcoming,Math.Max(0,previewY));
            host.Opacity=U(settings.Opacity);
        }
        private void UseFallback()
        {
            host.Visibility=Visibility.Collapsed;
            if(fallback==null)fallback=new Phase22LyricsRenderer(canvas,LyricsStyle.Cinematic);
            fallback.UpdateSettings(settings);
            if(audio!=null)fallback.UpdateAudio(audio);
            fallback.Render(current,next,animate);
            if(timing!=null)fallback.UpdateTiming(timing);
        }
        public void Render(string currentLyric,string nextLyric,bool animated=true)
        {
            if(disposed)return;
            currentLyric??="";nextLyric??="";
            if(string.IsNullOrWhiteSpace(currentLyric)){Clear();return;}
            bool changed=current!=currentLyric;
            current=currentLyric;next=nextLyric;animate=animated&&settings.EnableAnimations;
            if(changed){timing=null;previousPosition=double.NaN;Rebuild();}
            else if(fallback!=null)fallback.Render(current,next,animate);
            else Layout();
        }
        public void UpdateSettings(LyricsStyleSettings value)
        {
            if(disposed)return;
            settings=value;
            if(mesh!=null&&meshFont==settings.FontFamily&&meshFontSize==settings.FontSize)
            {ApplyMaterials();Layout();Animate(timing);}
            else Rebuild();
        }
        public void UpdateAudio(MusicAnalysisInfo music)
        {
            if(disposed)return;
            audio=music;targetEnergy=music.IsPlaying?U(music.Bass):0;fallback?.UpdateAudio(music);
        }
        public void UpdateTiming(LyricTimingFrame frame)
        {
            if(disposed||!frame.HasLyrics||frame.CurrentLyric!=current)return;
            timing=frame;
            if(fallback!=null){fallback.UpdateTiming(frame);return;}
            Animate(frame);
        }
        private void Animate(LyricTimingFrame? frame)
        {
            if(mesh==null)return;
            double t=frame?.Position.TotalSeconds??0;
            double dt=double.IsNaN(previousPosition) ? .033:Math.Clamp(t-previousPosition,0,.1);
            previousPosition=t;energy+=(targetEnergy-energy)*(1-Math.Exp(-dt/.14));
            double strength=settings.EnableAnimations?Math.Clamp(Safe(settings.AnimationIntensity,1),0,2):0;
            double speed=Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
            double rot=Math.Clamp(Safe(settings.RotationIntensity,1),0,2);
            double p=frame==null?(animate?0:1):animate?Ease((frame.Position-frame.StartTime).TotalSeconds*speed/.72):1;
            double motion=t*speed;
            int direction=frame!=null&&frame.LineIndex%2!=0?-1:1;
            double word=frame==null?0:Math.Sin(Math.PI*U(frame.WordProgress));
            yaw.Angle=Math.Clamp(direction*(24*(1-p)+12*Math.Sin(motion*.95))*strength*rot,-45,45);
            pitch.Angle=Math.Clamp((-15*(1-p)+5*Math.Sin(motion*.72))*strength*rot,-25,25);
            roll.Angle=Math.Clamp(direction*2.4*(1-p)*strength*rot,-8,8);
            double s=1-.10*(1-p)*Math.Min(1.5,strength)+.023*energy*strength;
            scale.ScaleX=scale.ScaleY=scale.ScaleZ=s;
            push.OffsetZ=(-.55*(1-p)+.07*word)*strength;
            push.OffsetY=-.20*(1-p)*strength;
            push.OffsetX=0;
            key.Direction=new Vector3D(-.5+.24*Math.Sin(motion)*strength,-.45,-1);
            host.Opacity=U(settings.Opacity)*(strength>0 ? .35+.65*p:1);
        }
        public void Clear()
        {
            current=next="";timing=null;mesh=null;capModel=wallModel=null;
            solid.Children.Clear();host.Visibility=Visibility.Collapsed;upcoming.Text="";
            fallback?.Dispose();fallback=null;energy=targetEnergy=0;previousPosition=double.NaN;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;canvas.SizeChanged-=SizeChanged;Clear();canvas.Children.Remove(host);
        }
    }
}
