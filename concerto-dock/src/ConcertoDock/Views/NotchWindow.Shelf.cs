using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;
using ConcertoDock.Services;

namespace ConcertoDock.Views;

/// <summary>Rak file: file diseret ke notch untuk dititipkan, lalu diseret lagi ke tempat lain.</summary>
public partial class NotchWindow
{
    private const double ShelfRow = 70;
    private const int ShelfVisible = 7;
    private const string Paper = "M6,1.5 H13.5 L19.5,7.5 V20 A2,2 0 0 1 17.5,22 H6 A2,2 0 0 1 4,20 V3.5 A2,2 0 0 1 6,1.5 Z M13.2,1.8 V7.8 H19.2 ";

    /// <summary>Hidup selama ada file yang diseret di atas notch. Windows tidak selalu memberi tahu saat kursornya pergi.</summary>
    private readonly DispatcherTimer _dragging = new() { Interval = TimeSpan.FromMilliseconds(300) };

    private readonly ShelfService _shelf;
    private string? _shelfChoice, _shelfMessage;
    private bool _dragOut, _shelfQueued;

    private bool DraggingIn => _dragging.IsEnabled && !_dragOut;

    private void StartShelf()
    {
        _dragging.Tick += (_, _) =>
        {
            if (CursorInside()) return;
            _dragging.Stop();
            _hover.Stop();
            UpdateShelf();
            if (_dragOut) SetOpen(false); // jangan menutupi tempat yang dituju
            else CloseAfter(TimeSpan.FromMilliseconds(450));
        };
        _shelf.Changed += () =>
        {
            if (_shelfQueued) return;
            _shelfQueued = true;
            Dispatcher.BeginInvoke(() => { _shelfQueued = false; UpdateShelf(); }, DispatcherPriority.Background);
        };
    }

    /// <summary>Selama ada yang diseret, WPF tidak ikut mencatat letak kursor, jadi tanya Windows langsung.</summary>
    private bool CursorInside() =>
        Native.GetCursorPos(out var at) && Shell.PointFromScreen(new(at.X, at.Y)) is var p && p.X >= 0 && p.Y >= -1 && p.X < Shell.ActualWidth && p.Y < Shell.ActualHeight;

    // ---- Diseret masuk ----

    private void OnFileDrag(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Handled = true;
        e.Effects = _dragOut ? DragDropEffects.None : DropEffect(e);
        _leave.Stop();
        bool started = !_dragging.IsEnabled;
        if (started) _dragging.Start();
        if (!_open) _hover.IsEnabled = true;
        else if (_page != Page.Rak) Show(Page.Rak);
        else if (started) UpdateShelf();
    }

