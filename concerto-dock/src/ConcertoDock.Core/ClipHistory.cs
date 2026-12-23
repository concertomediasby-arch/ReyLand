using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace ConcertoDock.Core;

public enum ClipKind { Teks, Tautan, Gambar, File }

/// <summary>Satu salinan. Isinya hanya hidup di memori dan tidak pernah ditulis ke disk.</summary>
/// <param name="Key">Penanda isi, untuk mengenali salinan yang sama.</param>
/// <param name="Text">Teks lengkap, atau satu alamat file per baris. Untuk gambar isinya ukurannya.</param>
/// <param name="Image">Gambar dalam bentuk PNG.</param>
/// <param name="Source">Nama aplikasi asalnya, kalau ketahuan.</param>
/// <param name="Thumbnail">Gambar kecil untuk kartu, dalam bentuk yang dikenal lapisan tampilan.</param>
public sealed partial record ClipItem(ClipKind Kind, string Key, string Text, byte[]? Image, string? Source, DateTimeOffset At, object? Thumbnail = null)
{
    public long Size => Text.Length * 2L + (Image?.Length ?? 0);

    public string[] Files => Kind == ClipKind.File ? Text.Split('\n') : [];

    public static ClipItem? OfText(string text, string? source, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string line = text.Trim();
        bool link = line.Length < 2000 && !line.Any(char.IsWhiteSpace) && Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.Host.Length > 0;
        return new(link ? ClipKind.Tautan : ClipKind.Teks, KeyOf(text), text, null, source, at);
    }

    public static ClipItem? OfFiles(string[] files, string? source, DateTimeOffset at)
    {
        string paths = string.Join('\n', files.Where(f => f.Length > 0));
        return paths.Length == 0 ? null : new(ClipKind.File, KeyOf(paths), paths, null, source, at);
    }

    public static ClipItem OfImage(byte[] png, int width, int height, string? source, DateTimeOffset at, object? thumbnail = null) =>
        new(ClipKind.Gambar, Convert.ToHexString(SHA256.HashData(png)), $"{width} × {height}", png, source, at, thumbnail);

    /// <summary>Tulisan di kartu: awal teksnya saja, tanpa baris kosong dan spasi berderet.</summary>
    public string Preview
    {
        get
        {
            if (Kind == ClipKind.Tautan)
            {
                string link = Text.Trim();
                link = link[(link.IndexOf("://", StringComparison.Ordinal) + 3)..];
                return (link.StartsWith("www.", StringComparison.Ordinal) ? link[4..] : link).TrimEnd('/');
            }
            if (Kind == ClipKind.File) return NameOf(Files[0]);
            if (Kind == ClipKind.Gambar) return "Gambar";
            string start = Text.TrimStart();
            start = start[..Math.Min(start.Length, 600)];
            start = Lines().Replace(Spaces().Replace(start, " "), "\n").Trim();
            return start[..Math.Min(start.Length, 220)];
        }
    }

    /// <summary>Baris kecil di bawah kartu.</summary>
    public string Detail => Kind switch
    {
        ClipKind.Gambar => Text,
        ClipKind.File when Files.Length > 1 => $"dan {Files.Length - 1} file lain",
        _ => Source ?? Kind.ToString(),
    };

    /// <summary>Umur salinan dalam kata singkat.</summary>
    public string Age(DateTimeOffset now) => (now - At) switch
    {
        { TotalMinutes: < 1 } => "Baru saja",
        { TotalHours: < 1 } and var t => $"{(int)t.TotalMinutes} mnt lalu",
        { TotalDays: < 1 } and var t => $"{(int)t.TotalHours} jam lalu",
        var t => $"{(int)t.TotalDays} hari lalu",
    };

    private static string KeyOf(string text) => Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(text.AsSpan())));

    // Alamatnya bergaya Windows, sedangkan tesnya berjalan di Linux.
    private static string NameOf(string path) => path.TrimEnd('\\', '/') is var p && p[(p.LastIndexOfAny(['\\', '/']) + 1)..] is { Length: > 0 } name ? name : path;

    [GeneratedRegex(@"[^\S\n]+")] private static partial Regex Spaces();
    [GeneratedRegex(@"\s*\n\s*")] private static partial Regex Lines();
}

/// <summary>Riwayat clipboard, yang terbaru di depan. Jumlah dan ukurannya dibatasi supaya RAM tidak membengkak.</summary>
public sealed class ClipHistory
{
    /// <summary>Batas isi seluruh riwayat. Yang paling lama dibuang lebih dulu.</summary>
    public const long Budget = 40L << 20;

    public static readonly int[] Limits = [10, 20, 50];

    private readonly List<ClipItem> _items = [];

    public IReadOnlyList<ClipItem> Items => _items;
    public int Limit { get; private set; } = 20;

    /// <summary>Salinan yang sama pindah ke depan, tidak dicatat dua kali. False kalau terlalu besar untuk disimpan.</summary>
    public bool Add(ClipItem item)
    {
        if (item.Size > Budget) return false;
        if (_items.Find(i => i.Key == item.Key) is { } known)
        {
            _items.Remove(known);
            item = item with { Source = item.Source ?? known.Source };
        }
        _items.Insert(0, item);
        Trim();
        return true;
    }

    public bool Remove(string key) => _items.RemoveAll(i => i.Key == key) > 0;

    public bool RemoveImages() => _items.RemoveAll(i => i.Kind == ClipKind.Gambar) > 0;

    public void Clear() => _items.Clear();

    /// <summary>True kalau ada salinan lama yang ikut terbuang.</summary>
    public bool SetLimit(int limit)
    {
        Limit = limit;
        int before = _items.Count;
        Trim();
        return _items.Count != before;
    }

    private void Trim()
    {
        long total = _items.Sum(i => i.Size);
        while (_items.Count > Limit || total > Budget)
        {
            total -= _items[^1].Size;
            _items.RemoveAt(_items.Count - 1);
        }
    }
}
