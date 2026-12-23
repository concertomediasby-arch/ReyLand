using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;
using ConcertoDock.Services;
using Microsoft.Win32;

namespace ConcertoDock.Views;

public partial class DockWindow : Window
{
    private const double SidePadding = 14;

    private readonly DockSettings _settings;
    private readonly SettingsStore _store;
    private readonly NotchWindow _notch;
    private readonly WindowWatcher _watcher = new();
    private readonly DockTracker _tracker = new();
    private readonly PeekTimer _peek = new(TimeSpan.FromSeconds(4));
    private readonly ObservableCollection<DockEntry> _entries = [];
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly uint _taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    private readonly TileEntry _peekTile;
    private readonly int _firstApp;
    private SettingsWindow? _settingsWindow;
    private nint _hwnd;
    private double _cell = DockLayout.MaxCell, _strength, _mouse;
    private bool _hidden, _animating;

    internal DockWindow(DockSettings settings, SettingsStore store, NotchWindow notch)
    {
        _settings = settings;
        _store = store;
        _notch = notch;
        InitializeComponent();
        FontFamily = (FontFamily)FindResource("UiFont");

        _entries.Add(new TileEntry("Start", "M0,6 V14 M5,1 V14 M10,4 V14 M15,9 V14", "#F9B84A", "#E07A10", SystemStatus.OpenStart));
        _entries.Add(new TileEntry("Cari", "M10.5,5.5 A5,5 0 1 1 0.5,5.5 A5,5 0 1 1 10.5,5.5 M9.2,9.2 L14,14", "#7C8AA8", "#4C5875", SystemStatus.OpenSearch));
        _entries.Add(new SeparatorEntry());
        _firstApp = _entries.Count;
        _entries.Add(new SeparatorEntry());
        _entries.Add(new TileEntry("Pengaturan cepat (Wi-Fi, Bluetooth, suara)", "M0,3 H6 M10,3 H15 M8,1 V5 M0,11 H3 M7,11 H15 M5,9 V13", "#3FB7A6", "#1E7F78", SystemStatus.OpenQuickSettings));
        _entries.Add(new TileEntry("Unduhan", "M7.5,0 V9 M3.5,5.5 L7.5,9.5 L11.5,5.5 M0.5,10 V14 H14.5 V10", "#5FA8F0", "#2F6FCB", () => SystemStatus.Open("shell:Downloads")));
        _entries.Add(new TileEntry("Tempat sampah", "M0,3 H14 M5,3 V0.5 H9 V3 M2,3 L3,14.5 H11 L12,3 M5.5,6.5 V11 M8.5,6.5 V11", "#9BA3B4", "#646C7E", () => SystemStatus.Open("shell:RecycleBinFolder")));
        _peekTile = new TileEntry("Tampilkan taskbar Windows sebentar (untuk ikon tray)", "M0,8 L6,2 L12,8", "#6B7080", "#3C404D", Peek);
        Row.ItemsSource = _entries;

        Root.MouseMove += (_, e) => { _mouse = e.GetPosition(this).X - (ActualWidth - BaseWidth) / 2; Animate(); };
        Root.MouseLeave += (_, _) => Animate();
        Root.MouseRightButtonUp += (_, e) => { if (!e.Handled) OpenDockMenu(); };
        Loaded += OnLoaded;
        // Ditunda sampai WPF selesai mengubah ukuran jendela; kalau tidak, posisinya ditimpa lagi.
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        _watcher.Changed += Refresh;
        _tick.Tick += (_, _) => OnTick();
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    private double BaseWidth => _entries.Sum(e => e.BaseWidth);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        OverlayWindow.MakeOverlay(_hwnd);
        HwndSource.FromHwnd(_hwnd)!.AddHook(OnMessage);
    }

