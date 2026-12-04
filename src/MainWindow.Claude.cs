namespace MonnyNotch;

/// <summary>
/// The session widget, inside the notch: running Claude Code sessions are read every few seconds. When the
/// Claude app is minimised, they step forward on the notch and on the dock.
/// </summary>
public partial class MainWindow
{
    readonly ClaudeSessions claude = new();
    bool claudeScanning, claudeSeen, claudeAway, claudeOpen = true;

    // The notch only steps forward if chosen, and never for sessions that are merely idle.
    bool ClaudeOnNotch => claudeAway && agents.Any(a => a.State != "done") && settings.ClaudeFollow is "Both" or "Notch" && !settings.HiddenUntilHover;

    /// <summary>
    /// The AI light by the dock's bell: there while sessions exist, gone once the Claude window is closed
    /// altogether and nothing is still working.
    /// </summary>
    internal (string state, string tip)? ClaudeLight
    {
        get
        {
            if (agents.Count == 0 || settings.ClaudeFollow is not ("Both" or "Dock")) return null;
            if (!claudeAway && !agents.Any(a => a.State == "needs")) return null; // while Claude is on screen there is nothing to add
            var state = agents.Any(a => a.State == "needs") ? "needs" : agents.Any(a => a.State == "working") ? "working" : "idle";
            return (state, ClaudeSummary);
        }
    }

    bool WaitingOnLine => Waiting != null && (!settings.DockEnabled || settings.ClaudeFollow is "Both" or "Notch");

    string ClaudeSummary
    {
        get
        {
            int needs = agents.Count(a => a.State == "needs"), busy = agents.Count(a => a.State == "working"), idle = agents.Count - needs - busy;
            var parts = new List<string>();
            if (needs > 0) parts.Add($"{needs} need{(needs == 1 ? "s" : "")} you");
            if (busy > 0) parts.Add($"{busy} working");
            if (idle > 0) parts.Add($"{idle} idle");
            return "Claude  ·  " + string.Join("  ·  ", parts);
        }
    }

    async void ScanClaude()
    {
        if (claudeScanning || selfTest || ReadOnly || !settings.ClaudeSessionsEnabled) return;
        claudeScanning = true;
        try
        {
            var (list, away, open) = await Task.Run(() => (claude.Read(), ClaudeSessions.DesktopMinimized(), ClaudeSessions.DesktopOpen()));
            Merge(list, away, open);
        }
        catch { }
        finally { claudeScanning = false; }
    }

    void Merge(List<ClaudeSession> found, bool away, bool open)
    {
        bool changed = away != claudeAway || open != claudeOpen;
        claudeAway = away;
        claudeOpen = open;
        changed |= agents.RemoveAll(a => a.Pid > 0 && found.All(f => f.Id != a.Id)) > 0;
        foreach (var f in found)
        {
            var a = agents.FirstOrDefault(x => x.Id == f.Id);
            if (a == null) { agents.Add(a = new AgentSession { Id = f.Id, State = f.State, Agent = "Claude Code" }); changed = true; }
            a.Pid = f.Pid;
            a.HostId = f.HostId;
            a.Project = f.Folder;
            a.Title = f.Title;
            // A hook report is exact; do not overwrite one with a guess for a little while.
            if ((DateTime.Now - a.Hooked).TotalSeconds < 90) continue;
            if (a.State != f.State)
            {
                changed = true;
                var before = a.State;
                a.State = f.State;
                if (claudeSeen && f.State == "needs" && (claudeAway || !ClaudeSessions.DesktopFocused())) Notify(BotGlyph, f.Title + " needs you", f.Folder);
                else if (claudeSeen && claudeAway && f.State == "done" && before == "working") Notify(BotGlyph, f.Title + " finished", f.Folder);
            }
            a.Detail = f.Detail;
            a.Updated = DateTime.Now;
        }
        claudeSeen = true;
        if (!changed) { if (mode == Mode.Expanded && currentTab == "agents") DrawAgents(); return; }
        agents.Sort((x, y) => x.State == y.State ? y.Updated.CompareTo(x.Updated) : Rank(x.State).CompareTo(Rank(y.State)));
        RefreshAgents();
        App.Current.PokeDock();
    }
}
