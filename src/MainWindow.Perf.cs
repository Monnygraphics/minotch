using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>Speed: warm-up, the pace of the fast timer, applying settings, and the --bench measurements.</summary>
public partial class MainWindow
{
    /// <summary>Set for --bench, so a measuring run never writes the person's settings.</summary>
    public bool ReadOnly { get; init; }

    double UiScale => Math.Clamp(settings.IslandScale, 0.8, 1.4);
    bool Still => instant || settings.ReduceMotion;

    UIElement[] Panels => new UIElement[] { CallsPanel, AgentsPanel, RemindersPanel, ToolsPanel, MediaPanel, NotesPanel, ShelfPanel, ClipPanel, ControlsPanel, TodayPanel, ClockPanel };

    /// <summary>Lays every tab out once, out of sight, so that the first open is as quick as the rest.</summary>
    void WarmUp()
    {
        if (mode == Mode.Expanded) return;
        var before = Panels.Select(p => p.Visibility).ToArray();
        Expanded.Visibility = Visibility.Hidden;
        foreach (var p in Panels) p.Visibility = Visibility.Visible;
        Expanded.Measure(new Size(OpenW, 300));
        Expanded.Arrange(new Rect(0, 0, OpenW, 300));
        for (int i = 0; i < before.Length; i++) Panels[i].Visibility = before[i];
        Expanded.Visibility = Visibility.Collapsed;
    }

    /// <summary>Quick ticks only while something is moving or open; none at all while resting.</summary>
    void Pace()
    {
        if (!NeedsFast)
        {
            bool inZone = Pointer() is Point p && InTopCentre(p, ZoneW, ZoneH);
            if (!inZone) { fast.Stop(); resting = true; DrawLine(); }
            return;
        }
        bool quick = mode != Mode.Compact || zoneSince != null || !Tucked;
        var want = TimeSpan.FromMilliseconds(quick ? 33 : 66);
        if (fast.Interval != want) fast.Interval = want;
    }

