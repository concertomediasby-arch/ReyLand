namespace ConcertoDock.Core;

/// <summary>
/// Mengatur "intip taskbar": taskbar Windows ditampilkan sebentar (misalnya untuk membuka ikon tray),
/// lalu disembunyikan lagi setelah tidak disentuh beberapa saat.
/// </summary>
public sealed class PeekTimer(TimeSpan idle)
{
    private DateTime? _until;

    public bool IsActive => _until is not null;

    public void Start(DateTime now) => _until = now + idle;

    /// <summary>Mengembalikan true tepat sekali, saat intipan berakhir.</summary>
    public bool Tick(DateTime now, bool inUse)
    {
        if (_until is null) return false;
        if (inUse) { _until = now + idle; return false; }
        if (now < _until) return false;
        _until = null;
        return true;
    }

    public void Cancel() => _until = null;
}
