using System.IO;
using ConcertoDock.Interop;

namespace ConcertoDock.Services;

/// <summary>
/// Menyembunyikan dan mengembalikan taskbar Windows di layar utama. Supaya jendela bisa memakai ruang bekasnya,
/// taskbar juga disetel sembunyi otomatis; setelan semula dicatat dan dikembalikan saat dock ditutup.
/// </summary>
internal static class WindowsTaskbar
{
    /// <summary>
    /// Penanda bahwa taskbar disembunyikan oleh dock, supaya bisa dipulihkan setelah dock mati paksa.
    /// Isinya setelan taskbar sebelum disentuh.
    /// </summary>
    private static string Marker => Path.Combine(AppPaths.Data, "taskbar-disembunyikan");

    /// <summary>Apakah ruang taskbar sudah dibebaskan. Null kalau setelannya perlu diterapkan (lagi).</summary>
    private static bool? _freed;

    public static nint Handle => Native.FindWindow("Shell_TrayWnd", null);

    /// <param name="freeSpace">Jendela yang dimaksimalkan boleh memakai ruang bekas taskbar.</param>
    public static void Hide(bool freeSpace)
    {
        nint bar = Handle;
        if (bar == 0 || (_freed == freeSpace && !Native.IsWindowVisible(bar))) return;
        if (!File.Exists(Marker))
        {
            Directory.CreateDirectory(AppPaths.Data);
            File.WriteAllText(Marker, AppBar(Native.ABM_GETSTATE).ToString());
        }
        if (_freed != freeSpace)
        {
            AppBar(Native.ABM_SETSTATE, freeSpace ? Native.ABS_AUTOHIDE : Original ?? Native.ABS_ALWAYSONTOP);
            _freed = freeSpace;
        }
        if (Native.IsWindowVisible(bar)) Native.ShowWindow(bar, Native.SW_HIDE);
    }

    /// <summary>Hanya mengembalikan taskbar yang disembunyikan oleh dock ini.</summary>
    public static void Restore()
    {
        if (!File.Exists(Marker)) return;
        if (Original is { } state) AppBar(Native.ABM_SETSTATE, state);
        Show();
        File.Delete(Marker);
    }

    /// <summary>Menampilkan taskbar sementara, walau setelan aslinya sembunyi otomatis.</summary>
    public static void Reveal()
    {
        AppBar(Native.ABM_SETSTATE, Native.ABS_ALWAYSONTOP);
        Show();
    }

    /// <summary>Explorer dimulai ulang, jadi taskbar yang sekarang belum pernah disetel.</summary>
    public static void Renewed() => _freed = null;

    private static void Show()
    {
        _freed = null;
        nint bar = Handle;
        if (bar != 0) Native.ShowWindow(bar, Native.SW_SHOWNA);
    }

    /// <summary>Null kalau penandanya dari versi lama, yang tidak pernah mengubah setelan taskbar.</summary>
    private static int? Original => File.Exists(Marker) && int.TryParse(File.ReadAllText(Marker), out int state) ? state : null;

    private static int AppBar(uint message, int state = 0)
    {
        var data = new Native.APPBARDATA { Size = System.Runtime.InteropServices.Marshal.SizeOf<Native.APPBARDATA>(), Window = Handle, Param = state };
        return data.Window == 0 ? 0 : (int)Native.SHAppBarMessage(message, ref data);
    }

    /// <summary>Taskbar, menu tray, atau kursor masih dipakai.</summary>
    public static bool InUse()
    {
        nint front = Native.GetForegroundWindow();
        if (front == Handle || Native.ClassName(front) is "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow" or "XamlExplorerHostIslandWindow" or "#32768") return true;
        return Native.GetCursorPos(out var p) && Native.GetWindowRect(Handle, out var r)
            && p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
    }
}

internal static class AppPaths
{
    public static string Data { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ConcertoDock");
}
