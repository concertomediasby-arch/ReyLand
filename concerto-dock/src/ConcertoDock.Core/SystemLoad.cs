namespace ConcertoDock.Core;

/// <summary>Pemakaian CPU dari dua kali baca waktu sistem, dan kata singkat untuk tingkatnya.</summary>
public sealed class CpuMeter
{
    private long _idle, _total;

    /// <param name="kernel">Waktu kernel dari Windows sudah termasuk waktu diam (idle).</param>
    public int Read(long idle, long kernel, long user)
    {
        long total = kernel + user, spent = total - _total, resting = idle - _idle;
        bool first = _total == 0;
        (_idle, _total) = (idle, total);
        return first || spent <= 0 ? 0 : (int)Math.Clamp(Math.Round(100.0 * (spent - resting) / spent), 0, 100);
    }
}

public static class LoadLevel
{
    public static string OfCpu(int percent) => percent switch { < 25 => "Santai", < 55 => "Sedang", < 85 => "Sibuk", _ => "Berat" };
    public static string OfRam(int percent) => percent switch { < 50 => "Longgar", < 80 => "Sedang", _ => "Penuh" };
}
