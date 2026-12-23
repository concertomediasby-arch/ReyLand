namespace ConcertoDock.Core.Tests;

public class PhotoTests
{
    [Theory]
    [InlineData(@"C:\Foto\liburan.JPG", true)]
    [InlineData(@"C:\Foto\dari hp.heic", true)]
    [InlineData(@"C:\Foto\poster.psd", false)]
    [InlineData(@"C:\Foto\klip.mp4", false)]
    [InlineData(@"C:\Foto\jpg", false)]
    public void Hanya_foto_yang_bisa_ditampilkan(string path, bool expected) => Assert.Equal(expected, Photos.IsPhoto(path));

    [Fact]
    public void Foto_yang_masih_di_OneDrive_dikenali_dari_tandanya()
    {
        Assert.True(Photos.IsOnline((FileAttributes)0x400000 | FileAttributes.Archive));
        Assert.True(Photos.IsOnline(FileAttributes.Offline));
        Assert.False(Photos.IsOnline(FileAttributes.Archive | FileAttributes.ReadOnly));
        Assert.False(Photos.IsOnline((FileAttributes)0x80000 | FileAttributes.Archive)); // "Selalu simpan di perangkat ini"
    }

    [Fact]
    public void Foto_dipotong_sesuai_bentuk_kotaknya()
    {
        Assert.Equal((1000, 0, 2000, 2000), Photos.Crop(4000, 2000, 176, 176)); // melebar: tengahnya
        Assert.Equal((0, 700, 2000, 2000), Photos.Crop(2000, 4000, 176, 176)); // tegak: condong ke atas
        Assert.Equal((0, 0, 370, 176), Photos.Crop(370, 176, 370, 176));
        var (x, y, width, height) = Photos.Crop(1, 5000, 370, 176);
        Assert.True(x == 0 && y >= 0 && width == 1 && height >= 1 && y + height <= 5000);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arah_foto_dibaca_dari_catatan_kamera(bool little)
    {
        for (int way = 1; way <= 8; way++) Assert.Equal(way, Photos.Orientation(Jpeg(little, way)));
        Assert.Equal(1, Photos.Orientation(Jpeg(little, 9)));
    }

    [Theory]
    [InlineData(1, "abcdef")]
    [InlineData(2, "cbafed")] // tercermin
    [InlineData(3, "fedcba")] // terbalik
    [InlineData(4, "defabc")]
    [InlineData(5, "adbecf")] // mulai dari sini lebar dan tingginya bertukar
    [InlineData(6, "daebfc")] // HP dipegang tegak
    [InlineData(7, "fcebda")]
    [InlineData(8, "cfbead")]
    public void Foto_miring_ditegakkan(int way, string expected)
    {
        uint[] stored = [.. "abcdef".Select(c => (uint)c)]; // dua baris: abc, def
        var whole = way >= 5 ? (0, 0, 2, 3) : (0, 0, 3, 2);
        Assert.Equal(expected, string.Concat(Photos.Cut(stored, 3, 2, way, whole).Select(p => (char)p)));
        Assert.Equal(expected[^1], (char)Assert.Single(Photos.Cut(stored, 3, 2, way, (whole.Item3 - 1, whole.Item4 - 1, 1, 1))));
    }

    [Fact]
    public void Foto_tanpa_catatan_atau_rusak_dianggap_tegak()
    {
        Assert.Equal(1, Photos.Orientation([]));
        Assert.Equal(1, Photos.Orientation([0x89, 0x50, 0x4E, 0x47, 0, 0, 0, 0]));
        Assert.Equal(1, Photos.Orientation([0xFF, 0xD8, 0xFF, 0xDA, 0, 4, 0, 0]));
        byte[] whole = Jpeg(true, 6);
        for (int length = 0; length < whole.Length; length++) Assert.InRange(Photos.Orientation(whole.AsSpan(0, length)), 1, 8); // terpotong di mana pun tidak gagal
        foreach (int at in Enumerable.Range(2, whole.Length - 2))
        {
            byte[] broken = [.. whole];
            broken[at] = 0xFF;
            Assert.InRange(Photos.Orientation(broken), 1, 8);
        }
    }

    [Fact]
    public void Semua_foto_tampil_sekali_sebelum_ada_yang_terulang()
    {
        string[] photos = ["a", "b", "c", "d", "e"];
        var deck = new PhotoDeck(new Random(7));
        string? last = null;
        for (int round = 0; round < 50; round++)
        {
            Assert.True(deck.IsEmpty);
            deck.Fill(photos, last);
            Assert.Equal(5, deck.Count);
            var seen = new List<string>();
            while (deck.Draw() is { } photo)
            {
                Assert.NotEqual(last, photo);
                seen.Add(last = photo);
            }
            Assert.Equal(photos, seen.Order());
        }
        deck.Fill(["a"], "a");
        Assert.Equal("a", deck.Draw()); // satu-satunya foto tetap tampil
    }

    [Fact]
    public void Pengaturan_foto_yang_tidak_masuk_akal_dibetulkan()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{"PhotoFolder":"  ","PhotoMinutes":-5,"Widgets":[{"Kind":"Foto","Size":"Kecil","Column":2,"Row":1}]}""");
        var loaded = new SettingsStore(path).Load()!;
        Assert.Null(loaded.PhotoFolder);
        Assert.Equal(10, loaded.PhotoMinutes);
        Assert.Equal(new(WidgetKind.Foto, WidgetSize.Kecil, 2, 1), Assert.Single(loaded.Widgets));
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }

    private static byte[] Jpeg(bool little, int way)
    {
        byte[] Two(int v) => little ? [(byte)v, (byte)(v >> 8)] : [(byte)(v >> 8), (byte)v];
        byte[] Four(int v) => little ? [(byte)v, 0, 0, 0] : [0, 0, 0, (byte)v];
        byte[] tiff = [.. little ? "II"u8 : "MM"u8, .. Two(42), .. Four(8), .. Two(2),
            .. Two(0x0100), .. Two(3), .. Four(1), .. Two(500), 0, 0,
            .. Two(0x0112), .. Two(3), .. Four(1), .. Two(way), 0, 0, 0, 0, 0, 0];
        int length = 2 + 6 + tiff.Length;
        return [0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 1, 1, 0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. "Exif\0\0"u8, .. tiff, 0xFF, 0xDA, 0, 2];
    }
}
