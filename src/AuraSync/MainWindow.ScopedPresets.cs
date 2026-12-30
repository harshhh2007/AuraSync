using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace AuraSync
{
    public partial class MainWindow
    {
        private bool applyingScopedPreset;
        private const int PresetVersion = 1;
        private const int MaxPresetBytes = 128 * 1024;

        // Data only: a preset cannot add executable renderers or alter other settings.
        private sealed class ScopedPreset
        {
            public ScopedPreset() { }
            public int Version { get; set; }
            public string? Kind { get; set; }
            public string? Name { get; set; }
            public Dictionary<string,double>? Sliders { get; set; }
            public Dictionary<string,bool>? Toggles { get; set; }
            public Dictionary<string,string>? Choices { get; set; }
            public Dictionary<string,string>? Colors { get; set; }
            public string? LyricsStyle { get; set; }
        }

        private static readonly JsonSerializerOptions ScopedPresetJson = new()
        {
            WriteIndented = true, MaxDepth = 12,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        private Dictionary<string,Slider> PresetSliders(bool lyrics) => lyrics
            ? new() {
                [nameof(LyricsSizeSlider)] = LyricsSizeSlider,
                [nameof(LyricsOffsetSlider)] = LyricsOffsetSlider,
                [nameof(BackgroundTransparencySlider)] = BackgroundTransparencySlider,
                [nameof(LyricX)] = LyricX, [nameof(LyricY)] = LyricY,
                [nameof(LyricOpacity)] = LyricOpacity, [nameof(LyricSpeed)] = LyricSpeed,
                [nameof(LyricIntensity)] = LyricIntensity, [nameof(LyricRotation)] = LyricRotation,
                [nameof(LyricGlow)] = LyricGlow
            }
            : new() {
                [nameof(ThicknessSlider)] = ThicknessSlider, [nameof(RadiusSlider)] = RadiusSlider,
                [nameof(GlowSlider)] = GlowSlider, [nameof(OpacitySlider)] = OpacitySlider,
                [nameof(MarginSlider)] = MarginSlider, [nameof(SpeedSlider)] = SpeedSlider,
                [nameof(SensitivitySlider)] = SensitivitySlider
            };

        private Dictionary<string,CheckBox> PresetToggles(bool lyrics) => lyrics
            ? new() {
                [nameof(EnableLyrics)] = EnableLyrics, [nameof(LyricAnimations)] = LyricAnimations,
                [nameof(LyricDecorations)] = LyricDecorations, [nameof(LyricGlowEnabled)] = LyricGlowEnabled,
                [nameof(LyricNext)] = LyricNext
            }
            : new() { [nameof(EnableLighting)] = EnableLighting };

        private Dictionary<string,ComboBox> PresetChoices(bool lyrics) => lyrics
            ? new() { [nameof(LyricFont)] = LyricFont, [nameof(LyricsModeSelector)] = LyricsModeSelector }
            : new() { [nameof(BorderPaletteMode)] = BorderPaletteMode,
                [nameof(LightingSelectionMode)] = LightingSelectionMode, [nameof(AnimationMode)] = AnimationMode };

        // Use stable choice names, not list indices, and never interpret imported code.
        private static string ChoiceId(ComboBoxItem item) =>
            item.Tag is string tag ? tag : item.Content?.ToString() ?? "";

        private static ComboBoxItem? FindPresetChoice(ComboBox box, string id) =>
            box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => ChoiceId(i) == id);

        private static string PresetColor(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

        private ScopedPreset CaptureScopedPreset(bool lyrics, string name)
        {
            var colors = lyrics
                ? new Dictionary<string,string> { ["LyricsColor"] = PresetColor(selectedLyricsColor) }
                : new Dictionary<string,string> {
                    [nameof(HexColor)] = PresetColor(selectedColor),
                    [nameof(BorderSecondColor)] = PresetColor(ParsePaletteColor(BorderSecondColor.Text,Colors.MediumPurple)),
                    [nameof(BorderThirdColor)] = PresetColor(ParsePaletteColor(BorderThirdColor.Text,Colors.HotPink))
                };
            return new ScopedPreset {
                Version = PresetVersion, Kind = lyrics ? "lyrics" : "edge", Name = name,
                Sliders = PresetSliders(lyrics).ToDictionary(p=>p.Key,p=>p.Value.Value),
                Toggles = PresetToggles(lyrics).ToDictionary(p=>p.Key,p=>p.Value.IsChecked == true),
                Choices = PresetChoices(lyrics).ToDictionary(p=>p.Key,p=>ChoiceId((ComboBoxItem)p.Value.SelectedItem)),
                Colors = colors, LyricsStyle = lyrics ? GetSelectedStyle().ToString() : null
            };
        }

        private static void RequirePresetKeys<T>(Dictionary<string,T>? values, IEnumerable<string> expected, string section)
        {
            var keys = new HashSet<string>(expected,StringComparer.Ordinal);
            if (values == null || !keys.SetEquals(values.Keys))
                throw new InvalidDataException("Missing or unexpected preset fields in " + section + ".");
        }

        private static Color ReadPresetColor(string? value)
        {
            if (value == null || (value.Length != 7 && value.Length != 9) || value[0] != '#' ||
                !value.Skip(1).All(Uri.IsHexDigit))
                throw new InvalidDataException("Colors must use #RRGGBB or #AARRGGBB.");
            return (Color)ColorConverter.ConvertFromString(value);
        }

        private void ValidateScopedPreset(ScopedPreset p, bool lyrics)
        {
            if (p.Version != PresetVersion)
                throw new InvalidDataException("Unsupported preset version.");
            if (p.Kind != (lyrics ? "lyrics" : "edge"))
                throw new InvalidDataException("Wrong preset type. Use the matching Lyrics or Edge lighting page.");
            if (string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 100 || p.Name.Any(char.IsControl))
                throw new InvalidDataException("Preset name must contain 1–100 printable characters.");
            var sliders = PresetSliders(lyrics);
            var toggles = PresetToggles(lyrics);
            var choices = PresetChoices(lyrics);
            RequirePresetKeys(p.Sliders,sliders.Keys,"Sliders");
            RequirePresetKeys(p.Toggles,toggles.Keys,"Toggles");
            RequirePresetKeys(p.Choices,choices.Keys,"Choices");
            RequirePresetKeys(p.Colors,lyrics ? new[] {"LyricsColor"} :
                new[] {nameof(HexColor),nameof(BorderSecondColor),nameof(BorderThirdColor)},"Colors");
            foreach (var pair in p.Sliders!)
            {
                var slider = sliders[pair.Key];
                if (!double.IsFinite(pair.Value) || pair.Value < slider.Minimum || pair.Value > slider.Maximum)
                    throw new InvalidDataException("Out-of-range value: " + pair.Key);
            }
            foreach (var pair in p.Choices!)
                if (pair.Value == null || FindPresetChoice(choices[pair.Key],pair.Value) == null)
                    throw new InvalidDataException("Unsupported choice: " + pair.Key);
            foreach (var item in p.Colors!) _ = ReadPresetColor(item.Value);
            if (lyrics)
            {
                if (p.LyricsStyle == null ||
                    !Enum.GetNames(typeof(LyricsStyle)).Contains(p.LyricsStyle,StringComparer.Ordinal) ||
                    !LyricsStyleSelector.Items.OfType<ListBoxItem>().Any(i=>i.Tag is LyricsStyle ls && ls.ToString()==p.LyricsStyle))
                    throw new InvalidDataException("This lyrics style is not installed.");
            }
            else if (p.LyricsStyle != null) throw new InvalidDataException("Edge presets cannot contain lyrics styles.");
        }

        private static void RejectDuplicatePresetKeys(JsonElement node)
        {
            if (node.ValueKind == JsonValueKind.Object)
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach(var property in node.EnumerateObject())
                {
                    if(!names.Add(property.Name))throw new InvalidDataException("Duplicate preset field.");
                    RejectDuplicatePresetKeys(property.Value);
                }
            }
            else if (node.ValueKind == JsonValueKind.Array)
                foreach(var item in node.EnumerateArray())RejectDuplicatePresetKeys(item);
        }

        private ScopedPreset ReadScopedPreset(string path,bool lyrics)
        {
            using var stream = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if (stream.Length <= 0 || stream.Length > MaxPresetBytes) throw new InvalidDataException("Preset must be smaller than 128 KB.");
            byte[] data = new byte[(int)stream.Length];
            stream.ReadExactly(data);
            // Allow UTF-8 BOM from common Windows text editors.
            ReadOnlyMemory<byte> json = data;
            if (data.Length >= 3 && data[0]==0xEF && data[1]==0xBB && data[2]==0xBF) json=json.Slice(3);
            using var doc = JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth=12 });
            RejectDuplicatePresetKeys(doc.RootElement);
            var p = doc.RootElement.Deserialize<ScopedPreset>(ScopedPresetJson) ?? throw new InvalidDataException("Empty preset.");
            ValidateScopedPreset(p,lyrics);
            return p;
        }

        private void ApplyScopedPresetValues(ScopedPreset p,bool lyrics)
        {
            // Validate the entire file before touching any controls.
            ValidateScopedPreset(p,lyrics);
            bool wasUpdating = updatingStyleControls;
            applyingScopedPreset = true;
            updatingStyleControls = true;
            try
            {
                var sliders = PresetSliders(lyrics);
                var toggles = PresetToggles(lyrics);
                var choices = PresetChoices(lyrics);
                foreach(var item in p.Sliders!) sliders[item.Key].Value = item.Value;
                foreach(var item in p.Toggles!) toggles[item.Key].IsChecked = item.Value;
                foreach(var item in p.Choices!) choices[item.Key].SelectedItem = FindPresetChoice(choices[item.Key],item.Value);
                if (lyrics)
                {
                    selectedLyricsColor = ReadPresetColor(p.Colors!["LyricsColor"]);
                    SelectStyleInDropdown(Enum.Parse<LyricsStyle>(p.LyricsStyle!));
                }
                else
                {
                    selectedColor = ReadPresetColor(p.Colors![nameof(HexColor)]);
                    HexColor.Text = PresetColor(selectedColor);
                    BorderSecondColor.Text = PresetColor(ReadPresetColor(p.Colors[nameof(BorderSecondColor)]));
                    BorderThirdColor.Text = PresetColor(ReadPresetColor(p.Colors[nameof(BorderThirdColor)]));
                }
            }
            finally { applyingScopedPreset = false; updatingStyleControls = wasUpdating; }

            // Explicitly refresh only the affected renderer; the existing shared album theme stays unchanged.
            RefreshColorWheels();
            if (lyrics)
            {
                lyricsController.SetBackgroundTransparency(BackgroundTransparencySlider.Value);
                ApplyLyricsSettings();
                AdvancedLyricsChanged(this,new RoutedEventArgs());
                ApplyLyricsSelectionMode();
                SaveLyricsMode();
                SaveBackgroundTransparency();
                QueueOverlayLayerUpdate();
            }
            else
            {
                appliedTheme = null;
                ApplySettings();
            }
            SavePreferences();
        }

        private void ScopedPreset_Click(object sender,RoutedEventArgs e)
        {
            if (isClosing || sender is not Button button || button.Tag is not string action) return;
            bool lyrics = action.StartsWith("lyrics-",StringComparison.Ordinal);
            if(action != "lyrics-import" && action != "lyrics-export" && action != "edge-import" && action != "edge-export")return;
            string scope = lyrics ? "Lyrics animation" : "Edge lighting";
            string extension = lyrics ? ".auralyrics" : ".auraedge";
            string filter = $"{scope} preset|*{extension}|JSON preset|*.json";
            try
            {
                if(action.EndsWith("-export",StringComparison.Ordinal))
                {
                    var dialog = new SaveFileDialog { Title="Export "+scope+" preset", Filter=filter,
                        DefaultExt=extension, AddExtension=true, FileName=lyrics?"My lyrics preset":"My edge preset" };
                    if (dialog.ShowDialog(this)!=true)return;
                    string name=Path.GetFileNameWithoutExtension(dialog.FileName).Trim();
                    var preset=CaptureScopedPreset(lyrics,name);
                    ValidateScopedPreset(preset,lyrics);
                    File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(preset,ScopedPresetJson));
                    return;
                }
                var open = new OpenFileDialog { Title="Import "+scope+" preset", Filter=filter,
                    CheckFileExists=true, Multiselect=false };
                if(open.ShowDialog(this)!=true)return;
                var incoming=ReadScopedPreset(open.FileName,lyrics);
                string description=lyrics ? $"Style: {incoming.LyricsStyle}\nMode: {incoming.Choices![nameof(LyricsModeSelector)]}" :
                    $"Effect: {incoming.Choices![nameof(AnimationMode)]}\nPalette: {incoming.Choices[nameof(BorderPaletteMode)]}";
                string theme=EnableAutoTheme.IsChecked==true ?
                    "\n\nAlbum artwork colors are enabled; imported manual colors may be overridden while artwork is available." : "";
                string automatic=autoProfiles ? "\n\nAutomatic combined profiles may replace these settings when the song changes." : "";
                if(MessageBox.Show(this,$"Apply {incoming.Name}?\n\n{description}\n\nOnly {scope.ToLowerInvariant()} preset settings will be replaced. Shared album theme settings are unchanged.{theme}{automatic}",
                    "Import "+scope,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                var original=CaptureScopedPreset(lyrics,"Previous settings");
                try { ApplyScopedPresetValues(incoming,lyrics); }
                catch
                {
                    try { ApplyScopedPresetValues(original,lyrics); }
                    catch(Exception rollbackError) { ProductLog(rollbackError); }
                    throw;
                }
            }
            catch(Exception ex)
            {
                MessageBox.Show(this,"Preset could not be processed.\n"+ex.Message,"AuraSync",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }
    }
}
