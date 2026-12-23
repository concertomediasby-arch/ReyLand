using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ConcertoDock.Core;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Baris modul di atas dock: jam, musik, baterai, sistem, fokus, tugas, salat, cuaca, dan air minum.</summary>
public partial class ModuleBar : UserControl
{
    private static readonly SolidColorBrush Green = Frozen(0x3F, 0xD4, 0x63), Red = Frozen(0xF0, 0x5A, 0x4B);

    private readonly Dictionary<ModuleKind, Border> _cards;
    private DockSettings _settings = new();
    private MediaService _media = null!;
    private FocusTimer _focus = null!;
    private Func<PrayerSchedule?> _prayers = null!;
    private WeatherService _weather = null!;
    private int _ticks;

    public event Action? StartRequested, AddRequested, FocusToggled, DrinkRequested;
    internal event Action<NotchWindow.Page>? PageRequested;

    public ModuleBar()
    {
        InitializeComponent();
        _cards = new()
        {
            [ModuleKind.Jam] = Jam, [ModuleKind.Musik] = Musik, [ModuleKind.Baterai] = Baterai,
            [ModuleKind.Sistem] = Sistem, [ModuleKind.Fokus] = Fokus, [ModuleKind.Tugas] = Tugas,
            [ModuleKind.Salat] = Salat, [ModuleKind.Cuaca] = Cuaca, [ModuleKind.Air] = Air,
        };
    }

    internal void Attach(DockSettings settings, MediaService media, FocusTimer focus, Func<PrayerSchedule?> prayers, WeatherService weather)
    {
        (_settings, _media, _focus, _prayers, _weather) = (settings, media, focus, prayers, weather);
        _weather.Changed += () => { if (IsVisible) UpdateWeather(); };
        _media.Changed += () => { if (IsVisible) UpdateMusic(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) Update(); };
    }

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private bool Has(ModuleKind module) => _settings.Modules.Contains(module);

    /// <summary>Menata kartu sesuai pilihan, lalu mengisi semuanya.</summary>
    internal void Update()
    {
        Cards.Children.Clear();
        foreach (var module in _settings.Modules) Cards.Children.Add(_cards[module]);
        _ticks = 0;
        UpdateMusic();
        UpdateWeather();
        Tick();
    }

    /// <summary>Dipanggil tiap detik, hanya selama baris ini terlihat.</summary>
    internal void Tick()
    {
        var now = DateTime.Now;
        if (Has(ModuleKind.Jam))
        {
            bool full = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H');
            Clock.Digits = now.ToString(full ? "HHmm" : "hhmm", CultureInfo.InvariantCulture);
            AutomationProperties.SetName(Clock, now.ToShortTimeString());
        }
        if (Has(ModuleKind.Musik)) UpdateProgress(now);
        if (Has(ModuleKind.Baterai)) UpdateBattery();
        if (Has(ModuleKind.Sistem) && _ticks % 2 == 0) UpdateSystem();
        if (Has(ModuleKind.Fokus)) UpdateFocus(now);
        if (Has(ModuleKind.Tugas)) UpdateTasks();
        if (Has(ModuleKind.Salat)) UpdatePrayers(now);
        if (Has(ModuleKind.Air)) UpdateWater();
        _ticks++;
    }

    private void UpdateMusic()
    {
        var track = _media.Current;
        SongTitle.Text = track?.Title ?? "Tidak ada musik";
        SongArtist.Text = track?.Artist ?? "Putar lagu dulu";
        SongControls.IsEnabled = track is not null;
        PlayIcon.Data = (Geometry)FindResource(track?.Playing == true ? "PauseShape" : "PlayShape");
        if (track?.Art is { } image) Art.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        else Art.SetResourceReference(Border.BackgroundProperty, "Track");
        UpdateProgress(DateTime.Now);
    }

    private void UpdateProgress(DateTime now) =>
        SongProgress.Value = _media.Current is { } track && track.Length > TimeSpan.Zero ? track.PositionAt(now) / track.Length : 0;

    private void UpdateBattery()
    {
        var battery = SystemStatus.Battery();
        BatteryRing.Value = (battery?.Percent ?? 100) / 100.0;
        BatteryRing.Lit = battery is ( <= 20, false) ? Red : Green;
        BatteryText.Text = battery?.Percent.ToString() ?? "AC";
        BatteryBolt.Visibility = battery is (_, true) ? Visibility.Visible : Visibility.Collapsed;
        BatteryText.Margin = new(0, 0, 0, battery is (_, true) ? 6 : 0);
        Baterai.ToolTip = battery is var (percent, charging) ? $"Baterai {percent}%{(charging ? ", sedang diisi" : "")}" : "Memakai listrik, tanpa baterai";
    }

    private void UpdateSystem()
    {
        var (cpu, ram) = SystemStatus.Load();
        CpuValue.Text = $"{cpu}%";
        CpuLevel.Text = LoadLevel.OfCpu(cpu);
        CpuBar.Value = cpu / 100.0;
        RamValue.Text = $"{ram}%";
        RamLevel.Text = LoadLevel.OfRam(ram);
        RamBar.Value = ram / 100.0;
    }

