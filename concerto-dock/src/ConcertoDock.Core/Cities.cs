using System.Globalization;
using System.Text.Json.Serialization;

namespace ConcertoDock.Core;

/// <param name="Zone">Selisih jam dari UTC: 7 WIB, 8 WITA, 9 WIT.</param>
/// <param name="Highland">Kemenag menghitung Magrib lebih lambat dan Terbit lebih awal di dataran tinggi.</param>
public sealed record City(string Name, string Province, double Latitude, double Longitude, int Zone, bool Highland)
{
    [JsonIgnore]
    public string ZoneName => Zone switch { 7 => "WIB", 8 => "WITA", _ => "WIT" };

    /// <summary>Tanggal di kota itu, yang bisa berbeda dari tanggal di laptop.</summary>
    public DateOnly DateAt(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime.AddHours(Zone));

    /// <summary>False untuk isi pengaturan yang rusak. Batasnya wilayah Indonesia.</summary>
    internal bool IsValid => Name is { Length: > 0 } && Province is not null && Latitude is > -12 and < 7 && Longitude is > 94 and < 142 && Zone is >= 7 and <= 9;
}

/// <summary>Daftar 514 kabupaten dan kota. Hanya dibaca saat orang memilih kota, supaya tidak memenuhi memori.</summary>
public sealed class Cities
{
    /// <param name="Bare">Nama tanpa "Kota" atau "Kab.".</param>
    /// <param name="Aliases">Ibu kota kabupaten atau sebutan sehari-hari, misalnya Purwokerto dan Solo.</param>
    private sealed record Entry(City City, string Bare, string Aliases);

    private readonly List<Entry> _entries = [];

    public Cities()
    {
        using var reader = new StreamReader(typeof(Cities).Assembly.GetManifestResourceStream("kota.txt")!);
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            string[] part = line.Split(';');
            var city = new City(part[0], part[1], double.Parse(part[2], CultureInfo.InvariantCulture), double.Parse(part[3], CultureInfo.InvariantCulture), int.Parse(part[4], CultureInfo.InvariantCulture), part[5] == "T");
            _entries.Add(new(city, part[0].Replace("Kota ", "").Replace("Kab. ", ""), part[6]));
        }
    }

    public IReadOnlyList<City> All => [.. _entries.Select(e => e.City)];

    /// <summary>Semua kata harus cocok. Nama yang persis sama tampil dulu, dan kota sebelum kabupaten.</summary>
    public List<City> Search(string text, int max)
    {
        string[] words = text.Split([' ', ',', '.'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        string whole = string.Join(' ', words.Where(w => !Is(w, "kota") && !Is(w, "kab") && !Is(w, "kabupaten")));
        return _entries
            .Where(e => words.All(w => Has(e.City.Name.StartsWith("Kab.") ? "Kabupaten " : "", w) || Has($"{e.City.Name} {e.Aliases} {e.City.Province}", w)))
            .OrderBy(e => Rank(e, whole)).ThenByDescending(e => e.City.Name.StartsWith("Kota ")).ThenBy(e => e.Bare.Length).ThenBy(e => e.Bare, StringComparer.Ordinal)
            .Take(max).Select(e => e.City).ToList();
    }

    private static int Rank(Entry entry, string text)
    {
        if (text.Length == 0) return 0;
        if (Is(entry.Bare, text) || Is(entry.Aliases, text) || entry.Aliases.Split(' ').Any(a => Is(a, text))) return 0;
        if (entry.Bare.StartsWith(text, StringComparison.OrdinalIgnoreCase) || entry.Aliases.StartsWith(text, StringComparison.OrdinalIgnoreCase)) return 1;
        return Has(entry.Bare, text) || Has(entry.Aliases, text) ? 2 : 3;
    }

    private static bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private static bool Has(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
