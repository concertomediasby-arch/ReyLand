using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ConcertoDock.Core;
using ConcertoDock.Services;
using Path = System.Windows.Shapes.Path;

namespace ConcertoDock.Views;

public partial class SettingsWindow
{
    internal const string PrayerPage = "Jadwal salat", WeatherPage = "Cuaca", WaterPage = "Air minum", WidgetPage = "Widget";

    private readonly List<string> _words = [];
    private int _groups;

    private void BuildPages()
    {
        AddPage("PERANGKAT", "Umum", "Cara Concerto Dock berjalan di Windows.",
            "M14.6,9 A5.6,5.6 0 1 1 3.4,9 A5.6,5.6 0 1 1 14.6,9 M11.3,9 A2.3,2.3 0 1 1 6.7,9 A2.3,2.3 0 1 1 11.3,9 M9,1.2 V3.4 M9,14.6 V16.8 M1.2,9 H3.4 M14.6,9 H16.8 M3.5,3.5 L5,5 M13,13 L14.5,14.5 M14.5,3.5 L13,5 M5,13 L3.5,14.5",
            Hero(),
            Card("Taskbar",
                Switch("Gantikan taskbar Windows", "Taskbar disembunyikan di layar utama, dan kembali begitu dock ditutup.", s => s.ReplaceTaskbar, (s, on) => s.ReplaceTaskbar = on)),
            Card("Startup",
                Switch("Jalankan saat masuk Windows", "Concerto Dock terbuka sendiri setelah laptop dinyalakan.", _ => SystemStatus.StartsWithWindows, (_, on) => SystemStatus.StartsWithWindows = on)),
            Card("Aplikasi",
                ButtonRow("Keluar dari Concerto Dock", "Dock dan notch ditutup, taskbar Windows kembali.", "Keluar", _dock.Close)));

        AddPage("PERANGKAT", "Tampilan", "Warna dock, dan warna jendela ini.",
            "M16,9 A7,7 0 1 1 2,9 A7,7 0 1 1 16,9 Z|M9,2 A7,7 0 0 0 9,16 Z",
            Card("Tema dock", ThemeCards()),
            Card("Jendela pengaturan",
                Choice("Tampilan jendela ini", "Bisa juga lewat tombol bulan atau matahari di kanan atas.", [("Gelap", true), ("Terang", false)], s => s.DarkSettings, (s, dark) => s.DarkSettings = dark)));

        _words.Add("rak file shelf titip seret drag drop otomatis berganti geser slide");
        AddPage("PERANGKAT", "Notch", "Kapsul hitam di tepi atas layar.",
            "M3,2.5 H15 A1.5,1.5 0 0 1 16.5,4 V12 A1.5,1.5 0 0 1 15,13.5 H3 A1.5,1.5 0 0 1 1.5,12 V4 A1.5,1.5 0 0 1 3,2.5 Z M6,16.2 H12|M5.5,2.5 H12.5 V4 A2,2 0 0 1 10.5,6 H7.5 A2,2 0 0 1 5.5,4 Z",
            Card(null,
                Switch("Tampilkan notch", "Berisi jam, musik, fokus, air minum, tugas, kalender, jadwal salat, cuaca, rak file, clipboard, dan kontrol cepat.", s => s.ShowNotch, (s, on) => s.ShowNotch = on)),
            Card("Perilaku",
                Switch("Buka saat disentuh kursor", "Kalau dimatikan, notch dibuka dengan klik.", s => s.NotchOnHover, (s, on) => s.NotchOnHover = on, s => s.ShowNotch),
                Switch("Sembunyikan bar ikon", "Muncul saat kursor diarahkan ke bagian bawah notch.", s => s.HideNotchBar, (s, on) => s.HideNotchBar = on, s => s.ShowNotch),
                Choice("Ganti halaman otomatis", "Selama notch terbuka. Klik, scroll, dan ketikan mengulang hitungannya.",
                    [.. PageTurn.Choices.Select(n => (n == 0 ? "Mati" : $"{n} detik", n))], s => s.PageSeconds, (s, n) => s.PageSeconds = n, s => s.ShowNotch),
                Switch("Panel lebih besar", "Sama dengan tombol panah di kanan atas notch.", s => s.LargeNotch, (s, on) => s.LargeNotch = on, s => s.ShowNotch),
                Switch("Mengecil saat tidak dipakai", "Jadi garis tipis setelah 5 detik. Muncul lagi saat disentuh, atau saat lagu berganti.", s => s.RestNotch, (s, on) => s.RestNotch = on, s => s.ShowNotch),
                Switch("Tipiskan saat jendela memenuhi layar", "Supaya tab browser di belakangnya tetap bisa diklik.", s => s.SlimNotch, (s, on) => s.SlimNotch = on, s => s.ShowNotch)),
            Card("Rak file",
                Switch("Lepas dari rak setelah diseret keluar", "File aslinya tidak pernah dipindah atau dihapus.", s => s.ShelfRemoveUsed, (s, on) => s.ShelfRemoveUsed = on, s => s.ShowNotch)));

        _words.Add("pesan whatsapp email surel chat pemberitahuan toast banner jangan ganggu privasi");
        AddPage("PERANGKAT", "Notifikasi", "Pesan dan pemberitahuan dari aplikasi lain, tampil sebentar di notch.",
            "M9,1.8 A4.7,4.7 0 0 0 4.3,6.5 V9.6 L2.8,12.4 H15.2 L13.7,9.6 V6.5 A4.7,4.7 0 0 0 9,1.8 Z M7,14.8 A2.1,2.1 0 0 0 11,14.8",
            Card(null,
                Switch("Tampilkan di notch", "Klik notifikasinya untuk membuka aplikasi pengirimnya.", s => s.Notices, (s, on) => s.Notices = on, s => s.ShowNotch),
                Switch("Sembunyikan isi", "Hanya nama aplikasinya yang terlihat, misalnya saat layarmu dilihat orang lain.", s => s.HideNoticeText, (s, on) => s.HideNoticeText = on, s => s.Notices && s.ShowNotch)),
            Card("Windows", NoticeAccessRow(),
                ButtonRow("Supaya tidak muncul dua kali", "Nyalakan Do not disturb di Windows. Notifikasinya langsung masuk ke pusat notifikasi, tanpa muncul di pojok layar.", "Buka setelan", () => SystemStatus.Open("ms-settings:notifications"))),
            Card("Privasi",
                Info("Hanya di laptop ini", "Dibaca dari Windows tiap 2 detik, ditampilkan, lalu dilupakan. Isinya tidak disimpan atau dikirim ke mana pun.")));

        _words.Add("auto hide otomatis turun naik muncul hilang");
        AddPage("PERANGKAT", "Dock", "Baris ikon di bawah layar.",
            "M3,3 H15 A1.5,1.5 0 0 1 16.5,4.5 V13.5 A1.5,1.5 0 0 1 15,15 H3 A1.5,1.5 0 0 1 1.5,13.5 V4.5 A1.5,1.5 0 0 1 3,3 Z M5.5,11.5 H12.5",
            Card("Perilaku",
                Choice("Saat areanya ditempati jendela", "Sembunyi: dock naik saat kursor menyentuh tepi bawah layar.",
                    [("Sembunyi", WhenCovered.Sembunyi), ("Mengecil", WhenCovered.Mengecil), ("Tetap besar", WhenCovered.Tetap)], s => s.WhenCovered, (s, when) => s.WhenCovered = when),
                Choice("Pembesaran ikon", "Saat kursor melewati dock.", [.. Enum.GetValues<MagnifyLevel>().Select(l => (l.ToString(), l))], s => s.Magnify, (s, level) => s.Magnify = level)),
            Card("Sematan", BuiltinsRow(),
                Info("Menyematkan aplikasi lain", "Seret aplikasi, folder, atau pintasan ke dock. Klik kanan ikonnya untuk menggeser atau melepas sematan.")));

        AddPage("PERANGKAT", "Baris modul", "Kartu di atas dock. Bisa juga dipilih lewat tombol + di baris itu.",
            "M3,2 H7 V7 H2 V3 A1,1 0 0 1 3,2 Z M11,2 H15 A1,1 0 0 1 16,3 V7 H11 Z M2,11 H7 V16 H3 A1,1 0 0 1 2,15 Z M11,11 H16 V15 A1,1 0 0 1 15,16 H11 Z",
            Card(null,
                Switch("Tampilkan baris modul", "Muncul di atas dock, selama dock tidak mengecil.", s => s.ShowModules, (s, on) => s.ShowModules = on)),
            Card("Kartu yang tampil",
                Module(ModuleKind.Jam, "Klik untuk membuka kalender di notch."),
                Module(ModuleKind.Musik, "Judul, gambar, dan tombol lagu yang sedang diputar."),
                Module(ModuleKind.Baterai, "Persen baterai dan tanda sedang diisi."),
                Module(ModuleKind.Sistem, "Pemakaian prosesor dan memori. Klik untuk membuka Task Manager."),
                Module(ModuleKind.Fokus, "Sisa waktu fokus, dengan tombol mulai dan jeda."),
                Module(ModuleKind.Tugas, "Tugas berikutnya dan jumlah yang belum selesai."),
                Module(ModuleKind.Salat, "Salat berikutnya dan hitungan mundurnya."),
                Module(ModuleKind.Cuaca, "Suhu dan cuaca sekarang di kotamu."),
                Module(ModuleKind.Air, "Jumlah minum hari ini, dengan tombol + untuk mencatat.")));

        _words.Add("galeri gambar album slideshow bingkai note memo sticky tulis");
        AddPage("PERANGKAT", WidgetPage, "Kartu di desktop, di belakang semua jendela.",
            "M4,2.5 H14 A2,2 0 0 1 16,4.5 V13.5 A2,2 0 0 1 14,15.5 H4 A2,2 0 0 1 2,13.5 V4.5 A2,2 0 0 1 4,2.5 Z M10,8.8 H16 M10,2.5 V15.5|M5.2,5.5 H7 V12.5 H5.2 Z",
            Card(null,
                Switch("Tampilkan widget", "Mematikan ini tidak menghapus susunannya.", s => s.ShowWidgets, (s, on) => s.ShowWidgets = on),
                Choice("Ukuran", null, [.. Enum.GetValues<WidgetScale>().Select(l => (l.ToString(), l))], s => s.WidgetScale, (s, scale) => s.WidgetScale = scale, s => s.ShowWidgets)),
            Card("Widget di desktop", [.. Enum.GetValues<WidgetKind>().Select(WidgetRow), WidgetNote()]),
            Card("Widget Foto",
                PhotoFolderRow(),
                Choice("Ganti foto tiap", null, [.. Photos.Intervals.Select(m => (m < 60 ? $"{m} mnt" : m < 1440 ? $"{m / 60} jam" : "1 hari", m))], s => s.PhotoMinutes, (s, m) => s.PhotoMinutes = m)));

        AddPage("MEDIA", "Musik", "Lagu dari Spotify, browser, atau pemutar lain yang terbaca oleh Windows.",
            "M6.5,13.6 V4.2 L15,2.4 V11.8 M6.5,13.6 A2.3,1.9 0 1 1 1.9,13.6 A2.3,1.9 0 1 1 6.5,13.6 M15,11.8 A2.3,1.9 0 1 1 10.4,11.8 A2.3,1.9 0 1 1 15,11.8",
            Card(null,
                Switch("Tampilkan lagu di notch", "Gambar lagu dan batang musik saat notch tertutup.", s => s.NotchMusic, (s, on) => s.NotchMusic = on, s => s.ShowNotch),
                Module(ModuleKind.Musik, "Judul dan tombol lagu di atas dock.", "Tampilkan lagu di baris modul"),
                ButtonRow("Suara Windows", "Pilih speaker, headphone, dan volume tiap aplikasi.", "Buka", () => SystemStatus.Open("ms-settings:sound"))));

        AddPage("HARIAN", "Daftar tugas", "Tugas ditulis dan dicentang di halaman Tugas pada notch.",
            "M2,4.2 L3.6,5.8 L6.6,2.6 M10,4.2 H16 M2,12.2 L3.6,13.8 L6.6,10.6 M10,12.2 H16",
            Card(null, TaskRows()));

        AddPage("HARIAN", "Fokus", "Timer Pomodoro. Sesi yang sedang berjalan tidak ikut berubah.",
            "M15,10.4 A6,6 0 1 1 3,10.4 A6,6 0 1 1 15,10.4 M9,10.4 V7 M7,1.6 H11 M9,1.6 V4.4",
            Card("Lama sesi",
                Choice("Fokus", null, Minutes(15, 25, 45, 60), s => s.Focus.Focus, (s, m) => s.Focus = s.Focus with { Focus = m }),
                Choice("Istirahat", null, Minutes(3, 5, 10, 15), s => s.Focus.ShortBreak, (s, m) => s.Focus = s.Focus with { ShortBreak = m }),
                Choice("Istirahat panjang", $"Setelah {FocusTimer.RoundsPerLongBreak} kali fokus.", Minutes(15, 20, 30, 45), s => s.Focus.LongBreak, (s, m) => s.Focus = s.Focus with { LongBreak = m })),
            Card("Pengingat",
                Switch("Bunyikan suara saat sesi selesai", "Kalau dimatikan, notch tetap terbuka sebentar sebagai tanda.", s => s.FocusSound, (s, on) => s.FocusSound = on)));

        _words.Add("air putih gelas botol liter hidrasi haus water ingatkan");
        AddPage("HARIAN", WaterPage, "Catat minum lewat halaman Air Minum di notch atau kartunya di dock.",
            "M9,1.8 C9,1.8 3.6,7.8 3.6,11.2 A5.4,5.3 0 0 0 14.4,11.2 C14.4,7.8 9,1.8 9,1.8 Z M6.4,11.6 A2.7,2.6 0 0 0 8.6,14",
            Card("Target",
                Choice("Target harian", null, [.. WaterPlan.Goals.Select(ml => (WaterPlan.Liters(ml), ml))], s => s.Water.Goal, (s, ml) => s.Water.Goal = ml),
                Choice("Sekali catat", "Isi gelas atau botol yang biasa kamu pakai.", [.. WaterPlan.Glasses.Select(ml => ($"{ml} ml", ml))], s => s.Water.Glass, (s, ml) => s.Water.Glass = ml)),
            Card("Pengingat",
                Switch("Ingatkan untuk minum", "Muncul satu baris di notch. Berhenti kalau target hari ini tercapai, dan menunggu selama ada aplikasi layar penuh.", s => s.Water.Remind, (s, on) => s.Water.Remind = on, s => s.ShowNotch),
                Choice("Jarak pengingat", "Dihitung dari minum yang terakhir dicatat.", [("30 mnt", 30), ("1 jam", 60), ("1,5 jam", 90), ("2 jam", 120)], s => s.Water.Every, (s, m) => s.Water.Every = m, WaterReminds),
                Choice("Mulai jam", null, Hours(WaterPlan.Starts), s => s.Water.From, (s, hour) => s.Water.From = hour, WaterReminds),
                Choice("Sampai jam", null, Hours(WaterPlan.Ends), s => s.Water.Until, (s, hour) => s.Water.Until = hour, WaterReminds),
                Switch("Bunyikan suara", "Kalau dimatikan, pengingatnya muncul tanpa suara.", s => s.Water.Sound, (s, on) => s.Water.Sound = on, WaterReminds)),
            Card("Tampilan",
                Module(ModuleKind.Air, "Jumlah minum hari ini di atas dock, dengan tombol + untuk mencatat.", "Tampilkan di baris modul")));

        _words.Add("sholat shalat solat ibadah azan adzan maghrib dzuhur dhuhur ashar subuh isya imsak");
        AddPage("HARIAN", PrayerPage, "Dihitung di laptop ini dengan kriteria Kemenag, tanpa internet.",
            "M2.5,16 V9.4 C2.5,6 6,5.4 9,2.4 C12,5.4 15.5,6 15.5,9.4 V16 Z M7,16 V12.6 A2,2 0 0 1 11,12.6 V16",
            Card("Kota", CityPicker(ModuleKind.Salat, PrayersToday),
                Switch("Hitung sebagai dataran tinggi", "Magrib sekitar 4 menit lebih lambat dan Terbit lebih awal. Ubah kalau jadwal di sini berbeda dari jadwal resmi di kotamu.",
                    s => s.City?.Highland == true, (s, on) => s.City = s.City is { } city ? city with { Highland = on } : null, s => s.City is not null)),
            Card("Tampilan",
                Module(ModuleKind.Salat, "Salat berikutnya dan hitungan mundurnya di atas dock.", "Tampilkan di baris modul")),
            Card("Pengingat",
                Switch("Bunyikan suara saat waktunya", "Kalau dimatikan, notch tetap terbuka sebentar sebagai tanda.", s => s.PrayerSound, (s, on) => s.PrayerSound = on, s => s.City is not null),
                Choice("Ingatkan sebelumnya", null, [("Mati", 0), .. Minutes(5, 10, 15)], s => s.PrayerReminder, (s, m) => s.PrayerReminder = m, s => s.City is not null)));

        _words.Add("hujan panas suhu prakiraan ramalan kota");
        AddPage("HARIAN", WeatherPage, "Suhu sekarang dan prakiraan empat hari, dari Open-Meteo.com.",
            "M5.4,14.6 A3.4,3.4 0 0 1 5.2,7.9 A4.3,4.3 0 0 1 13.2,7.5 A3.6,3.6 0 0 1 13.2,14.6 Z M11.4,3.2 A3,3 0 0 1 16.2,6.8",
            Card("Kota", CityPicker(ModuleKind.Cuaca, WeatherNow)),
            Card("Data dan tampilan",
                Switch("Ambil cuaca dari internet", "Tiap 30 menit selama aplikasi menyala. Yang dikirim ke Open-Meteo hanya letak pusat kota itu, bukan lokasi laptopmu.", s => s.Weather, (s, on) => s.Weather = on),
                Module(ModuleKind.Cuaca, "Suhu dan cuaca sekarang di atas dock.", "Tampilkan di baris modul")));

        _words.Add("salin tempel copy paste riwayat kata sandi password");
        AddPage("UTILITAS", "Clipboard", "Riwayat teks, gambar, dan file yang kamu salin.",
            "M5.5,3 H4 A1.5,1.5 0 0 0 2.5,4.5 V14.5 A1.5,1.5 0 0 0 4,16 H14 A1.5,1.5 0 0 0 15.5,14.5 V4.5 A1.5,1.5 0 0 0 14,3 H12.5 M6.5,1.8 H11.5 V4.8 H6.5 Z M5.8,8.6 H12.2 M5.8,11.8 H9.6",
            Card(null,
                Switch("Catat yang disalin", "Kalau dimatikan, riwayatnya langsung dihapus.", s => s.Clipboard, (s, on) => s.Clipboard = on, s => s.ShowNotch)),
            Card("Yang disimpan",
                Switch("Gambar juga", "Misalnya tangkapan layar. Ini yang paling banyak memakai RAM.", s => s.ClipboardImages, (s, on) => s.ClipboardImages = on, s => s.Clipboard && s.ShowNotch),
                Choice("Jumlah salinan", $"Semuanya dibatasi {ClipHistory.Budget >> 20} MB. Yang paling lama dibuang lebih dulu.", [.. ClipHistory.Limits.Select(n => (n.ToString(), n))], s => s.ClipboardLimit, (s, n) => s.ClipboardLimit = n, s => s.Clipboard && s.ShowNotch),
                ClearClipsRow()),
            Card("Privasi",
                Info("Hanya di memori", "Tidak pernah ditulis ke disk atau dikirim ke internet, dan hilang saat Concerto Dock ditutup."),
                Info("Kata sandi", "Salinan yang ditandai rahasia oleh aplikasinya tidak dicatat, misalnya dari jendela Incognito Chrome. Tidak semua aplikasi memberi tanda itu, jadi hapus kartunya kalau ada kata sandi yang ikut tercatat.")));

        AddPage("UTILITAS", "Pintasan", "Gerakan mouse dan tombol yang bisa dipakai.",
            "M3,4 H15 A1.5,1.5 0 0 1 16.5,5.5 V12.5 A1.5,1.5 0 0 1 15,14 H3 A1.5,1.5 0 0 1 1.5,12.5 V5.5 A1.5,1.5 0 0 1 3,4 Z M4.6,7.4 H4.7 M7.5,7.4 H7.6 M10.4,7.4 H10.5 M13.3,7.4 H13.4 M6,11 H12",
            Card("Notch",
                Hint("Ganti halaman", "Scroll"),
                Hint("Titipkan file di rak", "Seret ke notch"),
                Hint("Tutup saat menulis tugas", "Esc")),
            Card("Dock",
                Hint("Buka, pindah, atau kecilkan jendela", "Klik"),
                Hint("Buka jendela baru", "Shift + klik", "Klik tengah"),
                Hint("Daftar jendela, geser, dan lepas sematan", "Klik kanan"),
                Hint("Sematkan aplikasi atau folder", "Seret ke dock")),
            Card("Jendela ini",
                Hint("Cari pengaturan", "Ctrl + F")));

        AddPage("", "Tentang", "Versi, data, dan catatan masalah.",
            "M16,9 A7,7 0 1 1 2,9 A7,7 0 1 1 16,9 Z M9,8.4 V12.6 M9,5.5 V5.6",
            Card(null,
                Info("Concerto Dock", "Versi " + AppVersion),
                ButtonRow("Data di laptop ini", "Pengaturan, sematan, tugas, catatan minum hari ini, kota, dan letak file di rak disimpan di satu folder. Riwayat clipboard dan notifikasi hanya ada di memori. Internet hanya dipakai untuk mengambil cuaca.", "Buka folder", () => SystemStatus.Open(AppPaths.Data)),
                ErrorRow(),
                Info("Sumber data cuaca", "Open-Meteo.com, dengan lisensi CC BY 4.0."),
                Info("Sumber data kota", "Letak dan ketinggian kabupaten/kota dari geografis (lisensi MIT) dan GeoNames (CC BY 4.0)."),
                Info("Font", "Inter, dengan lisensi SIL Open Font License 1.1.")));
    }

