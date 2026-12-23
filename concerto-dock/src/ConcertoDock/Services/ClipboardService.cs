using System.Collections.Specialized;
using System.IO;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;

namespace ConcertoDock.Services;

/// <summary>
/// Mencatat yang disalin selama fiturnya dinyalakan. Clipboard dibaca di thread sendiri, karena aplikasi asalnya
/// bisa lambat menjawab (misalnya Remote Desktop) dan dock tidak boleh ikut macet.
/// </summary>
internal sealed class ClipboardService(Dispatcher ui)
{
    private const int ClipboardUpdate = 0x031D;
    private const nint MessageOnly = -3;
    private const string Png = "PNG", NoMonitor = "ExcludeClipboardContentFromMonitorProcessing", ViewerIgnore = "Clipboard Viewer Ignore", CanInclude = "CanIncludeInClipboardHistory";

    private readonly ClipHistory _history = new();
    private readonly Timer _tidy = new(_ => GiveBackMemory());
    private Dispatcher? _worker;
    private volatile bool _images;

    public IReadOnlyList<ClipItem> Items => _history.Items;
    public bool Running => _worker is not null;
    public event Action? Changed;

    /// <summary>Menyesuaikan dengan pengaturan. Riwayat langsung dibuang saat fiturnya dimatikan.</summary>
    public void Apply(DockSettings settings)
    {
        bool wanted = settings.Clipboard && settings.ShowNotch, changed = _history.SetLimit(settings.ClipboardLimit);
        _images = settings.ClipboardImages;
        if (!_images) changed |= _history.RemoveImages();
        if (wanted != Running)
        {
            changed = true;
            if (wanted) Start();
            else Stop();
        }
        if (changed) Update(true);
    }

    public void Remove(ClipItem item)
    {
        if (_history.Remove(item.Key)) Update(item.Image is not null);
    }

    public void Clear()
    {
        _history.Clear();
        Update(true);
    }

    /// <summary>Menaruh salinan lama kembali ke clipboard. False kalau clipboard sedang dikunci aplikasi lain.</summary>
    public async Task<bool> CopyAsync(ClipItem item)
    {
        if (_worker is not { } worker) return false;
        bool done = await worker.InvokeAsync(() => Put(item));
        if (done) Record(worker, item with { At = DateTimeOffset.Now, Source = null });
        return done;
    }

