using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuraSync;

internal enum AlbumBackgroundMode { SolidBlack, MusicCover, CenteredAlbum, MusicCoverOnly, CenteredAlbumOnly, AlbumGradient, LiquidAlbumFlow, AtmosphericAura, LiquidChrome, FloatingAlbum, LivingUniverse, AnalogCinema, StudioBackground }

internal static class AlbumBackgroundModes
{
    internal static bool IsCoverOnly(this AlbumBackgroundMode mode) =>
        mode is AlbumBackgroundMode.MusicCoverOnly or AlbumBackgroundMode.CenteredAlbumOnly;
    internal static bool IsCentered(this AlbumBackgroundMode mode) =>
        mode is AlbumBackgroundMode.CenteredAlbum or AlbumBackgroundMode.CenteredAlbumOnly or AlbumBackgroundMode.FloatingAlbum;
    internal static bool IsCinematic(this AlbumBackgroundMode mode) =>
        mode is AlbumBackgroundMode.LiquidAlbumFlow or AlbumBackgroundMode.AtmosphericAura or AlbumBackgroundMode.LiquidChrome
            or AlbumBackgroundMode.FloatingAlbum or AlbumBackgroundMode.LivingUniverse or AlbumBackgroundMode.AnalogCinema or AlbumBackgroundMode.StudioBackground;
}

/// <summary>Static retained composition. The backdrop window alone controls transparency.</summary>
internal sealed class AlbumBackdropView : FrameworkElement
{
    internal const double LyricsBandStart = .62;
    private AlbumBackgroundMode mode;
    private BitmapSource? artwork;
    private AlbumArtworkPalette? palette;
    private string title = "", artist = "";
    private Brush ambient = Brushes.Black, albumGradient = Brushes.Black;
    private readonly CinematicBackdropMotion cinema = new();
    private FormattedText? cachedTitle, cachedArtist;
    private double cachedTextLimit, cachedTitleSize, cachedArtistSize, cachedDpi;

