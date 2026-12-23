using ConcertoDock.Core;

namespace ConcertoDock.Core.Tests;

public class DockTrackerTests
{
    private static WindowInfo Win(nint h, string app) => new(h, $"Jendela {h}", app, app.ToUpperInvariant(), app + ".exe");
    private static PinnedApp Pin(string app) => new(app, app, app + ".exe");

    [Fact]
    public void Sematan_dan_jendelanya_jadi_satu_ikon()
    {
        var items = new DockTracker().Update([Pin("chrome")], [Win(1, "chrome"), Win(2, "chrome")], 2);
        var item = Assert.Single(items);
        Assert.True(item.IsPinned);
        Assert.True(item.IsActive);
        Assert.Equal(2, item.Windows.Count);
    }

    [Fact]
    public void Urutan_ikon_tetap_walau_jendela_lain_diklik()
    {
        var tracker = new DockTracker();
        tracker.Update([], [Win(1, "a"), Win(2, "b"), Win(3, "c")], 1);
        var items = tracker.Update([], [Win(3, "c"), Win(1, "a"), Win(2, "b")], 3);
        Assert.Equal(["a", "b", "c"], items.Select(i => i.Key));
        Assert.Equal("c", items.Single(i => i.IsActive).Key);
    }

    [Fact]
    public void Aplikasi_tertutup_hilang_tapi_sematan_tinggal()
    {
        var tracker = new DockTracker();
        tracker.Update([Pin("a")], [Win(1, "a"), Win(2, "b")], 1);
        var item = Assert.Single(tracker.Update([Pin("a")], [], 0));
        Assert.Equal("a", item.Key);
        Assert.Empty(item.Windows);
    }

    [Fact]
    public void Sematan_ganda_tampil_sekali() =>
        Assert.Single(new DockTracker().Update([Pin("a"), Pin("a")], [], 0));

    [Fact]
    public void Klik_memilih_tindakan_yang_tepat()
    {
        var t = new DockTracker();
        Assert.Equal(ClickKind.Launch, ClickAction.For(t.Update([Pin("a")], [], 0)[0], 0).Kind);
        Assert.Equal(new ClickAction(ClickKind.Activate, 1), ClickAction.For(t.Update([], [Win(1, "a")], 9)[0], 9));
        Assert.Equal(new ClickAction(ClickKind.Minimize, 1), ClickAction.For(t.Update([], [Win(1, "a")], 1)[0], 1));
        Assert.Equal(ClickKind.ShowList, ClickAction.For(t.Update([], [Win(1, "a"), Win(2, "a")], 1)[0], 1).Kind);
    }
}

public class LayoutTests
{
    // Laptop 1920x1080 dengan skala 150%: taskbar 48 DIP = 72 piksel.
    private static readonly PixelRect Screen = new(0, 0, 1920, 1080), Work = new(0, 0, 1920, 1008);

    [Fact]
    public void Menggantikan_taskbar_berarti_tidak_menutupi_jendela()
    {
        var (bottom, gap) = DockLayout.Anchor(Screen, Work, 1.5, replacing: true);
        Assert.Equal(Screen.Bottom, bottom);
        Assert.True(bottom - (gap + DockShape.Small.Height) * 1.5 >= Work.Bottom);
    }

    [Fact]
    public void Tanpa_menggantikan_dock_di_atas_taskbar() =>
        Assert.Equal(Work.Bottom, DockLayout.Anchor(Screen, Work, 1.5, replacing: false).Bottom);

    [Fact]
    public void Taskbar_sembunyi_otomatis_tetap_di_dalam_layar() =>
        Assert.Equal((Screen.Bottom, 6), DockLayout.Anchor(Screen, new(0, 0, 1920, 1078), 1.5, replacing: true));

    [Fact]
    public void Jendela_maksimal_menempati_area_dock_besar_jendela_kecil_tidak()
    {
        int top = Screen.Bottom - (int)(DockLayout.BigHeight(modules: true) * 1.5);
        var zone = new PixelRect(300, top, 1620, Screen.Bottom);
        Assert.True(new PixelRect(-8, -8, 1928, 1016).Overlaps(zone));
        Assert.False(new PixelRect(400, 100, 1400, top).Overlaps(zone));
        Assert.False(new PixelRect(0, 0, 300, 1000).Overlaps(zone));
    }

