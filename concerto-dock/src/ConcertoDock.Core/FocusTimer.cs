namespace ConcertoDock.Core;

public enum FocusPhase { Focus, ShortBreak, LongBreak }

/// <summary>Timer Pomodoro. Waktu dihitung dari jam, bukan dari jumlah detak, jadi tetap tepat setelah laptop tidur.</summary>
public sealed class FocusTimer
{
    public const int RoundsPerLongBreak = 4;

    private DateTime _endsAt;
    private TimeSpan _left = LengthOf(FocusPhase.Focus);
    private DateOnly _day;

    public FocusPhase Phase { get; private set; }
    public bool Running { get; private set; }
    public int DoneToday { get; private set; }

    public static TimeSpan LengthOf(FocusPhase phase) => TimeSpan.FromMinutes(phase switch
    {
        FocusPhase.Focus => 25,
        FocusPhase.ShortBreak => 5,
        _ => 15,
    });

    public TimeSpan Remaining(DateTime now)
    {
        var left = Running ? _endsAt - now : _left;
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    /// <summary>Bagian waktu yang sudah berjalan, 0 sampai 1.</summary>
    public double Progress(DateTime now) => 1 - Remaining(now) / LengthOf(Phase);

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
        _left = LengthOf(phase);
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
