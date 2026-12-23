using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;

namespace ConcertoDock.Views;

/// <summary>Perpindahan halaman: geseran bergaya macOS, dan pergantian otomatis selama notch terbuka.</summary>
public partial class NotchWindow
{
    /// <summary>Penanda paling panjang saat meluncur, dalam lebar satu ikon.</summary>
    private const double LongestGlow = 1.8;

    private readonly PageTurn _turn = new();
    private readonly DispatcherTimer _turnTimer = new();
    /// <summary>Halaman yang masih terlihat selama geseran, beserta tempatnya di deretan yang tidak berujung.</summary>
    private readonly Dictionary<int, int> _moving = [];
    private Spring _scroll = new(0), _glowLeft = new(0), _glowRight = new(TabWidth), _pop = new(1);
    private int _place;
    private bool _gliding, _glowForward;
    private TimeSpan _lastFrame;
    private Native.POINT _cursor;
    private ToolTip? _tip;

    private void StartTurning()
    {
        _moving[(int)_page] = _place;
        foreach (UIElement part in Pages.Children) part.Visibility = part == Pages.Children[(int)_page] ? Visibility.Visible : Visibility.Collapsed;
        _turnTimer.Tick += (_, _) => TurnPage();
        // Keterangan hanya hilang kalau kursornya bergerak, padahal halamannya bisa berganti saat kursor diam.
        EventManager.RegisterClassHandler(typeof(ToolTip), System.Windows.Controls.ToolTip.OpenedEvent, new RoutedEventHandler((sender, _) =>
        {
            var tip = (ToolTip)sender;
            if (tip.PlacementTarget is not Visual owner || !Pages.IsAncestorOf(owner)) return;
            if (Pages.Children[(int)_page].IsAncestorOf(owner)) _tip = tip;
            else tip.IsOpen = false;
        }));
        Panel.PreviewMouseDown += (_, _) => _turn.Restart(DateTime.Now);
        Panel.PreviewMouseWheel += (_, _) => _turn.Restart(DateTime.Now);
        Panel.PreviewKeyDown += (_, _) => _turn.Restart(DateTime.Now);
        Panel.PreviewMouseMove += (_, _) =>
        {
            // WPF juga mengirim peristiwa ini saat isi di bawah kursor berubah, padahal kursornya diam.
            if (!Native.GetCursorPos(out var at) || (at.X == _cursor.X && at.Y == _cursor.Y)) return;
            _cursor = at;
            _turn.Moved(DateTime.Now);
        };
    }

    /// <summary>Memulai atau menghentikan pergantian otomatis, saat notch dibuka atau pengaturannya diubah.</summary>
    private void ScheduleTurn()
    {
        _turnTimer.Stop();
        if (!_open || _settings.PageSeconds == 0) return;
        _turn.Restart(DateTime.Now);
        _turnTimer.Interval = TimeSpan.FromSeconds(_settings.PageSeconds);
        _turnTimer.Start();
    }

    private void TurnPage()
    {
        var now = DateTime.Now;
        if (IsBusy) _turn.Restart(now);
        else if (_turn.Left(now, _settings.PageSeconds) <= TimeSpan.Zero) Step(1);
        var left = _turn.Left(now, _settings.PageSeconds);
        _turnTimer.Interval = left > TimeSpan.FromMilliseconds(50) ? left : TimeSpan.FromMilliseconds(50);
    }

    /// <summary>Halamannya sedang dipakai, atau dibuka sebagai tanda (misalnya waktu salat) tanpa ada kursor di notch.</summary>
    private bool IsBusy => !Shell.IsMouseOver || Mouse.Captured is not null || Mouse.LeftButton == MouseButtonState.Pressed
        || Keyboard.FocusedElement is TextBox || _addingTask || _editingTasks || _dragging.IsEnabled;

