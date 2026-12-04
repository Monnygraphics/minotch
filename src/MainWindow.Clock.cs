using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MonnyNotch;

/// <summary>
/// The Clock tab: the time, a countdown timer, an alarm and a calculator. The countdown also shows on
/// the activity pill at the top, like the focus timer. The alarm rings through the reminder alert.
/// </summary>
public partial class MainWindow
{
    bool cdRunning;
    TimeSpan cdLeft = TimeSpan.FromMinutes(5), cdTotal = TimeSpan.FromMinutes(5);
    TextBlock? clockBig, clockSec, clockDate, cdText, alarmNote, calcResult;
    Button? cdStart;
    TextBox? alarmBox, calcBox;

    /// <summary>Whichever timer is running, for the pill at the top: the countdown first, then focus.</summary>
    (TimeSpan left, TimeSpan total, bool rest)? RunningTimer =>
        cdRunning ? (cdLeft, cdTotal, false)
        : focusRunning ? (focusLeft, TimeSpan.FromMinutes(focusBreak ? settings.BreakMinutes : settings.FocusMinutes), focusBreak)
        : null;

    bool TypingInIsland => Keyboard.FocusedElement is TextBox t && t.IsKeyboardFocused;

    void DrawClock()
    {
        if (clockBig == null) BuildClock();
        UpdateClock();
    }

    void BuildClock()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new DockPanel { Margin = new Thickness(4, 0, 4, 10) };
        clockDate = Muted("", 11.5);
        clockDate.VerticalAlignment = VerticalAlignment.Bottom;
        clockDate.Margin = new Thickness(0, 0, 0, 7);
        DockPanel.SetDock(clockDate, Dock.Right);
        head.Children.Add(clockDate);
        var time = new StackPanel { Orientation = Orientation.Horizontal };
        clockBig = new TextBlock { FontSize = 34, FontWeight = FontWeights.Bold, FontFamily = (FontFamily)FindResource("Mono") };
        clockSec = Muted("", 14);
        clockSec.FontFamily = (FontFamily)FindResource("Mono");
        clockSec.VerticalAlignment = VerticalAlignment.Bottom;
        clockSec.Margin = new Thickness(4, 0, 0, 7);
        time.Children.Add(clockBig);
        time.Children.Add(clockSec);
        head.Children.Add(time);
        root.Children.Add(head);

