namespace ConcertoDock.Core;

public static class MonthGrid
{
    public readonly record struct Cell(DateOnly Date, bool InMonth);

    /// <summary>Hari-hari satu bulan dalam minggu utuh, dimulai dari Senin.</summary>
    public static IReadOnlyList<Cell> Build(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        int before = ((int)first.DayOfWeek + 6) % 7;
        int rows = (before + DateTime.DaysInMonth(year, month) + 6) / 7;
        return Enumerable.Range(0, rows * 7)
            .Select(i => first.AddDays(i - before))
            .Select(d => new Cell(d, d.Month == month)).ToList();
    }
}
