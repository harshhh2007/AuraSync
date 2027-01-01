using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace AuraSync;

// Lightweight palette-driven scenes; one render pass, no full-screen blur effects,
// no image downloads and no animation timers. The existing FPS loop calls Advance.
internal sealed class CinematicBackdropMotion
{
    private readonly Point[] stars=new Point[72],grain=new Point[96];
    private readonly MatrixTransform[] ribbonTransforms={new(),new(),new()};
    private readonly StreamGeometry[] ribbons=new StreamGeometry[3];
    private Brush aura1=Brushes.Transparent,aura2=Brushes.Transparent,aura3=Brushes.Transparent;
    private Brush studioAura1=Brushes.Transparent,studioAura2=Brushes.Transparent;
    private readonly RotateTransform studioRotation=new();
    private Brush glowInk=Brushes.White,grainInk=Brushes.White;
    private Pen? chrome,chromeEdge,connection;
    private double w,h,time,lastEnergy,bass,motion;
    private long lastTick;
    private bool moving;
    private static double U(double value)=>WordStackMotion.Unit(value);
    internal double FloatOffset(double height)=>Math.Sin(time*.90)*Math.Min(14,height*.018)*motion;
    internal CinematicBackdropMotion()
    {
        var random=new Random(19337);
        for(int i=0;i<stars.Length;i++)stars[i]=new Point(random.NextDouble(),random.NextDouble());
        for(int i=0;i<grain.Length;i++)grain[i]=new Point(random.NextDouble(),random.NextDouble());
        SetPalette(null);
    }
    internal void SetPalette(AlbumArtworkPalette? palette)
    {
        var a=palette?.Primary??Color.FromRgb(66,76,102);
        var b=palette?.Secondary??Color.FromRgb(100,111,132);
        var c=palette?.Tertiary??Color.FromRgb(151,158,181);
        studioAura1=StudioSurface.Blob(palette?.Primary??Color.FromRgb(124,75,218),.60);
        studioAura2=StudioSurface.Blob(palette?.Secondary??Color.FromRgb(236,67,141),.44);
        aura1=Radial(a,.66);aura2=Radial(b,.53);aura3=Radial(c,.38);
        glowInk=Solid(AlbumArtworkPalette.Mix(c,Colors.White,.22),.9);grainInk=Solid(Colors.White,.22);
        var metallic=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.9,1)};
        metallic.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(a,Colors.Black,.64),0));
        metallic.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(b,Colors.White,.46),.28));
        metallic.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(c,Colors.Black,.67),.52));
        metallic.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(a,Colors.White,.30),.74));
        metallic.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(a,Colors.Black,.77),1));
        metallic.Freeze();chrome=new Pen(metallic,.057){LineJoin=PenLineJoin.Round};chrome.Freeze();
        chromeEdge=new Pen(Solid(AlbumArtworkPalette.Mix(c,Colors.White,.4),.42),.0024){LineJoin=PenLineJoin.Round};chromeEdge.Freeze();
        connection=new Pen(Solid(c,.20),.9);connection.Freeze();
    }
    private static SolidColorBrush Solid(Color c,double opacity)
    {var b=new SolidColorBrush(c){Opacity=U(opacity)};b.Freeze();return b;}
    private static RadialGradientBrush Radial(Color c,double opacity)
    {
        var result=new RadialGradientBrush{Center=new Point(.5,.5),GradientOrigin=new Point(.5,.5),RadiusX=.5,RadiusY=.5};
        result.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255*U(opacity)),c.R,c.G,c.B),0));
        result.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255*U(opacity*.35)),c.R,c.G,c.B),.48));
        result.GradientStops.Add(new GradientStop(Color.FromArgb(0,c.R,c.G,c.B),1));result.Freeze();return result;
    }
    internal void Suspend(){lastTick=0;moving=false;}
    internal bool Advance(bool animate,double strength,double speed,MusicAnalysisInfo audio)
    {
        if(!animate||strength<=0)
        {
            bool refresh=moving||motion!=0;motion=0;moving=false;lastTick=0;
            return refresh;
        }
        long now=Stopwatch.GetTimestamp();
        // Fullscreen visuals are capped at 60 or the user-selected FPS if lower.
        double interval=1d/Math.Clamp(AdaptiveQualityEngine.TargetFps,30,60);
        double dt=lastTick==0?interval:(now-lastTick)/(double)Stopwatch.Frequency;
        if(dt<interval*.95)return false;
        lastTick=now;moving=true;dt=Math.Min(.08,dt);
        motion=U(strength);time+=dt*Math.Clamp(double.IsFinite(speed)?speed:1,.15,3);
        double ease=1-Math.Exp(-dt/.24);
        lastEnergy+=(U(audio.Energy)-lastEnergy)*ease;bass+=(U(audio.Bass)-bass)*ease;
        return true;
    }
    private void Resize(double width,double height)
    {
        if(w==width&&h==height)return;
        w=width;h=height;
        // Geometry uses unit coordinates. Thick scaled strokes form satin ribbons.
        for(int i=0;i<ribbons.Length;i++)
        {
            var g=new StreamGeometry();
            using(var c=g.Open())
            {
                double offset=i*.22;
                c.BeginFigure(new Point(-.22,.18+offset),false,false);
                c.BezierTo(new Point(.18,-.24+offset),new Point(.36,.92+offset),new Point(.64,.55+offset),true,false);
                c.BezierTo(new Point(.92,.17+offset),new Point(1.11,.18+offset),new Point(1.28,.72+offset),true,false);
            }
            g.Freeze();ribbons[i]=g;
        }
    }
    private static void Blob(DrawingContext dc,Brush brush,double x,double y,double rx,double ry,double opacity)
    {dc.PushOpacity(U(opacity));dc.DrawEllipse(brush,null,new Point(x,y),Math.Max(1,rx),Math.Max(1,ry));dc.Pop();}
    private Point StarAt(int index,double shift)
    {
        var s=stars[index];
        return new Point(s.X*w+Math.Sin(time*.13+index*1.1)*shift,s.Y*h+Math.Cos(time*.10+index)*shift);
    }
    internal void Draw(DrawingContext dc,AlbumBackgroundMode mode,double width,double height)
    {
        if(width<4||height<4)return;
        Resize(width,height);
        double phase=time*.23,react=lastEnergy*motion,low=bass*motion;
        switch(mode)
        {
            case AlbumBackgroundMode.StudioBackground:
                var preset=MotionStudioStore.Current;
                var pose=MotionStudioStore.Evaluate(preset.Background,motion>0?(time/preset.Duration*100)%100:50);
                studioRotation.Angle=pose.Rotation;studioRotation.CenterX=w*.5;studioRotation.CenterY=h*.5;
                dc.PushTransform(studioRotation);
                Blob(dc,studioAura1,w*pose.X,h*pose.Y,w*.67*pose.Scale,h*.72*pose.Scale,pose.Opacity);
                Blob(dc,studioAura2,w*(1-pose.X),h*(1-pose.Y),w*.55*pose.Scale,h*.62*pose.Scale,pose.Opacity);
                dc.Pop();
                break;
            case AlbumBackgroundMode.LiquidAlbumFlow:
                Blob(dc,aura1,w*(.22+.20*Math.Sin(phase)*motion),h*(.35+.15*Math.Cos(phase*.83)*motion),w*.62,h*.67,.52+.16*react);
                Blob(dc,aura2,w*(.78+.14*Math.Cos(phase*.78)*motion),h*(.66+.13*Math.Sin(phase*1.1)*motion),w*.57,h*.63,.44+.12*low);
                Blob(dc,aura3,w*(.51+.19*Math.Cos(phase*.55)*motion),h*.12,w*.57,h*.43,.30);
                break;
            case AlbumBackgroundMode.AtmosphericAura:
                Blob(dc,aura1,w*.18,h*(.92+.06*Math.Sin(phase)*motion),w*.70,h*.80,.50+.12*low);
                Blob(dc,aura2,w*.81,h*(.05+.08*Math.Cos(phase)*motion),w*.64,h*.75,.37+.15*react);
                Blob(dc,aura3,w*(.50+.11*Math.Sin(phase*.7)*motion),h*.58,w*.42,h*.25,.18);
                break;
            case AlbumBackgroundMode.LiquidChrome:
                Blob(dc,aura1,w*.25,h*.2,w*.69,h*.65,.28);
                for(int i=0;i<ribbons.Length;i++)
                {
                    Matrix m=Matrix.Identity;m.Scale(w,h);m.Translate(0,Math.Sin(phase+i*1.9)*h*.065*motion);
                    ribbonTransforms[i].Matrix=m;dc.PushTransform(ribbonTransforms[i]);
                    dc.PushOpacity(.34+.10*react);
                    // Unit-coordinate pen thickness is intentionally bounded; broad
                    // metallic band + thin highlight without blur or textures.
                    dc.DrawGeometry(null,chrome,ribbons[i]);dc.DrawGeometry(null,chromeEdge,ribbons[i]);
                    dc.Pop();dc.Pop();
                }
                break;
            case AlbumBackgroundMode.FloatingAlbum:
                Blob(dc,aura1,w*.5,h*.33,w*.37,h*.58,.48+.14*react);
                Blob(dc,aura2,w*.18,h*.82,w*.45,h*.60,.27);
                break;
            case AlbumBackgroundMode.LivingUniverse:
                Blob(dc,aura2,w*.68,h*.3,w*.62,h*.68,.30);
                int count=Math.Clamp((int)(stars.Length*AdaptiveQualityEngine.ParticleMultiplier),12,stars.Length);
                for(int i=0;i<count;i++)
                {
                    Point a=StarAt(i,12*motion);
                    if(i%3==0&&i+1<count)
                    {
                        Point b=StarAt(i+1,12*motion);
                        if((a-b).Length<Math.Min(w,h)*.24)dc.DrawLine(connection,a,b);
                    }
                    dc.PushOpacity(.37+.36*(.5+.5*Math.Sin(time*1.1*motion+i)));
                    double radius=.8+stars[i].Y*1.45+low*.4;
                    dc.DrawEllipse(glowInk,null,a,radius,radius);dc.Pop();
                }
                break;
            case AlbumBackgroundMode.AnalogCinema:
                Blob(dc,aura1,w*(-.04+.09*Math.Sin(phase)*motion),h*.46,w*.45,h*.88,.55+.08*low);
                Blob(dc,aura3,w*(1.04+.05*Math.Cos(phase)*motion),h*.75,w*.36,h*.70,.34);
                int grains=Math.Clamp((int)(grain.Length*AdaptiveQualityEngine.ParticleMultiplier),15,grain.Length);
                dc.PushOpacity(.13);
                for(int i=0;i<grains;i++)
                {
                    Point s=grain[i];double x=s.X*w,y=s.Y*h;
                    dc.DrawEllipse(grainInk,null,new Point(x,y),.6,.6);
                }
                dc.Pop();
                break;
        }
    }
}