    private static bool WaterReminds(DockSettings settings) => settings.Water.Remind && settings.ShowNotch;
    private static (string, int)[] Hours(int[] options) => [.. options.Select(h => ($"{h:00}.00", h))];
    private static (string, int)[] Minutes(params int[] options) => [.. options.Select(m => ($"{m} mnt", m))];

    private void AddPage(string group, string title, string about, string icon, params UIElement[] parts)
    {
        var body = new StackPanel();
        foreach (var part in parts) body.Children.Add(part);
        var shapes = icon.Split('|'); // garis, lalu bagian yang diisi penuh kalau ada
        var picture = new Grid { Width = 18, Height = 18 };
        picture.Children.Add(new Path { Style = (Style)FindResource("Glyph"), Width = 18, Height = 18, Data = Geometry.Parse(shapes[0]) });
        if (shapes.Length > 1) picture.Children.Add(new Path { Data = Geometry.Parse(shapes[1]) }.With(Shape.FillProperty, "Text"));
        var nav = new RadioButton
        {
            Style = (Style)FindResource("NavItem"), GroupName = "Nav",
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { picture, new TextBlock { Text = title, Margin = new(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } } },
        };
        AutomationProperties.SetName(nav, title);
        _pages.Add(new(group, title, about, body, string.Join(' ', [title, about, .. _words]), nav));
        _words.Clear();
    }

