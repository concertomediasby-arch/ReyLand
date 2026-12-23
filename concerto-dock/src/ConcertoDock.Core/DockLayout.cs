namespace ConcertoDock.Core;

public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public bool Covers(PixelRect other) =>
        Left <= other.Left && Top <= other.Top && Right >= other.Right && Bottom >= other.Bottom;
}

public static class DockLayout
{
    public const double Height = 46;
    public const double MaxCell = 42;
    public const double MinCell = 28;
    private const double EdgeGap = 6;

    /// <summary>Lebar tiap ikon: mengecil saat aplikasinya banyak supaya dock tetap muat di layar.</summary>
    public static double CellSize(int count, double available) =>
        count <= 0 ? MaxCell : Math.Clamp(Math.Floor(available / count), MinCell, MaxCell);

    /// <summary>
    /// Posisi dock dalam piksel. Kalau taskbar Windows digantikan, dock duduk di tengah ruang bekas
    /// taskbar, sehingga jendela yang dimaksimalkan tidak tertutup. Kalau tidak, dock di atas taskbar.
    /// </summary>
    public static (int X, int Y) Place(PixelRect screen, PixelRect work, int width, int height, double scale, bool replacing)
    {
        int x = screen.Left + (screen.Width - width) / 2;
        int gap = (int)Math.Round(EdgeGap * scale);
        int band = screen.Bottom - work.Bottom;
        int y = !replacing ? work.Bottom - height - gap
            : band >= height ? work.Bottom + (band - height) / 2
            : screen.Bottom - height - gap;
        return (x, y);
    }

    /// <summary>Jendela biasa yang dimaksimalkan bukan layar penuh, walau ukurannya bisa menutupi monitor.</summary>
    public static bool IsFullscreen(PixelRect window, PixelRect screen, bool maximizedWithCaption, string className) =>
        !maximizedWithCaption
        && className is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow")
        && window.Covers(screen);
}