    private void OnFileDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Handled = true;
        _dragging.Stop();
        _hover.Stop();
        e.Effects = _dragOut ? DragDropEffects.None : DropEffect(e);
        if (_dragOut) return;
        try
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) AddToShelf(files);
        }
        catch (COMException) { e.Effects = DragDropEffects.None; }
        Show(Page.Rak);
        SetOpen(true);
        CloseAfter(TimeSpan.FromSeconds(3));
    }

    /// <summary>Tidak pernah "pindah", karena File Explorer akan menghapus file aslinya.</summary>
    private static DragDropEffects DropEffect(DragEventArgs e) =>
        e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy : e.AllowedEffects & DragDropEffects.Link;

    private void AddToShelf(string[] files)
    {
        int left = Shelf.Add(_settings.Shelf, files);
        _shelfMessage = left > 0 ? $"Rak penuh, {left} file tidak ikut. Batasnya {Shelf.Limit}." : null;
        _shelfChoice = null;
        _store.Save(_settings);
    }

    // ---- Diseret keluar ----

    private void MakeDraggable(UIElement card, Func<IEnumerable<string>> files)
    {
        Point? pressed = null;
        card.PreviewMouseLeftButtonDown += (_, e) => pressed = e.GetPosition(this);
        card.PreviewMouseLeftButtonUp += (_, _) => pressed = null;
        card.PreviewMouseMove += (_, e) =>
        {
            if (pressed is not { } from || e.LeftButton != MouseButtonState.Pressed) return;
            var moved = e.GetPosition(this) - from;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            pressed = null;
            e.Handled = true;
            DragOut([.. files().Where(f => _shelf.Find(f).Exists)]);
        };
    }

    private void DragOut(string[] files)
    {
        if (files.Length == 0) return;
        Mouse.Capture(null);
        _dragOut = true;
        var done = DragDropEffects.None;
        try { done = DragDrop.DoDragDrop(Shell, new DataObject(DataFormats.FileDrop, files), DragDropEffects.Copy | DragDropEffects.Link); }
        catch (COMException e) { App.Log(e); }
        _dragOut = false;
        _dragging.Stop();
        if (done != DragDropEffects.None && _settings.ShelfRemoveUsed)
        {
            foreach (string file in files) Shelf.Remove(_settings.Shelf, file);
            _store.Save(_settings);
        }
        UpdateShelf();
        CloseAfter(TimeSpan.FromMilliseconds(450));
    }

    // ---- Tampilan ----

    /// <param name="check">Periksa juga apakah filenya berubah atau hilang.</param>
    private void UpdateShelf(bool check = false)
    {
        if (!_open || _page is not Page.Rak) return;
        var paths = _settings.Shelf;
        if (check) _shelf.Refresh(paths);
        bool show = paths.Count > 0 && !DraggingIn;
        ShelfBody.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ShelfDrop.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        ShelfOutline.Stroke = ShelfDropIcon.Fill = Brush(DraggingIn ? "Sky" : "Soft");
        ShelfOutline.Opacity = DraggingIn ? 1 : 0.45;
        (ShelfDropTitle.Text, ShelfDropNote.Text) = DraggingIn
            ? ("Lepaskan di sini", "File aslinya tetap di tempatnya.")
            : ("Rak masih kosong", "Seret file ke notch untuk dititipkan,\nlalu seret lagi ke folder atau aplikasi lain.");

        ShelfMain.Child = null;
        ShelfCards.Children.Clear();
        if (!show) return;
        string choice = paths.Find(p => p == _shelfChoice) ?? paths[0];
        ShelfMain.Child = MainCard(_shelf.Find(choice));
        foreach (string path in paths) if (path != choice) ShelfCards.Children.Add(SmallCard(_shelf.Find(path)));

        var files = paths.ConvertAll(_shelf.Find);
        string count = files.Exists(f => f.IsFolder) ? $"{files.Count} item" : $"{files.Count} file";
        if (files.TrueForAll(f => f.Size >= 0)) count += ", " + Shelf.SizeText(files.Sum(f => f.Size));
        ShelfNote.Text = _shelfMessage ?? count + (files.Count > ShelfVisible ? ". Scroll untuk melihat semuanya." : ". Seret ke folder atau aplikasi.");
        ShelfAll.Visibility = files.Count(f => f.Exists) > 1 ? Visibility.Visible : Visibility.Collapsed;
        ShelfNote.Foreground = Brush(_shelfMessage is null ? "Soft" : "Orange");
    }

    private Grid MainCard(ShelfFile file)
    {
        string name = Shelf.NameOf(file.Path);
        var picture = FilePicture(file, 56, 160);
        picture.VerticalAlignment = VerticalAlignment.Top;
        picture.HorizontalAlignment = HorizontalAlignment.Center;
        picture.Margin = new(0, 12, 0, 0);
        var texts = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new(14, 0, 14, 9),
            Children =
            {
                new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = Detail(file), FontSize = 12.5, Foreground = Brush(file.Exists ? "Soft" : "Orange"), Margin = new(0, 6, 0, 2) },
            },
        };
        var card = new Grid { Background = Brushes.Transparent, Children = { picture, texts } };
        if (file.Exists)
        {
            var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 9, 6) };
            tools.Children.Add(Tool("Buka", "M3,8 L8,3 M3.6,2.6 H8.4 V7.4", () => SystemStatus.OpenFile(file.Path)));
            tools.Children.Add(Tool("Tampilkan di folder", "M0.5,1.5 H4 L5,2.8 H10.5 V9 H0.5 Z", () => SystemStatus.ShowInFolder(file.Path)));
            card.Children.Add(tools);
            MakeDraggable(card, () => [file.Path]);
        }
        card.Children.Add(ShelfRemove(card, file.Path, name));
        return card;

        Button Tool(string tip, string shape, Action run)
        {
            var button = new Button { Style = (Style)FindResource("Round"), Width = 24, Height = 24, Margin = new(6, 0, 0, 0), Background = Brush("Raised"), Tag = new CornerRadius(12), ToolTip = tip, Content = new Path { Style = (Style)FindResource("Icon"), StrokeThickness = 1.6, Data = Geometry.Parse(shape) } };
            AutomationProperties.SetName(button, $"{tip}: {name}");
            button.Click += (_, _) => { SetOpen(false); run(); };
            return button;
        }
    }

    private Grid SmallCard(ShelfFile file)
    {
        string name = Shelf.NameOf(file.Path), type = Shelf.TypeOf(file.Path);
        // Akhirannya sudah tertulis di bawah nama, jadi tidak perlu memakan tempat dua kali.
        string title = file.IsFolder || type.Length == 0 ? name : name[..^(type.Length + 1)];
        var picture = FilePicture(file, 28, 28);
        picture.HorizontalAlignment = HorizontalAlignment.Left;
        picture.VerticalAlignment = VerticalAlignment.Center;
        var texts = new StackPanel
        {
            Margin = new(37, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = file.Exists ? ShortType(file) : "Hilang", FontSize = 12, Foreground = Brush(file.Exists ? "Soft" : "Orange"), Margin = new(0, 1, 0, 0) },
            },
        };
        var button = new Button
        {
            Style = (Style)FindResource("Flat"), Background = Brush("Chip"), Tag = new CornerRadius(15), Padding = new(11, 0, 9, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = new Grid { Children = { picture, texts } },
        };
        AutomationProperties.SetName(button, "Pilih " + name);
        button.Click += (_, _) => { _shelfChoice = file.Path; UpdateShelf(); };
        if (file.Exists) MakeDraggable(button, () => [file.Path]);
        var card = new Grid { Width = 122, Height = 60, Margin = new(0, 0, 10, 10), Children = { button } };
        var remove = ShelfRemove(card, file.Path, name);
        (remove.Width, remove.Height, remove.Margin) = (20, 20, new(0, 4, 4, 0));
        card.Children.Add(remove);
        return card;
    }

    private Button ShelfRemove(Grid card, string path, string name) => CornerRemove(card, "Keluarkan dari rak", name, () =>
    {
        Shelf.Remove(_settings.Shelf, path);
        _shelfMessage = null;
        _store.Save(_settings);
        UpdateShelf(true);
    });

    /// <summary>Isi filenya kalau Windows bisa menampilkannya, kalau tidak ikon menurut jenisnya.</summary>
    private FrameworkElement FilePicture(ShelfFile file, double height, double widest)
    {
        double opacity = file.Exists ? 1 : 0.4;
        if (file.Picture is { } picture)
        {
            double width = height * picture.Width / picture.Height, fit = Math.Min(1, widest / width);
            return new Border { Width = width * fit, Height = height * fit, CornerRadius = new(height > 40 ? 8 : 5), Background = new ImageBrush(picture) { Stretch = Stretch.UniformToFill }, Opacity = opacity };
        }
        if (file.IsFolder) return new Path { Data = NotchIcons.Folder, Fill = Brush("Sky"), Stretch = Stretch.Uniform, Height = height * 0.86, Opacity = opacity };
        var (shape, color) = Shelf.KindOf(file.Path) switch
        {
            ShelfKind.Pdf => (Paper + "M8,12.5 H15.5 M8,16.8 H13", "Red"),
            ShelfKind.Dokumen => (Paper + "M8,12.5 H15.5 M8,16.8 H13", "Blue"),
            ShelfKind.Tabel => (Paper + "M8,11.7 H15.5 V17.7 H8 Z M8,14.7 H15.5 M11.75,11.7 V17.7", "Green"),
            ShelfKind.Presentasi => (Paper + "M8.3,17.7 V14.7 M11.75,17.7 V11.7 M15.2,17.7 V13.4", "Orange"),
            ShelfKind.Gambar => ("M4,3 H20 A2,2 0 0 1 22,5 V19 A2,2 0 0 1 20,21 H4 A2,2 0 0 1 2,19 V5 A2,2 0 0 1 4,3 Z M2.5,17.5 L8.3,11.7 L14.2,17.5 L16.6,15.1 L21.5,19 M15.6,8 H15.7", "Sky"),
            ShelfKind.Video => ("M4,4 H20 A2,2 0 0 1 22,6 V18 A2,2 0 0 1 20,20 H4 A2,2 0 0 1 2,18 V6 A2,2 0 0 1 4,4 Z M10,8.4 L15.6,12 L10,15.6 Z", "Purple"),
            ShelfKind.Audio => ("M8.5,18 V5 L20,2.5 V15.5 M8.5,18 A3,3 0 1 1 2.5,18 A3,3 0 1 1 8.5,18 M20,15.5 A3,3 0 1 1 14,15.5 A3,3 0 1 1 20,15.5", "Pink"),
            ShelfKind.Arsip => ("M2.5,3.5 H21.5 V8.5 H2.5 Z M4.2,8.5 V18.5 A2,2 0 0 0 6.2,20.5 H17.8 A2,2 0 0 0 19.8,18.5 V8.5 M9.5,12.5 H14.5", "Yellow"),
            _ => (Paper, "Soft"),
        };
        return new Path { Style = (Style)FindResource("Icon"), Data = Geometry.Parse(shape), Stroke = Brush(color), Stretch = Stretch.Uniform, StrokeThickness = height > 40 ? 3.4 : 2.1, Height = height * 0.84, Opacity = opacity };
    }

    private static string ShortType(ShelfFile file) => file.IsFolder ? "Folder" : Shelf.TypeOf(file.Path) is { Length: > 0 } type ? type : "File";

    private static string Detail(ShelfFile file) => !file.Exists ? "Filenya tidak ditemukan lagi" : file.Size < 0 ? ShortType(file) : $"{ShortType(file)}, {Shelf.SizeText(file.Size)}";

    /// <summary>Scroll menggeser deretan kartu kalau tidak muat, selain itu tetap mengganti halaman.</summary>
    private void OnShelfWheel(object sender, MouseWheelEventArgs e)
    {
        if (ShelfScroll.ScrollableHeight <= 0) return;
        ShelfScroll.ScrollToVerticalOffset(ShelfScroll.VerticalOffset - Math.Sign(e.Delta) * ShelfRow);
        e.Handled = true;
    }

    private void OnShelfAll(object sender, RoutedEventArgs e)
    {
        _shelfMessage = "Tahan tombol ini, lalu seret ke tempat tujuan.";
        UpdateShelf();
    }

    private void OnShelfClear(object sender, RoutedEventArgs e)
    {
        _settings.Shelf.Clear();
        _shelfMessage = null;
        _store.Save(_settings);
        UpdateShelf(true);
    }
}
