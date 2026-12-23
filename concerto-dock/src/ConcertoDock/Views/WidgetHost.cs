using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using ConcertoDock.Core;
using ConcertoDock.Interop;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Menampilkan, menata, dan memperbarui semua widget di layar utama.</summary>
internal sealed class WidgetHost : IDisposable
{
    /// <summary>Jarak dari notch, dari dock, dan dari sisi layar.</summary>
    private const double Top = 44, Bottom = 12, Side = 18;

    /// <param name="Box">Area widget dalam piksel.</param>
    /// <param name="Cell">Lebar satu petak sebelum dikali skala layar.</param>
    private readonly record struct Area(PixelRect Box, double Scale, double Cell)
    {
        public double Step => Cell * (1 + WidgetGrid.UnitGap / WidgetGrid.Unit) * Scale;
        public double Shade => WidgetWindow.Shade * Cell / WidgetGrid.Unit * Scale;
    }

    private readonly DockWindow _dock;
    private readonly WidgetSources _sources;
    private readonly Dictionary<WidgetKind, WidgetWindow> _windows = [];
    private readonly DesktopLayer _layer = new();
    private Area _area;
    private Window? _slot;
    private bool _covered;

    internal WidgetHost(DockWindow dock, WidgetSources sources)
    {
        (_dock, _sources) = (dock, sources);
        Photos = new(sources.Settings, dock.Dispatcher);
        Photos.Changed += () => Update(WidgetKind.Foto);
        sources.Media.Changed += () => Update(WidgetKind.Musik);
        sources.Notch.Weather.Changed += () => Update(WidgetKind.Cuaca);
        sources.Notch.WaterChanged += () => Update(WidgetKind.Air);
        sources.Notch.TasksChanged += () => { Update(WidgetKind.Tugas); Update(WidgetKind.Kalender); };
    }

    internal static readonly Dictionary<WidgetKind, string> Names = new()
    {
        [WidgetKind.Jam] = "Jam", [WidgetKind.Tanggal] = "Tanggal", [WidgetKind.Kalender] = "Kalender", [WidgetKind.Cuaca] = "Cuaca",
        [WidgetKind.Salat] = "Jadwal salat", [WidgetKind.Musik] = "Musik", [WidgetKind.Tugas] = "Tugas", [WidgetKind.Fokus] = "Fokus",
        [WidgetKind.Air] = "Air minum", [WidgetKind.Baterai] = "Baterai", [WidgetKind.Sistem] = "CPU dan RAM", [WidgetKind.Foto] = "Foto",
        [WidgetKind.Catatan] = "Catatan",
    };

    private DockSettings Settings => _sources.Settings;

    internal PhotoService Photos { get; }

    /// <summary>Petak yang muat di layar sekarang.</summary>
    internal WidgetGrid Grid { get; private set; } = new(1, 1);

    /// <summary>Widget yang dipilih tapi tidak kebagian tempat di layar ini.</summary>
    internal IReadOnlyList<WidgetKind> Missing => Settings.ShowWidgets ? [.. Settings.Widgets.Select(w => w.Kind).Where(k => !_windows.ContainsKey(k))] : [];

    /// <summary>Menyamakan widget di desktop dengan pengaturan dan ukuran layar.</summary>
    internal void Apply()
    {
        var area = Measure();
        bool resized = area.Cell != _area.Cell;
        _area = area;
        Grid = WidgetGrid.For(area.Box.Width / area.Scale, area.Box.Height / area.Scale, area.Cell);
        var spots = Settings.ShowWidgets ? Grid.Arrange(Settings.Widgets) : [];
        foreach (var (kind, window) in _windows.ToList())
            if (resized || !spots.TryGetValue(kind, out var spot) || spot.Size != window.Spot.Size) Close(kind, window);
        foreach (var (kind, spot) in spots)
        {
            if (_windows.TryGetValue(kind, out var window))
            {
                window.Spot = spot;
                window.MoveTo(PlaceOf(spot), glide: true);
            }
            else Open(spot);
        }
        Photos.Follow();
    }

    /// <summary>Dipanggil tiap detik dan saat jendela lain berubah. Widget yang tertutup jendela lain tidak digambar ulang.</summary>
    internal void Tick(WindowWatcher watcher)
    {
        if (_windows.Count == 0) return;
        if (Measure() != _area) Apply();
        _layer.Sync();
        _covered = watcher.ForegroundCovers(_area.Box) || watcher.ForegroundIsFullscreen();
        if (_covered) return;
        var now = DateTime.Now;
        foreach (var window in _windows.Values) window.Face.Update(now);
    }

    /// <summary>Jendela aktif berganti, jadi desktop mungkin baru diangkat, diturunkan, atau terlihat lagi.</summary>
    internal void OnSwitched(WindowWatcher watcher)
    {
        _layer.Watch();
        Tick(watcher);
    }

    private void Update(WidgetKind kind)
    {
        if (!_covered && _windows.TryGetValue(kind, out var window)) window.Face.Update(DateTime.Now);
    }

