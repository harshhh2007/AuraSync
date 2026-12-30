using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuraSync
{
    // A single retained drawing surface per active Motion Lyrics 2.0 style. The existing
    // playback engine remains the only clock: no timer or rendering subscription.
    internal sealed class Phase22LyricsRenderer : ILyricsRenderer
    {
        internal static readonly LyricsStyle[] Styles = Enum.GetValues<LyricsStyle>();

        private readonly Canvas canvas;
        private readonly LyricSurface surface;
        private bool disposed;
        public LyricsStyle Style { get; }

        public Phase22LyricsRenderer(Canvas canvas, LyricsStyle style)
        {
            this.canvas = canvas;
            Style = style;
            surface = new LyricSurface(style) { IsHitTestVisible = false, ClipToBounds = true };
            canvas.Children.Add(surface);
            canvas.SizeChanged += CanvasSizeChanged;
            Resize();
        }

        private void CanvasSizeChanged(object sender, SizeChangedEventArgs e) => Resize();
        private void Resize()
        {
            if (disposed) return;
            surface.Resize(canvas.ActualWidth, canvas.ActualHeight);
        }
        public void Render(string currentLyric, string nextLyric, bool animate = true)
        {
            if (!disposed) surface.SetLyrics(currentLyric, nextLyric, animate);
        }
        public void UpdateSettings(LyricsStyleSettings settings)
        {
            if (!disposed) surface.SetSettings(settings);
        }
        public void UpdateAudio(MusicAnalysisInfo music)
        {
            if (!disposed) surface.SetAudio(music);
        }
        internal void SetGenerativePlan(GenerativeMotionPlan plan)
        { if(!disposed)surface.SetGenerativePlan(plan); }
        public void UpdateTiming(LyricTimingFrame frame)
        {
            if (!disposed) surface.SetTiming(frame);
        }
        public void Clear()
        {
            if (!disposed) surface.ClearLyrics();
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            canvas.SizeChanged -= CanvasSizeChanged;
            canvas.Children.Remove(surface);
        }

        private sealed class LyricSurface : FrameworkElement
        {
            private static readonly Point Origin = new Point(0, 0);
            private readonly LyricsStyle requestedStyle;
            private LyricsStyle style;
            private MotionMeaningResult meaning;
            private GenerativeMotionPlan? generativePlan;
            public void SetGenerativePlan(GenerativeMotionPlan plan){generativePlan=plan;}
            private readonly Point[] particles = new Point[48];
            private readonly Point[] glyphParticles = new Point[48];
            private int glyphParticleCount;
            private static readonly Geometry LeftTail = BuildTail(false);
            private static readonly Geometry RightTail = BuildTail(true);
            private FormattedText? symbolText;
            private int lineIndex;
            private Brush depth = Brushes.Black, glassPanel = Brushes.Transparent;
            private Brush glassSheen = Brushes.Transparent, particleBrush = Brushes.White;
            private Pen? orbitPen, contrastPen;
            private Pen? constellationLink, constellationLitLink, constellationRay;
            private Brush constellationStar = Brushes.White, constellationHalo = Brushes.Transparent;
            private Brush constellationWord = Brushes.White;
            private const int MaxConstellationGroups = 24;
            // Reused buffers, sized once; the playback clock drives all motion.
            private readonly Point[] constellationPoints = new Point[MaxConstellationGroups+4];
            private readonly double[] constellationNodeReveal = new double[MaxConstellationGroups+4];
            private readonly double[] constellationGroupReveal = new double[MaxConstellationGroups];
            // A sparse, seeded star graph. The topology is generated only when
            // the lyric/time identity changes, not on every rendered frame.
            private readonly double[] constellationXNoise = new double[MaxConstellationGroups+4];
            private readonly double[] constellationYNoise = new double[MaxConstellationGroups+4];
            private readonly int[] constellationParent = new int[MaxConstellationGroups+4];
            private readonly int[] constellationCrossParent = new int[MaxConstellationGroups+4];
            private readonly int[] constellationSatelliteParent = new int[5];
            private readonly double[] constellationSatelliteAngle = new double[5];
            private readonly double[] constellationSatelliteLength = new double[5];
            private int constellationPatternSeed, constellationPatternCount;
            private LyricTimingFrame? constellationFrame;
            private static readonly Geometry ConstellationStarShape = BuildConstellationStar();
            private readonly MatrixTransform[] constellationStarTransforms =
                Enumerable.Range(0,MaxConstellationGroups+7).Select(_=>new MatrixTransform()).ToArray();
            private readonly MatrixTransform[] constellationWordTransforms =
                Enumerable.Range(0,MaxConstellationGroups).Select(_=>new MatrixTransform()).ToArray();
            private readonly Rect[] constellationWordBoxes=new Rect[MaxConstellationGroups];
            private readonly Rect[] constellationBlockedBoxes=new Rect[MaxConstellationGroups];
            private readonly double[] constellationWordScale=new double[MaxConstellationGroups];
            private readonly double[] constellationWordLift=new double[MaxConstellationGroups];
            private readonly Point[] constellationAnchorPoints=new Point[MaxConstellationGroups+4];
            private LineLayout? constellationLayoutLine;
            private Rect constellationLayoutField;
            private int constellationLayoutSeed;
            private Geometry? constellationConnectionMask;
            private readonly TranslateTransform[] depthShifts =
                System.Linq.Enumerable.Range(0,8).Select(_ => new TranslateTransform()).ToArray();
            private readonly ScaleTransform wordLift = new();
            private readonly TranslateTransform focusShift = new();
            private readonly RectangleGeometry entranceClip = new();
            private LyricsStyleSettings settings = new();
            private string text = "", next = "", previous = "";
            private LineLayout? currentLayout, nextLayout, previousLayout;
            private double contentWidth, dpi = 1;
            private double lineProgress, wordProgress, time, enter = 1;
            private double energy, bass, mid, treble;
            private double targetEnergy, targetBass, targetMid, targetTreble;
            private int activeWord = -1;
            private bool hasTiming, animateEntrance;
            private Brush accent = Brushes.White, muted = Brushes.White;
            private Brush panel = Brushes.Transparent, accentFill = Brushes.White;
            private Pen? borderPen, glowPen, softGlowPen;
            private readonly MatrixTransform movement = new();
            private readonly RectangleGeometry revealClip = new();

            private static double WavePhase(double t)=>(Math.Sin(t*2*Math.PI)+1)*.5;
            private static double Unit(double x) => double.IsFinite(x) ? Math.Clamp(x,0,1) : 0;
            private static double Safe(double x, double fallback) => double.IsFinite(x) ? x : fallback;
            private static double Ease(double x) { x=Unit(x); return x*x*(3-2*x); }
            private static Color Mix(Color a, Color b, double t)
            {
                t=Unit(t);
                return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),
                    (byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
            }
            private static SolidColorBrush BrushOf(Color c, double opacity=1)
            {
                var b = new SolidColorBrush(c) { Opacity=Unit(opacity) };
                b.Freeze(); return b;
            }
            private static Pen PenOf(Brush b,double width)
            {
                var p = new Pen(b,width) { LineJoin=PenLineJoin.Round };
                p.Freeze(); return p;
            }
            private static FlowDirection Direction(string s)
            {
                // Use the direction of the first strong letter; WPF shapes
                // the text and handles embedded bidirectional runs.
                foreach (char ch in s)
                {
                    if (char.IsLetter(ch))
                        return (ch >= '\u0590' && ch <= '\u08FF') ||
                            (ch >= '\uFB1D' && ch <= '\uFEFC')
                            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                }
                return FlowDirection.LeftToRight;
            }

            public LyricSurface(LyricsStyle style) { requestedStyle=this.style=style; }

            private bool Conversation => style==LyricsStyle.ChatBubble || style==LyricsStyle.ConversationPro;
            private bool Words => generativePlan.HasValue || style==LyricsStyle.Karaoke || style==LyricsStyle.AuroraKaraoke ||
                style==LyricsStyle.PrismCascade || style==LyricsStyle.FocusFlow || style==LyricsStyle.HipHop ||
                style==LyricsStyle.KineticCollage || style==LyricsStyle.MotionGraphicsPro || style==LyricsStyle.MotionDepth ||
                style==LyricsStyle.SemanticEmoji || style==LyricsStyle.EmojiLyrics;
            private bool Staggered => generativePlan.HasValue || style is LyricsStyle.MotionGraphicsPro or LyricsStyle.KineticCollage or
                LyricsStyle.MotionDepth or LyricsStyle.PrismCascade;
            private double EntranceDuration => generativePlan?.EntranceSeconds ?? (style switch
            {
                LyricsStyle.Cinematic => .72, LyricsStyle.VelvetCinema => .85,
                LyricsStyle.RomanticAesthetic => .74, LyricsStyle.DreamyLofi => .82,
                LyricsStyle.HipHop => .25, LyricsStyle.KineticCollage => .56,
                LyricsStyle.NeonCyberpunk => .32, LyricsStyle.DynamicIsland => .48,
                LyricsStyle.GlassVerse => .64, LyricsStyle.FloatingCards => .68,
                LyricsStyle.MotionDepth => .56, LyricsStyle.MotionGraphicsPro => .65,
                LyricsStyle.ParticleVerse => .86, LyricsStyle.PrismCascade => .62,
                LyricsStyle.EchoType => .54, LyricsStyle.HorizonScroll => .58,
                LyricsStyle.FocusFlow => .78, LyricsStyle.OrbitVerse => .65,
                LyricsStyle.EmojiLyrics => .36, LyricsStyle.SemanticEmoji => .55,
                LyricsStyle.Constellation => .75, LyricsStyle.Karaoke => .16,
                LyricsStyle.AuroraKaraoke => .34, LyricsStyle.Typewriter => .12,
                LyricsStyle.Minimalist => .18, LyricsStyle.PulseTypography => .26,
                _ => .43
            });
            private bool Depth => style==LyricsStyle.MotionDepth || style==LyricsStyle.Liquid3D ||
                style==LyricsStyle.NeonCyberpunk;
            private bool History => Conversation || style==LyricsStyle.FocusFlow || style==LyricsStyle.HorizonScroll ||
                style==LyricsStyle.FloatingCards;
            private bool Symbols => style==LyricsStyle.EmojiLyrics || style==LyricsStyle.SemanticEmoji;
            private bool Atmosphere => Symbols || style==LyricsStyle.ParticleVerse || style==LyricsStyle.Constellation ||
                style==LyricsStyle.DreamyLofi || style==LyricsStyle.RomanticAesthetic;

            private void PlanLine()
            {
                meaning=MotionLyricSemantics.Analyze(text,previous,next);
                if(requestedStyle==LyricsStyle.GenerativeAI)
                {
                    style=meaning.Meaning switch
                    {
                        MotionMeaning.Conversation => LyricsStyle.FocusFlow,
                        MotionMeaning.Love => LyricsStyle.RomanticAesthetic,
                        MotionMeaning.Heartbreak => LyricsStyle.VelvetCinema,
                        MotionMeaning.Lonely => LyricsStyle.FocusFlow,
                        MotionMeaning.Rain or MotionMeaning.Sky => LyricsStyle.SemanticEmoji,
                        MotionMeaning.Memory => LyricsStyle.FloatingCards,
                        MotionMeaning.Anger => LyricsStyle.MotionDepth,
                        MotionMeaning.Time => LyricsStyle.HorizonScroll,
                        MotionMeaning.Freedom => LyricsStyle.ParticleVerse,
                        _ => targetBass>.65 ? LyricsStyle.MotionGraphicsPro :
                             targetEnergy>.58 ? LyricsStyle.PrismCascade :
                             (meaning.Seed%3==0 ? LyricsStyle.Liquid3D :
                              meaning.Seed%3==1 ? LyricsStyle.OrbitVerse : LyricsStyle.GlassVerse)
                    };
                }
                var rng=new Random(meaning.Seed);
                for(int i=0;i<particles.Length;i++) particles[i]=new Point(rng.NextDouble(),rng.NextDouble());
            }

            public void Resize(double w,double h)
            {
                w=Math.Max(0,Safe(w,0)); h=Math.Max(0,Safe(h,0));
                if (Width==w && Height==h) return;
                Width=w; Height=h;
                Rebuild();
            }
            public void SetSettings(LyricsStyleSettings value)
            {
                settings=value;
                if (!settings.EnableAnimations) { animateEntrance=false; enter=1; }
                Rebuild();
            }
            public void SetLyrics(string current,string upcoming,bool animate)
            {
                current??=""; upcoming??="";
                bool changed=text!=current;
                if (!changed && next==upcoming) return;
                if (changed)
                {
                    previous=text; text=current;
                    hasTiming=false; activeWord=-1; lineProgress=wordProgress=0;
                    constellationFrame=null;
                    animateEntrance=animate && settings.EnableAnimations;
                    enter=animateEntrance?0:1;
                }
                next=upcoming;
                if(changed) PlanLine();
                if (string.IsNullOrWhiteSpace(text)) { ClearLyrics(); return; }
                Rebuild();
            }
            public void SetAudio(MusicAnalysisInfo value)
            {
                targetEnergy=value.IsPlaying?Unit(value.Energy):0;
                targetBass=value.IsPlaying?Unit(value.Bass):0;
                targetMid=value.IsPlaying?Unit(value.Mid):0;
                targetTreble=value.IsPlaying?Unit(value.Treble):0;
            }
            public void SetTiming(LyricTimingFrame frame)
            {
                if (!frame.HasLyrics || frame.CurrentLyric!=text || currentLayout==null) return;
                double newTime=Safe(frame.Position.TotalSeconds,0);
                double dt=hasTiming?Math.Clamp(newTime-time,0,.12):.033;
                double smoothing=1-Math.Exp(-Math.Max(dt,.001)/.13);
                energy+=(targetEnergy-energy)*smoothing;
                bass+=(targetBass-bass)*smoothing;
                mid+=(targetMid-mid)*smoothing;
                treble+=(targetTreble-treble)*smoothing;
                double progress=Unit(frame.LineProgress);
                double word=Unit(frame.WordProgress);
                lineIndex=frame.LineIndex;
                // The existing timing engine splits on whitespace. Validate count
                // before mapping timing indices to cached text ranges.
                int index=frame.Words.Count==currentLayout.WordCount
                    ?Math.Clamp(frame.ActiveWordIndex,-1,currentLayout.WordCount-1):-1;
                if(index>=0 && !currentLayout.MatchesWord(index,frame.Words[index].Text)) index=-1;
                bool changed=!hasTiming||lineProgress!=progress||wordProgress!=word||activeWord!=index;
                time=newTime;
                lineProgress=progress; wordProgress=word; activeWord=index;
                hasTiming=true;
                if(style==LyricsStyle.Constellation) constellationFrame=frame;
                double speed=Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
                if(style==LyricsStyle.FocusFlow && animateEntrance)
                {
                    double duration=Math.Max(.018,Math.Min(EntranceDuration/speed,(frame.EndTime-frame.StartTime).TotalSeconds*.70));
                    double v=Unit((frame.Position-frame.StartTime).TotalSeconds/duration);
                    enter=v*v*v*(10+v*(-15+6*v));
                }
                else enter=animateEntrance?Ease((frame.Position-frame.StartTime).TotalSeconds*speed/EntranceDuration):1;
                bool timelineVisual=Words || style==LyricsStyle.Typewriter || style==LyricsStyle.Constellation ||
                    (settings.EnableDecorations && (style==LyricsStyle.HorizonScroll ||
                      style==LyricsStyle.KineticCollage || style==LyricsStyle.MotionGraphicsPro));
                if (settings.EnableAnimations || (changed && timelineVisual)) InvalidateVisual();
            }

            public void ClearLyrics()
            {
                text=next=previous="";
                symbolText=null; lineIndex=0; style=requestedStyle;
                currentLayout=nextLayout=previousLayout=null;
                activeWord=-1; hasTiming=false; animateEntrance=false; enter=1; constellationFrame=null;
                constellationLayoutLine=null;constellationConnectionMask=null;
                lineProgress=wordProgress=time=0;
                energy=bass=mid=treble=targetEnergy=targetBass=targetMid=targetTreble=0;
                InvalidateVisual();
            }

            private Typeface TypefaceFor()
            {
                FontWeight weight = style switch
                {
                    LyricsStyle.VelvetCinema or LyricsStyle.RomanticAesthetic or LyricsStyle.DreamyLofi => FontWeights.Light,
                    LyricsStyle.MotionDepth or LyricsStyle.HipHop or LyricsStyle.MotionGraphicsPro or LyricsStyle.KineticCollage => FontWeights.ExtraBold,
                    LyricsStyle.Cinematic or LyricsStyle.Liquid3D => FontWeights.Bold,
                    LyricsStyle.Minimalist => FontWeights.Normal,
                    LyricsStyle.DynamicIsland => FontWeights.SemiBold,
                    LyricsStyle.GlassVerse => FontWeights.Light,
                    LyricsStyle.PulseTypography => FontWeights.Bold,
                    LyricsStyle.PrismCascade => FontWeights.SemiBold,
                    LyricsStyle.Typewriter => FontWeights.Medium,
                    LyricsStyle.HorizonScroll => FontWeights.Light,
                    _ => FontWeights.Medium
                };
                FontStyle slant=style==LyricsStyle.VelvetCinema || style==LyricsStyle.RomanticAesthetic?FontStyles.Italic:FontStyles.Normal;
                string family=string.IsNullOrWhiteSpace(settings.FontFamily)?"Segoe UI":settings.FontFamily;
                // A manually chosen font is respected; the default font can use
                // style-specific cinematic/terminal alternatives.
                if(family=="Segoe UI")
                {
                    if(style==LyricsStyle.VelvetCinema || style==LyricsStyle.RomanticAesthetic) family="Georgia";
                    else if(style==LyricsStyle.NeonCyberpunk || style==LyricsStyle.Typewriter) family="Consolas";
                    else if(style==LyricsStyle.HipHop || style==LyricsStyle.PulseTypography) family="Impact";
                    else if(style==LyricsStyle.DreamyLofi)family="Georgia";
                    else if(style==LyricsStyle.Cinematic)family="Segoe UI Black";
                }
                return new Typeface(new FontFamily(family),slant,weight,FontStretches.Normal);
            }

            private FormattedText Format(string value, double size, double width, Brush brush, Typeface face)
            {
                var f = new FormattedText(value,CultureInfo.CurrentUICulture,
                    Direction(value),face,size,brush,dpi)
                {
                    MaxTextWidth=Math.Max(1,width),
                    TextAlignment=TextAlignment.Center,
                    Trimming=TextTrimming.None
                };
                return f;
            }

            private void Rebuild()
            {
                if (string.IsNullOrWhiteSpace(text)||Width<2||Height<2||!double.IsFinite(Width)||!double.IsFinite(Height))
                {
                    currentLayout=nextLayout=previousLayout=null;
                    InvalidateVisual(); return;
                }

                dpi=Math.Max(1,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                AlbumArtworkPalette? artwork=AlbumArtworkPalette.ForSettings(settings);
                Color theme=artwork?.Primary ?? settings.AccentColor;
                Color light=artwork?.LyricAccent ?? Mix(theme,Colors.White,.34);
                accent=BrushOf(light);
                muted=BrushOf(settings.TextColor,.48);
                panel=BrushOf(Color.FromRgb(16,15,30),.74);
                depth=BrushOf(Mix(Color.FromRgb(14,12,27),theme,.32),.94);
                glassPanel=Gradient(Mix(Color.FromRgb(19,20,34),theme,.27),
                    Color.FromRgb(13,15,25),.84);
                glassSheen=Gradient(Mix(theme,Colors.White,.66),Mix(theme,Colors.White,.15),.28);
                particleBrush=BrushOf(light,.55);
                orbitPen=PenOf(BrushOf(light,.22),1);
                contrastPen=PenOf(BrushOf(Colors.Black,.62),Math.Max(.7,Safe(settings.FontSize,48)/64));
                if(style==LyricsStyle.Constellation)
                {
                    // Strong, readable links and stars even when the source album palette is dark.
                    Color starlight=Mix(light,Colors.White,.55);
                    constellationStar=BrushOf(starlight);
                    constellationWord=BrushOf(Mix(settings.TextColor,starlight,.38));
                    constellationHalo=BrushOf(light,.16);
                    constellationLink=PenOf(BrushOf(Mix(light,starlight,.36),.72),1.45);
                    constellationLitLink=PenOf(BrushOf(starlight,.98),2.25);
                    constellationRay=PenOf(constellationStar,1.65);
                }
                borderPen=PenOf(BrushOf(light,.38),1);
                glowPen=PenOf(BrushOf(light,.15),Math.Max(.5,Safe(settings.GlowIntensity,50)/22));
                softGlowPen=PenOf(BrushOf(theme,.045),Math.Max(1,Safe(settings.GlowIntensity,50)/9));

                accentFill=style==LyricsStyle.Typewriter?BrushOf(settings.TextColor):accent;
                if (style==LyricsStyle.AuroraKaraoke || style==LyricsStyle.PrismCascade ||
                    style==LyricsStyle.Liquid3D || style==LyricsStyle.NeonCyberpunk || style==LyricsStyle.MotionGraphicsPro)
                {
                    var gradient=new LinearGradientBrush
                    {
                        StartPoint=new Point(0,.5), EndPoint=new Point(1,.5),
                        MappingMode=BrushMappingMode.RelativeToBoundingBox
                    };
                    Color start=Mix(theme,Colors.Cyan,.55), middle=Mix(theme,Colors.White,.38), end=Mix(theme,Colors.HotPink,.58);
                    if(artwork!=null)
                    {
                        start=AlbumArtworkPalette.Readable(artwork.Primary,.60);
                        middle=AlbumArtworkPalette.Readable(artwork.Secondary,.68);
                        end=AlbumArtworkPalette.Readable(artwork.Tertiary,.60);
                    }
                    else if(style==LyricsStyle.Liquid3D)
                    {
                        start=Mix(settings.TextColor,start,.48);middle=Mix(settings.TextColor,middle,.36);end=Mix(settings.TextColor,end,.48);
                    }
                    gradient.GradientStops.Add(new GradientStop(start,0));
                    gradient.GradientStops.Add(new GradientStop(middle,.45));
                    gradient.GradientStops.Add(new GradientStop(end,1));
                    gradient.Freeze(); accentFill=gradient;
                }

                Typeface face=TypefaceFor();
                double available=Math.Max(1,Math.Min(Width*.82,Width-36));
                double size=Math.Clamp(Safe(settings.FontSize,48),8,150);
                double factor=Depth||style==LyricsStyle.HipHop||style==LyricsStyle.MotionGraphicsPro?1.17:
                    style==LyricsStyle.PulseTypography?1.10:style==LyricsStyle.VelvetCinema?1.05:
                    style==LyricsStyle.DynamicIsland? .73:style==LyricsStyle.GlassVerse? .92:style==LyricsStyle.Cinematic?1.12:
                    Conversation ? .90 : style==LyricsStyle.Minimalist ? .92 : 1;
                size=Math.Min(size*factor,Height*.20);
                size=Math.Max(8,size);
                Brush baseBrush=style==LyricsStyle.AuroraKaraoke || style==LyricsStyle.PrismCascade || style==LyricsStyle.Karaoke
                    ?muted:BrushOf(settings.TextColor);
                FormattedText measure=Format(text,size,available,baseBrush,face);
                double maxHeight=Math.Max(12,Height*.36);
                for (int i=0;i<9 && measure.Height>maxHeight && size>8;i++)
                {
                    size=Math.Max(8,size*.80);
                    measure=Format(text,size,available,baseBrush,face);
                }
                // Limit width to the current line's measured extent rather than
                // filling a large empty glass panel across the whole monitor.
                contentWidth=Math.Clamp(measure.WidthIncludingTrailingWhitespace+4,
                    Math.Min(available,Math.Max(24,size*1.5)),available);
                currentLayout=MakeLayout(text,size,contentWidth,baseBrush,accentFill,face,maxHeight);
                if(Staggered||style==LyricsStyle.KineticCollage) currentLayout.PrepareStagger();
                if(style==LyricsStyle.Constellation) currentLayout.PrepareConstellation(size);
                glyphParticleCount=0;
                if(style==LyricsStyle.ParticleVerse && settings.EnableDecorations)
                {
                    // Sample the actual shaped glyph ink once per line, so particles
                    // converge onto the provided lyric instead of unrelated shapes.
                    Rect bounds=currentLayout.Ink.Bounds;
                    if(!bounds.IsEmpty && bounds.Width>0 && bounds.Height>0)
                    {
                        var rng=new Random(meaning.Seed);
                        for(int attempt=0;attempt<480 && glyphParticleCount<glyphParticles.Length;attempt++)
                        {
                            Point q=new Point(bounds.Left+rng.NextDouble()*bounds.Width,bounds.Top+rng.NextDouble()*bounds.Height);
                            if(currentLayout.Ink.FillContains(q)) glyphParticles[glyphParticleCount++]=q;
                        }
                    }
                }
                double small=Math.Max(8,size*(Conversation ? .63 : .46));
                LineLayout? Context(string value)
                {
                    if(string.IsNullOrWhiteSpace(value))return null;
                    double maxWidth=Math.Min(available,Math.Max(contentWidth,Width*.50));
                    var measured=Format(value,small,maxWidth,muted,face);
                    double natural=Math.Clamp(measured.WidthIncludingTrailingWhitespace+4,1,maxWidth);
                    return MakeLayout(value,small,natural,muted,muted,face,Height*.18);
                }
                nextLayout=Context(next);
                previousLayout=Context(previous);
                symbolText=null;
                if((Symbols||style==LyricsStyle.RomanticAesthetic&&meaning.Meaning==MotionMeaning.Love) && !string.IsNullOrEmpty(meaning.Symbol))
                    symbolText=new FormattedText(meaning.Symbol,CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,new Typeface("Segoe UI Emoji"),Math.Clamp(size*(style==LyricsStyle.EmojiLyrics ? .95:style==LyricsStyle.SemanticEmoji ? .56:.50),16,96),accent,dpi);
                InvalidateVisual();
            }

            private static Brush Gradient(Color a,Color b,double opacity)
            {
                var g=new LinearGradientBrush(a,b,65){Opacity=Unit(opacity)};
                g.Freeze(); return g;
            }

            private LineLayout MakeLayout(string value,double size,double width,Brush normal,Brush highlight,Typeface face,double height)
            {
                FormattedText main=Format(value,size,width,normal,face);
                FormattedText active=Format(value,size,width,highlight,face);
                if (main.Height>height)
                {
                    main.MaxTextHeight=Math.Max(size*1.3,height);
                    active.MaxTextHeight=main.MaxTextHeight;
                    main.Trimming=active.Trimming=TextTrimming.CharacterEllipsis;
                }
                Geometry ink=main.BuildGeometry(Origin);
                if (ink.CanFreeze) ink.Freeze();
                return new LineLayout(value,main,active,ink,Direction(value));
            }

            private sealed class LineLayout
            {
                private readonly MatchCollection spans;
                private int clipIndex=int.MinValue;
                private Geometry? prefix, active;
                private readonly int[][] textElements;
                private int typedEnd=-1;
                private Geometry? typedClip;
                public Geometry? TypedClip(int word,double progress)
                {
                    if(word<0||word>=spans.Count)return null;
                    Match span=spans[word];int[] elements=textElements[word];
                    int count=Math.Clamp((int)Math.Floor(progress*elements.Length),0,elements.Length);
                    int end=span.Index+(count==elements.Length?span.Length:elements[count]);
                    if(end==typedEnd)return typedClip;
                    typedEnd=end;typedClip=end>0?Main.BuildHighlightGeometry(Origin,0,end):null;
                    if(typedClip?.CanFreeze==true)typedClip.Freeze();
                    return typedClip;
                }
                public FormattedText Main { get; }
                public FormattedText AccentText { get; }
                public Geometry Ink { get; }
                public FlowDirection Direction { get; }
                public Geometry[] StaggerClips { get; private set; } = Array.Empty<Geometry>();
                public void PrepareStagger()
                {
                    // Retain shaped runs; long lines fall back to a whole-line reveal.
                    if(spans.Count==0||spans.Count>24)return;
                    var clips=new Geometry[spans.Count];
                    for(int j=0;j<spans.Count;j++)
                    {
                        Match span=spans[j];
                        Geometry? g=Main.BuildHighlightGeometry(Origin,span.Index,span.Length);
                        if(g==null||g.Bounds.IsEmpty)return;
                        if(g.CanFreeze)g.Freeze();
                        clips[j]=g;
                    }
                    StaggerClips=clips;
                }
                public sealed class ConstellationGroup
                {
                    public Geometry Clip { get; }
                    public Rect Bounds { get; }
                    public int StartWord { get; }
                    public int EndWord { get; }
                    public ConstellationGroup(Geometry clip,int start,int end)
                    { Clip=clip;Bounds=clip.Bounds;StartWord=start;EndWord=end; }
                }
                public ConstellationGroup[] StarGroups { get; private set; } = Array.Empty<ConstellationGroup>();
                public bool StarSingleRow { get; private set; }
                public void PrepareConstellation(double size)
                {
                    StarGroups=Array.Empty<ConstellationGroup>();
                    StarSingleRow=Main.Height<=size*1.65;
                    if(spans.Count==0)return;
                    int groupSize=Math.Max(1,(int)Math.Ceiling(spans.Count/(double)MaxConstellationGroups));
                    var groups=new System.Collections.Generic.List<ConstellationGroup>(MaxConstellationGroups);
                    // Retain the original shaped runs, including RTL and complex glyphs.
                    // A group can contain multiple words on exceptionally long lines.
                    for(int start=0;start<spans.Count;start+=groupSize)
                    {
                        int end=Math.Min(spans.Count-1,start+groupSize-1);
                        int first=spans[start].Index,last=spans[end].Index+spans[end].Length;
                        Geometry? clip;
                        try { clip=Main.BuildHighlightGeometry(Origin,first,last-first); }
                        catch(ArgumentException) { StarSingleRow=false;return; }
                        catch(InvalidOperationException) { StarSingleRow=false;return; }
                        if(clip==null||clip.Bounds.IsEmpty||clip.Bounds.Width<=0||clip.Bounds.Height<=0)
                        { StarSingleRow=false;return; }
                        if(clip.CanFreeze)clip.Freeze();
                        groups.Add(new ConstellationGroup(clip,start,end));
                    }
                    StarGroups=groups.ToArray();
                }
                public int WordCount => spans.Count;
                public double Height => Main.Height;
                public Geometry? Prefix => prefix;
                public Geometry? Word => active;
                public LineLayout(string text,FormattedText main,FormattedText accent,Geometry ink,FlowDirection direction)
                {
                    Main=main; AccentText=accent; Ink=ink; Direction=direction;
                    spans=Regex.Matches(text,@"\S+");
                    textElements=spans.Cast<Match>().Select(m=>StringInfo.ParseCombiningCharacters(m.Value)).ToArray();
                }
                public bool MatchesWord(int index,string word) => index>=0 && index<spans.Count &&
                    string.Equals(spans[index].Value,word,StringComparison.Ordinal);
                public void UpdateClips(int index)
                {
                    if (clipIndex==index) return;
                    clipIndex=index; prefix=active=null;
                    if(index<0||index>=spans.Count) return;
                    Match span=spans[index];
                    if(span.Index>0) prefix=Main.BuildHighlightGeometry(Origin,0,span.Index);
                    active=Main.BuildHighlightGeometry(Origin,span.Index,span.Length);
                    if(prefix?.CanFreeze==true) prefix.Freeze();
                    if(active?.CanFreeze==true) active.Freeze();
                }
            }

            private void DrawHighlight(DrawingContext dc, LineLayout line, bool revealOnly)
            {
                if(revealOnly&&style==LyricsStyle.Typewriter)
                {
                    if(!settings.EnableAnimations||!hasTiming||activeWord<0)
                    {dc.DrawText(line.Main,Origin);return;}
                    Geometry? typed=line.TypedClip(activeWord,wordProgress);
                    if(typed!=null){dc.PushClip(typed);dc.DrawText(line.Main,Origin);dc.Pop();}
                    if(settings.EnableDecorations)
                    {
                        line.UpdateClips(activeWord);
                        Rect b=line.Word?.Bounds??Rect.Empty;
                        if(!b.IsEmpty)
                        {
                            double x=line.Direction==FlowDirection.RightToLeft?b.Right-b.Width*wordProgress:b.Left+b.Width*wordProgress;
                            dc.DrawRectangle(accent,null,new Rect(x,b.Top+2,1.5,Math.Max(1,b.Height-4)));
                        }
                    }
                    return;
                }
                if (!hasTiming) { if (revealOnly) dc.DrawText(line.Main,Origin); return; }
                if(activeWord<0)
                {
                    // No active range yet, or timing provider/range mismatch.
                    // Leave original text visible rather than invent word times.
                    if(revealOnly) dc.DrawText(line.Main,Origin);
                    return;
                }
                line.UpdateClips(activeWord);
                if(line.Prefix!=null)
                {
                    dc.PushClip(line.Prefix);
                    dc.DrawText(line.AccentText,Origin);
                    dc.Pop();
                }
                if(line.Word!=null && wordProgress>0)
                {
                    Rect bounds=line.Word.Bounds;
                    if(!bounds.IsEmpty && bounds.Width>0)
                    {
                        double w=bounds.Width*wordProgress;
                        double x=line.Direction==FlowDirection.RightToLeft?bounds.Right-w:bounds.Left;
                        revealClip.Rect=new Rect(x,bounds.Top,w,bounds.Height);
                        dc.PushClip(line.Word);
                        dc.PushClip(revealClip);
                        dc.DrawText(line.AccentText,Origin);
                        dc.Pop(); dc.Pop();
                        if(revealOnly && settings.EnableDecorations)
                        {
                            double caret=line.Direction==FlowDirection.RightToLeft?x:x+w;
                            dc.DrawRectangle(accent,null,new Rect(caret,bounds.Top+2,1.5,Math.Max(1,bounds.Height-4)));
                        }
                    }
                }
            }

            private void DrawStaggered(DrawingContext dc, LineLayout line, double progress,double intensity)
            {
                Geometry[] clips=line.StaggerClips;
                for(int i=0;i<clips.Length;i++)
                {
                    Geometry clip=clips[i];
                    double offset=clips.Length==1?0:.52*i/(clips.Length-1);
                    double q=Unit((progress-offset)/.48);
                    if(q<=0)continue;
                    double ease=1-Math.Pow(1-q,3);
                    Rect r=clip.Bounds;
                    double distance=Math.Min(34,r.Height*.62)*(1-ease)*Math.Min(1.5,intensity)*(generativePlan?.Travel??1);
                    double dx=style==LyricsStyle.KineticCollage?(i%2==0?-distance:distance):
                        generativePlan.HasValue?distance*.55*generativePlan.Value.Direction:0;
                    double dy=style==LyricsStyle.EchoType?-distance:distance;
                    Matrix matrix=Matrix.Identity;
                    double scale=style==LyricsStyle.MotionDepth?1-.14*(1-ease):1;
                    if(generativePlan.HasValue&&i==generativePlan.Value.FocusWord)
                        scale*=1+.08*generativePlan.Value.Punch*(1-ease);
                    matrix.ScaleAt(scale,scale,r.Left+r.Width/2,r.Bottom);
                    matrix.Translate(dx,dy);
                    dc.PushOpacity(ease);
                    dc.PushTransform(new MatrixTransform(matrix));
                    dc.PushClip(clip);
                    dc.DrawText(line.Main,Origin);
                    dc.Pop();dc.Pop();dc.Pop();
                }
            }

            private void DrawCollage(DrawingContext dc,LineLayout line,double intensity)
            {
                if(line.StaggerClips.Length==0){dc.DrawText(line.Main,Origin);return;}
                for(int i=0;i<line.StaggerClips.Length;i++)
                {
                    Geometry clip=line.StaggerClips[i];Rect b=clip.Bounds;
                    bool live=i==activeWord&&hasTiming;
                    double amount=live ? .075*Math.Sin(Math.PI*wordProgress)*intensity:0;
                    Matrix matrix=Matrix.Identity;
                    matrix.ScaleAt(1+amount,1+amount,b.Left+b.Width/2,b.Top+b.Height/2);
                    matrix.RotateAt((i%2==0?-1:1)*1.8*Math.Min(1,intensity),b.Left+b.Width/2,b.Top+b.Height/2);
                    matrix.Translate(0,(i%2==0?-1:1)*Math.Min(3,b.Height*.07)*Math.Min(1,intensity));
                    dc.PushTransform(new MatrixTransform(matrix));dc.PushClip(clip);
                    dc.DrawGeometry(null,contrastPen,line.Ink);
                    dc.DrawText(live?line.AccentText:line.Main,Origin);dc.Pop();dc.Pop();
                }
            }
            // Constellation is a separate visual composition, not the default line
            // with a tiny dotted underline. Essential stars remain even with optional
            // decorations disabled; the animation switch still freezes all movement.
            // Read the existing word clock. No estimated per-frame accumulated timing;
            // seeking and repeated lines reconstruct the same opacity/position instantly.
            private double ConstellationReveal(LineLayout line,int firstWord,double intensity,double speed)
            {
                if(!settings.EnableAnimations||intensity<=0||!hasTiming||constellationFrame==null)return 1;
                LyricTimingFrame f=constellationFrame;
                if(f.Words.Count==line.WordCount&&firstWord>=0&&firstWord<f.Words.Count&&
                    line.MatchesWord(firstWord,f.Words[firstWord].Text))
                {
                    TimedLyricWord word=f.Words[firstWord];
                    double duration=Math.Max(.015,(word.EndTime-word.StartTime).TotalSeconds);
                    // Fade over the first part of each sung word; short words settle
                    // before they end, long words do not stay invisible for too long.
                    double fade=Math.Min(duration*.82,Math.Clamp(.31/speed,.075,.48));
                    return Unit((f.Position-word.StartTime).TotalSeconds/Math.Max(.012,fade));
                }
                // When the provider's token mapping is different, preserve the
                // line's own timing and use normalized position rather than fail.
                double count=Math.Max(1,line.WordCount);
                return Unit((Unit(lineProgress)*count-firstWord)/.72);
            }

            private static Geometry BuildConstellationStar()
            {
                // A four-point star with concave sides, not a round particle.
                var shape=new StreamGeometry();
                using(var c=shape.Open())
                {
                    c.BeginFigure(new Point(0,-1.35),true,true);
                    c.LineTo(new Point(.23,-.26),true,false);
                    c.LineTo(new Point(1,0),true,false);
                    c.LineTo(new Point(.23,.26),true,false);
                    c.LineTo(new Point(0,1.35),true,false);
                    c.LineTo(new Point(-.23,.26),true,false);
                    c.LineTo(new Point(-1,0),true,false);
                    c.LineTo(new Point(-.23,-.26),true,false);
                }
                shape.Freeze();return shape;
            }

            private void DrawConstellationStar(DrawingContext dc,Point p,double r,bool live,double twinkle,int slot)
            {
                if(settings.EnableGlow&&settings.GlowIntensity>0)
                {
                    dc.PushOpacity(Math.Clamp(settings.GlowIntensity/100,.05,1)*AdaptiveQualityEngine.GlowMultiplier);
                    dc.DrawEllipse(constellationHalo,null,p,r*2.4,r*2.4);dc.Pop();
                }
                dc.PushOpacity(.69+.31*Unit(twinkle));
                var transform=constellationStarTransforms[slot];
                transform.Matrix=new Matrix(r,0,0,r,p.X,p.Y);
                dc.PushTransform(transform);dc.DrawGeometry(constellationStar,null,ConstellationStarShape);dc.Pop();
                if(live)
                {
                    double q=r*.47;
                    dc.DrawLine(constellationRay,new Point(p.X-q,p.Y-q),new Point(p.X+q,p.Y+q));
                    dc.DrawLine(constellationRay,new Point(p.X-q,p.Y+q),new Point(p.X+q,p.Y-q));
                }
                dc.DrawEllipse(constellationStar,null,p,Math.Max(1.3,r*.30),Math.Max(1.3,r*.30));
                dc.Pop();
            }

            private void EnsureConstellationPattern(int count)
            {
                // Stable for a particular line, including on seeks and redraws,
                // but repeated lyrics at a different song timestamp get a new sky.
                long ticks=constellationFrame?.StartTime.Ticks??0L;
                int seed=unchecked(meaning.Seed*397 ^ lineIndex*31 ^ (int)ticks ^ (int)(ticks>>32));
                if(constellationPatternCount==count&&constellationPatternSeed==seed)return;
                constellationPatternCount=count;constellationPatternSeed=seed;
                var rng=new Random(seed);
                constellationParent[0]=constellationCrossParent[0]=-1;
                for(int i=0;i<count;i++)
                {
                    constellationXNoise[i]=rng.NextDouble()*2-1;
                    // No alternating low/high pattern. Uneven, continuous heights
                    // generate clusters and irregular lengths in the star field.
                    constellationYNoise[i]=.19+.65*rng.NextDouble();
                    if(i==0)continue;
                    int earliest=Math.Max(0,i-4);
                    // Parent must be earlier in the reveal order. The graph is
                    // connected by construction, and can branch from older stars.
                    int parent=i==1?0:i==3?rng.Next(0,2):
                        rng.NextDouble()<.72?rng.Next(earliest,i-1):i-1;
                    constellationParent[i]=parent;
                    constellationCrossParent[i]=-1;
                    if(i>=3&&(i==3||rng.NextDouble()<.42))
                    {
                        int extra=rng.Next(earliest,i);
                        if(extra==parent)extra=extra==i-1?earliest:extra+1;
                        if(extra!=parent&&extra<i)constellationCrossParent[i]=extra;
                    }
                }
                // Guarantee some vertical breadth without imposing a zigzag.
                int high=rng.Next(0,count),low=(high+1+rng.Next(0,count-1))%count;
                constellationYNoise[high]=.84;
                constellationYNoise[low]=.19;
                for(int i=0;i<constellationSatelliteParent.Length;i++)
                {
                    constellationSatelliteParent[i]=rng.Next(0,count);
                    constellationSatelliteAngle[i]=rng.NextDouble()*Math.PI*2;
                    constellationSatelliteLength[i]=.09+.12*rng.NextDouble();
                }
            }

            private void DrawConstellationEdge(DrawingContext dc,int parent,int child,double strength,bool primary)
            {
                if(parent<0)return;
                Point a=constellationPoints[parent],b=constellationPoints[child];
                double connected=Math.Min(constellationNodeReveal[parent],constellationNodeReveal[child]);
                if(connected<=.0001)return;
                Point end=new Point(a.X+(b.X-a.X)*connected,a.Y+(b.Y-a.Y)*connected);
                dc.PushOpacity(strength*(.30+.70*connected));
                dc.DrawLine(constellationLink,a,end);dc.Pop();
                double glint=4*connected*(1-connected);
                if(primary&&glint>.001)
                {
                    Point tail=new Point(a.X+(end.X-a.X)*.62,a.Y+(end.Y-a.Y)*.62);
                    dc.PushOpacity(glint);
                    dc.DrawLine(constellationLitLink,tail,end);dc.Pop();
                }
            }

            private Rect ConstellationBounds(LineLayout line,int index)
            {
                if(line.StarGroups.Length>0)return line.StarGroups[index].Bounds;
                return new Rect(0,0,Math.Max(1,line.Main.MaxTextWidth),Math.Max(1,line.Height));
            }

            private void EnsureConstellationWordMap(LineLayout line,Rect field,int wordCount,int count)
            {
                // Cached geometry: same line and screen/settings keep the same
                // word positions, collision-free cells and line mask.
                if(ReferenceEquals(constellationLayoutLine,line)&&constellationLayoutField==field&&
                   constellationLayoutSeed==constellationPatternSeed&&constellationConnectionMask!=null)return;
                constellationLayoutLine=line;constellationLayoutField=field;
                constellationLayoutSeed=constellationPatternSeed;
                var rng=new Random(unchecked(constellationPatternSeed^0x35B6251));
                double maxW=1,maxH=1;
                for(int i=0;i<wordCount;i++)
                {
                    Rect b=ConstellationBounds(line,i);
                    maxW=Math.Max(maxW,b.Width);maxH=Math.Max(maxH,b.Height);
                }

                // Select a spatial grid that fits the current glyph sizes, then
                // shuffle its slots. The grid only prevents collisions; random
                // offsets and the arbitrary route make the visible layout organic.
                int cols=1,rows=wordCount;
                double best=double.NegativeInfinity;
                for(int c=1;c<=Math.Min(6,wordCount);c++)
                {
                    int r=(wordCount+c-1)/c;
                    if(r>6||(wordCount>=3&&r<2))continue;
                    double cw=field.Width/c,ch=field.Height/r;
                    double pad=Math.Min(17,Math.Min(cw,ch)*.13);
                    double lift=Math.Min(26,ch*.17);
                    double fit=Math.Min(1,Math.Min(Math.Max(1,cw-pad*2)/maxW,
                        Math.Max(1,ch-pad*2-lift)/maxH));
                    double target=field.Width/Math.Max(1,field.Height);
                    double quality=fit-.035*Math.Abs(Math.Log((c/(double)r)/target));
                    if(quality>best){best=quality;cols=c;rows=r;}
                }
                int[] slots=Enumerable.Range(0,rows*cols).ToArray();
                for(int i=slots.Length-1;i>0;i--)
                {int at=rng.Next(0,i+1);(slots[i],slots[at])=(slots[at],slots[i]);}
                double cellW=field.Width/cols,cellH=field.Height/rows;
                double padding=Math.Min(17,Math.Min(cellW,cellH)*.13);
                double travel=Math.Min(26,cellH*.17);
                double uniform=Math.Min(1,Math.Min(Math.Max(1,cellW-padding*2)/maxW,
                    Math.Max(1,cellH-padding*2-travel)/maxH));
                // Uniform scale preserves the chosen font relationships and
                // makes long words fit without letting neighboring words overlap.
                var blocked=new GeometryGroup { FillRule=FillRule.Nonzero };
                for(int i=0;i<wordCount;i++)
                {
                    Rect b=ConstellationBounds(line,i);
                    int slot=slots[i];
                    double cellX=field.Left+(slot%cols)*cellW,cellY=field.Top+(slot/cols)*cellH;
                    double w=b.Width*uniform,h=b.Height*uniform;
                    double spareX=Math.Max(0,cellW-padding*2-w);
                    double spareY=Math.Max(0,cellH-padding*2-travel-h);
                    double x=cellX+padding+spareX*(.10+.80*rng.NextDouble());
                    double y=cellY+padding+spareY*(.10+.80*rng.NextDouble());
                    Rect box=new Rect(x,y,w,h);
                    constellationWordBoxes[i]=box;
                    constellationWordScale[i]=uniform;
                    constellationWordLift[i]=travel;
                    Rect safe=new Rect(box.X-2,box.Y-2,box.Width+4,box.Height+travel+4);
                    constellationBlockedBoxes[i]=safe;
                    blocked.Children.Add(new RectangleGeometry(safe));

                    // Each word owns a star at one of its edges, instead of
                    // hanging below a separate line of stars.
                    double gap=Math.Max(4,Math.Min(11,padding*.64));
                    int side=rng.Next(0,4);
                    Point marker=side switch
                    {
                        0=>new Point(box.Left-gap,box.Top+box.Height*(.22+.56*rng.NextDouble())),
                        1=>new Point(box.Right+gap,box.Top+box.Height*(.22+.56*rng.NextDouble())),
                        2=>new Point(box.Left+box.Width*(.25+.5*rng.NextDouble()),box.Top-gap),
                        _=>new Point(box.Left+box.Width*(.25+.5*rng.NextDouble()),box.Bottom+travel+gap)
                    };
                    constellationAnchorPoints[i]=new Point(Math.Clamp(marker.X,field.Left,field.Right),
                        Math.Clamp(marker.Y,field.Top,field.Bottom));
                }

                // Extra stars for very short lines fill negative space, and
                // never replace, duplicate, or invent lyric words.
                for(int i=wordCount;i<count;i++)
                {
                    Point candidate=new Point(field.Left+field.Width*.5,field.Top);
                    for(int attempt=0;attempt<32;attempt++)
                    {
                        Point test=new Point(field.Left+field.Width*(.06+.88*rng.NextDouble()),
                            field.Top+field.Height*(.06+.88*rng.NextDouble()));
                        bool free=true;
                        for(int j=0;j<wordCount;j++)if(constellationBlockedBoxes[j].Contains(test)){free=false;break;}
                        if(free)for(int j=0;j<i;j++)if((test-constellationAnchorPoints[j]).Length<15){free=false;break;}
                        if(free){candidate=test;break;}
                    }
                    constellationAnchorPoints[i]=candidate;
                }
                blocked.Freeze();
                var mask=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(field),blocked);
                mask.Freeze();constellationConnectionMask=mask;
            }

            private void DrawConstellationScene(DrawingContext dc,LineLayout line,double intensity,double t)
            {
                var groups=line.StarGroups;
                int wordCount=Math.Max(1,groups.Length);
                int count=Math.Max(5,wordCount);
                EnsureConstellationPattern(count);
                double speed=Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
                bool animated=settings.EnableAnimations&&intensity>0&&hasTiming&&constellationFrame!=null;
                double motion=Math.Min(1,intensity);

                // Place words across a substantial two-dimensional region
                // centered on the user's chosen X/Y, never along a text baseline.
                double margin=Math.Min(24,Math.Min(Width,Height)*.035);
                double previewH=settings.ShowNextLyric&&nextLayout!=null?nextLayout.Height+20:0;
                double availableH=Math.Max(1,Height-2*margin-previewH);
                double fieldW=Math.Max(1,Math.Min(Width-2*margin,Math.Max(Width*.72,contentWidth*.93)));
                double fieldH=Math.Max(1,Math.Min(availableH,Height*(wordCount>=13?.64:.51)));
                double left=Math.Clamp(Unit(settings.PositionX)*Width-fieldW*.5,margin,
                    Math.Max(margin,Width-margin-fieldW));
                double top=Math.Clamp(Unit(settings.PositionY)*Height-fieldH*.5,margin,
                    Math.Max(margin,Height-margin-previewH-fieldH));
                Rect field=new Rect(left,top,fieldW,fieldH);
                EnsureConstellationWordMap(line,field,wordCount,count);

                for(int i=0;i<wordCount;i++)
                {
                    int first=groups.Length>0?groups[i].StartWord:0;
                    constellationGroupReveal[i]=ConstellationReveal(line,first,intensity,speed);
                }
                // Word-bearing nodes are revealed in the original song order
                // even though their spatial order is random.
                for(int i=0;i<count;i++)
                {
                    constellationPoints[i]=constellationAnchorPoints[i];
                    int owner=Math.Min(i,wordCount-1);
                    double cue=constellationGroupReveal[owner];
                    double delay=i<wordCount?0:.16+.25*(i-wordCount)/(double)Math.Max(1,count-wordCount);
                    constellationNodeReveal[i]=animated?Ease((cue-delay)/Math.Max(.15,.57-delay*.25)):1;
                }

                // Draw a connected map between the word anchors, clipping
                // strokes away from all glyph rectangles (including rise travel).
                if(constellationConnectionMask!=null)dc.PushClip(constellationConnectionMask);
                for(int i=1;i<count;i++)
                {
                    DrawConstellationEdge(dc,constellationParent[i],i,1,true);
                    if(settings.EnableDecorations)
                        DrawConstellationEdge(dc,constellationCrossParent[i],i,.36,false);
                }
                if(settings.EnableDecorations)
                {
                    int branches=Math.Clamp((int)(5*AdaptiveQualityEngine.ParticleMultiplier),1,5);
                    for(int i=0;i<branches;i++)
                    {
                        int parent=constellationSatelliteParent[i];
                        double branch=constellationNodeReveal[parent];
                        if(branch<=.001)continue;
                        Point a=constellationPoints[parent];
                        double angle=constellationSatelliteAngle[i];
                        double length=Math.Min(54,Math.Min(field.Width,field.Height)*constellationSatelliteLength[i]);
                        Point q=new Point(Math.Clamp(a.X+Math.Cos(angle)*length,field.Left,field.Right),
                            Math.Clamp(a.Y+Math.Sin(angle)*length,field.Top,field.Bottom));
                        dc.PushOpacity(.52*branch);
                        dc.DrawLine(constellationLink,a,new Point(a.X+(q.X-a.X)*branch,a.Y+(q.Y-a.Y)*branch));
                        if(branch>.65)DrawConstellationStar(dc,q,1.8,false,.7,MaxConstellationGroups+2+i);
                        dc.Pop();
                    }
                }
                if(constellationConnectionMask!=null)dc.Pop();

                int liveNode=0;
                for(int i=0;i<wordCount;i++)if(constellationNodeReveal[i]>.02)liveNode=i;
                for(int i=0;i<count;i++)
                {
                    double reveal=constellationNodeReveal[i];
                    if(reveal<=.001)continue;
                    bool live=i==liveNode;
                    double pulse=settings.EnableAnimations?WavePhase(t*.75+i*.31)*motion:0;
                    double radius=(i<wordCount?4.1:2.6)+(live?1.2+pulse:0);
                    dc.PushOpacity(reveal);
                    DrawConstellationStar(dc,constellationPoints[i],radius*(.65+.35*reveal),live,.70+.30*pulse,i);
                    dc.Pop();
                }

                for(int i=0;i<wordCount;i++)
                {
                    double raw=constellationGroupReveal[i];
                    double fade=animated?Ease((raw-.12)/.88):1;
                    if(fade<=.0001)continue;
                    Rect original=ConstellationBounds(line,i),box=constellationWordBoxes[i];
                    double scale=constellationWordScale[i];
                    double lift=constellationWordLift[i]*Math.Min(1,intensity)*(1-fade);
                    bool live=groups.Length==0?activeWord>=0:
                        hasTiming&&activeWord>=groups[i].StartWord&&activeWord<=groups[i].EndWord;
                    // A short connection terminates directly at its own word
                    // while the word rises. There is no independent star rail.
                    Point star=constellationPoints[i];
                    Point nearest=new Point(Math.Clamp(star.X,box.Left,box.Right),
                        Math.Clamp(star.Y,box.Top+lift,box.Bottom+lift));
                    double stem=animated?Math.Min(constellationNodeReveal[i],Ease((raw-.04)/.70)):1;
                    if(stem>.001)
                    {
                        dc.PushOpacity((live?.86:.50)*stem);
                        dc.DrawLine(live?constellationLitLink:constellationLink,star,
                            new Point(star.X+(nearest.X-star.X)*stem,star.Y+(nearest.Y-star.Y)*stem));
                        dc.Pop();
                    }
                    var transform=constellationWordTransforms[i];
                    transform.Matrix=new Matrix(scale,0,0,scale,box.X-original.X*scale,
                        box.Y-original.Y*scale+lift);
                    dc.PushOpacity(fade);dc.PushTransform(transform);
                    if(groups.Length>0)dc.PushClip(groups[i].Clip);
                    dc.DrawGeometry(null,contrastPen,line.Ink);dc.DrawText(line.Main,Origin);
                    if(live&&groups.Length>0)dc.DrawGeometry(constellationWord,null,line.Ink);
                    if(groups.Length>0)dc.Pop();
                    dc.Pop();dc.Pop();
                }
                if(previewH>0&&nextLayout!=null)
                {
                    double nx=Math.Clamp(field.Left+field.Width*.5-nextLayout.Main.MaxTextWidth*.5,
                        0,Math.Max(0,Width-nextLayout.Main.MaxTextWidth));
                    dc.PushOpacity(.42);
                    dc.DrawText(nextLayout.Main,new Point(nx,field.Bottom+16));dc.Pop();
                }
            }
            private void DrawAtmosphere(DrawingContext dc,double h,double intensity)
            {
                if(!settings.EnableDecorations || !Atmosphere)return;
                double w=contentWidth;
                int count=Math.Clamp((int)((style==LyricsStyle.ParticleVerse?48:style==LyricsStyle.Constellation?14:18)*AdaptiveQualityEngine.ParticleMultiplier),4,48);
                double t=time*Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
                if(style==LyricsStyle.ParticleVerse && glyphParticleCount>0 && intensity>0)
                {
                    int visible=Math.Clamp((int)(glyphParticleCount*AdaptiveQualityEngine.ParticleMultiplier),1,glyphParticleCount);
                    double burst=(1-enter)*intensity;
                    dc.PushOpacity(.18+.65*(1-enter));
                    for(int j=0;j<visible;j++)
                    {
                        Point q=glyphParticles[j], seed=particles[j];
                        double direction=seed.X*2*Math.PI;
                        double travel=(18+seed.Y*70)*burst;
                        dc.DrawEllipse(particleBrush,null,new Point(q.X+Math.Cos(direction)*travel,q.Y+Math.Sin(direction)*travel),1.6,1.6);
                    }
                    dc.Pop();
                    return;
                }
                Point prior=new Point();
                for(int i=0;i<count;i++)
                {
                    Point p=particles[i];
                    double phase=p.Y*6.283+t*.33;
                    double x=p.X*(w+48)-24;
                    double y=p.Y*(h+64)-32;
                    if(meaning.Meaning==MotionMeaning.Rain)
                    {
                        y=((p.Y+t*.12*intensity)%1)*(h+68)-34;
                        dc.DrawLine(orbitPen,new Point(x,y),new Point(x-3,y+9));
                        continue;
                    }
                    double spread=style==LyricsStyle.ParticleVerse?1+(.40*(1-enter)+.32*bass)*intensity:1;
                    x=w*.5+(x-w*.5)*spread+Math.Sin(phase)*6*intensity;
                    y=h*.5+(y-h*.5)*spread+Math.Cos(phase)*5*intensity;
                    Point pos=new Point(x,y);
                    if(style==LyricsStyle.Constellation && i>0 && (pos-prior).Length<w*.25)
                        dc.DrawLine(orbitPen,prior,pos);
                    double radius=1.0+1.7*p.Y;
                    dc.DrawEllipse(particleBrush,null,pos,radius,radius);
                    prior=pos;
                }
            }

            private void DrawDepth(DrawingContext dc,LineLayout line,double intensity)
            {
                if(!Depth || !settings.EnableDecorations)return;
                int layers=Math.Clamp((int)(8*AdaptiveQualityEngine.GlowMultiplier),2,8);
                double distance=style==LyricsStyle.Liquid3D?5:9;
                double x=distance*(.4+.25*Math.Sin(time*.55)*intensity);
                double y=distance*(.65+.12*bass*intensity);
                for(int i=layers;i>=1;i--)
                {
                    TranslateTransform layerShift=depthShifts[i-1];
                    layerShift.X=x*i/layers;
                    layerShift.Y=y*i/layers;
                    dc.PushTransform(layerShift);
                    dc.DrawGeometry(depth,null,line.Ink);
                    dc.Pop();
                }
            }

            private static Geometry BuildTail(bool right)
            {
                var g=new StreamGeometry();
                using(var c=g.Open())
                {
                    c.BeginFigure(new Point(0,0),true,true);
                    c.LineTo(new Point(right?10:-10,8),true,false);
                    c.LineTo(new Point(0,14),true,false);
                }
                g.Freeze();return g;
            }

            private void DrawConversationCard(DrawingContext dc,LineLayout layout,Point point,bool outgoing,double opacity)
            {
                if(!settings.EnableDecorations)
                {
                    dc.PushOpacity(opacity);dc.DrawText(layout.Main,point);dc.Pop();return;
                }
                double pad=15, w=contentWidth;
                dc.PushOpacity(opacity);
                Brush bubble=outgoing?glassPanel:panel;
                dc.DrawRoundedRectangle(bubble,borderPen,new Rect(point.X-pad,point.Y-10,w+2*pad,layout.Height+20),17,17);
                dc.PushTransform(new TranslateTransform(point.X+(outgoing?w+pad-1:-pad+1),point.Y+Math.Max(0,layout.Height-6)));
                dc.DrawGeometry(bubble,null,outgoing?RightTail:LeftTail);
                dc.Pop();
                dc.DrawRoundedRectangle(glassSheen,null,new Rect(point.X-pad+7,point.Y-8,w+2*pad-14,3),1.5,1.5);
                dc.DrawText(layout.Main,point);
                dc.Pop();
            }

            private void DrawActiveAccent(DrawingContext dc,LineLayout line,double intensity)
            {
                if(activeWord<0||!hasTiming||intensity<=0)return;
                if(!generativePlan.HasValue && style!=LyricsStyle.MotionGraphicsPro && style!=LyricsStyle.HipHop && style!=LyricsStyle.KineticCollage)return;
                line.UpdateClips(activeWord);
                if(line.Word==null||line.Word.Bounds.IsEmpty)return;
                Rect r=line.Word.Bounds;
                if(r.Width<=0||r.Height<=0)return;
                // Soft timed pop of the active word, clipped to its actual range.
                double emphasis=generativePlan.HasValue?(activeWord==generativePlan.Value.FocusWord?1.2+generativePlan.Value.Punch:.55):1;
                double amount=1+(style==LyricsStyle.HipHop ? .13:.045)*Math.Sin(Math.PI*wordProgress)*intensity*emphasis;
                wordLift.ScaleX=wordLift.ScaleY=amount;wordLift.CenterX=r.Left+r.Width/2;wordLift.CenterY=r.Top+r.Height/2;
                dc.PushOpacity(.90);dc.PushTransform(wordLift);dc.PushClip(line.Word);
                dc.DrawText(line.AccentText,Origin);
                dc.Pop();dc.Pop();dc.Pop();
            }

            private void DrawDecorations(DrawingContext dc,double h,double intensity)
            {
                if(!settings.EnableDecorations)return;
                double w=contentWidth;
                // Keep the editorial/romantic titles clean. Atmosphere is reserved
                // for styles explicitly meant to carry effects.
                if(style!=LyricsStyle.RomanticAesthetic&&style!=LyricsStyle.Constellation&&style!=LyricsStyle.EmojiLyrics)DrawAtmosphere(dc,h,intensity);
                switch(style)
                {
                    case LyricsStyle.GlassVerse:
                        dc.DrawRoundedRectangle(glassPanel,borderPen,new Rect(-22,-15,w+44,h+30),23,23);
                        dc.DrawRoundedRectangle(glassSheen,null,new Rect(-16,-12,w+32,2),1,1);
                        break;
                    case LyricsStyle.FloatingCards:
                        dc.DrawRoundedRectangle(panel,orbitPen,new Rect(-10,-5,w+34,h+30),16,16);
                        dc.DrawRoundedRectangle(glassPanel,borderPen,new Rect(-19,-13,w+38,h+26),16,16);
                        break;
                    case LyricsStyle.DynamicIsland:
                        double cap=Math.Min(40,(h+26)*.48);
                        dc.DrawRoundedRectangle(panel,borderPen,new Rect(-48,-13,w+68,h+26),cap,cap);
                        for(int i=0;i<4;i++)
                        {
                            double level=i%2==0?bass:treble;
                            double bar=4+12*level*intensity;
                            dc.DrawRoundedRectangle(accent,null,new Rect(-31+i*6,h*.5-bar*.5,3,bar),1.5,1.5);
                        }
                        break;
                    case LyricsStyle.Liquid3D:
                        // Only dimensional reflective glyphs, no generic card.
                        break;
                    case LyricsStyle.Cinematic:
                    case LyricsStyle.VelvetCinema:
                    case LyricsStyle.RomanticAesthetic:
                        // Let the typography carry the cinematic scene.
                        // No arbitrary decorative bars.
                        break;
                    case LyricsStyle.OrbitVerse:
                        double orbitTime=time*.75;
                        double rx=w*.55+12,ry=h*.66+10;
                        dc.DrawEllipse(null,orbitPen,new Point(w/2,h/2),rx,ry);
                        dc.DrawEllipse(accent,null,new Point(w/2+Math.Cos(orbitTime)*rx*intensity,h/2+Math.Sin(orbitTime)*ry*intensity),2.8,2.8);
                        break;
                    case LyricsStyle.PulseTypography:
                        for(int i=0;i<9;i++)
                        {
                            double band=i<3?bass:i<6?mid:treble;
                            double bar=2+12*band*Math.Min(1,intensity)*(.65+.35*Math.Cos(i*1.8));
                            dc.DrawRoundedRectangle(accent,null,new Rect(w*.5-36+i*8,h+11-bar,4,bar),2,2);
                        }
                        break;
                    case LyricsStyle.NeonCyberpunk:
                        double corner=Math.Min(14,h*.3);
                        dc.DrawLine(borderPen,new Point(-12,corner),new Point(-12,0));
                        dc.DrawLine(borderPen,new Point(-12,0),new Point(-12+corner,0));
                        dc.DrawLine(borderPen,new Point(w+12,h-corner),new Point(w+12,h));
                        dc.DrawLine(borderPen,new Point(w+12,h),new Point(w+12-corner,h));
                        dc.PushOpacity(.4);dc.DrawRectangle(accent,null,new Rect(-10,h*WavePhase(time*.45*intensity),Math.Max(1,w+20),1));dc.Pop();
                        break;
                    case LyricsStyle.MotionGraphicsPro:
                    case LyricsStyle.KineticCollage:
                        // Staggered glyph motion replaces the generic progress bar.
                        break;
                    case LyricsStyle.Karaoke:
                        double y0=h+10;
                        dc.DrawLine(orbitPen,new Point(0,y0),new Point(w,y0));
                        if(lineProgress>0) dc.DrawRoundedRectangle(accent,null,new Rect(0,y0-1,w*lineProgress,2),1,1);
                        break;
                }
                if(symbolText!=null)
                {
                    double rise=(1-enter)*14*intensity;
                    double sx=style==LyricsStyle.SemanticEmoji?Math.Max(0,w*.18-symbolText.Width/2):w*.5-symbolText.Width/2+(style==LyricsStyle.EmojiLyrics?Math.Sin(time*1.3)*9*intensity:0);
                    dc.PushOpacity(style==LyricsStyle.RomanticAesthetic ? .70:.90+.08*energy);
                    dc.DrawText(symbolText,new Point(sx,-symbolText.Height-17+rise));
                    dc.Pop();
                }
            }

            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                if(currentLayout==null||string.IsNullOrWhiteSpace(text)||Width<2||Height<2)return;
                double newDpi=Math.Max(1,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                if(Math.Abs(newDpi-dpi)>.01) Rebuild();
                LineLayout? line=currentLayout;
                if(line==null)return;
                double opacity=Unit(settings.Opacity);
                if(opacity<=0)return;
                double intensity=settings.EnableAnimations?Math.Clamp(Safe(settings.AnimationIntensity,1),0,2):0;
                double speed=Math.Clamp(Safe(settings.AnimationSpeed,1),.15,3);
                double rotation=Math.Clamp(Safe(settings.RotationIntensity,1),0,2);
                double t=time*speed, e=intensity>0?enter:1, incoming=(1-e)*intensity;
                if(style==LyricsStyle.Constellation)
                {
                    dc.PushOpacity(opacity);
                    DrawConstellationScene(dc,line,intensity,t);
                    dc.Pop();return;
                }
                double dx=0,dy=0,scale=1,angle=0,skew=0;
                switch(style)
                {
                    case LyricsStyle.RomanticAesthetic: dy=15*incoming+Math.Sin(t*.55)*3*intensity;scale=1-.045*incoming;break;
                    case LyricsStyle.Cinematic: dy=16*incoming;scale=1+.10*incoming;break;
                    case LyricsStyle.Minimalist: break;
                    case LyricsStyle.HipHop: dy=16*incoming;scale=1+.065*bass*intensity-.10*incoming;angle=-2.5*incoming*rotation;break;
                    case LyricsStyle.NeonCyberpunk: dx=21*incoming;skew=-7*incoming;break;
                    case LyricsStyle.DreamyLofi: dy=Math.Sin(t*.52)*7*intensity+14*incoming;dx=Math.Cos(t*.40)*4*intensity;break;
                    case LyricsStyle.Karaoke: break;
                    case LyricsStyle.KineticCollage: dx=-28*incoming;angle=3.5*incoming*rotation;scale=1-.06*incoming;break;
                    case LyricsStyle.DynamicIsland: dy=10*incoming;scale=1-.07*incoming;break;
                    case LyricsStyle.Constellation: break; // own bounded word/star motion
                    case LyricsStyle.EmojiLyrics: dy=15*incoming;scale=1-.055*incoming;break;
                    case LyricsStyle.FloatingCards: dx=14*incoming;angle=-1.8*incoming*rotation;break;
                    case LyricsStyle.ChatBubble: dx=(lineIndex%2==0?1:-1)*28*incoming;break;
                    case LyricsStyle.GlassVerse: dy=22*incoming;scale=1-.08*incoming;break;
                    case LyricsStyle.AuroraKaraoke: dy=Math.Sin(t*1.1)*2*intensity+10*incoming;break;
                    case LyricsStyle.VelvetCinema: dy=4*incoming;scale=1+.025*incoming;break;
                    case LyricsStyle.EchoType: dx=22*incoming;break;
                    case LyricsStyle.OrbitVerse: dx=Math.Cos(t*.8)*5*intensity;dy=Math.Sin(t*.8)*5*intensity;angle=Math.Sin(t*.7)*.8*intensity*rotation;break;
                    case LyricsStyle.PrismCascade: dx=18*incoming;dy=8*incoming;break;
                    case LyricsStyle.Typewriter: break;
                    case LyricsStyle.FocusFlow: dy=0;break;
                    case LyricsStyle.PulseTypography: scale=1+.085*bass*intensity;dy=-5*bass*intensity;break;
                    case LyricsStyle.HorizonScroll: dy=(28*incoming-lineProgress*20)*intensity;break;
                    case LyricsStyle.MotionDepth: scale=1+.035*bass*intensity-.055*incoming;angle=-2.5*incoming*rotation;skew=9*incoming;dx=20*incoming;break;
                    case LyricsStyle.MotionGraphicsPro: dx=-10*incoming;dy=11*incoming;angle=.8*incoming*rotation;break;
                    case LyricsStyle.ConversationPro: dx=(lineIndex%2==0?1:-1)*34*incoming;scale=1-.045*incoming;break;
                    case LyricsStyle.SemanticEmoji: dy=17*incoming+Math.Sin(t*.6)*2*intensity;break;
                    case LyricsStyle.Liquid3D: skew=Math.Sin(t*.55)*2.4*intensity+5*incoming;scale=1-.04*incoming;break;
                    case LyricsStyle.ParticleVerse: scale=1-.08*incoming;dy=12*incoming;break;
                }
                double h=line.Height;
                double previousHeight=History&&previousLayout!=null?previousLayout.Height+(style==LyricsStyle.FloatingCards?35:Conversation?22:14):0;
                double nextGap=Conversation?36:26;
                double nextHeight=settings.ShowNextLyric&&nextLayout!=null?nextLayout.Height+nextGap:0;
                double symbolHeight=settings.EnableDecorations&&symbolText!=null?symbolText.Height+20:0;
                double margin=Math.Min(28,Math.Min(Width,Height)*.045);
                double contextWidth=Math.Max(contentWidth,Math.Max(previousHeight>0?previousLayout?.Main.MaxTextWidth??0:0,
                    nextHeight>0?nextLayout?.Main.MaxTextWidth??0:0));
                double extra=(contextWidth-contentWidth)*.5;
                double leftLim=Math.Min(Math.Max(style==LyricsStyle.DynamicIsland?50:margin,margin+extra),Math.Max(0,(Width-contentWidth)*.5));
                double rightLim=Math.Max(leftLim,Width-contentWidth-leftLim);
                double topLim=margin+previousHeight+symbolHeight;
                double bottomLim=Math.Max(topLim,Height-h-nextHeight-margin);
                double x=Math.Clamp(Unit(settings.PositionX)*Width-contentWidth/2,leftLim,rightLim);
                if(Conversation) x=Math.Clamp(x+(lineIndex%2==0?1:-1)*Math.Min(36,(rightLim-leftLim)*.20),leftLim,rightLim);
                double y=Math.Clamp(Unit(settings.PositionY)*Height-h/2,topLim,bottomLim);
                Matrix m=Matrix.Identity;
                m.ScaleAt(scale,scale,contentWidth*.5,h*.5);
                // Affine perspective-like tilt + cached layered extrusion, not a
                // mesh-based 3D scene; avoids a second GPU render surface.
                if(skew!=0) m.Skew(skew,0);
                m.RotateAt(angle,contentWidth*.5,h*.5);
                m.Translate(x+dx,y+dy);
                movement.Matrix=m;
                dc.PushOpacity(opacity);dc.PushTransform(movement);
                if(previousHeight>0 && previousLayout!=null)
                {
                    Point location=new Point((contentWidth-previousLayout.Main.MaxTextWidth)*.5+(Conversation?(lineIndex%2==0?-18:18):0),style==LyricsStyle.FocusFlow?-previousHeight*e:-previousHeight);
                    if(Conversation) DrawConversationCard(dc,previousLayout,location,lineIndex%2!=0,.57);
                    else {
                        dc.PushOpacity(style==LyricsStyle.FocusFlow?1-.56*e:style==LyricsStyle.HorizonScroll ? .22+.18*(1-lineProgress):.44);
                        if(style==LyricsStyle.FloatingCards&&settings.EnableDecorations)
                            dc.DrawRoundedRectangle(panel,orbitPen,new Rect(location.X-12,location.Y-8,previousLayout.Main.MaxTextWidth+24,previousLayout.Height+16),13,13);
                        dc.DrawText(previousLayout.Main,location);dc.Pop();
                    }
                }
                else if(style!=LyricsStyle.Constellation && animateEntrance && previousLayout!=null && e<1 && settings.EnableAnimations)
                {
                    // Short crossfade of the real prior line, never fabricated.
                    dc.PushOpacity((1-e)*.42);dc.DrawText(previousLayout.Main,new Point((contentWidth-previousLayout.Main.MaxTextWidth)*.5,-previousLayout.Height-13-8*e));dc.Pop();
                }
                if(style==LyricsStyle.EchoType && settings.EnableDecorations)
                {
                    for(int copy=3;copy>=1;copy--)
                    {
                        double trail=(5+8*(1-e)+3*Math.Sin(t*.9))*copy*Math.Max(.35,intensity);
                        dc.PushOpacity(.20/copy);dc.DrawText(line.AccentText,new Point(-trail,copy*2));dc.Pop();
                    }
                }
                dc.PushOpacity(style==LyricsStyle.FocusFlow&&previousHeight>0?e:.28+.72*e);
                if(style==LyricsStyle.FocusFlow){focusShift.Y=Math.Min(24,h*.35)*(1-e);dc.PushTransform(focusShift); }
                if(Conversation)
                {
                    DrawConversationCard(dc,line,Origin,lineIndex%2==0,1);
                }
                else
                {
                    DrawDecorations(dc,h,intensity);
                    bool revealOnly=style==LyricsStyle.Typewriter;
                    bool stagger=Staggered&&e<1&&intensity>0&&line.StaggerClips.Length>0;
                    bool animateMask=!stagger&&(style==LyricsStyle.MotionGraphicsPro||style==LyricsStyle.Cinematic||style==LyricsStyle.NeonCyberpunk)&&e<1&&settings.EnableAnimations;
                    if(animateMask)
                    {
                        entranceClip.Rect=style==LyricsStyle.Cinematic?
                            new Rect(-12,(h+20)*(1-e)*.5-10,contentWidth+24,Math.Max(1,(h+20)*e)):
                            new Rect(-10,-10,Math.Max(1,(contentWidth+20)*(.12+.88*e)),h+20);
                        dc.PushClip(entranceClip);
                    }
                    if(stagger) DrawStaggered(dc,line,e,intensity);
                    else
                    {
                    DrawDepth(dc,line,intensity);
                    if(!revealOnly && (style is not (LyricsStyle.Minimalist or LyricsStyle.VelvetCinema or LyricsStyle.Cinematic or LyricsStyle.RomanticAesthetic or LyricsStyle.Karaoke)) && settings.EnableGlow && settings.GlowIntensity>0)
                    {
                        dc.PushOpacity(AdaptiveQualityEngine.GlowMultiplier);
                        dc.DrawGeometry(null,softGlowPen,line.Ink);dc.DrawGeometry(null,glowPen,line.Ink);dc.Pop();
                    }
                    if(!revealOnly)
                    {
                        // Fine contrast stroke, not a filled screen backdrop.
                        if(style!=LyricsStyle.Minimalist&&style!=LyricsStyle.KineticCollage) dc.DrawGeometry(null,contrastPen,line.Ink);
                        if(style==LyricsStyle.Liquid3D||style==LyricsStyle.NeonCyberpunk) dc.DrawGeometry(accentFill,borderPen,line.Ink);
                        else if(style==LyricsStyle.KineticCollage)DrawCollage(dc,line,intensity);
                        else dc.DrawText(line.Main,Origin);
                    }
                    if(revealOnly||Words&&style!=LyricsStyle.KineticCollage) DrawHighlight(dc,line,revealOnly);
                    if(style!=LyricsStyle.KineticCollage)DrawActiveAccent(dc,line,intensity);
                    }
                    if(animateMask)dc.Pop();
                }
                if(style==LyricsStyle.FocusFlow)dc.Pop();
                dc.Pop();
                if(nextHeight>0&&nextLayout!=null)
                {
                    // Preview the actual next line in a subdued weight.
                    dc.PushOpacity(style==LyricsStyle.HorizonScroll ? .38+.34*lineProgress : .60);
                    dc.DrawText(nextLayout.Main,new Point((contentWidth-nextLayout.Main.MaxTextWidth)*.5,h+(Conversation?34:26)));dc.Pop();
                }
                dc.Pop();dc.Pop();
            }
        }
    }
}
