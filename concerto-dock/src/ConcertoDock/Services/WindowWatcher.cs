using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;

namespace ConcertoDock.Services;

/// <summary>
/// Membaca jendela aplikasi yang terbuka. Perubahan didapat dari peristiwa Windows, bukan
/// pengecekan terus-menerus, supaya CPU tetap diam saat tidak ada yang berubah.
/// </summary>
internal sealed class WindowWatcher : IDisposable
{
    private sealed record Identity(string Key, string Name, string Target);

    private const uint EventForeground = 0x0003, EventMinimizeEnd = 0x0017;
    private const uint EventDestroy = 0x8001, EventHide = 0x8003, EventNameChange = 0x800C, EventCloaked = 0x8017, EventUncloaked = 0x8018;

    private readonly Dictionary<(nint, uint), Identity> _identities = [];
    private readonly Native.WinEventProc _callback;
    private readonly nint[] _hooks;
    private readonly DispatcherTimer _debounce;
    private readonly uint _ownPid = (uint)Environment.ProcessId;

    public event Action? Changed;

    /// <summary>Jendela terakhir yang aktif, tidak termasuk dock, notch, dan taskbar.</summary>
    public nint Foreground { get; private set; }

    public WindowWatcher()
    {
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Changed?.Invoke(); };
        _callback = OnEvent;
        _hooks =
        [
            Hook(EventForeground, EventMinimizeEnd),
            Hook(EventDestroy, EventHide),
            Hook(EventNameChange, EventNameChange),
            Hook(EventCloaked, EventUncloaked),
        ];
        SyncForeground();
    }

    /// <summary>
    /// Membaca ulang jendela aktif. Dipanggil juga tepat sebelum klik diproses, karena peristiwa
    /// dari Windows bisa datang terlambat. Mengembalikan true kalau berubah.
    /// </summary>
    public bool SyncForeground()
    {
        nint before = Foreground;
        NoteForeground(Native.GetForegroundWindow());
        if (Native.IsIconic(Foreground)) Foreground = 0;
        return Foreground != before;
    }

    private nint Hook(uint min, uint max) => Native.SetWinEventHook(min, max, 0, _callback, 0, 0, 0);

    /// <summary>Jendela aktif berganti. Datang lebih cepat daripada <see cref="Changed"/>, dan tidak menunggu daftar jendela tenang.</summary>
    public event Action? Switched;

    private void OnEvent(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != 0 || idChild != 0 || hwnd == 0) return;
        if (ev == EventForeground)
        {
            NoteForeground(hwnd);
            Switched?.Invoke();
        }
        if (!_debounce.IsEnabled) _debounce.Start();
    }

    private void NoteForeground(nint hwnd)
    {
        if (hwnd == 0) return;
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        if (Native.ClassName(hwnd) == "Shell_TrayWnd" || (pid == _ownPid && !IsAppWindow(hwnd, out _))) return;
        Foreground = hwnd;
    }

    public List<WindowInfo> Snapshot()
    {
        var found = new List<WindowInfo>();
        var alive = new HashSet<(nint, uint)>();
        Native.EnumWindows((hwnd, _) =>
        {
            if (!IsAppWindow(hwnd, out string title)) return true;
            Native.GetWindowThreadProcessId(hwnd, out uint pid);
            var id = (hwnd, pid);
            if (!_identities.TryGetValue(id, out var app))
            {
                app = Identify(hwnd, pid);
                if (app is null) return true;
                _identities[id] = app;
            }
            alive.Add(id);
            found.Add(new WindowInfo(hwnd, title, app.Key, app.Name, app.Target));
            return true;
        }, 0);
        foreach (var gone in _identities.Keys.Where(k => !alive.Contains(k)).ToList()) _identities.Remove(gone);
        return found;
    }

    /// <summary>Aturan yang sama dengan taskbar: terlihat, bukan jendela bantu, dan bukan milik jendela lain.</summary>
    private static bool IsAppWindow(nint hwnd, out string title)
    {
        title = "";
        if (!Native.IsWindowVisible(hwnd)) return false;
        long ex = Native.GetWindowLongPtrW(hwnd, Native.GWL_EXSTYLE);
        bool forced = (ex & Native.WS_EX_APPWINDOW) != 0;
        if (!forced && ((ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE)) != 0 || Native.GetWindow(hwnd, Native.GW_OWNER) != 0)) return false;
        const int cloaked = 14;
        if (Native.DwmGetWindowAttribute(hwnd, cloaked, out int hidden, 4) == 0 && hidden != 0) return false;
        if (Native.ClassName(hwnd) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow") return false;
        title = Native.Title(hwnd);
        return title.Length > 0;
    }

    /// <summary>Nama aplikasi pemilik jendela, seperti yang tertulis di dock.</summary>
    public static string? AppName(nint hwnd, uint pid) => Identify(hwnd, pid)?.Name;

    private static Identity? Identify(nint hwnd, uint pid)
    {
        // Aplikasi Store lama dibungkus ApplicationFrameHost; proses aslinya ada di jendela anak.
        if (Native.ClassName(hwnd) == "ApplicationFrameWindow")
        {
            uint inner = 0;
            Native.EnumChildWindows(hwnd, (child, _) =>
            {
                Native.GetWindowThreadProcessId(child, out uint p);
                if (p != pid) inner = p;
                return inner == 0;
            }, 0);
            if (inner == 0) return null; // belum siap, dicoba lagi pada perubahan berikutnya
            pid = inner;
        }

        const uint queryLimited = 0x1000;
        nint process = Native.OpenProcess(queryLimited, false, pid);
        if (process == 0) return null;
        try
        {
            if (StoreAppId(process) is { } id)
            {
                string target = AppKey.AppsFolder + id;
                return new(AppKey.FromAumid(id), ShellItems.DisplayName(target) ?? id, target);
            }

            int size = 1024;
            var path = new StringBuilder(size);
            if (!Native.QueryFullProcessImageNameW(process, 0, path, ref size)) return null;
            return new(AppKey.FromPath(path.ToString()), NameOf(path.ToString()), path.ToString());
        }
        finally { Native.CloseHandle(process); }
    }

    /// <summary>Null untuk aplikasi biasa (bukan dari Microsoft Store).</summary>
    private static string? StoreAppId(nint process)
    {
        try
        {
            int size = 256;
            var id = new StringBuilder(size);
            return Native.GetApplicationUserModelId(process, ref size, id) == 0 && id.Length > 0 ? id.ToString() : null;
        }
        catch (EntryPointNotFoundException) { return null; } // Wine, dipakai saat menguji di Linux
    }

    public static string NameOf(string path)
    {
        try
        {
            string? text = FileVersionInfo.GetVersionInfo(path).FileDescription;
            if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
        }
        catch (IOException) { }
        return Path.GetFileNameWithoutExtension(path);
    }

    public static void Activate(nint hwnd)
    {
        if (Native.IsIconic(hwnd)) Native.ShowWindowAsync(hwnd, Native.SW_RESTORE);
        if (!Native.SetForegroundWindow(hwnd)) Native.SwitchToThisWindow(hwnd, true);
    }

    public static void Minimize(nint hwnd) => Native.ShowWindowAsync(hwnd, Native.SW_MINIMIZE);

    public static void Close(nint hwnd) => Native.PostMessageW(hwnd, Native.WM_CLOSE, 0, 0);

    /// <summary>Jendela aktif memenuhi layar, jadi notch perlu menipis supaya tab browser tidak tertutup.</summary>
    public bool ForegroundIsMaximized() =>
        Foreground != 0 && (Native.GetWindowLongPtrW(Foreground, Native.GWL_STYLE) & Native.WS_MAXIMIZE) != 0;

    /// <summary>
    /// Apakah jendela aktif menempati area itu. Null saat yang aktif adalah menu Start atau
    /// semacamnya, supaya dock tidak berubah bentuk hanya karena menunya dibuka.
    /// </summary>
    public bool? ForegroundOverlaps(PixelRect zone)
    {
        if (Foreground == 0 || DesktopInFront) return false;
        if (!IsAppWindow(Foreground, out _)) return Native.IsWindowVisible(Foreground) ? null : false;
        return Native.GetWindowRect(Foreground, out var rect) && rect.ToPixelRect().Overlaps(zone);
    }

    private bool DesktopInFront =>
        Foreground != 0 && (Foreground == Native.GetDesktopWindow() || Foreground == Native.GetShellWindow() || Native.ClassName(Foreground) is "Progman" or "WorkerW");

    /// <summary>
    /// Area itu ditempati jendela aktif, atau jendela yang dimaksimalkan di belakangnya. Tanpa yang kedua,
    /// dock akan naik menutupi browser hanya karena ada jendela kecil di depannya.
    /// </summary>
    public bool? IsTaken(PixelRect area)
    {
        if (ForegroundOverlaps(area) is not false and var front) return front;
        bool taken = false;
        if (!DesktopInFront)
            Native.EnumWindows((hwnd, _) =>
            {
                taken = (Native.GetWindowLongPtrW(hwnd, Native.GWL_STYLE) & Native.WS_MAXIMIZE) != 0 && !Native.IsIconic(hwnd)
                    && IsAppWindow(hwnd, out string _) && Native.GetWindowRect(hwnd, out var rect) && rect.ToPixelRect().Overlaps(area);
                return !taken;
            }, 0);
        return taken;
    }

    /// <summary>Jendela aktif menutupi seluruh area itu, misalnya karena dimaksimalkan.</summary>
    public bool ForegroundCovers(PixelRect area) =>
        ForegroundOverlaps(area) == true && Native.GetWindowRect(Foreground, out var rect) && rect.ToPixelRect().Covers(area);

    public bool ForegroundIsFullscreen()
    {
        nint hwnd = Native.GetForegroundWindow();
        if (hwnd == 0 || hwnd == Native.GetDesktopWindow() || hwnd == Native.GetShellWindow() || !Native.GetWindowRect(hwnd, out var rect)) return false;
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == _ownPid) return false;
        bool maximized = DockLayout.IsMaximized(Native.GetWindowLongPtrW(hwnd, Native.GWL_STYLE));
        return DockLayout.IsFullscreen(rect.ToPixelRect(), Native.PrimaryMonitor().Screen, maximized, Native.ClassName(hwnd));
    }

    public void Dispose()
    {
        _debounce.Stop();
        foreach (nint hook in _hooks) Native.UnhookWinEvent(hook);
    }
}
