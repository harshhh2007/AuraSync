using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuraSync
{
    public sealed class AdvancedBorderSurface : FrameworkElement
    {
        // 32 interpolated colors per sample (4096 around the perimeter).
        // The per-pixel map is rebuilt only on geometry changes.
        private const int InterpolationSteps = 32;
        private const int TextureLongEdge = 512;
        private double thickness=1, radius, margin=5, glow=65, opacity=1;
        private Size cachedSize;
        private bool dirty=true, hasFrame, textureDirty=true;
        private Geometry outline=Geometry.Empty;
        private readonly Color[] colors=new Color[BorderLightingFrame.Count];
        private readonly int[] palette=new int[BorderLightingFrame.Count*InterpolationSteps];
        private readonly ImageBrush gradient=new ImageBrush
        {
            Stretch=Stretch.Fill, ViewportUnits=BrushMappingMode.Absolute,
            TileMode=TileMode.None
        };
        private readonly Pen[] pens=new Pen[5];
        private WriteableBitmap? texture;
        private int[] pixels=Array.Empty<int>();
        private int[] map=Array.Empty<int>();

        public AdvancedBorderSurface()
        {
            IsHitTestVisible=false;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Linear);
            for(int i=0;i<pens.Length;i++)
                pens[i]=new Pen(gradient,1){LineJoin=PenLineJoin.Round};
        }

        public void Configure(double width,double corner,double blur,double alpha,double inset)
        {
            width=Math.Max(.1,width);
            corner=Math.Max(0,corner);
            inset=Math.Max(0,inset);
            blur=Math.Clamp(blur,0,100);
            double newOpacity=Math.Clamp(alpha/100,0,1);
            bool geometryChanged=width!=thickness||corner!=radius||inset!=margin||blur!=glow;
            bool opacityChanged=newOpacity!=opacity;
            thickness=width; radius=corner; margin=inset; glow=blur; opacity=newOpacity;
            dirty|=geometryChanged;
            if(dirty||opacityChanged) InvalidateVisual();
        }

        public void Update(BorderLightingFrame frame,double alpha)
        {
            double newOpacity=Math.Clamp(alpha/100,0,1);
            bool opacityChanged=opacity!=newOpacity;
            opacity=newOpacity;
            bool changed=!hasFrame;
            for(int i=0;i<colors.Length&&!changed;i++)
                changed=colors[i]!=frame.Colors[i];

            if(changed)
            {
                Array.Copy(frame.Colors,colors,colors.Length);
                hasFrame=true;
                textureDirty=true;
            }

            // Same frame, same geometry and opacity: no texture writes or redraw.
            if(!dirty && cachedSize==RenderSize)
            {
                if(textureDirty && opacity>0) UpdateTexture();
                if(!changed&&!opacityChanged) return;
                if(opacity==0&&!opacityChanged) return;
            }
            InvalidateVisual();
        }

        private void Rebuild()
        {
            cachedSize=RenderSize; dirty=false;
            double inset=margin+thickness/2, w=ActualWidth-2*inset,h=ActualHeight-2*inset;
            if(w<=0||h<=0)
            {
                outline=Geometry.Empty;
                texture=null; gradient.ImageSource=null;
                return;
            }

            double r=Math.Min(radius,Math.Min(w,h)/2);
            outline=new RectangleGeometry(new Rect(inset,inset,w,h),r,r);
            outline.Freeze();
            // Seamless closed outline: four soft glow layers and the sharp core.
            for(int i=0;i<4;i++) pens[i].Thickness=thickness+glow*(.40-i*.095);
            pens[4].Thickness=thickness;

            double scale=(double)TextureLongEdge/Math.Max(ActualWidth,ActualHeight);
            int tw=Math.Max(32,(int)Math.Ceiling(ActualWidth*scale));
            int th=Math.Max(32,(int)Math.Ceiling(ActualHeight*scale));
            texture=new WriteableBitmap(tw,th,96,96,PixelFormats.Bgra32,null);
            gradient.ImageSource=texture;
            gradient.Viewport=new Rect(0,0,ActualWidth,ActualHeight);
            pixels=new int[tw*th]; map=new int[tw*th];

            double cx=ActualWidth/2,cy=ActualHeight/2, perimeter=2*(w+h);
            // Cache the cyclic perimeter coordinate for every texture pixel.
            for(int y=0;y<th;y++) for(int x=0;x<tw;x++)
            {
                double dx=(x+.5)*ActualWidth/tw-cx,dy=(y+.5)*ActualHeight/th-cy;
                double sx=Math.Abs(dx)/(w/2),sy=Math.Abs(dy)/(h/2),d=Math.Max(sx,sy);
                double px=d>0?dx/d+w/2:w/2, py=d>0?dy/d+h/2:0;
                double length=sy>=sx?(dy<=0?px:2*w+h-px):(dx>=0?w+py:perimeter-py);
                double sample=length/perimeter;
                sample-=Math.Floor(sample);
                map[y*tw+x]=(int)(sample*palette.Length+.5)%palette.Length;
            }
            textureDirty=true;
            if(opacity>0) UpdateTexture();
        }

        private static int Blend(byte a,byte b,double t)=>(int)(a+(b-a)*t);

        private void UpdateTexture()
        {
            if(texture==null||!hasFrame||!textureDirty)return;
            // Interpolate the short palette once. The hot pixel loop is one
            // lookup and one packed BGRA write, rather than four interpolations.
            for(int i=0;i<colors.Length;i++)
            {
                Color a=colors[i], b=colors[(i+1)%colors.Length];
                for(int step=0;step<InterpolationSteps;step++)
                {
                    double t=(double)step/InterpolationSteps;
                    int alpha=Math.Max(90,Blend(a.A,b.A,t));
                    palette[i*InterpolationSteps+step]=
                        (alpha<<24)|(Blend(a.R,b.R,t)<<16)|(Blend(a.G,b.G,t)<<8)|Blend(a.B,b.B,t);
                }
            }

            for(int k=0;k<map.Length;k++) pixels[k]=palette[map[k]];
            texture.WritePixels(new Int32Rect(0,0,texture.PixelWidth,texture.PixelHeight),
                pixels,texture.PixelWidth*4,0);
            textureDirty=false;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if(dirty||cachedSize!=RenderSize) Rebuild();
            if(!hasFrame||texture==null||opacity<=0)return;
            if(textureDirty) UpdateTexture();
            dc.PushOpacity(opacity);
            if(glow>0) for(int i=0;i<4;i++)
            {
                dc.PushOpacity(glow/100*(.07+i*.045));
                dc.DrawGeometry(null,pens[i],outline); dc.Pop();
            }
            dc.DrawGeometry(null,pens[4],outline);
            dc.Pop();
        }
    }
}
