namespace ConcertoDock.Core.Tests;

public class WaterTests
{
    private static DateTime At(int hour, int minute = 0, int day = 24) => new(2026, 12, day, hour, minute, 0);

    [Fact]
    public void Catatan_dihitung_per_hari_dan_bisa_dibatalkan()
    {
        var plan = new WaterPlan();
        plan.Add(At(20, 0, 23));
        plan.Add(At(8));
        plan.Glass = 330;
        plan.Add(At(9));
        Assert.Equal((530, 26, false), (plan.Today(At(10)), plan.Percent(At(10)), plan.Reached(At(10))));
        Assert.Equal(2, plan.Drinks.Count); // catatan kemarin dibuang
        Assert.True(plan.Undo(At(10)));
        Assert.Equal(200, plan.Today(At(10)));
        Assert.Equal(0, plan.Today(At(0, 0, 25))); // lewat tengah malam mulai dari nol lagi
        Assert.False(plan.Undo(At(0, 1, 25)));
    }

    [Fact]
    public void Belum_seratus_persen_sebelum_tercapai()
    {
        var plan = new WaterPlan { Drinks = [new(At(9), 1995)] };
        Assert.Equal((99, false), (plan.Percent(At(10)), plan.Reached(At(10))));
        plan.Add(At(10));
        Assert.Equal((109, true), (plan.Percent(At(10)), plan.Reached(At(10))));
    }

    [Theory]
    [InlineData(8, 8)]   // awal jam aktif: jam-jam berikutnya masih kosong
    [InlineData(15, 8)]
    [InlineData(18, 11)] // bergeser supaya jam sekarang di ujung kanan
    [InlineData(23, 16)]
    [InlineData(5, 5)]   // sebelum jam aktif
    [InlineData(0, 0)]
    public void Batang_selalu_memuat_jam_sekarang(int hour, int first)
    {
        var plan = new WaterPlan { Drinks = [new(At(hour), 200), new(At(hour, 30), 330), new(At(hour, 0, 23), 200)] };
        var (start, hours) = plan.Hours(At(hour, 45));
        Assert.Equal((first, 530, 530), (start, hours[hour - first], hours.Sum()));
    }

    [Theory]
    [InlineData(0, "0 L")]
    [InlineData(1200, "1,2 L")]
    [InlineData(2000, "2 L")]
    [InlineData(1330, "1,33 L")]
    public void Liter_memakai_koma(int ml, string expected) => Assert.Equal(expected, WaterPlan.Liters(ml));

    [Fact]
    public void Diingatkan_tiap_jarak_sejak_minum_terakhir()
    {
        var plan = new WaterPlan { Remind = true };
        var reminder = new DrinkReminder();
        Assert.False(reminder.Tick(At(9), plan, true)); // tidak langsung muncul saat aplikasi dibuka
        Assert.Equal(At(10), reminder.Next(At(9), plan));
        Assert.False(reminder.Tick(At(9, 59), plan, true));
        Assert.True(reminder.Tick(At(10), plan, true));
        Assert.False(reminder.Tick(At(10, 1), plan, true));
        plan.Add(At(10, 40));
        reminder.Restart(At(10, 40));
        Assert.False(reminder.Tick(At(11, 39), plan, true));
        Assert.True(reminder.Tick(At(11, 40), plan, true));
    }

    [Fact]
    public void Menunggu_selama_layar_penuh_lalu_muncul_sekali()
    {
        var plan = new WaterPlan { Remind = true };
        var reminder = new DrinkReminder();
        reminder.Restart(At(9));
        Assert.False(reminder.Tick(At(10), plan, false));
        Assert.False(reminder.Tick(At(11, 30), plan, false));
        Assert.True(reminder.Tick(At(11, 31), plan, true));
        Assert.False(reminder.Tick(At(11, 32), plan, true));
    }

    [Fact]
    public void Ditunda_sepuluh_menit()
    {
        var plan = new WaterPlan { Remind = true };
        var reminder = new DrinkReminder();
        reminder.Restart(At(9));
        Assert.True(reminder.Tick(At(10), plan, true));
        reminder.Snooze(At(10));
        Assert.False(reminder.Tick(At(10, 9), plan, true));
        Assert.True(reminder.Tick(At(10, 10), plan, true));
        Assert.Equal(At(11, 10), reminder.Next(At(10, 11), plan)); // setelah itu kembali ke jarak biasa
    }

    [Fact]
    public void Hanya_di_jam_aktif()
    {
        var plan = new WaterPlan { Remind = true };
        var reminder = new DrinkReminder();
        reminder.Restart(At(20, 30));
        Assert.Equal(At(8, 0, 25), reminder.Next(At(20, 31), plan));
        for (var time = At(20, 30); time < At(8, 0, 25); time = time.AddMinutes(1)) Assert.False(reminder.Tick(time, plan, true), $"{time}");
        Assert.True(reminder.Tick(At(8, 0, 25), plan, true));
        reminder.Restart(At(5, 0, 25));
        Assert.Equal(At(8, 0, 25), reminder.Next(At(5, 0, 25), plan));
    }

    [Fact]
    public void Berhenti_setelah_target_tercapai_sampai_besok()
    {
        var plan = new WaterPlan { Remind = true, Drinks = [new(At(12), 2000)] };
        var reminder = new DrinkReminder();
        reminder.Restart(At(12));
        Assert.False(reminder.Tick(At(15), plan, true));
        Assert.Equal(At(8, 0, 25), reminder.Next(At(15), plan));
        Assert.True(reminder.Tick(At(8, 0, 25), plan, true));
    }

    [Fact]
    public void Mati_berarti_tidak_ada_jadwal_dan_dinyalakan_lagi_mulai_dari_awal()
    {
        var plan = new WaterPlan();
        var reminder = new DrinkReminder();
        reminder.Restart(At(9));
        Assert.False(reminder.Tick(At(12), plan, true));
        Assert.Null(reminder.Next(At(12), plan));
        plan.Remind = true;
        Assert.False(reminder.Tick(At(12, 5), plan, true));
        Assert.Equal(At(13, 5), reminder.Next(At(12, 6), plan));
    }

    [Fact]
    public void Tersimpan_dan_nilai_aneh_dikembalikan()
    {
        string folder = Directory.CreateTempSubdirectory().FullName, file = Path.Combine(folder, "settings.json");
        var store = new SettingsStore(file);
        var settings = new DockSettings { Modules = [ModuleKind.Air] };
        settings.Water.Goal = 2500;
        settings.Water.Remind = true;
        settings.Water.Add(DateTime.Now);
        store.Save(settings);
        var loaded = store.Load()!;
        Assert.Equal((2500, true, 200, ModuleKind.Air), (loaded.Water.Goal, loaded.Water.Remind, loaded.Water.Today(DateTime.Now), loaded.Modules.Single()));

        File.WriteAllText(file, """{"Water":{"Goal":0,"Glass":-5,"Every":1,"From":22,"Until":3,"Drinks":[null,{"At":"2026-12-24T08:00:00","Ml":-1}]}}""");
        var water = store.Load()!.Water;
        Assert.Equal((2000, 200, 60, 8, 21, 0), (water.Goal, water.Glass, water.Every, water.From, water.Until, water.Drinks.Count));
        File.WriteAllText(file, """{"Water":null}""");
        Assert.Equal(2000, store.Load()!.Water.Goal);
        File.WriteAllText(file, "{}"); // pengaturan dari versi sebelumnya
        Assert.Equal((2000, false), (store.Load()!.Water.Goal, store.Load()!.Water.Remind));
        Directory.Delete(folder, true);
    }
}
