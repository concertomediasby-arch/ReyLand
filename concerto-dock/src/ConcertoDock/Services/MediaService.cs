using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;

namespace ConcertoDock.Services;

internal sealed record Track(string Title, string Artist, string App, ImageSource? Art, bool Playing, TimeSpan Position, TimeSpan Length, DateTime ReadAt)
{
    /// <summary>Windows hanya mengabari posisi sesekali; sisanya dihitung dari jam.</summary>
    public TimeSpan PositionAt(DateTime now)
    {
        var at = Playing ? Position + (now - ReadAt) : Position;
        return at > Length ? Length : at < TimeSpan.Zero ? TimeSpan.Zero : at;
    }
}

/// <summary>Musik yang sedang diputar (Spotify, browser, dan lainnya) lewat kontrol media Windows.</summary>
internal sealed class MediaService(Dispatcher dispatcher)
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private bool _sample;
    private int _version;

    public Track? Current { get; private set; }
    public event Action? Changed;

    public async void Start()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => dispatcher.BeginInvoke(Attach);
            Attach();
        }
        catch (Exception e) { App.Log(e); } // tanpa musik, notch tetap berguna
    }

    private void Attach()
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnChanged;
            _session.PlaybackInfoChanged -= OnChanged;
            _session.TimelinePropertiesChanged -= OnChanged;
        }
        _session = _manager?.GetCurrentSession();
        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnChanged;
            _session.PlaybackInfoChanged += OnChanged;
            _session.TimelinePropertiesChanged += OnChanged;
        }
        Read();
    }

    private void OnChanged(GlobalSystemMediaTransportControlsSession sender, object args) => dispatcher.BeginInvoke(Read);

    private async void Read()
    {
        int version = ++_version;
        Track? track = null;
        try
        {
            if (_session is { } session)
            {
                var media = await session.TryGetMediaPropertiesAsync();
                var time = session.GetTimelineProperties();
                bool playing = session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (!string.IsNullOrWhiteSpace(media?.Title))
                {
                    var same = Current is { } c && c.Title == media.Title && c.Artist == media.Artist ? c.Art : null;
                    track = new(media.Title, media.Artist ?? "", session.SourceAppUserModelId ?? "", same ?? await ReadArt(media),
                        playing, time.Position, time.EndTime - time.StartTime, time.LastUpdatedTime.LocalDateTime);
                }
            }
        }
        catch (Exception e) { App.Log(e); } // pemutar bisa ditutup di tengah pembacaan
        if (version != _version) return; // sudah ada pembacaan yang lebih baru
        Current = track;
        Changed?.Invoke();
    }

    private static async Task<ImageSource?> ReadArt(GlobalSystemMediaTransportControlsSessionMediaProperties media)
    {
        if (media.Thumbnail is null) return null;
        try
        {
            using var source = await media.Thumbnail.OpenReadAsync();
            var memory = new MemoryStream();
            await source.AsStreamForRead().CopyToAsync(memory);
            memory.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 256;
            image.StreamSource = memory;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is NotSupportedException or IOException or System.Runtime.InteropServices.COMException) { return null; }
    }

    public async void PlayPause()
    {
        if (_sample && Current is { } c)
        {
            Current = c with { Playing = !c.Playing, Position = c.PositionAt(DateTime.Now), ReadAt = DateTime.Now };
            Changed?.Invoke();
        }
        await Send(s => s.TryTogglePlayPauseAsync().AsTask());
    }

    public async void Next() => await Send(s => s.TrySkipNextAsync().AsTask());
    public async void Previous() => await Send(s => s.TrySkipPreviousAsync().AsTask());

    private async Task Send(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> command)
    {
        if (_session is null) return;
        try { await command(_session); }
        catch (Exception e) { App.Log(e); }
    }

    /// <summary>Lagu contoh untuk "--contoh", supaya tampilan bisa dilihat tanpa memutar musik.</summary>
    public void UseSample()
    {
        _sample = true;
        var art = new DrawingGroup();
        using (var draw = art.Open())
        {
            draw.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x1F, 0x5C, 0x6B), Color.FromRgb(0xF5, 0xA5, 0x24), 60), null, new Rect(0, 0, 100, 100));
            int[] bars = [30, 58, 44, 74, 52, 36];
            for (int i = 0; i < bars.Length; i++)
                draw.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xE6, 0xFF, 0xF7, 0xE8)), null, new Rect(14 + i * 12.5, 88 - bars[i], 8, bars[i]), 3, 3);
        }
        var image = new DrawingImage(art);
        image.Freeze();
        Current = new("Lagu contoh", "Nama artis", "Contoh", image, true, TimeSpan.FromSeconds(74), TimeSpan.FromSeconds(218), DateTime.Now);
        Changed?.Invoke();
    }
}
