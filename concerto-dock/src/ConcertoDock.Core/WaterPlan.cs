using System.Globalization;

namespace ConcertoDock.Core;

public sealed record Drink(DateTime At, int Ml);

/// <summary>Target dan catatan minum. Yang disimpan hanya catatan hari ini.</summary>
public sealed class WaterPlan
{
    public static readonly int[] Goals = [1500, 2000, 2500, 3000], Glasses = [150, 200, 250, 330, 600], Intervals = [30, 60, 90, 120], Starts = [6, 7, 8, 9], Ends = [17, 19, 21, 23];

    /// <summary>Banyaknya jam yang digambar sebagai batang.</summary>
    public const int ShownHours = 8;

    private static readonly CultureInfo Indonesia = CultureInfo.GetCultureInfo("id-ID");

    public int Goal { get; set; } = 2000;

    /// <summary>Isi gelas atau botol untuk sekali catat, dalam ml.</summary>
    public int Glass { get; set; } = 200;

    public bool Remind { get; set; }

    /// <summary>Jarak antarpengingat, dalam menit.</summary>
    public int Every { get; set; } = 60;

    /// <summary>Jam aktif. Di luar itu tidak ada pengingat.</summary>
    public int From { get; set; } = 8;
    public int Until { get; set; } = 21;

    public bool Sound { get; set; }
    public List<Drink> Drinks { get; set; } = [];

    public int Today(DateTime now) => Drinks.Where(d => d.At.Date == now.Date).Sum(d => d.Ml);

    public bool Reached(DateTime now) => Today(now) >= Goal;

    /// <summary>Dibulatkan ke bawah, supaya tidak tertulis 100% sebelum targetnya benar-benar tercapai.</summary>
    public int Percent(DateTime now) => Today(now) * 100 / Goal;

    public void Add(DateTime now)
    {
        Drinks.RemoveAll(d => d.At.Date != now.Date);
        Drinks.Add(new(now, Glass));
    }

    /// <summary>Membatalkan catatan terakhir hari ini.</summary>
    public bool Undo(DateTime now)
    {
        int last = Drinks.FindLastIndex(d => d.At.Date == now.Date);
        if (last >= 0) Drinks.RemoveAt(last);
        return last >= 0;
    }

    /// <summary>Jumlah minum tiap jam. Dimulai dari awal jam aktif, lalu bergeser supaya jam sekarang selalu terlihat.</summary>
    public (int First, int[] Ml) Hours(DateTime now)
    {
        int first = Math.Min(Math.Max(now.Hour - ShownHours + 1, Math.Min(From, now.Hour)), 24 - ShownHours);
        var hours = new int[ShownHours];
        foreach (var drink in Drinks.Where(d => d.At.Date == now.Date && d.At.Hour >= first && d.At.Hour < first + ShownHours)) hours[drink.At.Hour - first] += drink.Ml;
        return (first, hours);
    }

    public static string Liters(int ml) => (ml / 1000.0).ToString("0.##", Indonesia) + " L";

    /// <summary>Nilai yang tidak dikenal dikembalikan ke bawaannya, misalnya kalau file pengaturannya diubah dengan tangan.</summary>
    internal void Clean()
    {
        var usual = new WaterPlan();
        if (!Goals.Contains(Goal)) Goal = usual.Goal;
        if (!Glasses.Contains(Glass)) Glass = usual.Glass;
        if (!Intervals.Contains(Every)) Every = usual.Every;
        if (!Starts.Contains(From)) From = usual.From;
        if (!Ends.Contains(Until)) Until = usual.Until;
        Drinks = (Drinks ?? []).Where(d => d is { Ml: > 0 and <= 5000 }).ToList();
    }
}

/// <summary>Menentukan kapan mengingatkan minum. Hitungannya dimulai lagi setiap kali minum dicatat atau pengingatnya muncul.</summary>
public sealed class DrinkReminder
{
    public static readonly TimeSpan SnoozeTime = TimeSpan.FromMinutes(10);

    private DateTime? _since, _snoozed;

    public void Restart(DateTime now) => (_since, _snoozed) = (now, null);

    public void Snooze(DateTime now) => _snoozed = now + SnoozeTime;

    /// <summary>Pengingat berikutnya, selalu di dalam jam aktif. Null kalau pengingatnya mati.</summary>
    public DateTime? Next(DateTime now, WaterPlan plan)
    {
        if (!plan.Remind || _since is not { } since) return null;
        var due = _snoozed ?? since.AddMinutes(plan.Every);
        if (due < now) due = now;
        if (due.Hour >= plan.Until || (due.Date == now.Date && plan.Reached(now))) return due.Date.AddDays(1).AddHours(plan.From);
        return due.Hour < plan.From ? due.Date.AddHours(plan.From) : due;
    }

    /// <summary>True tepat sekali saat waktunya mengingatkan. Selama belum bisa tampil, pengingatnya menunggu.</summary>
    public bool Tick(DateTime now, WaterPlan plan, bool canShow)
    {
        if (!plan.Remind) { (_since, _snoozed) = (null, null); return false; }
        if (_since is null) Restart(now);
        if (!canShow || Next(now, plan) > now) return false;
        Restart(now);
        return true;
    }
}