    [Fact]
    public void Bentuk_berubah_dari_kecil_ke_besar()
    {
        Assert.Equal(DockShape.Small, DockShape.Between(0));
        Assert.Equal(DockShape.Big, DockShape.Between(1));
        Assert.Equal(49, DockShape.Between(0.5).Cell);
    }

    [Theory]
    [InlineData(5, 900, 42)]
    [InlineData(25, 900, 36)]
    [InlineData(80, 900, 28)]
    [InlineData(0, 900, 42)]
    public void Ikon_mengecil_saat_penuh(int count, double room, double expected) =>
        Assert.Equal(expected, DockLayout.CellSize(count, room, DockShape.Small.Cell));

    [Fact]
    public void Layar_penuh_dibedakan_dari_maksimal_dan_desktop()
    {
        Assert.True(DockLayout.IsFullscreen(Screen, Screen, false, "Game"));
        Assert.False(DockLayout.IsFullscreen(new(-8, -8, 1928, 1088), Screen, true, "Notepad"));
        Assert.False(DockLayout.IsFullscreen(Screen, Screen, false, "Progman"));
        Assert.False(DockLayout.IsFullscreen(new(0, 0, 800, 600), Screen, false, "Game"));
    }
}

public class PeekTimerTests
{
    [Fact]
    public void Intipan_berakhir_sekali_setelah_tidak_dipakai()
    {
        var t0 = new DateTime(2026, 1, 1);
        var peek = new PeekTimer(TimeSpan.FromSeconds(4));
        Assert.False(peek.Tick(t0, false));
        peek.Start(t0);
        Assert.False(peek.Tick(t0.AddSeconds(3), inUse: true));
        Assert.False(peek.Tick(t0.AddSeconds(6), inUse: false));
        Assert.True(peek.Tick(t0.AddSeconds(8), inUse: false));
        Assert.False(peek.Tick(t0.AddSeconds(9), inUse: false));
    }
}

public class SettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dock-test").FullName;
    private string File_ => Path.Combine(_dir, "sub", "settings.json");
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Simpan_lalu_baca_lagi()
    {
        var store = new SettingsStore(File_);
        Assert.Null(store.Load());
        store.Save(new() { Theme = DockTheme.Gelap, ReplaceTaskbar = true, Pins = [new("k", "Nama", @"C:\a.exe", "-x")] });
        var s = store.Load()!;
        Assert.Equal(DockTheme.Gelap, s.Theme);
        Assert.True(s.ReplaceTaskbar);
        Assert.Equal(new PinnedApp("k", "Nama", @"C:\a.exe", "-x"), Assert.Single(s.Pins));
    }

    [Theory]
    [InlineData("{ rusak")]
    [InlineData("null")]
    [InlineData("{\"Theme\":\"TidakAda\"}")]
    public void File_rusak_disisihkan_bukan_dihapus(string isi)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, isi);
        Assert.Null(new SettingsStore(File_).Load());
        Assert.Equal(isi, File.ReadAllText(File_ + ".rusak"));
    }

    [Fact]
    public void Pilihan_baru_tersimpan_dan_file_versi_lama_memakai_bawaan()
    {
        var store = new SettingsStore(File_);
        store.Save(new() { Magnify = MagnifyLevel.Besar, DarkSettings = false, NotchOnHover = false, Focus = new(45, 10, 30) });
        var s = store.Load()!;
        Assert.Equal((MagnifyLevel.Besar, false, false, new FocusLengths(45, 10, 30)), (s.Magnify, s.DarkSettings, s.NotchOnHover, s.Focus));

        File.WriteAllText(File_, """{ "Theme": "Terang", "Focus": null }""");
        s = store.Load()!;
        Assert.Equal(new FocusLengths(25, 5, 15), s.Focus);
        Assert.True(s is { Magnify: MagnifyLevel.Sedang, NotchOnHover: true, SlimNotch: true, NotchMusic: true, FocusSound: true, DarkSettings: true });
        File.WriteAllText(File_, """{ "Focus": { "Focus": 60 } }""");
        Assert.Equal(new FocusLengths(60, 5, 15), store.Load()!.Focus);
    }

    [Fact]
    public void Hanya_tugas_yang_selesai_yang_dihapus()
    {
        var s = new DockSettings();
        s.AddTask("Satu");
        s.AddTask("Dua");
        s.ToggleTask(s.Tasks[0].Id);
        Assert.Equal(1, s.ClearDoneTasks());
        Assert.Equal("Dua", Assert.Single(s.Tasks).Text);
        Assert.Equal(0, s.ClearDoneTasks());
    }

    [Fact]
    public void Pin_null_di_file_tidak_bikin_gagal()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, "{\"Pins\":[null,{\"Key\":\"a\",\"Name\":\"A\",\"Target\":\"a.exe\"}]}");
        Assert.Single(new SettingsStore(File_).Load()!.Pins);
    }

    [Fact]
    public void Sematkan_geser_lepas()
    {
        var s = new DockSettings();
        Assert.True(s.Pin(new("a", "A", "a")));
        Assert.False(s.Pin(new("a", "A", "a")));
        s.Pin(new("b", "B", "b"));
        Assert.False(s.Move("a", -1));
        Assert.True(s.Move("a", 1));
        Assert.Equal(["b", "a"], s.Pins.Select(p => p.Key));
        Assert.True(s.Unpin("b"));
        Assert.False(s.Unpin("b"));
    }
}

