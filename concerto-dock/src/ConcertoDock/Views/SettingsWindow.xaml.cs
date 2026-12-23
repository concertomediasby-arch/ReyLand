using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ConcertoDock.Core;
using ConcertoDock.Interop;
using Path = System.Windows.Shapes.Path;

namespace ConcertoDock.Views;

/// <summary>Kerangka jendela Pengaturan: panel samping, pencarian, dan tombol jendela. Isi halamannya di SettingsWindow.Pages.cs.</summary>
public partial class SettingsWindow : Window
{
    private const string Moon = "M15.2,11.2 A6.9,6.9 0 1 1 7.2,2.6 A5.6,5.6 0 0 0 15.2,11.2 Z";
    private const string Sun = "M12.2,9 A3.2,3.2 0 1 1 5.8,9 A3.2,3.2 0 1 1 12.2,9 Z M9,1.6 V2.8 M9,15.2 V16.4 M1.6,9 H2.8 M15.2,9 H16.4 M3.8,3.8 L4.6,4.6 M13.4,13.4 L14.2,14.2 M14.2,3.8 L13.4,4.6 M4.6,13.4 L3.8,14.2";

    /// <param name="Words">Semua teks di halaman itu, untuk pencarian.</param>
    private sealed record PageInfo(string Group, string Title, string About, UIElement Body, string Words, RadioButton Nav);

    private readonly DockSettings _settings;
    private readonly DockWindow _dock;
    private readonly List<PageInfo> _pages = [];
    private readonly List<Action> _syncs = [];

