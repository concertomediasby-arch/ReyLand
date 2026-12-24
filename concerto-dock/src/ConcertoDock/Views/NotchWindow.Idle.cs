using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Notch yang tertutup: mengecil saat tidak dipakai, dan menampilkan notifikasi yang masuk.</summary>
public partial class NotchWindow
{
    private const double NoticeWidth = 372, NoticeSmallest = 46;

    // ---- Mengecil sendiri ----

    private readonly DispatcherTimer _rest = new() { Interval = TimeSpan.FromSeconds(5) };
    private bool _resting;
    private string? _heard;

    /// <summary>Tinggal garis tipis, karena didiamkan atau karena ada jendela yang memenuhi layar.</summary>
    private bool IsSmall => _slim || _resting;

    private void StartIdle()
    {
        _rest.Tick += (_, _) =>
        {
            // Belum waktunya; dicoba lagi lima detik kemudian. Hitungan mundur fokus tetap terlihat selama berjalan.
            if (_open || _nudging || _noticing || _focus.Running || Shell.IsMouseOver) return;
            _rest.Stop();
            _resting = true;
            UpdateBars();
            if (!_slim) Morph();
        };
        _noticeEnd.Tick += (_, _) =>
        {
            if (Shell.IsMouseOver && CursorInside()) return; // masih dibaca
            if (Notices.Next() is { } next) ShowNotice(next);
            else EndNotice();
        };
        Notices.Arrived += ShowNextNotice;
    }

    /// <summary>Kapsulnya tampil utuh lagi, lalu mengecil setelah didiamkan.</summary>
    private void WakeNotch()
    {
        _rest.Stop();
        if (_settings.RestNotch) _rest.Start();
        if (!_resting) return;
        _resting = false;
        UpdateBars();
        if (!_open && !_slim) Morph();
    }

    /// <summary>Lagu yang baru diputar diperlihatkan sebentar.</summary>
    private void WakeForMusic()
    {
        string? song = _settings.NotchMusic && _media.Current is { Playing: true } track ? $"{track.Title}\n{track.Artist}" : null;
        if (song == _heard) return;
        _heard = song;
        if (song is not null) WakeNotch();
    }

    // ---- Notifikasi ----

    private readonly DispatcherTimer _noticeEnd = new();
    private Notice? _notice;
    private double _noticeHeight = NoticeSmallest;
    private bool _noticing;

    internal NoticeService Notices { get; }

    /// <summary>Notifikasinya diklik: buka aplikasi yang mengirimnya.</summary>
    internal event Action<Notice>? NoticeOpened;

    /// <summary>Menunggu kalau notch sedang dipakai atau sembunyi. Dicoba lagi tiap detik.</summary>
    private void ShowNextNotice()
    {
        if (_hidden || _open || _nudging || _noticing || _dragging.IsEnabled || Notices.Waiting == 0) return;
        if (Notices.Next() is { } next) ShowNotice(next);
    }

    private void ShowNotice(Notice notice)
    {
        _notice = notice;
        var shown = _settings.HideNoticeText ? notice.Covered() : notice;
        NoticeIcon.Source = NoticeService.Icon(notice);
        NoticeTitle.Text = shown.Title;
        NoticeBody.Text = shown.Body;
        NoticeBody.Visibility = shown.Body.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetName(NoticeView, $"{shown.Title}. {shown.Body}");
        NoticeText.Measure(new(NoticeWidth - 100, double.PositiveInfinity));
        _noticeHeight = Math.Max(NoticeSmallest, Math.Ceiling(NoticeText.DesiredSize.Height) + 18);
        NoticeView.Height = _noticeHeight;
        if (_noticing && SystemParameters.ClientAreaAnimation) // berganti dengan yang berikutnya
            NoticeInside.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        _hover.Stop();
        _noticing = true;
        Morph();
        _noticeEnd.Stop();
        _noticeEnd.Interval = TimeSpan.FromSeconds(Notices.Waiting > 0 ? 3.5 : 6);
        _noticeEnd.Start();
    }

    private void EndNotice()
    {
        _noticeEnd.Stop();
        if (!_noticing) return;
        (_noticing, _notice) = (false, null);
        if (!_open) Morph();
    }

    private void OnNoticeClose(object sender, RoutedEventArgs e)
    {
        if (Notices.Next() is { } next) ShowNotice(next);
        else EndNotice();
    }

    private void OpenNotice()
    {
        var notice = _notice;
        EndNotice();
        if (notice is not null) NoticeOpened?.Invoke(notice);
    }
}