public class IdentityAndColorTests
{
    [Fact]
    public void Kunci_sama_untuk_path_dan_target()
    {
        Assert.Equal(AppKey.FromPath(@"C:\Program Files\Google\Chrome\chrome.exe"), AppKey.FromTarget("\"c:\\program files\\google\\chrome\\CHROME.EXE\""));
        Assert.Equal(AppKey.FromAumid("App_x!App"), AppKey.FromTarget(@"shell:AppsFolder\App_x!App"));
    }

    [Theory]
    [InlineData(20, 20, 60, 0x22, 0x1F, 0x1E)]
    [InlineData(255, 240, 180, 0xFB, 0xF6, 0xEF)]
    public void Aksen_dibuat_terbaca(byte r, byte g, byte b, byte br, byte bg, byte bb) =>
        Assert.True(Rgb.Contrast(Rgb.Readable(new(r, g, b), new(br, bg, bb)), new(br, bg, bb)) >= 3);
}

public class MagnifyTests
{
    private static readonly DockMagnify.Slot[] Row =
        [.. Enumerable.Repeat(new DockMagnify.Slot(42), 6), new(13, false), .. Enumerable.Repeat(new DockMagnify.Slot(42), 4)];

    [Fact]
    public void Ikon_di_bawah_kursor_selalu_ikon_yang_diklik()
    {
        double total = Row.Sum(s => s.Width);
        for (double mouse = 1; mouse < total; mouse += 3)
        {
            var (scales, offset) = DockMagnify.Layout(Row, mouse, 1);
            double grown = Row.Select((s, i) => s.Width * scales[i]).Sum();
            Assert.Equal(At(Row.Select(s => s.Width), mouse), At(Row.Select((s, i) => s.Width * scales[i]), mouse - offset + (grown - total) / 2));
        }

        static int At(IEnumerable<double> widths, double x)
        {
            int i = 0;
            foreach (double w in widths) { if (x <= w + 1e-9) return i; x -= w; i++; }
            return i;
        }
    }

    [Fact]
    public void Tanpa_kursor_ukurannya_normal_dan_pemisah_tidak_membesar()
    {
        var (still, offset) = DockMagnify.Layout(Row, 100, 0);
        Assert.All(still, s => Assert.Equal(1, s));
        Assert.Equal(0, offset, 9);
        Assert.Equal(1, DockMagnify.Layout(Row, 258, 1).Scales[6]);
        Assert.Equal(DockMagnify.Max, DockMagnify.Layout(Row, 21, 1).Scales[0], 6);
    }

