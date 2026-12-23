using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ConcertoDock.Core;

namespace ConcertoDock.Services;

/// <param name="Size">Dalam byte, atau -1 untuk folder dan file yang belum sempat dibaca.</param>
/// <param name="Picture">Gambar kecil isi filenya, atau ikon aplikasinya.</param>
internal sealed record ShelfFile(string Path, bool Exists = true, bool IsFolder = false, long Size = -1, DateTime Changed = default, ImageSource? Picture = null);

/// <summary>Ukuran dan gambar kecil file di rak. Dibaca di thread sendiri, karena filenya bisa ada di drive jaringan yang lambat.</summary>
internal sealed class ShelfService(Dispatcher ui)
{
    private const int PicturePixels = 192;

    private readonly Dictionary<string, ShelfFile> _known = new(StringComparer.OrdinalIgnoreCase);
    private string[] _paths = [];
    private bool _reading, _again;

    public event Action? Changed;

    public ShelfFile Find(string path) => _known.GetValueOrDefault(path) ?? new(path);

    /// <summary>Memeriksa ulang isi rak, misalnya kalau filenya diubah atau dihapus. Yang tidak berubah tidak dibaca lagi.</summary>
    public void Refresh(IEnumerable<string> paths)
    {
        _paths = [.. paths];
        foreach (string gone in _known.Keys.Except(_paths, StringComparer.OrdinalIgnoreCase).ToList()) _known.Remove(gone);
        _again = _reading;
        if (_reading || _paths.Length == 0) return;
        _reading = true;
        var files = _paths.Select(Find).ToArray();
        // Pembuat gambar kecil bawaan Windows butuh thread jenis ini.
        var thread = new Thread(() => Read(files)) { IsBackground = true, Name = "Rak file" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void Read(ShelfFile[] files)
    {
        foreach (var file in files)
        {
            var now = Read(file);
            if (now != file) ui.BeginInvoke(() =>
            {
                if (!_paths.Contains(file.Path, StringComparer.OrdinalIgnoreCase)) return;
                _known[file.Path] = now;
                Changed?.Invoke();
            });
        }
        ui.BeginInvoke(() =>
        {
            _reading = false;
            if (_again) Refresh(_paths);
        });
    }

    private static ShelfFile Read(ShelfFile file)
    {
        try
        {
            if (Directory.Exists(file.Path)) return new(file.Path, IsFolder: true);
            var info = new FileInfo(file.Path);
            if (!info.Exists) return file with { Exists = false };
            if (file.Exists && file.Size == info.Length && file.Changed == info.LastWriteTimeUtc) return file;
            return new(file.Path, true, false, info.Length, info.LastWriteTimeUtc, Picture(file.Path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException) { return file with { Exists = false }; }
    }

    private static ImageSource? Picture(string path)
    {
        var kind = Shelf.KindOf(path);
        var picture = kind == ShelfKind.Aplikasi ? ShellItems.Preview(path, PicturePixels, true) : ShellItems.Preview(path, PicturePixels, false);
        return picture ?? (kind == ShelfKind.Gambar ? Decode(path) : null);
    }

    private static BitmapImage? Decode(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            picture.DecodePixelHeight = PicturePixels;
            picture.StreamSource = stream;
            picture.EndInit();
            picture.StreamSource = null;
            picture.Freeze();
            return picture;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; } // rusak atau formatnya tidak dikenal; ikon biasa yang tampil
    }
}