    internal SettingsWindow(DockSettings settings, DockWindow dock)
    {
        _settings = settings;
        _dock = dock;
        InitializeComponent();
        ApplyPalette();
        Logo.Source = LogoImage();
        BuildPages();
        FillNav();
        Fit();
        Activated += (_, _) => Sync();
        StateChanged += (_, _) => OnState();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { Search.Focus(); Search.SelectAll(); e.Handled = true; } };
        _pages[0].Nav.IsChecked = true;
    }

    /// <summary>Membuka halaman menurut judulnya.</summary>
    internal void Open(string title) => _pages.Single(p => p.Title == title).Nav.IsChecked = true;

    internal static string AppVersion => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);

    /// <summary>Menyamakan semua sakelar dengan pengaturan, yang juga bisa diubah dari menu dock.</summary>
    internal void Sync()
    {
        ApplyPalette();
        foreach (var sync in _syncs) sync();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        int round = 2; // DWMWCP_ROUND; Windows 10 mengabaikannya
        _ = Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, sizeof(int));
    }

    /// <summary>Muat di antara notch dan dock kecil, juga di layar laptop yang pendek.</summary>
    private void Fit()
    {
        var work = SystemParameters.WorkArea;
        const double notch = 42, dock = 54;
        double bottom = Math.Min(work.Bottom, SystemParameters.PrimaryScreenHeight - dock);
        Width = Math.Min(Width, work.Width - 16);
        Height = Math.Clamp(bottom - work.Top - notch - 6, MinHeight, 760);
        Left = work.Left + (work.Width - Width) / 2;
        Top = Math.Max(work.Top + notch, (work.Top + bottom - Height) / 2);
    }

    private static ImageSource LogoImage()
    {
        var icon = BitmapDecoder.Create(new Uri("pack://application:,,,/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return icon.Frames.Where(f => f.PixelWidth <= 128).MaxBy(f => f.PixelWidth)!;
    }

    // ---- Panel samping ----

    private void FillNav()
    {
        string group = "";
        foreach (var page in _pages)
        {
            page.Nav.Checked += (_, _) => Show(page);
            if (page.Group.Length == 0) { Footer.Children.Add(page.Nav); continue; }
            if (page.Group != group)
            {
                group = page.Group;
                Nav.Children.Add(new TextBlock { Text = group, Tag = group, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new(6, 7, 0, 2) }.With(TextBlock.ForegroundProperty, "Muted"));
            }
            Nav.Children.Add(page.Nav);
        }
    }

    private void Show(PageInfo page)
    {
        PageTitle.Text = page.Title;
        PageAbout.Text = page.About;
        PageHost.Content = page.Body;
        PageScroll.ScrollToTop();
        Sync();
    }

    private List<PageInfo> Matches() => _pages.Where(p => Search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => p.Words.Contains(word, StringComparison.OrdinalIgnoreCase))).ToList();

    private void OnSearch(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var found = Matches();
        foreach (var page in _pages) page.Nav.Visibility = found.Contains(page) ? Visibility.Visible : Visibility.Collapsed;
        foreach (var title in Nav.Children.OfType<TextBlock>()) title.Visibility = found.Any(p => p.Group == (string)title.Tag) ? Visibility.Visible : Visibility.Collapsed;
        NoMatch.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Enter membuka hasil terbaik, Esc mengosongkan pencarian. Judul didahulukan, supaya "minum" membuka Air minum, bukan Notch yang hanya menyebutnya.</summary>
    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Search.Clear();
        else if (e.Key == Key.Enter && Matches() is { Count: > 0 } found)
            (found.Find(p => p.Title.Contains(Search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)) ?? found[0]).Nav.IsChecked = true;
    }

    // ---- Tombol jendela ----

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();
    private void OnThemeButton(object sender, RoutedEventArgs e) => _dock.Change(s => s.DarkSettings = !s.DarkSettings);

    /// <summary>Windows memperbesar jendela sedikit melewati tepi layar, jadi isinya dimundurkan sebanyak kelebihannya.</summary>
    private void OnState()
    {
        bool full = WindowState == WindowState.Maximized;
        MaximizeButton.ToolTip = full ? "Kembalikan ukuran" : "Penuhi layar";
        double over = 0;
        if (full && Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var rect))
            over = Math.Max(0, Native.MonitorOf(new WindowInteropHelper(this).Handle).Work.Left - rect.Left) / VisualTreeHelper.GetDpi(this).DpiScaleX;
        Root.Margin = new(over);
    }

    // ---- Warna ----

    private static readonly Dictionary<string, (string Dark, string Light)> Colors = new()
    {
        ["Back"] = ("#1C1C1E", "#F1F1F4"), ["Side"] = ("#242427", "#FAFAFC"), ["Card"] = ("#2C2C2E", "#FFFFFF"), ["Line"] = ("#3A3A3D", "#DEDEE5"),
        ["Text"] = ("#F5F5F7", "#1C1C1E"), ["Muted"] = ("#A1A1A8", "#5E5E66"), ["Hover"] = ("#333337", "#EAEAEF"), ["Selected"] = ("#3D3D42", "#DFE1EA"),
        ["Field"] = ("#303034", "#EBEBF0"), ["Panel"] = ("#2C2C2E", "#FFFFFF"), ["Accent"] = ("#2F86F6", "#0A67D0"), ["SwitchOff"] = ("#5A5A60", "#B4B4BD"),
        ["PillBack"] = ("#273A4F", "#DCEAFB"), ["PillHover"] = ("#30496A", "#C9DFF8"), ["PillText"] = ("#6BB1FF", "#0A56AE"),
        ["Segment"] = ("#1C1C1E", "#ECECF1"), ["SegmentOn"] = ("#5F5F64", "#FFFFFF"),
    };

    private bool? _dark;

    private void ApplyPalette()
    {
        if (_dark == _settings.DarkSettings) return;
        bool dark = _settings.DarkSettings;
        _dark = dark;
        foreach (var (key, color) in Colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? color.Dark : color.Light));
            brush.Freeze();
            Resources[key] = brush;
        }
        ThemeButton.Tag = Geometry.Parse(dark ? Moon : Sun);
        ThemeButton.ToolTip = dark ? "Pakai tampilan terang" : "Pakai tampilan gelap";
        System.Windows.Automation.AutomationProperties.SetName(ThemeButton, (string)ThemeButton.ToolTip);
    }
}

internal static class ElementExtensions
{
    /// <summary>Menyambungkan warna ke tema, supaya ikut berubah saat temanya diganti.</summary>
    public static T With<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        element.SetResourceReference(property, key);
        return element;
    }
}
