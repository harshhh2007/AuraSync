using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace AuraSync
{
    public partial class MainWindow : Window
    {
        private readonly EdgeOverlay overlay;

        private readonly LightingAnimationEngine animation =
            new();

        private readonly MusicDetectionService musicService =
            new();

        private readonly LyricsController lyricsController =
            new();

        private readonly DispatcherTimer musicTimer =
            new();

        private bool layerUpdatePending;

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
            int x, int y, int cx, int cy, uint flags);

        private static void RaiseWithoutActivation(Window window)
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (handle != IntPtr.Zero && window.IsVisible)
                SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
        }

        private void QueueOverlayLayerUpdate()
        {
            if (isClosing || layerUpdatePending) return;
            layerUpdatePending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                layerUpdatePending = false;
                if (isClosing) return;
                // Raise edge lighting above the lyrics window without activating it.
                RaiseWithoutActivation(overlay);
                // Phase 19.7 window recovery: only the currently active
                // settings window or owned dialog is raised above overlays.
                if (IsActive && IsVisible && WindowState != WindowState.Minimized)
                    RaiseWithoutActivation(this);
                foreach (Window dialog in OwnedWindows)
                    if (dialog.IsActive && dialog.IsVisible && dialog.WindowState != WindowState.Minimized)
                        RaiseWithoutActivation(dialog);
            }));
        }

        // Scope the UI theme to settings windows; the desktop overlays remain
        // transparent and use their existing renderers and resources.
        internal void StylePhase23Dialog(Window dialog)
        {
            dialog.Resources.MergedDictionaries.Add(Resources);
            if (TryFindResource("GlassWindow") is Brush background) dialog.Background = background;
            if (TryFindResource("GlassText") is Brush foreground) dialog.Foreground = foreground;
            dialog.FontFamily = FontFamily;
            dialog.FontSize = 13;
            dialog.Activated += (_, _) =>
            {
                if (isClosing) return;
                dialog.Topmost = true;
                QueueOverlayLayerUpdate();
            };
            dialog.Deactivated += (_, _) => dialog.Topmost = false;
        }

        private bool isUpdatingMusic;

        private bool isClosing;

        private bool updatingStyleControls;

        private MusicInfo? currentMusic;

        private string currentAudioTrack = "";

        private Color selectedColor =
            Color.FromRgb(255, 52, 105);

        private Color selectedLyricsColor =
            Colors.White;

        private Color? appliedTheme;
        private AlbumArtworkPalette? appliedArtwork;

        private void OpenLyricsDashboard(object sender, RoutedEventArgs e)
        {
            NavLyrics.IsChecked = true;
        }

        private void OpenLightingDashboard(object sender, RoutedEventArgs e)
        {
            NavLighting.IsChecked = true;
        }

        public MainWindow()
        {
            InitializeComponent();
            RegisterPhase21LightingStyles();

            overlay = new EdgeOverlay();
            InitializeProduct();
            InitializeUpdater();
            InitializeColorWheels();
            EnableAutoTheme.Content="Album artwork colors (edge + lyrics)";
            LyricsColorWheel.ToolTip="Turn off album artwork colors to use your selected manual lyric color.";
            BorderPaletteMode.ToolTip="Manual palette is restored when album artwork colors are off or unavailable.";
            lyricsController.OverlayVisibilityChanged += (_, _) => QueueOverlayLayerUpdate();
            overlay.IsVisibleChanged += (_, _) => QueueOverlayLayerUpdate();
            IsVisibleChanged += (_, _) => QueueOverlayLayerUpdate();
            Activated += (_, _) => QueueOverlayLayerUpdate();

            InitializeLyricsStyleControls();
            RestoreBackgroundTransparency();
            RestorePreferences();
            RestoreBackgroundMode();
            BackgroundModeSelector.SelectionChanged += (_, _) =>
            {
                if (isClosing) return;
                lyricsController.SetBackgroundMode(SelectedBackgroundMode);
                // Selecting a style while Clear is active makes the background visible.
                if (BackgroundTransparencySlider.Value >= 100)
                    BackgroundTransparencySlider.Value = 0;
                SaveBackgroundMode();
                _ = UpdateLyricsAsync(currentMusic);
                QueueOverlayLayerUpdate();
            };
            BackgroundTransparencySlider.ValueChanged += (_, _) =>
            {
                if (!isClosing && !applyingScopedPreset)
                {
                    lyricsController.SetBackgroundTransparency(BackgroundTransparencySlider.Value);
                    QueueOverlayLayerUpdate();
                }
            };

            // Edge lighting animation.

            animation.BorderFrameUpdated +=
                frame =>
                {
                    if (isClosing)
                        return;

                    if (EnableLighting.IsChecked == true && !EffectsSuppressed)
                    {
                        overlay.UpdateBorderFrame(
                            frame,
                            OpacitySlider.Value);
                    }
                };

            // Phase 12.2:
            // Connect live audio to lyrics animations.

            animation.AudioFrameUpdated +=
                lyricsController.UpdateAudio;
            animation.LyricsVisualFrame += lyricsController.RenderVisualFrame;

            // Lighting settings.

            ThicknessSlider.ValueChanged +=
                LightingSettingsChanged;

            RadiusSlider.ValueChanged +=
                LightingSettingsChanged;

            GlowSlider.ValueChanged +=
                LightingSettingsChanged;

            OpacitySlider.ValueChanged +=
                LightingSettingsChanged;

            MarginSlider.ValueChanged +=
                LightingSettingsChanged;

            SpeedSlider.ValueChanged +=
                LightingSettingsChanged;

            SensitivitySlider.ValueChanged +=
                LightingSettingsChanged;

            LightingSelectionMode.SelectionChanged += LightingSettingsChanged;
            BorderPaletteMode.SelectionChanged += LightingSettingsChanged;
            BorderSecondColor.TextChanged += LightingSettingsChanged;
            BorderThirdColor.TextChanged += LightingSettingsChanged;
            AnimationMode.SelectionChanged +=
                LightingSettingsChanged;

            EnableLighting.Checked +=
                LightingSettingsChanged;

            EnableLighting.Unchecked +=
                LightingSettingsChanged;

            HexColor.TextChanged +=
                HexColor_Changed;

            // Automatic music theme.

            EnableAutoTheme.Checked +=
                ThemeSettingsChanged;

            EnableAutoTheme.Unchecked +=
                ThemeSettingsChanged;

            // Lyrics settings.

            LyricsSizeSlider.ValueChanged +=
                LyricsSettingsChanged;

            LyricsOffsetSlider.ValueChanged +=
                LyricsSettingsChanged;

            EnableLyrics.Checked +=
                LyricsSettingsChanged;

            EnableLyrics.Unchecked +=
                LyricsSettingsChanged;

            LyricFont.SelectionChanged += AdvancedLyricsChanged;
            LyricX.ValueChanged += AdvancedLyricsChanged;
            LyricY.ValueChanged += AdvancedLyricsChanged;
            LyricOpacity.ValueChanged += AdvancedLyricsChanged;
            LyricSpeed.ValueChanged += AdvancedLyricsChanged;
            LyricIntensity.ValueChanged += AdvancedLyricsChanged;
            LyricRotation.ValueChanged += AdvancedLyricsChanged;
            LyricGlow.ValueChanged += AdvancedLyricsChanged;
            LyricAnimations.Checked += AdvancedLyricsChanged;
            LyricAnimations.Unchecked += AdvancedLyricsChanged;
            LyricDecorations.Checked += AdvancedLyricsChanged;
            LyricDecorations.Unchecked += AdvancedLyricsChanged;
            LyricGlowEnabled.Checked += AdvancedLyricsChanged;
            LyricGlowEnabled.Unchecked += AdvancedLyricsChanged;
            LyricNext.Checked += AdvancedLyricsChanged;
            LyricNext.Unchecked += AdvancedLyricsChanged;

            // Lyrics style controls.

            LyricsModeSelector.SelectionChanged +=
                LyricsMode_Changed;

            LyricsStyleSelector.SelectionChanged +=
                LyricsStyle_Changed;

            lyricsController.StyleChanged +=
                OnActiveLyricsStyleChanged;

            // Music detection timer.

            musicTimer.Interval =
                TimeSpan.FromMilliseconds(200);

            musicTimer.Tick += async (_, _) =>
                await UpdateMusicAsync();

            // Application startup.

            Loaded += async (_, _) =>
            {
                LoadProfiles();
                ApplySettings();

                ApplyLyricsSettings();
                AdvancedLyricsChanged(this, new RoutedEventArgs());

                ApplyMusicTheme();

                ApplyLyricsSelectionMode();

                try
                {
                    animation.Start();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Unable to start audio capture:\n" +
                        ex.Message,
                        "AuraSync",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }

                try
                {
                    await musicService.InitializeAsync();

                    if (isClosing)
                        return;

                    musicTimer.Start();

                    await UpdateMusicAsync();
                }
                catch (Exception ex)
                {
                    if (!isClosing)
                    {
                        ProductLog(ex);
                        musicTimer.Start();
                        MusicSource.Text =
                            "Music detection unavailable: " +
                            ex.Message;
                    }
                }
            };

            // Application cleanup.

            Closed += (_, _) =>
            {
                DisposeUpdater();
                DisposeProduct();
                SavePreferences();
                SaveBackgroundTransparency();
                SaveBackgroundMode();
                isClosing = true;

                musicTimer.Stop();

                lyricsController.StyleChanged -=
                    OnActiveLyricsStyleChanged;

                animation.AudioFrameUpdated -=
                    lyricsController.UpdateAudio;
                animation.LyricsVisualFrame -= lyricsController.RenderVisualFrame;

                animation.Dispose();

                lyricsController.Dispose();

                overlay.Close();
            };
        }

        // Phase 21: add styles without replacing the existing XAML or shifting
        // saved selector indices. Each item uses the existing ComboBoxItem path.
        private void RegisterPhase21LightingStyles()
        {
            foreach (string name in AdvancedBorderLighting.NewStyles)
            {
                bool exists = false;
                foreach (object entry in AnimationMode.Items)
                {
                    if (entry is ComboBoxItem item &&
                        string.Equals(item.Content?.ToString(), name, StringComparison.Ordinal))
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                    AnimationMode.Items.Add(new ComboBoxItem { Content = name });
            }
        }

        // ==========================================
        // LYRICS STYLE CONTROLS
        // ==========================================

        private FrameworkElement CreateStyleCard(LyricsStyle style)
        {
            var (sample, description, color, font) = style switch
            {
                LyricsStyle.RomanticAesthetic => ("Love ♡", "Soft romantic typography", "#F9A8D4", "Georgia"),
                LyricsStyle.Cinematic => ("THE MOMENT", "Dramatic title composition", "#FDE68A", "Georgia"),
                LyricsStyle.Minimalist => ("Simply music", "Clean understated text", "#E2E8F0", "Segoe UI"),
                LyricsStyle.HipHop => ("FEEL IT", "Bold rhythmic lettering", "#FCA5A5", "Impact"),
                LyricsStyle.NeonCyberpunk => ("NEON //", "Electric neon typography", "#67E8F9", "Consolas"),
                LyricsStyle.DreamyLofi => ("daydream", "Soft floating atmosphere", "#C4B5FD", "Georgia"),
                LyricsStyle.Karaoke => ("Sing along", "Progressive word highlights", "#86EFAC", "Segoe UI"),
                LyricsStyle.KineticCollage => ("MOVE / ME", "Mixed expressive lettering", "#FDBA74", "Impact"),
                LyricsStyle.DynamicIsland => ("● Now playing", "Compact capsule with live audio bars", "#93C5FD", "Segoe UI"),
                LyricsStyle.Constellation => ("✦  ·  ✧  ·  ✦", "Connected word-position stars", "#C4B5FD", "Segoe UI"),
                LyricsStyle.EmojiLyrics => ("Music ♡ ✨", "Expressive symbols", "#FDE047", "Segoe UI"),
                LyricsStyle.FloatingCards => ("▣ Memories", "Layered floating cards", "#A5B4FC", "Segoe UI"),
                LyricsStyle.ChatBubble => ("… Hello", "Alternating message thread", "#7DD3FC", "Segoe UI"),
                LyricsStyle.GenerativeAI => ("✧ Imagine", "Meaning-aware cinematic scenes", "#D8B4FE", "Segoe UI"),
                LyricsStyle.GlassVerse => ("A quiet sky", "Soft glass lyric card", "#C3B5FF", "Segoe UI"),
                LyricsStyle.AuroraKaraoke => ("Words in color", "Synchronized aurora word fill", "#8BF5D4", "Segoe UI"),
                LyricsStyle.VelvetCinema => ("Still the night", "Cinematic floating titles", "#F5D4A9", "Georgia"),
                LyricsStyle.EchoType => ("Echo / Echo", "Layered lyric afterimage", "#E8A8DF", "Segoe UI"),
                LyricsStyle.OrbitVerse => ("•  Orbit  •", "Gentle orbital movement", "#B2E7FD", "Segoe UI"),
                LyricsStyle.PrismCascade => ("LIGHT / COLOR", "Prismatic word highlighting", "#F9A8FF", "Segoe UI"),
                LyricsStyle.Typewriter => ("The story begins", "Timed grapheme-by-grapheme reveal", "#D1FAE5", "Consolas"),
                LyricsStyle.FocusFlow => ("In this moment", "Current, previous and next lines", "#F5F3FF", "Segoe UI"),
                LyricsStyle.PulseTypography => ("FEEL THE BEAT", "Bass-responsive typography", "#FCA5A5", "Impact"),
                LyricsStyle.HorizonScroll => ("Beyond the horizon", "Smooth vertical lyric movement", "#A5B4FC", "Segoe UI"),
                LyricsStyle.MotionDepth => ("D E P T H", "Layered 2.5D kinetic typography", "#C7B6FF", "Segoe UI"),
                LyricsStyle.MotionGraphicsPro => ("MOVE / LIGHT", "Word masks and cinematic motion", "#F5B4E8", "Impact"),
                LyricsStyle.ConversationPro => ("… Speak to me", "Liquid glass message thread", "#95D5FC", "Segoe UI"),
                LyricsStyle.SemanticEmoji => ("♡  ✦  ☾", "Meaning-aware symbols and scenes", "#F5CF9F", "Segoe UI"),
                LyricsStyle.Liquid3D => ("REFRACT", "Reflective 2.5D typography", "#B9F5F2", "Segoe UI"),
                LyricsStyle.DepthChat => ("In another world", "Layered 2.5D message arrivals", "#B8A8FF", "Segoe UI"),
                LyricsStyle.RomanticChat => ("Thinking of you", "Meaning-aware message reactions", "#F4B3CE", "Segoe UI"),
                LyricsStyle.KineticChat => ("Here we go", "Rhythmic punch and scroll", "#F5B8FF", "Segoe UI"),
                LyricsStyle.MinimalChat => ("A quiet moment", "Understated clean conversation", "#E8E4F0", "Segoe UI"),
                LyricsStyle.Solid3D => ("3D LETTERS", "True perspective mesh + lighting", "#D1C1FF", "Segoe UI"),
                LyricsStyle.GravityLyrics => ("FALL", "Damped word arrivals and bass impact", "#F9D7D7", "Segoe UI"),
                LyricsStyle.LiquidGlassTypography => ("GLASS", "Reflective translucent glyphs and traveling light", "#B4E8FF", "Segoe UI"),
                LyricsStyle.ParticleMorph => ("FORM", "Real glyph particles assemble into the next line", "#D6C1FF", "Segoe UI"),
                LyricsStyle.InfiniteDepth => ("DEPTH", "Words approach and recede in perspective", "#C7D8FE", "Segoe UI"),
                LyricsStyle.MotionStudio => ("KEYFRAME", "Custom motion timeline", "#C9A7FF", "Segoe UI"),
                LyricsStyle.SemanticCinema => ("✦ MOON", "Meaning-aware atmospheric scenes", "#F6D9A9", "Segoe UI"),
                LyricsStyle.WordStack => ("STAY", "Upcoming words descend; active word drops into depth", "#FBE9DC", "Segoe UI"),
                LyricsStyle.LiquidMotion => ("FLOW", "Liquid ribbons and moving highlights inside glyphs", "#9CE9FF", "Segoe UI"),
                LyricsStyle.ParticleVerse => ("Into the light", "Bounded procedural particle scenes", "#D7C0FF", "Segoe UI"),
                _ => ("Music", "Lyrics animation", "#FFFFFF", "Segoe UI")
            };
            var panel = new StackPanel { Width = 158 };
            Color tint = (Color)ColorConverter.ConvertFromString(color);
            var glass = new LinearGradientBrush { StartPoint = new System.Windows.Point(0,0), EndPoint = new System.Windows.Point(1,1) };
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(96,tint.R,tint.G,tint.B),0));
            glass.GradientStops.Add(new GradientStop(Color.FromRgb(24,32,49),.42));
            glass.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(23+tint.R/9),(byte)(25+tint.G/9),(byte)(42+tint.B/9)),1));
            glass.Freeze();
            var preview = new Border { Height = 84, CornerRadius = new CornerRadius(13),
                Background = glass, BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(130,tint.R,tint.G,tint.B)),
                Margin = new Thickness(0,0,0,9), Padding = new Thickness(5) };
            preview.Child = new TextBlock { Text = sample, FontFamily = new FontFamily(font),
                FontSize = 17, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(tint), TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            if (style == LyricsStyle.LiquidMotion && preview.Child is TextBlock flowLabel)
            {
                var ink = new LinearGradientBrush { StartPoint=new System.Windows.Point(0,0), EndPoint=new System.Windows.Point(1,1) };
                ink.GradientStops.Add(new GradientStop(Color.FromRgb(116,180,248),0));
                ink.GradientStops.Add(new GradientStop(Color.FromRgb(232,252,255),.45));
                ink.GradientStops.Add(new GradientStop(Color.FromRgb(192,139,255),.72));
                ink.GradientStops.Add(new GradientStop(Color.FromRgb(106,218,229),1));
                ink.Freeze(); flowLabel.Foreground=ink; flowLabel.FontSize=25; flowLabel.FontWeight=FontWeights.ExtraBold;
            }
            panel.Children.Add(preview);
            panel.Children.Add(new TextBlock { Text = LyricsStyleManager.GetStyleName(style), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = description, FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(177,189,208)), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0,4,0,0) });
            return panel;
        }

        private void InitializeLyricsStyleControls()
        {
            updatingStyleControls = true;

            try
            {
                LyricsStyleSelector.Items.Clear();

                foreach (
                    LyricsStyle style in
                    lyricsController.GetAvailableStyles())
                {
                    var item = new ListBoxItem { Content = CreateStyleCard(style), Tag = style };

                    System.Windows.Automation.AutomationProperties.SetName(item, LyricsStyleManager.GetStyleName(style));
                    LyricsStyleSelector.Items.Add(item);
                }

                LyricsModeSelector.SelectedIndex = 0;

                SelectStyleInDropdown(
                    lyricsController.ActiveStyle);
                RestoreLyricsMode();

                ActiveLyricsStyle.Text =
                    LyricsStyleManager.GetStyleName(
                        lyricsController.ActiveStyle);
            }
            finally
            {
                updatingStyleControls = false;
            }
        }

        private AlbumBackgroundMode SelectedBackgroundMode =>
            (AlbumBackgroundMode)Math.Clamp(BackgroundModeSelector.SelectedIndex, 0, (int)AlbumBackgroundMode.StudioBackground);

        private static string BackgroundModePath => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuraSync", "background-mode.txt");

        private void RestoreBackgroundMode()
        {
            try
            {
                if (Enum.TryParse<AlbumBackgroundMode>(System.IO.File.ReadAllText(BackgroundModePath).Trim(), out var mode)
                    && Enum.IsDefined(typeof(AlbumBackgroundMode), mode))
                    BackgroundModeSelector.SelectedIndex = (int)mode;
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
            lyricsController.SetBackgroundMode(SelectedBackgroundMode);
        }

        private void SaveBackgroundMode()
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(BackgroundModePath)!);
                System.IO.File.WriteAllText(BackgroundModePath,
                    SelectedBackgroundMode.ToString());
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static string BackgroundTransparencyPath => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuraSync", "background-transparency.txt");

        private void RestoreBackgroundTransparency()
        {
            try
            {
                if (int.TryParse(System.IO.File.ReadAllText(BackgroundTransparencyPath), out int value))
                    BackgroundTransparencySlider.Value = Math.Clamp(value, 0, 100);
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
            lyricsController.SetBackgroundTransparency(BackgroundTransparencySlider.Value);
        }

        private void SaveBackgroundTransparency()
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(BackgroundTransparencyPath)!);
                System.IO.File.WriteAllText(BackgroundTransparencyPath,
                    ((int)BackgroundTransparencySlider.Value).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void BackgroundPreset_Click(object sender, RoutedEventArgs e)
        {
            if (!isClosing && sender is Button button && button.Tag is string tag && int.TryParse(tag, out int value))
                BackgroundTransparencySlider.Value = Math.Clamp(value, 0, 100);
        }

        private static string LyricsModePath => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuraSync", "lyrics-mode.txt");

        private void RestoreLyricsMode()
        {
            try
            {
                var lines = System.IO.File.ReadAllLines(LyricsModePath);
                if (lines.Length > 1 && Enum.TryParse<LyricsStyle>(lines[1], out var style)
                    && Enum.IsDefined(typeof(LyricsStyle), style))
                    SelectStyleInDropdown(style);
                if (lines.Length > 0)
                    foreach (object entry in LyricsModeSelector.Items)
                        if (entry is ComboBoxItem item && item.Tag is string tag && tag == lines[0])
                        { LyricsModeSelector.SelectedItem = item; break; }
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void SaveLyricsMode()
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LyricsModePath)!);
                System.IO.File.WriteAllLines(LyricsModePath,
                    new[] { GetSelectedMode().ToString(), GetSelectedStyle().ToString() });
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private LyricsSelectionMode GetSelectedMode()
        {
            if (LyricsModeSelector.SelectedItem
                is ComboBoxItem item &&
                item.Tag is string value &&
                Enum.TryParse<LyricsSelectionMode>(
                    value,
                    out var mode))
            {
                return mode;
            }

            return LyricsSelectionMode.Manual;
        }

        private LyricsStyle GetSelectedStyle()
        {
            if (LyricsStyleSelector.SelectedItem
                is ListBoxItem item &&
                item.Tag is LyricsStyle style)
            {
                return style;
            }

            return LyricsStyle.DynamicIsland;
        }

        private void SelectStyleInDropdown(
            LyricsStyle style)
        {
            foreach (
                object entry in
                LyricsStyleSelector.Items)
            {
                if (entry is ListBoxItem item &&
                    item.Tag is LyricsStyle itemStyle &&
                    itemStyle == style)
                {
                    LyricsStyleSelector.SelectedItem =
                        item;

                    return;
                }
            }
        }

        private void LyricsMode_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (updatingStyleControls || isClosing)
                return;

            ApplyLyricsSelectionMode();
            SaveLyricsMode();
        }

        private void LyricsStyle_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (updatingStyleControls || isClosing)
                return;

            if (GetSelectedMode() !=
                LyricsSelectionMode.Manual)
            {
                return;
            }

            lyricsController.SelectManualStyle(
                GetSelectedStyle());

            RefreshActiveStyleLabel();
            SaveLyricsMode();
        }

        private void ApplyLyricsSelectionMode()
        {
            if (isClosing)
                return;

            LyricsSelectionMode mode =
                GetSelectedMode();

            ManualStylePanel.Visibility =
                mode == LyricsSelectionMode.Manual
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            ShuffleStyleButton.IsEnabled =
                mode != LyricsSelectionMode.FullyGenerative;

            switch (mode)
            {
                case LyricsSelectionMode.Manual:

                    StyleModeDescription.Text =
                        "Choose your preferred lyrics style.";

                    lyricsController.SelectManualStyle(
                        GetSelectedStyle());

                    break;

                case LyricsSelectionMode.Automatic:

                    StyleModeDescription.Text =
                        "Analyzes music energy, bass and " +
                        "estimated BPM to select a style.";

                    lyricsController.EnableAutomaticMode();

                    break;

                case LyricsSelectionMode.Shuffle:

                    StyleModeDescription.Text =
                        "Automatically selects a different " +
                        "lyrics style between songs.";

                    lyricsController.EnableShuffleMode();

                    break;

                case LyricsSelectionMode.FullyGenerative:
                    StyleModeDescription.Text =
                        "Generates lyric scenes using meaning, music mood and rhythm.";
                    lyricsController.EnableFullyGenerativeMode();
                    break;
            }

            RefreshActiveStyleLabel();
        }

        private void ShuffleStyle_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing)
                return;

            if (GetSelectedMode() == LyricsSelectionMode.FullyGenerative)
                return;

            lyricsController.ShuffleNow();

            RefreshActiveStyleLabel();
        }

        private void OnActiveLyricsStyleChanged(
            LyricsStyle style)
        {
            if (isClosing)
                return;

            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(
                    new Action(
                        RefreshActiveStyleLabel));

                return;
            }

            RefreshActiveStyleLabel();
        }

        private void RefreshActiveStyleLabel()
        {
            if (isClosing)
                return;

            LyricsStyle style =
                lyricsController.ActiveStyle;

            ActiveLyricsStyle.Text =
                LyricsStyleManager.GetStyleName(style);

            if (GetSelectedMode() ==
                LyricsSelectionMode.Manual)
            {
                updatingStyleControls = true;

                try
                {
                    SelectStyleInDropdown(style);
                }
                finally
                {
                    updatingStyleControls = false;
                }
            }
        }

        // ==========================================
        // MUSIC DETECTION
        // ==========================================

        private async Task UpdateMusicAsync()
        {
            if (isUpdatingMusic || isClosing)
                return;

            isUpdatingMusic = true;

            try
            {
                MusicInfo? music =
                    await musicService.GetCurrentMusicAsync();

                if (isClosing)
                    return;

                currentMusic = music;

                // Reset BPM analysis when the song changes.

                UpdateAudioTrack();

                if (currentMusic == null ||
                    string.IsNullOrWhiteSpace(
                        currentMusic.Title))
                {
                    ClearMusicDisplay();
                }
                else
                {
                    SongTitle.Text =
                        currentMusic.Title;

                    ArtistName.Text =
                        string.IsNullOrWhiteSpace(
                            currentMusic.Artist)
                        ? "Unknown Artist"
                        : currentMusic.Artist;

                    MusicSource.Text =
                        string.IsNullOrWhiteSpace(
                            currentMusic.Source)
                        ? "Unknown Source"
                        : currentMusic.Source;

                    PlaybackStatus.Text =
                        currentMusic.IsPlaying
                        ? "Playing"
                        : "Paused";

                    SongPosition.Text =
                        FormatTime(
                            currentMusic.Position);

                    SongDuration.Text =
                        FormatTime(
                            currentMusic.Duration);

                    if (currentMusic.Duration.TotalSeconds > 0)
                    {
                        SongProgress.Value =
                            Math.Clamp(
                                currentMusic.Position
                                    .TotalSeconds /
                                currentMusic.Duration
                                    .TotalSeconds * 100,
                                0,
                                100);
                    }
                    else
                    {
                        SongProgress.Value = 0;
                    }
                }

                ApplyMusicTheme();

                _ = UpdateLyricsAsync(currentMusic);
            }
            catch (Exception ex)
            {
                ProductLog(ex);
                if (isClosing)
                    return;

                currentMusic = null;

                UpdateAudioTrack();

                ClearMusicDisplay();

                ApplyMusicTheme();

                _ = UpdateLyricsAsync(null);
            }
            finally
            {
                isUpdatingMusic = false;
            }
        }

        // Phase 12.2:
        // Prevent previous song BPM measurements
        // from affecting the next song.

        private void UpdateAudioTrack()
        {
            string track = "";

            if (currentMusic != null &&
                !string.IsNullOrWhiteSpace(
                    currentMusic.Title))
            {
                track =
                    $"{currentMusic.Title}|" +
                    $"{currentMusic.Artist}|" +
                    $"{currentMusic.Album}|" +
                    $"{currentMusic.Source}|" +
                    $"{Math.Round(
                        currentMusic.Duration.TotalSeconds)}";
            }

            if (track == currentAudioTrack)
                return;

            currentAudioTrack = track;
            ApplyAutomaticProfile();
            animation.TrackKey = track;

            animation.ResetMusicAnalysis();
        }

        private void ClearMusicDisplay()
        {
            SongTitle.Text = "No music detected";

            ArtistName.Text = "Unknown Artist";

            MusicSource.Text = "Waiting for music";

            SongProgress.Value = 0;

            SongPosition.Text = "00:00";

            SongDuration.Text = "00:00";

            PlaybackStatus.Text = "Idle";
        }

        private static string FormatTime(
            TimeSpan time)
        {
            if (time < TimeSpan.Zero)
                time = TimeSpan.Zero;

            return
                $"{(int)time.TotalMinutes:00}:" +
                $"{time.Seconds:00}";
        }

        // ==========================================
        // LYRICS SYNCHRONIZATION
        // ==========================================

        private async Task UpdateLyricsAsync(
            MusicInfo? music)
        {
            if (isClosing)
                return;

            try
            {
                Task updateTask =
                    lyricsController.UpdateAsync(music);

                LyricsStatus.Text =
                    lyricsController.Status;

                await updateTask;

                if (isClosing)
                    return;

                LyricsStatus.Text =
                    lyricsController.Status;

                RefreshActiveStyleLabel();
            }
            catch
            {
                if (!isClosing)
                {
                    LyricsStatus.Text =
                        "Unable to update lyrics";
                }
            }
        }

        private void LyricsSettingsChanged(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing || applyingScopedPreset)
                return;

            ApplyLyricsSettings();
        }

        private void AdvancedLyricsChanged(object sender, RoutedEventArgs e)
        {
            if (isClosing || applyingScopedPreset) return;
            lyricsController.UpdateVisualSettings(s =>
            {
                s.FontFamily = (LyricFont.SelectedItem as ComboBoxItem)?.Content as string ?? "Segoe UI";
                s.PositionX = LyricX.Value / 100;
                s.PositionY = LyricY.Value / 100;
                s.Opacity = LyricOpacity.Value / 100;
                s.AnimationSpeed = LyricSpeed.Value / 100;
                s.AnimationIntensity = LyricIntensity.Value / 100;
                s.RotationIntensity = LyricRotation.Value / 100;
                s.GlowIntensity = LyricGlow.Value;
                s.EnableAnimations = LyricAnimations.IsChecked == true;
                s.EnableDecorations = LyricDecorations.IsChecked == true;
                s.EnableGlow = LyricGlowEnabled.IsChecked == true;
                s.ShowNextLyric = LyricNext.IsChecked == true;
            });
        }

        private void ApplyLyricsSettings()
        {
            if (isClosing)
                return;

            lyricsController.Enabled =
                EnableLyrics.IsChecked == true && !EffectsSuppressed;

            lyricsController.OffsetMilliseconds =
                LyricsOffsetSlider.Value;

            lyricsController.UpdateStyle(
                ActiveArtwork?.LyricText ?? selectedLyricsColor,
                LyricsSizeSlider.Value);

            LyricsStatus.Text =
                lyricsController.Status;

            _ = UpdateLyricsAsync(currentMusic);
        }

        private void LyricsColor_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing)
                return;

            if (sender is Button button &&
                button.Tag is string hex)
            {
                try
                {
                    selectedLyricsColor =
                        (Color)ColorConverter
                            .ConvertFromString(hex);

                    RefreshColorWheels();
                    ApplyLyricsSettings();
                }
                catch (FormatException)
                {
                }
                catch (NotSupportedException)
                {
                }
            }
        }

        // ==========================================
        // AUTOMATIC MUSIC THEME
        // ==========================================

        private AlbumArtworkPalette? ActiveArtwork =>
            EnableAutoTheme.IsChecked == true ? AlbumArtworkPalette.ForMusic(currentMusic) : null;

        private Color GetActiveThemeColor() => ActiveArtwork?.Primary ?? selectedColor;

        private void ApplyBorderPalette(AlbumArtworkPalette? artwork)
        {
            string palette=(BorderPaletteMode.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Style Colors";
            if(artwork != null)
                animation.SetPalette("Album Artwork",artwork.Primary,artwork.Secondary,artwork.Tertiary);
            else
                animation.SetPalette(palette,selectedColor,ParsePaletteColor(BorderSecondColor.Text,Colors.MediumPurple),
                    ParsePaletteColor(BorderThirdColor.Text,Colors.HotPink));
            bool manual=artwork==null;
            BorderPaletteMode.IsEnabled=manual;
            BorderSecondColor.IsEnabled=manual&&(palette=="Dual Color"||palette=="Multicolor");
            BorderThirdColor.IsEnabled=manual&&palette=="Multicolor";
            BorderSecondColorWheel.IsEnabled=BorderSecondColor.IsEnabled;
            BorderThirdColorWheel.IsEnabled=BorderThirdColor.IsEnabled;
        }

        private void ThemeSettingsChanged(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing)
                return;

            appliedTheme = null;

            ApplyMusicTheme();
        }

        private void ApplyMusicTheme()
        {
            if (isClosing)
                return;

            AlbumArtworkPalette? artwork=ActiveArtwork;
            Color color=artwork?.Primary ?? selectedColor;
            string status=artwork!=null?"Album palette • edge + lyrics":
                EnableAutoTheme.IsChecked==true?"Waiting for artwork • manual colors":"Manual colors active";
            if(ThemeStatus.Text!=status)ThemeStatus.Text=status;

            if(appliedTheme.HasValue&&appliedTheme.Value==color&&ReferenceEquals(appliedArtwork,artwork))
                return;
            appliedTheme=color;
            appliedArtwork=artwork;

            Brush preview;
            if(artwork!=null)
            {
                var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
                gradient.GradientStops.Add(new GradientStop(artwork.Primary,0));
                gradient.GradientStops.Add(new GradientStop(artwork.Secondary,.48));
                gradient.GradientStops.Add(new GradientStop(artwork.Tertiary,1));
                preview=gradient;
            }
            else preview=new SolidColorBrush(color);
            if(preview.CanFreeze)preview.Freeze();
            ThemePreview.Background=preview;

            animation.BaseColor=color;
            ApplyBorderPalette(artwork);
            lyricsController.UpdateVisualSettings(settings =>
            {
                AlbumArtworkPalette.SetForSettings(settings,artwork);
                settings.TextColor=artwork?.LyricText ?? selectedLyricsColor;
                settings.AccentColor=artwork?.LyricAccent ?? color;
            });

            overlay.UpdateLighting(
                color,
                ThicknessSlider.Value,
                RadiusSlider.Value,
                GlowSlider.Value,
                OpacitySlider.Value,
                MarginSlider.Value);
        }

        // ==========================================
        // EDGE LIGHTING SETTINGS
        // ==========================================

        private void LightingSettingsChanged(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing || applyingScopedPreset)
                return;

            ApplySettings();
        }

        private static Color ParsePaletteColor(string text, Color fallback)
        { try { return (Color)ColorConverter.ConvertFromString(text); } catch (FormatException) { return fallback; } catch (NotSupportedException) { return fallback; } }
        private void ApplySettings()
        {
            if (isClosing)
                return;

            animation.VisualsEnabled = EnableLighting.IsChecked == true && !EffectsSuppressed;
            ApplyBorderPalette(ActiveArtwork);
            animation.SelectionMode = (LightingSelectionMode.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Manual";
            AnimationMode.IsEnabled = animation.SelectionMode == "Manual";
            Color activeColor =
                GetActiveThemeColor();

            animation.BaseColor =
                activeColor;

            animation.Speed =
                SpeedSlider.Value;

            animation.Sensitivity =
                SensitivitySlider.Value;

            if (AnimationMode.SelectedItem
                is ComboBoxItem item)
            {
                animation.Mode =
                    item.Content?.ToString()
                    ?? "Static";
            }
            else
            {
                animation.Mode = "Static";
            }

            overlay.UpdateLighting(
                activeColor,
                ThicknessSlider.Value,
                RadiusSlider.Value,
                GlowSlider.Value,
                OpacitySlider.Value,
                MarginSlider.Value);

            if (EnableLighting.IsChecked == true && !EffectsSuppressed)
            {
                if (!overlay.IsVisible)
                    overlay.Show();
            }
            else
            {
                if (overlay.IsVisible)
                    overlay.Hide();
            }

            // Do not stop the audio engine when
            // edge lighting is disabled.
            //
            // Lyrics animations still need audio data.

            ApplyMusicTheme();
        }

        private void InitializeColorWheels()
        {
            HexColor.TextChanged += (_, _) => { if (!applyingScopedPreset) RefreshColorWheels(); };
            BorderSecondColor.TextChanged += (_, _) => { if (!applyingScopedPreset) RefreshColorWheels(); };
            BorderThirdColor.TextChanged += (_, _) => { if (!applyingScopedPreset) RefreshColorWheels(); };
            RefreshColorWheels();
        }
        private void RefreshColorWheels()
        {
            void Paint(Button button, Color color)
            {
                button.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = {
                    new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(color), Margin = new Thickness(0,0,6,0) },
                    new TextBlock { Text = "Choose", VerticalAlignment = VerticalAlignment.Center } } };
            }
            Paint(HexColorWheel, ParsePaletteColor(HexColor.Text, selectedColor));
            Paint(BorderSecondColorWheel, ParsePaletteColor(BorderSecondColor.Text, Colors.MediumPurple));
            Paint(BorderThirdColorWheel, ParsePaletteColor(BorderThirdColor.Text, Colors.HotPink));
            Paint(LyricsColorWheel, selectedLyricsColor);
        }
        private void OpenColorWheel(object sender, RoutedEventArgs e)
        {
            if (isClosing) return;
            TextBox? target = sender == HexColorWheel ? HexColor : sender == BorderSecondColorWheel ? BorderSecondColor : sender == BorderThirdColorWheel ? BorderThirdColor : null;
            Color initial = target == null ? selectedLyricsColor : ParsePaletteColor(target.Text, selectedColor);
            new ColorWheelWindow(this, initial, color => {
                if (isClosing) return;
                if (target != null) target.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
                else { selectedLyricsColor = color; RefreshColorWheels(); ApplyLyricsSettings(); }
            }).ShowDialog();
        }

        private void Color_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing)
                return;

            if (sender is Button button &&
                button.Tag is string hex)
            {
                HexColor.Text = hex;
            }
        }

        private void HexColor_Changed(
            object sender,
            TextChangedEventArgs e)
        {
            if (isClosing || applyingScopedPreset)
                return;

            try
            {
                selectedColor =
                    (Color)ColorConverter
                        .ConvertFromString(
                            HexColor.Text);

                appliedTheme = null;

                ApplySettings();
            }
            catch (FormatException)
            {
                // Ignore incomplete or invalid colors.
            }
            catch (NotSupportedException)
            {
                // Ignore unsupported color formats.
            }
        }

        // ==========================================
        // RESET ALL SETTINGS
        // ==========================================

        private void Reset_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (isClosing)
                return;

            selectedColor =
                Color.FromRgb(255, 52, 105);

            selectedLyricsColor =
                Colors.White;

            HexColor.Text = "#FF3469";
            RefreshColorWheels();

            // Lighting defaults.

            EnableLighting.IsChecked = true;

            ThicknessSlider.Value = 1;

            RadiusSlider.Value = 0;

            GlowSlider.Value = 65;

            OpacitySlider.Value = 100;

            MarginSlider.Value = 5;

            BorderPaletteMode.SelectedIndex = 0; BorderSecondColor.Text = "#A855F7"; BorderThirdColor.Text = "#EC4899";
            LightingSelectionMode.SelectedIndex = 0;
            AnimationMode.SelectedIndex = 0;

            SpeedSlider.Value = 50;

            SensitivitySlider.Value = 70;

            // Lyrics defaults.

            EnableLyrics.IsChecked = true;

            LyricsSizeSlider.Value = 48;

            LyricsOffsetSlider.Value = 0;
            LyricFont.SelectedIndex = 0;
            LyricX.Value = 50;
            LyricY.Value = 50;
            LyricOpacity.Value = 100;
            BackgroundModeSelector.SelectedIndex = 0;
            BackgroundTransparencySlider.Value = 100;
            SaveBackgroundMode();
            SaveBackgroundTransparency();
            LyricSpeed.Value = 100;
            LyricIntensity.Value = 100;
            LyricRotation.Value = 100;
            LyricGlow.Value = 50;
            LyricAnimations.IsChecked = true;
            LyricDecorations.IsChecked = true;
            LyricGlowEnabled.IsChecked = true;
            LyricNext.IsChecked = true;


            // Lyrics style defaults.

            updatingStyleControls = true;

            try
            {
                LyricsModeSelector.SelectedIndex = 0;

                SelectStyleInDropdown(
                    LyricsStyle.DynamicIsland);
            }
            finally
            {
                updatingStyleControls = false;
            }

            // Automatic theme defaults.

            EnableAutoTheme.IsChecked = true;

            appliedTheme = null;

            ApplySettings();

            ApplyLyricsSettings();

            ApplyMusicTheme();

            ApplyLyricsSelectionMode();
            SaveLyricsMode();
            AdvancedLyricsChanged(this, new RoutedEventArgs());
            SavePreferences();
        }
    }
}