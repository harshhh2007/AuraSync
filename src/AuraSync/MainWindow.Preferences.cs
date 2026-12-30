using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace AuraSync
{
    public partial class MainWindow
    {
        private static string PreferencesPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AuraSync", "settings-v1.json");
        private sealed class Preferences
        {
            public Preferences() { }
            public int Version { get; set; } = 1;
            public Dictionary<string,double> Sliders { get; set; } = new();
            public Dictionary<string,bool> Toggles { get; set; } = new();
            public Dictionary<string,int> Choices { get; set; } = new();
            public Dictionary<string,string> Colors { get; set; } = new();
            public string LyricsStyleName { get; set; } = "";
        }
        private Preferences CapturePreferences()
        {
            var p = new Preferences();
            p.Sliders[nameof(ThicknessSlider)] = ThicknessSlider.Value;
            p.Sliders[nameof(RadiusSlider)] = RadiusSlider.Value;
            p.Sliders[nameof(GlowSlider)] = GlowSlider.Value;
            p.Sliders[nameof(OpacitySlider)] = OpacitySlider.Value;
            p.Sliders[nameof(MarginSlider)] = MarginSlider.Value;
            p.Sliders[nameof(SpeedSlider)] = SpeedSlider.Value;
            p.Sliders[nameof(SensitivitySlider)] = SensitivitySlider.Value;
            p.Sliders[nameof(LyricsSizeSlider)] = LyricsSizeSlider.Value;
            p.Sliders[nameof(LyricsOffsetSlider)] = LyricsOffsetSlider.Value;
            p.Sliders[nameof(BackgroundTransparencySlider)] = BackgroundTransparencySlider.Value;
            p.Sliders[nameof(LyricX)] = LyricX.Value;
            p.Sliders[nameof(LyricY)] = LyricY.Value;
            p.Sliders[nameof(LyricOpacity)] = LyricOpacity.Value;
            p.Sliders[nameof(LyricSpeed)] = LyricSpeed.Value;
            p.Sliders[nameof(LyricIntensity)] = LyricIntensity.Value;
            p.Sliders[nameof(LyricRotation)] = LyricRotation.Value;
            p.Sliders[nameof(LyricGlow)] = LyricGlow.Value;
            p.Toggles[nameof(EnableLighting)] = EnableLighting.IsChecked == true;
            p.Toggles[nameof(EnableLyrics)] = EnableLyrics.IsChecked == true;
            p.Toggles[nameof(EnableAutoTheme)] = EnableAutoTheme.IsChecked == true;
            p.Toggles[nameof(LyricAnimations)] = LyricAnimations.IsChecked == true;
            p.Toggles[nameof(LyricDecorations)] = LyricDecorations.IsChecked == true;
            p.Toggles[nameof(LyricGlowEnabled)] = LyricGlowEnabled.IsChecked == true;
            p.Toggles[nameof(LyricNext)] = LyricNext.IsChecked == true;
            p.Choices[nameof(BorderPaletteMode)] = BorderPaletteMode.SelectedIndex;
            p.Choices[nameof(LightingSelectionMode)] = LightingSelectionMode.SelectedIndex;
            p.Choices[nameof(AnimationMode)] = AnimationMode.SelectedIndex;
            p.Choices[nameof(LyricFont)] = LyricFont.SelectedIndex;
            p.Choices[nameof(LyricsModeSelector)] = LyricsModeSelector.SelectedIndex;
            p.Colors[nameof(HexColor)] = HexColor.Text;
            p.Colors[nameof(BorderSecondColor)] = BorderSecondColor.Text;
            p.Colors[nameof(BorderThirdColor)] = BorderThirdColor.Text;
            p.Colors["LyricsColor"] = selectedLyricsColor.ToString();
            p.LyricsStyleName = GetSelectedStyle().ToString();
            return p;
        }
        private void SavePreferences()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
                string temp = PreferencesPath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(CapturePreferences(), new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, PreferencesPath, true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            { System.Diagnostics.Debug.WriteLine(ex); }
        }
        private void RestorePreferences()
        {
            Preferences? p;
            try { p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(PreferencesPath)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) { return; }
            ApplyPreferences(p);
        }
        private void ApplyPreferences(Preferences? p)
        {
            if (p == null || p.Version != 1) return;
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(ThicknessSlider), out var vThicknessSlider) && double.IsFinite(vThicknessSlider)) ThicknessSlider.Value = Math.Clamp(vThicknessSlider, ThicknessSlider.Minimum, ThicknessSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(RadiusSlider), out var vRadiusSlider) && double.IsFinite(vRadiusSlider)) RadiusSlider.Value = Math.Clamp(vRadiusSlider, RadiusSlider.Minimum, RadiusSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(GlowSlider), out var vGlowSlider) && double.IsFinite(vGlowSlider)) GlowSlider.Value = Math.Clamp(vGlowSlider, GlowSlider.Minimum, GlowSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(OpacitySlider), out var vOpacitySlider) && double.IsFinite(vOpacitySlider)) OpacitySlider.Value = Math.Clamp(vOpacitySlider, OpacitySlider.Minimum, OpacitySlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(MarginSlider), out var vMarginSlider) && double.IsFinite(vMarginSlider)) MarginSlider.Value = Math.Clamp(vMarginSlider, MarginSlider.Minimum, MarginSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(SpeedSlider), out var vSpeedSlider) && double.IsFinite(vSpeedSlider)) SpeedSlider.Value = Math.Clamp(vSpeedSlider, SpeedSlider.Minimum, SpeedSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(SensitivitySlider), out var vSensitivitySlider) && double.IsFinite(vSensitivitySlider)) SensitivitySlider.Value = Math.Clamp(vSensitivitySlider, SensitivitySlider.Minimum, SensitivitySlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricsSizeSlider), out var vLyricsSizeSlider) && double.IsFinite(vLyricsSizeSlider)) LyricsSizeSlider.Value = Math.Clamp(vLyricsSizeSlider, LyricsSizeSlider.Minimum, LyricsSizeSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricsOffsetSlider), out var vLyricsOffsetSlider) && double.IsFinite(vLyricsOffsetSlider)) LyricsOffsetSlider.Value = Math.Clamp(vLyricsOffsetSlider, LyricsOffsetSlider.Minimum, LyricsOffsetSlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(BackgroundTransparencySlider), out var vBackgroundTransparencySlider) && double.IsFinite(vBackgroundTransparencySlider)) BackgroundTransparencySlider.Value = Math.Clamp(vBackgroundTransparencySlider, BackgroundTransparencySlider.Minimum, BackgroundTransparencySlider.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricX), out var vLyricX) && double.IsFinite(vLyricX)) LyricX.Value = Math.Clamp(vLyricX, LyricX.Minimum, LyricX.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricY), out var vLyricY) && double.IsFinite(vLyricY)) LyricY.Value = Math.Clamp(vLyricY, LyricY.Minimum, LyricY.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricOpacity), out var vLyricOpacity) && double.IsFinite(vLyricOpacity)) LyricOpacity.Value = Math.Clamp(vLyricOpacity, LyricOpacity.Minimum, LyricOpacity.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricSpeed), out var vLyricSpeed) && double.IsFinite(vLyricSpeed)) LyricSpeed.Value = Math.Clamp(vLyricSpeed, LyricSpeed.Minimum, LyricSpeed.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricIntensity), out var vLyricIntensity) && double.IsFinite(vLyricIntensity)) LyricIntensity.Value = Math.Clamp(vLyricIntensity, LyricIntensity.Minimum, LyricIntensity.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricRotation), out var vLyricRotation) && double.IsFinite(vLyricRotation)) LyricRotation.Value = Math.Clamp(vLyricRotation, LyricRotation.Minimum, LyricRotation.Maximum);
            if (p.Sliders != null && p.Sliders.TryGetValue(nameof(LyricGlow), out var vLyricGlow) && double.IsFinite(vLyricGlow)) LyricGlow.Value = Math.Clamp(vLyricGlow, LyricGlow.Minimum, LyricGlow.Maximum);
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(EnableLighting), out var vEnableLighting)) EnableLighting.IsChecked = vEnableLighting;
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(EnableLyrics), out var vEnableLyrics)) EnableLyrics.IsChecked = vEnableLyrics;
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(EnableAutoTheme), out var vEnableAutoTheme)) EnableAutoTheme.IsChecked = vEnableAutoTheme;
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(LyricAnimations), out var vLyricAnimations)) LyricAnimations.IsChecked = vLyricAnimations;
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(LyricDecorations), out var vLyricDecorations)) LyricDecorations.IsChecked = vLyricDecorations;
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(LyricGlowEnabled), out var vLyricGlowEnabled)) LyricGlowEnabled.IsChecked = vLyricGlowEnabled;
            if (p.Toggles != null && p.Toggles.TryGetValue(nameof(LyricNext), out var vLyricNext)) LyricNext.IsChecked = vLyricNext;
            if (p.Choices != null && p.Choices.TryGetValue(nameof(BorderPaletteMode), out var vBorderPaletteMode) && vBorderPaletteMode >= 0 && vBorderPaletteMode < BorderPaletteMode.Items.Count) BorderPaletteMode.SelectedIndex = vBorderPaletteMode;
            if (p.Choices != null && p.Choices.TryGetValue(nameof(LightingSelectionMode), out var vLightingSelectionMode) && vLightingSelectionMode >= 0 && vLightingSelectionMode < LightingSelectionMode.Items.Count) LightingSelectionMode.SelectedIndex = vLightingSelectionMode;
            if (p.Choices != null && p.Choices.TryGetValue(nameof(AnimationMode), out var vAnimationMode) && vAnimationMode >= 0 && vAnimationMode < AnimationMode.Items.Count) AnimationMode.SelectedIndex = vAnimationMode;
            if (p.Choices != null && p.Choices.TryGetValue(nameof(LyricFont), out var vLyricFont) && vLyricFont >= 0 && vLyricFont < LyricFont.Items.Count) LyricFont.SelectedIndex = vLyricFont;
            if (p.Choices != null && p.Choices.TryGetValue(nameof(LyricsModeSelector), out var vLyricsModeSelector) && vLyricsModeSelector >= 0 && vLyricsModeSelector < LyricsModeSelector.Items.Count) LyricsModeSelector.SelectedIndex = vLyricsModeSelector;
            if (p.Colors != null && p.Colors.TryGetValue(nameof(HexColor), out var vHexColor) && !string.IsNullOrWhiteSpace(vHexColor)) HexColor.Text = ParsePaletteColor(vHexColor, ParsePaletteColor(HexColor.Text, Colors.White)).ToString();
            if (p.Colors != null && p.Colors.TryGetValue(nameof(BorderSecondColor), out var vBorderSecondColor) && !string.IsNullOrWhiteSpace(vBorderSecondColor)) BorderSecondColor.Text = ParsePaletteColor(vBorderSecondColor, ParsePaletteColor(BorderSecondColor.Text, Colors.White)).ToString();
            if (p.Colors != null && p.Colors.TryGetValue(nameof(BorderThirdColor), out var vBorderThirdColor) && !string.IsNullOrWhiteSpace(vBorderThirdColor)) BorderThirdColor.Text = ParsePaletteColor(vBorderThirdColor, ParsePaletteColor(BorderThirdColor.Text, Colors.White)).ToString();
            selectedColor = ParsePaletteColor(HexColor.Text, selectedColor);
            if (p.Colors != null && p.Colors.TryGetValue("LyricsColor", out var lyricColor) && !string.IsNullOrWhiteSpace(lyricColor)) selectedLyricsColor = ParsePaletteColor(lyricColor, selectedLyricsColor);
            if (Enum.TryParse<LyricsStyle>(p.LyricsStyleName, out var style) && Enum.IsDefined(typeof(LyricsStyle), style)) SelectStyleInDropdown(style);
            lyricsController.SetBackgroundTransparency(BackgroundTransparencySlider.Value);
            RefreshColorWheels();
        }
    }
}
