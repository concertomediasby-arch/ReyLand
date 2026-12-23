using System.Text.Json.Serialization;

namespace ConcertoDock.Core;

/// <summary>Widget yang bisa ditaruh di desktop, masing-masing paling banyak satu.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WidgetKind>))]
public enum WidgetKind { Jam, Tanggal, Kalender, Cuaca, Salat, Musik, Tugas, Fokus, Air, Baterai, Sistem, Foto, Catatan }

/// <summary>Kecil = satu petak, Sedang = dua petak ke samping, Tinggi = dua petak ke bawah, Besar = dua kali dua petak.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WidgetSize>))]
public enum WidgetSize { Kecil, Sedang, Tinggi, Besar }

/// <summary>Besar petaknya, berlaku untuk semua widget.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WidgetScale>))]
public enum WidgetScale { Kecil, Sedang, Besar }

/// <param name="Column">Dihitung dari tepi kanan layar, karena ikon desktop Windows berjajar dari kiri.</param>
/// <param name="Row">Dihitung dari atas.</param>
public sealed record WidgetSpot(WidgetKind Kind, WidgetSize Size, int Column, int Row)
{
    /// <summary>Jumlah petak ke samping dan ke bawah.</summary>
    [JsonIgnore] public int Span => Size is WidgetSize.Sedang or WidgetSize.Besar ? 2 : 1;
    [JsonIgnore] public int RowSpan => Size is WidgetSize.Tinggi or WidgetSize.Besar ? 2 : 1;

    /// <summary>Ukuran yang tersedia; yang pertama dipakai saat widget baru ditambahkan.</summary>
    public static WidgetSize[] SizesOf(WidgetKind kind) => kind switch
    {
        WidgetKind.Kalender or WidgetKind.Cuaca or WidgetKind.Salat or WidgetKind.Musik or WidgetKind.Tugas => [WidgetSize.Sedang, WidgetSize.Kecil],
        WidgetKind.Air or WidgetKind.Foto => [WidgetSize.Kecil, WidgetSize.Sedang],
        WidgetKind.Catatan => [WidgetSize.Kecil, WidgetSize.Sedang, WidgetSize.Tinggi, WidgetSize.Besar],
        _ => [WidgetSize.Kecil],
    };

    /// <summary>Membuang yang ganda dan membetulkan nilai yang tidak masuk akal dari file pengaturan.</summary>
    public static List<WidgetSpot> Clean(IEnumerable<WidgetSpot?>? widgets) =>
        [.. (widgets ?? []).OfType<WidgetSpot>().Where(w => Enum.IsDefined(w.Kind)).DistinctBy(w => w.Kind)
            .Select(w => w with { Size = SizesOf(w.Kind).Contains(w.Size) ? w.Size : SizesOf(w.Kind)[0], Column = Math.Max(0, w.Column), Row = Math.Max(0, w.Row) })];
}

/// <summary>Petak-petak tempat widget di desktop.</summary>
public sealed record WidgetGrid(int Columns, int Rows)
{
    /// <summary>Ukuran petak dan jaraknya di gambar aslinya, sebelum diperbesar atau diperkecil.</summary>
    public const double Unit = 176, UnitGap = 18;

    public static double CellOf(WidgetScale scale) => scale switch { WidgetScale.Kecil => 126, WidgetScale.Besar => 176, _ => 150 };

    /// <summary>Jumlah petak yang muat di area itu. Paling sedikit satu, supaya selalu ada tempat.</summary>
    public static WidgetGrid For(double width, double height, double cell)
    {
        double gap = cell * UnitGap / Unit;
        return new(Count(width), Count(height));

        int Count(double length) => Math.Max(1, (int)Math.Floor((length + gap) / (cell + gap)));
    }

    /// <summary>
    /// Letak tiap widget di layar ini. Yang letaknya sah tetap di tempatnya; sisanya, misalnya karena layarnya
    /// mengecil, dipindah ke petak kosong terdekat. Yang tidak kebagian tempat tidak ada di hasilnya.
    /// </summary>
    /// <param name="widgets">Kalau berebut petak, yang lebih dulu di daftar yang menang.</param>
    public Dictionary<WidgetKind, WidgetSpot> Arrange(IEnumerable<WidgetSpot> widgets)
    {
        var placed = new Dictionary<WidgetKind, WidgetSpot>();
        var waiting = new List<WidgetSpot>();
        foreach (var widget in widgets)
            if (IsFree(widget, placed.Values)) placed[widget.Kind] = widget;
            else waiting.Add(widget);
        foreach (var widget in waiting)
            if (Spots(widget).Where(s => IsFree(s, placed.Values)).MinBy(s => Distance(s, widget)) is { } spot) placed[widget.Kind] = spot;
        return placed;
    }

    /// <summary>
    /// Menambah, memindah, atau mengubah ukuran satu widget. Yang tertindih bergeser ke petak kosong terdekat.
    /// Null kalau ada widget yang jadi tidak kebagian tempat.
    /// </summary>
    public List<WidgetSpot>? With(IReadOnlyList<WidgetSpot> widgets, WidgetSpot changed)
    {
        var before = Arrange(widgets);
        var others = widgets.Where(w => w.Kind != changed.Kind).Select(w => before.GetValueOrDefault(w.Kind) ?? w).ToList();
        var after = Arrange(others.Prepend(changed));
        if (!after.ContainsKey(changed.Kind) || before.Keys.Any(kind => !after.ContainsKey(kind))) return null;
        var kept = widgets.Any(w => w.Kind == changed.Kind) ? widgets : [.. widgets, changed];
        return [.. kept.Select(w => after.GetValueOrDefault(w.Kind) ?? w)];
    }

    /// <summary>
    /// Petak kosong untuk widget baru: dari pojok kanan atas ke bawah, per dua kolom, supaya widget kecil
    /// berpasangan dan sejajar dengan yang lebar. Null kalau sudah penuh.
    /// </summary>
    public WidgetSpot? Free(WidgetKind kind, WidgetSize size, IReadOnlyList<WidgetSpot> widgets)
    {
        var placed = Arrange(widgets).Values;
        var spots = Spots(new(kind, size, 0, 0)).Where(s => IsFree(s, placed));
        var ordered = size == WidgetSize.Sedang
            ? spots.OrderBy(s => s.Column % 2).ThenBy(s => s.Column).ThenBy(s => s.Row)
            : spots.OrderBy(s => s.Column / 2).ThenBy(s => s.Row).ThenBy(s => s.Column);
        return ordered.FirstOrDefault();
    }

    private IEnumerable<WidgetSpot> Spots(WidgetSpot widget)
    {
        for (int row = 0; row + widget.RowSpan <= Rows; row++)
            for (int column = 0; column + widget.Span <= Columns; column++)
                yield return widget with { Column = column, Row = row };
    }

    private bool IsFree(WidgetSpot spot, IEnumerable<WidgetSpot> placed) =>
        spot.Column >= 0 && spot.Row >= 0 && spot.Column + spot.Span <= Columns && spot.Row + spot.RowSpan <= Rows
        && !placed.Any(p => p.Row < spot.Row + spot.RowSpan && spot.Row < p.Row + p.RowSpan && p.Column < spot.Column + spot.Span && spot.Column < p.Column + p.Span);

    private static int Distance(WidgetSpot a, WidgetSpot b) => (a.Column - b.Column) * (a.Column - b.Column) + (a.Row - b.Row) * (a.Row - b.Row);
}
