using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ConcertoDock.Core;
using ConcertoDock.Services;
using Path = System.Windows.Shapes.Path;

namespace ConcertoDock.Views;

internal sealed class ClockFace : WidgetFace
{
    private readonly RotateTransform _hour = Hub(), _minute = Hub(), _second = Hub();

    public ClockFace(WidgetSources sources) : base(sources, Blend("#2A8A6C", "#16453A"))
    {
        Put(new Dial(), 0, 0, 176, 176);
        Put(Hand("M88,88 H122", White, 7, _hour), 0, 0);
        Put(Hand("M88,88 H143", White, 5, _minute), 0, 0);
        Put(Hand("M76,88 H150", Orange, 1.8, _second), 0, 0);
        Put(new Ellipse { Fill = Hex("#1D5A4A"), Stroke = Orange, StrokeThickness = 3 }, 83, 83, 10, 10);
    }

    /// <summary>Semua jarum digambar menunjuk angka 3, lalu diputar.</summary>
    private static RotateTransform Hub() => new(0, 88, 88);

    private static Path Hand(string data, Brush ink, double thickness, Transform turn)
    {
        var hand = Line(data, ink, thickness);
        hand.RenderTransform = turn;
        return hand;
    }

    public override void Update(DateTime now)
    {
        _hour.Angle = (now.Hour % 12 + now.Minute / 60.0) * 30 - 90;
        _minute.Angle = (now.Minute + now.Second / 60.0) * 6 - 90;
        _second.Angle = now.Second * 6 - 90;
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Kalender);

    private sealed class Dial : FrameworkElement
    {
        protected override void OnRender(DrawingContext draw)
        {
            var center = new Point(88, 88);
            var strong = new Pen(new SolidColorBrush(Color.FromArgb(0xD8, 255, 255, 255)), 1.5);
            var soft = new Pen(new SolidColorBrush(Color.FromArgb(0x66, 255, 255, 255)), 1.2);
            var face = new Typeface((FontFamily)FindResource("UiFont"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int i = 1; i <= 60; i++)
            {
                var way = new Vector(Math.Sin(i * Math.PI / 30), -Math.Cos(i * Math.PI / 30));
                draw.DrawLine(i % 5 == 0 ? strong : soft, center + way * (i % 5 == 0 ? 72.5 : 74.5), center + way * 77);
                if (i % 5 != 0) continue;
                var number = new FormattedText((i / 5).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 15.5, White, dpi);
                var at = center + way * 61;
                draw.DrawText(number, new(at.X - number.Width / 2, at.Y - number.Height / 2));
            }
        }
    }
}

internal sealed class DateFace : WidgetFace
{
    private readonly TextBlock _names, _day;

    public DateFace(WidgetSources sources) : base(sources, Dark)
    {
        _names = Put(Words(20.5, White, FontWeights.Bold, TextAlignment.Center), 0, 19, 176);
        _day = Put(Words(86, White, FontWeights.Bold, TextAlignment.Center), 0, 50, 176);
    }

    public override void Update(DateTime now)
    {
        if (!IsNew(now.ToString("yyyyMMdd", CultureInfo.InvariantCulture))) return;
        _names.Inlines.Clear();
        _names.Inlines.Add(new System.Windows.Documents.Run(now.ToString("ddd ", Indonesia)) { Foreground = Red });
        _names.Inlines.Add(now.ToString("MMM", Indonesia));
        _day.Text = now.Day.ToString(Indonesia);
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Kalender);
}

internal sealed class CalendarFace : WidgetFace
{
    private readonly bool _wide;
    private readonly TextBlock _month;
    private readonly UniformGrid _grid = new() { Columns = 7 };
    private readonly TextBlock _weekday = Words(12.5, Red, FontWeights.Bold), _day = Words(37, Ink);
    private readonly StackPanel _agenda = new();

