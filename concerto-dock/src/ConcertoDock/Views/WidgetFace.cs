using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ConcertoDock.Core;
using ConcertoDock.Services;
using Path = System.Windows.Shapes.Path;

namespace ConcertoDock.Views;

/// <summary>Sumber data yang sama dengan notch dan baris modul.</summary>
internal sealed record WidgetSources(DockWindow Dock, NotchWindow Notch, DockSettings Settings, MediaService Media);

/// <summary>Isi satu widget. Ukurannya dalam satuan gambar asli (satu petak 176), lalu diperbesar oleh jendelanya.</summary>
internal abstract class WidgetFace : Grid
{
    protected static readonly CultureInfo Indonesia = CultureInfo.GetCultureInfo("id-ID");
    protected static readonly Brush White = Brushes.White, Ink = Hex("#16181D"), Gray = Hex("#6E727F"), Pale = Hex("#A3A5AE"),
        Red = Hex("#FF453A"), Orange = Hex("#FF9F0A"), Green = Hex("#30D158"), Emerald = Hex("#0E8F68");

    /// <summary>Kartu gelap yang dipakai beberapa widget.</summary>
    protected static readonly Brush Dark = Blend("#43454F", "#25262F"), Light = Blend("#F0F1F8", "#E1E2EE");

    private string? _drawn;

    protected WidgetFace(WidgetSources sources, Brush card)
    {
        (Sources, Card) = (sources, card);
        Background = Brushes.Transparent; // seluruh kartunya bisa diklik dan diseret
        Children.Add(Body);
    }

    protected WidgetSources Sources { get; }
    protected DockSettings Settings => Sources.Settings;

    /// <summary>Tempat menaruh bagian-bagiannya menurut letak persisnya.</summary>
    protected Canvas Body { get; } = new();

    public Brush Card { get; }

    /// <summary>Dipanggil tiap detik selama widgetnya terlihat, dan begitu datanya berubah.</summary>
    public abstract void Update(DateTime now);

    /// <summary>Yang terjadi saat widgetnya diklik.</summary>
    public abstract void Open();

    /// <summary>Dipanggil sebelum widgetnya hilang, misalnya untuk menyimpan yang belum tersimpan.</summary>
    public virtual void Leave() { }

    public static WidgetFace Create(WidgetSpot spot, WidgetSources sources)
    {
        bool wide = spot.Span == 2;
        return spot.Kind switch
        {
            WidgetKind.Jam => new ClockFace(sources),
            WidgetKind.Tanggal => new DateFace(sources),
            WidgetKind.Kalender => new CalendarFace(sources, wide),
            WidgetKind.Cuaca => new WeatherFace(sources, wide),
            WidgetKind.Salat => new PrayerFace(sources, wide),
            WidgetKind.Musik => new MusicFace(sources, wide),
            WidgetKind.Tugas => new TaskFace(sources, wide),
            WidgetKind.Fokus => new FocusFace(sources),
            WidgetKind.Air => new WaterFace(sources, wide),
            WidgetKind.Baterai => new BatteryFace(sources),
            WidgetKind.Foto => new PhotoFace(sources, wide),
            WidgetKind.Catatan => new NoteFace(sources, spot),
            _ => new SystemFace(sources),
        };
    }

    // ---- Alat gambar ----

    protected static SolidColorBrush Hex(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    protected static LinearGradientBrush Blend(string top, string bottom)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
        brush.Freeze();
        return brush;
    }

    protected static T At<T>(T part, double left, double top) where T : UIElement
    {
        Canvas.SetLeft(part, left);
        Canvas.SetTop(part, top);
        return part;
    }

    /// <summary>Menaruh bagian di dalam kotak selebar itu, misalnya supaya tulisannya bisa di tengah atau terpotong rapi.</summary>
    protected T Put<T>(T part, double left, double top, double width = double.NaN, double height = double.NaN) where T : FrameworkElement
    {
        if (!double.IsNaN(width)) part.Width = width;
        if (!double.IsNaN(height)) part.Height = height;
        Body.Children.Add(At(part, left, top));
        return part;
    }

    protected static TextBlock Words(double size, Brush ink, FontWeight? weight = null, TextAlignment align = TextAlignment.Left, string text = "") => new()
    {
        Text = text, FontSize = size, Foreground = ink, FontWeight = weight ?? FontWeights.Normal, TextAlignment = align, TextTrimming = TextTrimming.CharacterEllipsis,
    };

    /// <summary>Tulisan besar yang mengecil sendiri kalau tidak muat, misalnya jam 12-an dengan AM/PM.</summary>
    protected static Viewbox Fit(TextBlock words, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        words.TextTrimming = TextTrimming.None;
        return new() { Child = words, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center };
    }

    protected static Path Shape(Geometry data, Brush fill, double width, double height) => new()
    {
        Data = data, Fill = fill, Width = width, Height = height, Stretch = Stretch.Uniform, IsHitTestVisible = false,
    };

    protected static Path Line(string data, Brush ink, double thickness) => new()
    {
        Data = Geometry.Parse(data), Stroke = ink, StrokeThickness = thickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
    };

    protected static Button Press(string name, object content, double radius, Brush back, Action run)
    {
        var button = new Button { Style = (Style)Application.Current.FindResource("WidgetButton"), Content = content, Background = back, Tag = new CornerRadius(radius) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => run();
        return button;
    }

    /// <summary>True kalau isinya berbeda dari yang terakhir digambar, supaya daftar tidak disusun ulang tiap detik.</summary>
    protected bool IsNew(string content)
    {
        if (_drawn == content) return false;
        _drawn = content;
        return true;
    }

    protected static string Upper(string text) => char.ToUpper(text[0], Indonesia) + text[1..];
}