    private Area Measure()
    {
        double scale = VisualTreeHelper.GetDpi(_dock).DpiScaleX;
        var (screen, work) = Native.PrimaryMonitor();
        int bottom = DockLayout.Anchor(screen, work, scale, Settings.ReplaceTaskbar).Bottom - Pixels(DockLayout.BigHeight(Settings.ShowModules) + Bottom);
        return new(new(screen.Left + Pixels(Side), Math.Max(screen.Top, work.Top) + Pixels(Top), screen.Right - Pixels(Side), bottom), scale, WidgetGrid.CellOf(Settings.WidgetScale));

        int Pixels(double units) => (int)Math.Round(units * scale);
    }

    /// <summary>Letak jendela widget, yaitu kartunya ditambah ruang bayangan.</summary>
    private Point PlaceOf(WidgetSpot spot) => new(
        _area.Box.Right - (spot.Column + spot.Span - 1) * _area.Step - _area.Cell * _area.Scale - _area.Shade,
        _area.Box.Top + spot.Row * _area.Step - _area.Shade);

    private void Open(WidgetSpot spot)
    {
        if (spot.Kind == WidgetKind.Foto)
        {
            double pixels = _area.Cell / WidgetGrid.Unit * _area.Scale;
            Photos.Show((int)Math.Round(WidgetWindow.LengthOf(spot.Span) * pixels), (int)Math.Round(WidgetGrid.Unit * pixels));
        }
        var face = WidgetFace.Create(spot, _sources);
        var window = new WidgetWindow(this, spot, face, _area.Cell);
        var place = PlaceOf(spot);
        (window.Left, window.Top) = (place.X / _area.Scale, place.Y / _area.Scale);
        face.Update(DateTime.Now);
        // Diturunkan ke desktop sebelum terlihat, supaya tidak sempat muncul di atas jendela yang sedang dipakai.
        _layer.Add(new WindowInteropHelper(window).EnsureHandle());
        window.Show();
        window.MoveTo(place, glide: false);
        _windows[spot.Kind] = window;
    }

    private void Close(WidgetKind kind, WidgetWindow window)
    {
        _windows.Remove(kind);
        if (kind == WidgetKind.Foto) Photos.Hide();
        _layer.Remove(window.Handle);
        window.Close();
    }

    internal void OpenMenu(WidgetWindow window) => _dock.OpenWidgetMenu(window.Spot, window);

    // ---- Seret ----

    internal void StartDrag(WidgetWindow window) => _layer.Hold(window.Handle);

    /// <summary>Menandai petak tempat widget akan jatuh kalau dilepas sekarang.</summary>
    internal void Drag(WidgetWindow window, Point at)
    {
        if (Grid.With(Settings.Widgets, SpotAt(window.Spot, at)) is not { } after)
        {
            HideSlot();
            return;
        }
        var spot = after.First(w => w.Kind == window.Spot.Kind);
        double scale = _area.Cell / WidgetGrid.Unit, width = WidgetWindow.LengthOf(spot.Span) * scale, height = WidgetWindow.LengthOf(spot.RowSpan) * scale;
        if (_slot is null)
        {
            _slot = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, ShowActivated = false, Topmost = true,
                ResizeMode = ResizeMode.NoResize, IsHitTestVisible = false, Title = "Tempat widget", Width = width, Height = height, Left = -9999,
                Content = new Border
                {
                    CornerRadius = new(37 * scale), BorderThickness = new(2), BorderBrush = new SolidColorBrush(Color.FromArgb(0xC0, 255, 255, 255)),
                    Background = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
                },
            };
            _slot.Show();
            OverlayWindow.MakeOverlay(new WindowInteropHelper(_slot).Handle);
        }
        // Tepat di bawah widget yang diseret, tapi di atas widget lain yang akan digeser.
        var place = PlaceOf(spot);
        Native.SetWindowPos(new WindowInteropHelper(_slot).Handle, window.Handle, (int)Math.Round(place.X + _area.Shade), (int)Math.Round(place.Y + _area.Shade), 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOOWNERZORDER | Native.SWP_NOACTIVATE);
    }

    internal void EndDrag(WidgetWindow window, bool dropped)
    {
        HideSlot();
        _layer.Release();
        Native.GetWindowRect(window.Handle, out var rect);
        if (dropped && Grid.With(Settings.Widgets, SpotAt(window.Spot, new(rect.Left, rect.Top))) is { } after) _dock.Change(s => s.Widgets = after);
        else window.MoveTo(PlaceOf(window.Spot), glide: true);
    }

    private WidgetSpot SpotAt(WidgetSpot spot, Point at) => spot with
    {
        Column = Math.Clamp((int)Math.Round((PlaceOf(spot with { Column = 0 }).X - at.X) / _area.Step), 0, Math.Max(0, Grid.Columns - spot.Span)),
        Row = Math.Clamp((int)Math.Round((at.Y - PlaceOf(spot with { Row = 0 }).Y) / _area.Step), 0, Math.Max(0, Grid.Rows - spot.RowSpan)),
    };

    private void HideSlot()
    {
        if (_slot is null) return;
        _slot.Close();
        _slot = null;
    }

    public void Dispose()
    {
        foreach (var (kind, window) in _windows.ToList()) Close(kind, window);
        _layer.Dispose();
    }
}