    public CalendarFace(WidgetSources sources, bool wide) : base(sources, Light)
    {
        _wide = wide;
        double left = wide ? 172 : 13, width = wide ? 184 : 150;
        _month = Put(Words(14, Red, FontWeights.SemiBold), left + 4, 15, width - 8);
        Put(_grid, left, 35, width, 128);
        if (!wide) return;
        Put(_weekday, 20, 17, 130);
        Put(_day, 19, 28, 130);
        Put(_agenda, 20, 84, 138);
    }

    public override void Update(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var next = _wide ? Sources.Notch.Prayers?.Next(DateTimeOffset.Now) : null;
        var open = _wide ? Settings.Tasks.Where(t => !t.Done).Select(t => t.Text).Take(next is null ? 2 : 1).ToList() : [];
        if (!IsNew($"{today:O} {next} {string.Join('\n', open)}")) return;

        _month.Text = now.ToString("MMMM", Indonesia);
        _weekday.Text = now.ToString("dddd", Indonesia).ToUpper(Indonesia);
        _day.Text = now.Day.ToString(Indonesia);
        _grid.Children.Clear();
        double size = _wide ? 11.5 : 10.5, dot = _wide ? 19 : 17;
        foreach (string name in (string[])["Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min"])
            _grid.Children.Add(Centered(Words(_wide ? 9.5 : 8.5, Gray, FontWeights.Medium, text: _wide ? name : name[..1])));
        foreach (var (date, inMonth) in MonthGrid.Build(today.Year, today.Month))
        {
            bool current = date == today;
            var number = Centered(Words(size, current ? White : date.DayOfWeek == DayOfWeek.Sunday ? Gray : Ink, current ? FontWeights.Bold : FontWeights.Medium, text: date.Day.ToString(Indonesia)));
            _grid.Children.Add(!inMonth ? new Border() : current ? new Border { Width = dot, Height = dot, CornerRadius = new(dot / 2), Background = Red, Child = number } : number);
        }

        _agenda.Children.Clear();
        if (next is { } prayer) Add(Emerald, prayer.Prayer.ToString(), NotchWindow.Hour(prayer.Time));
        foreach (string task in open) Add(Hex("#1584FF"), task, "Tugas");
        if (_agenda.Children.Count == 0) _agenda.Children.Add(Words(12.5, Gray, text: "Tidak ada tugas tersisa"));

        static TextBlock Centered(TextBlock words)
        {
            words.HorizontalAlignment = HorizontalAlignment.Center;
            words.VerticalAlignment = VerticalAlignment.Center;
            return words;
        }

        void Add(Brush color, string title, string note) => _agenda.Children.Add(new DockPanel
        {
            Margin = new(0, 0, 0, 9),
            Children =
            {
                new Border { Width = 3.2, CornerRadius = new(1.6), Background = color, Margin = new(0, 1, 8, 1) },
                new StackPanel { Children = { Words(13.5, Ink, FontWeights.Medium, text: title), Words(11.5, Gray, text: note) } },
            },
        });
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Kalender);
}

internal sealed class WeatherFace : WidgetFace
{
    private readonly bool _wide;
    private readonly TextBlock _title, _note, _now;
    private readonly Image _art = new();
    private readonly UniformGrid _days = new() { Rows = 1 };
    private readonly Path _hill = new();
    private readonly Border _sky = new();