    private void UpdateFocus(DateTime now)
    {
        FocusTime.Text = _focus.Remaining(now).ToString(@"mm\:ss");
        FocusPhase.Text = NotchWindow.PhaseNames[(int)_focus.Phase];
        FocusIcon.Data = (Geometry)FindResource(_focus.Running ? "PauseShape" : "PlayShape");
    }

    private void UpdateTasks()
    {
        int all = _settings.Tasks.Count, open = _settings.Tasks.Count(t => !t.Done);
        TaskRing.Lit = Green;
        TaskRing.Value = all == 0 ? 0 : (double)(all - open) / all;
        TaskTitle.Text = open == 0 ? "Tugas beres" : $"{open} tugas lagi";
        TaskNext.Text = _settings.Tasks.FirstOrDefault(t => !t.Done)?.Text ?? "Klik untuk menambah";
    }

    private void UpdatePrayers(DateTimeOffset now)
    {
        PrayerRing.Lit = Green;
        if (_prayers() is not { } schedule)
        {
            PrayerRing.Value = 0;
            PrayerTitle.Text = "Jadwal salat";
            PrayerLeft.Text = "Klik untuk pilih kota";
            return;
        }
        var focus = schedule.Focus(now);
        bool isTime = schedule.IsTime(now);
        PrayerRing.Value = isTime ? 1 : schedule.Progress(now);
        PrayerTitle.Text = $"{focus.Prayer} {NotchWindow.Hour(focus.Time)}";
        PrayerLeft.Text = isTime ? "Waktunya salat" : PrayerSchedule.Left(focus.Time - now);
        Salat.ToolTip = $"{schedule.City.Name}, {schedule.City.ZoneName}";
    }

    private void UpdateWeather()
    {
        var report = _weather.Report;
        WeatherIcon.Source = WeatherArt.Of(report?.Sky ?? Sky.CerahBerawan, report?.IsDay ?? true);
        WeatherBox.Background = WeatherArt.Backdrop(report?.Sky ?? Sky.Berawan, report?.IsDay ?? true);
        WeatherTitle.Text = report is null ? "Cuaca" : $"{report.Now}° {report.Text}";
        WeatherPlace.Text = _settings.City is not { } city ? "Klik untuk pilih kota"
            : !_settings.Weather ? "Dimatikan"
            : report is not null ? city.Name : _weather.Problem is not null ? "Belum bisa diambil" : "Mengambil data…";
        Cuaca.ToolTip = report is null ? null : $"{_settings.City?.Name}, terasa {report.FeelsLike}°";
    }

    internal void UpdateWater()
    {
        var now = DateTime.Now;
        var plan = _settings.Water;
        WaterGlass.MoveTo(WaterFill.ValueProperty, Math.Min(1, (double)plan.Today(now) / plan.Goal));
        WaterTitle.Text = $"{WaterPlan.Liters(plan.Today(now))[..^2]} / {WaterPlan.Liters(plan.Goal)}";
        WaterNote.Text = plan.Reached(now) ? "Target tercapai" : $"{plan.Percent(now)}% hari ini";
        WaterAdd.ToolTip = $"Catat minum {plan.Glass} ml";
        AutomationProperties.SetName(WaterAdd, (string)WaterAdd.ToolTip);
    }

    private void OnStart(object sender, RoutedEventArgs e) => StartRequested?.Invoke();
    private void OnAdd(object sender, RoutedEventArgs e) => AddRequested?.Invoke();
    private void OnClock(object sender, RoutedEventArgs e) => PageRequested?.Invoke(NotchWindow.Page.Kalender);
    private void OnTasks(object sender, RoutedEventArgs e) => PageRequested?.Invoke(NotchWindow.Page.Tugas);
    private void OnPrayers(object sender, RoutedEventArgs e) => PageRequested?.Invoke(NotchWindow.Page.Salat);
    private void OnWeather(object sender, RoutedEventArgs e) => PageRequested?.Invoke(NotchWindow.Page.Cuaca);
    private void OnWater(object sender, RoutedEventArgs e) => PageRequested?.Invoke(NotchWindow.Page.Air);
    private void OnDrink(object sender, RoutedEventArgs e) => DrinkRequested?.Invoke();
    private void OnBattery(object sender, RoutedEventArgs e) => SystemStatus.Open("ms-settings:batterysaver");
    private void OnSystem(object sender, RoutedEventArgs e) => SystemStatus.OpenTaskManager();
    private void OnPrevious(object sender, RoutedEventArgs e) => _media.Previous();
    private void OnPlayPause(object sender, RoutedEventArgs e) => _media.PlayPause();
    private void OnNext(object sender, RoutedEventArgs e) => _media.Next();

    private void OnFocus(object sender, RoutedEventArgs e)
    {
        _focus.Toggle(DateTime.Now);
        UpdateFocus(DateTime.Now);
        FocusToggled?.Invoke();
    }
}
