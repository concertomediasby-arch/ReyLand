using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ConcertoDock.Core;

namespace ConcertoDock.Views;

/// <summary>
/// Ikon dock berbentuk kotak membulat. Ikon bawaan digambar sendiri di kanvas 100x100; ikon
/// aplikasi lain diletakkan di atas alas putih, atau dipotong membulat kalau sudah kotak penuh.
/// </summary>
internal static class Tiles
{
    private const int Pixels = 128;

    /// <summary>Tempat kotaknya di kanvas; sisanya untuk bayangan.</summary>
    private static readonly Rect Tile = new(3, 2, 94, 94);

    /// <summary>Sudutnya melengkung halus seperti ikon macOS, bukan potongan lingkaran biasa.</summary>
    private static readonly Geometry Squircle = Smooth(Tile);

    private sealed record Layer(string Path, string? Fill = null, string? Fill2 = null, string? Stroke = null, double Width = 0);
    private sealed record Art(string Top, string Bottom, params Layer[] Layers);

    private static readonly Dictionary<TileArt, Art> Arts = new()
    {
        [TileArt.Folder] = new("#FFFFFF", "#E3E8F4",
            new("M21,34 Q21,28 27,28 H41 L47,34 H73 Q79,34 79,40 V52 H21 Z", "#1763C6"),
            new("M21,42 H79 V67 Q79,73 73,73 H27 Q21,73 21,67 Z", "#45AEFF", "#146FE6")),
        [TileArt.Mail] = new("#4DB5FF", "#1767EE",
            new("M27,29 H73 Q80,29 80,36 V64 Q80,71 73,71 H27 Q20,71 20,64 V36 Q20,29 27,29 Z", "#FFFFFF", "#E8F1FF"),
            new("M25,35 L46,53 Q50,56 54,53 L75,35", Stroke: "#3E8FF2", Width: 4.5)),
        [TileArt.Photos] = new("#8AD9C8", "#2E86B5",
            new("M28,27 H72 Q78,27 78,33 V67 Q78,73 72,73 H28 Q22,73 22,67 V33 Q22,27 28,27 Z", "#FFFFFF"),
            new("M34,39 A6,6 0 1 1 46,39 A6,6 0 1 1 34,39", "#FFC43D"),
            new("M27,68 L43,49 L53,60 L62,51 L73,68 Z", "#3BB39A", "#26847F")),
        [TileArt.Music] = new("#FF7B62", "#D92C7F",
            new("M42,64 V34 L68,28 V58", Stroke: "#FFFFFF", Width: 5.5),
            new("M42,34 L68,28 V38 L42,44 Z", "#FFFFFF"),
            new("M26,65 A8.5,7 0 1 1 43,65 A8.5,7 0 1 1 26,65 M52,59 A8.5,7 0 1 1 69,59 A8.5,7 0 1 1 52,59", "#FFFFFF")),
        [TileArt.Weather] = new("#62BEFF", "#2A79E4",
            new("M50,38 A14,14 0 1 1 78,38 A14,14 0 1 1 50,38", "#FFD24A", "#FFB52B"),
            new("F1 M22,59 A13,13 0 1 1 48,59 A13,13 0 1 1 22,59 M35,51 A16,16 0 1 1 67,51 A16,16 0 1 1 35,51 M56,60 A11.5,11.5 0 1 1 79,60 A11.5,11.5 0 1 1 56,60 M35,55 H68 V71.5 H35 Z", "#FFFFFF", "#EAF3FF")),
        [TileArt.Maps] = new("#E6F1DD", "#CFE4EE",
            new("M-5,78 L105,30", Stroke: "#FFD25E", Width: 11),
            new("M28,-5 L66,105", Stroke: "#FFFFFF", Width: 9),
            new("M50,78 C46,70 31,57 31,42 A19,19 0 0 1 69,42 C69,57 54,70 50,78 Z", "#FF5B4E", "#DE352E"),
            new("M43,42 A7,7 0 1 1 57,42 A7,7 0 1 1 43,42", "#FFFFFF")),
        [TileArt.Todo] = new("#FFFFFF", "#E8ECF6",
            new("M24,32 A6.5,6.5 0 1 1 37,32 A6.5,6.5 0 1 1 24,32", "#2F7FEA"),
            new("M24,50 A6.5,6.5 0 1 1 37,50 A6.5,6.5 0 1 1 24,50", "#F08A2C"),
            new("M24,68 A6.5,6.5 0 1 1 37,68 A6.5,6.5 0 1 1 24,68", "#2BAA6A"),
            new("M27.8,32 L30,34.3 L33.6,29.8 M27.8,50 L30,52.3 L33.6,47.8", Stroke: "#FFFFFF", Width: 2),
            new("M46,32 H76 M46,50 H76 M46,68 H66", Stroke: "#A7B0C6", Width: 5)),
        [TileArt.Notes] = new("#FFDA66", "#F3A21F",
            new("M31,24 H69 Q74,24 74,29 V71 Q74,76 69,76 H31 Q26,76 26,71 V29 Q26,24 31,24 Z", "#FFFFFF", "#FFF8E8"),
            new("M36,38 H64 M36,50 H64 M36,62 H50", Stroke: "#EDA52B", Width: 4.5),
            new("M61,71 L77,55", Stroke: "#E5533D", Width: 8)),
        [TileArt.Calculator] = new("#50545F", "#24262D",
            new("M28,20 H72 Q76,20 76,24 V33 Q76,37 72,37 H28 Q24,37 24,33 V24 Q24,20 28,20 Z", "#F5F7FC"),
            new("M31,49.5 H31.01 M50,49.5 H50.01 M31,62 H31.01 M50,62 H50.01 M31,74.5 H31.01 M50,74.5 H50.01", Stroke: "#B2B8C6", Width: 9.5),
            new("M69,49.5 H69.01 M69,62 H69.01 M69,74.5 H69.01", Stroke: "#FFA033", Width: 9.5)),
        [TileArt.Settings] = new("#AAB2C2", "#687082",
            new("M50,21 V79 M21,50 H79 M29.5,29.5 L70.5,70.5 M70.5,29.5 L29.5,70.5", Stroke: "#FFFFFF", Width: 10),
            new("M30,50 A20,20 0 1 1 70,50 A20,20 0 1 1 30,50", "#FFFFFF"),
            new("M38,50 A12,12 0 1 1 62,50 A12,12 0 1 1 38,50", "#7C8598"),
            new("M43.5,50 A6.5,6.5 0 1 1 56.5,50 A6.5,6.5 0 1 1 43.5,50", "#4F93F5")),
        [TileArt.Toggles] = new("#9099AB", "#5B6375",
            new("M31,37 H69", Stroke: "#35CF7C", Width: 19),
            new("M69,37 H69.01", Stroke: "#FFFFFF", Width: 14),
            new("M31,63 H69", Stroke: "#3A4050", Width: 19),
            new("M31,63 H31.01", Stroke: "#FFFFFF", Width: 14)),
        [TileArt.Downloads] = new("#FFFFFF", "#E3E8F4",
            new("M21,34 Q21,28 27,28 H41 L47,34 H73 Q79,34 79,40 V52 H21 Z", "#1E7F9E"),
            new("M21,42 H79 V67 Q79,73 73,73 H27 Q21,73 21,67 Z", "#62CBE4", "#2C98BA"),
            new("M50,48 V65 M42,58 L50,66 L58,58", Stroke: "#FFFFFF", Width: 5)),
        [TileArt.Trash] = new("#616984", "#2C3043",
            new("M29,34 L34.5,74 Q35.5,80 42,80 H58 Q64.5,80 65.5,74 L71,34 Z", "#B4BCCD", "#7C849A"),
            new("M42,46 L44,69 M58,46 L56,69", Stroke: "#6A7288", Width: 3),
            new("M27,33 A23,6.5 0 1 1 73,33 A23,6.5 0 1 1 27,33", "#E4E8F2")),
        [TileArt.Peek] = new("#9099AB", "#5B6375",
            new("M31,52 L50,33 L69,52", Stroke: "#FFFFFF", Width: 7),
            new("M29,70 H71", Stroke: "#FFFFFF", Width: 7)),
        [TileArt.Launcher] = new("#FFFFFF", "#E3E8F4",
            new Layer(string.Concat(from y in (int[])[30, 50, 70] from x in (int[])[30, 50, 70] select $"M{x},{y} H{x}.01 "), Stroke: "#17203A", Width: 12)),
    };

