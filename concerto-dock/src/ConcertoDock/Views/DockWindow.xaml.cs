using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    private readonly TileEntry _kwekTile, _startTile, _calendarTile, _peekTile, _togglesTile;
    private readonly WidgetHost _widgets;
    private bool _picking;
    private SettingsWindow? _settingsWindow;
    private nint _hwnd;
    private double _strength, _mouse, _size, _smallGap;
    private bool _hidden, _animating, _big, _covered;
    private readonly DockReveal _reveal = new(TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(450));
    private readonly DispatcherTimer _edgeTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private PixelRect _zone;
    private ContextMenu? _menu;
    private double _down;
    private DateOnly _day;

    internal DockWindow(DockSettings settings, SettingsStore store, NotchWindow notch, MediaService media)
    {
        _settings = settings;
        _store = store;
        _notch = notch;
        InitializeComponent();
        FontFamily = (FontFamily)FindResource("UiFont");

        _day = DateOnly.FromDateTime(DateTime.Now);
        _kwekTile = new TileEntry("Pengaturan Concerto Dock", Tiles.Wrap(Tiles.AppIcon()), ToggleSettings);
        _startTile = new TileEntry("Start", Tiles.Of(TileArt.Launcher), SystemStatus.OpenStart);
        _calendarTile = new TileEntry("Kalender", Tiles.Calendar(_day), () => OpenPage(NotchWindow.Page.Kalender));
        _togglesTile = new TileEntry("Pengaturan cepat (Wi-Fi, Bluetooth, suara)", Tiles.Of(TileArt.Toggles), SystemStatus.OpenQuickSettings);
        _peekTile = new TileEntry("Tampilkan taskbar Windows sebentar (untuk ikon tray)", Tiles.Of(TileArt.Peek), Peek);
        foreach (var entry in (DockEntry[])
        [
            _kwekTile, _startTile, _calendarTile, new SeparatorEntry(), _togglesTile, new SeparatorEntry(),
            new TileEntry("Unduhan", Tiles.Of(TileArt.Downloads), () => SystemStatus.Open("shell:Downloads")),
            new TileEntry("Tempat sampah", Tiles.Of(TileArt.Trash), () => SystemStatus.Open("shell:RecycleBinFolder")),
        ]) _entries.Add(entry);
        Row.ItemsSource = _entries;

        Root.MouseMove += (_, e) => { _mouse = e.GetPosition(this).X - (ActualWidth - BaseWidth) / 2; Animate(); };
        Root.MouseLeave += (_, _) => Animate();
        Root.MouseRightButtonUp += (_, e) => { if (!e.Handled) OpenDockMenu(); };
        Modules.MouseRightButtonUp += (_, _) => OpenDockMenu();
        Edge.MouseEnter += (_, _) => FollowCursor();
        Edge.DragEnter += (_, _) => FollowCursor();
        _edgeTimer.Tick += (_, _) => FollowCursor();
        Loaded += OnLoaded;
        // Ditunda sampai WPF selesai mengubah ukuran jendela; kalau tidak, posisinya ditimpa lagi.
        Modules.Attach(settings, media, notch.Timer, () => notch.Prayers, notch.Weather);
        notch.Weather.Changed += () => _settingsWindow?.Sync();
        notch.Clips.Changed += () => _settingsWindow?.Sync();
        notch.Notices.StateChanged += () => _settingsWindow?.Sync();
        notch.NoticeOpened += OpenApp;
        Modules.StartRequested += SystemStatus.OpenStart;
        Modules.AddRequested += OpenModuleMenu;
        Modules.PageRequested += OpenPage;
        Modules.DrinkRequested += notch.Drink;
        notch.WaterChanged += () => { if (Modules.IsVisible) Modules.UpdateWater(); _settingsWindow?.Sync(); };
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        _widgets = new(this, new(this, notch, settings, media));
        _widgets.Photos.Changed += () => _settingsWindow?.Sync();
        _watcher.Changed += Refresh;
        _watcher.Switched += () => _widgets.OnSwitched(_watcher);
        _watcher.Changed += () => _widgets.Tick(_watcher);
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
        _size = ShouldBeBig() ? 1 : 0;
        ApplySettings();
        _tick.Start();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _tick.Stop();
        _edgeTimer.Stop();
        _watcher.Dispose();
        _widgets.Dispose();
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        WindowsTaskbar.Restore();
        base.OnClosing(e);
        Application.Current.Shutdown();
    }

    private nint OnMessage(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        // Explorer dimulai ulang: taskbar baru muncul lagi, jadi terapkan ulang.
        if (msg == _taskbarCreated) Dispatcher.BeginInvoke(() => { WindowsTaskbar.Renewed(); ApplySettings(); });
        return 0;
    }

    // ---- Pengaturan ----

    internal void Change(Action<DockSettings> edit)
    {
        edit(_settings);
        Save();
        ApplySettings();
    }

    /// <summary>Menyimpan tanpa menata ulang apa pun.</summary>
    internal void Save() => _store.Save(_settings);

    private void ApplySettings()
    {
        Themes.Apply(_settings.Theme);
        int peekAt = _entries.IndexOf(_peekTile);
        if (_settings.ReplaceTaskbar && peekAt < 0) _entries.Insert(_entries.IndexOf(_togglesTile) + 1, _peekTile);
        else if (!_settings.ReplaceTaskbar && peekAt >= 0) _entries.RemoveAt(peekAt);
        if (Modules.IsVisible) Modules.Update();
        _notch.ApplySettings();
        _widgets.Apply();
        _settingsWindow?.Sync();
        _peek.Cancel();
        if (!_settings.ReplaceTaskbar) WindowsTaskbar.Restore();
        Refresh();
        Place();
    }

    /// <param name="page">Judul halaman yang langsung dibuka, atau null untuk halaman terakhir.</param>
    public void OpenSettings(string? page = null)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settings, this);
            // Windows tidak selalu mengabarkan jendela milik sendiri yang ditutup, jadi dock diperbarui langsung.
            _settingsWindow.Closed += (_, _) => { _settingsWindow = null; Dispatcher.BeginInvoke(Refresh); };
            _settingsWindow.Show();
        }
        else if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        if (page is not null) _settingsWindow.Open(page);
        _settingsWindow.Activate();
    }

    /// <summary>Tombol Kwek: membuka Pengaturan, atau mengecilkannya kalau sedang di depan.</summary>
    private void ToggleSettings()
    {
        _watcher.SyncForeground();
        if (SettingsInFront) _settingsWindow!.WindowState = WindowState.Minimized;
        else OpenSettings();
    }

    private bool SettingsInFront => _settingsWindow is { WindowState: not WindowState.Minimized } window && _watcher.Foreground == new WindowInteropHelper(window).Handle;

    // ---- Isi dan letak dock ----

    private bool StartInDock => _entries[1] == _startTile;

    /// <summary>Concerto Dock sendiri tidak ikut di daftar aplikasi, karena sudah diwakili tombol Kwek.</summary>
    private static bool IsSelf(string target) => string.Equals(target, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);

    private void Refresh()
    {
        _watcher.SyncForeground();
        var items = _tracker.Update([.. _settings.Pins.Where(p => !IsSelf(p.Target))], [.. _watcher.Snapshot().Where(w => !IsSelf(w.Target))], _watcher.Foreground);
        _kwekTile.SetWindow(_settingsWindow is not null, SettingsInFront);
        int first = StartInDock ? 2 : 1;
        int LastApp() => _entries.IndexOf(_calendarTile); // aplikasi selalu tepat sebelum kalender
        for (int i = 0; i < items.Count; i++)
        {
            int slot = first + i, at = -1;
            for (int j = slot; j < LastApp() && at < 0; j++)
                if (((AppEntry)_entries[j]).Item.Key == items[i].Key) at = j;
            if (at < 0) _entries.Insert(slot, new AppEntry(items[i]));
            else
            {
                if (at != slot) _entries.Move(at, slot);
                ((AppEntry)_entries[slot]).Update(items[i]);
            }
        }
        while (LastApp() > first + items.Count) _entries.RemoveAt(LastApp() - 1);

        UpdateVisibility();
    }

    private void Place()
    {
        if (_hwnd == 0 || ActualWidth == 0) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var (screen, work) = Native.PrimaryMonitor();
        Width = screen.Width / scale;
        int bottom = DockLayout.Anchor(screen, work, scale, _settings.ReplaceTaskbar).Bottom;
        OverlayWindow.MoveTo(_hwnd, screen.Left, bottom - (int)Math.Round(ActualHeight * scale));
    }

    private bool AutoHide => _settings.WhenCovered == WhenCovered.Sembunyi;

    /// <summary>Selama Pengaturan dibuka, dock tidak turun supaya perubahannya langsung terlihat.</summary>
    private bool StaysForSettings => SettingsInFront && _settingsWindow!.WindowState == WindowState.Normal;

    /// <summary>Menghitung letak dock, lalu bentuknya: besar, kecuali kalau harus berbagi tempat dengan jendela.</summary>
    private bool ShouldBeBig()
    {
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var (screen, work) = Native.PrimaryMonitor();
        (int bottom, _smallGap) = DockLayout.Anchor(screen, work, scale, _settings.ReplaceTaskbar);
        double width = Math.Max(BaseWidth / Math.Max(_entries.Max(e => e.Grows ? e.BaseWidth : 0), 1) * DockShape.Big.Cell, _settings.ShowModules ? Modules.ActualWidth : 0);
        int half = (int)(Math.Min(width * scale, screen.Width) / 2), middle = (screen.Left + screen.Right) / 2;
        _zone = new(middle - half, bottom - (int)(DockLayout.BigHeight(_settings.ShowModules) * scale), middle + half, bottom);
        _covered = _watcher.IsTaken(_zone) ?? _covered;
        return !_covered || _settings.WhenCovered == WhenCovered.Tetap || (AutoHide && !StaysForSettings);
    }

    /// <summary>Tombol Start ada di baris modul; saat baris itu sembunyi, tombolnya pindah ke dock.</summary>
    private void UpdateSize()
    {
        _big = ShouldBeBig();
        bool startInDock = !(_big && _settings.ShowModules);
        if (startInDock != StartInDock)
        {
            if (startInDock) _entries.Insert(1, _startTile);
            else _entries.RemoveAt(1);
        }
        if (_size != (_big ? 1 : 0)) Animate();
        ApplyShape();
    }

    /// <summary>Menaikkan atau menurunkan dock yang areanya ditempati jendela, menurut letak kursor.</summary>
    private void FollowCursor()
    {
        bool up = _reveal.IsUp;
        _edgeTimer.IsEnabled = _reveal.Step(DateTime.Now, AutoHide && _covered && !StaysForSettings, !_hidden && CursorIsNear());
        if (up != _reveal.IsUp) Animate();
    }

    private bool CursorIsNear()
    {
        if (_menu is { IsOpen: true }) return true;
        if (!Native.GetCursorPos(out var at)) return false;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int top = _reveal.IsUp ? _zone.Top - (int)(12 * scale) : _zone.Bottom - (int)Math.Ceiling(Edge.Height * scale);
        return at.X >= _zone.Left && at.X < _zone.Right && at.Y >= top && at.Y < _zone.Bottom;
    }

    private void UpdateVisibility()
    {
        // Windows kadang memunculkan taskbar lagi, misalnya setelah menu Start dibuka.
        if (_settings.ReplaceTaskbar && !_peek.IsActive) WindowsTaskbar.Hide(freeSpace: AutoHide);
        UpdateSize();
        FollowCursor();
        bool fullscreen = _watcher.ForegroundIsFullscreen();
        _notch.SetHidden(fullscreen || !_settings.ShowNotch);
        _notch.SetSlim(_settings.SlimNotch && _watcher.ForegroundIsMaximized());
        bool hide = _peek.IsActive || fullscreen;
        if (hide == _hidden) return;
        _hidden = hide;
        Native.ShowWindow(_hwnd, hide ? Native.SW_HIDE : Native.SW_SHOWNA);
        if (!hide) Place();
    }

    private void OnTick()
    {
        if (_peek.IsActive) _peek.Tick(DateTime.Now, WindowsTaskbar.InUse());
        if (_watcher.SyncForeground()) Refresh();
        else UpdateVisibility();
        if (!_hidden) Place();
        if (!_hidden && Modules.IsVisible) Modules.Tick();
        _widgets.Tick(_watcher);
        UpdateCalendar();
    }

    private void UpdateCalendar()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (today == _day) return;
        _day = today;
        _calendarTile.SetIcon(Tiles.Calendar(today));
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
        bool still = !SystemParameters.ClientAreaAnimation; // pengguna mematikan animasi di Windows
        bool settled = Ease(ref _strength, Root.IsMouseOver ? 1 : 0, 0.28) & Ease(ref _size, _big ? 1 : 0, 0.2) & Ease(ref _down, _reveal.IsUp ? 0 : 1, 0.24);
        ApplyShape();
        if (!settled) return;
        _animating = false;
        CompositionTarget.Rendering -= OnFrame;

        bool Ease(ref double value, double target, double speed)
        {
            value += (target - value) * speed;
            if (!still && Math.Abs(target - value) >= 0.005) return false;
            value = target;
            return true;
        }
    }

    /// <summary>Menerapkan bentuk dock (kecil sampai besar) dan pembesaran ikon di bawah kursor.</summary>
    private void ApplyShape()
    {
        var shape = DockShape.Between(_size);
        double separators = _entries.Where(e => !e.Grows).Sum(e => e.BaseWidth);
        double grow = DockMagnify.MaxOf(_settings.Magnify), spare = (grow - 1) * DockMagnify.Radius; // tempat untuk ikon yang membesar
        double cell = DockLayout.CellSize(_entries.Count(e => e.Grows), SystemParameters.PrimaryScreenWidth - separators - SidePadding - 24 - spare, shape.Cell);
        double icon = cell - shape.Pad;
        foreach (var entry in _entries) entry.SetSize(cell, icon, (shape.Height - icon) / 2);
        var (scales, offset) = DockMagnify.Layout([.. _entries.Select(e => new DockMagnify.Slot(e.BaseWidth, e.Grows))], _mouse, _strength, grow);
        for (int i = 0; i < scales.Length; i++) _entries[i].SetScale(scales[i]);
        Shift.X = offset;

        Panel.Height = shape.Height;
        Panel.Radius = shape.Radius;
        double gap = _smallGap + (DockLayout.BigGap - _smallGap) * _size;
        Root.Margin = new(0, 0, 0, gap);
        double shown = _settings.ShowModules ? Math.Clamp((_size - 0.4) / 0.6, 0, 1) : 0;
        ModuleHost.Opacity = shown;
        ModuleHost.Margin = new(16, 0, 16, gap + shape.Height + DockLayout.ModuleGap - (1 - shown) * 24);
        ModuleHost.Visibility = shown > 0 ? Visibility.Visible : Visibility.Collapsed;

        Slide.Y = _down * (DockLayout.BigHeight(_settings.ShowModules) + 16);
        Body.Visibility = _down < 1 ? Visibility.Visible : Visibility.Hidden; // yang tersembunyi tidak digambar ulang
        Edge.Visibility = _reveal.IsUp ? Visibility.Collapsed : Visibility.Visible;
        Edge.Width = _zone.Width / VisualTreeHelper.GetDpi(this).DpiScaleX;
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

    internal PrayerSchedule? Prayers => _notch.Prayers;
    internal WeatherService Weather => _notch.Weather;
    internal ClipboardService Clips => _notch.Clips;
    internal NoticeService Notices => _notch.Notices;

    /// <summary>Membuka aplikasi pengirim notifikasi: jendelanya kalau sudah ada, atau aplikasinya.</summary>
    private void OpenApp(Notice notice)
    {
        string key = AppKey.FromAumid(notice.AppId);
        var item = _entries.OfType<AppEntry>().Select(e => e.Item).Where(i => i.Windows.Count > 0)
            .FirstOrDefault(i => (notice.AppId.Length > 0 && i.Key == key) || i.Name.Equals(notice.App, StringComparison.CurrentCultureIgnoreCase));
        if (item is not null) WindowWatcher.Activate(item.Windows[0].Handle);
        else if (notice.AppId.Length > 0) SystemStatus.Open(AppKey.AppsFolder + notice.AppId);
        else SystemStatus.OpenNotifications();
    }

    internal void OpenPage(NotchWindow.Page page)
    {
        if (_notch.OpenPage(page)) return;
        if (page == NotchWindow.Page.Salat) OpenSettings(SettingsWindow.PrayerPage); // jadwal hari ini juga tertulis di sana
        else if (page == NotchWindow.Page.Cuaca) OpenSettings(SettingsWindow.WeatherPage);
        else if (page == NotchWindow.Page.Air) OpenSettings(SettingsWindow.WaterPage);
        else SystemStatus.OpenNotifications();
    }

    /// <summary>Tombol "+": memilih kartu yang tampil di baris modul.</summary>
    private void OpenModuleMenu() => OpenMenu(
    [
        .. Enum.GetValues<ModuleKind>().Select(module => Entry(ModuleNames[module], () => Change(s => s.ToggleModule(module)), _settings.Modules.Contains(module))),
        new Separator(), Entry("Widget desktop…", () => OpenSettings(SettingsWindow.WidgetPage)),
    ], Modules.AddButton);

    internal static readonly Dictionary<ModuleKind, string> ModuleNames = new()
    {
        [ModuleKind.Jam] = "Jam", [ModuleKind.Musik] = "Musik", [ModuleKind.Baterai] = "Baterai",
        [ModuleKind.Sistem] = "CPU dan RAM", [ModuleKind.Fokus] = "Fokus", [ModuleKind.Tugas] = "Tugas", [ModuleKind.Salat] = "Jadwal salat",
        [ModuleKind.Cuaca] = "Cuaca", [ModuleKind.Air] = "Air minum",
    };

    private void OpenDockMenu()
    {
        var replace = Entry("Gantikan taskbar Windows", () => Change(s => s.ReplaceTaskbar = !s.ReplaceTaskbar));
        replace.IsChecked = _settings.ReplaceTaskbar;
        var autoHide = Entry("Sembunyi otomatis", () => Change(s => s.WhenCovered = AutoHide ? WhenCovered.Mengecil : WhenCovered.Sembunyi), AutoHide);
        var notch = Entry("Tampilkan notch", () => Change(s => s.ShowNotch = !s.ShowNotch));
        notch.IsChecked = _settings.ShowNotch;
        var modules = Entry("Tampilkan baris modul", () => Change(s => s.ShowModules = !s.ShowModules));
        modules.IsChecked = _settings.ShowModules;
        var widgets = _settings.Widgets.Count == 0
            ? Entry("Widget desktop…", () => OpenSettings(SettingsWindow.WidgetPage))
            : Entry("Tampilkan widget desktop", () => Change(s => s.ShowWidgets = !s.ShowWidgets), _settings.ShowWidgets);
        OpenMenu([replace, autoHide, notch, modules, widgets, Entry("Pengaturan", () => OpenSettings()), new Separator(), Entry("Keluar dari Concerto Dock", Close)], Root);
    }

    internal WidgetHost Widgets => _widgets;

    /// <summary>Menu klik kanan di sebuah widget.</summary>
    internal void OpenWidgetMenu(WidgetSpot spot, UIElement owner)
    {
        var sizes = WidgetSpot.SizesOf(spot.Kind).Order().ToList();
        var entries = new List<Control>();
        if (spot.Kind == WidgetKind.Foto)
        {
            var next = Entry("Foto berikutnya", _widgets.Photos.Next);
            next.IsEnabled = _widgets.Photos.Count > 1;
            entries.AddRange([next, Entry("Pilih folder foto…", () => PickPhotoFolder()), new Separator()]);
        }
        if (spot.Kind == WidgetKind.Catatan)
        {
            var copy = Entry("Salin catatan", () => ClipboardService.CopyText(_settings.Note.Whole));
            copy.IsEnabled = !_settings.Note.IsEmpty;
            entries.AddRange([copy, new Separator()]);
        }
        if (sizes.Count > 1)
        {
            foreach (var size in sizes)
            {
                var after = _widgets.Grid.With(_settings.Widgets, spot with { Size = size });
                var entry = Entry(after is null ? $"{size} (tidak muat)" : size.ToString(), () => Change(s => s.Widgets = after!), size == spot.Size);
                entry.IsEnabled = after is not null;
                entries.Add(entry);
            }
            entries.Add(new Separator());
        }
        entries.Add(Entry("Hapus widget", () => Change(s => s.ToggleWidget(spot.Kind, _widgets.Grid))));
        entries.Add(Entry("Atur widget…", () => OpenSettings(SettingsWindow.WidgetPage)));
        OpenMenu(entries, owner, atMouse: true);
    }

    internal void PickPhotoFolder(Window? owner = null)
    {
        if (_picking) return;
        var dialog = new OpenFolderDialog
        {
            Title = "Pilih folder foto untuk widget", InitialDirectory = _settings.PhotoFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        _picking = true;
        try
        {
            // Dock dijadikan pemiliknya, karena widget sendiri berada di belakang semua jendela.
            if (owner is null) Native.SetForegroundWindow(_hwnd);
            if (dialog.ShowDialog(owner ?? this) != true) return;
            if (dialog.FolderName == _settings.PhotoFolder) _widgets.Photos.Reread();
            else Change(s => s.PhotoFolder = dialog.FolderName);
        }
        finally { _picking = false; }
    }

    private List<Control> WindowEntries(DockItem item) =>
        item.Windows.Select(w => (Control)Entry(w.Title, () => WindowWatcher.Activate(w.Handle), w.Handle == _watcher.Foreground)).ToList();

    private static MenuItem Entry(string text, Action run, bool check = false)
    {
        var entry = new MenuItem { Header = text, IsChecked = check };
        entry.Click += (_, _) => run();
        return entry;
    }

    private void OpenMenu(IEnumerable<Control> entries, UIElement owner, bool atMouse = false)
    {
        var menu = new ContextMenu { PlacementTarget = owner, Placement = atMouse ? PlacementMode.MousePoint : PlacementMode.Top, VerticalOffset = atMouse ? 0 : -6 };
        TextOptions.SetTextFormattingMode(menu, TextFormattingMode.Display); // supaya sama tebalnya, di dock maupun di widget
        foreach (var entry in entries) menu.Items.Add(entry);
        _menu = menu;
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
        // Alt + F4 saat mengetik di notch atau widget tidak boleh menutupnya; keluar hanya lewat menu.
        // Kursor ketik harus tetap di aplikasi yang sedang dipakai, misalnya supaya Ctrl+V setelah memilih salinan masuk ke sana.
        HwndSource.FromHwnd(hwnd)!.AddHook((nint _, int msg, nint w, nint _, ref bool handled) =>
        {
            handled = msg == Native.WM_MOUSEACTIVATE || (msg == Native.WM_SYSCOMMAND && (w & 0xFFF0) == Native.SC_CLOSE);
            return msg == Native.WM_MOUSEACTIVATE ? Native.MA_NOACTIVATE : 0;
        });
    }

    public static void MoveTo(nint hwnd, int x, int y)
    {
        if (Native.GetWindowRect(hwnd, out var now) && now.Left == x && now.Top == y) return;
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
}
