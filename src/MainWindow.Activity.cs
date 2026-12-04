using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MonnyNotch;

/// <summary>
/// The activity pill: a tiny pill at the top edge that stays while something is going on. It can hold the
/// Claude light (red pulse when a session needs you, gold while working, a very slow blink while idle) and
/// a running timer (digits, an hourglass in a filling ring, or both). Either alone or side by side.
/// Hovering or clicking the light opens the AI agents tab; the timer opens the tab its controls are on.
/// </summary>
public partial class MainWindow
{
    AiPulse? actPulse;
    Hourglass? actGlass;
    TextBlock? actTime;
    string activityKey = "";

    /// <summary>The Claude light for the top: shown while Claude is minimised, or whenever a session needs you.</summary>
    string? ClaudeTop
    {
        get
        {
            if (agents.Count == 0 || !settings.ClaudeSessionsEnabled || settings.ClaudeFollow is not ("Both" or "Notch")) return null;
            bool needs = agents.Any(a => a.State == "needs");
            if (!claudeAway && !needs) return null;
            return needs ? "needs" : agents.Any(a => a.State == "working") ? "working" : "idle";
        }
    }

    bool ActivityPill => mode == Mode.Compact && settings.FocusOnTop && callSince == null && settings.IslandEnabled
                         && (RunningTimer != null || ClaudeTop != null);

    void BuildActivity()
    {
        if (actPulse != null) return;
        actPulse = new AiPulse(small: true) { Margin = new Thickness(0, 0, 0, 0), ToolTip = "Claude" };
        actGlass = new Hourglass(15) { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        actTime = new TextBlock { FontSize = 11, FontFamily = (FontFamily)FindResource("Mono"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        Activity.Children.Add(actPulse);
        Activity.Children.Add(actGlass);
        Activity.Children.Add(actTime);
    }

    /// <summary>Fills the pill and returns its width, or null when there is nothing to show.</summary>
    double? UpdateActivity()
    {
        if (!ActivityPill) { Activity.Visibility = Visibility.Collapsed; activityKey = ""; return null; }
        BuildActivity();
        var claudeState = ClaudeTop;
        var timer = RunningTimer;
        actPulse!.Visibility = claudeState != null ? Visibility.Visible : Visibility.Collapsed;
        if (claudeState != null) actPulse.Set(claudeState, settings.ReduceMotion);

        bool glass = timer != null && settings.TimerStyle is "Hourglass" or "Both";
        bool digits = timer != null && settings.TimerStyle is not "Hourglass";
        var accent = timer is { rest: true } ? new SolidColorBrush(Color.FromRgb(0x7B, 0xD8, 0x8F)) : (Brush)FindResource("Accent");
        actGlass!.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;
        actTime!.Visibility = digits ? Visibility.Visible : Visibility.Collapsed;
        if (timer is { } t)
        {
            double total = Math.Max(1, t.total.TotalSeconds);
            actGlass.Still = settings.ReduceMotion;
            if (glass) actGlass.Set(1 - t.left.TotalSeconds / total, accent, (Brush)FindResource("Muted"));
            if (digits) { actTime.Text = Fmt(t.left); actTime.Foreground = accent; }
        }
        // The first visible part needs no gap before it.
        actGlass.Margin = new Thickness(actPulse.Visibility == Visibility.Visible ? 6 : 0, 0, 0, 0);
        actTime.Margin = new Thickness(actPulse.Visibility == Visibility.Visible || glass ? 6 : 0, 0, 0, 0);
        Activity.Visibility = Visibility.Visible;
        Activity.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(Activity.DesiredSize.Width) + 18;
    }

    /// <summary>Once a second while compact: redraw, and reshape only when the content changed.</summary>
    void TickActivity()
    {
        if (mode != Mode.Compact) return;
        bool on = ActivityPill;
        var key = on ? $"{ClaudeTop}|{RunningTimer?.rest}|{settings.TimerStyle}|{(RunningTimer is { } t ? Fmt(t.left).Length : 0)}" : "";
        if (key != activityKey) { activityKey = key; UpdateCompact(); }
        else if (on) UpdateActivity();
    }

    /// <summary>Which tab the pointer means: the Claude light opens the agents, the timer its controls.</summary>
    string? ActivityTab()
    {
        if (!ActivityPill) return null;
        if (actPulse is { IsVisible: true } p && (p.IsMouseOver || RunningTimer == null)) return "agents";
        return cdRunning ? "clock" : "today";
    }
}
