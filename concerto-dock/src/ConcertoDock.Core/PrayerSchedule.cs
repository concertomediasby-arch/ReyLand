namespace ConcertoDock.Core;

/// <summary>Sesuai urutan waktunya dalam sehari.</summary>
public enum Prayer { Imsak, Subuh, Terbit, Duha, Zuhur, Asar, Magrib, Isya }

/// <param name="Time">Dalam zona waktu kotanya.</param>
public readonly record struct PrayerTime(Prayer Prayer, DateTimeOffset Time);

/// <summary>Jadwal salat satu kota, dihitung dari letak matahari dengan kriteria Kemenag. Tidak butuh internet.</summary>
public sealed class PrayerSchedule(City city)
{
    public static readonly Prayer[] Daily = [Prayer.Subuh, Prayer.Zuhur, Prayer.Asar, Prayer.Magrib, Prayer.Isya];

    /// <summary>Selama ini notch menulis "Waktunya ...", baru setelah itu menghitung mundur ke salat berikutnya.</summary>
    private static readonly TimeSpan JustNow = TimeSpan.FromMinutes(10);

    private readonly TimeSpan _zone = TimeSpan.FromHours(city.Zone);
    private readonly Dictionary<DateOnly, DateTimeOffset[]> _days = [];

    public City City => city;

    /// <summary>Delapan waktu dalam sehari, dengan urutan <see cref="Prayer"/>.</summary>
    public DateTimeOffset[] Day(DateOnly date)
    {
        if (_days.TryGetValue(date, out var day)) return day;
        if (_days.Count > 3) _days.Clear();
        var midnight = new DateTimeOffset(date, TimeOnly.MinValue, _zone);
        return _days[date] = [.. PrayerMath.Minutes(city, date).Select(m => midnight.AddMinutes(m))];
    }

    /// <summary>Salat terakhir yang waktunya sudah masuk.</summary>
    public PrayerTime Last(DateTimeOffset now) => Around(now).Last(p => p.Time <= now);

    public PrayerTime Next(DateTimeOffset now) => Around(now).First(p => p.Time > now);

    /// <summary>Salat yang ditonjolkan: yang baru saja masuk waktunya, atau yang berikutnya.</summary>
    public PrayerTime Focus(DateTimeOffset now) => IsTime(now) ? Last(now) : Next(now);

    public bool IsTime(DateTimeOffset now) => now - Last(now).Time < JustNow;

    /// <summary>Bagian waktu yang sudah lewat di antara dua salat.</summary>
    public double Progress(DateTimeOffset now)
    {
        var (last, next) = (Last(now).Time, Next(now).Time);
        return (now - last) / (next - last);
    }

    /// <summary>
    /// Salat yang waktunya masuk sejak detik sebelumnya, atau yang tinggal <paramref name="lead"/> menit lagi.
    /// Yang terlewat selama laptop tidur tidak dikabarkan lagi.
    /// </summary>
    public PrayerTime? Due(DateTimeOffset before, DateTimeOffset now, int lead)
    {
        foreach (var prayer in Around(now))
        {
            if (Passed(prayer.Time) || (lead > 0 && Passed(prayer.Time.AddMinutes(-lead)))) return prayer;
        }
        return null;

        bool Passed(DateTimeOffset time) => before < time && time <= now && now - time < TimeSpan.FromMinutes(1);
    }

    /// <summary>"52 menit lagi" atau "2 jam 5 menit lagi", dibulatkan ke atas supaya tidak pernah menulis 0 menit.</summary>
    public static string Left(TimeSpan left)
    {
        int minutes = Math.Max(1, (int)Math.Ceiling(left.TotalMinutes));
        var (hours, rest) = (minutes / 60, minutes % 60);
        return (hours, rest) switch
        {
            (0, _) => $"{rest} menit lagi",
            (_, 0) => $"{hours} jam lagi",
            _ => $"{hours} jam {rest} menit lagi",
        };
    }

    private IEnumerable<PrayerTime> Around(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.ToOffset(_zone).DateTime);
        for (int i = -1; i <= 1; i++)
        {
            var day = Day(today.AddDays(i));
            foreach (var prayer in Daily) yield return new(prayer, day[(int)prayer]);
        }
    }
}

