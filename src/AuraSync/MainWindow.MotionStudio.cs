using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace AuraSync;

public partial class MainWindow
{
    private void MotionStudio_Click(object sender,RoutedEventArgs e)
    {
        if(isClosing)return;
        var dialog=new MotionStudioWindow(this,ActiveArtwork,selectedLyricsColor);
        if(dialog.ShowDialog()!=true)return;
        if(dialog.ApplyLyricsTrack)
        {
            LyricsModeSelector.SelectedIndex=0;
            foreach(object item in LyricsStyleSelector.Items)
                if(item is ListBoxItem choice&&choice.Tag is LyricsStyle style&&style==LyricsStyle.MotionStudio)
                {LyricsStyleSelector.SelectedItem=choice;break;}
            lyricsController.SelectManualStyle(LyricsStyle.MotionStudio);
            RefreshActiveStyleLabel();SaveLyricsMode();
        }
        if(dialog.ApplyBackgroundTrack) BackgroundModeSelector.SelectedIndex=(int)AlbumBackgroundMode.StudioBackground;
        ApplyLyricsSettings();
    }
}
internal sealed class MotionStudioWindow : Window
{
    private MotionStudioPreset draft=MotionStudioStore.Current.Copy(), validPreview=MotionStudioStore.Current.Copy();
    private readonly StudioSurface preview=new(){ShowBackdrop=true};
    private readonly TextBox name=new(),duration=new(),sample=new(){Text="Somewhere beyond the light"};
    private readonly DataGrid grid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,CanUserSortColumns=false,SelectionMode=DataGridSelectionMode.Single,HeadersVisibility=DataGridHeadersVisibility.Column,MinHeight=184,RowHeight=32};
    private readonly ComboBox tracks=new(){ItemsSource=new[]{"Lyrics motion","Background motion"},SelectedIndex=0};
    private readonly Slider scrub=new(){Minimum=0,Maximum=100,Value=0,TickFrequency=1};
    private readonly TextBlock currentTime=new(){MinWidth=105},status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button play=new(){Content="Play preview"};
    private readonly CheckBox applyLyrics=new(){Content="Activate custom lyrics",IsChecked=true},applyBackground=new(){Content="Activate custom background",IsChecked=true};
    private double nextPreviewFrame;
    private readonly Stopwatch watch=new();
    private bool playing,updating;
    private double startPct;
    internal bool ApplyLyricsTrack=>applyLyrics.IsChecked==true;
    internal bool ApplyBackgroundTrack=>applyBackground.IsChecked==true;
    private List<StudioKeyframe> Track=>tracks.SelectedIndex==1?draft.Background:draft.Lyrics;
    private static Brush BrushOf(byte r,byte g,byte b){var brush=new SolidColorBrush(Color.FromRgb(r,g,b));brush.Freeze();return brush;}
    internal MotionStudioWindow(MainWindow owner,AlbumArtworkPalette? palette,Color manual)
    {
        Owner=owner;Title="AuraSync • Motion Studio";Width=1060;Height=760;MinWidth=760;MinHeight=600;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        owner.StylePhase23Dialog(this);
        var root=new Grid{Margin=new Thickness(20)};
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        Content=root;
        var header=new Grid{Margin=new Thickness(0,0,0,14)};header.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var headText=new StackPanel();
        headText.Children.Add(new TextBlock{Text="Motion Studio",FontSize=26,FontWeight=FontWeights.SemiBold});
        headText.Children.Add(new TextBlock{Text="Design, preview and share keyframed lyrics and album-colored backgrounds.",Foreground=BrushOf(164,171,188),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)});
        header.Children.Add(headText);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(actions,1);header.Children.Add(actions);
        AddButton(actions,"New",()=>{if(MessageBox.Show(this,"Replace the current unsaved draft?","New preset",MessageBoxButton.YesNo)==MessageBoxResult.Yes){draft=MotionStudioStore.Default();LoadDraft();}});
        AddButton(actions,"Import",Import);AddButton(actions,"Export",Export);
        root.Children.Add(header);
        var work=new Grid();Grid.SetRow(work,1);work.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star),MinHeight=190});work.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});work.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star),MinHeight=184});root.Children.Add(work);
        var viewport=new Border{Background=BrushOf(13,14,22),CornerRadius=new CornerRadius(13),BorderBrush=BrushOf(58,66,86),BorderThickness=new Thickness(1),ClipToBounds=true,Child=preview};work.Children.Add(viewport);
        preview.SetPalette(palette);
        preview.SetStyle(new LyricsStyleSettings{FontSize=60,TextColor=palette?.LyricText??manual,AccentColor=palette?.LyricAccent??Colors.MediumPurple,EnableAnimations=true,EnableGlow=true,GlowIntensity=40});
        var controls=new StackPanel{Margin=new Thickness(0,8,0,10)};Grid.SetRow(controls,1);work.Children.Add(controls);
        var line=new Grid();line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        play.Margin=new Thickness(0,0,10,0);line.Children.Add(play);play.Click+=(_,_)=>TogglePlay();Grid.SetColumn(scrub,1);line.Children.Add(scrub);Grid.SetColumn(currentTime,2);currentTime.VerticalAlignment=VerticalAlignment.Center;currentTime.Margin=new Thickness(10,0,0,0);line.Children.Add(currentTime);controls.Children.Add(line);
        scrub.ValueChanged+=(_,_)=>{if(!updating&&playing){startPct=scrub.Value;watch.Restart();nextPreviewFrame=0;}ShowFrame();};
        var fields=new UniformGridLike();
        fields.Add("Preset name",name,220);fields.Add("Preview / loop seconds",duration,120);fields.Add("Sample text",sample,290);controls.Children.Add(fields.Panel);
        name.TextChanged+=(_,_)=>ValidateDraft(false);duration.TextChanged+=(_,_)=>ValidateDraft(false);sample.TextChanged+=(_,_)=>preview.SetText(sample.Text);
        var editor=new DockPanel{LastChildFill=true};Grid.SetRow(editor,2);work.Children.Add(editor);
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(bar,Dock.Top);editor.Children.Add(bar);
        tracks.Width=170;tracks.Margin=new Thickness(0,0,10,0);bar.Children.Add(tracks);
        AddButton(bar,"Add at playhead",AddKey);AddButton(bar,"Remove key",RemoveKey);
        bar.Children.Add(new TextBlock{Text="Time, X, Y, scale and opacity are percentages",VerticalAlignment=VerticalAlignment.Center,Foreground=BrushOf(171,177,193),Margin=new Thickness(12,0,0,0)});
        tracks.SelectionChanged+=(_,_)=>{Commit();BindTrack();};
        grid.Background=BrushOf(20,23,35);grid.Foreground=Brushes.White;grid.RowBackground=BrushOf(28,32,45);grid.AlternatingRowBackground=BrushOf(33,38,53);grid.BorderBrush=BrushOf(60,65,80);grid.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;
        void Column(string title,string path,double width)
        {
            grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(path){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.LostFocus,ValidatesOnExceptions=true,NotifyOnValidationError=true},Width=new DataGridLength(width,DataGridLengthUnitType.Star)});
        }
        Column("Time %","Time",1);Column("X %","X",1);Column("Y %","Y",1);Column("Scale %","Scale",1);Column("Rotation °","Rotation",1);Column("Opacity %","Opacity",1);
        grid.Columns.Add(new DataGridComboBoxColumn{Header="Easing into key",ItemsSource=Enum.GetValues<StudioEase>(),SelectedItemBinding=new Binding(nameof(StudioKeyframe.Ease)){Mode=BindingMode.TwoWay},Width=new DataGridLength(1.6,DataGridLengthUnitType.Star)});
        grid.CellEditEnding+=(_,_)=>Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>ValidateDraft(false)));
        grid.SelectionChanged+=(_,_)=>{if(!updating&&grid.SelectedItem is StudioKeyframe k){StopPlay();scrub.Value=Math.Clamp(k.Time,0,100);}};
        editor.Children.Add(grid);
        var footer=new StackPanel{Margin=new Thickness(0,12,0,0)};Grid.SetRow(footer,2);root.Children.Add(footer);
        status.Foreground=BrushOf(176,190,211);footer.Children.Add(status);
        var applyBar=new DockPanel{Margin=new Thickness(0,10,0,0)};footer.Children.Add(applyBar);
        var right=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(right,Dock.Right);applyBar.Children.Add(right);
        AddButton(right,"Close",()=>Close());var apply=AddButton(right,"Save & apply",ApplyDraft);if(TryFindResource("GlassPrimaryButton") is Style primary)apply.Style=primary;
        var checks=new StackPanel{Orientation=Orientation.Horizontal};applyLyrics.Margin=new Thickness(0,0,18,0);checks.Children.Add(applyLyrics);checks.Children.Add(applyBackground);applyBar.Children.Add(checks);
        Closed+=(_,_)=>StopPlay();LoadDraft();
    }
    private sealed class UniformGridLike
    {
        internal readonly WrapPanel Panel=new(){Margin=new Thickness(0,8,0,0)};
        internal void Add(string label,Control control,double width)
        {
            var p=new StackPanel{Width=width,Margin=new Thickness(0,0,10,0)};
            p.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,0,0,4)});
            p.Children.Add(control);Panel.Children.Add(p);
        }
    }
    private static Button AddButton(Panel panel,string label,Action click)
    {var b=new Button{Content=label,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,8,0)};b.Click+=(_,_)=>click();panel.Children.Add(b);return b;}
    private void StopPlay(){playing=false;CompositionTarget.Rendering-=PreviewFrame;watch.Reset();play.Content="Play preview";}
    private void PreviewFrame(object? sender,EventArgs e)
    {
        if(!playing)return;
        double now=watch.Elapsed.TotalSeconds;
        if(now+.0005<nextPreviewFrame)return;
        nextPreviewFrame=now+1d/60;
        updating=true;scrub.Value=(startPct+now/validPreview.Duration*100)%100;updating=false;ShowFrame();
    }
    private void TogglePlay()
    {
        if(playing){StopPlay();return;}
        if(!Commit()||!ValidateDraft(true))return;playing=true;startPct=scrub.Value;watch.Restart();nextPreviewFrame=0;CompositionTarget.Rendering+=PreviewFrame;play.Content="Pause preview";
    }
    private bool Commit()=>grid.CommitEdit(DataGridEditingUnit.Cell,true)&&grid.CommitEdit(DataGridEditingUnit.Row,true);
    private void BindTrack(){updating=true;grid.ItemsSource=null;grid.ItemsSource=Track;updating=false;}
    private void LoadDraft()
    {
        StopPlay();updating=true;name.Text=draft.Name;duration.Text=draft.Duration.ToString("0.##",CultureInfo.CurrentCulture);scrub.Value=0;
        updating=false;BindTrack();preview.SetText(sample.Text);ValidateDraft(false);ShowFrame();
    }
    private bool ValidateDraft(bool report)
    {
        if(updating)return false;
        try
        {
            draft.Name=name.Text.Trim();
            if(!double.TryParse(duration.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double seconds))throw new InvalidOperationException("Preview duration must be numeric.");
            draft.Duration=seconds;MotionStudioStore.Validate(draft);validPreview=draft.Copy();
            status.Text="Valid preset • edit a row or drag the playhead";ShowFrame();return true;
        }
        catch(Exception ex){status.Text=ex.Message;if(report)MessageBox.Show(this,ex.Message,"Motion Studio");return false;}
    }
    private void ShowFrame()
    {
        currentTime.Text=$"{scrub.Value:F0}%  ·  {scrub.Value/100*validPreview.Duration:F2}s";
        preview.SetFrame(validPreview,scrub.Value);
    }
    private void AddKey()
    {
        if(!Commit()||!ValidateDraft(true))return;StopPlay();
        double t=Math.Round(scrub.Value,1);
        var existing=Track.FirstOrDefault(x=>Math.Abs(x.Time-t)<.01);if(existing!=null){grid.SelectedItem=existing;return;}
        if(Track.Count>=64){status.Text="Maximum 64 keyframes per track.";return;}
        StudioPose p=MotionStudioStore.Evaluate(Track,t);
        var k=new StudioKeyframe{Time=t,X=Math.Round(p.X*100,2),Y=Math.Round(p.Y*100,2),Scale=Math.Round(p.Scale*100,2),Rotation=Math.Round(p.Rotation,2),Opacity=Math.Round(p.Opacity*100,2)};
        Track.Add(k);Track.Sort((a,b)=>a.Time.CompareTo(b.Time));BindTrack();grid.SelectedItem=k;ValidateDraft(false);
    }
    private void RemoveKey()
    {
        if(!Commit()||grid.SelectedItem is not StudioKeyframe k)return;StopPlay();
        if(k.Time==0||k.Time==100){status.Text="The 0% and 100% endpoints are required.";return;}
        Track.Remove(k);BindTrack();ValidateDraft(false);
    }
    private void Import()
    {
        StopPlay();var picker=new Microsoft.Win32.OpenFileDialog{Filter="AuraSync Motion preset (*.auramotion.json)|*.auramotion.json|JSON files (*.json)|*.json"};
        if(picker.ShowDialog(this)!=true)return;
        try{draft=MotionStudioStore.Read(picker.FileName);LoadDraft();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Import failed");}
    }
    private void Export()
    {
        if(!Commit()||!ValidateDraft(true))return;
        var picker=new Microsoft.Win32.SaveFileDialog{Filter="AuraSync Motion preset (*.auramotion.json)|*.auramotion.json",FileName="AuraSync-Motion.auramotion.json",AddExtension=true,DefaultExt=".auramotion.json"};
        if(picker.ShowDialog(this)!=true)return;
        try{MotionStudioStore.Write(picker.FileName,draft);status.Text="Preset exported.";}catch(Exception ex){MessageBox.Show(this,ex.Message,"Export failed");}
    }
    private void ApplyDraft()
    {
        if(!Commit()||!ValidateDraft(true))return;StopPlay();
        if(!ApplyLyricsTrack&&!ApplyBackgroundTrack){status.Text="Choose at least one track to activate.";return;}
        try{MotionStudioStore.Apply(draft);DialogResult=true;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Save failed");}
    }
}
