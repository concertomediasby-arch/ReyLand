using System.Windows;
using System.Windows.Media;
using ConcertoDock.Core;

namespace ConcertoDock.Views;

/// <summary>Gambar cuaca berwarna, digambar sendiri di kotak 64x64.</summary>
internal static class WeatherArt
{
    private const string Cloud = "M18,48 A12.3,12.3 0 0 1 17,24 A15,15 0 0 1 45.5,21.5 A13.5,13.5 0 0 1 46,48 Z";
    private const string Drops = "M21,54 L18.5,60 M32,54 L29.5,60 M43,54 L40.5,60";

    private static readonly Dictionary<(Sky, bool), ImageSource> Drawn = [];

    public static ImageSource Of(Sky sky, bool day = true)
    {
        day |= sky is not (Sky.Cerah or Sky.CerahBerawan); // hanya langit cerah yang punya versi malam
        if (Drawn.TryGetValue((sky, day), out var known)) return known;
        var group = new DrawingGroup();
        using (var draw = group.Open())
        {
            draw.DrawRectangle(Brushes.Transparent, null, new(0, 0, 64, 64)); // supaya semua gambar berukuran sama
            switch (sky)
            {
                case Sky.Cerah when day: Sun(new(32, 32), 13, 22, 28); break;
                case Sky.Cerah: Fill("M36,8 A25,25 0 1 0 56,42 A21,21 0 0 1 36,8 Z", "#FFEBA8", "#FFC94D"); break;
                case Sky.CerahBerawan:
                    if (day) Sun(new(42, 21), 10, 16, 20.5);
                    else Fill("M42,3 A15,15 0 1 0 57,25 A13,13 0 0 1 42,3 Z", "#FFEBA8", "#FFC94D");
                    Fill(Cloud, "#FFFFFF", "#C9D3E3", 5);
                    break;
                case Sky.Berawan:
                    Fill(Cloud, "#AEB8C9", "#8791A3", -7, 0.8, 16);
                    Fill(Cloud, "#FFFFFF", "#C9D3E3", 5);
                    break;
                case Sky.Kabut:
                    Fill(Cloud, "#E6EBF3", "#B4BECE", -8);
                    Line("M10,47 H54 M16,55 H48", "#B4BECE", 4.5);
                    break;
                case Sky.Hujan:
                    Fill(Cloud, "#F1F4F9", "#A9B4C6", -4);
                    Line(Drops, "#46B4FF", 4.2, -3);
                    break;
                case Sky.HujanLebat:
                    Fill(Cloud, "#C3CCDA", "#7E899C", -6);
                    Line("M17,48 L12.5,59 M27,48 L22.5,59 M37,48 L32.5,59 M47,48 L42.5,59", "#46B4FF", 4.2);
                    break;
                case Sky.Petir:
                    Fill(Cloud, "#C3CCDA", "#7E899C", -6);
                    Line("M18,48 L14.5,56 M47,48 L43.5,56", "#46B4FF", 4.2);
                    Fill("M33,36 L23,51 H30.5 L27,63 L41,46 H33 L37.5,36 Z", "#FFE27A", "#FFB52B");
                    break;
                default:
                    Fill(Cloud, "#F1F4F9", "#A9B4C6", -4);
                    Line("M20,52 H20.01 M32,52 H32.01 M44,52 H44.01 M26,60 H26.01 M38,60 H38.01", "#FFFFFF", 5);
                    break;
            }

            void Sun(Point center, double radius, double from, double to)
            {
                for (int i = 0; i < 8; i++)
                {
                    var (sin, cos) = Math.SinCos(i * Math.PI / 4);
                    draw.DrawLine(Pen("#FFC22E", radius * 0.32), new(center.X + cos * from, center.Y + sin * from), new(center.X + cos * to, center.Y + sin * to));
                }
                draw.DrawEllipse(new LinearGradientBrush(Parse("#FFE36E"), Parse("#FFB21F"), 90), null, center, radius, radius);
            }

            void Fill(string path, string top, string bottom, double down = 0, double scale = 1, double right = 0)
            {
                draw.PushTransform(new MatrixTransform(scale, 0, 0, scale, right, down));
                draw.DrawGeometry(new LinearGradientBrush(Parse(top), Parse(bottom), 90), null, Geometry.Parse(path));
                draw.Pop();
            }

            void Line(string path, string color, double width, double down = 0)
            {
                draw.PushTransform(new TranslateTransform(0, down));
                draw.DrawGeometry(null, Pen(color, width), Geometry.Parse(path));
                draw.Pop();
            }
        }
        group.ClipGeometry = new RectangleGeometry(new(0, 0, 64, 64));
        var image = new DrawingImage(group);
        image.Freeze();
        return Drawn[(sky, day)] = image;
    }