    public void ApplySettings()
    {
        double k = UiScale;
        Root.LayoutTransform = new ScaleTransform(k, k);
        Expanded.LayoutTransform = new ScaleTransform(OpenScale, OpenScale);
        Width = 470 * k;
        Height = 350 * k;
        if (hwnd != IntPtr.Zero) { PlaceWindow(); UpdateZone(); }
        hoverTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, settings.HoverDelayMs));

        var tabs = new (string key, System.Windows.Controls.RadioButton button)[]
            { ("media", TabMedia), ("notes", TabNotes), ("shelf", TabShelf), ("clipboard", TabClip), ("controls", TabControls), ("today", TabWidgets), ("clock", TabClock), ("tools", TabTools), ("agents", TabAgents), ("reminders", TabReminders), ("calls", TabCalls) };
        foreach (var (key, button) in tabs) button.Visibility = settings.HiddenTabs.Contains(key) ? Visibility.Collapsed : Visibility.Visible;
        if (settings.HiddenTabs.Contains(currentTab)) SelectTab(tabs.First(t => !settings.HiddenTabs.Contains(t.key)).key);

        if (!settings.IslandEnabled && mode == Mode.Expanded) Collapse();
        hiddenForFullscreen = false;
        Visibility = settings.IslandEnabled ? Visibility.Visible : Visibility.Hidden;
        covered = false;
        Thaw();
        Island.CornerRadius = Corners(Radius);
        ApplyShape(0);
        if (!selfTest)
        {
            CheckFullscreen();
            RegisterKeys();
            ApplyApi();
            _ = LoadWeatherAsync();
        }
        UpdateClipHead();
        TrimClips();
        UpdateWidgets();
        UpdateStrip();
        if (hwnd != IntPtr.Zero) BuildStubs();
    }

    CornerRadius Corners(double r) => settings.NotchShape ? new CornerRadius(0, 0, r, r) : new CornerRadius(r);

    const int SearchHotkey = 4, PanicHotkey = 5, MicHotkey = 6, StripHotkey = 7;

    GameStrip? strip;
    bool stripForced;

    void ToggleStrip() { stripForced = !(strip?.IsVisible ?? false); if (!stripForced) settings.GameStripMode = "Off"; UpdateStrip(); }

    void UpdateStrip()
    {
        if (selfTest || ReadOnly) return;
        bool want = stripForced || settings.GameStripMode == "Always" || (settings.GameStripMode == "FullScreen" && InFullScreen());
        if (want && strip == null) strip = new GameStrip();
        if (strip == null) return;
        if (want && !strip.IsVisible) strip.Show();
        else if (!want && strip.IsVisible) strip.Hide();
    }

    static bool InFullScreen() => Native.SHQueryUserNotificationState(out int st) == 0 && st is 2 or 3 or 4;

    void RegisterKeys()
    {
        for (int i = 1; i <= 7; i++) Native.UnregisterHotKey(hwnd, i);
        if (ReadOnly) return;
        void Add(int id, string text) { if (Hotkey.Parse(text, out var m, out var k)) Native.RegisterHotKey(hwnd, id, m, k); }
        Add(1, settings.OpenKey);
        Add(2, settings.PlayKey);
        Add(3, settings.FocusKey);
        Add(MicHotkey, settings.MicKey);
        Add(StripHotkey, settings.StripKey);
        Add(PanicHotkey, "Ctrl+Alt+Shift+Back"); // always brings the Windows taskbar back
        if (!settings.SearchEnabled) return;
        if (Hotkey.Parse(settings.SearchHotkeyText, out var mods, out var key) && Native.RegisterHotKey(hwnd, SearchHotkey, mods, key)) App.SearchKey = settings.SearchHotkeyText;
        else if (Native.RegisterHotKey(hwnd, SearchHotkey, 0x4005, 0x20)) App.SearchKey = "Alt+Shift+Space";
        else App.SearchKey = "taken by another app";
    }

    /// <summary>--bench file: how long each tab takes to appear, how fast files are found, and what idling costs.</summary>
    internal async Task RunBenchAsync(string file, SearchWindow search, DockManager dock)
    {
        var launched = Process.GetCurrentProcess().StartTime;
        var report = new System.Text.StringBuilder();
        report.AppendLine($"ready after {(DateTime.Now - launched).TotalSeconds:0.0} s");
        await Task.Delay(6000);
        foreach (var tab in new[] { "media", "notes", "shelf", "clipboard", "controls", "today", "clock", "tools", "agents", "reminders", "calls", "media" })
        {
            var clock = Stopwatch.StartNew();
            var drawn = new TaskCompletionSource();
            Expand(tab);
            _ = Dispatcher.BeginInvoke(() => drawn.TrySetResult(), DispatcherPriority.ContextIdle);
            await drawn.Task;
            report.AppendLine($"open {tab}: first frame ready in {clock.Elapsed.TotalMilliseconds:0} ms");
            await Task.Delay(700);
            Collapse();
            await Task.Delay(500);
        }
        foreach (var q in new[] { "report", "notch", "png" })
            report.AppendLine(await search.TimeFileQueryAsync(q) is double ms ? $"file search '{q}': {ms:0} ms" : $"file search '{q}': no answer");
        await Task.Delay(15000); // let it settle
        report.AppendLine($"media playing while idle: {(mediaInfo.HasSession && mediaInfo.IsPlaying ? "yes" : "no")}");
        using var me = Process.GetCurrentProcess();
        var cpu = me.TotalProcessorTime;
        await Task.Delay(20000);
        me.Refresh();
        report.AppendLine($"idle processor: {(me.TotalProcessorTime - cpu).TotalSeconds / 20 * 100:0.0}% of one core");
        async Task<double> Cost() { me.Refresh(); var a = me.TotalProcessorTime; await Task.Delay(15000); me.Refresh(); return (me.TotalProcessorTime - a).TotalSeconds / 15 * 100; }
        dock.Stop();
        report.AppendLine($"  without the dock: {await Cost():0.0}%");
        fast.Stop(); slow.Stop(); StopIdle();
        report.AppendLine($"  without the dock or island timers: {await Cost():0.0}%");
        report.AppendLine($"memory in use: {me.WorkingSet64 / 1048576} MB, private: {me.PrivateMemorySize64 / 1048576} MB");
        File.WriteAllText(file, report.ToString());
        Application.Current.Shutdown();
    }
}