    public WeatherFace(WidgetSources sources, bool wide) : base(sources, Blend("#D9DCF0", "#E2E4F3"))
    {
        _wide = wide;
        Put(_sky, 0, 0, WidgetWindow.LengthOf(wide ? 2 : 1), 176);
        if (wide)
        {
            Put(_art, 262, 40, 86, 86);
            _hill.Data = Geometry.Parse("M0,129 Q185,98 370,125 V176 H0 Z");
            Put(_hill, 0, 0);
            _title = Put(Words(19, Ink, FontWeights.SemiBold), 17, 15, 250);
            _note = Put(Words(12.5, Gray, FontWeights.Medium), 17, 40, 236);
            _now = Put(Words(21, Ink, FontWeights.Bold, TextAlignment.Right), 273, 14, 80);
            Put(_days, 14, 124, 342);
        }
        else
        {
            _now = Put(Words(40, Ink, FontWeights.SemiBold), 17, 10, 92);
            Put(_art, 95, 14, 66, 66);
            _title = Put(Words(16, Ink, FontWeights.SemiBold), 17, 114, 144);
            _note = Put(Words(12.5, Gray, FontWeights.Medium), 17, 137, 144);
        }
    }

    public override void Update(DateTime now)
    {
        var weather = Sources.Notch.Weather;
        var report = weather.Report;
        var today = DateOnly.FromDateTime(now);
        string? city = Settings.City?.Name;
        if (!IsNew($"{today:O} {report?.ReadAt:O} {city} {Settings.Weather} {weather.Problem}")) return;

        bool night = report is { IsDay: false };
        _sky.Background = night ? Blend("#3A3F73", "#5B5C9A") : null;
        _hill.Fill = Hex(night ? "#2B2D56" : "#F8F9FD");
        var (ink, soft) = night ? (White, Hex("#B9BBDD")) : (Ink, Gray);
        _title.Foreground = _now.Foreground = ink;
        _note.Foreground = soft;
        _art.Source = WeatherArt.Of(report?.Sky ?? Sky.CerahBerawan, !night);
        _art.Opacity = report is null ? 0.45 : 1;
        _now.Text = report is null ? (_wide ? "" : "–") : $"{report.Now}°";
        _title.Text = report?.Text ?? "Cuaca";
        _note.Text = city is null ? "Klik untuk pilih kota" : !Settings.Weather ? "Dimatikan" : report is null ? (weather.Problem is null ? "Mengambil data…" : "Belum bisa diambil")
            : _wide ? $"{city} · terasa {report.FeelsLike}°" : city;

        _days.Children.Clear();
        foreach (var day in report?.From(today).Take(4) ?? [])
        {
            _days.Children.Add(new StackPanel
            {
                Children =
                {
                    Words(11, soft, FontWeights.Medium, TextAlignment.Center, day.Date == today ? "Hari ini" : Upper(day.Date.ToString("ddd", Indonesia))),
                    Words(14, ink, FontWeights.Bold, TextAlignment.Center, $"{day.High}°"),
                    Words(10, Hex(night ? "#7FC4FF" : "#2F7FE0"), FontWeights.Medium, TextAlignment.Center, $"hujan {day.Rain}%"),
                },
            });
        }
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Cuaca);
}

internal sealed class PrayerFace : WidgetFace
{
    private readonly bool _wide;
    private readonly TextBlock _name, _time, _left;
    private readonly StackPanel _list = new();

    public PrayerFace(WidgetSources sources, bool wide) : base(sources, Blend("#E3EAF0", "#CFE2DF"))
    {
        _wide = wide;
        Put(new Border { CornerRadius = new(15), Background = Hex("#B1E2D0"), Child = Shape(NotchIcons.Moon, Emerald, 16, 16) }, 17, 15, 30, 30);
        Put(Words(13.5, Gray, FontWeights.Medium, text: "Waktu salat"), 55, 21, 105);
        _name = Put(Words(24, Ink, FontWeights.Bold), 18, 57, 146);
        _time = Words(38, Emerald, FontWeights.Bold);
        Put(Fit(_time), 18, 84, 140, 48);
        _left = Put(Words(12.5, Gray, FontWeights.Medium), 18, 138, 146);
        if (!wide) return;
        Put(new Border { Background = Hex("#B7C9CB") }, 163, 28, 1, 120);
        Put(_list, 172, 24, 182);
    }