    /// <summary>Isi dock baru dipasang setelah jendela selesai dibuat, supaya ukurannya dihitung dengan benar.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplySettings();
        _tick.Start();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _tick.Stop();
        _watcher.Dispose();
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        WindowsTaskbar.Restore();
        base.OnClosing(e);
        Application.Current.Shutdown();
    }

    private nint OnMessage(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        // Explorer dimulai ulang: taskbar baru muncul lagi, jadi terapkan ulang.
        if (msg == _taskbarCreated) Dispatcher.BeginInvoke(ApplySettings);
        return 0;
    }

    // ---- Pengaturan ----

    internal void Change(Action<DockSettings> edit)
    {
        edit(_settings);
        _store.Save(_settings);
        ApplySettings();
    }

    private void ApplySettings()
    {
        Themes.Apply(_settings.Theme);
        int peekAt = _entries.IndexOf(_peekTile);
        if (_settings.ReplaceTaskbar && peekAt < 0) _entries.Add(_peekTile);
        else if (!_settings.ReplaceTaskbar && peekAt >= 0) _entries.RemoveAt(peekAt);
        _peek.Cancel();
        if (_settings.ReplaceTaskbar) WindowsTaskbar.Hide();
        else WindowsTaskbar.Restore();
        Refresh();
        Place();
    }

    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settings, Change);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        _settingsWindow.Activate();
    }

    // ---- Isi dan letak dock ----

    private void Refresh()
    {
        _watcher.SyncForeground();
        var items = _tracker.Update(_settings.Pins, _watcher.Snapshot(), _watcher.Foreground);
        int LastApp() => _entries.TakeWhile((e, i) => i < _firstApp || e is AppEntry).Count();
        for (int i = 0; i < items.Count; i++)
        {
            int slot = _firstApp + i, at = -1;
            for (int j = slot; j < LastApp() && at < 0; j++)
                if (((AppEntry)_entries[j]).Item.Key == items[i].Key) at = j;
            if (at < 0) _entries.Insert(slot, new AppEntry(items[i]));
            else
            {
                if (at != slot) _entries.Move(at, slot);
                ((AppEntry)_entries[slot]).Update(items[i]);
            }
        }
        while (LastApp() > _firstApp + items.Count) _entries.RemoveAt(LastApp() - 1);

        int growing = _entries.Count(e => e.Grows);
        double separators = _entries.Where(e => !e.Grows).Sum(e => e.BaseWidth);
        _cell = DockLayout.CellSize(growing, SystemParameters.PrimaryScreenWidth - separators - SidePadding - 24);
        ApplyScales();
        UpdateVisibility();
    }

    private void Place()
    {
        if (_hwnd == 0 || ActualWidth == 0) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var (screen, work) = Native.PrimaryMonitor();
        Width = screen.Width / scale;
        int panel = (int)Math.Round(DockLayout.Height * scale);
        var (_, y) = DockLayout.Place(screen, work, 0, panel, scale, _settings.ReplaceTaskbar);
        OverlayWindow.MoveTo(_hwnd, screen.Left, y + panel - (int)Math.Round(ActualHeight * scale));
    }

    private void UpdateVisibility()
    {
        bool fullscreen = _watcher.ForegroundIsFullscreen();
        _notch.SetHidden(fullscreen || !_settings.ShowNotch);
        _notch.SetSlim(_watcher.ForegroundIsMaximized());
        bool hide = _peek.IsActive || fullscreen;
        if (hide == _hidden) return;
        _hidden = hide;
        Native.ShowWindow(_hwnd, hide ? Native.SW_HIDE : Native.SW_SHOWNA);
        if (!hide) Place();
    }

    private void OnTick()
    {
        if (_peek.IsActive) _peek.Tick(DateTime.Now, WindowsTaskbar.InUse());
        // Windows kadang memunculkan taskbar lagi, misalnya setelah menu Start dibuka.
        if (_settings.ReplaceTaskbar && !_peek.IsActive) WindowsTaskbar.Hide();
        if (_watcher.SyncForeground()) Refresh();
        else UpdateVisibility();
        if (!_hidden) Place();
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.Desktop)
            Dispatcher.BeginInvoke(() => { Themes.Apply(_settings.Theme); Place(); });
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() => { Refresh(); Place(); });

    // ---- Pembesaran ----

    private void Animate()
    {
        if (_animating) return;
        _animating = true;
        CompositionTarget.Rendering += OnFrame;
    }

    /// <summary>Hanya berjalan selama ada gerakan, jadi dock yang diam tidak memakai CPU.</summary>
    private void OnFrame(object? sender, EventArgs e)
    {
        double target = Root.IsMouseOver ? 1 : 0;
        _strength += (target - _strength) * 0.28;
        bool settled = Math.Abs(target - _strength) < 0.01;
        if (settled) _strength = target;
        ApplyScales();
        if (!settled) return;
        _animating = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private void ApplyScales()
    {
        foreach (var entry in _entries) entry.SetCell(_cell);
        var (scales, offset) = DockMagnify.Layout([.. _entries.Select(e => new DockMagnify.Slot(e.BaseWidth, e.Grows))], _mouse, _strength);
        for (int i = 0; i < scales.Length; i++) _entries[i].SetScale(scales[i]);
        Shift.X = offset;
    }

    // ---- Klik ----

    private static AppEntry AppOf(object sender) => (AppEntry)((FrameworkElement)sender).DataContext;

    private void OnTile(object sender, RoutedEventArgs e) => ((TileEntry)((FrameworkElement)sender).DataContext).Run();

    private void OnAppClick(object sender, RoutedEventArgs e)
    {
        _watcher.SyncForeground();
        var item = AppOf(sender).Item;
        bool newWindow = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
        var action = newWindow ? new ClickAction(ClickKind.Launch) : ClickAction.For(item, _watcher.Foreground);
        switch (action.Kind)
        {
            case ClickKind.Launch: Launch(item); break;
            case ClickKind.Activate: WindowWatcher.Activate(action.Window); break;
            case ClickKind.Minimize: WindowWatcher.Minimize(action.Window); break;
            case ClickKind.ShowList: OpenMenu(WindowEntries(item), (UIElement)sender); break;
        }
    }

    /// <summary>Klik tengah membuka jendela baru, seperti di taskbar Windows.</summary>
    private void OnAppMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle) Launch(AppOf(sender).Item);
    }

    private void OnAppMenu(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var item = AppOf(sender).Item;
        var entries = WindowEntries(item);
        if (entries.Count > 0) entries.Add(new Separator());
        entries.Add(Entry(item.Windows.Count > 0 ? "Buka jendela baru" : "Buka", () => Launch(item)));
        if (item.IsPinned)
        {
            int at = _settings.Pins.FindIndex(p => p.Key == item.Key);
            if (at > 0) entries.Add(Entry("Geser ke kiri", () => Change(s => s.Move(item.Key, -1))));
            if (at < _settings.Pins.Count - 1) entries.Add(Entry("Geser ke kanan", () => Change(s => s.Move(item.Key, 1))));
            entries.Add(Entry("Lepas sematan", () => Change(s => s.Unpin(item.Key))));
        }
        else entries.Add(Entry("Sematkan ke dock", () => Change(s => s.Pin(new(item.Key, item.Name, item.Target)))));
        if (item.Windows.Count > 0)
        {
            entries.Add(new Separator());
            entries.Add(Entry(item.Windows.Count == 1 ? "Tutup jendela" : $"Tutup {item.Windows.Count} jendela",
                () => { foreach (var w in item.Windows) WindowWatcher.Close(w.Handle); }));
        }
        OpenMenu(entries, (UIElement)sender);
    }

    private void OpenDockMenu()
    {
        var replace = Entry("Gantikan taskbar Windows", () => Change(s => s.ReplaceTaskbar = !s.ReplaceTaskbar));
        replace.IsChecked = _settings.ReplaceTaskbar;
        var notch = Entry("Tampilkan notch", () => Change(s => s.ShowNotch = !s.ShowNotch));
        notch.IsChecked = _settings.ShowNotch;
        OpenMenu([replace, notch, Entry("Pengaturan", OpenSettings), new Separator(), Entry("Keluar dari Concerto Dock", Close)], Root);
    }

    private List<Control> WindowEntries(DockItem item) =>
        item.Windows.Select(w => (Control)Entry(w.Title, () => WindowWatcher.Activate(w.Handle), w.Handle == _watcher.Foreground)).ToList();

    private static MenuItem Entry(string text, Action run, bool check = false)
    {
        var entry = new MenuItem { Header = text, IsChecked = check };
        entry.Click += (_, _) => run();
        return entry;
    }

    private void OpenMenu(IEnumerable<Control> entries, UIElement owner)
    {
        var menu = new ContextMenu { PlacementTarget = owner, Placement = System.Windows.Controls.Primitives.PlacementMode.Top, VerticalOffset = -6 };
        foreach (var entry in entries) menu.Items.Add(entry);
        // Tanpa fokus, menu tidak tahu kapan pengguna mengklik di luar dan tidak akan menutup.
        Native.SetForegroundWindow(_hwnd);
        menu.IsOpen = true;
    }

    private static void Launch(DockItem item)
    {
        try
        {
            Process.Start(new ProcessStartInfo(item.Target, item.Arguments ?? "") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or System.IO.FileNotFoundException)
        {
            MessageBox.Show($"{item.Name} tidak bisa dibuka.\n\n{e.Message}\n\nKalau aplikasinya sudah dihapus atau dipindah, klik kanan ikonnya lalu pilih Lepas sematan.",
                "Concerto Dock", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Peek()
    {
        _peek.Start(DateTime.Now);
        UpdateVisibility();
        WindowsTaskbar.Reveal();
        Native.SetForegroundWindow(WindowsTaskbar.Handle);
    }

    // ---- Seret aplikasi ke dock untuk menyematkan ----

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var pins = files.Select(ShellItems.PinFromFile).OfType<PinnedApp>().ToList();
        if (pins.Count > 0) Change(s => pins.ForEach(p => s.Pin(p)));
    }
}

/// <summary>Perilaku jendela yang melayang di atas desktop: dock dan notch.</summary>
internal static class OverlayWindow
{
    /// <summary>Tidak mengambil fokus saat diklik dan tidak muncul di Alt+Tab.</summary>
    public static void MakeOverlay(nint hwnd)
    {
        nint ex = Native.GetWindowLongPtrW(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLongPtrW(hwnd, Native.GWL_EXSTYLE, ex | (nint)(Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW));
    }

    public static void MoveTo(nint hwnd, int x, int y)
    {
        if (Native.GetWindowRect(hwnd, out var now) && now.Left == x && now.Top == y) return;
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
}
