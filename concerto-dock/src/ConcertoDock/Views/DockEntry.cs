using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ConcertoDock.Core;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Satu tempat di dock. Ukurannya diatur dock: mengikuti bentuk dock dan posisi kursor.</summary>
internal abstract class DockEntry : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private double _cell = DockShape.Small.Cell, _icon = DockShape.Small.Cell - DockShape.Small.Pad, _lift, _scale = 1;

    public virtual bool Grows => true;
    public virtual double BaseWidth => _cell;
    public double Width => BaseWidth * _scale;
    public double IconSize => _icon * _scale;

    /// <summary>Jarak ikon dan titiknya dari tepi bawah dock.</summary>
    public Thickness Lift => new(0, 0, 0, _lift);
    public Thickness DotLift => new(0, 0, 0, Math.Max(1, _lift - 6));

    /// <summary>Ukuran normal: mengikuti bentuk dock, dan mengecil kalau aplikasinya banyak.</summary>
    public void SetSize(double cell, double icon, double lift)
    {
        if (cell == _cell && icon == _icon && lift == _lift) return;
        (_cell, _icon, _lift) = (cell, icon, lift);
        RaiseSize();
        Raise(nameof(Lift));
        Raise(nameof(DotLift));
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

/// <summary>Tombol bawaan dock.</summary>
internal sealed class TileEntry(string tip, ImageSource icon, Action run) : DockEntry
{
    public string Tip { get; } = tip;
    public ImageSource Icon { get; private set; } = icon;
    public Action Run { get; } = run;

    /// <summary>Titik di bawah ikon, hanya dipakai tombol yang punya jendela sendiri.</summary>
    public bool IsRunning { get; private set; }
    public bool IsActive { get; private set; }

    public void SetWindow(bool running, bool active)
    {
        if (running == IsRunning && active == IsActive) return;
        (IsRunning, IsActive) = (running, active);
        Raise(nameof(IsRunning));
        Raise(nameof(IsActive));
    }

    public void SetIcon(ImageSource image)
    {
        Icon = image;
        Raise(nameof(Icon));
    }
}

/// <summary>Aplikasi. Isinya diganti di tempat supaya tampilan tidak berkedip.</summary>
internal sealed class AppEntry : DockEntry
{
    private bool _final;

    public AppEntry(DockItem item)
    {
        Item = item;
        LoadIcon();
    }

    public DockItem Item { get; private set; }
    public ImageSource? Icon { get; private set; }
    public bool IsActive => Item.IsActive;
    public bool IsRunning => Item.Windows.Count > 0;

    public string Tip => Item.Windows.Count switch
    {
        0 => Item.Name,
        1 => Item.Windows[0].Title,
        int n => $"{Item.Name} ({n} jendela)",
    };

    public void Update(DockItem item)
    {
        Item = item;
        LoadIcon();
        Raise(null);
    }

    /// <summary>Ikon buatan sendiri, ikon aplikasinya, atau huruf depan sampai ikonnya bisa dibaca.</summary>
    private void LoadIcon()
    {
        if (_final) return;
        if (BuiltinApps.ArtFor(Item.Key) is { } art) (Icon, _final) = (Tiles.Of(art), true);
        else if (ShellItems.Icon(Item.Target, IsRunning ? Item.Windows[0].Handle : 0) is { } icon) (Icon, _final) = (icon, true);
        else Icon ??= Tiles.Letter(Item.Name.Length > 0 ? Item.Name[..1].ToUpperInvariant() : "?");
    }
}