    public override void Update(DateTime now)
    {
        var at = DateTimeOffset.Now;
        if (Sources.Notch.Prayers is not { } schedule)
        {
            _name.Text = "Pilih kota";
            _time.Text = "";
            _left.Text = _wide ? "" : "Klik di sini";
            if (!IsNew("")) return;
            _list.Children.Clear();
            _list.Children.Add(new TextBlock { Text = "Klik di sini, lalu pilih kotamu. Jadwalnya dihitung di laptop tanpa internet.", FontSize = 13.5, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = new(11, 30, 8, 0) });
            return;
        }
        var focus = schedule.Focus(at);
        bool isTime = schedule.IsTime(at);
        _name.Text = focus.Prayer.ToString();
        _time.Text = NotchWindow.Hour(focus.Time);
        _left.Text = isTime ? "Waktunya salat" : PrayerSchedule.Left(focus.Time - at);
        if (!IsNew($"{schedule.City} {focus}")) return;

        // Setelah Isya, yang ditampilkan jadwal besok, sama seperti di notch.
        var day = schedule.Day(DateOnly.FromDateTime(focus.Time.DateTime));
        _list.Children.Clear();
        foreach (var prayer in PrayerSchedule.Daily)
        {
            bool current = prayer == focus.Prayer;
            var (ink, weight) = current ? (Ink, FontWeights.Bold) : (Gray, FontWeights.Medium);
            var time = Words(13.5, ink, weight, text: NotchWindow.Hour(day[(int)prayer]));
            DockPanel.SetDock(time, Dock.Right);
            _list.Children.Add(new Border
            {
                Height = 24, Margin = new(0, 0, 0, 2), Padding = new(11, 3, 11, 0), CornerRadius = new(12), Background = current ? Hex("#A5E0CA") : null,
                Child = new DockPanel { Children = { time, Words(13.5, ink, weight, text: prayer.ToString()) } },
            });
        }
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Salat);
}

internal sealed class MusicFace : WidgetFace
{
    private const string PlayShape = "M2,1.2 A1.2,1.2 0 0 1 3.8,0.2 L18,8.9 A1.3,1.3 0 0 1 18,11.1 L3.8,19.8 A1.2,1.2 0 0 1 2,18.8 Z";
    private const string PauseShape = "M3.5,0 H5.5 A1.5,1.5 0 0 1 7,1.5 V18.5 A1.5,1.5 0 0 1 5.5,20 H3.5 A1.5,1.5 0 0 1 2,18.5 V1.5 A1.5,1.5 0 0 1 3.5,0 Z M13.5,0 H15.5 A1.5,1.5 0 0 1 17,1.5 V18.5 A1.5,1.5 0 0 1 15.5,20 H13.5 A1.5,1.5 0 0 1 12,18.5 V1.5 A1.5,1.5 0 0 1 13.5,0 Z";
    private const string NextShape = "M0,0.6 V13.4 L11.4,7.6 A0.7,0.7 0 0 0 11.4,6.4 Z M12,0.6 V13.4 L23.4,7.6 A0.7,0.7 0 0 0 23.4,6.4 Z";
    private const string PreviousShape = "M12,0.6 V13.4 L0.6,7.6 A0.7,0.7 0 0 1 0.6,6.4 Z M24,0.6 V13.4 L12.6,7.6 A0.7,0.7 0 0 1 12.6,6.4 Z";

    private readonly TextBlock _title, _artist, _at = Words(11.5, Gray, FontWeights.Medium), _length = Words(11.5, Gray, FontWeights.Medium, TextAlignment.Right);
    private readonly Border _art;
    private readonly Path _note, _playIcon = Shape(Geometry.Parse(PlayShape), Ink, 15, 15);
    private readonly Button _play;
    private readonly Button[] _buttons;
    private readonly LevelMeter _progress = new() { Lit = Hex("#2A2B36"), Track = Hex("#C3C5D2"), Height = 4 };

