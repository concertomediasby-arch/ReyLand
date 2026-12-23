using System.Windows;
using ConcertoDock.Core;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

public partial class SettingsWindow : Window
{
    private readonly Action<Action<DockSettings>> _change;

    public SettingsWindow(DockSettings settings, Action<Action<DockSettings>> change)
    {
        _change = change;
        InitializeComponent();
        TerangCard.IsChecked = settings.Theme == DockTheme.Terang;
        GelapCard.IsChecked = settings.Theme == DockTheme.Gelap;
        WindowsCard.IsChecked = settings.Theme == DockTheme.Windows;
        NotchSwitch.IsChecked = settings.ShowNotch;
        ReplaceSwitch.IsChecked = settings.ReplaceTaskbar;
        StartupSwitch.IsChecked = SystemStatus.StartsWithWindows;
    }

    private void OnTheme(object sender, RoutedEventArgs e)
    {
        var theme = Enum.Parse<DockTheme>((string)((FrameworkElement)sender).Tag);
        _change(s => s.Theme = theme);
    }

    private void OnReplace(object sender, RoutedEventArgs e) => _change(s => s.ReplaceTaskbar = ReplaceSwitch.IsChecked == true);

    private void OnNotch(object sender, RoutedEventArgs e) => _change(s => s.ShowNotch = NotchSwitch.IsChecked == true);

    private void OnStartup(object sender, RoutedEventArgs e) => SystemStatus.StartsWithWindows = StartupSwitch.IsChecked == true;
}
