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
        ModulesSwitch.IsChecked = settings.ShowModules;
        ShrinkSwitch.IsChecked = settings.ShrinkForWindows;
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

    private void OnModules(object sender, RoutedEventArgs e) => _change(s => s.ShowModules = ModulesSwitch.IsChecked == true);

    private void OnShrink(object sender, RoutedEventArgs e) => _change(s => s.ShrinkForWindows = ShrinkSwitch.IsChecked == true);

    private void OnBuiltins(object sender, RoutedEventArgs e)
    {
        int added = 0;
        var found = ShellItems.InstalledBuiltins();
        _change(s => added = found.Count(s.Pin));
        BuiltinButton.Content = added > 0 ? $"{added} aplikasi disematkan" : "Semua yang terpasang sudah ada di dock";
        BuiltinButton.IsEnabled = false;
    }

    private void OnStartup(object sender, RoutedEventArgs e) => SystemStatus.StartsWithWindows = StartupSwitch.IsChecked == true;
}
