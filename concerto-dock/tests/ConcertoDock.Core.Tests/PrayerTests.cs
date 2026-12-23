using ConcertoDock.Core;
using Xunit.Abstractions;

namespace ConcertoDock.Core.Tests;

public class PrayerTimesTests(ITestOutputHelper output)
{
    /// <summary>
    /// Jadwal Kemenag seperti yang dimuat media. Urutannya: Subuh, Terbit, Duha, Zuhur, Asar, Magrib, Isya; "-" berarti tidak dimuat.
    /// </summary>
    private const string Official = """
        Jakarta Pusat|2026-12-01|04:06 - 05:54 11:45 15:10 17:58 19:13
        Jakarta Pusat|2026-12-24|04:15 - 06:03 11:56 15:22 18:10 19:25
        Jakarta Pusat|2026-09-23|04:27 - 06:06 11:49 14:58 17:52 19:00
        Kota Surabaya|2026-12-01|03:40 - 05:28 11:22 14:46 17:37 18:52
        Kota Surabaya|2026-12-12|03:43 - 05:32 11:26 14:52 17:42 18:58
        Kota Surabaya|2026-12-24|03:49 - 05:38 11:32 14:58 17:48 19:04
        Kota Makassar|2026-03-10|04:53 - - 12:16 15:18 18:21 19:29
        Kota Medan|2026-02-19|05:23 06:35 07:03 12:43 16:01 18:43 19:52
        Kota Jayapura|2026-02-20|04:30 05:42 06:10 11:54 - - -
        Kota Semarang|2026-03-09|04:28 05:40 06:07 11:52 14:57 17:57 19:06
        Kota Surakarta|2026-03-10|04:26 - - - - 17:56 19:04
        Kota Blitar|2025-12-09|03:43 05:03 05:32 11:27 14:53 17:44 19:00
        Kota Malang|2025-12-12|- 05:02 05:32 11:27 14:53 17:44 19:00
        Kota Padang|2026-03-14|- - - - - 18:34 19:42
        Kab. Cianjur|2026-03-09|- - - - - 18:11 -
        Kab. Purwakarta|2026-03-16|- - - - - 18:06 -
        Kab. Sumedang|2026-03-01|- - - - - 18:11 -
        Kota Bandung|2026-12-01|04:02 - 05:49 11:42 15:06 18:01 19:11
        Kota Bandung|2026-12-24|04:10 - 05:59 11:52 15:19 18:12 19:24
        Kota Bandung|2026-12-22|04:09 05:24 05:58 11:51 - - -
        Kota Bogor|2026-02-19|04:41 05:51 06:22 12:10 15:20 18:23 19:29
        Kota Bogor|2026-03-11|04:43 05:51 06:22 12:06 15:11 18:15 19:20
        Kab. Wonosobo|2026-03-11|04:30 05:38 06:09 11:54 15:00 18:03 19:08
        Kota Bukittinggi|2026-02-24|05:13 06:21 06:52 12:35 15:49 18:42 19:47
        Kota Bukittinggi|2026-03-09|05:11 06:18 06:50 12:33 15:39 18:40 19:44
        Kota Batu|2025-12-09|- 04:57 - - - 17:47 -
        Kab. Garut|2026-03-07|- - - - - 18:13 19:18
        Kota Sukabumi|2026-03-03|- - - - - 18:18 19:23
        Kota Sukabumi|2026-03-10|- - - - - 18:16 19:20
        Kab. Kuningan|2026-02-19|04:34 05:44 06:15 12:03 15:13 18:16 19:22
        Kab. Kuningan|2026-03-07|- - - - - 18:10 19:15
        Kab. Temanggung|2026-03-06|04:29 - - - - 18:04 19:09
        Kota Salatiga|2026-03-03|- - - - - 18:04 -
        """;

    internal static readonly Cities Cities = new();
    internal static City Of(string name) => Cities.All.Single(c => c.Name == name);

