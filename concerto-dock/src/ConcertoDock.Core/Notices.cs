namespace ConcertoDock.Core;

/// <summary>Satu notifikasi Windows yang akan ditampilkan di notch.</summary>
/// <param name="AppId">AUMID aplikasinya, untuk ikon dan untuk membukanya. Kosong kalau Windows tidak memberi tahu.</param>
public sealed record Notice(uint Id, string App, string AppId, string Title, string Body)
{
    /// <summary>Baris pertama jadi judul, sisanya jadi isi. Null kalau tidak ada yang bisa ditulis.</summary>
    public static Notice? From(uint id, string? app, string? appId, IEnumerable<string?> texts)
    {
        string name = Clean(app);
        var lines = texts.Select(Clean).Where(line => line.Length > 0).ToList();
        if (lines.Count == 0 && name.Length == 0) return null;
        return lines.Count == 0
            ? new(id, name, appId ?? "", name, "Notifikasi baru")
            : new(id, name, appId ?? "", lines[0], string.Join(" ", lines.Skip(1)));
    }

    /// <summary>Tanpa pengirim dan isi pesan, untuk saat layar sedang dilihat orang lain.</summary>
    public Notice Covered() => this with { Title = App.Length > 0 ? App : "Windows", Body = "Notifikasi baru" };

    private static string Clean(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>
/// Memilah notifikasi yang baru masuk, lalu mengantrekannya. Windows hanya memberi daftar yang ada di
/// pusat notifikasi, jadi yang sudah ada saat aplikasi dibuka tidak dianggap baru.
/// </summary>
public sealed class NoticeInbox
{
    /// <summary>Kalau antreannya lebih panjang, yang paling lama dilewati. Semuanya tetap ada di pusat notifikasi Windows.</summary>
    public const int Longest = 5;

    /// <summary>Yang tertahan lebih lama dari ini, misalnya selama film layar penuh, tidak ditampilkan lagi.</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(1);

    private const int Remembered = 2000;
    private readonly List<(Notice Notice, DateTime At)> _waiting = [];
    private HashSet<uint>? _seen;

    public int Waiting => _waiting.Count;

    /// <summary>Nomor yang belum pernah terlihat. Panggilan pertama hanya mencatat yang sudah ada.</summary>
    public IReadOnlyList<uint> Unseen(IReadOnlyCollection<uint> ids)
    {
        if (_seen is null)
        {
            _seen = [.. ids];
            return [];
        }
        // Yang sudah hilang dari daftar tetap diingat: daftar bisa kosong sesaat, lalu kembali.
        var found = ids.Where(_seen.Add).ToList();
        if (_seen.Count > Remembered) _seen = [.. ids];
        return found;
    }

    public void Add(Notice notice, DateTime now)
    {
        _waiting.Add((notice, now));
        if (_waiting.Count > Longest) _waiting.RemoveAt(0);
    }

    public Notice? Next(DateTime now)
    {
        _waiting.RemoveAll(w => now - w.At > Fresh);
        if (_waiting.Count == 0) return null;
        var next = _waiting[0].Notice;
        _waiting.RemoveAt(0);
        return next;
    }

    public void Clear()
    {
        _waiting.Clear();
        _seen = null;
    }
}
