namespace ConcertoDock.Core;

/// <summary>
/// Gerak pegas seperti di macOS. Kecepatannya ikut diingat, jadi kalau tujuannya berganti di tengah jalan,
/// geraknya berbelok dengan mulus dan tidak mulai lagi dari diam.
/// </summary>
public struct Spring(double value)
{
    private const double Slice = 1 / 240.0;

    public double Value { get; private set; } = value;
    public double Speed { get; private set; }

    /// <summary>Mengembalikan true kalau sudah berhenti tepat di tujuan.</summary>
    /// <param name="response">Kira-kira lama geraknya, dalam detik.</param>
    /// <param name="damping">1 berhenti tanpa memantul; makin kecil makin memantul.</param>
    /// <param name="near">Jarak yang sudah dianggap sampai.</param>
    public bool Step(double target, double seconds, double response, double damping, double near)
    {
        double pull = Math.Pow(2 * Math.PI / response, 2), drag = 4 * Math.PI * damping / response;
        // Langkah kecil dan tetap, supaya hasilnya sama di layar 60 maupun 144 Hz.
        for (double left = seconds; left > 1e-9; left -= Slice)
        {
            double step = Math.Min(left, Slice);
            Speed += (pull * (target - Value) - drag * Speed) * step;
            Value += Speed * step;
        }
        if (Math.Abs(target - Value) > near || Math.Abs(Speed) > near * 20) return false;
        (Value, Speed) = (target, 0);
        return true;
    }
}