    /// <summary>Latar kotak kecil di baris modul, mengikuti langitnya.</summary>
    public static Brush Backdrop(Sky sky, bool day)
    {
        var (top, bottom) = !day ? ("#3A4580", "#171C3D") : sky switch
        {
            Sky.Cerah or Sky.CerahBerawan => ("#62B8FF", "#2A79E4"),
            Sky.Hujan or Sky.HujanLebat or Sky.Petir => ("#5F6F8C", "#36425A"),
            _ => ("#8FA3BF", "#5F728F"),
        };
        var brush = new LinearGradientBrush(Parse(top), Parse(bottom), 90);
        brush.Freeze();
        return brush;
    }

    private static Pen Pen(string color, double width) => new(new SolidColorBrush(Parse(color)), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);
}

/// <summary>Garis suhu dari dingin ke panas: setengah lingkaran untuk hari ini, atau batang untuk tiap hari.</summary>
public sealed class HeatLine : FrameworkElement
{
    private static readonly GradientStop[] Stops = [new(Color.FromRgb(0x4D, 0xD6, 0xB0), 0), new(Color.FromRgb(0xF5, 0xD5, 0x47), 0.6), new(Color.FromRgb(0xFF, 0x9A, 0x2E), 1)];

    public static readonly DependencyProperty FromProperty = Ring.Register<HeatLine, double>(nameof(From), 0);
    public static readonly DependencyProperty ToProperty = Ring.Register<HeatLine, double>(nameof(To), 1);
    public static readonly DependencyProperty MarkProperty = Ring.Register<HeatLine, double>(nameof(Mark), double.NaN);

    public double From { get => (double)GetValue(FromProperty); set => SetValue(FromProperty, value); }
    public double To { get => (double)GetValue(ToProperty); set => SetValue(ToProperty, value); }

    /// <summary>Letak titik putih, yaitu suhu sekarang. NaN kalau tidak perlu.</summary>
    public double Mark { get => (double)GetValue(MarkProperty); set => SetValue(MarkProperty, value); }

    public bool Curved { get; set; }
    public double Thickness { get; set; } = 6;

    protected override void OnRender(DrawingContext draw)
    {
        double w = ActualWidth, h = ActualHeight, inset = Thickness / 2 + 3;
        if (w <= 2 * inset || h <= 0) return;
        var heat = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new(0, 0), EndPoint = new(w, 0), GradientStops = new(Stops) };
        draw.DrawGeometry(null, Pen(Ring.Dim), Shape(0, 1));
        double from = Math.Clamp(From, 0, 1), to = Math.Clamp(To, from, 1);
        draw.DrawGeometry(null, Pen(heat), Shape(from, to));
        if (double.IsNaN(Mark)) return;
        draw.DrawEllipse(Brushes.Black, null, At(Mark), Thickness / 2 + 3.5, Thickness / 2 + 3.5);
        draw.DrawEllipse(Brushes.White, null, At(Mark), Thickness / 2 + 1, Thickness / 2 + 1);

        Pen Pen(Brush brush) => new(brush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        // Lengkungnya 270 derajat, terbuka di bawah.
        Point At(double part)
        {
            part = Math.Clamp(part, 0, 1);
            if (!Curved) return new(inset + part * (w - 2 * inset), h / 2);
            var (sin, cos) = Math.SinCos((135 + 270 * part) * Math.PI / 180);
            double radius = Math.Min(w, h) / 2 - inset;
            return new(w / 2 + radius * cos, Math.Min(w, h) / 2 + radius * sin);
        }

        StreamGeometry Shape(double start, double end)
        {
            var shape = new StreamGeometry();
            using (var line = shape.Open())
            {
                line.BeginFigure(At(start), false, false);
                double radius = Math.Min(w, h) / 2 - inset;
                // Garis nol panjang tidak digambar WPF, jadi diberi sedikit jarak.
                var last = At(Math.Max(end, start + 0.001));
                if (Curved) line.ArcTo(last, new(radius, radius), 0, (end - start) * 270 > 180, SweepDirection.Clockwise, true, false);
                else line.LineTo(last, true, false);
            }
            shape.Freeze();
            return shape;
        }
    }
}
