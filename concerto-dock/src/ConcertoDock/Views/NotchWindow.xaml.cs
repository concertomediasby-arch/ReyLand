using System.Globalization;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Notch di tepi atas layar: kecil saat diam, melebar jadi panel berhalaman saat disentuh.</summary>
public partial class NotchWindow : Window
{
    internal enum Page { Beranda, Musik, Fokus, Air, Tugas, Kalender, Salat, Cuaca, Rak, Clipboard, Kontrol }

    private const double ClosedWidth = 200, ClosedHeight = 34, SlimWidth = 96, SlimHeight = 8, PanelWidth = 682, PanelHeight = 276, TabWidth = 41;

    /// <summary>Skala panel terbuka setelah dibesarkan lewat tombol panah.</summary>
    private const double LargeScale = 0.94;

    private const string SpeakerShape = "M0,5 H3 L7,1.5 V13.5 L3,10 H0 Z ";

    private static readonly CultureInfo Indonesia = CultureInfo.GetCultureInfo("id-ID");
    internal static readonly string[] PhaseNames = ["Fokus", "Istirahat", "Istirahat panjang"];

    private readonly DockSettings _settings;
    private readonly SettingsStore _store;
    private readonly MediaService _media;
    private readonly FocusTimer _focus;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _hover = new() { Interval = TimeSpan.FromMilliseconds(220) };
    private readonly DispatcherTimer _leave = new();
    private readonly DispatcherTimer _bars = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private readonly DispatcherTimer _copied = new() { Interval = TimeSpan.FromSeconds(4) };
    private readonly Random _random = new();
    private Page _page = Page.Beranda;
    private bool _addingTask, _editingTasks;
    private string? _focusTask, _copiedKey;
    private int _firstClip;
    private DateOnly _month, _drawnDay;
    private DateTime _lastWheel, _lastClipWheel;
    private DateTimeOffset _lastTick = DateTimeOffset.Now;
    private PrayerSchedule? _prayers;
    private ControlTile _wifi = null!, _bluetooth = null!, _storage = null!;
    private nint _hwnd;
    private bool _open, _slim, _hidden;

    /// <summary>Tugas ditambah, dicentang, atau dihapus.</summary>
    internal event Action? TasksChanged;

    /// <summary>Isinya nama halaman Pengaturan yang diminta, atau null untuk halaman pertama.</summary>
    public event Action<string?>? SettingsRequested;

