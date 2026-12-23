using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ConcertoDock.Core;
using ConcertoDock.Interop;
using Path = System.Windows.Shapes.Path;

namespace ConcertoDock.Views;

/// <summary>
/// Catatan yang ditulis langsung di desktop. Biasanya widget tidak menerima ketikan; fokusnya baru diminta saat
/// catatannya diklik, dan dilepas lagi begitu pengguna mengklik di tempat lain.
/// </summary>
internal sealed class NoteFace : WidgetFace
{
    private const double LineSize = 20;

    private static readonly Brush Yellow = Hex("#FFCC4D"), Faint = Hex("#7F818B");

    private readonly TextBox _title, _text;
    private readonly TextBlock _titleHint = Words(15.5, Faint, FontWeights.Bold), _textHint = Words(13.5, Faint, text: "Isi catatan");
    private readonly Grid _titleRow, _textRow;
    private readonly Ruled _lines = new() { Spacing = LineSize };
    private readonly Path _icon = new() { Fill = Hex("#C9CAD1"), Width = 13, Height = 13, Stretch = Stretch.Uniform };
    private readonly LinearGradientBrush _fade = new() { StartPoint = new(0, 0), EndPoint = new(0, 1) };
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private bool _typing;
    private nint _before;

    public NoteFace(WidgetSources sources, WidgetSpot spot) : base(sources, Dark)
    {
        double width = WidgetWindow.LengthOf(spot.Span), height = WidgetWindow.LengthOf(spot.RowSpan);
        Put(new Ellipse { Fill = Yellow }, 18, 20.5, 7, 7);
        Put(Words(13, Hex("#C9CAD1"), FontWeights.SemiBold, text: "Catatan"), 32, 15.5);
        Put(Press("Tulis catatan", _icon, 13, Brushes.Transparent, OnPen), width - 42, 11, 26, 26);

        _title = Box(15.5, FontWeights.Bold, Note.TitleLimit, "Judul catatan");
        _title.MaxHeight = 3 * LineSize;
        _text = Box(13.5, FontWeights.Normal, Note.TextLimit, "Isi catatan");
        _text.AcceptsReturn = true;
        _titleHint.Margin = _textHint.Margin = new(2, 0, 0, 0);
        Align(_titleHint);
        Align(_textHint);
        _titleRow = new() { Children = { _titleHint, _title } };
        _textRow = new() { Children = { _textHint, _text } };
        DockPanel.SetDock(_titleRow, Dock.Top);
        // Tingginya pas beberapa baris, supaya tidak ada baris yang terpotong di bawah.
        Put(new DockPanel { Children = { _titleRow, new Grid { Children = { _lines, _textRow } } } }, 16, 40, width - 32, Math.Floor((height - 52) / LineSize) * LineSize + 1);

        (_title.Text, _text.Text) = (Settings.Note.Title, Settings.Note.Text);
        foreach (var box in (TextBox[])[_title, _text]) box.TextChanged += (_, _) => OnEdited();
        _text.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScrolled));
        DataObject.AddPastingHandler(_title, OnPasteTitle);
        PreviewKeyDown += OnKey;
        MouseWheel += (_, e) => _text.ScrollToVerticalOffset(_text.VerticalOffset - e.Delta / 120.0 * 2 * LineSize);
        IsKeyboardFocusWithinChanged += (_, e) => { if (e.NewValue is false) Stop(goBack: false); };
        _save.Tick += (_, _) => SaveNow();
        Arrange();
    }

    private static TextBox Box(double size, FontWeight weight, int limit, string name)
    {
        var box = new TextBox
        {
            FontSize = size, FontWeight = weight, Foreground = White, CaretBrush = Yellow, SelectionBrush = Yellow, SelectionOpacity = 0.35, Background = Brushes.Transparent,
            BorderThickness = new(0), Padding = new(0), TextWrapping = TextWrapping.Wrap, MaxLength = limit, IsHitTestVisible = false, Focusable = false,
            ContextMenu = null, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        };
        Align(box);
        AutomationProperties.SetName(box, name);
        return box;
    }

    /// <summary>Tinggi baris yang sama, supaya semua tulisannya duduk di garis.</summary>
    private static void Align(DependencyObject words)
    {
        words.SetValue(TextBlock.LineHeightProperty, LineSize);
        words.SetValue(TextBlock.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
    }

    public override void Update(DateTime now) { }

    public override void Leave()
    {
        _typing = false;
        if (_save.IsEnabled) SaveNow();
    }

    /// <summary>Menulis mulai dari tempat yang diklik.</summary>
    public override void Open()
    {
        if (_typing) return;
        var box = Settings.Note.IsEmpty || (_titleRow.IsVisible && Mouse.GetPosition(_titleRow).Y < _titleRow.ActualHeight) ? _title : _text;
        Write(box, IndexAt(box, Mouse.GetPosition(box)));
    }

    private void OnPen()
    {
        if (_typing) Stop(goBack: true);
        else if (Settings.Note.IsEmpty) Write(_title, 0);
        else Write(_text, _text.Text.Length);
    }

    private static int IndexAt(TextBox box, Point point)
    {
        int index = box.GetCharacterIndexFromPoint(point, snapToText: true);
        if (index < 0 || index >= box.Text.Length) return box.Text.Length;
        double middle = (box.GetRectFromCharacterIndex(index).X + box.GetRectFromCharacterIndex(index, trailingEdge: true).X) / 2;
        return point.X > middle && box.Text[index] is not ('\r' or '\n') ? index + 1 : index;
    }

    // ---- Mulai dan selesai menulis ----

    private void Write(TextBox box, int caret)
    {
        nint window = ((HwndSource)PresentationSource.FromVisual(this)).Handle;
        _typing = true;
        Arrange();
        _before = Native.GetForegroundWindow();
        Native.SetForegroundWindow(window);
        Dispatcher.BeginInvoke(() =>
        {
            if (!_typing) return;
            if (box.Focus()) box.CaretIndex = caret;
            if (!box.IsKeyboardFocused) Stop(goBack: false); // Windows menolak memberi fokus
        }, DispatcherPriority.Input);
    }

    /// <param name="goBack">Mengembalikan fokus ke aplikasi yang dipakai sebelumnya, supaya bisa langsung mengetik lagi di sana.</param>
    private void Stop(bool goBack)
    {
        if (!_typing) return;
        _typing = false;
        if (_save.IsEnabled) SaveNow();
        if (IsKeyboardFocusWithin) Keyboard.ClearFocus();
        _title.Select(0, 0);
        _title.ScrollToHome();
        _text.Select(_text.SelectionStart, 0);
        Arrange();
        if (goBack && _before != 0) Native.SetForegroundWindow(_before);
    }

    private void OnEdited()
    {
        if (_typing)
        {
            Settings.Note = new(_title.Text, _text.Text);
            _save.Stop();
            _save.Start();
        }
        Arrange();
    }

    private void SaveNow()
    {
        _save.Stop();
        Sources.Dock.Save();
    }

    private void Arrange()
    {
        bool empty = _title.Text.Length == 0 && _text.Text.Length == 0;
        foreach (var box in (TextBox[])[_title, _text]) box.IsHitTestVisible = box.Focusable = _typing;
        _titleRow.Visibility = _typing || empty || _title.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _titleHint.Text = _typing ? "Judul" : "Klik untuk menulis";
        _titleHint.Visibility = _title.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        _textHint.Visibility = _typing && _text.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        _icon.Data = _typing ? NotchIcons.Check : NotchIcons.Pencil;
        Fade();
    }

    // ---- Judul dan isi terasa seperti satu tulisan ----

    private void OnKey(object sender, KeyEventArgs e)
    {
        bool plain = Keyboard.Modifiers == ModifierKeys.None;
        e.Handled = true;
        if (e.Key == Key.Escape) Stop(goBack: true);
        else if (e.Key == Key.Enter && _title.IsKeyboardFocused) BreakTitle();
        else if (e.Key == Key.Down && plain && _title.IsKeyboardFocused && LineOf(_title) == _title.LineCount - 1) GoTo(_text, 0);
        else if (e.Key == Key.Up && plain && _text.IsKeyboardFocused && LineOf(_text) == 0) GoTo(_title, _title.Text.Length);
        else if (e.Key == Key.Back && plain && _text.IsKeyboardFocused && _text is { CaretIndex: 0, SelectionLength: 0 }) JoinTitle();
        else e.Handled = false;
    }

    private static int LineOf(TextBox box) => box.GetLineIndexFromCharacterIndex(box.CaretIndex);

    private static void GoTo(TextBox box, int caret)
    {
        box.Focus();
        box.CaretIndex = caret;
    }

    /// <summary>Enter di tengah judul: sisanya turun ke isi.</summary>
    private void BreakTitle()
    {
        string moved = _title.Text[(_title.SelectionStart + _title.SelectionLength)..];
        _title.Select(_title.SelectionStart, _title.Text.Length - _title.SelectionStart);
        _title.SelectedText = "";
        InsertAbove(moved);
        GoTo(_text, 0);
    }

    /// <summary>Hapus mundur di awal isi: baris pertamanya naik ke judul.</summary>
    private void JoinTitle()
    {
        var (first, others) = Note.Split(_text.Text);
        int caret = _title.Text.Length;
        if (caret + first.Length <= Note.TitleLimit)
        {
            _text.Select(0, _text.Text.Length - others.Length);
            _text.SelectedText = "";
            _title.AppendText(first);
        }
        GoTo(_title, caret);
    }

    /// <summary>Beberapa baris yang ditempel ke judul: yang pertama jadi judul, sisanya jadi isi.</summary>
    private void OnPasteTitle(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string pasted) return;
        var (first, others) = Note.Split(pasted);
        if (others.Length == 0 && first == pasted) return;
        e.CancelCommand();
        string fits = Note.Cut(first, Note.TitleLimit - _title.Text.Length + _title.SelectionLength);
        _title.SelectedText = fits;
        _title.Select(_title.SelectionStart + _title.SelectionLength, 0);
        InsertAbove(first[fits.Length..] + (fits.Length < first.Length && others.Length > 0 ? "\r\n" : "") + others);
        if (others.Length > 0) GoTo(_text, 0);
    }

    private void InsertAbove(string lines)
    {
        if (lines.Length == 0) return;
        if (_text.Text.Length > 0) lines += "\r\n";
        _text.Select(0, 0);
        _text.SelectedText = Note.Cut(lines, Note.TextLimit - _text.Text.Length);
    }

    private void OnScrolled(object sender, ScrollChangedEventArgs e)
    {
        _lines.Offset = e.VerticalOffset;
        Fade();
    }

    /// <summary>Baris terakhir memudar selama masih ada tulisan di bawahnya, kecuali sedang ditulis.</summary>
    private void Fade()
    {
        double height = _text.ViewportHeight;
        if (_typing || height <= LineSize || _text.VerticalOffset + height >= _text.ExtentHeight - 1)
        {
            _textRow.OpacityMask = null;
            return;
        }
        _fade.GradientStops = [new(Colors.Black, 1 - LineSize * 1.3 / height), new(Color.FromArgb(0x30, 0, 0, 0), 1)];
        _textRow.OpacityMask = _fade;
    }

    /// <summary>Garis tipis seperti di buku tulis, ikut bergeser bersama tulisannya.</summary>
    private sealed class Ruled : FrameworkElement
    {
        private static readonly Pen Ink = Thin();
        private double _offset;

        public double Spacing { get; init; }

        public double Offset
        {
            set
            {
                if (_offset == value) return;
                _offset = value;
                InvalidateVisual();
            }
        }

        private static Pen Thin()
        {
            var pen = new Pen(Hex("#1FFFFFFF"), 1);
            pen.Freeze();
            return pen;
        }

        protected override void OnRender(DrawingContext draw)
        {
            for (double y = Spacing - _offset % Spacing; y <= ActualHeight + 0.5; y += Spacing) draw.DrawLine(Ink, new(2, y), new(ActualWidth - 2, y));
        }
    }
}