    /// <summary>Menggeser ke halaman itu.</summary>
    /// <param name="forward">Halaman baru datang dari kanan.</param>
    private void Glide(Page page, Page from, bool forward, bool animate)
    {
        if (_tip is not null) _tip.IsOpen = false;
        _tip = null;
        _moving[(int)from] = _place;
        _place += forward ? 1 : -1;
        _moving[(int)page] = _place;
        _glowForward = (int)page > (int)from;
        Pages.Children[(int)page].Visibility = Visibility.Visible;

        if (!animate)
        {
            (_scroll, _pop) = (new(_place), new(1));
            (_glowLeft, _glowRight) = (new(TabWidth * (int)page), new(TabWidth * ((int)page + 1)));
            DrawGlide(done: true);
            return;
        }

        foreach (int moving in _moving.Keys)
        {
            // Gambarnya disimpan dulu, jadi yang digeser tiap langkah hanya gambar jadi, bukan teks yang digambar ulang.
            if (Pages.Children[moving].CacheMode is null)
                Pages.Children[moving].CacheMode = new BitmapCache(PanelScale.ScaleX * VisualTreeHelper.GetDpi(this).DpiScaleX);
        }
        _pop = new(0.72);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        TitleShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(forward ? 22 : -22, 0, TimeSpan.FromMilliseconds(340)) { EasingFunction = ease });
        PageTitle.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        DrawGlide(done: false);
        if (_gliding) return;
        _gliding = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnGlide;
    }

    /// <summary>Hanya berjalan selama ada yang bergerak.</summary>
    private void OnGlide(object? sender, EventArgs e)
    {
        var time = ((RenderingEventArgs)e).RenderingTime;
        if (time == _lastFrame) return;
        // Menyiapkan isi halaman kadang makan waktu; geserannya melambat sebentar, tidak meloncat.
        double seconds = _lastFrame == TimeSpan.Zero ? 1 / 60.0 : Math.Min((time - _lastFrame).TotalSeconds, 1 / 30.0);
        _lastFrame = time;

        double left = TabWidth * (int)_page, right = left + TabWidth;
        const double quick = 0.26, slow = 0.42; // sisi depan penanda sampai lebih dulu, jadi penandanya memanjang
        bool done = _scroll.Step(_place, seconds, 0.44, 0.92, 0.0005)
            & _glowLeft.Step(left, seconds, _glowForward ? slow : quick, 0.8, 0.05)
            & _glowRight.Step(right, seconds, _glowForward ? quick : slow, 0.8, 0.05)
            & _pop.Step(1, seconds, 0.36, 0.55, 0.002);
        DrawGlide(done);
        if (!done) return;
        _gliding = false;
        CompositionTarget.Rendering -= OnGlide;
    }

    private void DrawGlide(bool done)
    {
        foreach (var (index, place) in _moving.ToList())
        {
            var part = (FrameworkElement)Pages.Children[index];
            double offset = place - _scroll.Value;
            if (index != (int)_page && (done || Math.Abs(offset) >= 1))
            {
                part.Visibility = Visibility.Collapsed;
                part.CacheMode = null;
                if (done) _moving.Remove(index);
                continue;
            }
            part.Visibility = Visibility.Visible;
            part.IsHitTestVisible = index == (int)_page;
            if (part.RenderTransform is not TranslateTransform { IsFrozen: false }) part.RenderTransform = new TranslateTransform();
            ((TranslateTransform)part.RenderTransform).X = done ? 0 : offset * PanelWidth;
            if (done) part.CacheMode = null;
        }

        double left = _glowLeft.Value, right = _glowRight.Value, most = TabWidth * LongestGlow;
        if (right - left > most) (left, right) = _glowForward ? (right - most, right) : (left, left + most);
        double width = Math.Max(right - left, TabWidth * 0.8);
        TabShift.X = (left + right - width) / 2;
        TabGlow.Width = width;
        // Makin panjang makin pipih, seperti tetes yang ditarik.
        TabGlow.Margin = new(0, Math.Clamp((width / TabWidth - 1) * 3.5, 0, 3), 0, Math.Clamp((width / TabWidth - 1) * 3.5, 0, 3));
        for (int i = 0; i < Tabs.Children.Count; i++)
            if (((Path)((Button)Tabs.Children[i]).Content).RenderTransform is ScaleTransform { IsFrozen: false } size)
                size.ScaleX = size.ScaleY = i == (int)_page ? _pop.Value : 1;
    }

    /// <summary>Warna ikon berpindah pelan, tidak meloncat.</summary>
    private void PaintTabs(string color, bool animate)
    {
        for (int i = 0; i < Tabs.Children.Count; i++)
        {
            var icon = (Path)((Button)Tabs.Children[i]).Content;
            var goal = ((SolidColorBrush)Brush(i == (int)_page ? color : "Soft")).Color;
            if (icon.Fill is not SolidColorBrush { IsFrozen: false } paint) icon.Fill = paint = new(goal);
            paint.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(goal, animate ? TimeSpan.FromMilliseconds(260) : TimeSpan.Zero));
        }
    }
}
