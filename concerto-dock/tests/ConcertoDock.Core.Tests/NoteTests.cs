using static ConcertoDock.Core.WidgetKind;
using static ConcertoDock.Core.WidgetSize;

namespace ConcertoDock.Core.Tests;

public class NoteTests
{
    private static readonly WidgetGrid Laptop = new(7, 3);

    [Theory]
    [InlineData("satu", "satu", "")]
    [InlineData("satu\r\ndua\r\ntiga", "satu", "dua\r\ntiga")]
    [InlineData("satu\ndua", "satu", "dua")]
    [InlineData("\r\n\nsatu\r\rdua", "satu", "\rdua")]
    [InlineData("satu\r", "satu", "")]
    [InlineData("", "", "")]
    public void Baris_pertama_menjadi_judul(string text, string first, string rest) => Assert.Equal((first, rest), Note.Split(text));

    [Fact]
    public void Catatan_disalin_lengkap_dengan_judulnya()
    {
        Assert.Equal("Belanja\r\nberas\r\ntelur", new Note(" Belanja", "beras\r\ntelur\r\n").Whole);
        Assert.Equal("Belanja", new Note("Belanja").Whole);
        Assert.Equal("beras", new Note("", "beras").Whole);
        Assert.True(new Note(" ", "\r\n").IsEmpty);
        Assert.False(new Note("", "a").IsEmpty);
    }

    [Fact]
    public void Tulisan_terlalu_panjang_dipotong_tanpa_membelah_emoji()
    {
        Assert.Equal("ab", Note.Cut("abc", 2));
        Assert.Equal("a", Note.Cut("a😀", 2));
        Assert.Equal("a😀", Note.Cut("a😀b", 3));
        Assert.Equal("", Note.Cut("abc", -5));
    }

    [Fact]
    public void Catatan_tersimpan_utuh_dan_isi_file_yang_aneh_dibetulkan()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var note = new Note("Revisi \"poster\"", "- warna 😀\r\n- ukuran\r\n\r\nkirim Jumat");
            new SettingsStore(file).Save(new() { Note = note, Widgets = [new(Catatan, Besar, 1, 1)] });
            Assert.DoesNotContain("IsEmpty", File.ReadAllText(file));
            var loaded = new SettingsStore(file).Load()!;
            Assert.Equal(note, loaded.Note);
            Assert.Equal(new(Catatan, Besar, 1, 1), Assert.Single(loaded.Widgets));
            foreach (string odd in (string[])["""{"Note":null}""", """{"Note":{"Title":null}}""", "{}"])
            {
                File.WriteAllText(file, odd);
                Assert.Equal(new Note(), new SettingsStore(file).Load()!.Note);
            }
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Widget_tinggi_dan_besar_menempati_dua_baris()
    {
        List<WidgetSpot> widgets = [new(Catatan, Kecil, 1, 1), new(Jam, Kecil, 0, 2), new(Tanggal, Kecil, 2, 2), new(Cuaca, Sedang, 5, 0)];
        var tall = Laptop.With(widgets, new(Catatan, Tinggi, 0, 1))!;
        Assert.Equal(new(Catatan, Tinggi, 0, 1), tall[0]);
        Assert.Equal(new(Jam, Kecil, 1, 2), tall[1]); // tertindih, jadi bergeser
        WidgetTests.AssertApart(Laptop.Arrange(tall).Values, Laptop);
        var big = Laptop.With(widgets, new(Catatan, Besar, 1, 1))!;
        Assert.Equal(new(Catatan, Besar, 1, 1), big[0]);
        Assert.NotEqual(widgets[2], big[2]);
        WidgetTests.AssertApart(Laptop.Arrange(big).Values, Laptop);
    }

    [Fact]
    public void Membesar_di_baris_terbawah_naik_supaya_tetap_di_layar()
    {
        Assert.Equal(new(Catatan, Besar, 5, 1), Assert.Single(Laptop.With([new(Catatan, Kecil, 6, 2)], new(Catatan, Besar, 6, 2))!));
        Assert.Null(new WidgetGrid(7, 1).With([new(Catatan, Kecil, 0, 0)], new(Catatan, Tinggi, 0, 0))); // layarnya kurang tinggi
        Assert.Empty(new WidgetGrid(7, 1).Arrange([new(Catatan, Tinggi, 0, 0)]));
    }
}
