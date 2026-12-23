using System.Buffers.Binary;

namespace ConcertoDock.Core;

/// <summary>Aturan untuk widget Foto. Fotonya hanya dibaca dari folder pilihan pengguna, tidak pernah diubah atau disalin.</summary>
public static class Photos
{
    /// <summary>Menit sebelum foto berganti.</summary>
    public static readonly int[] Intervals = [1, 10, 60, 1440];

    /// <summary>Batas foto yang didaftar dan kedalaman subfoldernya, supaya folder raksasa tidak memakan memori.</summary>
    public const int Limit = 5000, Depth = 6;

    private static readonly HashSet<string> Types = ["JPG", "JPEG", "JFIF", "PNG", "BMP", "GIF", "TIF", "TIFF", "WEBP", "HEIC", "HEIF", "AVIF"];

    public static bool IsPhoto(string path) => Types.Contains(Shelf.TypeOf(path));

    /// <summary>
    /// File yang isinya belum ada di laptop, misalnya dari OneDrive. Membacanya membuat Windows mengunduhnya,
    /// jadi foto seperti ini dilewati.
    /// </summary>
    public static bool IsOnline(FileAttributes attributes)
    {
        const FileAttributes recallOnOpen = (FileAttributes)0x40000, recallOnRead = (FileAttributes)0x400000;
        return (attributes & (FileAttributes.Offline | recallOnOpen | recallOnRead)) != 0;
    }

    /// <summary>
    /// Bagian foto yang memenuhi kotak tanpa mengubah bentuknya. Foto yang lebih tinggi dipotong lebih banyak
    /// dari bawah, karena wajah orang biasanya ada di bagian atas.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Crop(int width, int height, double boxWidth, double boxHeight)
    {
        double scale = Math.Min(width / boxWidth, height / boxHeight);
        int wide = Math.Clamp((int)Math.Round(boxWidth * scale), 1, width), tall = Math.Clamp((int)Math.Round(boxHeight * scale), 1, height);
        return ((width - wide) / 2, (int)((height - tall) * 0.35), wide, tall);
    }

    /// <summary>Memotong foto sekaligus menegakkannya.</summary>
    /// <param name="pixels">Satu angka tiap piksel, dari kiri atas.</param>
    /// <param name="way">Arahnya menurut <see cref="Orientation"/>.</param>
    /// <param name="part">Bagian yang diambil, dihitung dari foto yang sudah tegak.</param>
    public static uint[] Cut(uint[] pixels, int width, int height, int way, (int X, int Y, int Width, int Height) part)
    {
        var cut = new uint[part.Width * part.Height];
        for (int row = 0, at = 0; row < part.Height; row++)
            for (int column = 0; column < part.Width; column++, at++)
            {
                int x = part.X + column, y = part.Y + row, right = width - 1, bottom = height - 1;
                var (fromX, fromY) = way switch
                {
                    2 => (right - x, y), 3 => (right - x, bottom - y), 4 => (x, bottom - y),
                    5 => (y, x), 6 => (y, bottom - x), 7 => (right - y, bottom - x), 8 => (right - y, x),
                    _ => (x, y),
                };
                cut[at] = pixels[fromY * width + fromX];
            }
        return cut;
    }

    /// <summary>
    /// Arah foto JPEG menurut catatan kameranya (EXIF), 1 sampai 8. Foto dari HP sering disimpan miring dan hanya
    /// diberi catatan ini. Hasilnya 1 (tegak) kalau tidak ada catatannya.
    /// </summary>
    /// <param name="head">Bagian awal filenya; catatannya selalu ada di depan.</param>
    public static int Orientation(ReadOnlySpan<byte> head)
    {
        if (head.Length < 4 || head[0] != 0xFF || head[1] != 0xD8) return 1;
        for (int at = 2; at + 4 <= head.Length && head[at] == 0xFF;)
        {
            byte marker = head[at + 1];
            if (marker == 0xFF) { at++; continue; } // pengisi
            if (marker is 0xDA or 0xD9) return 1; // gambarnya sudah mulai
            int length = BinaryPrimitives.ReadUInt16BigEndian(head[(at + 2)..]);
            if (length < 2) return 1;
            var part = head[(at + 4)..Math.Min(head.Length, at + 2 + length)];
            if (marker == 0xE1 && part.StartsWith("Exif\0\0"u8)) return FromTiff(part[6..]);
            at += 2 + length;
        }
        return 1;
    }

    private static int FromTiff(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8) return 1;
        bool little = tiff[0] == 'I';
        uint start = little ? BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..]) : BinaryPrimitives.ReadUInt32BigEndian(tiff[4..]);
        if (start > tiff.Length - 2) return 1;
        int count = Short(tiff, (int)start);
        for (int i = 0; i < count; i++)
        {
            int entry = (int)start + 2 + i * 12;
            if (entry + 12 > tiff.Length) return 1;
            if (Short(tiff, entry) == 0x0112) return Short(tiff, entry + 8) is >= 1 and <= 8 and var way ? way : 1;
        }
        return 1;

        int Short(ReadOnlySpan<byte> data, int at) => little ? BinaryPrimitives.ReadUInt16LittleEndian(data[at..]) : BinaryPrimitives.ReadUInt16BigEndian(data[at..]);
    }
}

/// <summary>Mengacak urutan foto. Semua foto tampil sekali dulu sebelum ada yang terulang.</summary>
public sealed class PhotoDeck(Random random)
{
    private readonly Stack<string> _left = new();

    /// <summary>Jumlah semua foto, termasuk yang sudah tampil.</summary>
    public int Count { get; private set; }

    public bool IsEmpty => _left.Count == 0;

    /// <param name="last">Foto yang sedang tampil, ditaruh paling akhir supaya tidak muncul dua kali berturut-turut.</param>
    public void Fill(IEnumerable<string> photos, string? last)
    {
        string[] all = [.. photos];
        random.Shuffle(all);
        int at = Array.IndexOf(all, last);
        if (at >= 0) (all[0], all[at]) = (all[at], all[0]);
        _left.Clear();
        foreach (string photo in all) _left.Push(photo); // yang pertama masuk paling akhir keluar
        Count = all.Length;
    }

    public string? Draw() => _left.TryPop(out string? photo) ? photo : null;
}
