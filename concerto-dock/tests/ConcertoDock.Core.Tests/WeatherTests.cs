using System.Globalization;

namespace ConcertoDock.Core.Tests;

public class WeatherTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 20, 15, 0, TimeSpan.FromHours(7));

    private static string Answer(string rain = "78,90,null,12", string codes = "63,95,3,0") => $$"""
        {"latitude":-6.875,"longitude":107.625,"utc_offset_seconds":25200,"timezone":"Asia/Jakarta",
         "current":{"time":"2026-12-23T20:15","interval":900,"temperature_2m":22.5,"apparent_temperature":25.4,"weather_code":2,"is_day":0},
         "daily":{"time":["2026-12-23","2026-12-24","2026-12-25","2026-12-26"],"weather_code":[{{codes}}],
                  "temperature_2m_max":[28.6,27.4,29.1,30.0],"temperature_2m_min":[20.4,20.6,19.5,21.0],"precipitation_probability_max":[{{rain}}] } }
        """;

    /// <summary>Jawaban asli Open-Meteo untuk Bandung, 23 Desember 2026 pukul 20.30.</summary>
    private const string Bandung = """
        {"latitude":-6.9244285,"longitude":107.60539,"generationtime_ms":0.5103349685668945,"utc_offset_seconds":25200,"timezone":"Asia/Jakarta","timezone_abbreviation":"GMT+7","elevation":696.0,"current_units":{"time":"iso8601","interval":"seconds","temperature_2m":"°C","apparent_temperature":"°C","weather_code":"wmo code","is_day":""},"current":{"time":"2026-12-23T20:30","interval":900,"temperature_2m":23.0,"apparent_temperature":26.9,"weather_code":80,"is_day":0},"daily_units":{"time":"iso8601","weather_code":"wmo code","temperature_2m_max":"°C","temperature_2m_min":"°C","precipitation_probability_max":"%"},"daily":{"time":["2026-12-23","2026-12-24","2026-12-25","2026-12-26"],"weather_code":[80,55,80,81],"temperature_2m_max":[28.3,26.4,26.5,27.3],"temperature_2m_min":[22.1,21.3,21.5,22.1],"precipitation_probability_max":[100,100,100,98]}}
        """;

    [Fact]
    public void Jawaban_asli_Open_Meteo_terbaca()
    {
        var report = WeatherReport.Parse(Bandung, At)!;
        Assert.Equal((23, 27, "Hujan ringan", false), (report.Now, report.FeelsLike, report.Text, report.IsDay));
        Assert.Equal(new DayForecast(new(2026, 12, 24), Sky.Hujan, "Gerimis", 21, 26, 100), report.Days[1]);
        Assert.Equal(new DayForecast(new(2026, 12, 26), Sky.Hujan, "Hujan sedang", 22, 27, 98), report.Days[3]);
    }

    [Fact]
    public void Prakiraan_dibaca_lengkap_dan_dibulatkan()
    {
        var report = WeatherReport.Parse(Answer(), At)!;
        Assert.Equal((23, 25, Sky.CerahBerawan, "Cerah berawan", false), (report.Now, report.FeelsLike, report.Sky, report.Text, report.IsDay));
        Assert.Equal(4, report.Days.Count);
        Assert.Equal(new DayForecast(new(2026, 12, 23), Sky.Hujan, "Hujan sedang", 20, 29, 78), report.Days[0]);
        Assert.Equal(0, report.Days[2].Rain); // peluang hujan kadang kosong
    }

    [Fact]
    public void Setelah_tengah_malam_hari_kemarin_tidak_dipakai()
    {
        var report = WeatherReport.Parse(Answer(), At)!;
        Assert.Equal(new DateOnly(2026, 12, 24), report.From(new(2026, 12, 24))[0].Date);
        Assert.Empty(report.From(new(2026, 12, 27)));
    }

    [Fact]
    public void Suhu_lama_dianggap_basi_setelah_tiga_jam()
    {
        var report = WeatherReport.Parse(Answer(), At)!;
        Assert.False(report.IsStale(At.AddHours(3)));
        Assert.True(report.IsStale(At.AddHours(3).AddMinutes(1)));
    }

    [Fact]
    public void Tanggal_mengikuti_kota_bukan_laptop()
    {
        var late = new DateTimeOffset(2026, 12, 23, 22, 30, 0, TimeSpan.FromHours(7));
        Assert.Equal(new DateOnly(2026, 12, 23), PrayerTimesTests.Of("Kota Bandung").DateAt(late));
        Assert.Equal(new DateOnly(2026, 12, 24), PrayerTimesTests.Of("Kota Jayapura").DateAt(late));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Masuk ke Wi-Fi hotel</html>")]
    [InlineData("""{"reason":"Daily API request limit exceeded. Please try again tomorrow.","error":true}""")]
    [InlineData("""{"current":{},"daily":{}}""")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Jawaban_yang_bukan_prakiraan_ditolak(string answer) => Assert.Null(WeatherReport.Parse(answer, At));

    [Fact]
    public void Daftar_yang_panjangnya_tidak_sama_ditolak() => Assert.Null(WeatherReport.Parse(Answer(rain: "78,90"), At));

    [Theory]
    [InlineData(0, Sky.Cerah)]
    [InlineData(3, Sky.Berawan)]
    [InlineData(48, Sky.Kabut)]
    [InlineData(55, Sky.Hujan)]
    [InlineData(65, Sky.HujanLebat)]
    [InlineData(82, Sky.HujanLebat)]
    [InlineData(75, Sky.Salju)]
    [InlineData(99, Sky.Petir)]
    [InlineData(1234, Sky.Berawan)]
    public void Kode_cuaca_punya_gambar(int code, Sky sky) => Assert.Equal(sky, WeatherReport.Describe(code).Sky);

    [Fact]
    public void Alamat_memakai_titik_desimal_di_Windows_berbahasa_Indonesia()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("id-ID");
            string address = WeatherReport.Address(PrayerTimesTests.Of("Kota Bandung")).AbsoluteUri;
            Assert.StartsWith("https://api.open-meteo.com/v1/forecast?latitude=-6.92&longitude=107.62&current=", address);
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void Cuaca_diambil_tiap_setengah_jam_dan_lebih_cepat_setelah_gagal()
    {
        var plan = new RefreshPlan();
        Assert.True(plan.IsDue(At));
        plan.Succeeded(At);
        Assert.False(plan.IsDue(At.AddMinutes(29)));
        Assert.True(plan.IsDue(At.AddMinutes(30)));

        plan.Failed(At);
        Assert.False(plan.IsDue(At.AddSeconds(59)));
        Assert.True(plan.IsDue(At.AddMinutes(1)));
        for (int i = 0; i < 10; i++) plan.Failed(At);
        Assert.False(plan.IsDue(At.AddMinutes(14)));
        Assert.True(plan.IsDue(At.AddMinutes(15)));

        plan.Reset();
        Assert.True(plan.IsDue(At));
    }

    [Fact]
    public void Kota_dari_halaman_cuaca_menyalakan_kartu_cuaca()
    {
        var settings = new DockSettings();
        settings.ChooseCity(PrayerTimesTests.Of("Kota Bandung"), ModuleKind.Cuaca);
        Assert.Contains(ModuleKind.Cuaca, settings.Modules);
        Assert.DoesNotContain(ModuleKind.Salat, settings.Modules);
        Assert.True(settings.Weather);
    }
}