/// <summary>
/// Kriteria Kemenag: Subuh saat matahari 20° di bawah ufuk, Isya 18°, Duha 4,5° di atasnya, dan Asar saat bayangan sama panjang dengan bendanya.
/// Terbit dan Magrib memakai 1° di bawah ufuk, atau 2° untuk dataran tinggi. Angka 2° ini tidak tertulis di aturannya; didapat dari
/// mencocokkan hasil hitungan dengan jadwal resmi Bogor, Bandung, Wonosobo, Batu, dan Bukittinggi.
/// </summary>
internal static class PrayerMath
{
    /// <summary>Pengaman (ihtiyat) yang ditambahkan Kemenag sebelum dibulatkan ke menit.</summary>
    private const double Safety = 2;

    /// <summary>Lama setengah piringan matahari melewati titik tertingginya, dalam menit.</summary>
    private const double HalfDisc = 16.0 / 15;

    /// <summary>Menit sejak tengah malam waktu setempat, dengan urutan <see cref="Prayer"/>.</summary>
    internal static double[] Minutes(City city, DateOnly date)
    {
        double horizon = city.Highland ? -2 : -1;
        double start = date.DayNumber + 1721425.5 - city.Zone / 24.0; // hari Julian pada tengah malam setempat

        double subuh = Math.Ceiling(At(_ => -20, -1) + Safety);
        return
        [
            subuh - 10,
            subuh,
            Math.Floor(At(_ => horizon, -1) - Safety),
            Math.Ceiling(At(_ => 4.5, -1) + Safety),
            Math.Ceiling(At(null, 0) + HalfDisc + Safety),
            Math.Ceiling(At(declination => Degrees(Math.Atan(1 / (1 + Math.Tan(Math.Abs(Radians(city.Latitude) - declination))))), 1) + Safety),
            Math.Ceiling(At(_ => horizon, 1) + Safety),
            Math.Ceiling(At(_ => -18, 1) + Safety),
        ];

        // Letak matahari dihitung ulang pada jam yang ditemukan, sampai jamnya tidak berubah lagi.
        double At(Func<double, double>? altitude, int side)
        {
            double hour = 12;
            for (int i = 0; i < 4; i++)
            {
                var (declination, equation) = Sun(start + hour / 24);
                double noon = 12 + city.Zone - city.Longitude / 15 - equation / 60;
                hour = altitude is null ? noon : noon + side * HourAngle(altitude(declination), declination) / 15;
            }
            return hour * 60;
        }

        double HourAngle(double altitude, double declination)
        {
            double latitude = Radians(city.Latitude);
            double cos = (Math.Sin(Radians(altitude)) - Math.Sin(latitude) * Math.Sin(declination)) / (Math.Cos(latitude) * Math.Cos(declination));
            return Degrees(Math.Acos(Math.Clamp(cos, -1, 1)));
        }
    }

    /// <summary>Deklinasi matahari (radian) dan perata waktu (menit), memakai rumus NOAA.</summary>
    private static (double Declination, double Equation) Sun(double julianDay)
    {
        double t = (julianDay - 2451545) / 36525;
        double mean = Radians((280.46646 + t * (36000.76983 + t * 0.0003032)) % 360);
        double anomaly = Radians(357.52911 + t * (35999.05029 - 0.0001537 * t));
        double eccentricity = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);
        double center = Math.Sin(anomaly) * (1.914602 - t * (0.004817 + 0.000014 * t)) + Math.Sin(2 * anomaly) * (0.019993 - 0.000101 * t) + Math.Sin(3 * anomaly) * 0.000289;
        double node = Radians(125.04 - 1934.136 * t);
        double longitude = mean + Radians(center - 0.00569 - 0.00478 * Math.Sin(node));
        double tilt = Radians(23 + (26 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60) / 60 + 0.00256 * Math.Cos(node));
        double y = Math.Pow(Math.Tan(tilt / 2), 2);
        double equation = y * Math.Sin(2 * mean) - 2 * eccentricity * Math.Sin(anomaly) + 4 * eccentricity * y * Math.Sin(anomaly) * Math.Cos(2 * mean)
            - 0.5 * y * y * Math.Sin(4 * mean) - 1.25 * eccentricity * eccentricity * Math.Sin(2 * anomaly);
        return (Math.Asin(Math.Sin(tilt) * Math.Sin(longitude)), 4 * Degrees(equation));
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;
    private static double Degrees(double radians) => radians * 180 / Math.PI;
}
