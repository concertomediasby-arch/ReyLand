using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ConcertoDock.Core;

namespace ConcertoDock.Services;

internal enum PhotoState { PerluFolder, Mencari, Ada, Kosong, TakTerbaca, BelumTerunduh, Hilang }

/// <summary>
/// Memilih dan memuat foto untuk widget. Yang disimpan di memori hanya satu foto, sudah dikecilkan dan dipotong seukuran
/// widgetnya. Foldernya dibaca di thread lain, karena bisa berisi ribuan foto atau berada di drive yang lambat.
/// </summary>
internal sealed class PhotoService(DockSettings settings, Dispatcher ui)
{
    private static readonly TimeSpan Rescan = TimeSpan.FromHours(6), Retry = TimeSpan.FromMinutes(2);

    private readonly record struct Job(string Folder, int Width, int Height, string? Current, bool Fresh);
    private readonly record struct Result(PhotoState State, string? Path = null, BitmapSource? Picture = null, int Count = 0);

    // Hanya dipakai oleh thread pembaca, dan hanya ada satu pada satu waktu.
    private readonly PhotoDeck _deck = new(Random.Shared);
    private (string Folder, DateTime At) _scanned;

    private volatile string? _folder;
    private int _width, _height;
    private DateTime _shown;
    private bool _busy, _again, _next, _fresh;

    public PhotoState State { get; private set; }

    /// <summary>Foto yang sedang tampil, dan letak filenya.</summary>
    public ImageSource? Picture { get; private set; }
    public string? Current { get; private set; }

    /// <summary>Jumlah foto di foldernya, atau 0 kalau belum dibaca.</summary>
    public int Count { get; private set; }

    public event Action? Changed;

    /// <summary>Widgetnya tampil dengan ukuran itu, dalam piksel.</summary>
    public void Show(int width, int height)
    {
        (_width, _height) = (width, height);
        Load(next: false);
    }

    /// <summary>Widgetnya ditutup. Letak fotonya diingat, supaya foto yang sama muncul lagi kalau hanya ukurannya yang berubah.</summary>
    public void Hide()
    {
        _width = 0;
        Picture = null;
    }

    /// <summary>Dipanggil setelah pengaturan berubah.</summary>
    public void Follow()
    {
        if (_folder != settings.PhotoFolder) Load(next: true);
    }

    /// <summary>Membaca ulang foldernya, misalnya karena pengguna memilih folder yang sama setelah menambah foto.</summary>
    public void Reread()
    {
        _folder = null;
        Follow();
    }

    /// <summary>Dipanggil tiap detik selama widgetnya terlihat.</summary>
    public void Tick(DateTime now)
    {
        if (_width > 0 && _folder is not null && !_busy && now - _shown >= (State == PhotoState.Ada ? TimeSpan.FromMinutes(settings.PhotoMinutes) : Retry)) Load(next: true);
    }

    public void Next() => Load(next: true);

    private void Load(bool next)
    {
        if (_folder != settings.PhotoFolder)
        {
            _folder = settings.PhotoFolder;
            (Current, Picture, Count) = (null, null, 0);
            State = _folder is null ? PhotoState.PerluFolder : PhotoState.Mencari;
            _fresh = true;
            Changed?.Invoke();
        }
        if (_folder is null || _width == 0) return;
        (_again, _next) = (_busy, next || (_busy && _next));
        if (_busy) return;
        _busy = true;
        var job = new Job(_folder, _width, _height, _next ? null : Current, _fresh);
        _fresh = false;
        string? last = Current;
        StaThread.Run("Widget foto", () =>
        {
            var result = Read(job, last);
            // Foto aslinya bisa puluhan MB di memori Windows, dan .NET tidak merasa perlu buru-buru melepasnya.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            ui.BeginInvoke(() => Finish(job, result));
        });
    }

    private void Finish(Job job, Result result)
    {
        _busy = false;
        if (job.Folder == _folder && _width > 0 && (job.Width, job.Height) == (_width, _height))
        {
            if (job.Current is null || result.Path != job.Current) _shown = DateTime.Now;
            (State, Current, Picture, Count) = (result.State, result.Path, result.Picture, result.Count);
            Changed?.Invoke();
        }
        if (_again) Load(_next);
    }