    [Fact]
    public void Jadwal_sama_dengan_Kemenag_sampai_semenit()
    {
        Prayer[] columns = [Prayer.Subuh, Prayer.Terbit, Prayer.Duha, Prayer.Zuhur, Prayer.Asar, Prayer.Magrib, Prayer.Isya];
        int all = 0, exact = 0;
        var wrong = new List<string>();
        foreach (string line in Official.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = line.Split('|'), times = part[2].Split(' ');
            var day = new PrayerSchedule(Of(part[0])).Day(DateOnly.Parse(part[1]));
            for (int i = 0; i < columns.Length; i++)
            {
                if (times[i] == "-") continue;
                var ours = TimeOnly.FromDateTime(day[(int)columns[i]].DateTime);
                int off = (int)Math.Round(ours.ToTimeSpan().TotalMinutes - TimeOnly.Parse(times[i]).ToTimeSpan().TotalMinutes);
                all++;
                if (off == 0) exact++;
                else output.WriteLine($"{part[0]} {part[1]} {columns[i]}: resmi {times[i]}, hitungan {ours:HH\\:mm}");
                if (Math.Abs(off) > 1) wrong.Add($"{part[0]} {part[1]} {columns[i]} {off}");
            }
        }
        output.WriteLine($"{exact} dari {all} sama persis");
        Assert.Empty(wrong);
        Assert.True(exact >= all * 0.8, $"hanya {exact} dari {all} yang sama persis");
    }

    [Fact]
    public void Urutan_waktu_benar_di_semua_kota_sepanjang_tahun()
    {
        foreach (var city in Cities.All)
        {
            var schedule = new PrayerSchedule(city);
            for (var date = new DateOnly(2027, 1, 1); date.Year == 2027; date = date.AddDays(30))
            {
                var day = schedule.Day(date);
                Assert.True(day.Zip(day.Skip(1)).All(p => p.First < p.Second), $"{city.Name} {date}");
                Assert.All(day, t => Assert.Equal(date, DateOnly.FromDateTime(t.DateTime)));
                Assert.InRange(day[(int)Prayer.Zuhur].TimeOfDay, TimeSpan.FromHours(11), TimeSpan.FromHours(13));
                Assert.Equal(TimeSpan.FromMinutes(10), day[(int)Prayer.Subuh] - day[(int)Prayer.Imsak]);
            }
        }
    }
}

public class PrayerScheduleTests
{
    private readonly PrayerSchedule _jakarta = new(PrayerTimesTests.Of("Jakarta Pusat"));
    private static DateTimeOffset Wib(int day, int hour, int minute, int second = 0) => new(2026, 12, day, hour, minute, second, TimeSpan.FromHours(7));
    private DateTimeOffset Magrib => _jakarta.Day(new(2026, 12, 24))[(int)Prayer.Magrib];

    [Fact]
    public void Setelah_Isya_yang_ditunggu_Subuh_besok()
    {
        var next = _jakarta.Next(Wib(23, 23, 0));
        Assert.Equal((Prayer.Subuh, 24), (next.Prayer, next.Time.Day));
        Assert.Equal((Prayer.Isya, 23), (_jakarta.Last(Wib(24, 1, 0)).Prayer, _jakarta.Last(Wib(24, 1, 0)).Time.Day));
    }

    [Fact]
    public void Sepuluh_menit_pertama_menonjolkan_salat_yang_baru_masuk()
    {
        Assert.Equal(Prayer.Magrib, _jakarta.Focus(Magrib.AddMinutes(-1)).Prayer);
        Assert.False(_jakarta.IsTime(Magrib.AddMinutes(-1)));
        Assert.True(_jakarta.IsTime(Magrib));
        Assert.Equal(Prayer.Magrib, _jakarta.Focus(Magrib.AddMinutes(9)).Prayer);
        Assert.Equal(Prayer.Isya, _jakarta.Focus(Magrib.AddMinutes(10)).Prayer);
    }

    [Fact]
    public void Jam_laptop_di_zona_lain_tidak_menggeser_hitungan_mundur()
    {
        var sama = Wib(24, 12, 30);
        Assert.Equal(_jakarta.Next(sama), _jakarta.Next(sama.ToOffset(TimeSpan.FromHours(9))));
        Assert.Equal(TimeSpan.FromHours(8), new PrayerSchedule(PrayerTimesTests.Of("Kota Denpasar")).Next(sama).Time.Offset);
    }

    [Fact]
    public void Dikabarkan_sekali_saat_waktunya_dan_sekali_sebagai_pengingat()
    {
        int at = 0, before = 0;
        for (var t = Magrib.AddMinutes(-20); t < Magrib.AddMinutes(20); t = t.AddSeconds(1))
        {
            if (_jakarta.Due(t.AddSeconds(-1), t, 10) is not { } due) continue;
            Assert.Equal(Prayer.Magrib, due.Prayer);
            if (due.Time > t) { before++; Assert.Equal("10 menit lagi", PrayerSchedule.Left(due.Time - t)); }
            else at++;
        }
        Assert.Equal((1, 1), (before, at));
        Assert.Null(_jakarta.Due(Magrib.AddMinutes(-10).AddSeconds(-1), Magrib.AddMinutes(-10), 0));
    }

