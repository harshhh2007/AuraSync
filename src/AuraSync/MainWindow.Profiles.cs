using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace AuraSync
{
 public partial class MainWindow
 {
  private sealed class Profile { public Profile() {} public string Name {get;set;} = ""; public string Match {get;set;} = ""; public Preferences Settings {get;set;} = new(); }
  private List<Profile> profiles = new();
  private bool autoProfiles;
  private sealed class ProfileStore { public ProfileStore() {} public bool Automatic {get;set;} public List<Profile> Items {get;set;} = new(); }
  private static string ProfilesPath => Path.Combine(Path.GetDirectoryName(PreferencesPath)!, "profiles-v1.json");
  private static JsonSerializerOptions ProfileJson => new() { WriteIndented = true };
  private void LoadProfiles() { try { if (!File.Exists(ProfilesPath)) return; var data=JsonSerializer.Deserialize<ProfileStore>(File.ReadAllText(ProfilesPath)); if(data==null)return; profiles=data.Items?.Where(ValidProfile).ToList() ?? new(); autoProfiles=data.Automatic; } catch(Exception ex) { MessageBox.Show("Could not load profiles: "+ex.Message); } }
  private static bool ValidProfile(Profile p) => p != null && !string.IsNullOrWhiteSpace(p.Name) && p.Name.Length <= 100 && p.Settings != null && p.Settings.Version == 1;
  private void SaveProfiles() { Directory.CreateDirectory(Path.GetDirectoryName(ProfilesPath)!); File.WriteAllText(ProfilesPath+".tmp",JsonSerializer.Serialize(new ProfileStore { Automatic=autoProfiles, Items=profiles },ProfileJson)); File.Move(ProfilesPath+".tmp",ProfilesPath,true); }
  private void ActivateProfile(Profile p) { ApplyPreferences(p.Settings); ApplySettings(); ApplyLyricsSettings(); AdvancedLyricsChanged(this,new RoutedEventArgs()); ApplyLyricsSelectionMode(); ApplyMusicTheme(); SavePreferences(); }
  private void ApplyAutomaticProfile() { if(!autoProfiles || currentMusic==null || !currentMusic.IsPlaying)return; var text=$"{currentMusic.Title}|{currentMusic.Artist}|{currentMusic.Source}"; var p=profiles.FirstOrDefault(q=>!string.IsNullOrWhiteSpace(q.Match)&&text.Contains(q.Match,StringComparison.OrdinalIgnoreCase)); if(p!=null) ActivateProfile(p); }
  private Profile Builtin(string name,string a,string b,int effect,string lyric) { var p=CapturePreferences(); p.Colors[nameof(HexColor)]=a; p.Colors[nameof(BorderSecondColor)]=b; p.Colors["LyricsColor"]="#FFFFFF"; p.Choices[nameof(BorderPaletteMode)]=2; p.Choices[nameof(LightingSelectionMode)]=0; p.Choices[nameof(AnimationMode)]=effect; p.Choices[nameof(LyricsModeSelector)]=0; p.LyricsStyleName=lyric; p.Toggles[nameof(EnableAutoTheme)]=false; p.Toggles[nameof(EnableLighting)]=true; p.Toggles[nameof(EnableLyrics)]=true; p.Sliders[nameof(ThicknessSlider)]=3; p.Sliders[nameof(GlowSlider)]=75; return new Profile{Name=name,Settings=p}; }
  private void ManageProfiles_Click(object sender,RoutedEventArgs e) {
   var win=new Window {Title="AuraSync • Presets",Owner=this,Width=520,Height=620,MinWidth=420,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
   StylePhase23Dialog(win);
   var panel=new StackPanel {Margin=new Thickness(20)}; win.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   void Label(string s)=>panel.Children.Add(new TextBlock{Text=s,Margin=new Thickness(0,10,0,5),TextWrapping=TextWrapping.Wrap});
   void Button(string s,Action a){var b=new Button{Content=s,Margin=new Thickness(0,3,0,3),Padding=new Thickness(8)}; b.Click+=(_,_)=>{try{a();}catch(Exception ex){MessageBox.Show(win,ex.Message,"AuraSync");}};panel.Children.Add(b);}
   Label("Premium presets"); var built=new ComboBox{ItemsSource=new[]{"Cyberpunk","Aurora","Midnight","Fire & Ice","Romantic","Minimal White"},SelectedIndex=0};panel.Children.Add(built);
   Button("Apply premium preset",()=>{var p=built.SelectedIndex switch {0=>Builtin("Cyberpunk","#EC4899","#22D3EE",10,"NeonCyberpunk"),1=>Builtin("Aurora","#22C55E","#6366F1",8,"DreamyLofi"),2=>Builtin("Midnight","#4338CA","#A855F7",13,"Cinematic"),3=>Builtin("Fire & Ice","#F97316","#38BDF8",17,"KineticCollage"),4=>Builtin("Romantic","#FB7185","#F9A8D4",18,"RomanticAesthetic"),_=>Builtin("Minimal White","#FFFFFF","#FFFFFF",0,"Minimalist")}; ActivateProfile(p);});
   Label("Saved profiles"); var list=new ListBox{Height=110,DisplayMemberPath="Name"};panel.Children.Add(list); void Refresh(){list.ItemsSource=null;list.ItemsSource=profiles;}
   Label("Profile name");var name=new TextBox();panel.Children.Add(name);Label("Automatic match (song, artist or source substring; blank disables)");var match=new TextBox();panel.Children.Add(match);list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is Profile p){name.Text=p.Name;match.Text=p.Match;}};Refresh();
   Profile Selected()=>list.SelectedItem as Profile ?? throw new InvalidOperationException("Select a saved profile first.");
   string Name(){var n=name.Text.Trim();if(n.Length==0||n.Length>100)throw new InvalidOperationException("Enter a name of 1–100 characters.");return n;}
   void Unique(string n,Profile? except=null){if(profiles.Any(p=>p!=except&&string.Equals(p.Name,n,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("That name already exists.");}
   Button("Save current settings as new",()=>{var n=Name();Unique(n);profiles.Add(new Profile{Name=n,Match=match.Text.Trim(),Settings=CapturePreferences()});SaveProfiles();Refresh();});
   Button("Apply selected",()=>ActivateProfile(Selected()));
   Button("Rename / update automatic match",()=>{var p=Selected();var n=Name();Unique(n,p);p.Name=n;p.Match=match.Text.Trim();SaveProfiles();Refresh();});
   Button("Replace selected settings with current",()=>{Selected().Settings=CapturePreferences();SaveProfiles();});
   Button("Delete selected",()=>{var p=Selected();if(MessageBox.Show(win,"Delete "+p.Name+"?","AuraSync",MessageBoxButton.YesNo)==MessageBoxResult.Yes){profiles.Remove(p);SaveProfiles();Refresh();}});
   Button("Export selected JSON",()=>{var p=Selected();var d=new SaveFileDialog{Filter="JSON profile|*.json",FileName="AuraSync-profile.json"};if(d.ShowDialog(win)==true)File.WriteAllText(d.FileName,JsonSerializer.Serialize(p,ProfileJson));});
   Button("Import JSON profile",()=>{var d=new OpenFileDialog{Filter="JSON profile|*.json"};if(d.ShowDialog(win)!=true)return;if(new FileInfo(d.FileName).Length>1048576)throw new InvalidOperationException("Profile exceeds 1 MB.");var p=JsonSerializer.Deserialize<Profile>(File.ReadAllText(d.FileName));if(p==null||!ValidProfile(p))throw new InvalidOperationException("Invalid profile.");Unique(p.Name);profiles.Add(p);SaveProfiles();Refresh();});
   var auto=new CheckBox{Content="Enable automatic profile switching",IsChecked=autoProfiles,Foreground=System.Windows.Media.Brushes.White,Margin=new Thickness(0,12,0,0)};panel.Children.Add(auto);auto.Click+=(_,_)=>{try{autoProfiles=auto.IsChecked==true;SaveProfiles();}catch(Exception ex){MessageBox.Show(win,ex.Message);}};win.ShowDialog();
  }
 }
}