    private Result Read(Job job, string? last)
    {
        try
        {
            bool online = false;
            if (job.Fresh || _scanned.Folder != job.Folder || DateTime.UtcNow - _scanned.At > Rescan || (job.Current is null && _deck.IsEmpty))
            {
                _scanned = default;
                if (!Directory.Exists(job.Folder)) return new(PhotoState.Hilang);
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true, MaxRecursionDepth = Photos.Depth, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                };
                _deck.Fill(new DirectoryInfo(job.Folder).EnumerateFiles("*", options).TakeWhile(_ => _folder == job.Folder).Where(f => Photos.IsPhoto(f.Name)).Where(f =>
                {
                    if (!Photos.IsOnline(f.Attributes)) return true;
                    online = true;
                    return false;
                }).Take(Photos.Limit).Select(f => f.FullName), last);
                _scanned = (job.Folder, DateTime.UtcNow);
            }

            // Yang rusak atau sudah dihapus dilewati, tapi tidak terus-menerus kalau semuanya begitu.
            string? kept = job.Current;
            for (long until = Environment.TickCount64 + 8000; Environment.TickCount64 < until && (kept ?? _deck.Draw()) is { } path; kept = null)
                if (Decode(path, job.Width, job.Height) is { } picture) return new(PhotoState.Ada, path, picture, _deck.Count);
            if (last is not null && Decode(last, job.Width, job.Height) is { } still) return new(PhotoState.Ada, last, still, _deck.Count);
            return new(_deck.Count > 0 ? PhotoState.TakTerbaca : online ? PhotoState.BelumTerunduh : PhotoState.Kosong, Count: _deck.Count);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return new(PhotoState.Hilang);
        }
    }

    /// <summary>Foto yang sudah tegak, dan persis seukuran kotaknya kecuali aslinya lebih kecil. Null kalau tidak bisa dibuka.</summary>
    private static BitmapSource? Decode(string path, int boxWidth, int boxHeight)
    {
        try
        {
            if (Photos.IsOnline(File.GetAttributes(path))) return null; // bisa saja baru dipindah ke OneDrive
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] head = new byte[Math.Min(256 * 1024, stream.Length)];
            stream.ReadExactly(head);
            int way = Photos.Orientation(head);
            stream.Position = 0;
            var original = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
            int width = original.PixelWidth, height = original.PixelHeight;
            double scale = way >= 5 ? Math.Max((double)boxWidth / height, (double)boxHeight / width) : Math.Max((double)boxWidth / width, (double)boxHeight / height);

            stream.Position = 0;
            var small = new BitmapImage();
            small.BeginInit();
            small.CacheOption = BitmapCacheOption.OnLoad;
            small.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (scale < 1) (small.DecodePixelWidth, small.DecodePixelHeight) = (Math.Max(1, (int)Math.Ceiling(width * scale)), Math.Max(1, (int)Math.Ceiling(height * scale)));
            small.StreamSource = stream;
            small.EndInit();

            var pixels = new uint[small.PixelWidth * small.PixelHeight];
            new FormatConvertedBitmap(small, PixelFormats.Pbgra32, null, 0).CopyPixels(pixels, small.PixelWidth * 4, 0);
            var part = way >= 5 ? Photos.Crop(small.PixelHeight, small.PixelWidth, boxWidth, boxHeight) : Photos.Crop(small.PixelWidth, small.PixelHeight, boxWidth, boxHeight);
            var picture = BitmapSource.Create(part.Width, part.Height, 96, 96, PixelFormats.Pbgra32, null, Photos.Cut(pixels, small.PixelWidth, small.PixelHeight, way, part), part.Width * 4);
            picture.Freeze();
            return picture;
        }
        catch (Exception) { return null; } // rusak, terhapus, atau formatnya tidak dikenal; pembaca gambar Windows melempar bermacam-macam kesalahan, termasuk OutOfMemory
    }
}