    public MusicFace(WidgetSources sources, bool wide) : base(sources, Light)
    {
        _play = Press("Putar", _playIcon, 18, Brushes.Transparent, sources.Media.PlayPause);
        _note = Shape(NotchIcons.Music, Hex("#9A9CAB"), 24, 24);
        _buttons = [_play];
        if (wide)
        {
            Put(new Ellipse { Fill = Hex("#F8F8FC"), Stroke = Hex("#D9DAE6"), StrokeThickness = 1 }, 16, 17, 142, 142);
            for (int size = 74; size < 142; size += 17) Put(new Ellipse { Stroke = Hex("#E4E5EE"), StrokeThickness = 1 }, 87 - size / 2.0, 88 - size / 2.0, size, size);
            _art = Put(new Border { CornerRadius = new(29), Child = _note }, 58, 59, 58, 58);
            _title = Put(Words(18.5, Ink, FontWeights.SemiBold), 172, 26, 180);
            _artist = Put(Words(13.5, Gray, FontWeights.Medium), 172, 50, 180);
            Put(_progress, 172, 84, 178);
            Put(_at, 172, 93, 80);
            Put(_length, 270, 93, 80);
            var previous = Press("Sebelumnya", Shape(Geometry.Parse(PreviousShape), Ink, 20, 12), 18, Brushes.Transparent, sources.Media.Previous);
            var next = Press("Berikutnya", Shape(Geometry.Parse(NextShape), Ink, 20, 12), 18, Brushes.Transparent, sources.Media.Next);
            Put(previous, 195, 117, 36, 36);
            Put(_play, 243, 117, 36, 36);
            Put(next, 291, 117, 36, 36);
            _buttons = [_play, previous, next];
        }
        else
        {
            _art = Put(new Border { CornerRadius = new(15), Child = _note }, 17, 17, 74, 74);
            _play.Background = Hex("#FFFFFF");
            Put(_play, 123, 17, 36, 36);
            _title = Put(Words(15.5, Ink, FontWeights.SemiBold), 17, 101, 142);
            _artist = Put(Words(12.5, Gray, FontWeights.Medium), 17, 122, 142);
            Put(_progress, 17, 148, 142);
        }
    }

    public override void Update(DateTime now)
    {
        var track = Sources.Media.Current;
        if (track is not null && track.Length > TimeSpan.Zero)
        {
            var at = track.PositionAt(now);
            _progress.Value = at / track.Length;
            _at.Text = Clock(at);
            _length.Text = Clock(track.Length);
        }
        else
        {
            _progress.Value = 0;
            _at.Text = _length.Text = "";
        }
        if (!IsNew($"{track?.Title}\n{track?.Artist}\n{track?.Playing} {track?.Art?.GetHashCode()}")) return;
        _title.Text = track?.Title ?? "Tidak ada musik";
        _artist.Text = track?.Artist ?? "Putar lagu dulu";
        _art.Background = track?.Art is { } art ? new ImageBrush(art) { Stretch = Stretch.UniformToFill } : Hex("#E4E5EE");
        _note.Visibility = track?.Art is null ? Visibility.Visible : Visibility.Collapsed;
        _playIcon.Data = Geometry.Parse(track?.Playing == true ? PauseShape : PlayShape);
        System.Windows.Automation.AutomationProperties.SetName(_play, track?.Playing == true ? "Jeda" : "Putar");
        foreach (var button in _buttons) button.IsEnabled = track is not null;

        static string Clock(TimeSpan time) => time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Musik);
}

internal sealed class TaskFace : WidgetFace
{
    private const int Shown = 3;

    private readonly bool _wide;
    private readonly TextBlock _open, _all;
    private readonly LevelMeter _progress = new() { Lit = Orange, Track = Hex("#4E5059"), Height = 4.5 };
    private readonly StackPanel _list = new();

