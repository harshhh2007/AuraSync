using System.Collections.Generic;
using System.Windows.Media;

namespace AuraSync
{
    public enum SceneLayout
    {
        Centered,
        Stacked,
        Scattered,
        Orbital,
        Connected,
        Diagonal,
        Wave,
        Floating,
        Widget,
        Conversation
    }

    public enum SceneObjectType
    {
        Typography,
        Heart,
        BrokenHeart,
        Star,
        Moon,
        Sun,
        Cloud,
        Rain,
        Flame,
        Wave,
        MapRoute,
        LocationPin,
        MessageBubble,
        PhoneWidget,
        Clock,
        MemoryCard,
        AudioWave,
        MusicNote,
        Flower,
        Wing,
        Lightning,
        Particle,
        ConnectionLine,
        ProgressBar,
        GlowRing,
        AbstractShape
    }

    public enum SceneMotion
    {
        None,
        Fade,
        Spring,
        Float,
        Flow,
        Orbit,
        Fall,
        Rise,
        Fly,
        Shake,
        Pulse,
        Shatter,
        Burn,
        Expand,
        Contract,
        Draw,
        Typewriter,
        Dissolve,
        Burst
    }

    public enum SceneTransition
    {
        CrossFade,
        Slide,
        Morph,
        Zoom,
        Dissolve,
        Scatter,
        Impact,
        Continue
    }

    public enum TypographyTreatment
    {
        Normal,
        Elegant,
        Bold,
        Outline,
        Handwritten,
        Cinematic,
        Glowing,
        Mixed,
        Minimal
    }

    public sealed class SceneWordPlan
    {
        public string Text { get; set; } = "";

        public int Index { get; set; }

        public double X { get; set; } = 0.5;

        public double Y { get; set; } = 0.5;

        public double Scale { get; set; } = 1;

        public double Rotation { get; set; }

        public double Importance { get; set; }

        public bool IsEmphasized { get; set; }

        public string FontFamily { get; set; }
            = "Segoe UI";

        public TypographyTreatment Treatment
        {
            get; set;
        } = TypographyTreatment.Normal;

        public SceneMotion EntranceMotion
        {
            get; set;
        } = SceneMotion.Fade;

        public Color Color { get; set; }
            = Colors.White;

        public double RevealDelayMilliseconds
        {
            get; set;
        }

        public double RevealDurationMilliseconds
        {
            get; set;
        } = 400;
    }

    public sealed class SceneObjectPlan
    {
        public string Id { get; set; } = "";

        public SceneObjectType Type { get; set; }

        public SceneMotion Motion { get; set; }

        public double X { get; set; } = 0.5;

        public double Y { get; set; } = 0.5;

        public double Width { get; set; } = 0.15;

        public double Height { get; set; } = 0.15;

        public double Rotation { get; set; }

        public double Opacity { get; set; } = 1;

        public double Scale { get; set; } = 1;

        public double Glow { get; set; }

        public double DelayMilliseconds
        {
            get; set;
        }

        public double DurationMilliseconds
        {
            get; set;
        } = 500;

        public bool ReactToBeat { get; set; }

        public bool Persistent { get; set; }

        public int LinkedWordIndex
        {
            get; set;
        } = -1;

        public Color Color { get; set; }
            = Colors.White;

        public Color SecondaryColor { get; set; }
            = Colors.White;
    }

    public sealed class AnimationScenePlan
    {
        public string SceneId { get; set; } = "";

        public string Lyric { get; set; } = "";

        public int LineIndex { get; set; } = -1;

        public int Seed { get; set; }

        public SceneLayout Layout { get; set; }

        public SceneTransition Transition
        {
            get; set;
        }

        public LyricEmotion Emotion { get; set; }

        public VisualConcept Concept { get; set; }

        public LyricAction Action { get; set; }

        public MusicMood Mood { get; set; }

        public double Energy { get; set; }

        public double BPM { get; set; }

        public double AnimationSpeed
        {
            get; set;
        } = 1;

        public double AnimationIntensity
        {
            get; set;
        } = 1;

        public double MovementDistance
        {
            get; set;
        } = 40;

        public double GlowIntensity
        {
            get; set;
        }

        public double ParticleIntensity
        {
            get; set;
        }

        public double TransitionMilliseconds
        {
            get; set;
        } = 500;

        public double DurationMilliseconds
        {
            get; set;
        } = 3000;

        public int ParticleCount { get; set; }

        public bool ContinuePreviousScene
        {
            get; set;
        }

        public bool ReactToBeats
        {
            get; set;
        } = true;

        public Color PrimaryColor { get; set; }
            = Colors.White;

        public Color SecondaryColor { get; set; }
            = Colors.White;

        public Color TextColor { get; set; }
            = Colors.White;

        public List<SceneWordPlan> Words
        {
            get; set;
        } = new();

        public List<SceneObjectPlan> Objects
        {
            get; set;
        } = new();
    }
}