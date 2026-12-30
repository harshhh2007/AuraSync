using System.Collections.Generic;

namespace AuraSync
{
    public enum LyricEmotion
    {
        Neutral,
        Romantic,
        Happy,
        Sad,
        Heartbreak,
        Angry,
        Energetic,
        Dreamy,
        Lonely,
        Hopeful,
        Nostalgic,
        Mysterious
    }

    public enum VisualConcept
    {
        Abstract,
        Heart,
        BrokenHeart,
        Stars,
        Moon,
        Sun,
        Sky,
        Rain,
        Fire,
        Ocean,
        Travel,
        Location,
        Message,
        PhoneCall,
        Time,
        Memories,
        Music,
        Dance,
        Dreams,
        Darkness,
        Light,
        Tears,
        Flowers,
        Wings,
        Lightning,
        Celebration
    }

    public enum LyricAction
    {
        None,
        Falling,
        Rising,
        Flying,
        Running,
        Walking,
        Breaking,
        Burning,
        Floating,
        Dancing,
        Searching,
        Waiting,
        Calling,
        Crying,
        Fading,
        Exploding,
        Connecting,
        Growing
    }

    public class AnalyzedLyricWord
    {
        public string Text { get; set; } = "";

        public int Index { get; set; }

        public double Importance { get; set; }

        public bool IsEmphasized { get; set; }

        public VisualConcept Concept { get; set; }
            = VisualConcept.Abstract;

        public LyricAction Action { get; set; }
            = LyricAction.None;
    }

    public class LyricAnalysisResult
    {
        public string Text { get; set; } = "";

        public LyricEmotion Emotion { get; set; }
            = LyricEmotion.Neutral;

        public VisualConcept PrimaryConcept { get; set; }
            = VisualConcept.Abstract;

        public LyricAction PrimaryAction { get; set; }
            = LyricAction.None;

        public double EmotionalIntensity { get; set; }

        public double Confidence { get; set; }

        public bool IsQuestion { get; set; }

        public bool IsExclamation { get; set; }

        public bool IsRepeated { get; set; }

        public List<VisualConcept> Concepts { get; set; }
            = new();

        public List<LyricAction> Actions { get; set; }
            = new();

        public List<AnalyzedLyricWord> Words { get; set; }
            = new();

        public Dictionary<LyricEmotion, double>
            EmotionScores { get; set; } = new();
    }
}