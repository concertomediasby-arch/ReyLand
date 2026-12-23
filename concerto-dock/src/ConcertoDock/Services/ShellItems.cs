using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ConcertoDock.Core;
using ConcertoDock.Interop;

namespace ConcertoDock.Services;

/// <summary>Nama, ikon, dan pintasan aplikasi dari Windows.</summary>
internal static class ShellItems
{
    private const int IconPixels = 128;
    private const uint BiggerIsFine = 1, IconOnly = 4, ThumbnailOnly = 8;
    private static readonly Dictionary<string, ImageSource?> Icons = [];

    public static string? DisplayName(string target)
    {
        try
        {
            Native.SHCreateItemFromParsingName(target, 0, typeof(IShellItem).GUID, out object item);
            ((IShellItem)item).GetDisplayName(0, out string name);
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }
        catch (Exception e) when (e is COMException or IOException or ArgumentException or InvalidCastException or NotImplementedException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Ikon berbentuk kotak membulat. Null kalau aplikasinya tidak punya ikon; dock menampilkan huruf depannya.</summary>
    public static ImageSource? Icon(string target, nint window)
    {
        if (Icons.TryGetValue(target, out var known)) return known;
        var icon = (FromShell(target, IconPixels, IconOnly | BiggerIsFine) ?? FromFile(target) ?? FromWindow(window)) is { } image ? Views.Tiles.Wrap(image) : null;
        // Kegagalan tanpa jendela tidak diingat: ikonnya mungkin bisa didapat saat aplikasinya terbuka.
        if (icon is not null || window != 0) Icons[target] = icon;
        return icon;
    }

    /// <summary>Gambar kecil isi file, atau ikonnya saja. Null kalau tidak ada. Boleh dipanggil dari thread lain.</summary>
    public static BitmapSource? Preview(string file, int pixels, bool icon)
    {
        var image = FromShell(file, pixels, BiggerIsFine | (icon ? IconOnly : ThumbnailOnly)) ?? (icon ? FromFile(file) : null);
        image?.Freeze();
        return image;
    }

    private static BitmapSource? FromShell(string target, int pixels, uint flags)
    {
        try
        {
            Native.SHCreateItemFromParsingName(target, 0, typeof(IShellItemImageFactory).GUID, out object item);
            var size = new IShellItemImageFactory.SIZE { Width = pixels, Height = pixels };
            if (((IShellItemImageFactory)item).GetImage(size, flags, out nint bitmap) != 0 || bitmap == 0) return null;
            try
            {
                var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                return IsBlank(image) ? null : image;
            }
            finally { Native.DeleteObject(bitmap); }
        }
        catch (Exception e) when (e is COMException or IOException or ArgumentException or InvalidCastException or NotImplementedException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Shell kadang melaporkan berhasil, padahal gambarnya transparan seluruhnya.</summary>
    private static bool IsBlank(BitmapSource image)
    {
        var pixels = new int[image.PixelWidth * image.PixelHeight];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, image.PixelWidth * 4, 0);
        return pixels.All(p => (p >>> 24) == 0);
    }

    private static BitmapSource? FromFile(string path)
    {
        if (!File.Exists(path)) return null;
        var icons = new nint[1];
        if (Native.PrivateExtractIconsW(path, 0, IconPixels, IconPixels, icons, null, 1, 0) is 0 or uint.MaxValue || icons[0] == 0) return null;
        try { return Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
        finally { Native.DestroyIcon(icons[0]); }
    }

    private static BitmapSource? FromWindow(nint window)
    {
        if (window == 0) return null;
        const uint abortIfHung = 2;
        foreach (int kind in (int[])[1, 2, 0])
            if (Native.SendMessageTimeoutW(window, Native.WM_GETICON, kind, 0, abortIfHung, 100, out nint icon) != 0 && icon != 0)
                return Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        nint classIcon = Native.GetClassLongPtrW(window, Native.GCLP_HICON);
        return classIcon == 0 ? null : Imaging.CreateBitmapSourceFromHIcon(classIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
    }

    /// <summary>Sematan dari file yang diseret ke dock. Pintasan (.lnk) diikuti sampai aplikasinya.</summary>
    public static PinnedApp? PinFromFile(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file), target = file;
        string? arguments = null;
        if (Path.GetExtension(file).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                object link = new ShellLink();
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(file, 0);
                var path = new StringBuilder(1024);
                var args = new StringBuilder(1024);
                ((IShellLinkW)link).GetPath(path, path.Capacity, 0, 0);
                ((IShellLinkW)link).GetArguments(args, args.Capacity);
                // Pintasan aplikasi Store tidak punya path; biarkan menunjuk ke file .lnk-nya,
                // yang sudah membawa argumennya sendiri.
                if (path.Length > 0)
                {
                    target = path.ToString();
                    if (args.Length > 0) arguments = args.ToString();
                }
            }
            catch (Exception e) when (e is COMException or IOException or InvalidCastException or UnauthorizedAccessException) { return null; }
        }
        else if (Directory.Exists(file)) name = new DirectoryInfo(file).Name;
        else if (!File.Exists(file)) return null;
        return new PinnedApp(AppKey.FromTarget(target), name, target, arguments);
    }

    /// <summary>Aplikasi bawaan Windows yang terpasang di laptop ini.</summary>
    public static List<PinnedApp> InstalledBuiltins() =>
        [.. from target in BuiltinApps.Targets
            let name = DisplayName(target)
            where name is not null
            select new PinnedApp(AppKey.FromTarget(target), name, target)];

    /// <summary>Isi awal dock: sematan taskbar Windows yang sekarang, ditambah Pengaturan.</summary>
    public static List<PinnedApp> ImportTaskbarPins()
    {
        var pins = new List<PinnedApp>();
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        pins.Add(new(AppKey.FromPath(explorer), "File Explorer", explorer));
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        if (Directory.Exists(folder))
            foreach (string link in Directory.EnumerateFiles(folder, "*.lnk").Order())
                if (PinFromFile(link) is { } pin && pins.All(p => p.Key != pin.Key)) pins.Add(pin);
        string settings = AppKey.AppsFolder + "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
        if (DisplayName(settings) is { } title) pins.Add(new(AppKey.FromTarget(settings), title, settings));
        return pins;
    }
}
