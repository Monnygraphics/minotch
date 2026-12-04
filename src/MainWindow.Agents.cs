using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MonnyNotch;

public sealed class AgentSession
{
    public string Id = "", Agent = "", Project = "", Title = "", Detail = "", State = "working"; // working | needs | done
    public int Pid;          // set when found on this PC without a hook
    public string HostId = ""; // the Claude desktop app's session id (local_...), when it runs there
    public DateTime Hooked;  // last exact report from a hook
    public DateTime Updated = DateTime.Now;
}

/// <summary>What coding agents are doing, as their hooks report it: who needs an answer, who is busy, who is done.</summary>
public partial class MainWindow
{
    readonly List<AgentSession> agents = new();

    static Color StateColour(string state) => state switch
    {
        "needs" => Color.FromRgb(0xF5, 0xA6, 0x23), "done" => Color.FromRgb(0x3D, 0xD6, 0x68), _ => Color.FromRgb(0x5E, 0xB8, 0xF5),
    };

    AgentSession? Waiting => agents.FirstOrDefault(a => a.State == "needs");

    internal void UpdateAgent(AgentUpdate u)
    {
        var a = agents.FirstOrDefault(x => x.Id == u.Id);
        if (u.State == "gone") { if (a != null) agents.Remove(a); RefreshAgents(); return; }
        if (a == null) agents.Add(a = new AgentSession { Id = u.Id, State = "" });
        var before = a.State;
        a.Hooked = DateTime.Now;
        a.State = u.State;
        if (u.Agent.Length > 0) a.Agent = u.Agent;
        if (u.Project.Length > 0) a.Project = u.Project;
        if (u.Title.Length > 0) a.Title = u.Title;
        a.Detail = u.Detail;
        a.Updated = DateTime.Now;
        agents.Sort((x, y) => x.State == y.State ? y.Updated.CompareTo(x.Updated) : Rank(x.State).CompareTo(Rank(y.State)));
        while (agents.Count > 20) agents.RemoveAt(agents.Count - 1);
        if (before != a.State && a.State is "needs" or "done")
        {
            var name = a.Project.Length > 0 ? a.Project : a.Title;
            Notify(BotGlyph, a.State == "needs" ? name + " needs you" : name + " finished", a.State == "needs" && a.Detail.Length > 0 ? a.Detail : a.Title);
            if (a.State == "needs" && !settings.Quiet) System.Media.SystemSounds.Asterisk.Play();
        }
        RefreshAgents();
    }

    static int Rank(string state) => state == "needs" ? 0 : state == "working" ? 1 : 2;

    void RefreshAgents()
    {
        if (mode == Mode.Compact) UpdateCompact();
        if (resting) DrawLine();
        if (mode == Mode.Expanded && currentTab == "agents") DrawAgents();
        TabAgents.Tag = Waiting != null && !(mode == Mode.Expanded && currentTab == "agents") ? "new" : null;
    }

    /// <summary>Finished work is cleared after six hours, silent work after two.</summary>
    void ForgetOldAgents()
    {
        int removed = agents.RemoveAll(a => a.Pid == 0 && (DateTime.Now - a.Updated).TotalHours > (a.State == "done" ? 6 : 2));
        if (removed > 0) RefreshAgents();
        else if (mode == Mode.Expanded && currentTab == "agents") DrawAgents();
    }

    void AgentsClear_Click(object s, RoutedEventArgs e) { agents.Clear(); RefreshAgents(); DrawAgents(); }

    void DrawAgents()
    {
        AgentCounts.Children.Clear();
        foreach (var (state, label) in new[] { ("needs", "needs you"), ("working", "working"), ("done", "done") })
        {
            int n = agents.Count(a => a.State == state);
            if (n == 0) continue;
            var c = StateColour(state);
            AgentCounts.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x2E, c.R, c.G, c.B)), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 0, 5, 0),
                Child = new TextBlock { Text = $"● {n} {label}", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(c) },
            });
        }
        AgentList.Children.Clear();
        AgentHint.Visibility = agents.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AgentHint.Text = settings.LocalApiEnabled
            ? "No Claude Code session is running.\nYour own scripts can report here too."
            : "No Claude Code session is running.\nStart one and it shows up here.";
        foreach (var a in agents) AgentList.Children.Add(AgentRow(a));
    }

    FrameworkElement AgentRow(AgentSession a)
    {
        var c = StateColour(a.State);
        var tint = new SolidColorBrush(c);
        var icon = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), BorderBrush = tint };
        icon.Child = new TextBlock { Text = a.State == "done" ? "✓" : a.State == "needs" ? "!" : ">_", Foreground = tint, FontWeight = FontWeights.Bold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var age = DateTime.Now - a.Updated;
        var side = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
        side.Children.Add(Small(age.TotalMinutes < 1 ? $"{(int)age.TotalSeconds}s" : age.TotalHours < 1 ? $"{(int)age.TotalMinutes}m" : $"{(int)age.TotalHours}h"));
        side.Children.Add(Small(a.Project));
        var words = new StackPanel { Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { Text = a.Title.Length > 0 ? a.Title : a.Agent.Length > 0 ? a.Agent : "Agent", FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        words.Children.Add(title);
        words.Children.Add(new TextBlock { Text = a.Detail.Length > 0 ? a.Detail : a.State == "done" ? "Finished" : a.State == "needs" ? "Waiting for you" : "Working", FontSize = 10.5, Foreground = tint, TextTrimming = TextTrimming.CharacterEllipsis });
        var line = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(side, Dock.Right);
        line.Children.Add(icon);
        line.Children.Add(side);
        line.Children.Add(words);
        var row = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 6, 10, 6), Margin = new Thickness(0, 0, 0, 5), Child = line, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
        row.SetResourceReference(Border.BackgroundProperty, "Card");
        row.BorderBrush = a.State == "needs" ? tint : Brushes.Transparent;
        row.ToolTip = "Click to bring its window forward";
        row.MouseLeftButtonUp += (_, _) => FocusProject(a);
        return row;
    }

    TextBlock Small(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 90, TextTrimming = TextTrimming.CharacterEllipsis };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return t;
    }

    void FocusProject(AgentSession a)
    {
        // Several sessions share one Claude window, so bringing the window forward is not enough:
        // the app's own link opens the exact session.
        if (ClaudeSessions.OpenInApp(a.HostId)) { Collapse(); return; }
        if (a.Pid > 0 && ClaudeSessions.Focus(a.Pid)) { Collapse(); return; }
        var windows = AppWindows.List();
        var match = windows.FirstOrDefault(w => a.Project.Length > 1 && w.Title.Contains(a.Project, StringComparison.OrdinalIgnoreCase))
                    ?? windows.FirstOrDefault(w => w.Title.Contains("Claude", StringComparison.OrdinalIgnoreCase));
        if (match == null) return;
        Collapse();
        AppWindows.Toggle(match.Handle, false);
    }
}
