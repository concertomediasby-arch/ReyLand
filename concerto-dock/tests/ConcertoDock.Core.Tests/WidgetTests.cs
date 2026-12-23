using ConcertoDock.Core;
using static ConcertoDock.Core.WidgetKind;
using static ConcertoDock.Core.WidgetSize;

namespace ConcertoDock.Core.Tests;

public class WidgetTests
{
    private static readonly WidgetGrid Laptop = new(7, 3);

    [Fact]
    public void Layar_laptop_memuat_tujuh_kolom_tiga_baris()
    {
        // 1920x1080 dengan skala 150%: 1280 titik, dikurangi notch, dock dua baris, dan tepinya.
        double height = 720 - 44 - DockLayout.BigHeight(modules: true) - 12;
        Assert.Equal(Laptop, WidgetGrid.For(1280 - 36, height, WidgetGrid.CellOf(WidgetScale.Sedang)));
        Assert.Equal(new WidgetGrid(1, 1), WidgetGrid.For(50, -20, 150));
    }

    [Fact]
    public void Widget_baru_mengisi_dari_kanan_atas_dan_yang_kecil_berpasangan()
    {
        var settings = new DockSettings();
        foreach (var kind in (WidgetKind[])[Jam, Cuaca, Tanggal, Salat, Musik]) settings.ToggleWidget(kind, Laptop);
        Assert.Equal(
        [
            new(Jam, Kecil, 0, 0), new(Cuaca, Sedang, 0, 1), new(Tanggal, Kecil, 1, 0), new(Salat, Sedang, 0, 2), new(Musik, Sedang, 2, 0),
        ], settings.Widgets);
        settings.ToggleWidget(Cuaca, Laptop);
        Assert.DoesNotContain(settings.Widgets, w => w.Kind == Cuaca);
    }

    [Fact]
    public void Semua_widget_muat_di_layar_laptop_tanpa_bertumpuk()
    {
        var settings = new DockSettings();
        foreach (var kind in Enum.GetValues<WidgetKind>()) settings.ToggleWidget(kind, Laptop);
        var placed = Laptop.Arrange(settings.Widgets);
        Assert.Equal(settings.Widgets.Count, placed.Count);
        AssertApart(placed.Values, Laptop);
    }

    [Fact]
    public void Kalau_yang_lebar_tidak_muat_dicoba_ukuran_kecilnya()
    {
        var settings = new DockSettings { Widgets = [new(Jam, Kecil, 0, 0)] };
        settings.ToggleWidget(Cuaca, new(2, 1));
        Assert.Equal(new(Cuaca, Kecil, 1, 0), settings.Widgets[1]);
        settings.ToggleWidget(Musik, new(2, 1)); // penuh, tapi tetap tercatat
        Assert.Equal(3, settings.Widgets.Count);
        Assert.DoesNotContain(Musik, new WidgetGrid(2, 1).Arrange(settings.Widgets).Keys);
    }

    [Fact]
    public void Yang_tertindih_bergeser_ke_petak_kosong_terdekat()
    {
        List<WidgetSpot> widgets = [new(Jam, Kecil, 0, 0), new(Tanggal, Kecil, 1, 0), new(Baterai, Kecil, 5, 2)];
        var moved = Laptop.With(widgets, new(Jam, Kecil, 1, 0))!;
        Assert.Equal(new(Jam, Kecil, 1, 0), moved[0]);
        Assert.Equal(new(Tanggal, Kecil, 0, 0), moved[1]); // bekas tempat Jam
        Assert.Equal(widgets[2], moved[2]);
    }

    [Fact]
    public void Ditolak_kalau_ada_yang_jadi_tidak_kebagian_tempat()
    {
        List<WidgetSpot> widgets = [new(Air, Kecil, 0, 0), new(Jam, Kecil, 1, 0), new(Tanggal, Kecil, 2, 0)];
        Assert.Null(new WidgetGrid(3, 1).With(widgets, new(Air, Sedang, 0, 0)));
        Assert.NotNull(new WidgetGrid(4, 1).With(widgets, new(Air, Sedang, 0, 0)));
        Assert.Null(new WidgetGrid(3, 1).With(widgets, new(Baterai, Kecil, 0, 0)));
    }

    [Fact]
    public void Membesar_di_tepi_kiri_tetap_di_dalam_layar()
    {
        var grown = Laptop.With([new(Air, Kecil, 6, 1)], new(Air, Sedang, 6, 1))!;
        Assert.Equal(new(Air, Sedang, 5, 1), Assert.Single(grown));
    }

    [Fact]
    public void Layar_yang_mengecil_tidak_mengubah_susunan_yang_tersimpan()
    {
        List<WidgetSpot> widgets = [new(Jam, Kecil, 6, 2), new(Cuaca, Sedang, 0, 0)];
        var small = new WidgetGrid(3, 2);
        var placed = small.Arrange(widgets);
        AssertApart(placed.Values, small);
        Assert.Equal(new(Jam, Kecil, 2, 1), placed[Jam]);
        Assert.Equal(widgets[0], Laptop.Arrange(widgets)[Jam]); // kembali begitu layarnya besar lagi
    }

    [Fact]
    public void Isi_file_yang_aneh_dibetulkan_saat_dimuat()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(file, """{"Widgets":[null,{"Kind":"Jam","Size":"Sedang","Column":-3,"Row":1},{"Kind":"Jam","Size":"Kecil","Column":2,"Row":0},{"Kind":"Air","Size":"Sedang","Column":1,"Row":2}],"WidgetScale":"Besar"}""");
            var loaded = new SettingsStore(file).Load()!;
            Assert.Equal([new(Jam, Kecil, 0, 1), new(Air, Sedang, 1, 2)], loaded.Widgets);
            new SettingsStore(file).Save(loaded);
            Assert.DoesNotContain("Span", File.ReadAllText(file));
            Assert.Equal(loaded.Widgets, new SettingsStore(file).Load()!.Widgets);
            Assert.Equal(WidgetScale.Besar, loaded.WidgetScale);
            File.WriteAllText(file, """{"Widgets":null}""");
            Assert.Empty(new SettingsStore(file).Load()!.Widgets);
        }
        finally { File.Delete(file); }
    }

    internal static void AssertApart(IEnumerable<WidgetSpot> placed, WidgetGrid grid)
    {
        var cells = placed.SelectMany(w => Enumerable.Range(w.Column, w.Span).SelectMany(c => Enumerable.Range(w.Row, w.RowSpan).Select(r => (c, Row: r)))).ToList();
        Assert.Equal(cells.Count, cells.Distinct().Count());
        Assert.All(cells, c => Assert.True(c.c < grid.Columns && c.Row < grid.Rows));
    }
}