    private static readonly Dictionary<TileArt, ImageSource> Drawn = [];

    /// <summary>Ikon aplikasinya sendiri: Kwek, maskot Concerto. Gambar aslinya ada di folder gambar.</summary>
    public static BitmapSource AppIcon()
    {
        var icon = BitmapDecoder.Create(new Uri("pack://application:,,,/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return icon.Frames.Where(f => f.PixelWidth <= 128).MaxBy(f => f.PixelWidth)!;
    }

    public static ImageSource Of(TileArt art)
    {
        if (Drawn.TryGetValue(art, out var known)) return known;
        var spec = Arts[art];
        return Drawn[art] = Render(spec.Top, spec.Bottom, draw =>
        {
            foreach (var layer in spec.Layers)
            {
                var pen = layer.Stroke is null ? null : new Pen(Paint(layer.Stroke), layer.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                draw.DrawGeometry(layer.Fill is null ? null : Paint(layer.Fill, layer.Fill2), pen, Geometry.Parse(layer.Path));
            }
        });
    }

    /// <summary>Ikon kalender dengan tanggal hari ini.</summary>
    public static ImageSource Calendar(DateOnly day)
    {
        var indonesia = CultureInfo.GetCultureInfo("id-ID");
        return Render("#FFFFFF", "#E8ECF6", draw =>
        {
            Write(day.ToString("ddd", indonesia).ToUpper(indonesia), 19, "#D93A34", 15);
            Write(day.Day.ToString(indonesia), 45, "#17203A", 34);

            void Write(string text, double size, string color, double top)
            {
                var type = new Typeface((FontFamily)Application.Current.FindResource("UiFont"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
                var words = new FormattedText(text, indonesia, FlowDirection.LeftToRight, type, size, Paint(color), 1);
                draw.DrawText(words, new Point(50 - words.Width / 2, top));
            }
        });
    }

    /// <summary>Ikon aplikasi biasa, dibuat seragam dengan ikon lain.</summary>
    public static ImageSource Wrap(BitmapSource icon)
    {
        int width = icon.PixelWidth, height = icon.PixelHeight;
        var pixels = new int[width * height];
        new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, width * 4, 0);
        var content = IconShape.Content(pixels, width, height);
        bool fills = IconShape.FillsSquare(pixels, width, content);
        var part = new CroppedBitmap(icon, new Int32Rect(content.Left, content.Top, content.Width, content.Height));
        double side = fills ? Tile.Width : 64, scale = side / Math.Max(content.Width, content.Height);
        var box = new Rect(50 - content.Width * scale / 2, 49 - content.Height * scale / 2, content.Width * scale, content.Height * scale);
        return Render("#FFFFFF", "#E8ECF6", draw => draw.DrawImage(part, box));
    }

    /// <summary>Untuk aplikasi tanpa ikon: huruf depannya.</summary>
    public static ImageSource Letter(string letter) => Render("#8C95A8", "#5B6375", draw =>
    {
        var type = new Typeface((FontFamily)Application.Current.FindResource("UiFont"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var text = new FormattedText(letter, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, 48, Brushes.White, 1);
        draw.DrawText(text, new Point(50 - text.Width / 2, 49 - text.Height / 2));
    });

    private static ImageSource Render(string top, string bottom, Action<DrawingContext> paint)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var draw = visual.RenderOpen())
        {
            for (int i = 0; i < 4; i++) // bayangan tipis di bawah kotak
                draw.DrawGeometry(new SolidColorBrush(Color.FromArgb(14, 24, 32, 72)), null, Smooth(Rect.Offset(Rect.Inflate(Tile, 1.5 - i, 1.5 - i), 0, 2.5)));
            draw.DrawGeometry(Paint(top, bottom), null, Squircle);
            draw.PushClip(Squircle);
            paint(draw);
            draw.Pop();
            draw.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(0x59, 255, 255, 255)), 1.6), Smooth(Rect.Inflate(Tile, -0.8, -0.8)));
        }
        visual.Transform = new ScaleTransform(Pixels / 100.0, Pixels / 100.0);
        var image = new RenderTargetBitmap(Pixels, Pixels, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        image.Freeze();
        return image;
    }

    /// <summary>Superelips pangkat 5, bentuk yang paling dekat dengan ikon macOS.</summary>
    private static Geometry Smooth(Rect box)
    {
        const int steps = 120;
        var center = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
        var points = Enumerable.Range(0, steps).Select(i =>
        {
            var (sin, cos) = Math.SinCos(2 * Math.PI * i / steps);
            return new Point(center.X + box.Width / 2 * Bend(cos), center.Y + box.Height / 2 * Bend(sin));
        }).ToList();
        var shape = new StreamGeometry();
        using (var draw = shape.Open())
        {
            draw.BeginFigure(points[0], true, true);
            draw.PolyLineTo(points[1..], true, true);
        }
        shape.Freeze();
        return shape;

        static double Bend(double x) => Math.Sign(x) * Math.Pow(Math.Abs(x), 2 / 5.0);
    }

    private static Brush Paint(string color, string? to = null) => to is null
        ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(color))
        : new LinearGradientBrush((Color)ColorConverter.ConvertFromString(color), (Color)ColorConverter.ConvertFromString(to), 90);
}
