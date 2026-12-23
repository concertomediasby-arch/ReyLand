using System.Windows;
using System.Windows.Media;
using ConcertoDock.Core;
using Microsoft.Win32;

namespace ConcertoDock.Views;

/// <summary>Warna dock, menu, dan pengaturan. Notch selalu hitam supaya menyatu dengan tepi layar.</summary>
internal static class Themes
{
    private sealed record Palette(string GlassTop, string GlassBottom, string GlassLine, string Panel, string Line, string Text, string Muted, string Hover, string Accent,
        string Card, string CardLine, string Knob, string Track, string Cpu, string CpuText, string Ram, string RamText);

    private static readonly Palette Light = new("#E8E0E6FA", "#E8CDD5F2", "#F2FFFFFF", "#F8F9FD", "#D3D8E6", "#17203A", "#515B78", "#E7EBF6", "#3346D3",
        "#A6F5F7FD", "#D9FFFFFF", "#D9FFFFFF", "#2917203A", "#36B4EA", "#086592", "#8A78F6", "#5540C8");
    private static readonly Palette Dark = new("#EB363A4A", "#EB1E2029", "#40FFFFFF", "#1D1F26", "#383C48", "#F3F5FA", "#ABB2C4", "#2C2F3A", "#93A2FF",
        "#17FFFFFF", "#24FFFFFF", "#26FFFFFF", "#33FFFFFF", "#48BFF0", "#7DD5FA", "#9C8CFF", "#B9ADFF");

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
        Set("ModuleCard", new SolidColorBrush(Parse(p.Card)));
        Set("ModuleLine", new SolidColorBrush(Parse(p.CardLine)));
        Set("Knob", new SolidColorBrush(Parse(p.Knob)));
        Set("Track", new SolidColorBrush(Parse(p.Track)));
        Set("Cpu", new SolidColorBrush(Parse(p.Cpu)));
        Set("CpuText", new SolidColorBrush(Parse(p.CpuText)));
        Set("Ram", new SolidColorBrush(Parse(p.Ram)));
        Set("RamText", new SolidColorBrush(Parse(p.RamText)));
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
