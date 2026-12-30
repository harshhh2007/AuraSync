
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace AuraSync
{
    public partial class EdgeOverlay : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(
            IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(
            IntPtr hWnd, int nIndex, int dwNewLong);

        private readonly SolidColorBrush legacyBrush = new SolidColorBrush(Color.FromRgb(255,52,105));
        private bool advancedActive;

        private void SetLegacyColor(Color color)
        {
            if (legacyBrush.Color != color) legacyBrush.Color = color;
            if (GlowEffect.Color != color) GlowEffect.Color = color;
        }

        public EdgeOverlay()
        {
            InitializeComponent();
            GlowBorder.BorderBrush = legacyBrush;
            SharpBorder.BorderBrush = legacyBrush;

            // Automatically fit the primary display
            FitDisplay();

            // Enable click-through functionality
            SourceInitialized += (_, _) =>
            {
                IntPtr handle =
                    new WindowInteropHelper(this).Handle;

                int style = GetWindowLong(
                    handle, GWL_EXSTYLE);

                SetWindowLong(
                    handle,
                    GWL_EXSTYLE,
                    style | WS_EX_TRANSPARENT
                          | WS_EX_NOACTIVATE);
                FitDisplay();
            };

            // Detect display settings changes
            SystemEvents.DisplaySettingsChanged
                += DisplayChanged;

            // Clean up when the overlay closes
            Closed += (_, _) =>
            {
                SystemEvents.DisplaySettingsChanged
                    -= DisplayChanged;
            };
        }

        // Automatically adjust screen dimensions
        public void RefreshDisplayTarget() => FitDisplay();

        private void FitDisplay()
        {
            DisplayTarget.Fit(this);
        }

        private void DisplayChanged(
            object? sender, EventArgs e)
        {
            Dispatcher.Invoke(FitDisplay);
        }

        // Update user customization settings
        public void UpdateLighting(
            Color color,
            double thickness,
            double radius,
            double glow,
            double opacity,
            double margin)
        {
            SetLegacyColor(color);

            // Update border thickness
            GlowBorder.BorderThickness =
                new Thickness(thickness);

            SharpBorder.BorderThickness =
                new Thickness(thickness);

            // Update corner radius
            GlowBorder.CornerRadius =
                new CornerRadius(radius);

            SharpBorder.CornerRadius =
                new CornerRadius(radius);

            // Update distance from screen edge
            GlowBorder.Margin =
                new Thickness(margin);

            SharpBorder.Margin =
                new Thickness(margin);

            // Update glow effect
            GlowEffect.BlurRadius = glow * 0.8;
            GlowEffect.Opacity = glow / 100.0;

            AdvancedSurface.Configure(thickness, radius, glow, opacity, margin);
            // Update overlay opacity
            // Advanced opacity is applied once, inside the surface.
            Opacity = advancedActive ? 1 : Math.Clamp(opacity / 100.0, 0, 1);
        }

        public void UpdateBorderFrame(BorderLightingFrame frame, double opacity)
        {
            if (advancedActive != frame.Advanced)
            {
                advancedActive = frame.Advanced;
                AdvancedSurface.Visibility = advancedActive ? Visibility.Visible : Visibility.Collapsed;
                GlowBorder.Visibility = SharpBorder.Visibility = advancedActive ? Visibility.Collapsed : Visibility.Visible;
            }
            if (advancedActive)
            {
                if (Opacity != 1) Opacity = 1;
                AdvancedSurface.Update(frame, opacity);
            }
            else UpdateAnimationFrame(frame.LegacyColor, frame.LegacyIntensity, opacity);
        }

        // Update real-time animation frames
        public void UpdateAnimationFrame(
            Color color,
            double intensity,
            double baseOpacity)
        {
            SetLegacyColor(color);
            double alpha = Math.Clamp(intensity * baseOpacity / 100.0, 0, 1);
            if (Opacity != alpha) Opacity = alpha;
        }
    }
}