    internal NotchWindow(DockSettings settings, SettingsStore store, MediaService media, WeatherService weather, ClipboardService clips, ShelfService shelf, NoticeService notices)
    {
        (Weather, Clips, _shelf, Notices) = (weather, clips, shelf, notices);
        _settings = settings;
        _store = store;
        _media = media;
        _focus = new(settings.Focus);
        InitializeComponent();
        BuildStatic();
        StartShelf();
        StartWater();
        StartTurning();
        StartIdle();
        _barTimer.Tick += (_, _) => FollowBar();
        MakeDraggable(ShelfAll, () => _settings.Shelf);
        ApplySize();

        _tick.Tick += (_, _) => OnTick();
        _hover.Tick += (_, _) =>
        {
            _hover.Stop();
            if (_dragging.IsEnabled)
            {
                if (!CursorInside()) return; // filenya cuma lewat
                Show(Page.Rak);
            }
            SetOpen(true);
        };
        _leave.Tick += (_, _) =>
        {
            _leave.Stop();
            if (Panel.IsKeyboardFocusWithin || (Shell.IsMouseOver && CursorInside())) return;
            // Notch baru memanjang ke bawah kursor yang diam. WPF baru tahu setelah kursornya bergerak, jadi tunggu lagi.
            if (_open && _barReveal.IsUp && CursorAtBar()) CloseAfter(TimeSpan.FromMilliseconds(450));
            else SetOpen(false);
        };
        _bars.Tick += (_, _) => { foreach (Rectangle bar in Bars.Children) bar.Height = _random.Next(4, 14); };
        _media.Changed += UpdateMusic;
        Weather.Changed += () => { if (_open && _page is Page.Beranda or Page.Cuaca) RefreshPage(); };
        Clips.Changed += () =>
        {
            if (_open && _page is Page.Clipboard) UpdateClips();
            else ClipCards.Children.Clear(); // kartu lama masih memegang isi yang mungkin baru saja dihapus
        };
        _copied.Tick += (_, _) => { _copied.Stop(); _copiedKey = null; UpdateClips(); };
        VolumeSlider.Edited += value => { SystemStatus.SetVolume((int)Math.Round(value * 100)); UpdateVolume(); };
        Deactivated += (_, _) => { if (!Shell.IsMouseOver) SetOpen(false); };
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        Loaded += (_, _) => { Clips.Apply(_settings); ApplySize(); OnTick(); UpdateMusic(); Show(_page); Place(); _tick.Start(); Notices.Apply(_settings); WakeNotch(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        OverlayWindow.MakeOverlay(_hwnd);
    }

    protected override void OnDpiChanged(DpiScale old, DpiScale now)
    {
        base.OnDpiChanged(old, now);
        ApplySize();
    }

    private void BuildStatic()
    {
        for (int i = 0; i < 4; i++) Bars.Children.Add(new Rectangle { Width = 3, Height = 6, RadiusX = 1.5, RadiusY = 1.5, Margin = new(1, 0, 1, 0), Fill = Brush("Pink"), VerticalAlignment = VerticalAlignment.Center });

        foreach (var page in Enum.GetValues<Page>())
        {
            var (first, second, icon, _) = About(page);
            string name = $"{first} {second}".Trim();
            var tab = new Button { Style = (Style)FindResource("Flat"), Width = TabWidth, Tag = new CornerRadius(12), ToolTip = name, Content = new Path { Style = (Style)FindResource("Solid"), Data = icon, RenderTransformOrigin = new(0.5, 0.5), RenderTransform = new ScaleTransform() } };
            System.Windows.Automation.AutomationProperties.SetName(tab, name);
            tab.Click += (_, _) => Show(page);
            Tabs.Children.Add(tab);
        }
        GearIcon.Data = NotchIcons.Gear;
        Kwek.Source = Tiles.AppIcon();

        foreach (var phase in Enum.GetValues<FocusPhase>())
        {
            var tab = new Button { Style = (Style)FindResource("Flat"), Padding = new(13, 0, 13, 0), FontSize = 15.5, Tag = new CornerRadius(15), Content = PhaseNames[(int)phase] };
            tab.Click += (_, _) => { _focus.Select(phase); _focusTask = null; UpdateFocus(); };
            Phases.Children.Add(tab);
        }

        // Dua baris kartu, ditambah tombol kecil di kanan bawah.
        ControlsTop.Children.Add(_wifi = Tile("Wi-Fi", "M0.5,5 A10,10 0 0 1 14.5,5 M3,8 A6.5,6.5 0 0 1 12,8 M5.8,10.9 A2.6,2.6 0 0 1 9.2,10.9", () => SystemStatus.Open("ms-settings:network-wifi")));
        ControlsTop.Children.Add(_bluetooth = Tile("Bluetooth", "M1,4 L9,11 L5,14.5 V0.5 L9,4 L1,11", () => SystemStatus.Open("ms-settings:bluetooth")));
        ControlsTop.Children.Add(Tile("Notifikasi", "M2,10.5 C3.5,9 3,7 3,5.5 A4.5,4.5 0 0 1 12,5.5 C12,7 11.5,9 13,10.5 Z M6,13.5 H9", SystemStatus.OpenNotifications, "Buka panel"));
        ControlsBottom.Children.Add(Tile("Layar", "M0,1 H15 V10.5 H0 Z M7.5,10.5 V14 M4,14 H11", () => SystemStatus.Open("ms-settings:display"), "Setelan layar"));
        ControlsBottom.Children.Add(_storage = Tile("Penyimpanan", "M1,2 H14 V7 H1 Z M1,8.5 H14 V13.5 H1 Z M11,4.5 H11.5 M11,11 H11.5", () => SystemStatus.Open("ms-settings:storagesense")));
        var small = new UniformGrid { Rows = 1 };
        AddSmall("Kunci laptop", "M1,6.5 H12 V14 H1 Z M3.5,6.5 V4 A3,3 0 0 1 9.5,4 V6.5", SystemStatus.Lock);
        AddSmall("Tangkap layar", "M3,0 V11 H14 M0,3 H11 V14", SystemStatus.TakeScreenshot);
        AddSmall("Setelan cepat", "M0,3 H7 M11,3 H15 M9,1 V5 M0,10 H3 M7,10 H15 M5,8 V12", SystemStatus.OpenQuickSettings);
        ControlsBottom.Children.Add(small);

        ControlTile Tile(string name, string shape, Action run, string note = "Buka setelan")
        {
            var tile = new ControlTile(name, Geometry.Parse(shape), note, (Style)FindResource("Icon")) { Style = (Style)FindResource("Flat"), Background = Brush("Chip"), Margin = new(5, 0, 5, 0), Tag = new CornerRadius(24) };
            tile.Click += (_, _) => { SetOpen(false); run(); };
            return tile;
        }

        void AddSmall(string name, string shape, Action run)
        {
            var button = new Button { Style = (Style)FindResource("Flat"), Background = Brush("Chip"), Margin = new(5, 0, 5, 0), Tag = new CornerRadius(24), ToolTip = name, Content = new Path { Style = (Style)FindResource("Icon"), Data = Geometry.Parse(shape) } };
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            button.Click += (_, _) => { SetOpen(false); run(); };
            small.Children.Add(button);
        }
    }

    /// <summary>Judul (bagian kedua berwarna), ikon di bar, dan warna khas tiap halaman.</summary>
    private static (string First, string Second, Geometry Icon, string Color) About(Page page) => page switch
    {
        Page.Beranda => ("Beranda", "", NotchIcons.Home, "Blue"),
        Page.Musik => ("Musik", "", NotchIcons.Music, "Pink"),
        Page.Fokus => ("Fokus", "", NotchIcons.Stopwatch, "Orange"),
        Page.Air => ("Air", "Minum", NotchIcons.Drop, "Sky"),
        Page.Tugas => ("Daftar", "Tugas", NotchIcons.Tasks, "Green"),
        Page.Kalender => ("Kalender", "", NotchIcons.Calendar, "Red"),
        Page.Salat => ("Jadwal", "Salat", NotchIcons.Moon, "Teal"),
        Page.Cuaca => ("Cuaca", "", NotchIcons.Weather, "Yellow"),
        Page.Rak => ("Rak", "File", NotchIcons.Folder, "Sky"),
        Page.Clipboard => ("Clipboard", "", NotchIcons.Clipboard, "Indigo"),
        _ => ("Pusat", "Kontrol", NotchIcons.Sliders, "Purple"),
    };

    private Brush Brush(string key) => (Brush)FindResource(key);

    // ---- Letak dan bentuk ----

    private void Place()
    {
        if (_hwnd == 0 || ActualWidth == 0) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var screen = Native.PrimaryMonitor().Screen;
        OverlayWindow.MoveTo(_hwnd, screen.Left + (screen.Width - (int)Math.Round(ActualWidth * scale)) / 2, screen.Top);
    }

    internal FocusTimer Timer => _focus;
    internal WeatherService Weather { get; }
    internal ClipboardService Clips { get; }

    /// <summary>Jadwal untuk kota yang dipilih, atau null kalau belum ada kota. Dipakai bersama oleh notch dan baris modul.</summary>
    internal PrayerSchedule? Prayers
    {
        get
        {
            if (_prayers?.City != _settings.City) _prayers = _settings.City is { } city ? new(city) : null;
            return _prayers;
        }
    }

    internal void ApplySettings()
    {
        _focus.SetLengths(_settings.Focus);
        Clips.Apply(_settings);
        Notices.Apply(_settings);
        if (!_settings.RestNotch || !_resting) WakeNotch();
        UpdateBars();
        ApplySize();
        if (_open) RefreshPage();
        ScheduleTurn();
    }

    private void ApplySize()
    {
        // Ringkas: satu titik kanvas per piksel layar, tapi tidak lebih kecil dari ukuran di layar 150%.
        double scale = _settings.LargeNotch ? LargeScale : Math.Clamp(1 / VisualTreeHelper.GetDpi(this).DpiScaleX, 2 / 3.0, 0.8);
        SizeIcon.Data = _settings.LargeNotch ? NotchIcons.Shrink : NotchIcons.Grow;
        SizeButton.ToolTip = _settings.LargeNotch ? "Kecilkan panel" : "Besarkan panel";
        System.Windows.Automation.AutomationProperties.SetName(SizeButton, (string)SizeButton.ToolTip);
        if (scale == PanelScale.ScaleX) return;
        PanelScale.ScaleX = PanelScale.ScaleY = scale;
        if (_open) Morph();
    }

    private void OnSize(object sender, RoutedEventArgs e)
    {
        _settings.LargeNotch = !_settings.LargeNotch;
        _store.Save(_settings);
        ApplySize();
    }

    /// <summary>Membuka halaman tertentu dari dock. False kalau notch sedang tidak ditampilkan.</summary>
    internal bool OpenPage(Page page)
    {
        if (_hidden) return false;
        Show(page);
        SetOpen(true);
        CloseAfter(TimeSpan.FromSeconds(6));
        return true;
    }

    internal void SetHidden(bool hidden)
    {
        if (hidden == _hidden || _hwnd == 0) return;
        _hidden = hidden;
        if (hidden) { SetOpen(false); EndNudge(); EndNotice(); }
        Native.ShowWindow(_hwnd, hidden ? Native.SW_HIDE : Native.SW_SHOWNA);
        UpdateBars();
    }

    /// <summary>Menipis saat jendela memenuhi layar, supaya tab browser di belakangnya tetap bisa diklik.</summary>
    internal void SetSlim(bool slim)
    {
        if (slim == _slim) return;
        _slim = slim;
        if (!_open) Morph();
    }

    private void SetOpen(bool open)
    {
        _hover.Stop();
        if (open == _open) return;
        _open = open;
        if (open) { (_resting, _noticing) = (false, false); _rest.Stop(); _noticeEnd.Stop(); EndNudge(); ScrollClips(0, false); RefreshPage(); }
        else
        {
            Keyboard.ClearFocus();
            _addingTask = _editingTasks = false;
            _shelfMessage = null;
            WakeNotch();
        }
        WatchBar();
        Morph();
        ScheduleTurn();
    }

    private void Morph()
    {
        var (width, height) = _open ? (PanelWidth * PanelScale.ScaleX, OpenHeight * PanelScale.ScaleY) : _nudging ? (NudgeWidth, NudgeHeight) : _noticing ? (NoticeWidth, _noticeHeight) : IsSmall ? (SlimWidth, SlimHeight) : (ClosedWidth, ClosedHeight);
        var time = TimeSpan.FromMilliseconds(_open ? 420 : 300);
        IEasingFunction ease = _open ? new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseOut };
        bool still = !SystemParameters.ClientAreaAnimation; // pengguna mematikan animasi di Windows
        Shell.BeginAnimation(WidthProperty, new DoubleAnimation(width, still ? TimeSpan.Zero : time) { EasingFunction = ease });
        Shell.BeginAnimation(HeightProperty, new DoubleAnimation(height, still ? TimeSpan.Zero : time) { EasingFunction = ease });
        Fade(Panel, _open);
        Fade(Idle, !_open && !IsSmall && !_nudging && !_noticing);
        Fade(Nudge, !_open && _nudging);
        Fade(NoticeView, !_open && _noticing && !_nudging);

        void Fade(UIElement part, bool visible)
        {
            if (visible) part.Visibility = Visibility.Visible;
            var fade = new DoubleAnimation(visible ? 1 : 0, still ? TimeSpan.Zero : TimeSpan.FromMilliseconds(visible ? 240 : 110)) { BeginTime = visible && !still ? TimeSpan.FromMilliseconds(110) : TimeSpan.Zero };
            if (!visible) fade.Completed += (_, _) => { if (part.Opacity < 0.05) part.Visibility = Visibility.Collapsed; };
            part.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void OnShellSize(object sender, SizeChangedEventArgs e)
    {
        double scale = PanelScale.ScaleY, grown = Math.Clamp((Shell.ActualHeight - ClosedHeight) / (ShortHeight * scale - ClosedHeight), 0, 1);
        double radius = Math.Min(14 + (50 * scale - 14) * grown, Shell.ActualHeight / 2 + 1);
        Shell.CornerRadius = new(0, 0, radius, radius);
        FlareLeft.Visibility = FlareRight.Visibility = Shell.ActualHeight < 20 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnEnter(object sender, MouseEventArgs e) 
    {
        _leave.Stop();
        if (_open || _nudging || _noticing) return;
        if (_settings.NotchOnHover) _hover.Start();
        else WakeNotch(); // supaya jelas apa yang akan diklik
    }
    private void OnLeave(object sender, MouseEventArgs e) { _hover.Stop(); CloseAfter(TimeSpan.FromMilliseconds(450)); }
    private void OnShellClick(object sender, MouseButtonEventArgs e)
    {
        if (_noticing) { OpenNotice(); return; }
        if (_nudging) Show(Page.Air);
        SetOpen(true);
    }

    private void CloseAfter(TimeSpan delay)
    {
        _leave.Stop();
        _leave.Interval = delay;
        _leave.Start();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        // Touchpad mengirim banyak langkah sekaligus; satu gerakan cukup satu halaman.
        if (!_open || DateTime.Now - _lastWheel < TimeSpan.FromMilliseconds(260)) return;
        _lastWheel = DateTime.Now;
        Step(e.Delta < 0 ? 1 : -1);
    }

    private void OnPreviousPage(object sender, RoutedEventArgs e) => Step(-1);
    private void OnNextPage(object sender, RoutedEventArgs e) => Step(1);

    private void Step(int by)
    {
        int count = Enum.GetValues<Page>().Length;
        Show((Page)(((int)_page + by + count) % count), by > 0);
    }

    // ---- Halaman ----

    /// <param name="forward">Arah gesernya, atau null untuk mengikuti urutan ikonnya.</param>
    private void Show(Page page, bool? forward = null)
    {
        bool changed = page != _page, animate = changed && _open && SystemParameters.ClientAreaAnimation;
        var from = _page;
        _page = page;
        var (first, second, _, color) = About(page);
        TitleFirst.Text = second.Length == 0 ? first : first + " ";
        TitleSecond.Text = second;
        TitleSecond.Foreground = Brush(color);
        PaintTabs(color, animate);
        if (page != Page.Tugas) Keyboard.ClearFocus();
        if (changed) _addingTask = _editingTasks = false;
        _month = DateOnly.FromDateTime(DateTime.Now);
        RefreshPage();
        if (changed) Glide(page, from, forward ?? page > from, animate);
        _turn.Restart(DateTime.Now);
        if (page == Page.Kontrol) _ = UpdateTilesAsync();
    }

    private void RefreshPage()
    {
        switch (_page)
        {
            case Page.Beranda: UpdateHome(); UpdateProgress(); break;
            case Page.Musik: UpdateProgress(); break;
            case Page.Fokus: UpdateFocus(); break;
            case Page.Air: UpdateWater(); break;
            case Page.Tugas: UpdateTasks(); break;
            case Page.Kalender: UpdateCalendar(); break;
            case Page.Salat: UpdatePrayers(); break;
            case Page.Cuaca: UpdateWeather(); break;
            case Page.Rak: UpdateShelf(true); break;
            case Page.Clipboard: UpdateClips(); break;
            case Page.Kontrol: UpdateVolume(); break;
        }
    }

    private void OnTick()
    {
        var now = DateTime.Now;
        bool finished = _focus.Tick(now);
        ClosedTime.Text = OpenTime.Text = now.ToShortTimeString();
        ClosedFocus.Text = _focus.Running ? Clock(_focus.Remaining(now)) : "";
        UpdateBars();
        if (DateOnly.FromDateTime(now) != _drawnDay)
        {
            _drawnDay = DateOnly.FromDateTime(now);
            OpenDate.Text = now.ToString("ddd d MMM yyyy", Indonesia);
            RefreshPage();
        }
        UpdateBattery();
        Weather.Tick(_settings.City, _settings.Weather);
        var moment = new DateTimeOffset(now);
        if (Prayers?.Due(_lastTick, moment, _settings.PrayerReminder) is not null) Alert(Page.Salat, _settings.PrayerSound);
        _lastTick = moment;
        if (finished)
        {
            _focusTask = null;
            Alert(Page.Fokus, _settings.FocusSound);
        }
        TickWater(now);
        if (_resting && _focus.Running) WakeNotch();
        ShowNextNotice();
        if (!_open) return;
        if (_page is Page.Beranda or Page.Musik) UpdateProgress();
        if (_page == Page.Air) UpdateWater();
        if (_page == Page.Fokus) UpdateFocus();
        if (_page == Page.Salat) UpdatePrayers();
        if (_page == Page.Kontrol && !VolumeSlider.IsMouseCaptured) UpdateVolume();
        Place();
    }

    /// <summary>Membuka halaman itu beberapa detik sebagai tanda. Saat notch sembunyi, hanya suaranya yang terdengar.</summary>
    private void Alert(Page page, bool sound)
    {
        if (sound) SystemSounds.Asterisk.Play();
        Show(page);
        if (_hidden) return;
        SetOpen(true);
        CloseAfter(TimeSpan.FromSeconds(6));
    }

    private static string Clock(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    private void UpdateBattery()
    {
        var battery = SystemStatus.Battery();
        var color = Brush(battery is ( <= 20, false) ? "Red" : "Green");
        foreach (var ring in (Ring[])[ClosedBattery, OpenBattery, HomeBattery])
        {
            ring.Value = (battery?.Percent ?? 100) / 100.0;
            ring.Lit = color;
        }
        HomeBatteryText.Text = battery is var (percent, _) ? $"{percent}%" : "AC";
        HomeBatteryNote.Text = battery is null ? "listrik" : battery.Value.Charging ? "diisi" : "baterai";
    }

    // Beranda

    private void UpdateHome()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        HomeMonth.Text = today.ToString("MMM", Indonesia);
        Week.Children.Clear();
        for (int i = -2; i <= 2; i++)
        {
            var day = today.AddDays(i);
            bool now = i == 0;
            Week.Children.Add(new Grid
            {
                Height = 52,
                Children =
                {
                    new TextBlock { Text = now ? day.ToString("ddd", Indonesia).ToUpper(Indonesia) : "", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Brush("Blue"), HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = day.Day.ToString(), FontSize = now ? 23 : 16.5, FontWeight = now ? FontWeights.Bold : FontWeights.Normal, Foreground = Brush(now ? "Blue" : "Soft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                    new Ellipse { Width = 5, Height = 5, Fill = now ? Brush("Blue") : null, VerticalAlignment = VerticalAlignment.Bottom },
                },
            });
        }
        var report = _settings.Weather ? Weather.Report : null;
        HomeWeather.Visibility = report is null ? Visibility.Collapsed : Visibility.Visible;
        HomePower.Visibility = report is null ? Visibility.Visible : Visibility.Collapsed;
        if (report is not null)
        {
            HomeSky.Source = WeatherArt.Of(report.Sky, report.IsDay);
            HomeDegrees.Text = $"{report.Now}°";
            HomeSkyText.Text = report.Text;
            HomeRain.Text = report.From(_settings.City!.DateAt(DateTimeOffset.Now)) is [var day, ..] ? $"Hujan {day.Rain}%" : _settings.City?.Name;
        }
        FillAgenda(HomeAgenda, 2);
        var link = new Button { Style = (Style)FindResource("Flat"), Foreground = Brush("Blue"), FontSize = 15.5, FontWeight = FontWeights.SemiBold, Height = 28, Padding = new(10, 0, 10, 0), Margin = new(-10, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Content = "Buka tugas →" };
        link.Click += (_, _) => Show(Page.Tugas);
        HomeAgenda.Children.Add(link);
    }

    /// <summary>Salat berikutnya kalau kotanya sudah dipilih, lalu tugas yang belum selesai.</summary>
    private void FillAgenda(Panel list, int max)
    {
        list.Children.Clear();
        if (Prayers?.Next(DateTimeOffset.Now) is { } next) Add("Teal", next.Prayer.ToString(), Hour(next.Time));
        foreach (var task in _settings.Tasks.Where(t => !t.Done).Take(max - list.Children.Count).ToList()) Add("Green", task.Text, null);
        if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = "Tidak ada tugas tersisa", FontSize = 16, Foreground = Brush("Soft"), Margin = new(0, 0, 0, 7) });

        void Add(string color, string text, string? time)
        {
            var row = new DockPanel { Margin = new(0, 0, 0, 7), Children = { new Border { Width = 4, Height = 18, CornerRadius = new(2), Background = Brush(color), Margin = new(1, 0, 10, 0) } } };
            if (time is not null) row.Children.Add(new TextBlock { Text = time, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Brush(color), Margin = new(0, 0, 9, 0) });
            row.Children.Add(new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
            list.Children.Add(row);
        }
    }

    // Musik

    private void UpdateMusic()
    {
        var track = _media.Current;
        MusicBody.Visibility = track is null ? Visibility.Collapsed : Visibility.Visible;
        MusicEmpty.Visibility = track is null ? Visibility.Visible : Visibility.Collapsed;
        HomeControls.Visibility = HomeProgress.Visibility = MusicBody.Visibility;
        HomeTitle.Text = track?.Title ?? "Musik";
        HomeArtist.Text = track?.Artist ?? "Putar lagu dulu";
        MusicTitle.Text = track?.Title;
        MusicArtist.Text = track?.Artist;
        HomePlay.Data = MusicPlay.Data = (Geometry)FindResource(track?.Playing == true ? "PauseShape" : "PlayShape");
        Brush art = track?.Art is { } image ? new ImageBrush(image) { Stretch = Stretch.UniformToFill } : Brush("Chip");
        HomeArt.Background = MusicArt.Background = ClosedArt.Background = art;
        UpdateProgress();
        UpdateBars();
        WakeForMusic();
    }

    private void UpdateProgress()
    {
        if (_media.Current is not { } track) return;
        var at = track.PositionAt(DateTime.Now);
        bool known = track.Length > TimeSpan.Zero; // siaran langsung tidak punya durasi
        HomeProgress.Value = MusicProgress.Value = known ? at / track.Length : 0;
        MusicNow.Text = known ? Clock(at) : "Langsung";
        MusicLeft.Text = known ? "-" + Clock(track.Length - at) : "";
    }

    private void UpdateBars()
    {
        bool playing = _settings.NotchMusic && _media.Current?.Playing == true, room = !_focus.Running;
        ClosedArt.Visibility = playing ? Visibility.Visible : Visibility.Collapsed;
        ClosedBattery.Visibility = playing ? Visibility.Collapsed : Visibility.Visible;
        Bars.Visibility = playing && room ? Visibility.Visible : Visibility.Collapsed;
        _bars.IsEnabled = playing && room && !_open && !IsSmall && !_hidden;
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) => _media.PlayPause();
    private void OnNext(object sender, RoutedEventArgs e) => _media.Next();
    private void OnPrevious(object sender, RoutedEventArgs e) => _media.Previous();

    // Fokus

    private void UpdateFocus()
    {
        var now = DateTime.Now;
        // Garisnya selalu kelipatan satu jam, jadi 25 menit mengisi 5 dari 12 kotak.
        double hours = Math.Ceiling(_focus.Total.TotalHours);
        FocusTime.Text = _focus.Remaining(now).ToString(_focus.Total.TotalHours > 1 ? @"h\:mm\:ss" : @"mm\:ss");
        FocusMeter.Value = _focus.Remaining(now).TotalHours / hours;
        FocusStart.Content = _focus.Running ? "Jeda" : "Mulai";
        FocusNote.Text = _focusTask ?? PhaseNames[(int)_focus.Phase];
        for (int i = 0; i < Phases.Children.Count; i++)
        {
            var tab = (Button)Phases.Children[i];
            bool current = i == (int)_focus.Phase;
            tab.Background = current ? new SolidColorBrush(Color.FromRgb(0x5B, 0x5B, 0x62)) : Brushes.Transparent;
            tab.Foreground = current ? Brushes.White : Brush("Soft");
            tab.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
        }

        FocusScale.Children.Clear();
        for (int i = 1; i <= 4; i++) FocusScale.Children.Add(new TextBlock { Text = $"{hours * 15 * i:0}", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brush("Soft"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 8, 0) });

        FocusStats.Children.Clear();
        AddStat("Istirahat", $"{_settings.Focus.ShortBreak} mnt");
        AddStat("Istirahat panjang", $"{_settings.Focus.LongBreak} mnt");
        AddStat("Ke istirahat panjang", $"{FocusTimer.RoundsPerLongBreak - _focus.DoneToday % FocusTimer.RoundsPerLongBreak} fokus");
        AddStat("Selesai hari ini", _focus.DoneToday.ToString());

        void AddStat(string name, string value) => FocusStats.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = name, FontSize = 14.5, Foreground = Brush("Soft") },
                new TextBlock { Text = value, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Brush("Orange") },
            },
        });
    }

    private void OnFocusToggle(object sender, RoutedEventArgs e) { _focus.Toggle(DateTime.Now); UpdateFocus(); }
    private void OnFocusReset(object sender, RoutedEventArgs e) { _focus.Select(_focus.Phase); _focusTask = null; UpdateFocus(); }

    /// <summary>Memulai fokus dari sebuah tugas; namanya tampil di bawah hitungan waktu.</summary>
    private void FocusOn(TodoItem task)
    {
        _focus.Select(FocusPhase.Focus);
        _focus.Toggle(DateTime.Now);
        _focusTask = task.Text;
        Show(Page.Fokus);
    }

    // Tugas

    private void UpdateTasks()
    {
        int done = _settings.Tasks.Count(t => t.Done), all = _settings.Tasks.Count;
        if (all == 0) _editingTasks = false;
        TaskCount.Text = $"{done}/{all}";
        TaskRing.Value = all == 0 ? 0 : (double)done / all;
        TaskEmpty.Visibility = all == 0 && !_addingTask ? Visibility.Visible : Visibility.Collapsed;
        TaskEntry.Visibility = _addingTask ? Visibility.Visible : Visibility.Collapsed;
        TaskAddIcon.Data = NotchIcons.Plus;
        TaskEditIcon.Data = _editingTasks ? NotchIcons.Check : NotchIcons.Pencil;
        TaskEdit.ToolTip = _editingTasks ? "Selesai mengubah" : "Ubah daftar";
        System.Windows.Automation.AutomationProperties.SetName(TaskEdit, (string)TaskEdit.ToolTip);
        TaskEdit.IsEnabled = all > 0;
        TaskEdit.Opacity = all > 0 ? 1 : 0.45;
        TaskList.Children.Clear();
        foreach (var task in _settings.Tasks.OrderBy(t => t.Done)) TaskList.Children.Add(_editingTasks ? EditRow(task) : TaskRow(task));
    }

    private Grid TaskRow(TodoItem task)
    {
        var check = new Grid
        {
            Width = 24, Height = 24,
            Children =
            {
                new Ellipse { Stroke = Brush(task.Done ? "Green" : "Soft"), StrokeThickness = 2, Fill = task.Done ? Brush("Green") : null },
                new Path { Style = (Style)FindResource("Icon"), Stroke = Brush("Card"), StrokeThickness = 2.4, Data = Geometry.Parse("M0,4 L3.5,7.5 L10,0"), Visibility = task.Done ? Visibility.Visible : Visibility.Collapsed },
            },
        };
        var text = new TextBlock { Text = task.Text, FontSize = 17, FontWeight = FontWeights.Medium, Margin = new(12, 0, task.Done ? 0 : 84, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = task.Done ? Brush("Soft") : Brushes.White, TextDecorations = task.Done ? TextDecorations.Strikethrough : null };
        var toggle = new Button { Style = (Style)FindResource("Flat"), Background = Brush(task.Done ? "Chip" : "Raised"), Padding = new(11, 0, 11, 0), Tag = new CornerRadius(18), HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = task.Text.Length > 30 ? task.Text : null, Content = new DockPanel { Children = { check, text } } };
        toggle.Click += (_, _) => EditTasks(s => s.ToggleTask(task.Id));
        var row = new Grid { Height = 42, Margin = new(0, 0, 0, 7), Children = { toggle } };
        if (task.Done) return row;
        var focus = new Button { Style = (Style)FindResource("Pill"), Background = new SolidColorBrush(Color.FromRgb(0x5B, 0x5B, 0x62)), Height = 28, FontSize = 14.5, Padding = new(12, 0, 12, 0), Tag = new CornerRadius(14), Margin = new(0, 0, 9, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Content = "Fokus", ToolTip = "Mulai fokus untuk tugas ini" };
        focus.Click += (_, _) => FocusOn(task);
        row.Children.Add(focus);
        return row;
    }

    private DockPanel EditRow(TodoItem task)
    {
        var remove = new Button { Style = (Style)FindResource("Round"), Background = Brush("Raised"), Margin = new(8, 0, 2, 0), ToolTip = "Hapus tugas", Content = new Path { Style = (Style)FindResource("Icon"), Stroke = Brush("Red"), Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9") } };
        System.Windows.Automation.AutomationProperties.SetName(remove, "Hapus " + task.Text);
        remove.Click += (_, _) => EditTasks(s => s.RemoveTask(task.Id));
        DockPanel.SetDock(remove, Dock.Right);
        var input = new TextBox { Text = task.Text, FontSize = 17, Foreground = Brushes.White, CaretBrush = Brush("Green"), Background = Brushes.Transparent, BorderThickness = new(0), VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 140 };
        System.Windows.Automation.AutomationProperties.SetName(input, "Ubah " + task.Text);
        input.PreviewMouseDown += OnTypingWanted;
        // Daftarnya tidak disusun ulang di sini, supaya kotak lain yang baru diklik tidak ikut hilang.
        input.LostKeyboardFocus += (_, _) => { if (_settings.RenameTask(task.Id, input.Text)) _store.Save(_settings); };
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) input.Text = task.Text;
            if (e.Key is Key.Enter or Key.Escape) Keyboard.ClearFocus();
        };
        return new() { Height = 42, Margin = new(0, 0, 0, 7), Children = { remove, new Border { Background = Brush("Raised"), CornerRadius = new(18), Padding = new(14, 0, 10, 0), Child = input } } };
    }

    /// <summary>Mencentang tugas dari widget di desktop.</summary>
    internal void ToggleTask(Guid id) => EditTasks(s => s.ToggleTask(id));

    private void EditTasks(Action<DockSettings> edit)
    {
        edit(_settings);
        _store.Save(_settings);
        UpdateTasks();
        TasksChanged?.Invoke();
    }

    private void OnTaskAdd(object sender, RoutedEventArgs e)
    {
        _addingTask = sender == TaskEmpty || !_addingTask;
        _editingTasks = false;
        UpdateTasks();
        if (_addingTask) Type(TaskInput);
        else Keyboard.ClearFocus();
    }

    private void OnTaskEdit(object sender, RoutedEventArgs e)
    {
        Keyboard.ClearFocus(); // menyimpan nama yang sedang diketik
        _editingTasks = !_editingTasks;
        _addingTask = false;
        UpdateTasks();
    }

    private void OnTaskKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            TaskInput.Clear();
            _addingTask = false;
            Keyboard.ClearFocus();
            UpdateTasks();
        }
        if (e.Key != Key.Enter) return;
        EditTasks(s => s.AddTask(TaskInput.Text));
        TaskInput.Clear();
        TaskScroll.ScrollToTop();
    }

    private void OnTaskText(object sender, TextChangedEventArgs e) =>
        TaskHint.Visibility = TaskInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Notch biasanya tidak mengambil fokus; untuk mengetik, fokus harus diminta sendiri.</summary>
    private void OnTypingWanted(object sender, MouseButtonEventArgs e) => Type((TextBox)sender);

    private void Type(TextBox input)
    {
        Native.SetForegroundWindow(_hwnd);
        Dispatcher.BeginInvoke(() => input.Focus(), DispatcherPriority.Input);
    }

    private void OnTaskWheel(object sender, MouseWheelEventArgs e)
    {
        if (TaskScroll.ScrollableHeight <= 0) return; // daftar pendek: scroll tetap mengganti halaman
        TaskScroll.ScrollToVerticalOffset(TaskScroll.VerticalOffset - Math.Sign(e.Delta) * 49);
        e.Handled = true;
    }

    // Kalender

    private void UpdateCalendar()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        MonthName.Text = _month.ToString(_month.Year == today.Year ? "MMMM" : "MMMM yyyy", Indonesia);
        Month.Children.Clear();
        foreach (string name in (string[])["Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min"])
            Month.Children.Add(new TextBlock { Text = name, FontSize = 13, Foreground = Brush(name == "Min" ? "Red" : "Soft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        foreach (var (date, inMonth) in MonthGrid.Build(_month.Year, _month.Month))
        {
            bool now = date == today;
            Month.Children.Add(new Border
            {
                Width = 23, Height = 23, CornerRadius = new(11.5), Background = now ? Brush("Red") : null,
                Child = new TextBlock
                {
                    Text = date.Day.ToString(), FontSize = 15, FontWeight = now ? FontWeights.Bold : FontWeights.Medium, Opacity = inMonth ? 1 : 0.3,
                    Foreground = date.DayOfWeek == DayOfWeek.Sunday && !now ? Brush("Red") : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
        int open = _settings.Tasks.Count(t => !t.Done);
        TodayNote.Text = open == 0 ? "" : $"{open} tugas";
        FillAgenda(TodayAgenda, 3);
    }

    private void OnTodayTask(object sender, RoutedEventArgs e)
    {
        Show(Page.Tugas);
        OnTaskAdd(TaskEmpty, e);
    }

    private void OnPreviousMonth(object sender, RoutedEventArgs e) { _month = _month.AddMonths(-1); UpdateCalendar(); }
    private void OnNextMonth(object sender, RoutedEventArgs e) { _month = _month.AddMonths(1); UpdateCalendar(); }

    // Salat

    private void UpdatePrayers()
    {
        PrayerBody.Visibility = Prayers is null ? Visibility.Collapsed : Visibility.Visible;
        PrayerEmpty.Visibility = Prayers is null ? Visibility.Visible : Visibility.Collapsed;
        if (Prayers is not { } schedule) return;

        var now = DateTimeOffset.Now;
        var focus = schedule.Focus(now);
        bool isTime = schedule.IsTime(now);
        // Setelah Isya, yang ditampilkan jadwal besok, karena Subuh berikutnya ada di sana.
        var day = schedule.Day(DateOnly.FromDateTime(focus.Time.DateTime));
        bool tomorrow = focus.Time.Date > now.ToOffset(focus.Time.Offset).Date;
        PrayerHead.Text = isTime ? $"Waktunya {focus.Prayer}" : $"{focus.Prayer} {Hour(focus.Time)}";
        PrayerLeft.Text = isTime ? "" : PrayerSchedule.Left(focus.Time - now);
        PrayerCity.Text = schedule.City.Name;
        PrayerDay.Text = $"{(tomorrow ? "Besok" : "Hari ini")}, {schedule.City.ZoneName}";
        PrayerExtra.Text = string.Join("   ·   ", new[] { Prayer.Imsak, Prayer.Terbit, Prayer.Duha }.Select(p => $"{p} {Hour(day[(int)p])}"));

        PrayerCards.Children.Clear();
        foreach (var prayer in PrayerSchedule.Daily)
        {
            var time = day[(int)prayer];
            bool current = prayer == focus.Prayer;
            var ink = current ? new SolidColorBrush(Color.FromRgb(0x06, 0x25, 0x1F)) : null;
            PrayerCards.Children.Add(new Border
            {
                Margin = new(5, 0, 5, 0), CornerRadius = new(22), Background = Brush(current ? "Teal" : "Card"), Opacity = !current && time <= now ? 0.65 : 1,
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = prayer.ToString(), FontSize = 15.5, Foreground = ink ?? Brush("Soft"), FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = Hour(time), FontSize = 23, Foreground = ink ?? Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            });
        }
    }

    /// <summary>Jam di kota itu, dengan format jam Windows.</summary>
    internal static string Hour(DateTimeOffset time) => time.DateTime.ToShortTimeString();

    private void OnChooseCity(object sender, RoutedEventArgs e) => RequestSettings(SettingsWindow.PrayerPage);

    // Cuaca

    private void UpdateWeather()
    {
        var today = (_settings.City?.DateAt(DateTimeOffset.Now)).GetValueOrDefault();
        var report = _settings.Weather ? Weather.Report : null;
        var days = report?.From(today) ?? [];
        bool ready = report is not null && days.Count > 0;
        WeatherBody.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        WeatherEmpty.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        if (!ready)
        {
            (WeatherEmptyTitle.Text, WeatherEmptyNote.Text, string? button) =
                _settings.City is null ? ("Pilih kota untuk melihat cuaca", "Kotanya sama dengan yang dipakai jadwal salat.", "Pilih kota")
                : !_settings.Weather ? ("Cuaca sedang dimatikan", "Kalau dinyalakan, datanya diambil dari internet.", "Nyalakan")
                : Weather.Problem is { } problem ? ("Cuaca belum bisa diambil", $"{problem}\nNanti dicoba lagi otomatis.", "Coba sekarang")
                : ("Mengambil cuaca…", _settings.City.Name, null);
            WeatherEmptyButton.Content = button;
            WeatherEmptyButton.Visibility = button is null ? Visibility.Collapsed : Visibility.Visible;
            return;
        }

        // Suhu sekarang bisa sedikit di luar prakiraan hari ini, jadi rentangnya ikut dilebarkan.
        int low = Math.Min(days[0].Low, report!.Now), high = Math.Max(days[0].High, report.Now);
        WeatherGauge.Mark = high == low ? 0.5 : (report.Now - low) / (double)(high - low);
        WeatherSky.Source = WeatherArt.Of(report.Sky, report.IsDay);
        WeatherNow.Text = $"{report.Now}°";
        WeatherText.Text = report.Text;
        WeatherLow.Text = $"{low}°";
        WeatherHigh.Text = $"{high}°";
        WeatherPlace.Text = $"{_settings.City?.Name} · terasa {report.FeelsLike}°";
        WeatherSource.Text = $"Open-Meteo.com, diambil {report.ReadAt.DateTime.ToShortTimeString()}";

        int coldest = days.Min(d => d.Low), span = Math.Max(1, days.Max(d => d.High) - coldest);
        WeatherDays.Children.Clear();
        foreach (var day in days)
        {
            string name = day.Date == today ? "Hari ini" : day.Date == today.AddDays(1) ? "Besok" : day.Date.ToString("dddd", Indonesia);
            var row = new Grid { Height = 36, ToolTip = $"{day.Text}, peluang hujan {day.Rain}%" };
            foreach (double width in (double[])[76, 34, 50, 34, 0, 38]) row.ColumnDefinitions.Add(new() { Width = width > 0 ? new(width) : new(1, GridUnitType.Star) });
            Put(0, Label(name, 16, Brushes.White, FontWeights.SemiBold));
            Put(1, new Image { Source = WeatherArt.Of(day.Sky), Width = 29, Height = 29 });
            Put(2, Label(day.Rain >= 10 ? $"{day.Rain}%" : "", 13.5, Brush("Blue"), FontWeights.SemiBold), HorizontalAlignment.Center);
            Put(3, Label($"{day.Low}°", 16, Brush("Soft"), FontWeights.Medium), HorizontalAlignment.Right);
            Put(4, new HeatLine { From = (day.Low - coldest) / (double)span, To = (day.High - coldest) / (double)span, Height = 14, Margin = new(6, 0, 4, 0) });
            Put(5, Label($"{day.High}°", 16, Brushes.White, FontWeights.SemiBold), HorizontalAlignment.Right);
            WeatherDays.Children.Add(row);

            void Put(int column, FrameworkElement part, HorizontalAlignment side = HorizontalAlignment.Stretch)
            {
                Grid.SetColumn(part, column);
                (part.HorizontalAlignment, part.VerticalAlignment) = (side, VerticalAlignment.Center);
                row.Children.Add(part);
            }
        }

        static TextBlock Label(string text, double size, Brush color, FontWeight weight) => new() { Text = text, FontSize = size, Foreground = color, FontWeight = weight };
    }

    private void OnWeatherButton(object sender, RoutedEventArgs e)
    {
        if (_settings.City is null) { RequestSettings(SettingsWindow.WeatherPage); return; }
        if (!_settings.Weather)
        {
            _settings.Weather = true;
            _store.Save(_settings);
        }
        Weather.Retry();
        Weather.Tick(_settings.City, true);
        UpdateWeather();
    }

    // Clipboard

    private const double ClipWidth = 140, ClipGap = 10;
    private const int ClipsVisible = 4;

    private void UpdateClips()
    {
        int count = Clips.Items.Count;
        ClipBody.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ClipEmpty.Visibility = count > 0 ? Visibility.Collapsed : Visibility.Visible;
        ClipEmptyButton.Visibility = _settings.Clipboard ? Visibility.Collapsed : Visibility.Visible;
        (ClipEmptyTitle.Text, ClipEmptyNote.Text) = _settings.Clipboard
            ? ("Belum ada salinan", "Salin teks, gambar, atau file. Nanti muncul di sini.")
            : ("Riwayat clipboard masih mati", "Kalau dinyalakan, yang kamu salin dicatat di memori saja\ndan hilang saat aplikasi ditutup.");
        ClipCards.Children.Clear();
        if (count == 0) return;
        foreach (var item in Clips.Items) ClipCards.Children.Add(ClipCard(item));
        ClipNote.Text = _copiedKey is null ? $"{count} salinan. Klik kartunya untuk menyalin lagi." : "Disalin. Tempel dengan Ctrl + V.";
        ClipNote.Foreground = Brush(_copiedKey is null ? "Soft" : "Green");
        ScrollClips(_firstClip, false);
    }

    private Grid ClipCard(ClipItem item)
    {
        bool copied = item.Key == _copiedKey;
        var (shape, color) = copied ? ("M1,6 L4.6,9.4 L11,2.4", "Green") : item.Kind switch
        {
            ClipKind.Tautan => ("M5,7 A2.6,2.6 0 0 0 8.7,7 L10.6,5.1 A2.6,2.6 0 0 0 6.9,1.4 L6,2.3 M7,5 A2.6,2.6 0 0 0 3.3,5 L1.4,6.9 A2.6,2.6 0 0 0 5.1,10.6 L6,9.7", "Blue"),
            ClipKind.Gambar => ("M1,1.5 H11 V10.5 H1 Z M1.4,9 L4.6,5.8 L7,8.2 L8.4,6.8 L10.8,9.2", "Orange"),
            ClipKind.File => ("M2.4,1 H7 L9.8,3.8 V11 H2.4 Z M6.8,1.2 V4 H9.6", "Teal"),
            _ => ("M1.5,2 H10.5 M1.5,6 H10.5 M1.5,10 H7", "Indigo"),
        };
        var icon = new Path { Style = (Style)FindResource("Icon"), Stroke = Brush(color), StrokeThickness = copied ? 2.2 : 1.6, Data = Geometry.Parse(shape), Width = 13, Height = 13, HorizontalAlignment = HorizontalAlignment.Left };
        var age = new TextBlock { Text = copied ? "Disalin" : item.Age(DateTimeOffset.Now), FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = Brush(copied ? "Green" : "Soft"), Margin = new(19, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var top = new Grid { Height = 18, VerticalAlignment = VerticalAlignment.Top, Children = { icon, age } };
        var detail = new TextBlock { Text = item.Detail, FontSize = 12.5, Foreground = Brush("Soft"), VerticalAlignment = VerticalAlignment.Bottom, TextTrimming = TextTrimming.CharacterEllipsis };
        FrameworkElement body = item.Thumbnail is ImageSource picture
            ? new Border { CornerRadius = new(9), Background = new ImageBrush(picture) { Stretch = Stretch.UniformToFill } }
            : new TextBlock { Text = item.Preview, FontSize = 14, LineHeight = 17.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, FontWeight = item.Kind is ClipKind.Teks ? FontWeights.Medium : FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
        body.Margin = new(0, 23, 0, 20);
        string name = item.Kind is ClipKind.Gambar ? $"Gambar {item.Text}" : item.Preview;
        var copy = new Button
        {
            Style = (Style)FindResource("Flat"), Background = Brush("Chip"), Tag = new CornerRadius(18), Padding = new(12, 11, 12, 9),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = new Grid { Height = 118, Children = { top, body, detail } },
        };
        System.Windows.Automation.AutomationProperties.SetName(copy, "Salin lagi: " + name);
        copy.Click += async (_, _) =>
        {
            bool done = await Clips.CopyAsync(item);
            _copiedKey = done ? item.Key : null;
            _copied.Stop();
            if (done) { _copied.Start(); ScrollClips(0, true); }
            UpdateClips();
            if (!done) ClipNote.Text = "Clipboard sedang dipakai aplikasi lain. Coba lagi.";
        };
        var card = new Grid { Width = ClipWidth, Height = 138, Margin = new(0, 0, ClipGap, 0), Children = { copy } };
        card.Children.Add(CornerRemove(card, "Hapus dari riwayat", name, () => Clips.Remove(item)));
        return card;
    }

    /// <summary>Silang di pojok kartu, yang muncul selama kursor ada di kartunya.</summary>
    private Button CornerRemove(Grid card, string tip, string name, Action run)
    {
        var remove = new Button { Style = (Style)FindResource("Round"), Width = 24, Height = 24, Background = Brush("Raised"), Tag = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 7, 7, 0), Visibility = Visibility.Collapsed, ToolTip = tip, Content = new Path { Style = (Style)FindResource("Icon"), StrokeThickness = 1.8, Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7") } };
        System.Windows.Automation.AutomationProperties.SetName(remove, $"{tip}: {name}");
        remove.Click += (_, _) => run();
        card.MouseEnter += (_, _) => remove.Visibility = Visibility.Visible;
        card.MouseLeave += (_, _) => remove.Visibility = Visibility.Collapsed;
        return remove;
    }

    private void ScrollClips(int first, bool smooth)
    {
        _firstClip = Math.Clamp(first, 0, Math.Max(0, Clips.Items.Count - ClipsVisible));
        // Di ujung kanan, kartu terakhir dirapatkan ke tepi.
        double shift = Math.Min(_firstClip * (ClipWidth + ClipGap), Math.Max(0, Clips.Items.Count * (ClipWidth + ClipGap) - ClipGap - (PanelWidth - 72)));
        var time = smooth && SystemParameters.ClientAreaAnimation ? TimeSpan.FromMilliseconds(220) : TimeSpan.Zero;
        ClipShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-shift, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    /// <summary>Scroll menggeser kartu dulu. Halaman baru berganti kalau sudah di ujung dan scroll-nya sempat berhenti.</summary>
    private void OnClipWheel(object sender, MouseWheelEventArgs e)
    {
        var now = DateTime.Now;
        var pause = TimeSpan.FromMilliseconds(260);
        if (now - _lastWheel < pause) return; // baru saja sampai di halaman ini
        int before = _firstClip;
        if (now - _lastClipWheel > TimeSpan.FromMilliseconds(60)) ScrollClips(_firstClip + (e.Delta < 0 ? 1 : -1), true);
        if (before == _firstClip && now - _lastClipWheel >= pause) return;
        _lastClipWheel = now;
        e.Handled = true;
    }

    private void OnClipClear(object sender, RoutedEventArgs e) => Clips.Clear();

    private void OnClipEnable(object sender, RoutedEventArgs e)
    {
        _settings.Clipboard = true;
        _store.Save(_settings);
        Clips.Apply(_settings);
        UpdateClips();
    }

    // Kontrol

    private void UpdateVolume()
    {
        var volume = SystemStatus.Volume();
        var (level, muted) = volume ?? (0, true);
        VolumeSlider.Value = level / 100.0;
        VolumeSlider.Opacity = muted ? 0.45 : 1;
        VolumeSlider.ToolTip = volume is null ? "Tidak ada perangkat suara" : muted ? "Bisu" : $"Volume {level}%";
        // Ikonnya ada di dasar penggeser, jadi menggelap saat bagian putihnya sudah sampai di sana.
        VolumeIcon.Stroke = level >= 20 ? Brush("Card") : Brushes.White;
        VolumeIcon.Data = Geometry.Parse(SpeakerShape + (muted ? "M10,5.5 L14,9.5 M14,5.5 L10,9.5" : level < 50 ? "M9.8,5 A3.4,3.4 0 0 1 9.8,10" : "M9.8,5 A3.4,3.4 0 0 1 9.8,10 M12,2.8 A6.4,6.4 0 0 1 12,12.2"));
        MuteButton.ToolTip = muted ? "Bunyikan" : "Bisukan";
        System.Windows.Automation.AutomationProperties.SetName(MuteButton, muted ? "Bunyikan" : "Bisukan");
    }

    private async Task UpdateTilesAsync()
    {
        _storage.SetNote(SystemStatus.FreeSpace() is { } free ? $"{free} GB kosong" : null);
        var (wifi, bluetooth) = await SystemStatus.RadiosAsync();
        _wifi.SetOn(wifi, Brush("Chip"));
        _bluetooth.SetOn(bluetooth, Brush("Chip"));
    }

    private void OnMute(object sender, RoutedEventArgs e)
    {
        if (SystemStatus.Volume() is var (_, muted)) SystemStatus.SetMuted(!muted);
        UpdateVolume();
    }

    private void OnSettings(object sender, RoutedEventArgs e) => RequestSettings(null);

    private void RequestSettings(string? page)
    {
        SetOpen(false);
        SettingsRequested?.Invoke(page);
    }
}
