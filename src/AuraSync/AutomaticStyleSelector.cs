using System;

namespace AuraSync
{
    public class AutomaticStyleSelector
    {
        public LyricsStyle SelectStyle(
            MusicAnalysisInfo music)
        {
            string genre =
                music.Genre.ToLowerInvariant();

            double bpm = music.BPM;

            double energy =
                Math.Clamp(music.Energy, 0, 1);

            double bass =
                Math.Clamp(music.Bass, 0, 1);

            double treble =
                Math.Clamp(music.Treble, 0, 1);

            // Genre-based selection

            if (genre.Contains("hip hop") ||
                genre.Contains("hip-hop") ||
                genre.Contains("rap") ||
                genre.Contains("trap"))
            {
                return LyricsStyle.HipHop;
            }

            if (genre.Contains("electronic") ||
                genre.Contains("techno") ||
                genre.Contains("edm") ||
                genre.Contains("dubstep"))
            {
                return LyricsStyle.NeonCyberpunk;
            }

            if (genre.Contains("lofi") ||
                genre.Contains("lo-fi") ||
                genre.Contains("chill"))
            {
                return LyricsStyle.DreamyLofi;
            }

            if (genre.Contains("romantic") ||
                genre.Contains("love"))
            {
                return LyricsStyle.RomanticAesthetic;
            }

            if (genre.Contains("classical") ||
                genre.Contains("soundtrack") ||
                genre.Contains("orchestral"))
            {
                return LyricsStyle.Cinematic;
            }

            if (genre.Contains("ambient"))
            {
                return LyricsStyle.Constellation;
            }

            if (genre.Contains("pop"))
            {
                return LyricsStyle.DynamicIsland;
            }

            // Audio-based selection

            if (energy > 0.75 &&
                bass > 0.65)
            {
                return LyricsStyle.HipHop;
            }

            if (bpm >= 140 &&
                energy > 0.55)
            {
                return LyricsStyle.NeonCyberpunk;
            }

            if (energy > 0.65 &&
                treble > 0.55)
            {
                return LyricsStyle.KineticCollage;
            }

            if (energy < 0.25)
            {
                return LyricsStyle.DreamyLofi;
            }

            if (bpm > 0 &&
                bpm < 80)
            {
                return LyricsStyle.Constellation;
            }

            if (energy > 0.45 &&
                energy < 0.75)
            {
                return LyricsStyle.DynamicIsland;
            }

            if (bpm >= 80 &&
                bpm <= 110)
            {
                return LyricsStyle.RomanticAesthetic;
            }

            return LyricsStyle.Cinematic;
        }
    }
}