using System.Globalization;
using System.Text.Json;

namespace ConcertoDock.Core;

/// <summary>Keadaan langit, dikelompokkan sesuai gambar yang tersedia.</summary>
public enum Sky { Cerah, CerahBerawan, Berawan, Kabut, Hujan, HujanLebat, Petir, Salju }

/// <param name="Rain">Peluang hujan tertinggi hari itu, dalam persen.</param>
public sealed record DayForecast(DateOnly Date, Sky Sky, string Text, int Low, int High, int Rain);

/// <summary>Cuaca sekarang dan prakiraan beberapa hari untuk satu kota, dari Open-Meteo.</summary>
/// <param name="ReadAt">Saat datanya diambil, bukan waktu pengukurannya.</param>
public sealed record WeatherReport(int Now, int FeelsLike, Sky Sky, string Text, bool IsDay, IReadOnlyList<DayForecast> Days, DateTimeOffset ReadAt)
{
    public const int DayCount = 4;

    /// <summary>Yang dikirim hanya letak pusat kota, dibulatkan sekitar satu kilometer.</summary>
    public static Uri Address(City city, string host = "https://api.open-meteo.com") => new(string.Create(CultureInfo.InvariantCulture,
        $"{host}/v1/forecast?latitude={city.Latitude:0.00}&longitude={city.Longitude:0.00}&current=temperature_2m,apparent_temperature,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days={DayCount}"));

    /// <summary>Null kalau isinya bukan prakiraan yang lengkap.</summary>
    public static WeatherReport? Parse(string json, DateTimeOffset readAt)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var current = document.RootElement.GetProperty("current");
            var daily = document.RootElement.GetProperty("daily");
            var dates = daily.GetProperty("time");
            var days = new List<DayForecast>();
            for (int i = 0; i < dates.GetArrayLength(); i++)
            {
                var (sky, text) = Describe(Number(daily.GetProperty("weather_code")[i]));
                var rain = daily.GetProperty("precipitation_probability_max")[i];
                days.Add(new(DateOnly.ParseExact(dates[i].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture), sky, text,
                    Number(daily.GetProperty("temperature_2m_min")[i]), Number(daily.GetProperty("temperature_2m_max")[i]),
                    rain.ValueKind == JsonValueKind.Null ? 0 : Number(rain)));
            }
            if (days.Count == 0) return null;
            var (nowSky, nowText) = Describe(Number(current.GetProperty("weather_code")));
            return new(Number(current.GetProperty("temperature_2m")), Number(current.GetProperty("apparent_temperature")), nowSky, nowText,
                Number(current.GetProperty("is_day")) == 1, days, readAt);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException or ArgumentNullException) { return null; }

        static int Number(JsonElement value) => (int)Math.Round(value.GetDouble(), MidpointRounding.AwayFromZero);
    }

    /// <summary>Suhu "sekarang" yang diambil berjam-jam lalu lebih baik tidak ditampilkan.</summary>
    public bool IsStale(DateTimeOffset now) => now - ReadAt > TimeSpan.FromHours(3);

    /// <summary>Hari ini dan sesudahnya. Data yang diambil sebelum tengah malam masih memuat kemarin.</summary>
    public IReadOnlyList<DayForecast> From(DateOnly today) => [.. Days.Where(d => d.Date >= today)];

    /// <summary>Kode cuaca WMO ke istilah sehari-hari.</summary>
    public static (Sky Sky, string Text) Describe(int code) => code switch
    {
        0 => (Sky.Cerah, "Cerah"),
        1 or 2 => (Sky.CerahBerawan, "Cerah berawan"),
        3 => (Sky.Berawan, "Berawan"),
        45 or 48 => (Sky.Kabut, "Kabut"),
        >= 51 and <= 57 => (Sky.Hujan, "Gerimis"),
        61 or 66 or 80 => (Sky.Hujan, "Hujan ringan"),
        63 or 81 => (Sky.Hujan, "Hujan sedang"),
        65 or 67 or 82 => (Sky.HujanLebat, "Hujan lebat"),
        >= 71 and <= 77 or 85 or 86 => (Sky.Salju, "Salju"),
        >= 95 and <= 99 => (Sky.Petir, "Hujan petir"),
        _ => (Sky.Berawan, "Berawan"),
    };
}

/// <summary>Kapan cuaca perlu diambil lagi: tiap 30 menit, dan lebih cepat setelah gagal.</summary>
public sealed class RefreshPlan
{
    private static readonly int[] RetryMinutes = [1, 2, 5, 15];

    private DateTimeOffset _next = DateTimeOffset.MinValue;
    private int _failures;

    public bool IsDue(DateTimeOffset now) => now >= _next;

    public void Succeeded(DateTimeOffset now) => (_failures, _next) = (0, now.AddMinutes(30));

    public void Failed(DateTimeOffset now) => _next = now.AddMinutes(RetryMinutes[Math.Min(_failures++, RetryMinutes.Length - 1)]);

    /// <summary>Langsung ambil lagi, misalnya karena kotanya diganti.</summary>
    public void Reset() => (_failures, _next) = (0, DateTimeOffset.MinValue);
}
