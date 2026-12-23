namespace ConcertoDock.Core.Tests;

public class ClipHistoryTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 21, 0, 0, TimeSpan.FromHours(7));

    private static ClipItem Text(string text, string? source = null) => ClipItem.OfText(text, source, At)!;
    private static ClipItem Image(int megabytes, byte seed) => ClipItem.OfImage([seed, .. new byte[megabytes << 20]], 10, 10, null, At);

    [Fact]
    public void Salinan_terbaru_di_depan_dan_yang_sama_tidak_dicatat_dua_kali()
    {
        var history = new ClipHistory();
        history.Add(Text("satu", "Notepad"));
        history.Add(Text("dua"));
        history.Add(Text("satu"));
        Assert.Equal(["satu", "dua"], history.Items.Select(i => i.Text));
        Assert.Equal("Notepad", history.Items[0].Source); // asalnya tidak hilang saat disalin lagi dari riwayat
    }

    [Fact]
    public void Jumlahnya_dibatasi_dan_yang_lama_dibuang()
    {
        var history = new ClipHistory();
        history.SetLimit(10);
        for (int i = 1; i <= 15; i++) history.Add(Text("salinan " + i));
        Assert.Equal(10, history.Items.Count);
        Assert.Equal(("salinan 15", "salinan 6"), (history.Items[0].Text, history.Items[^1].Text));
        Assert.False(history.SetLimit(20));
        Assert.True(history.SetLimit(5));
        Assert.Equal(5, history.Items.Count);
    }

    [Fact]
    public void Gambar_besar_tidak_membuat_memori_membengkak()
    {
        var history = new ClipHistory();
        history.Add(Text("teks lama"));
        for (byte i = 0; i < 6; i++) history.Add(Image(9, i));
        Assert.True(history.Items.Sum(i => i.Size) <= ClipHistory.Budget);
        Assert.Equal(4, history.Items.Count);

        Assert.False(history.Add(Image(41, 99)));
        Assert.Equal(4, history.Items.Count); // yang sudah ada tidak ikut terbuang
        Assert.True(history.RemoveImages());
        Assert.Empty(history.Items);
    }

    [Theory]
    [InlineData("https://www.concerto.id/produk/", ClipKind.Tautan, "concerto.id/produk")]
    [InlineData("  http://contoh.com \r\n", ClipKind.Tautan, "contoh.com")]
    [InlineData("lihat https://contoh.com", ClipKind.Teks, "lihat https://contoh.com")]
    [InlineData("C:\\Data", ClipKind.Teks, "C:\\Data")]
    [InlineData("https://", ClipKind.Teks, "https://")]
    [InlineData("\r\n\r\n  Halo\tkak,\r\n\r\n\r\n  apa   kabar?\r\n", ClipKind.Teks, "Halo kak,\napa kabar?")]
    public void Teks_dan_tautan_dikenali(string text, ClipKind kind, string preview)
    {
        var item = Text(text);
        Assert.Equal((kind, preview, text), (item.Kind, item.Preview, item.Text)); // isi aslinya tidak diubah
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n\t")]
    public void Teks_kosong_tidak_dicatat(string text) => Assert.Null(ClipItem.OfText(text, null, At));

    [Fact]
    public void Teks_sangat_panjang_hanya_dipotong_di_kartu()
    {
        var item = Text(new string('a', 100_000));
        Assert.Equal((100_000, 220), (item.Text.Length, item.Preview.Length));
    }

    [Fact]
    public void File_menampilkan_nama_pertama_dan_sisanya()
    {
        var one = ClipItem.OfFiles([@"C:\Foto\Logo.png"], "File Explorer", At)!;
        var many = ClipItem.OfFiles([@"C:\Foto\Logo.png", @"C:\Foto\Brief.docx", @"D:\"], null, At)!;
        Assert.Equal(("Logo.png", "File Explorer"), (one.Preview, one.Detail));
        Assert.Equal(("Logo.png", "dan 2 file lain", 3), (many.Preview, many.Detail, many.Files.Length));
        Assert.Equal(@"D:", ClipItem.OfFiles([@"D:\"], null, At)!.Preview);
        Assert.Null(ClipItem.OfFiles([], null, At));
    }

    [Theory]
    [InlineData(20, "Baru saja")]
    [InlineData(60, "1 mnt lalu")]
    [InlineData(59 * 60, "59 mnt lalu")]
    [InlineData(3 * 3600, "3 jam lalu")]
    [InlineData(50 * 3600, "2 hari lalu")]
    public void Umur_salinan(int seconds, string expected) => Assert.Equal(expected, Text("a").Age(At.AddSeconds(seconds)));

    [Fact]
    public void Riwayat_mati_sampai_dinyalakan_dan_isinya_tidak_ikut_tersimpan()
    {
        Assert.False(new DockSettings().Clipboard);
        string folder = Directory.CreateTempSubdirectory().FullName;
        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        store.Save(new DockSettings { Clipboard = true, ClipboardLimit = 9999 });
        var loaded = store.Load()!;
        Assert.Equal((true, 20), (loaded.Clipboard, loaded.ClipboardLimit));
        Directory.Delete(folder, true);
    }
}