    // ---- Bagian yang dipakai berulang ----

    /// <summary>Kartu dengan garis tipis di antara barisnya.</summary>
    private StackPanel Card(string? label, params UIElement[] rows)
    {
        var inside = new StackPanel();
        foreach (var row in rows)
        {
            if (inside.Children.Count > 0) inside.Children.Add(new Border { Height = 1, Margin = new(18, 0, 18, 0) }.With(Border.BackgroundProperty, "Line"));
            inside.Children.Add(row);
        }
        var card = new StackPanel { Margin = new(0, 0, 0, 16) };
        if (label is not null)
        {
            _words.Add(label);
            card.Children.Add(new TextBlock { Text = label, FontSize = 13, Margin = new(7, 0, 0, 8) }.With(TextBlock.ForegroundProperty, "Muted"));
        }
        card.Children.Add(new Border { CornerRadius = new(13), BorderThickness = new(1), Child = inside }.With(Border.BackgroundProperty, "Card").With(Border.BorderBrushProperty, "Line"));
        return card;
    }

    private StackPanel Words(string title, string? about, out TextBlock titleText, out TextBlock aboutText)
    {
        _words.Add(title);
        if (about is not null) _words.Add(about);
        titleText = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap };
        aboutText = new TextBlock { Text = about, FontSize = 12.5, Margin = new(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap, Visibility = about is null ? Visibility.Collapsed : Visibility.Visible }.With(TextBlock.ForegroundProperty, "Muted");
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { titleText, aboutText } };
    }

    private static readonly Thickness RowPadding = new(18, 13, 18, 13);

    private CheckBox Switch(string title, string about, Func<DockSettings, bool> get, Action<DockSettings, bool> set, Func<DockSettings, bool>? enabled = null)
    {
        var row = new CheckBox { Style = (Style)FindResource("SwitchRow"), Margin = RowPadding, Content = Words(title, about, out _, out _) };
        AutomationProperties.SetName(row, title);
        AutomationProperties.SetHelpText(row, about);
        row.Click += (_, _) => _dock.Change(s => set(s, row.IsChecked == true));
        _syncs.Add(() =>
        {
            row.IsChecked = get(_settings);
            row.IsEnabled = enabled?.Invoke(_settings) ?? true;
        });
        return row;
    }

    private CheckBox Module(ModuleKind module, string about, string? title = null) => Switch(title ?? DockWindow.ModuleNames[module], about,
        s => s.Modules.Contains(module), (s, on) => { if (on != s.Modules.Contains(module)) s.ToggleModule(module); }, s => s.ShowModules);

    private CheckBox WidgetRow(WidgetKind kind) => Switch(WidgetHost.Names[kind], kind switch
        {
            WidgetKind.Jam => "Jam bundar dengan jarum detik.",
            WidgetKind.Tanggal => "Hari, bulan, dan tanggal besar.",
            WidgetKind.Kalender => "Satu bulan, dengan salat berikutnya dan tugas.",
            WidgetKind.Cuaca => "Cuaca sekarang dan empat hari ke depan.",
            WidgetKind.Salat => "Salat berikutnya dan jadwal hari ini.",
            WidgetKind.Musik => "Lagu yang sedang diputar, dengan tombolnya.",
            WidgetKind.Tugas => "Tugas yang bisa langsung dicentang.",
            WidgetKind.Fokus => "Sisa waktu fokus, dengan tombol mulai dan jeda.",
            WidgetKind.Air => "Jumlah minum hari ini, dengan tombol untuk mencatat.",
            WidgetKind.Baterai => "Persen baterai dan tanda sedang diisi.",
            WidgetKind.Foto => "Foto dari satu folder, berganti sendiri.",
            WidgetKind.Catatan => "Ditulis langsung di desktop. Isinya tetap ada walau widgetnya dihapus.",
            _ => "Pemakaian prosesor dan memori.",
        },
        s => s.Widgets.Any(w => w.Kind == kind), (s, on) => { if (on != s.Widgets.Any(w => w.Kind == kind)) s.ToggleWidget(kind, _dock.Widgets.Grid); }, s => s.ShowWidgets);

    private DockPanel NoticeAccessRow()
    {
        var row = ButtonRow("Izin membaca notifikasi", "", "Buka setelan", () => SystemStatus.Open("ms-settings:privacy-notifications"), out _, out var about, out _);
        about.Visibility = Visibility.Visible;
        _syncs.Add(() => about.Text = _dock.Notices.State switch
        {
            NoticeState.Jalan => "Sudah diizinkan oleh Windows.",
            NoticeState.Ditolak => "Belum diizinkan. Nyalakan akses notifikasi di setelan Windows, lalu tunggu sebentar.",
            NoticeState.TidakAda => "Windows di laptop ini tidak menyediakan akses notifikasi.",
            _ => "Diperiksa setelah pilihan di atas dinyalakan.",
        });
        return row;
    }

    private DockPanel PhotoFolderRow()
    {
        var row = ButtonRow("Folder foto", "Subfolder di dalamnya ikut dibaca. Fotonya tidak disalin, diubah, atau dikirim ke mana pun.", "Pilih", () => _dock.PickPhotoFolder(this), out _, out var about, out _);
        string how = about.Text;
        _syncs.Add(() =>
        {
            var photos = _dock.Widgets.Photos;
            string state = photos.State switch
            {
                PhotoState.Ada => $" ({photos.Count:N0} foto)",
                PhotoState.Kosong => " (belum ada foto)",
                PhotoState.TakTerbaca => $" ({photos.Count:N0} foto, tidak ada yang bisa dibuka)",
                PhotoState.BelumTerunduh => " (fotonya masih di OneDrive, belum ada di laptop)",
                PhotoState.Hilang => " (foldernya tidak ditemukan)",
                _ => "",
            };
            about.Text = _settings.PhotoFolder is { } folder ? $"{folder}{state}\n{how}" : how;
        });
        return row;
    }

    /// <summary>Cara menatanya, atau widget yang tidak kebagian tempat.</summary>
    private StackPanel WidgetNote()
    {
        const string how = "Seret widget untuk memindahkannya. Klik kanan untuk mengubah ukuran atau menghapusnya.";
        var row = Words("Menata widget", how, out var title, out var about);
        row.Margin = RowPadding;
        _syncs.Add(() =>
        {
            var missing = _dock.Widgets.Missing;
            title.Text = missing.Count == 0 ? "Menata widget" : "Belum muat: " + string.Join(", ", missing.Select(k => WidgetHost.Names[k]));
            about.Text = missing.Count == 0 ? how : "Pilih ukuran yang lebih kecil di atas, atau hapus widget lain. " + how;
        });
        return row;
    }

    /// <summary>Judul di atas, deretan pilihan di bawahnya.</summary>
    private StackPanel Choice<T>(string title, string? about, (string Label, T Value)[] options, Func<DockSettings, T> get, Action<DockSettings, T> set, Func<DockSettings, bool>? enabled = null)
    {
        var row = new UniformGrid { Rows = 1 };
        string group = "Pilihan" + _groups++;
        foreach (var (label, value) in options)
        {
            _words.Add(label);
            var option = new RadioButton { Style = (Style)FindResource("SegmentItem"), GroupName = group, Content = label };
            AutomationProperties.SetName(option, $"{title}: {label}");
            option.Click += (_, _) => _dock.Change(s => set(s, value));
            _syncs.Add(() => option.IsChecked = Equals(get(_settings), value));
            row.Children.Add(option);
        }
        var words = Words(title, about, out _, out _);
        words.Margin = new(18, 13, 18, 10);
        var bar = new Border { CornerRadius = new(12), Padding = new(3), Margin = new(8, 0, 8, 8), Child = row }.With(Border.BackgroundProperty, "Segment");
        var choice = new StackPanel { Children = { words, bar } };
        if (enabled is not null) _syncs.Add(() => (choice.IsEnabled, choice.Opacity) = enabled(_settings) ? (true, 1) : (false, 0.45));
        return choice;
    }

    private DockPanel ButtonRow(string title, string about, string button, Action run) => ButtonRow(title, about, button, run, out _, out _, out _);

    private DockPanel ButtonRow(string title, string about, string button, Action run, out TextBlock titleText, out TextBlock aboutText, out Button pill)
    {
        pill = new Button { Style = (Style)FindResource("PillButton"), Content = button, Margin = new(20, 0, 0, 0) };
        AutomationProperties.SetName(pill, $"{button}: {title}");
        pill.Click += (_, _) => run();
        DockPanel.SetDock(pill, Dock.Right);
        return new DockPanel { Margin = RowPadding, Children = { pill, Words(title, about, out titleText, out aboutText) } };
    }

    private StackPanel Info(string title, string about)
    {
        var row = Words(title, about, out _, out _);
        row.Margin = RowPadding;
        return row;
    }

    private DockPanel Hint(string what, params string[] keys)
    {
        _words.Add(what);
        _words.AddRange(keys);
        var caps = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (string key in keys)
            caps.Children.Add(new Border { CornerRadius = new(7), Padding = new(10, 4, 10, 5), Margin = new(8, 0, 0, 0), Child = new TextBlock { Text = key, FontSize = 12.5 } }.With(Border.BackgroundProperty, "Field"));
        DockPanel.SetDock(caps, Dock.Right);
        return new DockPanel { Margin = new(18, 10, 18, 10), Children = { caps, new TextBlock { Text = what, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center } } };
    }

    // ---- Bagian khusus ----

    private Border Hero()
    {
        var status = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Margin = new(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
        _syncs.Add(() => status.Text = (_settings.ReplaceTaskbar ? "Dock menggantikan taskbar" : "Dock tampil bersama taskbar") + (_settings.ShowNotch ? ", notch tampil" : ", notch disembunyikan"));

        var logo = new Image { Source = Logo.Source, Width = 60, Height = 60, Margin = new(0, 0, 18, 0) };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        var check = new Grid
        {
            Width = 40, Height = 40, Margin = new(16, 0, 0, 0),
            Children =
            {
                new Ellipse { Stroke = Brushes.White, StrokeThickness = 2 },
                new Path { Data = Geometry.Parse("M13,20.5 L18,25.5 L27.5,15"), Stroke = Brushes.White, StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round },
            },
        };
        DockPanel.SetDock(logo, Dock.Left);
        DockPanel.SetDock(check, Dock.Right);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = "Semua fitur terbuka", FontSize = 25, FontWeight = FontWeights.SemiBold }, status } };
        var glass = new Border
        {
            Height = 100, Margin = new(24, 0, 24, 0), Padding = new(20, 0, 24, 0), CornerRadius = new(30), VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new(1.5), BorderBrush = Gradient("#B3FFFFFF", "#40FFFFFF"), Background = Gradient("#38FFFFFF", "#0FFFFFFF"),
            Child = new DockPanel { Children = { logo, check, words } },
        };
        var hero = new Border { Height = 156, CornerRadius = new(16), Margin = new(0, 0, 0, 16), Background = Waves(), Child = glass };
        System.Windows.Documents.TextElement.SetForeground(hero, Brushes.White);
        return hero;
    }

    private static LinearGradientBrush Gradient(string from, string to, double angle = 90)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to), angle);
        brush.Freeze();
        return brush;
    }

    /// <summary>Gambar latar kartu atas: gelombang biru ke ungu, digambar sendiri.</summary>
    private static DrawingBrush Waves()
    {
        var picture = new DrawingGroup { ClipGeometry = Geometry.Parse("M0,0 H600 V160 H0 Z") };
        void Add(string shape, string from, string to, double angle) => picture.Children.Add(new GeometryDrawing(Gradient(from, to, angle), null, Geometry.Parse(shape)));
        Add("M0,0 H600 V160 H0 Z", "#1B2A8F", "#3A6FD8", 20);
        Add("M330,0 C400,60 500,20 600,70 V0 Z", "#4F7BE8", "#6E63D9", 0);
        Add("M0,70 C90,20 190,120 320,92 C430,68 500,120 600,84 V160 H0 Z", "#2447C2", "#5B4CC9", 0);
        Add("M0,120 C120,78 210,158 350,132 C460,112 520,146 600,118 V160 H0 Z", "#16206F", "#3357CF", 0);
        picture.Freeze();
        var brush = new DrawingBrush(picture) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    private UniformGrid ThemeCards()
    {
        var cards = new UniformGrid { Rows = 1, Margin = new(12) };
        Add(DockTheme.Terang, "Kaca putih", Gradient("#E0E6FA", "#CDD5F2"), "#3346D3");
        Add(DockTheme.Gelap, "Kaca hitam", Gradient("#363A4A", "#1E2029"), "#93A2FF");
        Add(DockTheme.Windows, "Ikut mode dan warna aksen", new LinearGradientBrush([new(Color.FromRgb(0x20, 0x20, 0x20), 0.5), new(Color.FromRgb(0xF3, 0xF3, 0xF3), 0.5)], 0), "#2F8FD8", "Ikut Windows");
        return cards;

        void Add(DockTheme theme, string about, Brush glass, string accent, string? name = null)
        {
            var words = Words(name ?? theme.ToString(), about, out var title, out _);
            title.FontWeight = FontWeights.SemiBold;
            words.Margin = new(0, 9, 0, 0);
            var sample = new Border
            {
                Height = 38, CornerRadius = new(10), BorderThickness = new(1), Background = glass, BorderBrush = Gradient("#66808899", "#66808899"),
                Child = new Ellipse { Width = 9, Height = 9, Fill = Gradient(accent, accent) },
            };
            var card = new RadioButton { Style = (Style)FindResource("ThemeCard"), GroupName = "Tema", Margin = new(5, 5, 5, 5), Content = new StackPanel { Children = { sample, words } } };
            AutomationProperties.SetName(card, "Tema dock: " + (name ?? theme.ToString()));
            card.Click += (_, _) => _dock.Change(s => s.Theme = theme);
            _syncs.Add(() => card.IsChecked = _settings.Theme == theme);
            cards.Children.Add(card);
        }
    }

    private DockPanel BuiltinsRow()
    {
        Button? pill = null;
        var row = ButtonRow("Aplikasi bawaan Windows", "File Explorer, Outlook, Foto, Kalkulator, dan lainnya yang terpasang di laptop ini.", "Sematkan", () =>
        {
            int added = 0;
            var found = ShellItems.InstalledBuiltins();
            _dock.Change(s => added = found.Count(s.Pin));
            pill!.Content = added > 0 ? $"{added} disematkan" : "Sudah ada semua";
            pill.IsEnabled = false;
        }, out _, out _, out pill);
        return row;
    }

    private DockPanel ClearClipsRow()
    {
        var row = ButtonRow("Kosongkan riwayat", "", "Kosongkan", _dock.Clips.Clear, out _, out var about, out var button);
        _syncs.Add(() =>
        {
            int count = _dock.Clips.Items.Count;
            about.Text = count == 0 ? "Belum ada salinan yang tercatat." : $"{count} salinan akan dihapus dari memori.";
            button.IsEnabled = count > 0;
        });
        return row;
    }

    private StackPanel TaskRows()
    {
        var open = ButtonRow("Daftar tugas", "", "Buka di notch", () => _dock.OpenPage(NotchWindow.Page.Tugas), out var openTitle, out var openAbout, out var openButton);
        var clear = ButtonRow("Hapus tugas yang selesai", "", "Hapus", () => _dock.Change(s => s.ClearDoneTasks()), out _, out var clearAbout, out var clearButton);
        _syncs.Add(() =>
        {
            int all = _settings.Tasks.Count, done = _settings.Tasks.Count(t => t.Done);
            openTitle.Text = all == 0 ? "Belum ada tugas" : all == done ? "Semua tugas selesai" : $"{all - done} tugas belum selesai";
            openAbout.Text = _settings.ShowNotch ? "Buka halaman Tugas untuk menambah atau mencentang." : "Tampilkan notch dulu untuk membukanya.";
            openButton.IsEnabled = _settings.ShowNotch;
            clearAbout.Text = done == 0 ? "Belum ada tugas yang dicentang." : $"{done} tugas akan dihapus. Tidak bisa dikembalikan.";
            clearButton.IsEnabled = done > 0;
        });
        return new StackPanel { Children = { open, new Border { Height = 1, Margin = new(18, 0, 18, 0) }.With(Border.BackgroundProperty, "Line"), clear } };
    }

    private string? PrayersToday()
    {
        if (_dock.Prayers is not { } schedule) return null;
        var day = schedule.Day(schedule.City.DateAt(DateTimeOffset.Now));
        return $"Hari ini ({schedule.City.ZoneName}): {string.Join(", ", PrayerSchedule.Daily.Select(p => $"{p} {NotchWindow.Hour(day[(int)p])}"))}";
    }

    private string? WeatherNow() => _settings.City is null ? null
        : !_settings.Weather ? "Cuaca sedang dimatikan."
        : _dock.Weather.Report is { } report ? $"Sekarang {report.Now}°, {report.Text.ToLowerInvariant()}. Terasa {report.FeelsLike}°."
        : _dock.Weather.Problem is { } problem ? $"Cuaca belum bisa diambil. {problem}" : "Mengambil cuaca…";

    /// <summary>Kota yang dipakai beserta keterangannya, dan kolom untuk mencari kota lain.</summary>
    /// <param name="card">Kartu yang ikut dinyalakan saat kota pertama kali dipilih dari sini.</param>
    private StackPanel CityPicker(ModuleKind card, Func<string?> status)
    {
        var words = Words("Kota belum dipilih", "", out var title, out var about);
        var hint = new TextBlock { Text = "Cari kota atau kabupaten", Margin = new(13, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }.With(TextBlock.ForegroundProperty, "Muted");
        var input = new TextBox { Margin = new(11, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, BorderThickness = new(0) }.With(ForegroundProperty, "Text").With(TextBox.CaretBrushProperty, "Text");
        AutomationProperties.SetName(input, "Cari kota atau kabupaten");
        var field = new Border { Height = 36, CornerRadius = new(10), Margin = new(0, 12, 0, 0), Child = new Grid { Children = { hint, input } } }.With(Border.BackgroundProperty, "Field");
        var results = new StackPanel { Margin = new(0, 6, 0, 0), Visibility = Visibility.Collapsed };
        Cities? cities = null;
        List<City> found = [];

        input.TextChanged += (_, _) =>
        {
            hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            found = input.Text.Trim().Length == 0 ? [] : (cities ??= new()).Search(input.Text, 6);
            results.Children.Clear();
            results.Visibility = input.Text.Trim().Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            foreach (var city in found)
            {
                var row = new Button
                {
                    Style = (Style)FindResource("PickRow"),
                    Content = new DockPanel { Children = { new TextBlock { Text = city.Name }, new TextBlock { Text = city.Province, FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Right }.With(TextBlock.ForegroundProperty, "Muted") } },
                };
                AutomationProperties.SetName(row, $"{city.Name}, {city.Province}");
                row.Click += (_, _) => Choose(city);
                results.Children.Add(row);
            }
            if (found.Count == 0)
                results.Children.Add(new TextBlock { Text = "Tidak ketemu. Coba nama kabupaten atau ibu kotanya.", FontSize = 12.5, Margin = new(12, 6, 12, 6) }.With(TextBlock.ForegroundProperty, "Muted"));
        };
        input.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) input.Clear();
            else if (e.Key == System.Windows.Input.Key.Enter && found.Count > 0) Choose(found[0]);
        };
        _syncs.Add(() =>
        {
            title.Text = _settings.City is { } city ? $"{city.Name}, {city.Province}" : "Kota belum dipilih";
            about.Text = status() ?? "Cari kota atau kabupatenmu di bawah.";
        });
        return new StackPanel { Margin = RowPadding, Children = { words, field, results } };

        void Choose(City city)
        {
            input.Clear();
            _dock.Change(s => s.ChooseCity(city, card));
        }
    }

    private DockPanel ErrorRow()
    {
        string log = System.IO.Path.Combine(AppPaths.Data, "error.log");
        var row = ButtonRow("Catatan masalah", "", "Buka catatan", () => SystemStatus.Open(log), out _, out var about, out var button);
        _syncs.Add(() =>
        {
            button.IsEnabled = File.Exists(log);
            about.Text = button.IsEnabled ? "Kirim file ini kalau aplikasinya bermasalah." : "Belum ada masalah yang tercatat.";
        });
        return row;
    }
}
