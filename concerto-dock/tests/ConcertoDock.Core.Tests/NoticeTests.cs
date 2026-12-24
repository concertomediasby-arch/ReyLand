using ConcertoDock.Core;

namespace ConcertoDock.Core.Tests;

public class NoticeTests
{
    private static readonly DateTime Start = new(2026, 12, 24, 9, 0, 0);

    [Fact]
    public void Baris_pertama_jadi_judul_dan_sisanya_jadi_isi()
    {
        var notice = Notice.From(1, "WhatsApp", "wa!App", ["Rani", " Jadi jam\r\nberapa? ", null, "", "2 pesan"])!;
        Assert.Equal(("Rani", "Jadi jam berapa? 2 pesan"), (notice.Title, notice.Body));

        Assert.Equal(("Mail", "Notifikasi baru"), (Notice.From(2, "Mail", null, [])!.Title, Notice.From(2, "Mail", null, [])!.Body));
        Assert.Null(Notice.From(3, " ", null, ["", null]));
    }

    [Fact]
    public void Isi_yang_disembunyikan_hanya_menyisakan_nama_aplikasi()
    {
        var covered = Notice.From(1, "WhatsApp", "wa!App", ["Rani", "Kode OTP 123456"])!.Covered();
        Assert.Equal(("WhatsApp", "Notifikasi baru", "wa!App"), (covered.Title, covered.Body, covered.AppId));
        Assert.Equal("Windows", Notice.From(1, null, null, ["Rahasia"])!.Covered().Title);
    }

    [Fact]
    public void Yang_sudah_ada_saat_aplikasi_dibuka_tidak_dianggap_baru()
    {
        var inbox = new NoticeInbox();
        Assert.Empty(inbox.Unseen([4, 5]));
        Assert.Equal([6u], inbox.Unseen([4, 5, 6]));
        Assert.Empty(inbox.Unseen([]));        // daftarnya kosong sesaat
        Assert.Empty(inbox.Unseen([4, 5, 6])); // lalu kembali
        Assert.Equal([7u, 8u], inbox.Unseen([7, 8]));

        inbox.Clear(); // dimatikan lalu dinyalakan lagi
        Assert.Empty(inbox.Unseen([7, 8, 9]));
    }

    [Fact]
    public void Antrean_berurutan_terbatas_dan_membuang_yang_basi()
    {
        var inbox = new NoticeInbox();
        for (uint i = 1; i <= 7; i++) inbox.Add(new(i, "A", "", "T", ""), Start);
        Assert.Equal(NoticeInbox.Longest, inbox.Waiting);
        Assert.Equal(3u, inbox.Next(Start)!.Id); // dua yang paling lama dilewati

        inbox.Add(new(8, "A", "", "T", ""), Start.AddSeconds(50));
        Assert.Equal(8u, inbox.Next(Start.AddSeconds(70))!.Id); // sisanya sudah lebih dari semenit
        Assert.Null(inbox.Next(Start.AddSeconds(70)));
    }

    [Fact]
    public void Pengaturan_lama_langsung_memakai_keduanya()
    {
        var settings = new DockSettings();
        Assert.True(settings.RestNotch && settings.Notices && !settings.HideNoticeText);
    }
}
