using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuraSync
{
    // Palette data belongs to each detected MusicInfo; no changes to public models.
    // Image sampling is bounded and is performed only when artwork is acquired.
    internal sealed class AlbumArtworkPalette
    {
        public Color Primary { get; }
        public Color Secondary { get; }
        public Color Tertiary { get; }
        public Color LyricText => Readable(Primary,.68);
        public Color LyricAccent => Readable(Secondary,.56);
        private static readonly ConditionalWeakTable<MusicInfo,AlbumArtworkPalette> MusicPalettes=new();
        private static readonly ConditionalWeakTable<LyricsStyleSettings,AlbumArtworkPalette> SettingsPalettes=new();
        private AlbumArtworkPalette(Color a,Color b,Color c){Primary=a;Secondary=b;Tertiary=c;}
        internal static void Attach(MusicInfo music,AlbumArtworkPalette? palette)
        { if(palette!=null)MusicPalettes.Add(music,palette); }
        internal static AlbumArtworkPalette? ForMusic(MusicInfo? music)
        {return music!=null&&MusicPalettes.TryGetValue(music,out var p)?p:null;}
        internal static void SetForSettings(LyricsStyleSettings settings,AlbumArtworkPalette? palette)
        {SettingsPalettes.Remove(settings);if(palette!=null)SettingsPalettes.Add(settings,palette);}
        internal static AlbumArtworkPalette? ForSettings(LyricsStyleSettings settings)
        {return SettingsPalettes.TryGetValue(settings,out var p)?p:null;}
        internal static Color Mix(Color a,Color b,double t)
        {
            t=Math.Clamp(t,0,1);
            return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*t),(byte)Math.Round(a.G+(b.G-a.G)*t),(byte)Math.Round(a.B+(b.B-a.B)*t));
        }
        // Lift luminance for thin type and dark covers, but keep hue from the art.
        internal static Color Readable(Color c,double minimum)
        {
            Color result=c;
            for(int i=0;i<16&&Luma(result)<minimum;i++)result=Mix(result,Colors.White,.15);
            return result;
        }
        private static double Luma(Color c)=>(.2126*c.R+.7152*c.G+.0722*c.B)/255;
        private static double Distance(Color a,Color b)
        {double r=(a.R-b.R)/255d,g=(a.G-b.G)/255d,bl=(a.B-b.B)/255d;return Math.Sqrt(r*r+g*g+bl*bl);}
        private static double Hue(Color c)
        {
            double r=c.R/255d,g=c.G/255d,b=c.B/255d,hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b)),d=hi-lo;
            if(d<.00001)return 0;
            double h=hi==r?(g-b)/d:hi==g?2+(b-r)/d:4+(r-g)/d;
            return (h/6+1)%1;
        }
        private sealed class Bin
        {
            public double Weight,R,G,B;
            public void Add(Color c,double w){Weight+=w;R+=c.R*w;G+=c.G*w;B+=c.B*w;}
            public Color Color=>System.Windows.Media.Color.FromRgb((byte)Math.Clamp(Math.Round(R/Weight),0,255),
                (byte)Math.Clamp(Math.Round(G/Weight),0,255),(byte)Math.Clamp(Math.Round(B/Weight),0,255));
        }
        internal static AlbumArtworkPalette? Extract(BitmapSource? artwork)
        {
            if(artwork==null||artwork.PixelWidth<=0||artwork.PixelHeight<=0)return null;
            double scale=Math.Min(1,64d/Math.Max(artwork.PixelWidth,artwork.PixelHeight));
            BitmapSource source=scale<1?new TransformedBitmap(artwork,new ScaleTransform(scale,scale)):artwork;
            source=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int width=source.PixelWidth,height=source.PixelHeight,stride=checked(width*4);
            if(width>128||height>128)return null;
            byte[] pixels=new byte[checked(stride*height)];source.CopyPixels(pixels,stride,0);
            // 24 hue buckets, 3 lightness bands, plus 3 neutral buckets.
            var bins=new Bin[75];for(int i=0;i<bins.Length;i++)bins[i]=new Bin();
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                int offset=y*stride+x*4;double alpha=pixels[offset+3]/255d;if(alpha<.35)continue;
                Color c=Color.FromRgb(pixels[offset+2],pixels[offset+1],pixels[offset]);
                double hi=Math.Max(c.R,Math.Max(c.G,c.B))/255d,lo=Math.Min(c.R,Math.Min(c.G,c.B))/255d;
                double saturation=hi<=0?0:(hi-lo)/hi;
                int band=Math.Min(2,(int)(hi*3));
                bool neutral=saturation<.15||hi<.06;
                int key=neutral?72+band:Math.Min(23,(int)(Hue(c)*24))*3+band;
                // Favor legible saturated pixels, without inventing a complementary hue.
                double weight=alpha*(neutral ? .22:1+saturation*.7)*(.25+.75*hi);
                bins[key].Add(c,weight);
            }
            var ordered=bins.Where(b=>b.Weight>0).OrderByDescending(b=>b.Weight).ToArray();
            if(ordered.Length==0)return null;
            Color first=ordered[0].Color;
            Color? second=null,third=null;
            foreach(var bin in ordered.Skip(1))
            {
                if(bin.Weight<ordered[0].Weight*.045)break;
                Color candidate=bin.Color;
                if(second==null&&Distance(first,candidate)>.24){second=candidate;continue;}
                if(second!=null&&Distance(first,candidate)>.22&&Distance(second.Value,candidate)>.22){third=candidate;break;}
            }
            // Monochrome or one-color covers use tonal variants of the real hue.
            Color a=Readable(first,.34),b=Readable(second??Mix(first,Colors.White,.38),.42);
            Color c3=Readable(third??Mix(first,Colors.White,.66),.52);
            return new AlbumArtworkPalette(a,b,c3);
        }
    }
}
