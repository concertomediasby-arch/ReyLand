namespace ConcertoDock.Core;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

    private static double Linear(byte v)
    {
        double c = v / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    public static double Contrast(Rgb a, Rgb b)
    {
        double hi = Math.Max(a.Luminance, b.Luminance), lo = Math.Min(a.Luminance, b.Luminance);
        return (hi + 0.05) / (lo + 0.05);
    }

    /// <summary>Warna aksen Windows bisa terlalu mirip latar; geser ke terang/gelap sampai terbaca.</summary>
    public static Rgb Readable(Rgb color, Rgb background, double minimum = 3)
    {
        byte target = background.Luminance < 0.18 ? (byte)255 : (byte)0;
        for (int step = 0; step < 20 && Contrast(color, background) < minimum; step++)
            color = new(Mix(color.R), Mix(color.G), Mix(color.B));
        return color;

        byte Mix(byte v) => (byte)Math.Round(v + (target - v) * 0.12);
    }
}
