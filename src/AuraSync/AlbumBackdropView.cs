using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuraSync;

internal enum AlbumBackgroundMode { SolidBlack, MusicCover, CenteredAlbum, MusicCoverOnly, CenteredAlbumOnly }

internal static class AlbumBackgroundModes
{
    internal static bool IsCoverOnly(this AlbumBackgroundMode mode) =>
        mode is AlbumBackgroundMode.MusicCoverOnly or AlbumBackgroundMode.CenteredAlbumOnly;
    internal static bool IsCentered(this AlbumBackgroundMode mode) =>
        mode is AlbumBackgroundMode.CenteredAlbum or AlbumBackgroundMode.CenteredAlbumOnly;
}

/// <summary>Static retained composition. The backdrop window alone controls transparency.</summary>
internal sealed class AlbumBackdropView : FrameworkElement
{
    internal const double LyricsBandStart = .62;
    private AlbumBackgroundMode mode;
    private BitmapSource? artwork;
    private AlbumArtworkPalette? palette;
    private string title = "", artist = "";
    private Brush fullCover = Brushes.Black, ambient = Brushes.Black;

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
        title = nextTitle; artist = nextArtist;
        fullCover = Brushes.Black;
        if (artwork != null && !mode.IsCentered() && mode != AlbumBackgroundMode.SolidBlack)
        {
            var image = new ImageBrush(artwork)
            {
                Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center,
                Opacity = mode.IsCoverOnly() ? 1 : .58
            };
            image.Freeze(); fullCover = image;
        }
        Color a = palette == null ? Color.FromRgb(24, 25, 29) : AlbumArtworkPalette.Mix(Colors.Black, palette.Primary, .52);
        Color b = palette == null ? Color.FromRgb(12, 13, 17) : AlbumArtworkPalette.Mix(Colors.Black, palette.Secondary, .26);
        Color c = palette == null ? Color.FromRgb(6, 7, 10) : AlbumArtworkPalette.Mix(Colors.Black, palette.Tertiary, .12);
        var gradient = new LinearGradientBrush { StartPoint = new Point(.07, 0), EndPoint = new Point(.93, 1) };
        gradient.GradientStops.Add(new GradientStop(a, 0));
        gradient.GradientStops.Add(new GradientStop(b, .56));
        gradient.GradientStops.Add(new GradientStop(c, 1));
        gradient.Freeze(); ambient = gradient;
        InvalidateVisual();
        return true;
    }

    private static FormattedText Text(string text, double size, FontWeight weight, Brush brush, double limit, double dpi)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, dpi)
        {
            MaxTextWidth = Math.Max(1, limit), MaxLineCount = 1, TextTrimming = TextTrimming.CharacterEllipsis,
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
        if (!mode.IsCentered())
        {
            dc.DrawRectangle(fullCover, null, screen);
            return;
        }
        dc.DrawRectangle(ambient, null, screen);
        // With lyrics present, reserve a lower band; album-only centers the entire group.
        double zoneHeight = mode.IsCoverOnly() ? h : h * LyricsBandStart;
        if (zoneHeight < 20) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        double textLimit = Math.Max(1, w * .84);
        double titleSize = Math.Clamp(zoneHeight * .052, 12, 36);
        double artistSize = Math.Clamp(titleSize * .63, 10, 22);
        var primary = Text(string.IsNullOrWhiteSpace(title) ? "Unknown track" : title, titleSize, FontWeights.SemiBold, Brushes.White, textLimit, dpi.PixelsPerDip);
        var secondary = Text(string.IsNullOrWhiteSpace(artist) ? "Unknown artist" : artist, artistSize, FontWeights.Normal, Brushes.Gainsboro, textLimit, dpi.PixelsPerDip);
        double gap = Math.Clamp(zoneHeight * .025, 6, 18);
        double meta = primary.Height + secondary.Height + gap + 4;
        double square = Math.Max(0, Math.Min(Math.Min(w * .60, zoneHeight * .70), zoneHeight - meta - 2 * gap));
        // Never enlarge the supplied album bitmap beyond native pixels in this layout.
        if (artwork != null)
            square = Math.Min(square, Math.Min(artwork.PixelWidth / Math.Max(1, dpi.DpiScaleX), artwork.PixelHeight / Math.Max(1, dpi.DpiScaleY)));
        if (square < 1) square = 0;
        double group = square + meta;
        double y = Math.Max(0, (zoneHeight - group) * .5);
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
                dc.DrawImage(artwork, new Rect(x + (square - iw) * .5, y + (square - ih) * .5, iw, ih));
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
