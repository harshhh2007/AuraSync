
using System;
using System.Windows.Media;

namespace AuraSync
{
    public class MusicInfo
    {
        public string Title { get; set; } = "";

        public string Artist { get; set; } = "";

        public string Album { get; set; } = "";

        public string Source { get; set; } = "";

        public bool IsPlaying { get; set; }

        public TimeSpan Position { get; set; }

        public TimeSpan Duration { get; set; }

        public Color ThemeColor { get; set; } =
            Color.FromRgb(255, 52, 105);
    }
}