    [Fact]
    public void Tingkat_pembesaran_bisa_dimatikan_atau_diperbesar()
    {
        Assert.All(DockMagnify.Layout(Row, 21, 1, DockMagnify.MaxOf(MagnifyLevel.Mati)).Scales, s => Assert.Equal(1, s));
        double[] max = [.. Enum.GetValues<MagnifyLevel>().Select(l => DockMagnify.Layout(Row, 21, 1, DockMagnify.MaxOf(l)).Scales[0])];
        Assert.Equal(max.Order(), max);
        Assert.Equal(4, max.Distinct().Count());
    }
}

public class FocusTimerTests
{
    private static readonly DateTime T0 = new(2026, 12, 23, 9, 0, 0);

    [Fact]
    public void Lama_baru_langsung_dipakai_kecuali_timer_sudah_jalan()
    {
        var t = new FocusTimer(new(Focus: 45));
        Assert.Equal(TimeSpan.FromMinutes(45), t.Remaining(T0));
        t.SetLengths(new(Focus: 60, ShortBreak: 10));
        Assert.Equal(TimeSpan.FromMinutes(60), t.Remaining(T0));
        t.Toggle(T0);
        t.SetLengths(new(Focus: 15, ShortBreak: 10));
        Assert.Equal(TimeSpan.FromMinutes(50), t.Remaining(T0.AddMinutes(10)));
        Assert.Equal(1.0 / 6, t.Progress(T0.AddMinutes(10)), 6);
        t.Toggle(T0.AddMinutes(10));
        t.SetLengths(new(Focus: 25, ShortBreak: 10));
        Assert.Equal(TimeSpan.FromMinutes(50), t.Remaining(T0.AddMinutes(20)));
        t.Toggle(T0.AddMinutes(20));
        Assert.True(t.Tick(T0.AddMinutes(70)));
        Assert.Equal(TimeSpan.FromMinutes(10), t.Remaining(T0));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(9999, 180)]
    public void Lama_yang_tidak_masuk_akal_dibatasi(int minutes, int expected) =>
        Assert.Equal(TimeSpan.FromMinutes(expected), new FocusTimer(new(Focus: minutes)).Total);

    [Fact]
    public void Jeda_menyimpan_sisa_waktu()
    {
        var t = new FocusTimer();
        t.Toggle(T0);
        t.Toggle(T0.AddMinutes(10));
        Assert.Equal(TimeSpan.FromMinutes(15), t.Remaining(T0.AddHours(3)));
        t.Toggle(T0.AddHours(3));
        Assert.Equal(TimeSpan.FromMinutes(14), t.Remaining(T0.AddHours(3).AddMinutes(1)));
    }

    [Fact]
    public void Istirahat_panjang_setelah_empat_fokus_dan_hitungan_ulang_tiap_hari()
    {
        var t = new FocusTimer();
        var now = T0;
        for (int round = 1; round <= 4; round++)
        {
            t.Tick(now);
            t.Toggle(now);
            now += TimeSpan.FromMinutes(25);
            Assert.True(t.Tick(now));
            Assert.False(t.Tick(now));
            Assert.Equal(round == 4 ? FocusPhase.LongBreak : FocusPhase.ShortBreak, t.Phase);
            t.Select(FocusPhase.Focus);
        }
        Assert.Equal(4, t.DoneToday);
        t.Tick(T0.AddDays(1));
        Assert.Equal(0, t.DoneToday);
    }
}

public class MonthAndTaskTests
{
    [Theory]
    [InlineData(2026, 12, 35, "2026-11-30")]
    [InlineData(2027, 2, 28, "2027-02-01")]
    [InlineData(2026, 8, 42, "2026-07-27")]
    public void Kalender_mulai_Senin_dan_minggunya_utuh(int year, int month, int count, string first)
    {
        var cells = MonthGrid.Build(year, month);
        Assert.Equal(count, cells.Count);
        Assert.Equal(DateOnly.Parse(first), cells[0].Date);
        Assert.Equal(DateTime.DaysInMonth(year, month), cells.Count(c => c.InMonth));
    }

