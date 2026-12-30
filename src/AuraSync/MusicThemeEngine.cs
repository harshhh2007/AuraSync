
using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuraSync
{
    public class MusicThemeEngine
    {
        public static Color DefaultColor =>
            Color.FromRgb(255, 52, 105);

        public Color ExtractColor(BitmapSource? artwork)
        {
            if (artwork == null)
                return DefaultColor;

            double scale = Math.Min(
                1.0,
                64.0 / Math.Max(
                    artwork.PixelWidth,
                    artwork.PixelHeight));

            var resized = new TransformedBitmap(
                artwork,
                new ScaleTransform(scale, scale));

            var bitmap = new FormatConvertedBitmap(
                resized,
                PixelFormats.Bgra32,
                null,
                0);

            int width = bitmap.PixelWidth;
            int height = bitmap.PixelHeight;

            int stride = width * 4;

            byte[] pixels =
                new byte[stride * height];

            bitmap.CopyPixels(pixels, stride, 0);

            var colors =
                new Dictionary<int, double>();

            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte b = pixels[i];
                byte g = pixels[i + 1];
                byte r = pixels[i + 2];
                byte a = pixels[i + 3];

                if (a < 128)
                    continue;

                double max = Math.Max(
                    r, Math.Max(g, b));

                double min = Math.Min(
                    r, Math.Min(g, b));

                double saturation = max == 0
                    ? 0
                    : (max - min) / max;

                if (max < 45 ||
                    saturation < 0.20)
                {
                    continue;
                }

                int key =
                    ((r / 32) << 6) |
                    ((g / 32) << 3) |
                    (b / 32);

                double weight =
                    saturation * saturation *
                    (0.5 + max / 255.0);

                if (colors.ContainsKey(key))
                    colors[key] += weight;
                else
                    colors[key] = weight;
            }

            if (colors.Count == 0)
                return DefaultColor;

            int bestKey = 0;

            double bestScore = -1;

            foreach (var item in colors)
            {
                if (item.Value > bestScore)
                {
                    bestScore = item.Value;
                    bestKey = item.Key;
                }
            }

            byte red =
                (byte)(((bestKey >> 6) & 7) * 32 + 16);

            byte green =
                (byte)(((bestKey >> 3) & 7) * 32 + 16);

            byte blue =
                (byte)((bestKey & 7) * 32 + 16);

            return Brighten(
                Color.FromRgb(red, green, blue));
        }

        private Color Brighten(Color color)
        {
            double max = Math.Max(
                color.R,
                Math.Max(color.G, color.B));

            if (max == 0)
                return DefaultColor;

            double multiplier = 255.0 / max;

            return Color.FromRgb(
                (byte)Math.Clamp(
                    color.R * multiplier, 0, 255),

                (byte)Math.Clamp(
                    color.G * multiplier, 0, 255),

                (byte)Math.Clamp(
                    color.B * multiplier, 0, 255));
        }
    }
}
