using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ConcertoDock.Views;

/// <summary>Kartu di Pusat Kontrol: ikon bulat, nama, dan keadaannya. Biru berarti menyala.</summary>
internal sealed class ControlTile : Button
{
    private static readonly Brush Lit = Frozen("#0A84FF"), LitTile = Frozen("#17395E"), Dark = Frozen("#4A4A50");

    private readonly string _defaultNote;
    private readonly TextBlock _note;
    private readonly Border _badge;

    public ControlTile(string name, Geometry icon, string note, Style iconStyle)
    {
        _defaultNote = note;
        _note = new() { Text = note, FontSize = 13.5, Foreground = Frozen("#B4B4BC"), TextTrimming = TextTrimming.CharacterEllipsis };
        _badge = new() { Width = 38, Height = 38, CornerRadius = new(19), Background = Dark, Child = new Path { Style = iconStyle, Data = icon, StrokeThickness = 1.8 } };
        HorizontalContentAlignment = HorizontalAlignment.Left;
        Padding = new(11, 0, 4, 0);
        Content = new DockPanel
        {
            Children =
            {
                _badge,
                new StackPanel
                {
                    Margin = new(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                    Children = { new TextBlock { Text = name, FontSize = 16, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, _note },
                },
            },
        };
        System.Windows.Automation.AutomationProperties.SetName(this, name);
    }

    public void SetNote(string? note) => _note.Text = note ?? _defaultNote;

    /// <summary>Null berarti keadaannya tidak diketahui; kartunya cukup jadi pintasan.</summary>
    public void SetOn(bool? on, Brush off)
    {
        SetNote(on switch { true => "Nyala", false => "Mati", _ => null });
        _badge.Background = on == true ? Lit : Dark;
        Background = on == true ? LitTile : off;
    }

    private static SolidColorBrush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
