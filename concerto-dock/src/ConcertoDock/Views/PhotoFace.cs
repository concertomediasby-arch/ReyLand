using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ConcertoDock.Core;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Satu foto yang memenuhi kartu, dan berganti perlahan ke foto berikutnya.</summary>
internal sealed class PhotoFace : WidgetFace
{
    private readonly Image _old = new() { Stretch = Stretch.Fill }, _new = new() { Stretch = Stretch.Fill };
    private readonly Canvas _empty = new();
    private readonly TextBlock _title, _hint;

    public PhotoFace(WidgetSources sources, bool wide) : base(sources, Dark)
    {
        double width = WidgetWindow.LengthOf(wide ? 2 : 1);
        _empty.Children.Add(At(Line("M7,2 H33 A5,5 0 0 1 38,7 V27 A5,5 0 0 1 33,32 H7 A5,5 0 0 1 2,27 V7 A5,5 0 0 1 7,2 Z M3,28 L14,16 L23,26 L28,21 L37,29 M30,11 A2.6,2.6 0 1 1 24.8,11 A2.6,2.6 0 1 1 30,11", Pale, 2.6), width / 2 - 20, 42));
        _title = Words(15.5, White, FontWeights.SemiBold, TextAlignment.Center);
        _hint = Words(12.5, Pale, FontWeights.Medium, TextAlignment.Center);
        _hint.TextWrapping = TextWrapping.Wrap;
        (_title.Width, _hint.Width) = (width - 24, Math.Min(width - 32, 230));
        _empty.Children.Add(At(_title, 12, 88));
        _empty.Children.Add(At(_hint, (width - _hint.Width) / 2, 110));
        Put(_empty, 0, 0);
        Put(_old, 0, 0, width, WidgetGrid.Unit);
        Put(_new, 0, 0, width, WidgetGrid.Unit);
    }

    private PhotoService Photos => Sources.Dock.Widgets.Photos;

    public override void Update(DateTime now)
    {
        Photos.Tick(now);
        Show(Photos.Picture);
        if (!IsNew(Photos.State.ToString())) return;
        _empty.Visibility = Photos.State == PhotoState.Ada ? Visibility.Collapsed : Visibility.Visible;
        (_title.Text, _hint.Text) = Photos.State switch
        {
            PhotoState.Mencari => ("Foto", "Mencari foto…"),
            PhotoState.Kosong => ("Belum ada foto", "Klik untuk ganti folder"),
            PhotoState.TakTerbaca => ("Tidak bisa dibuka", "Fotonya rusak atau formatnya belum didukung"),
            PhotoState.BelumTerunduh => ("Masih di OneDrive", "Unduh dulu fotonya ke laptop"),
            PhotoState.Hilang => ("Folder tidak ada", "Klik untuk pilih lagi"),
            _ => ("Foto", "Klik untuk pilih folder"),
        };
    }

    private void Show(ImageSource? picture)
    {
        if (ReferenceEquals(picture, _new.Source)) return;
        (_old.Source, _new.Source) = (_new.Source, picture);
        _new.BeginAnimation(OpacityProperty, null);
        if (_old.Source is null || picture is null || !SystemParameters.ClientAreaAnimation)
        {
            _old.Source = null;
            return;
        }
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(1.4)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop };
        Timeline.SetDesiredFrameRate(fade, 30);
        // Foto lama dilepas begitu tertutup, kecuali sudah ada foto lain yang menyusul.
        fade.Completed += (_, _) => { if (ReferenceEquals(_new.Source, picture)) _old.Source = null; };
        _new.BeginAnimation(OpacityProperty, fade);
    }

    public override void Open()
    {
        if (Photos is { State: PhotoState.Ada, Current: { } path }) SystemStatus.OpenFile(path);
        else Sources.Dock.PickPhotoFolder();
    }
}
