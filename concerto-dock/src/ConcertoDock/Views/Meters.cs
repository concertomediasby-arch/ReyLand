using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ConcertoDock.Views;

/// <summary>Cincin kemajuan: baterai, fokus, dan tugas.</summary>
public sealed class Ring : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = Register<Ring, double>(nameof(Value), 0);
    public static readonly DependencyProperty LitProperty = Register<Ring, Brush>(nameof(Lit), Brushes.White);
    public static readonly DependencyProperty ThicknessProperty = Register<Ring, double>(nameof(Thickness), 3);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush Lit { get => (Brush)GetValue(LitProperty); set => SetValue(LitProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    internal static DependencyProperty Register<TOwner, T>(string name, T initial) =>
        DependencyProperty.Register(name, typeof(T), typeof(TOwner), new FrameworkPropertyMetadata(initial, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override void OnRender(DrawingContext draw)
    {
        double radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2, value = Math.Clamp(Value, 0, 1);
        if (radius <= 0) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        draw.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x2E, 255, 255, 255)), Thickness), center, radius, radius);
        if (value <= 0) return;
        var pen = new Pen(Lit, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (value > 0.995) { draw.DrawEllipse(null, pen, center, radius, radius); return; }
        double angle = value * 2 * Math.PI;
        var arc = new StreamGeometry();
        using (var g = arc.Open())
        {
            g.BeginFigure(new(center.X, center.Y - radius), false, false);
            g.ArcTo(new(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle)), new(radius, radius), 0, angle > Math.PI, SweepDirection.Clockwise, true, false);
        }
        draw.DrawGeometry(null, pen, arc);
    }
}

/// <summary>Level meter bersegmen, ciri khas dock ini. Bisa digeser kalau Editable. Satu segmen berarti garis biasa.</summary>
public sealed class LevelMeter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = Ring.Register<LevelMeter, double>(nameof(Value), 0);
    public static readonly DependencyProperty SegmentsProperty = Ring.Register<LevelMeter, int>(nameof(Segments), 1);
    public static readonly DependencyProperty LitProperty = Ring.Register<LevelMeter, Brush>(nameof(Lit), Brushes.White);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Segments { get => (int)GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }
    public Brush Lit { get => (Brush)GetValue(LitProperty); set => SetValue(LitProperty, value); }
    public bool Editable { get; set; }

    public event Action<double>? Edited;

    protected override void OnRender(DrawingContext draw)
    {
        var off = new SolidColorBrush(Color.FromArgb(0x2E, 255, 255, 255));
        double w = ActualWidth, h = ActualHeight, value = Math.Clamp(Value, 0, 1);
        if (w <= 0 || h <= 0) return;
        draw.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, h)); // area klik
        double gap = Segments > 1 ? Math.Min(5, w / Segments * 0.28) : 0, cell = (w - gap * (Segments - 1)) / Segments;
        double radius = Math.Min(5, Math.Min(cell, h) / 2);
        for (int i = 0; i < Segments; i++)
        {
            var box = new Rect(i * (cell + gap), 0, cell, h);
            draw.DrawRoundedRectangle(off, null, box, radius, radius);
            double part = Math.Clamp(value * Segments - i, 0, 1);
            if (part <= 0) continue;
            draw.PushClip(new RectangleGeometry(new(box.X, 0, cell * part, h)));
            draw.DrawRoundedRectangle(Lit, null, box, radius, radius);
            draw.Pop();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!Editable) return;
        CaptureMouse();
        Edit(e);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Edit(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    private void Edit(MouseEventArgs e)
    {
        Value = Math.Clamp(e.GetPosition(this).X / ActualWidth, 0, 1);
        Edited?.Invoke(Value);
    }
}
