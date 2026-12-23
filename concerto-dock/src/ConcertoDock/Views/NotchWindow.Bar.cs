using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;

namespace ConcertoDock.Views;

/// <summary>Bar ikon di bawah notch: sembunyi, lalu muncul saat kursor diarahkan ke tempatnya.</summary>
public partial class NotchWindow
{
    /// <summary>Tinggi panel tanpa bar, dan batas atas daerah yang memunculkan bar. Dalam titik kanvas.</summary>
    private const double ShortHeight = 243, BarZone = 216;

    // Letak kursor dibaca langsung, karena daerah bar sebagian di luar notch yang sedang pendek.
    private readonly DispatcherTimer _barTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private DockReveal _barReveal = NewBarReveal();

    private double OpenHeight => _barReveal.IsUp ? PanelHeight : ShortHeight;

    private static DockReveal NewBarReveal() => new(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(400), up: false);

    /// <summary>Dipanggil saat notch dibuka atau ditutup. Bar selalu mulai dari keadaan sembunyi.</summary>
    private void WatchBar()
    {
        _barTimer.Stop();
        if (!_open) return; // bar-nya ikut memudar bersama panel
        _barReveal = NewBarReveal();
        _barReveal.Step(DateTime.Now, _settings.HideNotchBar, near: false);
        MoveBar(animate: false);
        _barTimer.Start();
    }

    private void FollowBar()
    {
        bool up = _barReveal.IsUp;
        _barReveal.Step(DateTime.Now, _settings.HideNotchBar, CursorAtBar());
        if (up == _barReveal.IsUp) return;
        MoveBar(SystemParameters.ClientAreaAnimation);
        Morph();
    }

    private bool CursorAtBar() =>
        Native.GetCursorPos(out var at) && Panel.PointFromScreen(new(at.X, at.Y)) is var p && p.X >= 0 && p.X < PanelWidth && p.Y >= BarZone && p.Y < PanelHeight;

    private void MoveBar(bool animate)
    {
        bool up = _barReveal.IsUp;
        PageBar.IsHitTestVisible = up;
        var time = animate ? TimeSpan.FromMilliseconds(up ? 320 : 200) : TimeSpan.Zero;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        PageBar.BeginAnimation(OpacityProperty, new DoubleAnimation(up ? 1 : 0, time) { EasingFunction = ease });
        BarShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(up ? 0 : 14, time) { EasingFunction = ease });
    }
}
