using System.ComponentModel;
using System.Windows.Media;
using ConcertoDock.Core;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Satu tempat di dock. Skalanya diatur dock saat kursor lewat.</summary>
internal abstract class DockEntry : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private double _cell = DockLayout.MaxCell, _scale = 1;

    public virtual bool Grows => true;
    public virtual double BaseWidth => _cell;
    public double Width => BaseWidth * _scale;
    public double IconSize => (_cell - 8) * _scale;

    /// <summary>Ukuran normal; mengecil kalau aplikasinya banyak.</summary>
    public void SetCell(double cell)
    {
        if (cell == _cell) return;
        _cell = cell;
        RaiseSize();
    }

    public void SetScale(double scale)
    {
        if (Math.Abs(scale - _scale) < 0.0005) return;
        _scale = scale;
        RaiseSize();
    }

    private void RaiseSize()
    {
        Raise(nameof(Width));
        Raise(nameof(IconSize));
    }

    protected void Raise(string? property) => PropertyChanged?.Invoke(this, new(property));
}

internal sealed class SeparatorEntry : DockEntry
{
    public override bool Grows => false;
    public override double BaseWidth => 13;
}

/// <summary>Tombol bawaan dock dengan ikon buatan sendiri.</summary>
internal sealed class TileEntry(string tip, string shape, string top, string bottom, Action run) : DockEntry
{
    public string Tip { get; } = tip;
    public Geometry Shape { get; } = Geometry.Parse(shape);
    public Brush Fill { get; } = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
    public Action Run { get; } = run;
}

/// <summary>Aplikasi. Isinya diganti di tempat supaya tampilan tidak berkedip.</summary>
internal sealed class AppEntry(DockItem item) : DockEntry
{
    public DockItem Item { get; private set; } = item;
    public ImageSource? Icon { get; private set; } = LoadIcon(item);
    public string Initial => Item.Name.Length > 0 ? Item.Name[..1].ToUpperInvariant() : "?";
    public bool HasIcon => Icon is not null;
    public bool IsActive => Item.IsActive;

    /// <summary>Titik di bawah ikon: satu per jendela, paling banyak tiga.</summary>
    public bool Dot1 => Item.Windows.Count >= 1;
    public bool Dot2 => Item.Windows.Count >= 2;
    public bool Dot3 => Item.Windows.Count >= 3;

    public string Tip => Item.Windows.Count switch
    {
        0 => Item.Name,
        1 => Item.Windows[0].Title,
        int n => $"{Item.Name} ({n} jendela)",
    };

    public void Update(DockItem item)
    {
        Item = item;
        Icon ??= LoadIcon(item);
        Raise(null);
    }

    private static ImageSource? LoadIcon(DockItem item) =>
        ShellItems.Icon(item.Target, item.Windows.Count > 0 ? item.Windows[0].Handle : 0);
}