    [Fact]
    public void Yang_terlewat_saat_laptop_tidur_tidak_dikabarkan()
    {
        Assert.Null(_jakarta.Due(Magrib.AddHours(-1), Magrib.AddMinutes(5), 10));
        Assert.Equal(Prayer.Magrib, _jakarta.Due(Magrib.AddHours(-1), Magrib.AddSeconds(20), 10)?.Prayer);
    }

    [Theory]
    [InlineData(5, "1 menit lagi")]
    [InlineData(52 * 60, "52 menit lagi")]
    [InlineData(52 * 60 + 1, "53 menit lagi")]
    [InlineData(3600, "1 jam lagi")]
    [InlineData(2 * 3600 + 299, "2 jam 5 menit lagi")]
    public void Hitungan_mundur_dibulatkan_ke_atas(int seconds, string text) => Assert.Equal(text, PrayerSchedule.Left(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Kemajuan_bergerak_dari_nol_ke_satu()
    {
        Assert.Equal(0, _jakarta.Progress(Magrib), 3);
        var isya = _jakarta.Next(Magrib).Time;
        Assert.Equal(0.5, _jakarta.Progress(Magrib + (isya - Magrib) / 2), 3);
        Assert.InRange(_jakarta.Progress(isya.AddSeconds(-1)), 0.99, 1);
    }
}

public class CitiesTests
{
    private static string[] Find(string text) => [.. PrayerTimesTests.Cities.Search(text, 6).Select(c => c.Name)];

    [Fact]
    public void Semua_kabupaten_dan_kota_ada_dan_masuk_akal()
    {
        var all = PrayerTimesTests.Cities.All;
        Assert.Equal(514, all.Count);
        Assert.Equal(514, all.Select(c => (c.Name, c.Province)).Distinct().Count());
        Assert.Equal(38, all.Select(c => c.Province).Distinct().Count());
        Assert.All(all, c => Assert.True(c.IsValid, c.Name));
    }

    [Theory]
    [InlineData("bandung", "Kota Bandung")]
    [InlineData("kab bandung", "Kab. Bandung")]
    [InlineData("kabupaten bogor", "Kab. Bogor")]
    [InlineData("solo", "Kota Surakarta")]
    [InlineData("jogja", "Kota Yogyakarta")]
    [InlineData("purwokerto", "Kab. Banyumas")]
    [InlineData("tangsel", "Kota Tangerang Selatan")]
    [InlineData("malang", "Kota Malang")]
    [InlineData("jakarta sel", "Jakarta Selatan")]
    [InlineData("labuan bajo", "Kab. Manggarai Barat")]
    [InlineData("bekasi, jawa barat", "Kota Bekasi")]
    public void Kota_yang_dicari_tampil_paling_atas(string text, string first) => Assert.Equal(first, Find(text)[0]);

    [Fact]
    public void Pencarian_kosong_atau_asal_tidak_menampilkan_apa_apa()
    {
        Assert.Empty(Find(" "));
        Assert.Empty(Find("qwerty"));
        Assert.Equal(6, Find("jawa").Length);
    }

    [Fact]
    public void Kartu_Salat_hanya_dipasang_saat_kota_pertama_dipilih()
    {
        var settings = new DockSettings();
        settings.ChooseCity(PrayerTimesTests.Of("Kota Bandung"));
        Assert.Contains(ModuleKind.Salat, settings.Modules);
        settings.ToggleModule(ModuleKind.Salat);
        settings.ChooseCity(PrayerTimesTests.Of("Kota Bekasi"));
        Assert.DoesNotContain(ModuleKind.Salat, settings.Modules);
    }

    [Fact]
    public void Kota_tersimpan_utuh_dan_isi_rusak_diabaikan()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new SettingsStore(path);
            var bandung = PrayerTimesTests.Of("Kota Bandung");
            store.Save(new() { City = bandung, PrayerReminder = 10 });
            Assert.Equal((bandung, 10), (store.Load()!.City, store.Load()!.PrayerReminder));

            File.WriteAllText(path, """{ "City": { "Name": "Rusak", "Latitude": 900 }, "PrayerReminder": -5 }""");
            Assert.Null(store.Load()!.City);
            Assert.Equal(0, store.Load()!.PrayerReminder);

            File.WriteAllText(path, """{ "Theme": "Gelap" }"""); // pengaturan dari versi sebelumnya
            Assert.True(store.Load() is { City: null, PrayerSound: true, Theme: DockTheme.Gelap });
        }
        finally { File.Delete(path); }
    }
}
