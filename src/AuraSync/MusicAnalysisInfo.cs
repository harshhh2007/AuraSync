namespace AuraSync
{
    public class MusicAnalysisInfo
    {
        public string Title
        {
            get;
            set;
        } = "";

        public string Artist
        {
            get;
            set;
        } = "";

        public string Genre
        {
            get;
            set;
        } = "";

        public double BPM
        {
            get;
            set;
        }

        public double Energy
        {
            get;
            set;
        }

        public double Bass
        {
            get;
            set;
        }

        public double Mid
        {
            get;
            set;
        }

        public double Treble
        {
            get;
            set;
        }

        public double BeatStrength
        {
            get;
            set;
        }

        public bool IsPlaying
        {
            get;
            set;
        }
    }
}