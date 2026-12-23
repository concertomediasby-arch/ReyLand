using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using ConcertoDock.Interop;

namespace ConcertoDock.Services;

/// <summary>
/// Menjaga widget tepat di atas desktop dan di bawah semua jendela lain. Saat pengguna menekan Win + D, Windows
/// mengangkat desktopnya ke atas jendela-jendela itu, jadi widget ikut diangkat supaya tidak tertutup.
/// </summary>
internal sealed class DesktopLayer : IDisposable
{
    private const uint OrderOnly = Native.SWP_NOSIZE | Native.SWP_NOMOVE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER;

    private readonly List<nint> _windows = [];

    /// <summary>Jendela tak terlihat di dasar tumpukan. Desktop yang berada di atasnya berarti sedang diangkat.</summary>
    private readonly HwndSource _floor;

    private readonly DispatcherTimer _followUp = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private int _checksLeft;
    private nint _host, _held;
    private bool _raised, _ordering;

    public DesktopLayer()
    {
        const int popup = unchecked((int)0x80000000);
        _floor = new(new HwndSourceParameters("Concerto Dock: dasar desktop", 0, 0)
        {
            WindowStyle = popup, ExtendedWindowStyle = (int)(Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE),
        });
        Order(_floor.Handle, Native.HWND_BOTTOM);
        _floor.AddHook(KeepOrder);
        _followUp.Tick += (_, _) =>
        {
            if (--_checksLeft <= 0) _followUp.Stop();
            Sync();
        };
    }

    public void Add(nint window)
    {
        // WPF memberi jendela tanpa tombol taskbar sebuah pemilik tersembunyi. Windows menahan jendela di atas pemiliknya,
        // jadi tanpa ini widget tidak bisa turun ke bawah aplikasi yang sudah terbuka lebih dulu.
        Native.SetWindowLongPtrW(window, Native.GWLP_HWNDPARENT, 0);
        HwndSource.FromHwnd(window)!.AddHook(KeepOrder);
        _windows.Add(window);
        Settle(window);
    }

    public void Remove(nint window) => _windows.Remove(window);

    /// <summary>Widget yang sedang diseret berada di atas semuanya sampai dilepas lagi.</summary>
    public void Hold(nint window)
    {
        _held = window;
        Order(window, Native.HWND_TOPMOST);
    }

    public void Release()
    {
        if (_held == 0) return;
        nint window = _held;
        _held = 0;
        Order(window, Native.HWND_NOTOPMOST);
        Settle(window);
    }

    /// <summary>
    /// Jendela aktif berganti. Windows baru mengangkat desktopnya sesaat setelah itu tanpa mengabari, jadi urutannya
    /// diperiksa beberapa kali lagi dalam sedetik supaya widget tidak sempat hilang.
    /// </summary>
    public void Watch()
    {
        if (_windows.Count == 0) return;
        Sync();
        _checksLeft = 12;
        _followUp.Start();
    }

    /// <summary>Menaruh widget di sisi yang benar dari desktop. Dipanggil juga tiap detik untuk berjaga-jaga.</summary>
    public void Sync()
    {
        if (_windows.Count == 0) return;
        nint host = FindHost();
        _raised = host != 0 && Native.IsWindowVisible(host) && IsAbove(host, _floor.Handle);
        foreach (nint window in _windows)
            if (window != _held && (_raised ? IsAbove(host, window) : CoversOthers(window))) Settle(window);
    }

    private void Settle(nint window)
    {
        if (_raised)
        {
            // Dua langkah ini menaruh jendela di atas semua jendela biasa, tapi tetap di bawah notch dan dock.
            Order(window, Native.HWND_TOPMOST);
            Order(window, Native.HWND_NOTOPMOST);
        }
        else Order(window, Native.HWND_BOTTOM);
    }

    private void Order(nint window, nint after)
    {
        _ordering = true;
        Native.SetWindowPos(window, after, 0, 0, 0, 0, OrderOnly);
        _ordering = false;
    }

    /// <summary>Windows menaikkan jendela yang diklik atau dipindah; di sini urutannya dipertahankan.</summary>
    private nint KeepOrder(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        if (msg != Native.WM_WINDOWPOSCHANGING || _ordering) return 0;
        var change = Marshal.PtrToStructure<Native.WINDOWPOS>(l);
        change.Flags |= Native.SWP_NOZORDER;
        Marshal.StructureToPtr(change, l, false);
        return 0;
    }

    /// <summary>Jendela yang memuat ikon desktop: Progman, atau WorkerW di sebagian versi Windows.</summary>
    private nint FindHost()
    {
        const string icons = "SHELLDLL_DefView";
        if (_host != 0 && Native.FindWindowExW(_host, 0, icons, null) != 0) return _host;
        nint found = 0;
        Native.EnumWindows((window, _) =>
        {
            if (Native.ClassName(window) is "Progman" or "WorkerW" && Native.FindWindowExW(window, 0, icons, null) != 0) found = window;
            return found == 0;
        }, 0);
        return _host = found;
    }

    private static bool IsAbove(nint upper, nint lower) => Below(upper).Contains(lower);

    /// <summary>Ada jendela aplikasi di bawah widget, misalnya karena desktopnya baru saja diturunkan lagi.</summary>
    private bool CoversOthers(nint widget) => Below(widget).Any(window =>
        !_windows.Contains(window) && Native.IsWindowVisible(window) && !Native.IsIconic(window) && Native.ClassName(window) is not ("Progman" or "WorkerW"));

    private static IEnumerable<nint> Below(nint window)
    {
        // Batasnya berjaga-jaga kalau urutannya berubah terus selagi ditelusuri.
        for (int i = 0; i < 5000; i++)
        {
            window = Native.GetWindow(window, Native.GW_HWNDNEXT);
            if (window == 0) yield break;
            yield return window;
        }
    }

    public void Dispose()
    {
        _followUp.Stop();
        _floor.Dispose();
    }
}
