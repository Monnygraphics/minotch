using System.Media;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MonnyNotch;

public sealed class Reminder
{
    public string Text { get; set; } = "";
    public DateTime Due { get; set; }      // when it next speaks (snoozing moves only this)
    public DateTime Base { get; set; }     // the schedule it repeats from
    public string Repeat { get; set; } = "once"; // once | daily | weekdays | weekly

    public DateTime Next(DateTime after)
    {
        var t = Base;
        do
        {
            t = Repeat == "weekly" ? t.AddDays(7) : t.AddDays(1);
            if (Repeat == "weekdays") while (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) t = t.AddDays(1);
        } while (t <= after);
        return t;
    }
}

/// <summary>Reminders that stay in the island until answered: Snooze or Done.</summary>
public partial class MainWindow
{
    List<Reminder> reminders = new();
    Reminder? ringing;
    int chimes;
    DateTime lastChime;

    static string ReminderFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Settings.FilePath)!, "reminders.json");

    void LoadReminders()
    {
        try { if (File.Exists(ReminderFile)) reminders = JsonSerializer.Deserialize<List<Reminder>>(File.ReadAllText(ReminderFile)) ?? new(); }
        catch { }
    }

    void SaveReminders()
    {
        if (selfTest || ReadOnly) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ReminderFile)!);
            File.WriteAllText(ReminderFile, JsonSerializer.Serialize(reminders));
        }
        catch { }
    }

    /// <summary>Once a second.</summary>
    void CheckReminders()
    {
        if (ringing == null)
        {
            var due = reminders.Where(r => r.Due <= DateTime.Now).OrderBy(r => r.Due).FirstOrDefault();
            if (due == null) return;
            ringing = due;
            chimes = 0;
            lastChime = DateTime.MinValue;
            Remember(((char)0xEA8F).ToString(), due.Text, "Reminder");
        }
        if (mode != Mode.Alert && mode != Mode.Expanded) ShowAlert();
        if (!settings.Quiet && chimes < 8 && (DateTime.Now - lastChime).TotalSeconds >= 12) { chimes++; lastChime = DateTime.Now; SystemSounds.Exclamation.Play(); }
    }

    void ShowAlert()
    {
        if (ringing == null) return;
        mode = Mode.Alert;
        hudTimer.Stop();
        Compact.Visibility = Visibility.Collapsed;
        Hud.Visibility = Visibility.Collapsed;
        Notice.Visibility = Visibility.Collapsed;
        AlertTitle.Text = ringing.Text;
        AlertSub.Text = "Reminder  ·  " + DateTime.Now.ToString("HH:mm");
        Visibility = Visibility.Visible;
        FadeIn(AlertView, 80);
        ApplyShape(320);
    }

    void Answer(bool snooze)
    {
        if (ringing is not Reminder r) return;
        if (snooze) r.Due = DateTime.Now.AddMinutes(10);
        else if (r.Repeat == "once") reminders.Remove(r);
        else r.Due = r.Base = r.Next(DateTime.Now);
        ringing = null;
        SaveReminders();
        AlertView.Visibility = Visibility.Collapsed;
        if (mode == Mode.Alert)
        {
            mode = Mode.Compact;
            FadeIn(Compact, 60);
            if (!settings.IslandEnabled) Visibility = Visibility.Hidden;
            UpdateCompact();
        }
        DrawReminders();
    }

    void Snooze_Click(object s, RoutedEventArgs e) { e.Handled = true; Answer(true); }
    void Done_Click(object s, RoutedEventArgs e) { e.Handled = true; Answer(false); }

    // ------------------------------------------------------------------ the tab

    static string Picked(Panel group, string fallback) =>
        group.Children.OfType<System.Windows.Controls.RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Tag as string ?? fallback;

    DateTime? ChosenTime()
    {
        var now = DateTime.Now;
        var typed = RemindTime.Text.Trim();
        if (typed.Length > 0)
        {
            if (!TimeSpan.TryParse(typed, out var t) || t < TimeSpan.Zero || t >= TimeSpan.FromDays(1)) return null;
            var at = now.Date + t;
            return at > now ? at : at.AddDays(1);
        }
        return Picked(WhenChips, "30") switch
        {
            "evening" => now.Hour < 18 ? now.Date.AddHours(18) : now.Date.AddDays(1).AddHours(18),
            "morning" => now.Date.AddDays(1).AddHours(9),
            var m => now.AddMinutes(int.Parse(m)),
        };
    }

    void SetReminder_Click(object s, RoutedEventArgs e)
    {
        var text = RemindText.Text.Trim();
        if (text.Length == 0) { RemindNote.Text = "Type what to remind you about"; return; }
        if (ChosenTime() is not DateTime at) { RemindNote.Text = "Time looks like 14:30"; return; }
        var repeat = Picked(RepeatChips, "once");
        if (repeat == "weekdays") while (at.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) at = at.AddDays(1);
        reminders.Add(new Reminder { Text = text, Due = at, Base = at, Repeat = repeat });
        SaveReminders();
        RemindText.Text = "";
        RemindTime.Text = "";
        RemindNote.Text = "Set for " + (at.Date == DateTime.Today ? "today" : at.ToString("ddd d MMM")) + " at " + at.ToString("HH:mm");
        DrawReminders();
    }

    void Remind_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) SetReminder_Click(s, new RoutedEventArgs()); }

    /// <summary>The island never takes focus, so typing has to ask for it.</summary>
    void Type_Focus(object s, MouseButtonEventArgs e)
    {
        if (s is not System.Windows.Controls.TextBox box) return;
        Native.SetForegroundWindow(hwnd);
        Activate();
        box.Focus();
        Keyboard.Focus(box);
    }

    void DrawReminders()
    {
        RemindList.Children.Clear();
        foreach (var r in reminders.OrderBy(r => r.Due).Take(20))
        {
            var remove = new System.Windows.Controls.Button { Style = (Style)FindResource("TextButton"), Content = "Remove" };
            remove.Click += (_, _) => { reminders.Remove(r); SaveReminders(); DrawReminders(); };
            var when = new TextBlock { FontSize = 10.5, Margin = new Thickness(8, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
                Text = (r.Due.Date == DateTime.Today ? r.Due.ToString("HH:mm") : r.Due.ToString("ddd HH:mm")) + (r.Repeat == "once" ? "" : "  ↻") };
            when.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var line = new DockPanel();
            DockPanel.SetDock(remove, Dock.Right);
            DockPanel.SetDock(when, Dock.Right);
            line.Children.Add(remove);
            line.Children.Add(when);
            line.Children.Add(new TextBlock { Text = r.Text, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var row = new Border { Style = (Style)FindResource("Row"), Child = line };
            RemindList.Children.Add(row);
        }
    }
}
