namespace ConcertoDock.Core;

/// <summary>
/// Naik dan turunnya dock yang areanya ditempati jendela: naik setelah kursor berhenti sebentar di tepi
/// bawah layar, turun lagi setelah ditinggalkan. Jedanya mencegah dock bergerak hanya karena kursor lewat.
/// Bar ikon di notch memakai aturan yang sama.
/// </summary>
public sealed class DockReveal(TimeSpan rise, TimeSpan leave, bool up = true)
{
    private DateTime? _since;

    public bool IsUp { get; private set; } = up;

    /// <summary>Mengembalikan true selama kursor masih perlu dipantau.</summary>
    /// <param name="covered">Area dock ditempati jendela. Kalau kosong, dock selalu tampil.</param>
    /// <param name="near">Kursor di tepi bawah saat dock turun, atau di dock saat dock naik.</param>
    public bool Step(DateTime now, bool covered, bool near)
    {
        if (!covered) (IsUp, _since) = (true, null);
        else if (near == IsUp) _since = null;
        else if (now - (_since ??= now) >= (IsUp ? leave : rise)) (IsUp, _since) = (near, null);
        return covered && (IsUp || _since is not null);
    }
}
