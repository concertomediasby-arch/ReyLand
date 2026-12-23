using System.IO;
using ConcertoDock.Interop;

namespace ConcertoDock.Services;

/// <summary>
/// Menyembunyikan dan mengembalikan taskbar Windows di layar utama. Taskbar hanya disembunyikan
/// jendelanya, tanpa mengubah pengaturan Windows, jadi memulai ulang Explorer pun mengembalikannya.
/// </summary>
internal static class WindowsTaskbar
{
    /// <summary>Penanda bahwa taskbar disembunyikan oleh dock, supaya bisa dipulihkan setelah dock mati paksa.</summary>
    private static string Marker => Path.Combine(AppPaths.Data, "taskbar-disembunyikan");

    public static nint Handle => Native.FindWindow("Shell_TrayWnd", null);

    public static void Hide()
    {
        nint bar = Handle;
        if (bar == 0 || !Native.IsWindowVisible(bar)) return;
        if (!File.Exists(Marker))
        {
            Directory.CreateDirectory(AppPaths.Data);
            File.WriteAllText(Marker, "");
        }
        Native.ShowWindow(bar, Native.SW_HIDE);
    }

    /// <summary>Hanya mengembalikan taskbar yang disembunyikan oleh dock ini.</summary>
    public static void Restore()
    {
        if (!File.Exists(Marker)) return;
        Reveal();
        File.Delete(Marker);
    }

    public static void Reveal()
    {
        nint bar = Handle;
        if (bar != 0) Native.ShowWindow(bar, Native.SW_SHOWNA);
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
