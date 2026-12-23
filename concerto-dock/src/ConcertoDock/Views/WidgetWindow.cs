using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ConcertoDock.Core;
using ConcertoDock.Interop;

namespace ConcertoDock.Views;

/// <summary>Satu widget di desktop. Tiap widget punya jendela sendiri yang kecil, supaya ikon di sekitarnya tetap bisa diklik.</summary>
internal sealed class WidgetWindow : Window
{
    /// <summary>Ruang untuk bayangan di sekeliling kartu, dalam satuan gambar aslinya.</summary>
    internal const double Shade = 24;

    private const double Corner = 37;

    private readonly WidgetHost _host;
    private Native.POINT _grab;
    private Point _at, _target, _from;
    private bool _pressed, _dragging, _gliding;

    internal WidgetWindow(WidgetHost host, WidgetSpot spot, WidgetFace face, double cell)
    {
        (_host, Spot, Face) = (host, spot, face);
        double scale = cell / WidgetGrid.Unit, width = LengthOf(spot.Span), height = LengthOf(spot.RowSpan);
        Title = "Widget " + WidgetHost.Names[spot.Kind];
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = ShowActivated = false;
        FontFamily = (FontFamily)FindResource("UiFont");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        Width = (width + 2 * Shade) * scale;
        Height = (height + 2 * Shade) * scale;
        (face.Width, face.Height, face.Margin) = (width, height, new(Shade));
        face.Clip = new RectangleGeometry(new(0, 0, width, height), Corner, Corner);
        Content = new Grid
        {
            LayoutTransform = new ScaleTransform(scale, scale),
            Children = { new WidgetCard { Fill = face.Card, Radius = Corner, Margin = new(Shade) }, face },
        };
        MouseLeftButtonDown += OnPress;
        MouseMove += OnMove;
        MouseLeftButtonUp += (_, _) => Finish(true);
        LostMouseCapture += (_, _) => Finish(false);
        MouseRightButtonUp += (_, _) => _host.OpenMenu(this);
        Closed += (_, _) => { Stop(); face.Leave(); };
    }

    internal WidgetSpot Spot { get; set; }
    internal WidgetFace Face { get; }
    internal nint Handle { get; private set; }

    /// <summary>Panjang sisi widget yang menempati sekian petak.</summary>
    internal static double LengthOf(int span) => span * WidgetGrid.Unit + (span - 1) * WidgetGrid.UnitGap;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Handle = new WindowInteropHelper(this).Handle;
        OverlayWindow.MakeOverlay(Handle);
    }

    /// <summary>Pindah ke letak itu dalam piksel layar, perlahan kalau sudah terlihat.</summary>
    internal void MoveTo(Point target, bool glide)
    {
        _target = target;
        if (_dragging) return;
        if (!glide || !SystemParameters.ClientAreaAnimation)
        {
            Stop();
            Jump(target);
        }
        else if (_at != target && !_gliding)
        {
            _gliding = true;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var left = _target - _at;
        if (left.Length < 1) Stop();
        Jump(left.Length < 1 ? _target : _at + left * 0.24);
    }

    private void Stop()
    {
        if (_gliding) CompositionTarget.Rendering -= OnFrame;
        _gliding = false;
    }

    private void Jump(Point to)
    {
        _at = to;
        Native.SetWindowPos(Handle, 0, (int)Math.Round(to.X), (int)Math.Round(to.Y), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }

    // ---- Seret dan klik ----

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        Native.GetCursorPos(out _grab);
        _pressed = CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_pressed) return;
        Native.GetCursorPos(out var now);
        var step = new Vector(now.X - _grab.X, now.Y - _grab.Y);
        if (!_dragging)
        {
            if (step.Length < 6) return; // tangan yang sedikit goyang tetap dianggap klik
            Stop();
            _from = _at;
            _dragging = true;
            _host.StartDrag(this);
        }
        Jump(_from + step);
        _host.Drag(this, _at);
    }

    /// <param name="dropped">False kalau seretnya batal, misalnya karena ada jendela lain yang mengambil kursor.</param>
    private void Finish(bool dropped)
    {
        if (!_pressed) return;
        bool dragged = _dragging;
        _pressed = _dragging = false;
        ReleaseMouseCapture();
        if (dragged) _host.EndDrag(this, dropped);
        else if (dropped) Face.Open();
    }
}

/// <summary>Kartu widget dengan bayangan lembut. Bayangannya ditumpuk dari bentuk tipis, lebih ringan daripada efek blur.</summary>
internal sealed class WidgetCard : FrameworkElement
{
    public required Brush Fill { get; init; }
    public double Radius { get; init; }

    protected override void OnRender(DrawingContext draw)
    {
        var box = new Rect(0, 0, ActualWidth, ActualHeight);
        for (int i = 12; i >= 1; i--)
            draw.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(5, 14, 18, 48)), null, Rect.Offset(Rect.Inflate(box, i * 1.3 - 1, i * 1.3 - 1), 0, 6), Radius + i, Radius + i);
        draw.DrawRoundedRectangle(Fill, null, box, Radius, Radius);
        draw.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(0x38, 255, 255, 255)), 1), Rect.Inflate(box, -0.5, -0.5), Radius - 0.5, Radius - 0.5);
    }
}
