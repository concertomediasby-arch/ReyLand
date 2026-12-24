using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Views;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace ConcertoDock.Services;

internal enum NoticeState { Mati, Jalan, Ditolak, TidakAda }

/// <summary>
/// Notifikasi Windows dari semua aplikasi. Windows hanya mengabari langsung aplikasi yang dipasang sebagai paket
/// (MSIX), jadi daftarnya dibaca berkala. Isinya hanya di memori sampai selesai ditampilkan.
/// </summary>
internal sealed class NoticeService
{
    private static readonly TimeSpan Often = TimeSpan.FromSeconds(2), Rarely = TimeSpan.FromSeconds(20);

    private readonly DispatcherTimer _poll = new() { Interval = Often };
    private readonly NoticeInbox _inbox = new();
    private UserNotificationListener? _listener;
    private bool _on, _reading, _logged, _sample;

    public NoticeService() => _poll.Tick += (_, _) => Read();

    public NoticeState State { get; private set; }
    public int Waiting => _inbox.Waiting;

    /// <summary>Ada notifikasi baru di antrean.</summary>
    public event Action? Arrived;
    public event Action? StateChanged;

    public Notice? Next() => _inbox.Next(DateTime.Now);

    public async void Apply(DockSettings settings)
    {
        bool on = settings.Notices && settings.ShowNotch;
        if (on == _on || _sample) return;
        _on = on;
        _poll.Stop();
        _inbox.Clear();
        if (!on) { Set(NoticeState.Mati); return; }
        try
        {
            _listener ??= UserNotificationListener.Current;
            await _listener.RequestAccessAsync(); // Windows bisa bertanya dulu; jawabannya diperiksa di Read
        }
        catch (Exception e) { Fail(e); return; }
        if (!_on) return; // dimatikan lagi selama menunggu
        _poll.Interval = Often;
        _poll.Start();
        Read();
    }

    private async void Read()
    {
        if (_reading || _listener is not { } listener) return;
        _reading = true;
        try
        {
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            {
                _poll.Interval = Rarely; // izinnya bisa dinyalakan kapan saja di setelan Windows
                Set(NoticeState.Ditolak);
                return;
            }
            var all = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            if (!_on) return;
            _poll.Interval = Often;
            Set(NoticeState.Jalan);
            var unseen = _inbox.Unseen([.. all.Select(n => n.Id)]).ToHashSet();
            if (unseen.Count == 0) return;
            var now = DateTimeOffset.Now;
            foreach (var item in all.Where(n => unseen.Contains(n.Id) && now - n.CreationTime < NoticeInbox.Fresh).OrderBy(n => n.CreationTime))
                if (ToNotice(item) is { } notice) _inbox.Add(notice, now.LocalDateTime);
            if (_inbox.Waiting > 0) Arrived?.Invoke();
        }
        catch (Exception e)
        {
            // Satu kegagalan tidak menghentikan pembacaan, tapi cukup dicatat sekali.
            if (!_logged) App.Log(e);
            _logged = true;
        }
        finally { _reading = false; }
    }

    /// <summary>Sebagian aplikasi desktop tidak punya keterangan aplikasi atau teks, jadi tiap bagian boleh gagal sendiri.</summary>
    private static Notice? ToNotice(UserNotification item)
    {
        string? name = Try(() => item.AppInfo.DisplayInfo.DisplayName), id = Try(() => item.AppInfo.AppUserModelId);
        var texts = Try(() =>
        {
            var visual = item.Notification.Visual;
            var binding = visual.GetBinding(KnownNotificationBindings.ToastGeneric) ?? visual.Bindings.FirstOrDefault();
            return binding?.GetTextElements().Select(t => t.Text).ToList();
        });
        return Notice.From(item.Id, name, id, texts ?? []);

        static T? Try<T>(Func<T?> read) where T : class
        {
            try { return read(); }
            catch (Exception e) when (e is COMException or InvalidCastException or NotImplementedException or NullReferenceException or ArgumentException) { return null; }
        }
    }

    public static ImageSource Icon(Notice notice)
    {
        if (notice.AppId.StartsWith("contoh:") && Enum.TryParse<TileArt>(notice.AppId[7..], out var art)) return Tiles.Of(art);
        var icon = notice.AppId.Length > 0 ? ShellItems.Icon(AppKey.AppsFolder + notice.AppId, 0) : null;
        return icon ?? Tiles.Letter(notice.App.Length > 0 ? notice.App[..1].ToUpperInvariant() : "!");
    }

    private void Fail(Exception e)
    {
        App.Log(e);
        Set(NoticeState.TidakAda);
    }

    private void Set(NoticeState state)
    {
        if (state == State) return;
        State = state;
        StateChanged?.Invoke();
    }

    /// <summary>Notifikasi contoh untuk "--notifikasi", supaya tampilannya bisa dilihat tanpa menunggu pesan sungguhan.</summary>
    public void UseSample()
    {
        _sample = true;
        Set(NoticeState.Jalan);
        (double At, Notice Notice)[] samples =
        [
            (9, new(1, "Pesan", "contoh:Todo", "Rani", "Jadi jam berapa besok?")),
            (20, new(2, "Mail", "contoh:Mail", "Vendor cetak", "File poster sudah kami terima dan mulai dicetak sore ini. Hasilnya bisa diambil besok setelah jam 10 pagi di toko, jangan lupa bawa nota.")),
            (20, new(3, "Unduhan", "contoh:Downloads", "Unduhan selesai", "")),
            (20, new(4, "Aplikasi tanpa ikon", "", "Aplikasi tanpa ikon", "Notifikasi baru")),
        ];
        var start = DateTime.Now;
        int next = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) =>
        {
            bool any = false;
            for (; next < samples.Length && (DateTime.Now - start).TotalSeconds >= samples[next].At; next++, any = true) _inbox.Add(samples[next].Notice, DateTime.Now);
            if (any) Arrived?.Invoke();
            if (next == samples.Length) timer.Stop();
        };
        timer.Start();
    }
}
