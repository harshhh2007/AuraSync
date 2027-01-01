using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace AuraSync;
public partial class MainWindow
{
    private sealed class ProductOptions { public bool MinimizeToTray {get;set;} = false; public bool CloseToTray {get;set;} public bool StartHidden {get;set;} public bool ProtectFullscreen {get;set;} = true; public string Monitor {get;set;} = ""; public int AnimationFps {get;set;} = 0; public bool AdaptiveFps {get;set;} = true; public bool BatterySaver {get;set;} = true; public bool SoftwareRendering {get;set;} = false; }
    private ProductOptions product = new();
    private Forms.NotifyIcon? tray;
    private System.Drawing.Icon? brandedTrayIcon;
    private HwndSource? hotkeySource;
    private readonly DispatcherTimer productTimer = new() { Interval = TimeSpan.FromMilliseconds(750) };
    private bool exitRequested, effectsPaused, fullscreenBlocked;
    private bool restoringProductWindow;
    private bool EffectsSuppressed => effectsPaused || fullscreenBlocked;
    private static string ProductPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraSync","product-v1.json");
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h,int id);
    private void InitializeProduct()
    {
        try { if(File.Exists(ProductPath)) product=JsonSerializer.Deserialize<ProductOptions>(File.ReadAllText(ProductPath)) ?? new(); } catch(Exception ex) { ProductLog(ex); }
        DisplayTarget.DeviceName=product.Monitor;
        ApplyRenderMode();
        animation.HasActiveLyrics=()=>lyricsController.Enabled && currentMusic?.IsPlaying==true;
        RefreshFrameLimit(true);
        var menu=new Forms.ContextMenuStrip();
        void Add(string title,Action action) => menu.Items.Add(title,null,(_,_)=>Dispatcher.Invoke(action));
        Add("Open AuraSync",OpenProductWindow); Add("Toggle lyrics",()=>EnableLyrics.IsChecked=EnableLyrics.IsChecked!=true); Add("Toggle edge lighting",()=>EnableLighting.IsChecked=EnableLighting.IsChecked!=true); Add("Presets",()=>{OpenProductWindow();ManageProfiles_Click(this,new RoutedEventArgs());}); Add("Pause / resume effects",ToggleEffects); Add("Settings",()=>{OpenProductWindow();ProductSettings_Click(this,new RoutedEventArgs());}); Add("Software update",OpenUpdateCenter); Add("Exit AuraSync",()=>{exitRequested=true;Close();});
        try { using var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/AuraSync.ico"))?.Stream; if(resource != null) { using var icon = new System.Drawing.Icon(resource); brandedTrayIcon = (System.Drawing.Icon)icon.Clone(); } } catch(Exception ex) { ProductLog(ex); }
        tray=new Forms.NotifyIcon { Icon=brandedTrayIcon ?? System.Drawing.SystemIcons.Application,Text="AuraSync",ContextMenuStrip=menu,Visible=true };
        tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(OpenProductWindow);
        tray.BalloonTipClicked+=(_,_)=>Dispatcher.Invoke(OpenUpdateCenter);
        StateChanged+=(_,_)=>{if(!restoringProductWindow && product.MinimizeToTray && tray?.Visible==true && WindowState==WindowState.Minimized) Hide();};
        Activated+=(_,_)=>{if(!isClosing) { Topmost=true; QueueOverlayLayerUpdate(); }};
        Deactivated+=(_,_)=>{if(!isClosing) Topmost=false;};
        Closing+=(_,e)=>{if(!exitRequested && product.CloseToTray && tray?.Visible==true){e.Cancel=true;Hide();}};
        SourceInitialized+=(_,_)=>{hotkeySource=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle); if(hotkeySource==null)return;hotkeySource.AddHook(ProductHotkey);foreach(var pair in new[]{(1,65),(2,76),(3,69),(4,80)}) if(!RegisterHotKey(hotkeySource.Handle,pair.Item1,0x4003,(uint)pair.Item2)) ProductLog(new InvalidOperationException("Hotkey unavailable: "+pair.Item2));};
        Loaded+=(_,_)=>{if(product.StartHidden && tray?.Visible==true) Hide();};
        productTimer.Tick+=(_,_)=>{RefreshFrameLimit();bool blocked=product.ProtectFullscreen && DisplayTarget.ForegroundFullscreen();if(blocked!=fullscreenBlocked){fullscreenBlocked=blocked;RefreshEffects();}};
        productTimer.Start();
    }
    private long nextDisplayQuery;
    private int detectedHz=60;
    private void ApplyRenderMode()
    {
        System.Windows.Media.RenderOptions.ProcessRenderMode=product.SoftwareRendering?RenderMode.SoftwareOnly:RenderMode.Default;
    }
    private void RefreshFrameLimit(bool force=false)
    {
        long now=Environment.TickCount64;
        if(force||now>=nextDisplayQuery){detectedHz=DisplayTarget.RefreshRate();nextDisplayQuery=now+5000;}
        animation.TargetFps=product.AnimationFps<=0?detectedHz:Math.Min(detectedHz,Math.Max(30,product.AnimationFps));
        if(animation.AdaptiveFps!=product.AdaptiveFps)AdaptiveQualityEngine.Reset();
        animation.AdaptiveFps=product.AdaptiveFps;
        animation.BatteryLimited=product.BatterySaver&&Forms.SystemInformation.PowerStatus.PowerLineStatus==Forms.PowerLineStatus.Offline;
    }
    private void OpenProductWindow()
    {
        if(isClosing || exitRequested) return;
        restoringProductWindow=true;
        try
        {
            ShowInTaskbar=true;
            WindowState=WindowState.Normal;
            if(!IsVisible) Show();
            Topmost=true;
            Activate();
            RaiseWithoutActivation(this);
            Focus();
            if(!IsActive) Topmost=false;
        }
        finally { restoringProductWindow=false; }
    }
    private void ToggleEffects(){effectsPaused=!effectsPaused;RefreshEffects();}
    private void RefreshEffects(){ApplySettings();ApplyLyricsSettings();}
    private IntPtr ProductHotkey(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){if(msg!=0x312)return IntPtr.Zero;handled=true;switch(w.ToInt32()){case 1:OpenProductWindow();break;case 2:EnableLyrics.IsChecked=EnableLyrics.IsChecked!=true;break;case 3:EnableLighting.IsChecked=EnableLighting.IsChecked!=true;break;case 4:ToggleEffects();break;}return IntPtr.Zero;}
    private void DisposeProduct(){productTimer.Stop();if(hotkeySource!=null){for(int i=1;i<=4;i++)UnregisterHotKey(hotkeySource.Handle,i);hotkeySource.RemoveHook(ProductHotkey);hotkeySource=null;}if(tray!=null){tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Dispose();tray=null;}brandedTrayIcon?.Dispose();brandedTrayIcon=null;}
    private static void ProductLog(Exception ex){try{Directory.CreateDirectory(Path.GetDirectoryName(ProductPath)!);var path=Path.Combine(Path.GetDirectoryName(ProductPath)!,"product-errors.log");if(File.Exists(path)&&new FileInfo(path).Length>1000000)File.Delete(path);File.AppendAllText(path,DateTime.Now+" "+ex+Environment.NewLine);}catch{}}
    private void ProductSettings_Click(object sender,RoutedEventArgs e){
        var win=new Window{Title="AuraSync • Display and performance",Owner=this,Width=480,Height=570,MinWidth=410,MinHeight=390,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        StylePhase23Dialog(win);
        var panel=new StackPanel{Margin=new Thickness(22)};
        win.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        panel.Children.Add(new TextBlock{Text="Display & performance",FontSize=22,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,18)});
        CheckBox Check(string title,bool value){var c=new CheckBox{Content=title,IsChecked=value,Margin=new Thickness(0,6,0,6)};panel.Children.Add(c);return c;}
        var min=Check("Minimize to tray",product.MinimizeToTray);var close=Check("Close to tray",product.CloseToTray);var hidden=Check("Start hidden",product.StartHidden);var full=Check("Hide effects over fullscreen applications",product.ProtectFullscreen);
        using var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");var startup=Check("Start with Windows",run?.GetValue("AuraSync")!=null);panel.Children.Add(new TextBlock{Text="Target display"});var displays=new ComboBox{Margin=new Thickness(0,6,0,12)};displays.Items.Add("Primary display");foreach(var screen in Forms.Screen.AllScreens)displays.Items.Add(screen.DeviceName);displays.SelectedItem=product.Monitor; if(displays.SelectedIndex<0)displays.SelectedIndex=0;panel.Children.Add(displays);
        var rateLabel=new TextBlock();panel.Children.Add(rateLabel);
        var fps=new ComboBox{Margin=new Thickness(0,6,0,12)};panel.Children.Add(fps);
        void PopulateRates(){int hz=DisplayTarget.RefreshRate(displays.SelectedIndex<=0?"":displays.SelectedItem?.ToString());rateLabel.Text=$"Animation FPS • detected {hz} Hz";fps.Items.Clear();fps.Items.Add(new ComboBoxItem{Content="Auto (display maximum)",Tag=0});foreach(int rate in System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Append(new[]{30,60,90,120,144,165,180,240,360},hz)),x=>x)){fps.Items.Add(new ComboBoxItem{Content=$"{rate} FPS",Tag=rate,IsEnabled=rate<=hz});}fps.SelectedIndex=0;foreach(ComboBoxItem item in fps.Items)if(item.IsEnabled&&(int)item.Tag==product.AnimationFps)fps.SelectedItem=item;}
        displays.SelectionChanged+=(_,_)=>PopulateRates();PopulateRates();
        var adaptive=Check("Adaptive FPS and effects quality",product.AdaptiveFps);
        var battery=Check("Battery saver (30 FPS cap)",product.BatterySaver);
        var software=Check("CPU-only rendering (restart recommended)",product.SoftwareRendering);
        panel.Children.Add(new TextBlock{Text=$"WPF hardware tier: {System.Windows.Media.RenderCapability.Tier >> 16}  •  Effective cap: {animation.EffectiveFps} FPS\nMeasured animation: {animation.ObservedFps:F1} FPS  •  CPU frame work: {animation.FrameWorkMs:F2} ms",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,9,0,8)});
        var save=new Button{Content="Save settings",Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,10,0,4),IsDefault=true};save.Style=(Style)FindResource("GlassPrimaryButton");panel.Children.Add(save);save.Click+=(_,_)=>{try{using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");if(startup.IsChecked==true){var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable unavailable");if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Use the published AuraSync executable for startup.");key.SetValue("AuraSync","\""+exe+"\"");}else key.DeleteValue("AuraSync",false);product=new ProductOptions{MinimizeToTray=min.IsChecked==true,CloseToTray=close.IsChecked==true,StartHidden=hidden.IsChecked==true,ProtectFullscreen=full.IsChecked==true,AdaptiveFps=adaptive.IsChecked==true,BatterySaver=battery.IsChecked==true,SoftwareRendering=software.IsChecked==true,AnimationFps=(fps.SelectedItem as ComboBoxItem)?.Tag is int rate?rate:0,Monitor=displays.SelectedIndex<=0?"":displays.SelectedItem?.ToString()??""};Directory.CreateDirectory(Path.GetDirectoryName(ProductPath)!);File.WriteAllText(ProductPath,JsonSerializer.Serialize(product));DisplayTarget.DeviceName=product.Monitor;ApplyRenderMode();RefreshFrameLimit(true);overlay.RefreshDisplayTarget();lyricsController.RefreshDisplayTarget();win.Close();}catch(Exception ex){ProductLog(ex);MessageBox.Show(win,ex.Message,"AuraSync");}};win.ShowDialog();
    }
}
