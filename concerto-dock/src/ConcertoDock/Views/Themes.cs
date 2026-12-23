using System.Windows;
using System.Windows.Media;
using ConcertoDock.Core;
using Microsoft.Win32;

namespace ConcertoDock.Views;

/// <summary>Warna dock, menu, dan pengaturan. Notch selalu hitam supaya menyatu dengan tepi layar.</summary>
internal static class Themes
{
    private sealed record Palette(string GlassTop, string GlassBottom, string GlassLine, string Panel, string Line, string Text, string Muted, string Hover, string Accent);

    private static readonly Palette Light = new("#EBF6F8FE", "#D9DDE4F6", "#F2FFFFFF", "#F8F9FD", "#D3D8E6", "#151826", "#5A6175", "#E7EBF6", "#B25A00");
    private static readonly Palette Dark = new("#E6343842", "#E61A1C22", "#40FFFFFF", "#1D1F26", "#383C48", "#F3F5FA", "#A6ADBE", "#2C2F3A", "#F5A524");

    public static void Apply(DockTheme theme)
    {
        var p = theme switch
        {
            DockTheme.Gelap => Dark,
            DockTheme.Windows => FromWindows(),
            _ => Light,
        };
        Set("Glass", new LinearGradientBrush(Parse(p.GlassTop), Parse(p.GlassBottom), 90));
        Set("GlassLine", new SolidColorBrush(Parse(p.GlassLine)));
        Set("Panel", new SolidColorBrush(Parse(p.Panel)));
        Set("Line", new SolidColorBrush(Parse(p.Line)));
        Set("Text", new SolidColorBrush(Parse(p.Text)));
        Set("Muted", new SolidColorBrush(Parse(p.Muted)));
        Set("Hover", new SolidColorBrush(Parse(p.Hover)));
        Set("Accent", new SolidColorBrush(Parse(p.Accent)));
    }

    private static Palette FromWindows()
    {
        object? light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
        var basis = light is 1 ? Light : Dark;
        // Windows menyimpan warna aksen sebagai 0xAABBGGRR.
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is not int abgr) return basis;
        var panel = Parse(basis.Panel);
        var accent = Rgb.Readable(new((byte)abgr, (byte)(abgr >> 8), (byte)(abgr >> 16)), new(panel.R, panel.G, panel.B));
        return basis with { Accent = $"#{accent.R:X2}{accent.G:X2}{accent.B:X2}" };
    }

    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private static void Set(string key, Brush brush)
    {
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }
}
