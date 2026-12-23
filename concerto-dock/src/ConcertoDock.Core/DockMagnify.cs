namespace ConcertoDock.Core;

/// <summary>
/// Pembesaran ikon dock mengikuti kursor. Barisnya ikut digeser supaya titik di bawah kursor tetap
/// di tempat; tanpa itu, ikon yang membesar bisa bukan ikon yang akan terklik.
/// </summary>
public static class DockMagnify
{
    public const double Max = 1.4;
    public static double MaxOf(MagnifyLevel level) => level switch
    {
        MagnifyLevel.Mati => 1,
        MagnifyLevel.Kecil => 1.2,
        MagnifyLevel.Besar => 1.6,
        _ => Max,
    };

    public const double Radius = 110;

    public readonly record struct Slot(double Width, bool Grows = true);

    public static double Falloff(double distance) =>
        distance >= Radius ? 0 : (Math.Cos(Math.PI * distance / Radius) + 1) / 2;

    /// <param name="mouse">Posisi kursor dari tepi kiri baris dalam ukuran normal.</param>
    /// <param name="strength">0 = ukuran normal, 1 = pembesaran penuh.</param>
    public static (double[] Scales, double Offset) Layout(IReadOnlyList<Slot> slots, double mouse, double strength, double max = Max)
    {
        double total = slots.Sum(s => s.Width);
        mouse = Math.Clamp(mouse, 0, total);
        var scales = new double[slots.Count];
        double left = 0, grownLeft = 0, grownMouse = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            var (width, grows) = slots[i];
            scales[i] = grows ? 1 + (max - 1) * Falloff(Math.Abs(mouse - left - width / 2)) * strength : 1;
            if (mouse >= left && mouse <= left + width) grownMouse = grownLeft + (mouse - left) * scales[i];
            left += width;
            grownLeft += width * scales[i];
        }
        return (scales, mouse - (grownMouse - (grownLeft - total) / 2));
    }
}
