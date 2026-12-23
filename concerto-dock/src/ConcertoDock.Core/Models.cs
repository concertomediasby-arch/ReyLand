namespace ConcertoDock.Core;

/// <summary>Aplikasi yang disematkan. Target berupa path file atau "shell:AppsFolder\AUMID".</summary>
public sealed record PinnedApp(string Key, string Name, string Target, string? Arguments = null);

/// <summary>Satu jendela yang sedang terbuka, sudah dikenali aplikasinya.</summary>
public sealed record WindowInfo(nint Handle, string Title, string AppKey, string AppName, string Target);

/// <summary>Satu ikon di dock: sematan, aplikasi yang berjalan, atau keduanya.</summary>
public sealed record DockItem(
    string Key,
    string Name,
    string Target,
    string? Arguments,
    bool IsPinned,
    bool IsActive,
    IReadOnlyList<WindowInfo> Windows);

/// <summary>Kunci identitas aplikasi, supaya sematan dan jendelanya bertemu di ikon yang sama.</summary>
public static class AppKey
{
    public const string AppsFolder = @"shell:AppsFolder\";

    public static string FromPath(string path) => "path:" + path.Trim().Trim('"').ToLowerInvariant();

    public static string FromAumid(string aumid) => "aumid:" + aumid.Trim().ToLowerInvariant();

    public static string FromTarget(string target) =>
        target.StartsWith(AppsFolder, StringComparison.OrdinalIgnoreCase)
            ? FromAumid(target[AppsFolder.Length..])
            : FromPath(target);
}
