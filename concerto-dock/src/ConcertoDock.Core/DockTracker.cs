namespace ConcertoDock.Core;

/// <summary>
/// Menyusun isi dock dari sematan dan jendela yang terbuka. Windows memberi daftar jendela
/// menurut tumpukan (yang terakhir dipakai di depan), jadi urutan kemunculan pertama diingat
/// di sini supaya ikon tidak berpindah-pindah setiap kali jendela diklik.
/// </summary>
public sealed class DockTracker
{
    private readonly List<nint> _seen = [];

    public IReadOnlyList<DockItem> Update(
        IReadOnlyList<PinnedApp> pins, IReadOnlyList<WindowInfo> windows, nint foreground)
    {
        var open = windows.Select(w => w.Handle).ToHashSet();
        _seen.RemoveAll(h => !open.Contains(h));
        foreach (var w in windows)
            if (!_seen.Contains(w.Handle)) _seen.Add(w.Handle);

        var groups = windows
            .OrderBy(w => _seen.IndexOf(w.Handle))
            .GroupBy(w => w.AppKey)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<WindowInfo>)g.ToList());

        var items = new List<DockItem>();
        var pinned = new HashSet<string>();
        foreach (var pin in pins)
        {
            if (!pinned.Add(pin.Key)) continue;
            var own = groups.GetValueOrDefault(pin.Key) ?? [];
            items.Add(new DockItem(pin.Key, pin.Name, pin.Target, pin.Arguments, true, Active(own), own));
        }

        foreach (var (key, own) in groups
                     .Where(g => !pinned.Contains(g.Key))
                     .OrderBy(g => _seen.IndexOf(g.Value[0].Handle)))
            items.Add(new DockItem(key, own[0].AppName, own[0].Target, null, false, Active(own), own));

        return items;

        bool Active(IReadOnlyList<WindowInfo> own) => own.Any(w => w.Handle == foreground);
    }
}

public enum ClickKind { Launch, Activate, Minimize, ShowList }

public readonly record struct ClickAction(ClickKind Kind, nint Window = 0)
{
    /// <summary>Klik kiri: buka, fokus, kecilkan, atau pilih jendela kalau lebih dari satu.</summary>
    public static ClickAction For(DockItem item, nint foreground) => item.Windows.Count switch
    {
        0 => new(ClickKind.Launch),
        1 when item.Windows[0].Handle == foreground => new(ClickKind.Minimize, foreground),
        1 => new(ClickKind.Activate, item.Windows[0].Handle),
        _ => new(ClickKind.ShowList),
    };
}
