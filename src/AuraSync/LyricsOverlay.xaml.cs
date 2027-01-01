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
        private readonly Border coverLayer = new() { Opacity = 1, IsHitTestVisible = false };
        private readonly AlbumBackdropView albumView = new();
        private BitmapSource? backgroundArtwork;
        private AlbumArtworkPalette? backgroundPalette;
        private string backgroundTitle = "", backgroundArtist = "";
        private AlbumBackgroundMode backgroundMode;

        internal void SetBackgroundMode(AlbumBackgroundMode mode)
        {
            if (closed || backgroundMode == mode) return;
            backgroundMode = mode;
            RefreshLyricsArea();
            RefreshArtworkLayer();
            if (presenting)
            {
                LyricsCanvas.Visibility = mode.IsCoverOnly() ? Visibility.Hidden : Visibility.Visible;
                UpdateNextLyric();
            }
        }

        internal void AdvanceBackdrop(MusicAnalysisInfo audio)
        {
            if (!closed && presenting && backgroundTransparency < 100 && backgroundMode.IsCinematic())
                albumView.Advance(styleSettings.EnableAnimations,styleSettings.AnimationIntensity,styleSettings.AnimationSpeed,audio);
            else albumView.SuspendMotion();
        }

        internal void SetBackgroundMusic(MusicInfo? music)
        {
            if (closed) return;
            backgroundArtwork = MusicDetectionService.CoverFor(music);
            backgroundPalette = AlbumArtworkPalette.ForMusic(music);
            backgroundTitle = music?.Title ?? "";
            backgroundArtist = music?.Artist ?? "";
            RefreshArtworkLayer();
        }

        private void RefreshLyricsArea()
        {
            double h = ActualHeight > 0 ? ActualHeight : Height;
            if (!double.IsFinite(h) || h < 0) h = 0;
            double top = backgroundMode.IsCentered() && !backgroundMode.IsCoverOnly() ? h * AlbumBackdropView.LyricsBandStart : 0;
            var margin = new Thickness(0, top, 0, 0);
            if (LyricsCanvas.Margin != margin) LyricsCanvas.Margin = margin;
        }

        private void RefreshArtworkLayer()
        {
            if (!albumView.SetScene(backgroundMode, backgroundArtwork, backgroundPalette, backgroundTitle, backgroundArtist)) return;
            coverLayer.BeginAnimation(UIElement.OpacityProperty, null);
            coverLayer.Opacity = 1;
            if (backgroundMode != AlbumBackgroundMode.SolidBlack && presenting &&
                backgroundTransparency < 100 && styleSettings.EnableAnimations)
            {
                coverLayer.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1,
                    new Duration(TimeSpan.FromMilliseconds(260)))
                {
                    FillBehavior = FillBehavior.Stop,
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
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

        // The new word-stack style has cinematic playback entrance/exit. This
        // animation is independent of lyric time so pausing never advances words.
        private readonly TranslateTransform wordStackPlaybackShift = new();
        private readonly ScaleTransform wordStackPlaybackScale = new(1,1);
        private int wordStackPlaybackVersion;
        private bool wordStackLeaving, wordStackPlaybackActive;

        private bool UsesWordStackPlayback =>
            (ActiveStyle == LyricsStyle.WordStack || ActiveStyle == LyricsStyle.MotionStudio || CinematicLyricsRenderer.Supports(ActiveStyle)) && !backgroundMode.IsCoverOnly() &&
            styleSettings.EnableAnimations && styleSettings.AnimationIntensity > 0;

        private void ResetWordStackPlayback()
        {
            ++wordStackPlaybackVersion;
            wordStackLeaving = false;
            if (!wordStackPlaybackActive) return;
            wordStackPlaybackActive = false;
            LyricsCanvas.BeginAnimation(UIElement.OpacityProperty, null);
            LyricsCanvas.Opacity = 1;
            wordStackPlaybackShift.BeginAnimation(TranslateTransform.YProperty, null);
            wordStackPlaybackShift.Y = 0;
            wordStackPlaybackScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            wordStackPlaybackScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            wordStackPlaybackScale.ScaleX = wordStackPlaybackScale.ScaleY = 1;
            LyricsCanvas.RenderTransform = Transform.Identity;
        }

        private void AnimateWordStackPlayback(bool entering, bool continuing)
        {
            int version = ++wordStackPlaybackVersion;
            wordStackLeaving = !entering;
            double travel = Math.Clamp(LyricsCanvas.ActualHeight * .095, 30, 100);
            double oldOpacity = continuing ? LyricsCanvas.Opacity : entering ? 0 : 1;
            double oldY = continuing ? wordStackPlaybackShift.Y : entering ? -travel : 0;
            double oldScaleX = continuing ? wordStackPlaybackScale.ScaleX : entering ? .82 : 1;
            double oldScaleY = continuing ? wordStackPlaybackScale.ScaleY : entering ? .82 : 1;
            LyricsCanvas.RenderTransformOrigin = new Point(
                WordStackMotion.Unit(styleSettings.PositionX), WordStackMotion.Unit(styleSettings.PositionY));
            if (!wordStackPlaybackActive)
            {
                wordStackPlaybackActive = true;
                var transform = new TransformGroup();
                transform.Children.Add(wordStackPlaybackScale);
                transform.Children.Add(wordStackPlaybackShift);
                LyricsCanvas.RenderTransform = transform;
            }
            double seconds = entering ? .32 : .27;
            DoubleAnimation Motion(double from,double to) => new(from,to,new Duration(TimeSpan.FromSeconds(seconds)))
            {
                FillBehavior=FillBehavior.Stop,
                EasingFunction=new QuinticEase{EasingMode=entering?EasingMode.EaseOut:EasingMode.EaseIn}
            };
            var opacity = Motion(oldOpacity, entering ? 1 : 0);
            opacity.Completed += (_, _) =>
            {
                if (closed || version != wordStackPlaybackVersion) return;
                if (!entering && !presenting)
                {
                    LyricsCanvas.Visibility = Visibility.Hidden;
                    Hide();
                    ResetWordStackPlayback();
                }
                else if (entering && presenting) ResetWordStackPlayback();
            };
            LyricsCanvas.BeginAnimation(UIElement.OpacityProperty,null);
            LyricsCanvas.Opacity=entering?1:0;
            wordStackPlaybackShift.BeginAnimation(TranslateTransform.YProperty,null);
            wordStackPlaybackShift.Y=entering?0:travel;
            wordStackPlaybackScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            wordStackPlaybackScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            wordStackPlaybackScale.ScaleX=wordStackPlaybackScale.ScaleY=entering?1:1.13;
            LyricsCanvas.BeginAnimation(UIElement.OpacityProperty,opacity);
            wordStackPlaybackShift.BeginAnimation(TranslateTransform.YProperty,Motion(oldY,wordStackPlaybackShift.Y));
            wordStackPlaybackScale.BeginAnimation(ScaleTransform.ScaleXProperty,Motion(oldScaleX,wordStackPlaybackScale.ScaleX));
            wordStackPlaybackScale.BeginAnimation(ScaleTransform.ScaleYProperty,Motion(oldScaleY,wordStackPlaybackScale.ScaleY));
        }

        public void PresentLyrics()
        {
            if (closed || presenting) return;
            bool resumeDuringExit = wordStackLeaving;
            presenting = true;
            LyricsCanvas.Visibility = backgroundMode.IsCoverOnly() ? Visibility.Hidden : Visibility.Visible;
            if (UsesWordStackPlayback) AnimateWordStackPlayback(true, resumeDuringExit);
            else ResetWordStackPlayback();
            if (!IsVisible) Show();
            FadeBackdrop(1 - backgroundTransparency / 100, false);
            UpdateNextLyric();
        }

        public void DismissLyrics(bool immediate = false)
        {
            if (closed || (!presenting && !immediate)) return;
            presenting = false;
            albumView.SuspendMotion();
            NextLyric.Visibility = Visibility.Collapsed;
            if (!immediate && UsesWordStackPlayback && LyricsCanvas.Visibility == Visibility.Visible)
            {
                // Do not let a clear backdrop hide the window before the word exit.
                FadeBackdrop(0, false);
                AnimateWordStackPlayback(false, wordStackPlaybackActive);
                return;
            }
            ResetWordStackPlayback();
            LyricsCanvas.Visibility = Visibility.Hidden;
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
            coverLayer.Child = albumView;
            backdrop.Children.Add(coverLayer);
            SizeChanged += (_, _) => RefreshLyricsArea();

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
            RefreshLyricsArea();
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

            // Switching away from the word stack cancels pending playback motion.
            if(style!=LyricsStyle.WordStack && style!=LyricsStyle.MotionStudio && !CinematicLyricsRenderer.Supports(style) && wordStackPlaybackActive)
            {
                ResetWordStackPlayback();
                if(!presenting){LyricsCanvas.Visibility=Visibility.Hidden;Hide();}
            }
            UpdateNextLyric();

            StyleChanged?.Invoke(style);
        }

        private void UpdateNextLyric()
        {
            if (closed)
                return;

            bool shouldShow = presenting && !backgroundMode.IsCoverOnly() && !styleManager.UsesMotionRenderer &&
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
            coverLayer.Child = null;
            backgroundArtwork = null;
            backgroundPalette = null;
            albumView.SetScene(AlbumBackgroundMode.SolidBlack, null, null, "", "");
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