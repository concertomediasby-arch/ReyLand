using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ConcertoDock.Core;

namespace ConcertoDock.Views;

/// <summary>Air minum: halaman catatan, dan pengingat satu baris yang muncul di notch.</summary>
public partial class NotchWindow
{
    private const double NudgeWidth = 352, NudgeHeight = 46, TallestBar = 32;

    private readonly DrinkReminder _reminder = new();
    private readonly DispatcherTimer _nudgeEnd = new();
    private bool _nudging;

    /// <summary>Catatan minum berubah, dari notch atau dari dock.</summary>
    internal event Action? WaterChanged;

    private void StartWater()
    {
        for (int i = 0; i < WaterPlan.ShownHours; i++)
        {
            WaterBars.Children.Add(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 6, 0),
                Children =
                {
                    new Rectangle(),
                    new TextBlock { FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 3, 0, 0) },
                },
            });
        }
        _nudgeEnd.Tick += (_, _) => { if (!(Shell.IsMouseOver && CursorInside())) EndNudge(); };
    }

    internal void Drink()
    {
        _settings.Water.Add(DateTime.Now);
        _reminder.Restart(DateTime.Now);
        OnWaterChanged();
    }

    private void OnWaterChanged()
    {
        _store.Save(_settings);
        if (_open && _page is Page.Air) UpdateWater();
        WaterChanged?.Invoke();
    }

    private void UpdateWater()
    {
        var now = DateTime.Now;
        var plan = _settings.Water;
        int today = plan.Today(now), percent = plan.Percent(now);
        double share = Math.Min(1, (double)today / plan.Goal);
        WaterRing.MoveTo(Ring.ValueProperty, share);
        WaterLevel.MoveTo(WaterFill.ValueProperty, share);
        WaterToday.Text = WaterPlan.Liters(today);
        WaterGoal.Text = "dari " + WaterPlan.Liters(plan.Goal);
        WaterPercent.Text = $"{percent}%";
        WaterLeft.Text = today >= plan.Goal ? "Target tercapai!" : "Kurang " + WaterPlan.Liters(plan.Goal - today);

        var (first, hours) = plan.Hours(now);
        for (int i = 0; i < hours.Length; i++)
        {
            bool current = first + i == now.Hour;
            var parts = ((StackPanel)WaterBars.Children[i]).Children;
            var bar = (Rectangle)parts[0];
            bar.Height = hours[i] == 0 ? 4 : 7 + (TallestBar - 7) * Math.Min(1, hours[i] / 600.0);
            bar.RadiusX = bar.RadiusY = hours[i] == 0 ? 2 : 3.5;
            bar.Fill = hours[i] == 0 ? Brush("Raised") : Brush(current ? "Sky" : "Water");
            var label = (TextBlock)parts[1];
            label.Text = $"{first + i:00}";
            label.Foreground = current ? Brushes.White : Brush("Soft");
            label.FontWeight = current ? FontWeights.Bold : FontWeights.Normal;
        }

        WaterAddText.Text = $"+{plan.Glass} ml";
        WaterBell.Background = Brush(plan.Remind ? "Water" : "Chip");
        WaterBellIcon.Fill = plan.Remind ? Brushes.White : Brush("Soft");
        WaterBell.ToolTip = plan.Remind ? "Matikan pengingat" : "Ingatkan aku untuk minum";
        System.Windows.Automation.AutomationProperties.SetName(WaterBell, (string)WaterBell.ToolTip);
        WaterUndo.Visibility = today > 0 ? Visibility.Visible : Visibility.Collapsed;
        WaterNext.Text = _reminder.Next(now, plan) is not { } next ? "Pengingat mati"
            : next.Date == now.Date ? "Diingatkan " + next.ToString("HH.mm") : "Besok " + next.ToString("HH.mm");
    }

    private void OnDrink(object sender, RoutedEventArgs e) => Drink();
    private void OnWaterSettings(object sender, RoutedEventArgs e) => RequestSettings(SettingsWindow.WaterPage);

    private void OnWaterUndo(object sender, RoutedEventArgs e)
    {
        if (_settings.Water.Undo(DateTime.Now)) OnWaterChanged();
    }

    private void OnWaterBell(object sender, RoutedEventArgs e)
    {
        _settings.Water.Remind = !_settings.Water.Remind;
        _reminder.Tick(DateTime.Now, _settings.Water, false);
        OnWaterChanged();
    }

    // ---- Pengingat satu baris ----

    private void TickWater(DateTime now)
    {
        if (_reminder.Tick(now, _settings.Water, !_hidden && !_open && !_nudging && !_noticing && !_dragging.IsEnabled)) ShowNudge();
    }

    private void ShowNudge()
    {
        if (_settings.Water.Sound) SystemSounds.Asterisk.Play();
        NudgeText.Text = "Waktunya minum air";
        NudgeButtons.Visibility = Visibility.Visible;
        _hover.Stop();
        _nudging = true;
        Morph();
        EndNudgeAfter(TimeSpan.FromSeconds(12));
    }

    private void EndNudgeAfter(TimeSpan delay)
    {
        _nudgeEnd.Stop();
        _nudgeEnd.Interval = delay;
        _nudgeEnd.Start();
    }

    private void EndNudge()
    {
        _nudgeEnd.Stop();
        if (!_nudging) return;
        _nudging = false;
        if (!_open) Morph();
    }

    private void OnNudgeSnooze(object sender, RoutedEventArgs e)
    {
        _reminder.Snooze(DateTime.Now);
        EndNudge();
    }

    private void OnNudgeDrink(object sender, RoutedEventArgs e)
    {
        Drink();
        var plan = _settings.Water;
        NudgeText.Text = plan.Reached(DateTime.Now) ? "Target hari ini tercapai!" : $"Tercatat, {WaterPlan.Liters(plan.Today(DateTime.Now))} dari {WaterPlan.Liters(plan.Goal)}";
        NudgeButtons.Visibility = Visibility.Collapsed;
        _nudgeEnd.Stop();
        var done = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        done.Tick += (_, _) => { done.Stop(); EndNudge(); };
        done.Start();
    }
}
