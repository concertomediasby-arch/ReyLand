namespace ConcertoDock.Core;

public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public bool Covers(PixelRect other) =>
        Left <= other.Left && Top <= other.Top && Right >= other.Right && Bottom >= other.Bottom;

    public bool Overlaps(PixelRect other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
}

/// <summary>Ukuran dock. Cell = lebar satu ikon termasuk jaraknya, Pad = jarak itu.</summary>
public readonly record struct DockShape(double Cell, double Pad, double Height, double Radius)
{
    /// <summary>Muat di ruang bekas taskbar, dipakai saat ada jendela di area dock.</summary>
    public static readonly DockShape Small = new(42, 8, 46, 15);

    /// <summary>Bentuk penuh, bersama baris modul di atasnya.</summary>
    public static readonly DockShape Big = new(56, 10, 76, 26);

    /// <param name="size">0 = kecil, 1 = besar.</param>
    public static DockShape Between(double size)
    {
        return new(Mix(Small.Cell, Big.Cell), Mix(Small.Pad, Big.Pad), Mix(Small.Height, Big.Height), Mix(Small.Radius, Big.Radius));

        double Mix(double a, double b) => a + (b - a) * size;
    }
}

public static class DockLayout
{
    public const double ModuleHeight = 84, ModuleGap = 10, BigGap = 8;
    public const double MinCell = 28;
    private const double EdgeGap = 6;

    /// <summary>Tinggi seluruh dock besar dari tepi bawah, termasuk baris modul.</summary>
    public static double BigHeight(bool modules) =>
        BigGap + DockShape.Big.Height + (modules ? ModuleGap + ModuleHeight : 0);

    /// <summary>Lebar tiap ikon: mengecil saat aplikasinya banyak supaya dock tetap muat di layar.</summary>
    public static double CellSize(int count, double available, double max) =>
        count <= 0 ? max : Math.Clamp(Math.Floor(available / count), MinCell, max);

    /// <summary>
    /// Garis bawah dock dalam piksel, dan jarak dock kecil dari garis itu. Kalau taskbar Windows
    /// digantikan, dock kecil duduk di tengah ruang bekas taskbar, sehingga jendela yang
    /// dimaksimalkan tidak tertutup. Kalau tidak, dock berdiri di atas taskbar.
    /// </summary>
    public static (int Bottom, double SmallGap) Anchor(PixelRect screen, PixelRect work, double scale, bool replacing)
    {
        if (!replacing) return (work.Bottom, EdgeGap);
        double band = (screen.Bottom - work.Bottom) / scale;
        return (screen.Bottom, band >= DockShape.Small.Height ? (band - DockShape.Small.Height) / 2 : EdgeGap);
    }

    /// <summary>
    /// Dimaksimalkan, bukan layar penuh. Browser yang layar penuh kadang masih membawa tanda maksimal tapi bingkainya
    /// dilepas; sebaliknya, aplikasi yang menggambar judulnya sendiri tidak punya bingkai tapi bertanda popup.
    /// </summary>
    public static bool IsMaximized(long style)
    {
        const long maximize = 0x01000000, caption = 0x00C00000, sizable = 0x00040000, popup = 0x80000000;
        return (style & maximize) != 0 && ((style & caption) == caption || (style & (sizable | popup)) != 0);
    }

    /// <summary>Jendela biasa yang dimaksimalkan bukan layar penuh, walau ukurannya bisa menutupi monitor.</summary>
    public static bool IsFullscreen(PixelRect window, PixelRect screen, bool maximized, string className) =>
        !maximized
        && className is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow")
        && window.Covers(screen);
}
