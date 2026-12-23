using System.Globalization;
using System.Media;
using System.Windows;
using System.Windows.Controls;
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
    internal enum Page { Beranda, Musik, Fokus, Tugas, Kalender, Salat, Kontrol }

    private const double ClosedWidth = 200, ClosedHeight = 34, SlimWidth = 96, SlimHeight = 8, OpenWidth = 640, OpenHeight = 236;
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
    private readonly Random _random = new();
    private Page _page = Page.Beranda;
    private DateOnly _month, _drawnDay;
    private DateTime _lastWheel;
    private DateTimeOffset _lastTick = DateTimeOffset.Now;
    private PrayerSchedule? _prayers;
    private nint _hwnd;
    private bool _open, _slim, _hidden;

    /// <summary>Isinya nama halaman Pengaturan yang diminta, atau null untuk halaman pertama.</summary>
    public event Action<string?>? SettingsRequested;

    internal NotchWindow(DockSettings settings, SettingsStore store, MediaService media)
    {
        _settings = settings;
        _store = store;
        _media = media;
        _focus = new(settings.Focus);
        InitializeComponent();
        BuildStatic();

        _tick.Tick += (_, _) => OnTick();
        _hover.Tick += (_, _) => { _hover.Stop(); SetOpen(true); };
        _leave.Tick += (_, _) => { _leave.Stop(); if (!Shell.IsMouseOver && !TaskInput.IsKeyboardFocused) SetOpen(false); };
        _bars.Tick += (_, _) => { foreach (Rectangle bar in Bars.Children) bar.Height = _random.Next(4, 14); };
        _media.Changed += UpdateMusic;
        VolumeMeter.Edited += value => { SystemStatus.SetVolume((int)Math.Round(value * 100)); UpdateVolume(); };
        Deactivated += (_, _) => { if (!Shell.IsMouseOver) SetOpen(false); };
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        Loaded += (_, _) => { OnTick(); UpdateMusic(); Show(_page); Place(); _tick.Start(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        OverlayWindow.MakeOverlay(_hwnd);
    }

    private void BuildStatic()
    {
        for (int i = 0; i < 4; i++) Bars.Children.Add(new Rectangle { Width = 3, Height = 6, RadiusX = 1.5, RadiusY = 1.5, Margin = new(1, 0, 1, 0), Fill = Brush("Amber"), VerticalAlignment = VerticalAlignment.Center });

        foreach (var page in Enum.GetValues<Page>())
        {
            var dot = new Button { Style = (Style)FindResource("Flat"), Height = 16, Padding = new(4, 0, 4, 0), ToolTip = page.ToString(), Content = new Border { Height = 6, Width = 6, CornerRadius = new(3) } };
            System.Windows.Automation.AutomationProperties.SetName(dot, page.ToString());
            dot.Click += (_, _) => Show(page);
            Dots.Children.Add(dot);
        }

        foreach (var phase in Enum.GetValues<FocusPhase>())
        {
            var tab = new Button { Style = (Style)FindResource("Flat"), Height = 28, Padding = new(12, 0, 12, 0), Margin = new(0, 0, 4, 0), Content = PhaseNames[(int)phase] };
            tab.Click += (_, _) => { _focus.Select(phase); UpdateFocus(); };
            Phases.Children.Add(tab);
        }

        AddControl("Wi-Fi", "M0.5,5 A10,10 0 0 1 14.5,5 M3,8 A6.5,6.5 0 0 1 12,8 M5.8,10.9 A2.6,2.6 0 0 1 9.2,10.9", () => SystemStatus.Open("ms-settings:network-wifi"));
        AddControl("Bluetooth", "M1,4 L9,11 L5,14.5 V0.5 L9,4 L1,11", () => SystemStatus.Open("ms-settings:bluetooth"));
        AddControl("Layar", "M0,1 H15 V10.5 H0 Z M7.5,10.5 V14 M4,14 H11", () => SystemStatus.Open("ms-settings:display"));
        AddControl("Notifikasi", "M2,10.5 C3.5,9 3,7 3,5.5 A4.5,4.5 0 0 1 12,5.5 C12,7 11.5,9 13,10.5 Z M6,13.5 H9", SystemStatus.OpenNotifications);
        AddControl("Tangkap layar", "M3,0 V11 H14 M0,3 H11 V14", SystemStatus.TakeScreenshot);
        AddControl("Kunci laptop", "M1,6.5 H12 V14 H1 Z M3.5,6.5 V4 A3,3 0 0 1 9.5,4 V6.5", SystemStatus.Lock);
        AddControl("Setelan cepat", "M0,3 H7 M11,3 H15 M9,1 V5 M0,10 H3 M7,10 H15 M5,8 V12", SystemStatus.OpenQuickSettings);
        AddControl("Penyimpanan", "M1,2 H14 V7 H1 Z M1,8.5 H14 V13.5 H1 Z M11,4.5 H11.5 M11,11 H11.5", () => SystemStatus.Open("ms-settings:storagesense"));

        void AddControl(string name, string shape, Action run)
        {
            var icon = new Path { Style = (Style)FindResource("Icon"), Data = Geometry.Parse(shape), Width = 18 };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, new TextBlock { Text = name, FontSize = 12, Margin = new(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } } };
            var button = new Button { Style = (Style)FindResource("CardButton"), Margin = new(4), Padding = new(12, 0, 6, 0), HorizontalContentAlignment = HorizontalAlignment.Left, Content = row };
            button.Click += (_, _) => { run(); SetOpen(false); };
            Controls.Children.Add(button);
        }
    }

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
        UpdateBars();
        if (_open) RefreshPage();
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
        if (hidden) SetOpen(false);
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
        if (open) RefreshPage();
        else Keyboard.ClearFocus();
        Morph();
    }

    private void Morph()
    {
        var (width, height) = _open ? (OpenWidth, OpenHeight) : _slim ? (SlimWidth, SlimHeight) : (ClosedWidth, ClosedHeight);
        var time = TimeSpan.FromMilliseconds(_open ? 420 : 300);
        IEasingFunction ease = _open ? new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseOut };
        bool still = !SystemParameters.ClientAreaAnimation; // pengguna mematikan animasi di Windows
        Shell.BeginAnimation(WidthProperty, new DoubleAnimation(width, still ? TimeSpan.Zero : time) { EasingFunction = ease });
        Shell.BeginAnimation(HeightProperty, new DoubleAnimation(height, still ? TimeSpan.Zero : time) { EasingFunction = ease });
        Fade(Panel, _open);
        Fade(Idle, !_open && !_slim);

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
        double grown = Math.Clamp((Shell.ActualHeight - ClosedHeight) / (OpenHeight - ClosedHeight), 0, 1);
        double radius = Math.Min(14 + 20 * grown, Shell.ActualHeight / 2 + 1);
        Shell.CornerRadius = new(0, 0, radius, radius);
        FlareLeft.Visibility = FlareRight.Visibility = Shell.ActualHeight < 20 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnEnter(object sender, MouseEventArgs e) { _leave.Stop(); if (!_open && _settings.NotchOnHover) _hover.Start(); }
    private void OnLeave(object sender, MouseEventArgs e) { _hover.Stop(); CloseAfter(TimeSpan.FromMilliseconds(450)); }
    private void OnShellClick(object sender, MouseButtonEventArgs e) => SetOpen(true);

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
        int count = Enum.GetValues<Page>().Length;
        Show((Page)(((int)_page + (e.Delta < 0 ? 1 : count - 1)) % count));
    }

    // ---- Halaman ----

    private void Show(Page page)
    {
        _page = page;
        PageTitle.Text = page.ToString();
        for (int i = 0; i < Pages.Children.Count; i++)
        {
            bool current = i == (int)page;
            Pages.Children[i].Visibility = current ? Visibility.Visible : Visibility.Collapsed;
            var dot = (Border)((Button)Dots.Children[i]).Content;
            dot.Width = current ? 22 : 6;
            dot.Background = current ? Brushes.White : new SolidColorBrush(Color.FromArgb(0x59, 255, 255, 255));
        }
        if (page != Page.Tugas) Keyboard.ClearFocus();
        _month = DateOnly.FromDateTime(DateTime.Now);
        RefreshPage();
    }

    private void RefreshPage()
    {
        switch (_page)
        {
            case Page.Beranda: UpdateHome(); UpdateProgress(); break;
            case Page.Musik: UpdateProgress(); break;
            case Page.Fokus: UpdateFocus(); break;
            case Page.Tugas: UpdateTasks(); break;
            case Page.Kalender: UpdateCalendar(); break;
            case Page.Salat: UpdatePrayers(); break;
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
            OpenDate.Text = now.ToString("ddd, d MMM yyyy", Indonesia);
            RefreshPage();
        }
        UpdateBattery();
        var moment = new DateTimeOffset(now);
        if (Prayers?.Due(_lastTick, moment, _settings.PrayerReminder) is not null) Alert(Page.Salat, _settings.PrayerSound);
        _lastTick = moment;
        if (finished) Alert(Page.Fokus, _settings.FocusSound);
        if (!_open) return;
        if (_page is Page.Beranda or Page.Musik) UpdateProgress();
        if (_page == Page.Fokus) UpdateFocus();
        if (_page == Page.Salat) UpdatePrayers();
        if (_page == Page.Kontrol && !VolumeMeter.IsMouseCaptured) UpdateVolume();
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
        var color = Brush(battery is ( <= 20, false) ? "Coral" : "Mint");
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
        Week.Children.Clear();
        for (int i = -2; i <= 2; i++)
        {
            var day = today.AddDays(i);
            bool now = i == 0;
            Week.Children.Add(new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = day.ToString("ddd", Indonesia), FontSize = 11, Foreground = Brush(now ? "Sky" : "Soft"), HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = day.Day.ToString(), FontSize = now ? 22 : 16, FontWeight = now ? FontWeights.Bold : FontWeights.Normal, Foreground = now ? Brushes.White : Brush("Soft"), HorizontalAlignment = HorizontalAlignment.Center, Height = 30, Padding = new(0, now ? 0 : 5, 0, 0) },
                },
            });
        }

        HomeTasks.Children.Clear();
        var open = _settings.Tasks.Where(t => !t.Done).Take(2).ToList();
        foreach (var task in open)
            HomeTasks.Children.Add(new DockPanel
            {
                Margin = new(0, 0, 0, 6),
                Children = { new Ellipse { Width = 7, Height = 7, Fill = Brush("Mint"), Margin = new(2, 1, 9, 0) }, new TextBlock { Text = task.Text, TextTrimming = TextTrimming.CharacterEllipsis } },
            });
        var link = new Button { Style = (Style)FindResource("Flat"), Foreground = Brush("Sky"), Height = 26, Padding = new(8, 0, 8, 0), Margin = new(-8, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Content = open.Count == 0 ? "Tambah tugas" : "Lihat semua tugas" };
        link.Click += (_, _) => Show(Page.Tugas);
        HomeTasks.Children.Add(link);
    }

    // Musik

    private void UpdateMusic()
    {
        var track = _media.Current;
        MusicBody.Visibility = track is null ? Visibility.Collapsed : Visibility.Visible;
        MusicEmpty.Visibility = track is null ? Visibility.Visible : Visibility.Collapsed;
        HomeControls.Visibility = HomeProgress.Visibility = MusicBody.Visibility;
        HomeTitle.Text = track?.Title ?? "Tidak ada musik";
        HomeArtist.Text = track?.Artist ?? "Putar lagu untuk mulai";
        MusicTitle.Text = track?.Title;
        MusicArtist.Text = track?.Artist;
        HomePlay.Data = MusicPlay.Data = (Geometry)FindResource(track?.Playing == true ? "PauseShape" : "PlayShape");
        Brush art = track?.Art is { } image ? new ImageBrush(image) { Stretch = Stretch.UniformToFill } : Brush("Card");
        HomeArt.Background = MusicArt.Background = ClosedArt.Background = art;
        UpdateProgress();
        UpdateBars();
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
        _bars.IsEnabled = playing && room && !_open && !_slim && !_hidden;
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) => _media.PlayPause();
    private void OnNext(object sender, RoutedEventArgs e) => _media.Next();
    private void OnPrevious(object sender, RoutedEventArgs e) => _media.Previous();

    // Fokus

    private void UpdateFocus()
    {
        var now = DateTime.Now;
        FocusTime.Text = _focus.Remaining(now).ToString(@"mm\:ss");
        FocusMeter.Segments = (int)Math.Min(30, _focus.Total.TotalMinutes);
        FocusMeter.Value = 1 - _focus.Progress(now);
        FocusStart.Content = _focus.Running ? "Jeda" : "Mulai";
        FocusDone.Text = $"{_focus.DoneToday} fokus selesai hari ini";
        for (int i = 0; i < Phases.Children.Count; i++)
        {
            var tab = (Button)Phases.Children[i];
            bool current = i == (int)_focus.Phase;
            tab.Foreground = current ? Brush("Coral") : Brush("Soft");
            tab.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private void OnFocusToggle(object sender, RoutedEventArgs e) { _focus.Toggle(DateTime.Now); UpdateFocus(); }
    private void OnFocusReset(object sender, RoutedEventArgs e) { _focus.Select(_focus.Phase); UpdateFocus(); }

    // Tugas

    private void UpdateTasks()
    {
        int done = _settings.Tasks.Count(t => t.Done), all = _settings.Tasks.Count;
        TaskCount.Text = $"{done}/{all}";
        TaskRing.Value = all == 0 ? 0 : (double)done / all;
        TaskList.Children.Clear();
        if (all == 0) TaskList.Children.Add(new TextBlock { Text = "Belum ada tugas. Tulis yang pertama di bawah.", Foreground = Brush("Soft"), Margin = new(4, 34, 0, 0) });
        foreach (var task in _settings.Tasks.OrderBy(t => t.Done))
        {
            var check = new Grid
            {
                Width = 20, Height = 20,
                Children =
                {
                    new Ellipse { Stroke = Brush(task.Done ? "Mint" : "Soft"), StrokeThickness = 1.8, Fill = task.Done ? Brush("Mint") : null },
                    new Path { Style = (Style)FindResource("Icon"), Stroke = Brushes.Black, StrokeThickness = 2, Data = Geometry.Parse("M0,3.5 L3,6.5 L8.5,0"), Visibility = task.Done ? Visibility.Visible : Visibility.Collapsed },
                },
            };
            var text = new TextBlock { Text = task.Text, Margin = new(11, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = task.Done ? Brush("Soft") : Brushes.White, TextDecorations = task.Done ? TextDecorations.Strikethrough : null };
            var toggle = new Button { Style = (Style)FindResource("CardButton"), Height = 34, Padding = new(10, 0, 8, 0), HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = task.Text, Content = new DockPanel { Children = { check, text } } };
            toggle.Click += (_, _) => EditTasks(s => s.ToggleTask(task.Id));
            var remove = new Button { Style = (Style)FindResource("Flat"), Width = 34, Height = 34, ToolTip = "Hapus tugas", Content = new Path { Style = (Style)FindResource("Icon"), Stroke = Brush("Soft"), Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8") } };
            System.Windows.Automation.AutomationProperties.SetName(remove, "Hapus " + task.Text);
            remove.Click += (_, _) => EditTasks(s => s.RemoveTask(task.Id));
            DockPanel.SetDock(remove, Dock.Right);
            TaskList.Children.Add(new DockPanel { Margin = new(0, 0, 0, 5), Children = { remove, toggle } });
        }
    }

    private void EditTasks(Action<DockSettings> edit)
    {
        edit(_settings);
        _store.Save(_settings);
        UpdateTasks();
    }

    private void OnTaskKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { TaskInput.Clear(); SetOpen(false); }
        if (e.Key != Key.Enter) return;
        EditTasks(s => s.AddTask(TaskInput.Text));
        TaskInput.Clear();
        TaskScroll.ScrollToTop();
    }

    private void OnTaskText(object sender, TextChangedEventArgs e) =>
        TaskHint.Visibility = TaskInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Notch biasanya tidak mengambil fokus; untuk mengetik, fokus harus diminta sendiri.</summary>
    private void OnTaskFocus(object sender, MouseButtonEventArgs e)
    {
        Native.SetForegroundWindow(_hwnd);
        TaskInput.Focus();
    }

    private void OnTaskWheel(object sender, MouseWheelEventArgs e)
    {
        if (TaskScroll.ScrollableHeight <= 0) return; // daftar pendek: scroll tetap mengganti halaman
        TaskScroll.ScrollToVerticalOffset(TaskScroll.VerticalOffset - Math.Sign(e.Delta) * 39);
        e.Handled = true;
    }

    // Kalender

    private void UpdateCalendar()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        MonthName.Text = _month.ToString("MMMM yyyy", Indonesia);
        Month.Children.Clear();
        foreach (string name in (string[])["Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min"])
            Month.Children.Add(new TextBlock { Text = name, FontSize = 10.5, Foreground = Brush(name == "Min" ? "Coral" : "Soft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        foreach (var (date, inMonth) in MonthGrid.Build(_month.Year, _month.Month))
        {
            bool now = date == today;
            Month.Children.Add(new Border
            {
                Width = 26, Height = 19, CornerRadius = new(9.5), Background = now ? Brush("Sky") : null,
                Child = new TextBlock
                {
                    Text = date.Day.ToString(), FontSize = 12, FontWeight = now ? FontWeights.Bold : FontWeights.Normal, Opacity = inMonth ? 1 : 0.35,
                    Foreground = now ? Brushes.Black : date.DayOfWeek == DayOfWeek.Sunday ? Brush("Coral") : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
        TodayName.Text = today.ToString("dddd", Indonesia);
        TodayNumber.Text = today.Day.ToString();
        int open = _settings.Tasks.Count(t => !t.Done);
        TodayNote.Text = $"{today.ToString("MMMM yyyy", Indonesia)}\n{(open == 0 ? "Tidak ada tugas tersisa" : $"{open} tugas belum selesai")}";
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
            var ink = current ? new SolidColorBrush(Color.FromRgb(0x06, 0x25, 0x1A)) : null;
            PrayerCards.Children.Add(new Border
            {
                Margin = new(4, 0, 4, 0), CornerRadius = new(14), Background = Brush(current ? "Mint" : "Card"), Opacity = !current && time <= now ? 0.65 : 1,
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = prayer.ToString(), FontSize = 12.5, Foreground = ink ?? Brush("Soft"), FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = Hour(time), FontSize = 19, Foreground = ink ?? Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            });
        }
    }

    /// <summary>Jam di kota itu, dengan format jam Windows.</summary>
    internal static string Hour(DateTimeOffset time) => time.DateTime.ToShortTimeString();

    private void OnChooseCity(object sender, RoutedEventArgs e) => RequestSettings(SettingsWindow.PrayerPage);

    // Kontrol

    private void UpdateVolume()
    {
        var volume = SystemStatus.Volume();
        var (level, muted) = volume ?? (0, true);
        VolumeMeter.Value = level / 100.0;
        VolumeMeter.Opacity = muted ? 0.4 : 1;
        VolumeText.Text = volume is null ? "-" : muted ? "Bisu" : $"{level}%";
        VolumeIcon.Data = Geometry.Parse(SpeakerShape + (muted ? "M10,5.5 L14,9.5 M14,5.5 L10,9.5" : level < 50 ? "M9.8,5 A3.4,3.4 0 0 1 9.8,10" : "M9.8,5 A3.4,3.4 0 0 1 9.8,10 M12,2.8 A6.4,6.4 0 0 1 12,12.2"));
        MuteButton.ToolTip = muted ? "Bunyikan" : "Bisukan";
        System.Windows.Automation.AutomationProperties.SetName(MuteButton, muted ? "Bunyikan" : "Bisukan");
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