    public TaskFace(WidgetSources sources, bool wide) : base(sources, Dark)
    {
        _wide = wide;
        Put(new Border { CornerRadius = new(12), Background = Orange, Child = Mark(Hex("#2C2D36"), 1.8) }, 16, 15, 24, 24);
        Put(Words(15.5, Orange, FontWeights.SemiBold, text: "Tugas"), 48, 17, 100);
        _open = Put(Words(46, White, FontWeights.Bold), 18, 56, 130);
        _all = Put(Words(13, Pale, FontWeights.Medium), 18, 112, 145);
        Put(_progress, 18, 139, wide ? 111 : 140);
        if (!wide) return;
        Put(new Border { Background = Hex("#55575F") }, 154, 26, 1, 124);
        Put(_list, 170, 15, 184);
    }

    private static Path Mark(Brush ink, double thickness)
    {
        var mark = Line("M0,4 L3.5,7.5 L10,0", ink, thickness);
        (mark.HorizontalAlignment, mark.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        return mark;
    }

    public override void Update(DateTime now)
    {
        var shown = Settings.Tasks.OrderBy(t => t.Done).Take(Shown).ToList();
        int all = Settings.Tasks.Count, open = Settings.Tasks.Count(t => !t.Done);
        if (!IsNew($"{all} {open} {string.Join('\n', shown)}")) return;
        _open.Text = open.ToString(Indonesia);
        _all.Text = all == 0 ? "belum ada tugas" : open == 0 ? "semua beres" : $"dari {all} tugas";
        _progress.Value = all == 0 ? 0 : (double)(all - open) / all;
        if (!_wide) return;

        _list.Children.Clear();
        foreach (var task in shown)
        {
            if (_list.Children.Count > 0) _list.Children.Add(new Border { Height = 1, Background = Hex("#474952"), Margin = new(25, 0, 0, 0) });
            var box = new Grid { Width = 16, Height = 16, Margin = new(0, 0, 9, 0), Children = { new Ellipse { Stroke = Orange, StrokeThickness = 1.8, Fill = task.Done ? Orange : null } } };
            if (task.Done) box.Children.Add(Mark(Hex("#2C2D36"), 1.6));
            var words = Words(14, White, FontWeights.Medium, text: task.Text);
            words.VerticalAlignment = VerticalAlignment.Center;
            if (task.Done) words.TextDecorations = TextDecorations.Strikethrough;
            var row = Press((task.Done ? "Belum selesai: " : "Selesai: ") + task.Text, new DockPanel { Width = 184, Children = { box, words } }, 8, Brushes.Transparent, () => Sources.Notch.ToggleTask(task.Id));
            (row.Height, row.HorizontalContentAlignment, row.Opacity) = (47, HorizontalAlignment.Left, task.Done ? 0.5 : 1);
            _list.Children.Add(row);
        }
        if (shown.Count == 0) _list.Children.Add(new TextBlock { Text = "Klik untuk menambah tugas di notch.", FontSize = 13.5, Foreground = Pale, TextWrapping = TextWrapping.Wrap, Margin = new(0, 50, 0, 0) });
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Tugas);
}

internal sealed class FocusFace : WidgetFace
{
    private readonly Ring _ring = new() { Lit = White, Track = Hex("#4DFFFFFF"), Thickness = 7 };
    private readonly TextBlock _time = Words(21, White, FontWeights.Bold, TextAlignment.Center), _phase, _label = Words(14, White, FontWeights.SemiBold);

    public FocusFace(WidgetSources sources) : base(sources, Blend("#FFB44A", "#EE7420"))
    {
        Put(_ring, 47, 15, 82, 82);
        Put(Fit(_time, HorizontalAlignment.Center), 57, 42, 62, 28);
        _phase = Put(Words(12, White, FontWeights.Medium, TextAlignment.Center), 10, 103, 156);
        Put(Press("Mulai atau jeda fokus", _label, 15, Hex("#4DFFFFFF"), Toggle), 25, 125, 126, 31);
    }