    [Fact]
    public void Tugas_ditambah_dicentang_dihapus()
    {
        var s = new DockSettings();
        Assert.False(s.AddTask("   "));
        Assert.True(s.AddTask("  Balas klien "));
        Assert.Equal("Balas klien", s.Tasks[0].Text);
        s.ToggleTask(s.Tasks[0].Id);
        Assert.True(s.Tasks[0].Done);
        Assert.True(s.RenameTask(s.Tasks[0].Id, " Balas klien baru "));
        Assert.Equal(("Balas klien baru", true), (s.Tasks[0].Text, s.Tasks[0].Done));
        Assert.False(s.RenameTask(s.Tasks[0].Id, "  "));
        Assert.False(s.RenameTask(Guid.NewGuid(), "Lain"));
        Assert.Equal("Balas klien baru", s.Tasks[0].Text);
        s.RemoveTask(s.Tasks[0].Id);
        Assert.Empty(s.Tasks);
    }
}

public class ModuleTests
{
    [Fact]
    public void Angka_titik_semuanya_berbeda()
    {
        var shapes = Enumerable.Range(0, 10).Select(d => string.Concat(
            from row in Enumerable.Range(0, DotFont.Rows) from col in Enumerable.Range(0, DotFont.Columns) select DotFont.Lit(d, col, row) ? '#' : '.'));
        Assert.Equal(10, shapes.Distinct().Count());
        Assert.True(DotFont.Lit(1, 2, 0));
        Assert.False(DotFont.Lit(1, 0, 0));
    }

    [Fact]
    public void Cpu_dihitung_dari_selisih_dan_bacaan_pertama_nol()
    {
        var cpu = new CpuMeter();
        Assert.Equal(0, cpu.Read(500, 700, 300));
        Assert.Equal(75, cpu.Read(550, 800, 400)); // 200 berlalu, 50 di antaranya diam
        Assert.Equal(0, cpu.Read(550, 800, 400));
    }