    internal AlbumBackdropView()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);
    }

    internal bool SetScene(AlbumBackgroundMode nextMode, BitmapSource? nextArtwork,
        AlbumArtworkPalette? nextPalette, string nextTitle, string nextArtist)
    {
        if (mode == nextMode && ReferenceEquals(artwork, nextArtwork) &&
            ReferenceEquals(palette, nextPalette) && title == nextTitle && artist == nextArtist) return false;
        mode = nextMode; artwork = nextArtwork; palette = nextPalette;
        cinema.SetPalette(palette); cinema.Suspend();
        if (title != nextTitle || artist != nextArtist) { cachedTitle = null; cachedArtist = null; }
        title = nextTitle; artist = nextArtist;
        Color a = palette == null ? Color.FromRgb(24, 25, 29) : AlbumArtworkPalette.Mix(Colors.Black, palette.Primary, .52);
        Color b = palette == null ? Color.FromRgb(12, 13, 17) : AlbumArtworkPalette.Mix(Colors.Black, palette.Secondary, .26);
        Color c = palette == null ? Color.FromRgb(6, 7, 10) : AlbumArtworkPalette.Mix(Colors.Black, palette.Tertiary, .12);
        var gradient = new LinearGradientBrush { StartPoint = new Point(.07, 0), EndPoint = new Point(.93, 1) };
        gradient.GradientStops.Add(new GradientStop(a, 0));
        gradient.GradientStops.Add(new GradientStop(b, .56));
        gradient.GradientStops.Add(new GradientStop(c, 1));
        gradient.Freeze(); ambient = gradient;

        // Palette-only backdrop: exact same sampled hue family as edge and lyrics,
        // with dark tonal variants for readable text. There is no underlying image.
        if (palette == null) albumGradient = Brushes.Black;
        else
        {
            var theme = new LinearGradientBrush
            {
                StartPoint = new Point(.06, .03), EndPoint = new Point(.96, .97),
                ColorInterpolationMode = ColorInterpolationMode.SRgbLinearInterpolation
            };
            theme.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(Colors.Black, palette.Primary, .78), 0));
            theme.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(Colors.Black, palette.Primary, .40), .38));
            theme.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(Colors.Black, palette.Secondary, .34), .56));
            theme.GradientStops.Add(new GradientStop(AlbumArtworkPalette.Mix(Colors.Black, palette.Tertiary, .62), 1));
            theme.Freeze(); albumGradient = theme;
        }
        InvalidateVisual();
        return true;
    }

    internal void Advance(bool animate,double strength,double speed,MusicAnalysisInfo audio)
    {
        if (mode.IsCinematic() && cinema.Advance(animate,strength,speed,audio)) InvalidateVisual();
    }
    internal void SuspendMotion() => cinema.Suspend();

    private static FormattedText Text(string text, double size, FontWeight weight, Brush brush, double limit, double dpi)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, dpi)
        {
            MaxTextWidth = Math.Max(1, limit), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };
        return formatted;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w < 4 || h < 4) return;
        var screen = new Rect(0, 0, w, h);
        dc.DrawRectangle(Brushes.Black, null, screen);
        if (mode == AlbumBackgroundMode.SolidBlack) return;
        if (mode == AlbumBackgroundMode.AlbumGradient)
        {
            dc.DrawRectangle(albumGradient, null, screen);
            return;
        }
        if (mode.IsCinematic() && !mode.IsCentered())
        {
            dc.DrawRectangle(ambient, null, screen);
            cinema.Draw(dc,mode,w,h);
            return;
        }
        if (!mode.IsCentered())
        {
            // Render the original image, never a dimmed/cropped wallpaper or a
            // palette sampling thumbnail. Fit to physical pixels without upscaling.
            // Album colors fill the unused screen space instead of stretching art.
            dc.DrawRectangle(ambient, null, screen);
            if (artwork != null)
            {
                var pixels = VisualTreeHelper.GetDpi(this);
                double dx = Math.Max(.01, pixels.DpiScaleX), dy = Math.Max(.01, pixels.DpiScaleY);
                double scale = Math.Min(1, Math.Min(w * dx / artwork.PixelWidth, h * dy / artwork.PixelHeight));
                double iw = artwork.PixelWidth * scale / dx, ih = artwork.PixelHeight * scale / dy;
                double coverX = Math.Max(0, Math.Round((w - iw) * dx * .5) / dx);
                double coverY = Math.Max(0, Math.Round((h - ih) * dy * .5) / dy);
                dc.DrawImage(artwork, new Rect(coverX, coverY, iw, ih));
            }
            return;
        }
        dc.DrawRectangle(ambient, null, screen);
        if (mode == AlbumBackgroundMode.FloatingAlbum) cinema.Draw(dc,mode,w,h);
        // With lyrics present, reserve a lower band; album-only centers the entire group.
        double zoneHeight = mode.IsCoverOnly() ? h : h * LyricsBandStart;
        if (zoneHeight < 20) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        double textLimit = Math.Max(1, w * .84);
        double titleSize = Math.Clamp(zoneHeight * .052, 12, 36);
        double artistSize = Math.Clamp(titleSize * .63, 10, 22);
        // Floating Album redraws at runtime; shape metadata only when its text,
        // viewport or DPI changes rather than creating FormattedText every frame.
        if (cachedTitle == null || cachedArtist == null || cachedTextLimit != textLimit ||
            cachedTitleSize != titleSize || cachedArtistSize != artistSize || cachedDpi != dpi.PixelsPerDip)
        {
            cachedTitle = Text(string.IsNullOrWhiteSpace(title) ? "Unknown track" : title, titleSize, FontWeights.SemiBold, Brushes.White, textLimit, dpi.PixelsPerDip);
            cachedArtist = Text(string.IsNullOrWhiteSpace(artist) ? "Unknown artist" : artist, artistSize, FontWeights.Normal, Brushes.Gainsboro, textLimit, dpi.PixelsPerDip);
            cachedTextLimit = textLimit; cachedTitleSize = titleSize; cachedArtistSize = artistSize; cachedDpi = dpi.PixelsPerDip;
        }
        var primary = cachedTitle!;
        var secondary = cachedArtist!;
        double gap = Math.Clamp(zoneHeight * .025, 6, 18);
        double meta = primary.Height + secondary.Height + gap + 4;
        double square = Math.Max(0, Math.Min(Math.Min(w * .60, zoneHeight * .70), zoneHeight - meta - 2 * gap));
        // Never enlarge the supplied album bitmap beyond native pixels in this layout.
        if (artwork != null)
            square = Math.Min(square, Math.Min(artwork.PixelWidth / Math.Max(1, dpi.DpiScaleX), artwork.PixelHeight / Math.Max(1, dpi.DpiScaleY)));
        if (square < 1) square = 0;
        double group = square + meta;
        double y = Math.Max(0, (zoneHeight - group) * .5);
        double floatOffset = mode == AlbumBackgroundMode.FloatingAlbum ? cinema.FloatOffset(zoneHeight) : 0;
        y = Math.Clamp(y + floatOffset,0,Math.Max(0,zoneHeight-group));
        if (square > 0)
        {
            double x = (w - square) * .5;
            var box = new Rect(x, y, square, square);
            dc.DrawRectangle(Brushes.Black, null, box);
            if (artwork != null)
            {
                double aspect = artwork.PixelWidth / (double)artwork.PixelHeight;
                double iw = aspect >= 1 ? square : square * aspect;
                double ih = aspect >= 1 ? square / aspect : square;
                // No interpolation from a blurred backdrop: draw the original frozen bitmap directly.
                Rect imageRect = new(x + (square - iw) * .5, y + (square - ih) * .5, iw, ih);
                dc.DrawImage(artwork, imageRect);
                if (mode == AlbumBackgroundMode.FloatingAlbum && gap > 1)
                {
                    dc.PushClip(new RectangleGeometry(new Rect(x,y+square,square,Math.Min(gap*.72,ih))));
                    dc.PushOpacity(.12);
                    dc.PushTransform(new MatrixTransform(1,0,0,-1,0,2*(y+square)));
                    dc.DrawImage(artwork,imageRect);
                    dc.Pop();dc.Pop();dc.Pop();
                }
            }
            else
            {
                var mark = Text("Artwork unavailable", Math.Clamp(square * .065, 9, 18), FontWeights.Normal,
                    Brushes.Gainsboro, square * .9, dpi.PixelsPerDip);
                dc.DrawText(mark, new Point(x + square * .05, y + (square - mark.Height) * .5));
            }
        }
        double textX = (w - textLimit) * .5;
        double textY = y + square + gap;
        dc.DrawText(primary, new Point(textX, textY));
        dc.DrawText(secondary, new Point(textX, textY + primary.Height + 4));
    }
}
