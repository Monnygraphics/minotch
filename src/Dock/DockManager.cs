using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>
/// One dock per monitor. On the monitor being worked on it tucks away when a window needs the room; the
/// other monitor keeps its dock. The bottom edge of the screen brings it back over anything.
/// </summary>
internal sealed class DockManager
{
    readonly Settings settings;
    readonly MainWindow island;
    readonly AudioEndpoint audio = new();
    readonly List<DockWindow> docks = new();
    readonly Dictionary<DockWindow, (bool covered, bool revealed, DateTime? away)> state = new();
    readonly Dictionary<string, BitmapSource?> icons = new(StringComparer.OrdinalIgnoreCase);
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    List<PinIdentity> pins = new();
    List<AppWindow> windows = new();
    IntPtr lastFront;
    System.Drawing.Rectangle? busyScreen; // the monitor being worked on; only its dock gives way
    bool onDesktop;
    readonly HashSet<DockWindow> clear = new(); // docks with nothing to give way to: they stay up
    readonly Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase);
    DateTime refreshed;
    System.Threading.Timer? sentinel;
    volatile System.Drawing.Rectangle[] tucked = Array.Empty<System.Drawing.Rectangle>(); // screens whose dock is away
    volatile bool watching, online = true;
    IntPtr refreshedFront;
    WinEvents? events;

    public DockManager(Settings s, MainWindow w)
    {
        settings = s;
        island = w;
        timer.Tick += (_, _) => Tick();
    }

    public void Start()
    {
        if (docks.Count > 0) return;
        settings.DockPins ??= PinIdentity.FirstRun();
        pins = settings.DockPins.Select(p => new PinIdentity(p)).ToList();
        foreach (var screen in System.Windows.Forms.Screen.AllScreens.Where(x => settings.DockAllScreens || x.Primary))
        {
            var d = new DockWindow(screen.Bounds, settings, AppWindows.PressStart, () => App.Current.ToggleSearch(), () => island.Expand("controls"), () => island.Expand("notes"), island.PlayPauseMedia);
            d.OpenAgents = () => island.Expand("agents");
            docks.Add(d);
            state[d] = (false, false, null);
            d.Show();
        }
        Refresh();
        timer.Start();
        events = new WinEvents(Changed);
        online = System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
        System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += OnNetwork;
        watching = true;
        sentinel = new System.Threading.Timer(_ => AtEdge(), null, 100, 100);
    }

    public void Stop()
    {
        timer.Stop();
        events?.Dispose();
        sentinel?.Dispose();
        sentinel = null;
        System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged -= OnNetwork;
        events = null;
        foreach (var d in docks) d.Close();
        docks.Clear();
        state.Clear();
        clear.Clear();
    }

    /// <summary>Monitors were added, removed or resized.</summary>
    public void Rebuild()
    {
        if (docks.Count == 0) return;
        Stop();
        Start();
    }

    void OnNetwork(object? s, System.Net.NetworkInformation.NetworkAvailabilityEventArgs e) => online = e.IsAvailable;

    /// <summary>A new window in front is shown at once; other chatter is taken at most twice a second.</summary>
    void Changed()
    {
        if (Native.GetForegroundWindow() != refreshedFront || (DateTime.Now - refreshed).TotalMilliseconds >= 1000) Refresh();
    }

    /// <summary>Off the main thread: wake only when the mouse reaches the bottom of a screen with its dock away.</summary>
    void AtEdge()
    {
        if (watching || !Native.GetCursorPos(out var p)) return;
        foreach (var s in tucked)
            if (p.X >= s.Left && p.X < s.Right && p.Y >= s.Bottom - 3 && p.Y <= s.Bottom)
            {
                watching = true;
                Application.Current.Dispatcher.BeginInvoke(Wake);
                return;
            }
    }

    void Wake()
    {
        if (docks.Count == 0) return;
        watching = true;
        timer.Interval = TimeSpan.FromMilliseconds(100);
    }

    void Tick()
    {
        Watch();
        // Keep looking closely only while a dock that was called up is still on screen.
        bool busy = state.Values.Any(v => v.revealed) || docks.Any(d => d.Held);
        if (!busy)
        {
            watching = false;
            if (timer.Interval.TotalMilliseconds < 1000) timer.Interval = TimeSpan.FromSeconds(1);
        }
        if ((DateTime.Now - refreshed).TotalSeconds >= 5) Refresh(); // Windows reports changes; this catches the clock and anything missed
    }

    public void Poke() { if (docks.Count > 0) Refresh(); }

    void Refresh()
    {
        bool newFront = Native.GetForegroundWindow() != refreshedFront;
        refreshed = DateTime.Now;
        refreshedFront = Native.GetForegroundWindow();
        windows = AppWindows.List();
        var front = Native.GetForegroundWindow();
        // A dialog belongs to its app: judge by the window that owns it.
        if (front != IntPtr.Zero && Native.GetAncestor(front, 3) is var owner && owner != IntPtr.Zero) front = owner;
        var focused = windows.FirstOrDefault(w => w.Handle == front);
        if (focused != null)
        {
            lastFront = front;
            onDesktop = false;
            var r = focused.Bounds;
            busyScreen = System.Windows.Forms.Screen.FromRectangle(System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom)).Bounds;
        }
        else if (front != IntPtr.Zero)
        {
            var cls = new System.Text.StringBuilder(64);
            Native.GetClassName(front, cls, cls.Capacity);
            // The desktop frees every dock. Anything else (menus, our own surfaces) keeps the last answer.
            if (cls.ToString() is "Progman" or "WorkerW") { lastFront = IntPtr.Zero; busyScreen = null; onDesktop = true; }
        }
        if (!windows.Any(w => w.Handle == lastFront && !w.Minimized)) busyScreen = null;

        var entries = Entries();
        var status = Status();
        foreach (var d in docks)
        {
            d.SetApps(entries);
            d.SetStatus(status);
            var bar = d.Footprint();
            // On the desktop, or on a screen with no open window, the dock stays: no auto-hide, no idle hide.
            bool empty = onDesktop || !windows.Any(w => !w.Minimized && !w.ClickThrough &&
                w.Bounds.Right > d.Screen.Left && w.Bounds.Left < d.Screen.Right && w.Bounds.Bottom > d.Screen.Top && w.Bounds.Top < d.Screen.Bottom);
            if (empty) clear.Add(d); else clear.Remove(d);
            bool covered = !empty && (settings.DockHide == "Always" || settings.DockHide != "Never" && d.Screen == busyScreen && windows.Any(w => !w.Minimized && !w.ClickThrough &&
                w.Bounds.Left < bar.Right && w.Bounds.Right > bar.Left && w.Bounds.Top < bar.Bottom - 2 && w.Bounds.Bottom > bar.Top + 2));
            var s = state[d];
            state[d] = (covered, s.revealed, s.away);
            if (d.Shown && newFront) d.BringToFront();
        }
        Taskbar.Keep();
        tucked = state.Where(p => p.Value.covered).Select(p => p.Key.Screen).ToArray();
        Watch();
        if (state.Values.Any(v => v.revealed) || docks.Any(d => d.Held)) Wake();
    }

    void Watch()
    {
        if (!Native.GetCursorPos(out var p)) return;
        // No mouse or keyboard for a minute: every dock goes, on every screen, until there is input again.
        bool idle = settings.DockIdleHide && Native.IdleFor >= TimeSpan.FromSeconds(60);
        foreach (var d in docks)
        {
            var (covered, revealed, away) = state[d];
            var s = d.Screen;
            double k = d.Scale;
            var bar = d.Footprint();
            bool atEdge = p.X >= s.Left && p.X < s.Right && p.Y >= s.Bottom - 3 && p.Y < s.Bottom + 1;
            bool onBar = d.Shown && p.X >= bar.Left - 20 && p.X <= bar.Right + 20 && p.Y >= bar.Top - 14 * k && p.Y <= s.Bottom;
            // With auto-hide on, a click does not hold the dock open: it leaves with the mouse, as the Windows taskbar does.
            if (settings.DockHide == "Always" || d.Held && Native.MouseDown && !onBar && !d.Busy && !d.PointerInPreview) d.Held = false;
            bool resting = idle && !d.Busy && !clear.Contains(d);
            if (resting) { d.Held = false; revealed = false; away = null; }
            else if (!covered) { revealed = false; away = null; }
            else if (d.Held && d.Shown) { revealed = true; away = null; }
            else if (atEdge || onBar || (revealed && d.Busy)) { revealed = true; away = null; } // never pull the bar from under the mouse
            else if (revealed)
            {
                away ??= DateTime.Now;
                if ((DateTime.Now - away.Value).TotalMilliseconds > 900) { revealed = false; away = null; }
            }
            state[d] = (covered, revealed, away);
            bool show = revealed || !covered && !resting;
            if (show != d.Shown) d.SetShown(show);
        }
    }

    List<DockEntry> Entries()
    {
        var list = new List<DockEntry>();
        var rest = windows.ToList();
        foreach (var pin in pins)
        {
            var mine = rest.Where(pin.Owns).ToList();
            rest.RemoveAll(mine.Contains);
            list.Add(Entry("pin:" + pin.Pin.Path, pin.Pin.Name, IconFor(pin.Pin.Path), mine, pin.Pin, null));
        }
        foreach (var group in rest.GroupBy(w => w.Aumid ?? w.Exe ?? w.Title, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key))
        {
            var first = group.First();
            bool packaged = first.Aumid?.Contains('!') == true;
            string? path = packaged ? @"shell:AppsFolder\" + first.Aumid : first.Exe;
            var icon = (path != null ? IconFor(path) : null) ?? (first.Exe != null ? IconFor(first.Exe) : null);
            if (!names.TryGetValue(group.Key, out var name)) names[group.Key] = name = AppName(first);
            list.Add(Entry("app:" + group.Key, name, icon, group.ToList(), null, path));
        }
        return list;
    }

    DockEntry Entry(string key, string name, BitmapSource? icon, List<AppWindow> mine, DockPin? pin, string? path)
    {
        bool active = mine.Any(w => w.Handle == lastFront);
        ContextMenu Menu()
        {
            var menu = new ContextMenu();
            void Item(string text, Action act)
            {
                var i = new MenuItem { Header = text };
                i.Click += (_, _) => act();
                menu.Items.Add(i);
            }
            foreach (var w in mine.Take(8))
                Item(w.Title.Length > 50 ? w.Title[..50] + "…" : w.Title, () => AppWindows.Toggle(w.Handle, false));
            if (pin != null) Item("Unpin from dock", () => ChangePins(l => l.Remove(pin)));
            else if (path != null) Item("Pin to dock", () => ChangePins(l => l.Add(new DockPin { Name = name, Path = path })));
            if (mine.Count > 0) Item(mine.Count == 1 ? "Close window" : "Close all windows", () => mine.ForEach(w => AppWindows.Close(w.Handle)));
            return menu;
        }

        void Click()
        {
            if (mine.Count == 0) { if (pin != null) Launch(pin.Path); return; }
            int at = mine.FindIndex(w => w.Handle == lastFront);
            if (at < 0) AppWindows.Toggle(mine[0].Handle, false);
            else if (mine.Count == 1) { AppWindows.Toggle(mine[0].Handle, true); lastFront = IntPtr.Zero; }
            else AppWindows.Toggle(mine[^1].Handle, false); // step through the app's windows
        }
        return new DockEntry(key + ":" + string.Join("+", mine.Select(w => w.Handle)), name, icon, mine.Count > 0, active, mine, Click, Menu);
    }

    void ChangePins(Action<List<DockPin>> change)
    {
        change(settings.DockPins!);
        pins = settings.DockPins!.Select(p => new PinIdentity(p)).ToList();
        island.SaveState();
    }

    static void Launch(string path)
    {
        try
        {
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", $"\"{path}\"");
            else Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch { }
    }

    BitmapSource? IconFor(string path)
    {
        if (!icons.TryGetValue(path, out var icon)) icons[path] = icon = ShellIcons.Get(path, 64);
        return icon;
    }

    static string AppName(AppWindow w)
    {
        try
        {
            if (w.Exe != null && !w.Exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            {
                var d = FileVersionInfo.GetVersionInfo(w.Exe).FileDescription;
                if (!string.IsNullOrWhiteSpace(d)) return d;
            }
        }
        catch { }
        return w.Title;
    }

    DockStatus Status()
    {
        var (v, muted, ok) = audio.GetVolume();
        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        bool ac = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        static string G(int c) => ((char)c).ToString();
        var now = DateTime.Now;
        var music = island.NowPlaying;
        var light = island.ClaudeLight;
        return new DockStatus(G(online ? 0xE701 : 0xF384), G(!ok || muted || v < 0.005 ? 0xE74F : 0xE767), (int)Math.Round(Math.Clamp(power.BatteryLifePercent, 0, 1) * 100), ac,
            now.ToString("HH:mm"), now.ToString("ddd d MMM"), music.Art,
            settings.DockPlayer && music.HasSession ? G(music.IsPlaying ? 0xE769 : 0xE768) : null, island.TimerText, light?.state, light?.tip ?? "");
    }

    /// <summary>For --selftest: draw one dock with this PC's real pins and open apps.</summary>
    public async Task SnapshotAsync(string file)
    {
        Start();
        timer.Stop();
        await Task.Delay(400);
        var d = docks[0];
        d.SetShown(true);
        await Task.Delay(600);
        d.UpdateLayout();
        d.PoseHover(3);
        var visual = (FrameworkElement)d.Content;
        var rtb = new RenderTargetBitmap((int)visual.ActualWidth * 2, (int)visual.ActualHeight * 2, 192, 192, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using (var fs = File.Create(file)) enc.Save(fs);

        // Window previews are drawn by Windows itself, so photograph the screen to check them.
        var some = windows.Where(w => !w.Minimized).Take(3).ToList();
        if (some.Count > 0)
        {
            var preview = new PreviewWindow(some, null, () => { }) { Left = 200, Top = 200 };
            preview.Show();
            await Task.Delay(1200);
            double k = d.Scale;
            using var shot = new System.Drawing.Bitmap((int)(preview.Width * k), (int)(preview.Height * k));
            using (var g = System.Drawing.Graphics.FromImage(shot))
                g.CopyFromScreen((int)(200 * k), (int)(200 * k), 0, 0, shot.Size);
            shot.Save(Path.Combine(Path.GetDirectoryName(file)!, "21-preview.png"), System.Drawing.Imaging.ImageFormat.Png);
            preview.Close();
        }
        Stop();
    }
}
