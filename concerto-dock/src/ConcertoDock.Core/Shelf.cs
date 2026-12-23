using System.Globalization;

namespace ConcertoDock.Core;

public enum ShelfKind { File, Pdf, Dokumen, Tabel, Presentasi, Gambar, Video, Audio, Arsip, Aplikasi }

/// <summary>Rak file di notch. Yang disimpan hanya letak filenya, bukan salinannya.</summary>
public static class Shelf
{
    public const int Limit = 50;

    private static readonly CultureInfo Indonesia = CultureInfo.GetCultureInfo("id-ID");

    private static readonly Dictionary<string, ShelfKind> Kinds = new(
        from entry in new (ShelfKind Kind, string Extensions)[]
        {
            (ShelfKind.Pdf, "pdf"),
            (ShelfKind.Dokumen, "doc docx odt rtf txt md pages"),
            (ShelfKind.Tabel, "xls xlsx xlsm csv ods numbers"),
            (ShelfKind.Presentasi, "ppt pptx odp key"),
            (ShelfKind.Gambar, "png jpg jpeg jfif gif bmp webp heic heif avif tif tiff svg psd ai cr2 nef arw dng"),
            (ShelfKind.Video, "mp4 mov mkv avi webm m4v wmv 3gp"),
            (ShelfKind.Audio, "mp3 wav m4a flac ogg aac wma opus aiff"),
            (ShelfKind.Arsip, "zip rar 7z tar gz iso"),
            (ShelfKind.Aplikasi, "exe msi lnk url appref-ms"),
        }
        from extension in entry.Extensions.Split(' ')
        select KeyValuePair.Create(extension, entry.Kind), StringComparer.OrdinalIgnoreCase);

    /// <summary>File baru masuk di depan, dan yang sudah ada pindah ke depan. Hasilnya jumlah yang tidak muat.</summary>
    public static int Add(List<string> shelf, IEnumerable<string> files)
    {
        var added = files.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        shelf.RemoveAll(old => added.Contains(old, StringComparer.OrdinalIgnoreCase));
        // Yang lama tidak dibuang diam-diam; yang baru ditolak kalau raknya penuh.
        int room = Math.Min(added.Count, Limit - shelf.Count);
        shelf.InsertRange(0, added.Take(room));
        return added.Count - room;
    }

    public static bool Remove(List<string> shelf, string file) => shelf.RemoveAll(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase)) > 0;

    /// <summary>Nama dari alamat bergaya Windows. Ditulis sendiri karena tesnya berjalan di Linux.</summary>
    public static string NameOf(string path)
    {
        string trimmed = path.TrimEnd('\\', '/'), name = trimmed[(trimmed.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.Length > 0 ? name : path;
    }

    /// <summary>Akhiran nama file tanpa titik dalam huruf besar, atau kosong.</summary>
    public static string TypeOf(string path)
    {
        string name = NameOf(path);
        int dot = name.LastIndexOf('.');
        return dot <= 0 || dot == name.Length - 1 || name.Length - dot > 11 ? "" : name[(dot + 1)..].ToUpperInvariant();
    }

    public static ShelfKind KindOf(string path) => Kinds.GetValueOrDefault(TypeOf(path));

    /// <summary>Ukuran dengan hitungan yang sama seperti di File Explorer.</summary>
    public static string SizeText(long bytes)
    {
        if (bytes < 1024) return $"{bytes} byte";
        string[] units = ["KB", "MB", "GB", "TB"];
        double value = bytes / 1024.0;
        int unit = 0;
        while (value >= 999.5 && unit < units.Length - 1) { value /= 1024; unit++; }
        return value.ToString(value < 9.95 && unit > 0 ? "0.#" : "0", Indonesia) + " " + units[unit];
    }
}