    private void Toggle()
    {
        Sources.Notch.Timer.Toggle(DateTime.Now);
        Update(DateTime.Now);
    }

    public override void Update(DateTime now)
    {
        var timer = Sources.Notch.Timer;
        var left = timer.Remaining(now);
        _time.Text = left.ToString(timer.Total.TotalHours > 1 ? @"h\:mm\:ss" : @"mm\:ss");
        _ring.Value = left / timer.Total;
        _phase.Text = NotchWindow.PhaseNames[(int)timer.Phase];
        _label.Text = timer.Running ? "Jeda" : "Mulai";
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Fokus);
}

internal sealed class WaterFace : WidgetFace
{
    private readonly bool _wide;
    private readonly Ring _ring = new() { Lit = White, Track = Hex("#4DFFFFFF"), Thickness = 7.5 };
    private readonly TextBlock _today, _goal, _add = Words(14, White, FontWeights.SemiBold), _percent = Words(26, White, FontWeights.Bold), _left = Words(12.5, Hex("#DCEBFF"), FontWeights.Medium);
    private readonly UniformGrid _hours = new() { Rows = 1 };
    private readonly Button _button;

    public WaterFace(WidgetSources sources, bool wide) : base(sources, Blend("#78BEFB", "#467EE0"))
    {
        _wide = wide;
        Put(_ring, 49, 18, 78, 78);
        Put(Shape(NotchIcons.Drop, White, 11, 13), 82.5, 39);
        _today = Words(15.5, White, FontWeights.Bold, TextAlignment.Center);
        Put(Fit(_today, HorizontalAlignment.Center), 62, 55, 52, 20);
        _goal = Put(Words(12, Hex("#E3EFFF"), FontWeights.Medium, TextAlignment.Center), 10, 102, 156);
        _button = Put(Press("", _add, 15.5, Hex("#4DFFFFFF"), sources.Notch.Drink), 25, 124, 126, 31);
        if (!wide) return;
        Put(new Border { Background = Hex("#40FFFFFF") }, 170, 28, 1, 120);
        Put(_percent, 188, 17, 160);
        Put(_left, 188, 50, 165);
        Put(_hours, 184, 78, 172, 82);
    }

    public override void Update(DateTime now)
    {
        var plan = Settings.Water;
        int today = plan.Today(now);
        _ring.MoveTo(Ring.ValueProperty, Math.Min(1, (double)today / plan.Goal));
        var (first, hours) = plan.Hours(now);
        if (!IsNew($"{today} {plan.Goal} {plan.Glass} {first} {string.Join(',', hours)}")) return;
        _today.Text = WaterPlan.Liters(today);
        _goal.Text = plan.Reached(now) ? "Target tercapai" : "dari " + WaterPlan.Liters(plan.Goal);
        _add.Text = $"+{plan.Glass} ml";
        System.Windows.Automation.AutomationProperties.SetName(_button, $"Catat minum {plan.Glass} ml");
        if (!_wide) return;
        _percent.Text = $"{plan.Percent(now)}%";
        _left.Text = plan.Reached(now) ? "Target hari ini tercapai" : "Kurang " + WaterPlan.Liters(plan.Goal - today);
        _hours.Children.Clear();
        int most = Math.Max(hours.Max(), plan.Glass * 2);
        for (int i = 0; i < hours.Length; i++)
            _hours.Children.Add(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Children =
                {
                    new Border { Width = 11, Height = Math.Max(5, 60.0 * hours[i] / most), CornerRadius = new(hours[i] == 0 ? 2.5 : 4), Background = hours[i] == 0 ? Hex("#4DFFFFFF") : White },
                    Words(9.5, Hex("#DCEBFF"), FontWeights.Medium, TextAlignment.Center, $"{first + i:00}"),
                },
            });
    }