    private void Start()
    {
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            var worker = _worker = Dispatcher.CurrentDispatcher;
            ready.Set();
            int tries = 0;
            // Aplikasi sering mengubah clipboard beberapa kali untuk satu salinan, jadi tunggu sampai tenang.
            var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
            settle.Tick += (_, _) =>
            {
                settle.Stop();
                try
                {
                    if (Read() is { } item) ui.BeginInvoke(() => Record(worker, item));
                }
                catch (ExternalException) when (++tries < 5) { settle.Start(); } // masih dikunci aplikasi lain
                catch (Exception e) { App.Log(e); } // isinya rusak atau tidak bisa dibaca; dock harus tetap jalan
            };
            using var listener = new HwndSource(new HwndSourceParameters("ConcertoClipboard") { ParentWindow = MessageOnly, WindowStyle = 0 });
            listener.AddHook((nint _, int msg, nint _, nint _, ref bool _) =>
            {
                if (msg == ClipboardUpdate) { tries = 0; settle.Stop(); settle.Start(); }
                return 0;
            });
            Native.AddClipboardFormatListener(listener.Handle);
            Dispatcher.Run();
            Native.RemoveClipboardFormatListener(listener.Handle);
        }) { IsBackground = true, Name = "Clipboard" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
    }

    private void Stop()
    {
        _worker?.BeginInvokeShutdown(DispatcherPriority.Send);
        _worker = null;
        _history.Clear();
    }

    private void Record(Dispatcher from, ClipItem item)
    {
        // Salinan yang masih dibaca saat fiturnya dimatikan tidak boleh ikut tercatat.
        if (from != _worker || (item.Kind == ClipKind.Gambar && !_images)) return;
        if (_history.Add(item)) Update(item.Image is not null);
    }

    private void Update(bool tidy)
    {
        Changed?.Invoke();
        if (tidy) _tidy.Change(1500, Timeout.Infinite);
    }

    /// <summary>
    /// Mengolah satu tangkapan layar butuh puluhan MB sesaat. Tanpa ini sisanya bisa bertahan lama,
    /// karena aplikasi yang lebih banyak diam jarang memicu pembersihan memori sendiri.
    /// </summary>
    private static void GiveBackMemory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
    }

    // ---- Berjalan di thread clipboard ----

    private ClipItem? Read()
    {
        if (Clipboard.GetDataObject() is not { } data || IsPrivate(data)) return null;
        var now = DateTimeOffset.Now;
        string? source = SourceApp();
        if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files) return ClipItem.OfFiles(files, source, now);
        // Excel dan sejenisnya menaruh teks sekaligus gambarnya; yang dicari biasanya teksnya.
        if (data.GetDataPresent(DataFormats.UnicodeText) && data.GetData(DataFormats.UnicodeText) is string text && ClipItem.OfText(text, source, now) is { } words) return words;
        if (!_images) return null;
        byte[]? png = data.GetDataPresent(Png, false) ? (data.GetData(Png, false) as MemoryStream)?.ToArray() : null;
        if (png is null)
        {
            if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not { } picture) return null;
            // Banyak aplikasi mengosongkan bagian tembus pandangnya, jadi gambarnya bisa tampak hilang kalau tidak dibuang.
            png = Encode(new FormatConvertedBitmap(picture, PixelFormats.Bgr24, null, 0));
        }
        return Picture(png, source, now);
    }

    private static ClipItem Picture(byte[] png, string? source, DateTimeOffset now)
    {
        var size = BitmapDecoder.Create(new MemoryStream(png), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
        int width = size.PixelWidth, height = size.PixelHeight;
        var small = new BitmapImage();
        small.BeginInit();
        small.CacheOption = BitmapCacheOption.OnLoad;
        small.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        // Cukup untuk kartu, dan dibatasi untuk gambar yang sangat tinggi seperti tangkapan layar panjang.
        small.DecodePixelWidth = Math.Max(1, (int)Math.Min(Math.Min(width, 300), Math.Sqrt(300_000.0 * width / height)));
        small.StreamSource = new MemoryStream(png);
        small.EndInit();
        small.StreamSource = null;
        small.Freeze();
        return ClipItem.OfImage(png, width, height, source, now, small);
    }

    private static byte[] Encode(BitmapSource picture)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>Penanda dari pengelola kata sandi dan jendela privat browser: jangan dicatat.</summary>
    private static bool IsPrivate(IDataObject data) =>
        data.GetDataPresent(NoMonitor, false) || data.GetDataPresent(ViewerIgnore, false)
        || (data.GetDataPresent(CanInclude, false) && data.GetData(CanInclude, false) is MemoryStream flag && flag.ToArray() is { Length: >= 4 } bytes && BitConverter.ToInt32(bytes) == 0);

    private static string? SourceApp()
    {
        nint owner = Native.GetClipboardOwner();
        if (owner == 0) return null;
        Native.GetWindowThreadProcessId(owner, out uint pid);
        return pid == Environment.ProcessId ? null : WindowWatcher.AppName(owner, pid);
    }

    private static bool Put(ClipItem item)
    {
        var data = new DataObject();
        switch (item.Kind)
        {
            case ClipKind.File:
                var files = new StringCollection();
                files.AddRange(item.Files);
                data.SetFileDropList(files);
                break;
            case ClipKind.Gambar:
                var picture = BitmapFrame.Create(new MemoryStream(item.Image!), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                data.SetImage(new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0)); // BitmapFrame langsung tidak terbaca aplikasi lain
                data.SetData(Png, new MemoryStream(item.Image!), false);
                break;
            default:
                data.SetText(item.Text, TextDataFormat.UnicodeText);
                break;
        }
        return Put(data);
    }

    /// <summary>Menyalin tulisan biasa, misalnya isi widget Catatan.</summary>
    public static void CopyText(string text)
    {
        var data = new DataObject();
        data.SetText(text, TextDataFormat.UnicodeText);
        Put(data);
    }

    private static bool Put(DataObject data)
    {
        try
        {
            Clipboard.SetDataObject(data, true); // tetap bisa ditempel walau dock ditutup
            return true;
        }
        catch (ExternalException) { return false; }
    }

    /// <summary>Salinan contoh, untuk melihat tampilan.</summary>
    public void UseSample()
    {
        if (!Running) return;
        var now = DateTimeOffset.Now;
        var art = new DrawingVisual();
        using (var draw = art.RenderOpen())
        {
            draw.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x24, 0x5B, 0x6B), Color.FromRgb(0xF5, 0xA6, 0x23), 60), null, new(0, 0, 640, 400));
            for (int i = 0; i < 5; i++) draw.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xD8, 0xFF, 0xF3, 0xDC)), null, new(170 + i * 64, 200 - (60 + i * 47 % 90), 38, 2 * (60 + i * 47 % 90)), 19, 19);
        }
        var bitmap = new RenderTargetBitmap(640, 400, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(art);
        ClipItem?[] items =
        [
            ClipItem.OfText("Terima kasih sudah menghubungi kami.", "WhatsApp", now.AddHours(-3)),
            ClipItem.OfFiles([@"C:\Users\Kamu\Desktop\Rencana konten.xlsx", @"C:\Users\Kamu\Desktop\Logo.png", @"C:\Users\Kamu\Desktop\Brief.docx"], "File Explorer", now.AddMinutes(-48)),
            Picture(Encode(bitmap), "Snipping Tool", now.AddMinutes(-12)),
            ClipItem.OfText("https://www.youtube.com/watch?v=contoh", "Google Chrome", now.AddMinutes(-5)),
            ClipItem.OfText("Halo kak, revisi posternya sudah selesai. Boleh dicek dulu sebelum naik cetak?", "WhatsApp", now),
        ];
        foreach (var item in items) if (item is not null) _history.Add(item);
        Changed?.Invoke();
    }
}
