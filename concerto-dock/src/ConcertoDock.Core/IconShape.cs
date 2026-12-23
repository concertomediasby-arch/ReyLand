namespace ConcertoDock.Core;

/// <summary>Membaca bentuk ikon aplikasi, supaya semua ikon di dock bisa dibuat kotak membulat yang seragam.</summary>
public static class IconShape
{
    private const int Solid = 200, Visible = 24;

    /// <summary>Bagian gambar yang berisi, tanpa pinggiran transparannya.</summary>
    public static PixelRect Content(ReadOnlySpan<int> bgra, int width, int height)
    {
        int left = width, top = height, right = 0, bottom = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if ((bgra[y * width + x] >>> 24) >= Visible)
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
        return right > left ? new(left, top, right, bottom) : new(0, 0, width, height);
    }

    /// <summary>True kalau ikonnya sudah berupa kotak penuh, jadi tidak perlu diberi alas lagi.</summary>
    public static bool FillsSquare(ReadOnlySpan<int> bgra, int width, PixelRect content)
    {
        if (Math.Abs(content.Width - content.Height) > content.Width * 0.06) return false;
        foreach (var (x, y) in (ReadOnlySpan<(double, double)>)[(.1, .1), (.9, .1), (.1, .9), (.9, .9), (.04, .5), (.96, .5), (.5, .04), (.5, .96)])
        {
            int px = content.Left + (int)(x * content.Width), py = content.Top + (int)(y * content.Height);
            if ((bgra[py * width + px] >>> 24) < Solid) return false;
        }
        return true;
    }
}
