namespace ConcertoDock.Core;

public enum FocusPhase { Focus, ShortBreak, LongBreak }

/// <summary>Lama tiap fase dalam menit, dipilih di Pengaturan.</summary>
public sealed record FocusLengths(int Focus = 25, int ShortBreak = 5, int LongBreak = 15)
{
    public TimeSpan Of(FocusPhase phase) => TimeSpan.FromMinutes(Math.Clamp(phase switch
    {
        FocusPhase.Focus => Focus,
        FocusPhase.ShortBreak => ShortBreak,
        _ => LongBreak,
    }, 1, 180));
}

/// <summary>Timer Pomodoro. Waktu dihitung dari jam, bukan dari jumlah detak, jadi tetap tepat setelah laptop tidur.</summary>
public sealed class FocusTimer
{
    public const int RoundsPerLongBreak = 4;

    private FocusLengths _lengths;
    private DateTime _endsAt;
    private TimeSpan _left;
    private DateOnly _day;

    public FocusTimer(FocusLengths? lengths = null)
    {
        _lengths = lengths ?? new();
        Total = _left = _lengths.Of(Phase);
    }

    public FocusPhase Phase { get; private set; }
    public bool Running { get; private set; }
    public int DoneToday { get; private set; }

    /// <summary>Lama penuh fase yang sedang dipilih.</summary>
    public TimeSpan Total { get; private set; }

    /// <summary>Timer yang sudah berjalan atau dijeda tidak diubah; lama barunya dipakai mulai fase berikutnya.</summary>
    public void SetLengths(FocusLengths lengths)
    {
        _lengths = lengths;
        if (!Running && _left == Total) Select(Phase);
    }

    public TimeSpan Remaining(DateTime now)
    {
        var left = Running ? _endsAt - now : _left;
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    /// <summary>Bagian waktu yang sudah berjalan, 0 sampai 1.</summary>
    public double Progress(DateTime now) => 1 - Remaining(now) / Total;

    public void Toggle(DateTime now)
    {
        if (Running) _left = Remaining(now);
        else _endsAt = now + _left;
        Running = !Running;
    }

    public void Select(FocusPhase phase)
    {
        Phase = phase;
        Running = false;
        Total = _left = _lengths.Of(phase);
    }

    /// <summary>True tepat sekali saat fase selesai. Fase berikutnya disiapkan, tapi tidak langsung berjalan.</summary>
    public bool Tick(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        if (_day != today) (_day, DoneToday) = (today, 0);
        if (!Running || now < _endsAt) return false;
        if (Phase == FocusPhase.Focus)
        {
            DoneToday++;
            Select(DoneToday % RoundsPerLongBreak == 0 ? FocusPhase.LongBreak : FocusPhase.ShortBreak);
        }
        else Select(FocusPhase.Focus);
        return true;
    }
}
