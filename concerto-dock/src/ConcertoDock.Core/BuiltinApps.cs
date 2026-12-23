namespace ConcertoDock.Core;

/// <summary>Gambar ikon buatan sendiri yang tersedia untuk dock.</summary>
public enum TileArt { Folder, Mail, Photos, Music, Weather, Maps, Todo, Notes, Calculator, Settings, Toggles, Downloads, Trash, Peek, Launcher }

/// <summary>Aplikasi bawaan Windows 11 yang punya ikon seragam di dock.</summary>
public static class BuiltinApps
{
    private static readonly (string Part, TileArt Art)[] Known =
    [
        (@"\windows\explorer.exe", TileArt.Folder),
        ("microsoft.outlookforwindows_", TileArt.Mail),
        ("microsoft.windowscommunicationsapps_", TileArt.Mail),
        ("microsoft.windows.photos_", TileArt.Photos),
        ("microsoft.zunemusic_", TileArt.Music),
        ("microsoft.bingweather_", TileArt.Weather),
        ("microsoft.windowsmaps_", TileArt.Maps),
        ("microsoft.todos_", TileArt.Todo),
        ("microsoft.windowsnotepad_", TileArt.Notes),
        ("microsoft.microsoftstickynotes_", TileArt.Notes),
        (@"\notepad.exe", TileArt.Notes),
        ("microsoft.windowscalculator_", TileArt.Calculator),
        (@"\calc.exe", TileArt.Calculator),
        ("windows.immersivecontrolpanel_", TileArt.Settings),
    ];

    /// <summary>Alamat aplikasi yang ditawarkan di Pengaturan. Yang tidak terpasang dilewati.</summary>
    public static readonly IReadOnlyList<string> Targets =
    [
        .. new[]
        {
            "Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows",
            "Microsoft.Windows.Photos_8wekyb3d8bbwe!App",
            "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",
            "Microsoft.BingWeather_8wekyb3d8bbwe!App",
            "Microsoft.WindowsMaps_8wekyb3d8bbwe!App",
            "Microsoft.Todos_8wekyb3d8bbwe!App",
            "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App",
            "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
            "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel",
        }.Select(id => AppKey.AppsFolder + id),
    ];

    /// <summary>File Explorer, yang selalu ada di folder Windows.</summary>
    public static PinnedApp Explorer { get; } = Pin(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\explorer.exe");

    private static PinnedApp Pin(string target) => new(AppKey.FromPath(target), "File Explorer", target);

    /// <summary>
    /// Pintasan File Explorer di taskbar Windows tidak menyebut letak aplikasinya, jadi dulu tersemat sebagai aplikasi lain
    /// di samping File Explorer yang sebenarnya. Di sini keduanya disatukan.
    /// </summary>
    public static PinnedApp Resolve(PinnedApp pin) => pin.Target.EndsWith(@"\File Explorer.lnk", StringComparison.OrdinalIgnoreCase) ? Explorer : pin;

    public static TileArt? ArtFor(string key)
    {
        foreach (var (part, art) in Known)
            if (key.Contains(part, StringComparison.OrdinalIgnoreCase)) return art;
        return null;
    }
}