    public override void Open() => Sources.Dock.OpenPage(NotchWindow.Page.Air);
}

internal sealed class BatteryFace : WidgetFace
{
    private readonly Ring _ring = new() { Track = Hex("#5C5E68"), Thickness = 12 };
    private readonly TextBlock _percent = Words(28, White, FontWeights.Bold);
    private readonly Path _bolt = Shape(Geometry.Parse("M8,0 L0,13 H6 L4.5,24 L14,9.5 H7.5 L9.5,0 Z"), Green, 16, 26);

    public BatteryFace(WidgetSources sources) : base(sources, Dark)
    {
        Put(_ring, 33, 13, 110, 110);
        var screen = Line("M65,49 H111 A3.5,3.5 0 0 1 114.5,52.5 V80 H61.5 V52.5 A3.5,3.5 0 0 1 65,49 Z", White, 2.6);
        screen.Fill = Hex("#14151A");
        Put(screen, 0, 0);
        Put(Line("M57,84.5 H119", White, 5), 0, 0);
        _bolt.Margin = new(3, 0, 0, 0);
        Put(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { _percent, _bolt } }.Center(), 0, 126, 176);
    }

    public override void Update(DateTime now)
    {
        var battery = SystemStatus.Battery();
        _ring.Value = (battery?.Percent ?? 100) / 100.0;
        _ring.Lit = battery is ( <= 20, false) ? Red : Green;
        _percent.Text = battery is { } known ? $"{known.Percent}%" : "Listrik";
        _bolt.Visibility = battery is (_, true) ? Visibility.Visible : Visibility.Collapsed;
    }

    public override void Open() => SystemStatus.Open("ms-settings:batterysaver");
}

internal sealed class SystemFace : WidgetFace
{
    private static readonly Brush Blue = Hex("#3CA7FF"), Pink = Hex("#FF5C8A");
    private readonly Ring _cpu = new() { Lit = Blue, Track = Hex("#2E3CA7FF"), Thickness = 12 }, _ram = new() { Lit = Pink, Track = Hex("#2EFF5C8A"), Thickness = 12 };
    private readonly TextBlock _cpuText = Words(17, White, FontWeights.Bold, TextAlignment.Center), _ramText = Words(17, White, FontWeights.Bold, TextAlignment.Center);

    public SystemFace(WidgetSources sources) : base(sources, Dark)
    {
        Put(_cpu, 34, 13, 108, 108);
        Put(_ram, 49, 28, 78, 78);
        Put(Shape(Geometry.Parse("M5,5 H17 V17 H5 Z M8,8 V14 H14 V8 Z M7.4,1.5 H9 V4 H7.4 Z M13,1.5 H14.6 V4 H13 Z M7.4,18 H9 V20.5 H7.4 Z M13,18 H14.6 V20.5 H13 Z M1.5,7.4 H4 V9 H1.5 Z M1.5,13 H4 V14.6 H1.5 Z M18,7.4 H20.5 V9 H18 Z M18,13 H20.5 V14.6 H18 Z"), Pale, 24, 24), 76, 55);
        Put(_cpuText, 10, 126, 78);
        Put(_ramText, 88, 126, 78);
        Put(Words(11, Blue, FontWeights.SemiBold, TextAlignment.Center, "CPU"), 10, 146, 78);
        Put(Words(11, Pink, FontWeights.SemiBold, TextAlignment.Center, "RAM"), 88, 146, 78);
    }

    public override void Update(DateTime now)
    {
        var (cpu, ram) = SystemStatus.Load();
        (_cpu.Value, _ram.Value) = (cpu / 100.0, ram / 100.0);
        (_cpuText.Text, _ramText.Text) = ($"{cpu}%", $"{ram}%");
    }

    public override void Open() => SystemStatus.OpenTaskManager();
}

file static class Boxes
{
    /// <summary>Isinya di tengah kotak selebar yang diberikan.</summary>
    public static Grid Center(this FrameworkElement part) => new() { Children = { part } };
}
