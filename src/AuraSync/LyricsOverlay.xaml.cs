using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace AuraSync
{
    public partial class LyricsOverlay : Window
    {
        private const int GWL_EXSTYLE = -20;

        private const int WS_EX_TRANSPARENT =
            0x00000020;

        private const int WS_EX_NOACTIVATE =
            0x08000000;

        private const int WS_EX_TOOLWINDOW =
            0x00000080;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(
            IntPtr hWnd,
            int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(
            IntPtr hWnd,
            int nIndex,
            int dwNewLong);

        private readonly LyricsStyleManager
            styleManager;

        private LyricsStyleSettings
            styleSettings = new();

        private string currentLyric = "";

        private string upcomingLyric = "";

        private bool closed;
        // The background is still a separate click-through desktop layer.
        // The black base, darkened artwork and total transparency are independent.
        private readonly Grid backdrop = new() { Background = Brushes.Black, Opacity = 0, IsHitTestVisible = false };
        private readonly Border coverLayer = new() { Opacity = 0, IsHitTestVisible = false };
        private BitmapSource? backgroundArtwork;
        private bool useMusicCover;

        public void SetBackgroundMode(bool musicCover)
        {
            if (closed || useMusicCover == musicCover) return;
            useMusicCover = musicCover;
            RefreshArtworkLayer();
        }

        public void SetBackgroundArtwork(BitmapSource? artwork)
        {
            if (closed || ReferenceEquals(backgroundArtwork, artwork)) return;
            backgroundArtwork = artwork;
            if (useMusicCover) RefreshArtworkLayer();
        }

        private void RefreshArtworkLayer()
        {
            coverLayer.BeginAnimation(UIElement.OpacityProperty, null);
            coverLayer.Opacity = 0;
            coverLayer.Background = null;
            if (!useMusicCover || backgroundArtwork == null) return;

            var brush = new ImageBrush(backgroundArtwork)
            {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
            brush.Freeze();
            coverLayer.Background = brush;
            // Blend with black underneath for consistent legibility.
            const double imageOpacity = .58;
            coverLayer.Opacity = imageOpacity;
            if (presenting && backgroundTransparency < 100 && styleSettings.EnableAnimations)
            {
                var fade = new DoubleAnimation(0, imageOpacity,
                    new Duration(TimeSpan.FromMilliseconds(280)))
                {
                    FillBehavior = FillBehavior.Stop,
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                coverLayer.BeginAnimation(UIElement.OpacityProperty, fade);
            }
        }
        private double backgroundTransparency = 100;
        private Window? desktopBackdrop;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
            int x, int y, int cx, int cy, uint flags);

        private void ShowDesktopBackdrop()
        {
            if (desktopBackdrop == null)
            {
                desktopBackdrop = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = true,
                    Background = Brushes.Transparent, Content = backdrop, Topmost = false, ShowInTaskbar = false,
                    ShowActivated = false, Focusable = false, ResizeMode = ResizeMode.NoResize,
                    WindowStartupLocation = WindowStartupLocation.Manual, IsHitTestVisible = false
                };
                desktopBackdrop.SourceInitialized += (_, _) =>
                {
                    var hwnd = new WindowInteropHelper(desktopBackdrop).Handle;
                    SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) |
                        WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
                };
            }
            FitBackdrop();
            if (!desktopBackdrop.IsVisible) desktopBackdrop.Show();
            DisplayTarget.Fit(desktopBackdrop);
            SetWindowPos(new WindowInteropHelper(desktopBackdrop).Handle,
                new IntPtr(1), 0, 0, 0, 0, 0x0013); // HWND_BOTTOM, no activation
        }

        private void FitBackdrop()
        {
            if (desktopBackdrop == null) return;
            desktopBackdrop.Left = Left;
            desktopBackdrop.Top = Top;
            desktopBackdrop.Width = Width;
            desktopBackdrop.Height = Height;
            DisplayTarget.Fit(desktopBackdrop);
        }
        private bool presenting;
        private int backdropVersion;

        public void SetBackgroundTransparency(double percent)
        {
            if (closed || !double.IsFinite(percent)) return;
            backgroundTransparency = Math.Clamp(percent, 0, 100);
            if (presenting) FadeBackdrop(1 - backgroundTransparency / 100, false);
        }

        private void FadeBackdrop(double target, bool hideAfter)
        {
            int version = ++backdropVersion;
            if (target > 0) ShowDesktopBackdrop();
            double start = backdrop.Opacity;
            backdrop.BeginAnimation(UIElement.OpacityProperty, null);
            backdrop.Opacity = target;
            if (Math.Abs(start - target) < 0.001 || !styleSettings.EnableAnimations)
            {
                if (target == 0) desktopBackdrop?.Hide();
                if (hideAfter) Hide();
                return;
            }
            var animation = new DoubleAnimation(start, target, new Duration(TimeSpan.FromMilliseconds(220)))
            {
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            animation.Completed += (_, _) =>
            {
                if (closed || version != backdropVersion) return;
                if (target == 0) desktopBackdrop?.Hide();
                if (hideAfter && !presenting) Hide();
            };
            backdrop.BeginAnimation(UIElement.OpacityProperty, animation);
        }

        public void PresentLyrics()
        {
            if (closed || presenting) return;
            presenting = true;
            LyricsCanvas.Visibility = Visibility.Visible;
            if (!IsVisible) Show();
            FadeBackdrop(1 - backgroundTransparency / 100, false);
            UpdateNextLyric();
        }

        public void DismissLyrics(bool immediate = false)
        {
            if (closed || (!presenting && !immediate)) return;
            presenting = false;
            LyricsCanvas.Visibility = Visibility.Hidden;
            NextLyric.Visibility = Visibility.Collapsed;
            if (immediate)
            {
                ++backdropVersion;
                backdrop.BeginAnimation(UIElement.OpacityProperty, null);
                backdrop.Opacity = 0;
                desktopBackdrop?.Hide();
                Hide();
            }
            else FadeBackdrop(0, true);
        }


        private PerformanceDiagnostics? diagnostics;

        public LyricsStyle ActiveStyle =>
            styleManager.ActiveStyle;

        public LyricsSelectionMode SelectionMode =>
            styleSettings.SelectionMode;

        public event Action<LyricsStyle>?
            StyleChanged;

        public LyricsOverlay()
        {
            InitializeComponent();
            Background = Brushes.Transparent;
            RenderOptions.SetBitmapScalingMode(coverLayer, BitmapScalingMode.HighQuality);
            backdrop.Children.Add(coverLayer);

            styleManager =
                new LyricsStyleManager(
                    LyricsCanvas);

            styleManager.StyleChanged +=
                OnStyleChanged;

            styleSettings.SelectionMode =
                LyricsSelectionMode.Manual;

            styleSettings.SelectedStyle =
                LyricsStyle.DynamicIsland;

            styleManager.UpdateSettings(
                styleSettings);

            FitScreen();

            SourceInitialized +=
                Overlay_SourceInitialized;

            Loaded += Overlay_Loaded;

            LyricsCanvas.SizeChanged +=
                LyricsCanvas_SizeChanged;

            SystemEvents.DisplaySettingsChanged +=
                DisplaySettingsChanged;

            Closed += Overlay_Closed;
        }

        private void Overlay_SourceInitialized(
            object? sender,
            EventArgs e)
        {
            IntPtr handle =
                new WindowInteropHelper(this).Handle;

            int extendedStyle =
                GetWindowLong(
                    handle,
                    GWL_EXSTYLE);

            extendedStyle |= WS_EX_TRANSPARENT;

            extendedStyle |= WS_EX_NOACTIVATE;

            extendedStyle |= WS_EX_TOOLWINDOW;

            SetWindowLong(
                handle,
                GWL_EXSTYLE,
                extendedStyle);
        }

        private void Overlay_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            if (closed)
                return;

            diagnostics ??= new PerformanceDiagnostics(LyricsCanvas);
            FitScreen();

            styleManager.Refresh();

            UpdateNextLyric();
        }

        private void LyricsCanvas_SizeChanged(
            object sender,
            SizeChangedEventArgs e)
        {
            if (closed)
                return;

            styleManager.Refresh();

            UpdateNextLyric();
        }

        public void RefreshDisplayTarget() => FitScreen();

        private void FitScreen()
        {
            if (closed)
                return;

            DisplayTarget.Fit(this);
            FitBackdrop();
        }

        private void DisplaySettingsChanged(
            object? sender,
            EventArgs e)
        {
            if (closed)
                return;

            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    if (closed)
                        return;

                    FitScreen();

                    styleManager.Refresh();

                    UpdateNextLyric();
                }));
        }

        public void UpdateLyrics(
            string current,
            string next)
        {
            if (closed)
                return;

            current ??= "";

            next ??= "";

            if (currentLyric == current &&
                upcomingLyric == next)
                return;

            bool animate =
                currentLyric != current;

            currentLyric = current;

            upcomingLyric = next;

            styleManager.Render(
                currentLyric,
                upcomingLyric,
                animate);

            UpdateNextLyric();
        }

        // Phase 12.3:
        // Complete synchronized word timing.

        public void UpdateTiming(
            LyricTimingFrame frame)
        {
            if (closed)
                return;

            styleManager.UpdateTiming(frame);
        }

        public void UpdateStyle(
            Color color,
            double fontSize)
        {
            if (closed)
                return;

            fontSize =
                Math.Clamp(fontSize, 8, 150);

            if (styleSettings.TextColor == color &&
                styleSettings.FontSize == fontSize)
                return;

            styleSettings.TextColor = color;

            styleSettings.FontSize = fontSize;

            styleManager.UpdateSettings(
                styleSettings);

            UpdateNextLyric();
        }

        public void UpdateAccent(Color color)
        {
            if (closed ||
                !styleSettings.UseAutomaticAccent ||
                styleSettings.AccentColor == color)
                return;

            styleSettings.AccentColor = color;

            styleManager.UpdateSettings(
                styleSettings);

            UpdateNextLyric();
        }

        public void UpdateVisualSettings(Action<LyricsStyleSettings> update)
        {
            if (closed) return;
            update(styleSettings);
            styleManager.UpdateSettings(styleSettings);
            UpdateNextLyric();
        }

        public void ApplyStyleSettings(
            LyricsStyleSettings settings)
        {
            if (closed)
                return;

            styleSettings = settings;

            styleManager.UpdateSettings(
                styleSettings);

            UpdateNextLyric();
        }

        public void SelectManualStyle(
            LyricsStyle style)
        {
            if (closed ||
                !styleManager.IsStyleAvailable(style))
                return;

            styleSettings.SelectionMode =
                LyricsSelectionMode.Manual;

            styleSettings.SelectedStyle = style;

            styleManager.SelectManualStyle(style);

            UpdateNextLyric();
        }

        public void EnableAutomaticMode()
        {
            if (closed)
                return;

            styleSettings.SelectionMode =
                LyricsSelectionMode.Automatic;

            styleManager.EnableAutomaticMode();

            UpdateNextLyric();
        }

        public void EnableShuffleMode()
        {
            if (closed)
                return;

            styleSettings.SelectionMode =
                LyricsSelectionMode.Shuffle;

            styleManager.EnableShuffleMode();

            UpdateNextLyric();
        }

        public void EnableFullyGenerativeMode()
        {
            if (closed) return;
            styleSettings.SelectionMode = LyricsSelectionMode.FullyGenerative;
            styleManager.EnableFullyGenerativeMode();
            UpdateNextLyric();
        }

        public void ShuffleNow()
        {
            if (closed || SelectionMode == LyricsSelectionMode.FullyGenerative)
                return;

            styleManager.ShuffleNow();

            UpdateNextLyric();
        }

        public LyricsStyle[] GetAvailableStyles()
        {
            return styleManager.GetAvailableStyles();
        }

        public void OnTrackChanged(
            MusicAnalysisInfo music)
        {
            if (!closed)
                styleManager.OnTrackChanged(music);
        }

        public void UpdateAudio(
            MusicAnalysisInfo music)
        {
            if (!closed)
                styleManager.UpdateAudio(music);
        }

        public void UpdateLyricProgress(
            double progress)
        {
            if (closed)
                return;

            styleManager.UpdateKaraokeProgress(
                Math.Clamp(progress, 0, 1));
        }

        private void OnStyleChanged(
            LyricsStyle style)
        {
            if (closed)
                return;

            UpdateNextLyric();

            StyleChanged?.Invoke(style);
        }

        private void UpdateNextLyric()
        {
            if (closed)
                return;

            bool shouldShow = presenting && !styleManager.UsesMotionRenderer &&
                styleManager.ActiveStyle ==
                    LyricsStyle.RomanticAesthetic &&

                styleSettings.ShowNextLyric &&

                !string.IsNullOrWhiteSpace(
                    currentLyric) &&

                !string.IsNullOrWhiteSpace(
                    upcomingLyric);

            var visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
            if (NextLyric.Visibility != visibility) NextLyric.Visibility = visibility;
            string text = shouldShow ? upcomingLyric : "";
            if (NextLyric.Text != text) NextLyric.Text = text;
            if (!shouldShow) return;

            if (NextLyric.Foreground is not SolidColorBrush brush || brush.Color != styleSettings.TextColor)
            {
                var foreground = new SolidColorBrush(styleSettings.TextColor);
                foreground.Freeze();
                NextLyric.Foreground = foreground;
            }
            double size = Math.Max(14, styleSettings.FontSize * 0.45);
            if (NextLyric.FontSize != size) NextLyric.FontSize = size;
            if (NextLyric.FontFamily.Source != styleSettings.FontFamily)
                NextLyric.FontFamily = new FontFamily(styleSettings.FontFamily);
            double opacity = 0.35 * Math.Clamp(styleSettings.Opacity, 0, 1);
            if (NextLyric.Opacity != opacity) NextLyric.Opacity = opacity;
        }

        public void ClearLyrics()
        {
            if (closed)
                return;

            currentLyric = "";

            upcomingLyric = "";

            NextLyric.Text = "";

            NextLyric.Visibility =
                Visibility.Collapsed;

            styleManager.Clear();
        }

        private void Overlay_Closed(
            object? sender,
            EventArgs e)
        {
            if (closed)
                return;

            closed = true;
            ++backdropVersion;
            backdrop.BeginAnimation(UIElement.OpacityProperty, null);

            coverLayer.BeginAnimation(UIElement.OpacityProperty, null);
            coverLayer.Background = null;
            backgroundArtwork = null;
            desktopBackdrop?.Close();
            desktopBackdrop = null;
            diagnostics?.Dispose();
            diagnostics = null;

            SystemEvents.DisplaySettingsChanged -=
                DisplaySettingsChanged;

            LyricsCanvas.SizeChanged -=
                LyricsCanvas_SizeChanged;

            styleManager.StyleChanged -=
                OnStyleChanged;

            styleManager.Dispose();
        }
    }
}