    [Fact]
    public void Modul_bisa_ditukar_dan_pengaturan_lama_tetap_terbaca()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, """{ "Theme": "Gelap", "ReplaceTaskbar": true, "ShowNotch": true, "Pins": [], "Tasks": [] }""");
        var store = new SettingsStore(path);
        var s = store.Load()!;
        Assert.Equal([ModuleKind.Jam, ModuleKind.Musik, ModuleKind.Baterai, ModuleKind.Sistem], s.Modules);
        Assert.True(s.ShowModules && s.WhenCovered == WhenCovered.Sembunyi);
        s.ToggleModule(ModuleKind.Musik);
        s.ToggleModule(ModuleKind.Fokus);
        store.Save(s);
        Assert.Equal([ModuleKind.Jam, ModuleKind.Baterai, ModuleKind.Sistem, ModuleKind.Fokus], store.Load()!.Modules);
        File.Delete(path);
    }

    [Theory]
    [InlineData(@"path:c:\windows\explorer.exe", TileArt.Folder)]
    [InlineData("aumid:microsoft.windowscalculator_8wekyb3d8bbwe!app", TileArt.Calculator)]
    [InlineData(@"path:c:\program files\google\chrome\application\chrome.exe", null)]
    public void Aplikasi_bawaan_dikenali(string key, TileArt? art) => Assert.Equal(art, BuiltinApps.ArtFor(key));

    [Fact]
    public void Setiap_aplikasi_yang_ditawarkan_punya_ikon() =>
        Assert.All(BuiltinApps.Targets, t => Assert.NotNull(BuiltinApps.ArtFor(AppKey.FromTarget(t))));

    [Fact]
    public void Ikon_kotak_dipakai_penuh_ikon_bulat_diberi_alas()
    {
        var square = Draw((x, y) => x is >= 4 and < 60 && y is >= 4 and < 60);
        var circle = Draw((x, y) => Math.Pow(x - 31.5, 2) + Math.Pow(y - 31.5, 2) < 900);
        var content = IconShape.Content(square, 64, 64);
        Assert.Equal(new PixelRect(4, 4, 60, 60), content);
        Assert.True(IconShape.FillsSquare(square, 64, content));
        Assert.False(IconShape.FillsSquare(circle, 64, IconShape.Content(circle, 64, 64)));
        Assert.Equal(new PixelRect(0, 0, 64, 64), IconShape.Content(new int[64 * 64], 64, 64));

        static int[] Draw(Func<int, int, bool> inside) =>
            [.. Enumerable.Range(0, 64 * 64).Select(i => inside(i % 64, i / 64) ? unchecked((int)0xFF336699) : 0)];
    }

    [Fact]
    public void Pintasan_File_Explorer_dari_taskbar_tidak_jadi_sematan_kedua()
    {
        const string link = @"C:\Users\Kamu\AppData\Roaming\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\File Explorer.lnk";
        var pinned = new PinnedApp(AppKey.FromPath(link), "File Explorer", link);
        var chrome = new PinnedApp(AppKey.FromPath(@"C:\Chrome\chrome.exe"), "Google Chrome", @"C:\Chrome\chrome.exe");
        Assert.Equal(BuiltinApps.Explorer, BuiltinApps.Resolve(pinned));
        Assert.Equal(TileArt.Folder, BuiltinApps.ArtFor(@"path:c:\windows\explorer.exe"));
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            new SettingsStore(file).Save(new() { Pins = [BuiltinApps.Explorer, pinned, chrome] });
            Assert.Equal([BuiltinApps.Explorer, chrome], new SettingsStore(file).Load()!.Pins);
            new SettingsStore(file).Save(new() { Pins = [chrome, pinned] });
            Assert.Equal([chrome, BuiltinApps.Explorer], new SettingsStore(file).Load()!.Pins);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Dock_naik_dari_tepi_bawah_dan_turun_setelah_ditinggalkan()
    {
        var dock = new DockReveal(TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(450));
        var start = new DateTime(2026, 12, 24, 9, 0, 0);
        bool At(int ms, bool covered, bool near) => dock.Step(start.AddMilliseconds(ms), covered, near);

        Assert.False(At(0, covered: false, near: false)); // desktop kosong: tampil, tanpa memantau kursor
        Assert.True(dock.IsUp);

        Assert.True(At(1000, covered: true, near: false)); // jendela dimaksimalkan
        Assert.True(dock.IsUp);
        Assert.False(At(1450, covered: true, near: false));
        Assert.False(dock.IsUp);

        Assert.True(At(2000, covered: true, near: true)); // kursor hanya lewat
        Assert.False(At(2100, covered: true, near: false));
        Assert.True(At(2200, covered: true, near: true)); // hitungannya mulai dari awal lagi
        Assert.True(At(2300, covered: true, near: true));
        Assert.False(dock.IsUp);
        Assert.True(At(2350, covered: true, near: true));
        Assert.True(dock.IsUp);

        Assert.True(At(9000, covered: true, near: true)); // selama dipakai tidak turun
        Assert.True(At(9100, covered: true, near: false));
        Assert.True(At(9400, covered: true, near: true)); // kembali sebelum turun
        Assert.True(At(9800, covered: true, near: false));
        Assert.True(dock.IsUp);
        Assert.False(At(10250, covered: true, near: false));
        Assert.False(dock.IsUp);

        At(10300, covered: false, near: false); // jendelanya ditutup
        Assert.True(dock.IsUp);
    }

    [Theory]
    [InlineData(0x15CF0000, true)]  // browser atau Notepad yang dimaksimalkan
    [InlineData(0x15000000, false)] // browser layar penuh: tanda maksimal masih ada, bingkainya dilepas
    [InlineData(0x95000000, true)]  // aplikasi tanpa bingkai yang dimaksimalkan
    [InlineData(0x94000000, false)] // game atau video layar penuh
    [InlineData(0x14CF0000, false)] // jendela biasa
    public void Maksimal_dibedakan_dari_layar_penuh(long style, bool expected) => Assert.Equal(expected, DockLayout.IsMaximized(style));

    [Theory]
    [InlineData("true", WhenCovered.Sembunyi)]
    [InlineData("false", WhenCovered.Tetap)]
    public void Pilihan_mengecil_dari_versi_lama_diteruskan(string old, WhenCovered expected)
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(file, $$"""{ "ShrinkForWindows": {{old}} }""");
            var store = new SettingsStore(file);
            var settings = store.Load()!;
            Assert.Equal(expected, settings.WhenCovered);
            settings.WhenCovered = WhenCovered.Mengecil;
            store.Save(settings);
            Assert.DoesNotContain("ShrinkForWindows", File.ReadAllText(file));
            Assert.Equal(WhenCovered.Mengecil, store.Load()!.WhenCovered);
        }
        finally { File.Delete(file); }
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void Pegas_sampai_di_tujuan_tanpa_meloncat(int hertz)
    {
        var spring = new Spring(0);
        double before = 0, highest = 0;
        int frames = 0;
        while (!spring.Step(1, 1.0 / hertz, 0.44, 0.92, 0.0005))
        {
            Assert.True(Math.Abs(spring.Value - before) < 0.17); // tidak ada langkah yang terlalu jauh
            (before, highest) = (spring.Value, Math.Max(highest, spring.Value));
            Assert.True(++frames < hertz * 2); // berhenti dalam dua detik
        }
        Assert.Equal((1, 0), (spring.Value, spring.Speed));
        Assert.True(highest < 1.01); // pantulan halaman nyaris tidak terlihat
        Assert.InRange(frames / (double)hertz, 0.3, 1);
    }

    [Fact]
    public void Pegas_meneruskan_kecepatan_saat_tujuannya_berganti()
    {
        var spring = new Spring(0);
        for (int i = 0; i < 8; i++) spring.Step(1, 1 / 60.0, 0.44, 0.92, 0.0005);
        double speed = spring.Speed, value = spring.Value;
        spring.Step(2, 1 / 60.0, 0.44, 0.92, 0.0005); // pengguna scroll lagi sebelum sampai
        Assert.True(speed > 1 && spring.Speed > speed && spring.Value > value);
        for (int i = 0; i < 120; i++) spring.Step(0, 1 / 60.0, 0.44, 0.92, 0.0005);
        Assert.Equal(0, spring.Value);
    }

    [Fact]
    public void Halaman_berganti_tiap_delapan_detik_kecuali_sedang_dipakai()
    {
        var turn = new PageTurn();
        var start = new DateTime(2026, 12, 24, 9, 0, 0);
        double Left(double at) => turn.Left(start.AddSeconds(at), 8).TotalSeconds;

        turn.Restart(start);
        Assert.Equal(8, Left(0));
        Assert.Equal(0, Left(8));

        turn.Moved(start.AddSeconds(7.5)); // kursor baru bergerak, mungkin mau mengklik
        Assert.Equal(1, Left(8));
        Assert.Equal(0, Left(9));

        turn.Restart(start.AddSeconds(8.5)); // tombolnya diklik
        Assert.Equal(7.5, Left(9));
        turn.Moved(start.AddSeconds(10)); // gerakan di awal tidak memperpanjang hitungannya
        Assert.Equal(6.5, Left(10));
    }

    [Theory]
    [InlineData("{}", 8)]
    [InlineData("""{ "PageSeconds": 0 }""", 0)]
    [InlineData("""{ "PageSeconds": 1 }""", 8)]
    public void Jeda_ganti_halaman_dibaca_dari_pengaturan(string json, int expected)
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(file, json);
            Assert.Equal(expected, new SettingsStore(file).Load()!.PageSeconds);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Bar_ikon_notch_mulai_sembunyi_dan_muncul_saat_didekati()
    {
        var bar = new DockReveal(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(400), up: false);
        var start = new DateTime(2026, 12, 24, 9, 0, 0);
        bool At(int ms, bool hide, bool near) { bar.Step(start.AddMilliseconds(ms), hide, near); return bar.IsUp; }

        Assert.False(At(0, hide: true, near: false));
        Assert.False(At(5000, hide: true, near: false)); // kursor di isi halaman
        Assert.False(At(5050, hide: true, near: true));
        Assert.True(At(5150, hide: true, near: true));
        Assert.True(At(5200, hide: true, near: false)); // baru saja ditinggalkan
        Assert.False(At(5600, hide: true, near: false));
        Assert.True(At(5650, hide: false, near: false)); // pilihannya dimatikan: selalu tampil
        Assert.True(new DockSettings().HideNotchBar);
    }
}
