using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ConcertoDock.Core;

namespace ConcertoDock.Views;

/// <summary>Cincin kemajuan: baterai, fokus, dan tugas.</summary>
public sealed class Ring : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = Register<Ring, double>(nameof(Value), 0);
    public static readonly DependencyProperty LitProperty = Register<Ring, Brush>(nameof(Lit), Brushes.White);
    public static readonly DependencyProperty TrackProperty = Register<Ring, Brush>(nameof(Track), Dim);
    public static readonly DependencyProperty ThicknessProperty = Register<Ring, double>(nameof(Thickness), 3);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush Lit { get => (Brush)GetValue(LitProperty); set => SetValue(LitProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    /// <summary>Bagian yang belum terisi, untuk latar gelap.</summary>
    internal static Brush Dim => new SolidColorBrush(Color.FromArgb(0x2E, 255, 255, 255));

    internal static DependencyProperty Register<TOwner, T>(string name, T initial) =>
        DependencyProperty.Register(name, typeof(T), typeof(TOwner), new FrameworkPropertyMetadata(initial, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override void OnRender(DrawingContext draw)
    {
        double radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2, value = Math.Clamp(Value, 0, 1);
        if (radius <= 0) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        draw.DrawEllipse(null, new Pen(Track, Thickness), center, radius, radius);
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

/// <summary>Wadah berisi air bergelombang: lingkaran di notch, gelas kecil di dock.</summary>
public sealed class WaterFill : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = Ring.Register<WaterFill, double>(nameof(Value), 0);
    public static readonly DependencyProperty TrackProperty = Ring.Register<WaterFill, Brush>(nameof(Track), Ring.Dim);
    private static readonly DependencyProperty PhaseProperty = Ring.Register<WaterFill, double>("Phase", 0);

    private static readonly Brush Front = Shade(Color.FromRgb(0x3F, 0x8E, 0xEC), Color.FromRgb(0x1C, 0x5C, 0xCB)), Back = Shade(Color.FromArgb(0xB0, 0x5F, 0xAE, 0xF2), Color.FromArgb(0xB0, 0x2F, 0x7A, 0xDE));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    /// <summary>Lengkung sudut wadahnya. Kosong berarti lingkaran.</summary>
    public double? Corner { get; set; }

    /// <summary>Gelombangnya bergerak, hanya selama terlihat.</summary>
    public bool Flowing { get; set; }

    private AnimationClock? _flow;

    public WaterFill() => IsVisibleChanged += (_, _) =>
    {
        // Melepas animasi yang berulang terus tidak menghentikan jamnya, jadi jamnya dihentikan sendiri.
        // Tanpa ini gelombangnya tetap memakai CPU setelah notch ditutup.
        _flow?.Controller.Remove();
        _flow = null;
        if (IsVisible && Flowing && SystemParameters.ClientAreaAnimation)
        {
            var wave = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(3.2)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(wave, 30);
            _flow = wave.CreateClock();
        }
        ApplyAnimationClock(PhaseProperty, _flow);
    };

    private static LinearGradientBrush Shade(Color top, Color bottom)
    {
        var brush = new LinearGradientBrush(top, bottom, 90);
        brush.Freeze();
        return brush;
    }

    protected override void OnRender(DrawingContext draw)
    {
        double w = ActualWidth, h = ActualHeight, value = Math.Clamp(Value, 0, 1), phase = (double)GetValue(PhaseProperty);
        if (w <= 0 || h <= 0) return;
        double radius = Corner ?? Math.Min(w, h) / 2;
        var box = new RectangleGeometry(new(0, 0, w, h), radius, radius);
        draw.DrawGeometry(Track, null, box);
        if (value <= 0) return;
        draw.PushClip(box);
        // Tidak pernah penuh sampai bibir, supaya gelombangnya tetap terlihat.
        double top = h * (1 - value * 0.9), height = Math.Min(h * 0.045, h * value * 0.4);
        draw.DrawGeometry(Back, null, Wave(top - height * 0.4, -phase + 0.45));
        draw.DrawGeometry(Front, null, Wave(top + height * 0.6, phase));
        draw.Pop();

        StreamGeometry Wave(double level, double shift)
        {
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(new(0, h), true, true);
                for (int i = 0; i <= 24; i++) g.LineTo(new(w * i / 24, level + height * Math.Sin((i / 24.0 + shift) * 2 * Math.PI)), true, true);
                g.LineTo(new(w, h), true, false);
            }
            shape.Freeze();
            return shape;
        }
    }
}

internal static class Motion
{
    private static readonly DependencyProperty TargetProperty = DependencyProperty.RegisterAttached("Target", typeof(double), typeof(Motion), new PropertyMetadata(double.NaN));

    /// <summary>Bergerak halus ke nilai baru. Langsung di tempat kalau belum terlihat atau animasi Windows dimatikan.</summary>
    public static void MoveTo(this FrameworkElement part, DependencyProperty property, double value)
    {
        bool still = !part.IsVisible || !SystemParameters.ClientAreaAnimation;
        if (!still && (double)part.GetValue(TargetProperty) == value) return;
        part.SetValue(TargetProperty, value);
        part.BeginAnimation(property, still ? null : new DoubleAnimation(value, TimeSpan.FromMilliseconds(700)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        if (still) part.SetValue(property, value);
    }
}

/// <summary>Level meter bersegmen, ciri khas dock ini. Bisa digeser kalau Editable. Satu segmen berarti garis biasa.</summary>
public sealed class LevelMeter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = Ring.Register<LevelMeter, double>(nameof(Value), 0);
    public static readonly DependencyProperty SegmentsProperty = Ring.Register<LevelMeter, int>(nameof(Segments), 1);
    public static readonly DependencyProperty LitProperty = Ring.Register<LevelMeter, Brush>(nameof(Lit), Brushes.White);

    public static readonly DependencyProperty TrackProperty = Ring.Register<LevelMeter, Brush>(nameof(Track), Ring.Dim);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Segments { get => (int)GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }
    public Brush Lit { get => (Brush)GetValue(LitProperty); set => SetValue(LitProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public bool Editable { get; set; }

    /// <summary>Batas lengkung sudut tiap segmen.</summary>
    public double Corner { get; set; } = 5;

    public event Action<double>? Edited;

    protected override void OnRender(DrawingContext draw)
    {
        double w = ActualWidth, h = ActualHeight, value = Math.Clamp(Value, 0, 1);
        if (w <= 0 || h <= 0) return;
        draw.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, h)); // area klik
        double gap = Segments > 1 ? Math.Min(5, w / Segments * 0.28) : 0, cell = (w - gap * (Segments - 1)) / Segments;
        double radius = Math.Min(Corner, Math.Min(cell, h) * (Segments > 1 ? 0.35 : 0.5));
        for (int i = 0; i < Segments; i++)
        {
            var box = new Rect(i * (cell + gap), 0, cell, h);
            draw.DrawRoundedRectangle(Track, null, box, radius, radius);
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

/// <summary>Penggeser tegak seperti di Pusat Kontrol: isinya naik dari bawah, dan bisa diseret di mana saja.</summary>
public sealed class TallSlider : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = Ring.Register<TallSlider, double>(nameof(Value), 0);
    public static readonly DependencyProperty TrackProperty = Ring.Register<TallSlider, Brush>(nameof(Track), Ring.Dim);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    public event Action<double>? Edited;

    protected override void OnRender(DrawingContext draw)
    {
        double w = ActualWidth, h = ActualHeight, filled = h * Math.Clamp(Value, 0, 1);
        if (w <= 0 || h <= 0) return;
        draw.PushClip(new RectangleGeometry(new(0, 0, w, h), 24, 24));
        draw.DrawRectangle(Track, null, new(0, 0, w, h));
        draw.DrawRectangle(Brushes.White, null, new(0, h - filled, w, filled));
        draw.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        Edit(e);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Edit(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    private void Edit(MouseEventArgs e)
    {
        Value = Math.Clamp(1 - e.GetPosition(this).Y / ActualHeight, 0, 1);
        Edited?.Invoke(Value);
    }
}

/// <summary>Jam dari titik-titik, seperti papan skor.</summary>
public sealed class DotClock : FrameworkElement
{
    public static readonly DependencyProperty LitProperty = Ring.Register<DotClock, Brush>(nameof(Lit), Brushes.Black);
    public static readonly DependencyProperty TrackProperty = Ring.Register<DotClock, Brush>(nameof(Track), Brushes.LightGray);

    /// <summary>Empat angka, misalnya "1730".</summary>
    public static readonly DependencyProperty DigitsProperty = Ring.Register<DotClock, string>(nameof(Digits), "0000");

    private const double Pitch = 6, Dot = 2.25, Gap = 5, ColonWidth = 12;

    public Brush Lit { get => (Brush)GetValue(LitProperty); set => SetValue(LitProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public string Digits { get => (string)GetValue(DigitsProperty); set => SetValue(DigitsProperty, value); }

    private static double DigitWidth => DotFont.Columns * Pitch;

    protected override Size MeasureOverride(Size available) => new(4 * DigitWidth + 2 * Gap + 2 * Gap + ColonWidth, DotFont.Rows * Pitch);

    protected override void OnRender(DrawingContext draw)
    {
        double x = 0;
        for (int i = 0; i < 4; i++)
        {
            for (int row = 0; row < DotFont.Rows; row++)
                for (int col = 0; col < DotFont.Columns; col++)
                    draw.DrawEllipse(DotFont.Lit(Digits[i] - '0', col, row) ? Lit : Track, null, new(x + (col + 0.5) * Pitch, (row + 0.5) * Pitch), Dot, Dot);
            x += DigitWidth + Gap;
            if (i != 1) continue;
            draw.DrawEllipse(Lit, null, new(x + ColonWidth / 2, 2.5 * Pitch), Dot, Dot);
            draw.DrawEllipse(Lit, null, new(x + ColonWidth / 2, 4.5 * Pitch), Dot, Dot);
            x += ColonWidth + Gap;
        }
    }
}

/// <summary>Panel kaca dengan bayangan. Bayangannya ditumpuk dari bentuk tipis, jauh lebih ringan daripada efek blur.</summary>
public sealed class GlassPanel : FrameworkElement
{
    public static readonly DependencyProperty FillProperty = Ring.Register<GlassPanel, Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty LineProperty = Ring.Register<GlassPanel, Brush?>(nameof(Line), null);
    public static readonly DependencyProperty RadiusProperty = Ring.Register<GlassPanel, double>(nameof(Radius), 26);

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Line { get => (Brush?)GetValue(LineProperty); set => SetValue(LineProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    protected override void OnRender(DrawingContext draw)
    {
        var box = new Rect(0, 0, ActualWidth, ActualHeight);
        var body = new RectangleGeometry(box, Radius, Radius);
        // Bayangan hanya di luar panel, supaya kacanya tidak ikut menggelap.
        draw.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(Rect.Inflate(box, 20, 20)), body));
        for (int i = 1; i <= 7; i++)
            draw.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(7, 30, 36, 90)), null, Rect.Offset(Rect.Inflate(box, i * 1.2, i * 1.2), 0, 3), Radius + i, Radius + i);
        draw.Pop();
        draw.DrawGeometry(Fill, null, body);
        draw.DrawRoundedRectangle(null, new Pen(Line, 1), Rect.Inflate(box, -0.5, -0.5), Radius - 0.5, Radius - 0.5);
    }
}
