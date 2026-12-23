namespace ConcertoDock.Core;

/// <summary>
/// Kapan halaman notch berganti sendiri. Klik, scroll, dan ketikan mengulang hitungannya. Gerakan kursor hanya
/// menahannya sebentar, supaya halaman tidak berganti tepat saat sebuah tombol mau diklik.
/// </summary>
public sealed class PageTurn
{
    /// <summary>Pilihan jeda dalam detik. 0 berarti tidak berganti sendiri.</summary>
    public static readonly IReadOnlyList<int> Choices = [0, 5, 8, 15];

    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1.5);
    private DateTime _since, _moved;

    public void Restart(DateTime now) => _since = now;

    public void Moved(DateTime now) => _moved = now;

    /// <summary>Sisa waktu sampai halaman berganti. Nol atau kurang berarti sekarang.</summary>
    public TimeSpan Left(DateTime now, int seconds)
    {
        var page = _since.AddSeconds(seconds) - now;
        var hand = _moved + Settle - now;
        return page > hand ? page : hand;
    }
}
