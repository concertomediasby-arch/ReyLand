namespace ConcertoDock.Core.Tests;

public class ShelfTests
{
    [Fact]
    public void File_baru_di_depan_dan_yang_sama_tidak_dobel()
    {
        List<string> shelf = [];
        Assert.Equal(0, Shelf.Add(shelf, [@"C:\a.pdf", @"C:\b.png"]));
        Assert.Equal(0, Shelf.Add(shelf, [@"C:\c.mp3", @"c:\B.PNG", ""]));
        Assert.Equal([@"C:\c.mp3", @"c:\B.PNG", @"C:\a.pdf"], shelf);
        Assert.True(Shelf.Remove(shelf, @"C:\A.pdf"));
        Assert.False(Shelf.Remove(shelf, @"C:\a.pdf"));
    }

    [Fact]
    public void Rak_penuh_menolak_yang_baru_dan_tidak_membuang_yang_lama()
    {
        List<string> shelf = [];
        Assert.Equal(0, Shelf.Add(shelf, Enumerable.Range(0, Shelf.Limit - 1).Select(i => $@"C:\{i}")));
        Assert.Equal(2, Shelf.Add(shelf, [@"D:\x", @"D:\y", @"D:\z"]));
        Assert.Equal((Shelf.Limit, @"D:\x", @"C:\0"), (shelf.Count, shelf[0], shelf[1]));
        Assert.Equal(0, Shelf.Add(shelf, [@"C:\5"])); // yang sudah ada tetap bisa pindah ke depan
        Assert.Equal((Shelf.Limit, @"C:\5"), (shelf.Count, shelf[0]));
    }

    [Theory]
    [InlineData(@"C:\Foto\Logo Akhir.PNG", "Logo Akhir.PNG", "PNG", ShelfKind.Gambar)]
    [InlineData(@"C:\Laporan.v2.xlsx", "Laporan.v2.xlsx", "XLSX", ShelfKind.Tabel)]
    [InlineData(@"C:\Kerja\", "Kerja", "", ShelfKind.File)]
    [InlineData(@"D:\", "D:", "", ShelfKind.File)]
    [InlineData(@"C:\.gitignore", ".gitignore", "", ShelfKind.File)]
    [InlineData(@"C:\catatan.", "catatan.", "", ShelfKind.File)]
    [InlineData(@"\\kantor\data\lagu.mp3", "lagu.mp3", "MP3", ShelfKind.Audio)]
    [InlineData(@"C:\a.xyz", "a.xyz", "XYZ", ShelfKind.File)]
    [InlineData(@"C:\Notion.lnk", "Notion.lnk", "LNK", ShelfKind.Aplikasi)]
    public void Nama_dan_jenis_dari_alamatnya(string path, string name, string type, ShelfKind kind) =>
        Assert.Equal((name, type, kind), (Shelf.NameOf(path), Shelf.TypeOf(path), Shelf.KindOf(path)));

    [Theory]
    [InlineData(0, "0 byte")]
    [InlineData(1023, "1023 byte")]
    [InlineData(1024, "1 KB")]
    [InlineData(850_000, "830 KB")]
    [InlineData(1_048_000, "1 MB")]
    [InlineData(2_516_582, "2,4 MB")]
    [InlineData(2_097_152, "2 MB")]
    [InlineData(157_286_400, "150 MB")]
    [InlineData(1_610_612_736, "1,5 GB")]
    public void Ukuran_seperti_di_File_Explorer(long bytes, string expected) => Assert.Equal(expected, Shelf.SizeText(bytes));

    [Fact]
    public void Isi_rak_tersimpan_dan_yang_rusak_dibersihkan()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        store.Save(new DockSettings { Shelf = [@"C:\a.pdf", " ", null!, .. Enumerable.Range(0, 80).Select(i => $@"C:\{i}")] });
        var loaded = store.Load()!;
        Assert.Equal((Shelf.Limit, @"C:\a.pdf", @"C:\0", false), (loaded.Shelf.Count, loaded.Shelf[0], loaded.Shelf[1], loaded.ShelfRemoveUsed));
        Directory.Delete(folder, true);
    }
}