        var cards = new UniformGrid3();
        Grid.SetRow(cards, 1);
        cards.Children.Add(TimerCard());
        cards.Children.Add(AlarmCard());
        cards.Children.Add(CalcCard());
        root.Children.Add(cards);
        ClockPanel.Children.Add(root);
    }

    Border Card(string title, UIElement body)
    {
        var stack = new StackPanel();
        var t = Muted(title, 10.5);
        t.FontWeight = FontWeights.SemiBold;
        t.Margin = new Thickness(0, 0, 0, 6);
        stack.Children.Add(t);
        stack.Children.Add(body);
        var b = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 8, 10, 10), Margin = new Thickness(3, 0, 3, 0), Child = stack };
        b.SetResourceReference(Border.BackgroundProperty, "Card2");
        return b;
    }

    UIElement TimerCard()
    {
        var s = new StackPanel();
        cdText = new TextBlock { FontSize = 22, FontWeight = FontWeights.Bold, FontFamily = (FontFamily)FindResource("Mono"), HorizontalAlignment = HorizontalAlignment.Center };
        s.Children.Add(cdText);
        var chips = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) };
        foreach (var m in new[] { 1, 5, 10, 25 })
            chips.Children.Add(Chip(m + "m", () => { cdTotal = cdLeft = TimeSpan.FromMinutes(m); cdRunning = true; TimerChanged(); }));
        s.Children.Add(chips);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        cdStart = SmallButton("Start", () => { if (cdLeft <= TimeSpan.Zero) cdLeft = cdTotal; cdRunning = !cdRunning; TimerChanged(); });
        row.Children.Add(cdStart);
        row.Children.Add(SmallButton("Reset", () => { cdRunning = false; cdLeft = cdTotal; TimerChanged(); }));
        s.Children.Add(row);
        return Card("Timer", s);
    }

    UIElement AlarmCard()
    {
        var s = new StackPanel();
        alarmBox = Box(DateTime.Now.AddHours(1).ToString("HH:00"), "Time, for example 07:30");
        alarmBox.FontSize = 18;
        alarmBox.FontFamily = (FontFamily)FindResource("Mono");
        alarmBox.HorizontalContentAlignment = HorizontalAlignment.Center;
        alarmBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { SetAlarm(); e.Handled = true; } };
        s.Children.Add(alarmBox);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(SmallButton("Set", SetAlarm));
        row.Children.Add(SmallButton("Clear", () => { reminders.RemoveAll(r => r.Text.StartsWith("Alarm")); SaveReminders(); UpdateClock(); }));
        s.Children.Add(row);
        alarmNote = Muted("", 10);
        alarmNote.TextWrapping = TextWrapping.Wrap;
        alarmNote.TextAlignment = TextAlignment.Center;
        alarmNote.Margin = new Thickness(0, 6, 0, 0);
        s.Children.Add(alarmNote);
        return Card("Alarm", s);
    }

    UIElement CalcCard()
    {
        var s = new StackPanel();
        calcBox = Box("", "Type a sum, Enter copies");
        calcBox.FontFamily = (FontFamily)FindResource("Mono");
        calcBox.TextChanged += (_, _) => calcResult!.Text = Calc(calcBox.Text) is string v ? "= " + v : "";
        calcBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Calc(calcBox.Text) is string v) { try { Clipboard.SetText(v); } catch { } calcBox.Text = v; calcBox.CaretIndex = v.Length; e.Handled = true; }
            else if (e.Key == Key.Escape) { calcBox.Text = ""; e.Handled = true; }
        };
        s.Children.Add(calcBox);
        calcResult = new TextBlock { FontSize = 18, FontWeight = FontWeights.Bold, FontFamily = (FontFamily)FindResource("Mono"), Margin = new Thickness(0, 8, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        calcResult.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        s.Children.Add(calcResult);
        var keys = Muted("+  −  ×  ÷  ( )  %", 10);
        keys.Margin = new Thickness(0, 6, 0, 0);
        s.Children.Add(keys);
        return Card("Calculator", s);
    }

    /// <summary>Sums with × ÷ − and % too. Null while the text is not a sum yet.</summary>
    internal static string? Calc(string text)
    {
        var q = text.Trim().Replace('×', '*').Replace('x', '*').Replace('X', '*').Replace('÷', '/').Replace('−', '-').Replace(",", "");
        q = System.Text.RegularExpressions.Regex.Replace(q, @"(\d+(?:\.\d+)?)%", "($1/100)");
        if (q.Length == 0) return null;
        if (q.All(c => char.IsDigit(c) || c == '.')) return null;
        return SearchWindow.Sum(q.Length < 3 ? q + "+0" : q);
    }

    void SetAlarm()
    {
        if (alarmBox == null || !TimeSpan.TryParse(alarmBox.Text.Trim().Replace('.', ':'), out var at) || at < TimeSpan.Zero || at >= TimeSpan.FromDays(1))
        {
            if (alarmNote != null) alarmNote.Text = "Use hours:minutes, like 07:30";
            return;
        }
        var when = DateTime.Today + at;
        if (when <= DateTime.Now) when = when.AddDays(1);
        reminders.Add(new Reminder { Text = "Alarm  " + when.ToString("HH:mm"), Due = when, Base = when, Repeat = "once" });
        SaveReminders();
        UpdateClock();
    }

    void UpdateClock()
    {
        if (clockBig == null) return;
        var now = DateTime.Now;
        clockBig.Text = now.ToString("HH:mm");
        clockSec!.Text = now.ToString("ss");
        clockDate!.Text = now.ToString("ddd d MMM");
        cdText!.Text = Fmt(cdLeft);
        cdText.SetResourceReference(TextBlock.ForegroundProperty, cdRunning ? "Accent" : "Ink");
        cdStart!.Content = cdRunning ? "Pause" : "Start";
        var alarms = reminders.Where(r => r.Text.StartsWith("Alarm")).OrderBy(r => r.Due).ToList();
        alarmNote!.Text = alarms.Count == 0 ? "No alarm set" : "Rings " + (alarms[0].Due.Date == DateTime.Today ? "today" : "tomorrow") + " " + alarms[0].Due.ToString("HH:mm") + (alarms.Count > 1 ? $"  +{alarms.Count - 1}" : "");
    }

    /// <summary>Once a second.</summary>
    void ClockTick()
    {
        if (cdRunning)
        {
            cdLeft -= TimeSpan.FromSeconds(1);
            if (cdLeft <= TimeSpan.Zero)
            {
                cdRunning = false;
                cdLeft = TimeSpan.Zero;
                if (!settings.Quiet) SystemSounds.Exclamation.Play();
                Notify("", "Timer done", Fmt(cdTotal) + " is up");
                cdLeft = cdTotal;
                TimerChanged();
            }
        }
        if (mode == Mode.Expanded && currentTab == "clock") UpdateClock();
    }

    void TimerChanged()
    {
        UpdateClock();
        UpdateWidgets();
        if (mode == Mode.Compact) UpdateCompact();
        SaveTimers();
        App.Current.PokeDock();
    }

    // ------------------------------------------------------------------ timers survive a restart

    void SaveTimers()
    {
        if (selfTest || ReadOnly) return;
        settings.FocusRunning = focusRunning;
        settings.FocusBreakNow = focusBreak;
        settings.FocusLeftSeconds = focusLeft.TotalSeconds;
        settings.CountdownRunning = cdRunning;
        settings.CountdownLeftSeconds = cdLeft.TotalSeconds;
        settings.CountdownTotalSeconds = cdTotal.TotalSeconds;
        settings.TimersSavedAt = DateTime.Now;
        settings.Save();
    }

    void RestoreTimers()
    {
        var gone = DateTime.Now - (settings.TimersSavedAt ?? DateTime.Now);
        if (gone < TimeSpan.Zero) gone = TimeSpan.Zero;
        if (settings.FocusLeftSeconds > 0)
        {
            focusBreak = settings.FocusBreakNow;
            focusLeft = TimeSpan.FromSeconds(settings.FocusLeftSeconds);
            if (settings.FocusRunning)
            {
                focusLeft -= gone;
                focusRunning = focusLeft > TimeSpan.Zero;
                if (!focusRunning) { focusBreak = false; focusLeft = TimeSpan.FromMinutes(settings.FocusMinutes); }
            }
        }
        if (settings.CountdownTotalSeconds > 0)
        {
            cdTotal = TimeSpan.FromSeconds(settings.CountdownTotalSeconds);
            cdLeft = TimeSpan.FromSeconds(settings.CountdownLeftSeconds);
            if (settings.CountdownRunning)
            {
                cdLeft -= gone;
                cdRunning = cdLeft > TimeSpan.Zero;
                if (!cdRunning) cdLeft = cdTotal;
            }
        }
    }

    // ------------------------------------------------------------------ small parts

    TextBlock Muted(string text, double size)
    {
        var t = new TextBlock { Text = text, FontSize = size };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return t;
    }

    TextBox Box(string text, string tip)
    {
        var b = new TextBox { Text = text, ToolTip = tip, Padding = new Thickness(6, 4, 6, 4), FontSize = 12, BorderThickness = new Thickness(1) };
        b.SetResourceReference(TextBox.BackgroundProperty, "Card");
        b.SetResourceReference(TextBox.ForegroundProperty, "Ink");
        b.SetResourceReference(TextBox.CaretBrushProperty, "Accent");
        b.SetResourceReference(TextBox.BorderBrushProperty, "Hairline");
        b.PreviewMouseLeftButtonDown += Type_Focus;
        return b;
    }

    Button SmallButton(string text, Action click)
    {
        var b = new Button { Content = text, FontSize = 10.5, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(2, 0, 2, 0) };
        b.SetResourceReference(StyleProperty, "NavButton");
        b.SetResourceReference(Button.BackgroundProperty, "Card");
        b.Click += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    Button Chip(string text, Action click)
    {
        var b = SmallButton(text, click);
        b.Padding = new Thickness(6, 2, 6, 2);
        b.Margin = new Thickness(1.5, 0, 1.5, 0);
        return b;
    }

    /// <summary>Three equal columns.</summary>
    sealed class UniformGrid3 : System.Windows.Controls.Primitives.UniformGrid
    {
        public UniformGrid3() { Columns = 3; Rows = 1; }
    }
}

/// <summary>
/// A tiny hourglass inside a ring that fills as the timer runs. The glass turns over every half minute,
/// so there is always sand falling.
/// </summary>
internal sealed class Hourglass : FrameworkElement
{
    double progress, turn, target;
    Brush ink = Brushes.Gold, track = Brushes.Gray;
    readonly System.Windows.Threading.DispatcherTimer spin = new() { Interval = TimeSpan.FromMilliseconds(40) };

    public bool Still { get; set; }

    public Hourglass(double size)
    {
        Width = Height = size;
        spin.Tick += (_, _) =>
        {
            // Half a turn in about half a second, easing in at the end.
            double left = target - turn;
            if (Math.Abs(left) < 1) { turn = target % 360; target = turn; spin.Stop(); }
            else turn += Math.Sign(left) * Math.Max(4, Math.Abs(left) * 0.3);
            InvalidateVisual();
        };
        Unloaded += (_, _) => spin.Stop();
    }

    public void Set(double done, Brush accent, Brush rest)
    {
        bool flip = Math.Floor(DateTime.Now.TimeOfDay.TotalSeconds / 30) % 2 == 1;
        double want = flip ? 180 : 0;
        bool turning = Math.Abs((target % 360) - want) > 0.5;
        if (Math.Abs(done - progress) < 0.002 && !turning && ink == accent) return;
        progress = Math.Clamp(done, 0, 1);
        ink = accent;
        track = rest;
        if (turning)
        {
            // Always turn the same way round, like a real glass being flipped.
            target = (turn % 360) + 180;
            if (Still || !IsVisible) { turn = target % 360; target = turn; }
            else spin.Start();
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double s = Width, c = s / 2, r = c - 1;
        var trackPen = new Pen(track, 1.4);
        var inkPen = new Pen(ink, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawEllipse(null, trackPen, new Point(c, c), r, r);
        if (progress >= 0.999) dc.DrawEllipse(null, inkPen, new Point(c, c), r, r);
        else if (progress > 0.001)
        {
            double a = progress * 2 * Math.PI;
            var end = new Point(c + r * Math.Sin(a), c - r * Math.Cos(a));
            var fig = new PathFigure { StartPoint = new Point(c, c - r) };
            fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true));
            dc.DrawGeometry(null, inkPen, new PathGeometry(new[] { fig }));
        }
        // The glass: two triangles meeting at the waist, sand in the lower one.
        double w = s * 0.34, h = s * 0.46;
        dc.PushTransform(new RotateTransform(turn, c, c));
        var glass = Geometry.Parse(FormattableString.Invariant($"M{c - w / 2},{c - h / 2} L{c + w / 2},{c - h / 2} L{c},{c} L{c + w / 2},{c + h / 2} L{c - w / 2},{c + h / 2} L{c},{c} Z"));
        dc.DrawGeometry(null, new Pen(track, 1), glass);
        double sand = h / 2 * 0.55;
        var pile = Geometry.Parse(FormattableString.Invariant($"M{c - w / 2 * 0.8},{c + h / 2 - 0.6} L{c + w / 2 * 0.8},{c + h / 2 - 0.6} L{c},{c + h / 2 - sand} Z"));
        dc.DrawGeometry(ink, null, pile);
        dc.Pop();
    }
}
