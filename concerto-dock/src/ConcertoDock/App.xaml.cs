using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using ConcertoDock.Core;
using ConcertoDock.Services;
using ConcertoDock.Views;

namespace ConcertoDock;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Jendelanya kecil dan transparan: digambar CPU lebih ringan daripada menyiapkan GPU, dan lebih hemat RAM.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        // "ConcertoDock.exe --pulihkan" mengembalikan taskbar Windows tanpa membuka dock.
        if (e.Args.Contains("--pulihkan"))
        {
            WindowsTaskbar.Restore();
            Shutdown();
            return;
        }

        _single = new Mutex(true, @"Local\ConcertoDock", out bool first);
        if (!first)
        {
            Shutdown();
            return;
        }

        // Apa pun yang terjadi, jangan tinggalkan pengguna tanpa taskbar.
        AppDomain.CurrentDomain.UnhandledException += (_, args) => { WindowsTaskbar.Restore(); Log(args.ExceptionObject); };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => WindowsTaskbar.Restore();
        WindowsTaskbar.Restore();

        var store = new SettingsStore(Path.Combine(AppPaths.Data, "settings.json"));
        var settings = store.Load();
        bool firstRun = settings is null;
        settings ??= new DockSettings { Pins = ShellItems.ImportTaskbarPins() };
        if (firstRun) store.Save(settings);

        Themes.Apply(settings.Theme);
        var media = new MediaService(Dispatcher);
        var weather = new WeatherService();
        var notch = new NotchWindow(settings, store, media, weather, new ClipboardService(Dispatcher), new ShelfService(Dispatcher), new NoticeService());
        var dock = new DockWindow(settings, store, notch, media);
        notch.SettingsRequested += dock.OpenSettings;
        // "--contoh" menampilkan lagu, cuaca, dan salinan contoh, untuk melihat tampilan tanpa musik dan internet.
        if (e.Args.Contains("--contoh")) weather.UseSample();
        if (e.Args.Contains("--notifikasi")) notch.Notices.UseSample();
        notch.Show();
        dock.Show();
        if (e.Args.Contains("--contoh"))
        {
            media.UseSample();
            notch.Clips.UseSample();
        }
        else media.Start();
        if (firstRun) dock.OpenSettings();
    }

    internal static void Log(object error)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Data);
            File.AppendAllText(Path.Combine(AppPaths.Data, "error.log"), $"{DateTime.Now:s} {error}\n\n");
        }
        catch (IOException) { }
    }
}
