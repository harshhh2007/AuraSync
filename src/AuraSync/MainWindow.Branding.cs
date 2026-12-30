using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace AuraSync;
public partial class MainWindow
{
    private void AboutAuraSync_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title="About AuraSync", Owner=this, Width=380, SizeToContent=SizeToContent.Height,
            ResizeMode=ResizeMode.NoResize, WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ShowInTaskbar=false
        };
        StylePhase23Dialog(dialog);
        var panel=new StackPanel();
        dialog.Content=new Border { Style=(Style)FindResource("GlassCard"), Margin=new Thickness(18), Padding=new Thickness(26), Child=panel };
        var version=typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "Development";
        panel.Children.Add(new TextBlock { Text="AuraSync", FontSize=31, FontWeight=FontWeights.SemiBold, HorizontalAlignment=HorizontalAlignment.Center });
        panel.Children.Add(new TextBlock { Text=$"Glass Studio · {version}", Margin=new Thickness(0,5,0,19), HorizontalAlignment=HorizontalAlignment.Center, Foreground=(Brush)FindResource("GlassAccent") });
        panel.Children.Add(new TextBlock { Text="See your music. Feel every beat.", FontSize=15, TextAlignment=TextAlignment.Center, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,0,0,9) });
        panel.Children.Add(new TextBlock { Text="Music visualization and synchronized desktop lyrics.", TextAlignment=TextAlignment.Center, TextWrapping=TextWrapping.Wrap, Foreground=(Brush)FindResource("GlassMuted"), Margin=new Thickness(0,0,0,24) });
        var button=new Button { Content="Close", IsDefault=true, Style=(Style)FindResource("GlassPrimaryButton") };
        button.Click+=(_,_)=>dialog.Close();
        panel.Children.Add(button);
        dialog.ShowDialog();
    }
}
