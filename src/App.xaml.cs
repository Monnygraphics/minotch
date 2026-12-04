using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace MonnyNotch;

public partial class App : Application
{
    Mutex? mutex;
    System.Windows.Forms.NotifyIcon? tray;
    MainWindow? win;
    DockManager? dock;
    SearchWindow? search;
    SettingsWindow? settingsWindow;
    Settings settings = new();
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string SearchKey { get; set; } = "Ctrl+Space";
    public static new App Current => (App)Application.Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length >= 2 && e.Args[0] == "--guard" && int.TryParse(e.Args[1], out int watched))
        {
            // The small second process: nothing on screen, just waiting to give the taskbar back.
            int before = e.Args.Length >= 3 && int.TryParse(e.Args[2], out var b) ? b : 0;
            new Thread(() => { Taskbar.Guard(watched, before); Dispatcher.Invoke(() => Shutdown()); }) { IsBackground = true }.Start();
            return;
        }
        if (e.Args.Length >= 2 && e.Args[0] == "--claude-probe")
        {
            System.IO.File.WriteAllLines(e.Args[1], new ClaudeSessions().Read().Select(x => $"{x.State}\t{x.Title}\t{x.Folder}\t{x.Pid}\t{x.Id}"));
            Shutdown();
            return;
        }
        if (e.Args.Length >= 2 && e.Args[0] == "--taskbar-test") { TaskbarTest(e.Args[1]); return; }
        if (e.Args.Length >= 2 && e.Args[0] == "--notif-probe") { MonnyNotch.MainWindow.ProbeNotifications(e.Args[1]); Shutdown(); return; }
        // The surfaces are small, so drawing them without a graphics device saves a lot of memory.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        if (e.Args.Length >= 2 && e.Args[0] == "--export-icons")
        {
            var log = new System.IO.StringWriter();
            Console.SetOut(log);
            ShellIcons.Export(e.Args[1]);
            System.IO.File.WriteAllText(System.IO.Path.Combine(e.Args[1], "export.log"), log.ToString());
            Shutdown();
            return;
        }
        string? selftest = e.Args.Length >= 2 && e.Args[0] == "--selftest" ? e.Args[1] : null;
        string? bench = e.Args.Length >= 2 && e.Args[0] == "--bench" ? e.Args[1] : null;
        if (selftest == null)
        {
            mutex = new Mutex(true, "MonnyNotch.SingleInstance", out bool created);
            if (!created) { Shutdown(); return; }
        }

        if (selftest == null) Taskbar.Restore(); // left over from a power cut, if anything
        bool firstRun = !System.IO.File.Exists(Settings.FilePath);
        settings = Settings.Load();
        if (firstRun && StorePackage.Packaged)
        {
            // Store rule: nothing in Windows changes until the person asks. The dock (which hides the
            // taskbar) waits until they switch it on in the welcome window.
            settings.DockEnabled = false;
            settings.HideTaskbar = true;
        }
        if (selftest != null) settings = new Settings();
        Theme.Apply(settings);

        win = new MainWindow(settings) { ReadOnly = bench != null };
        win.Show();
        if (selftest != null) { _ = win.RunSelfTestAsync(selftest); return; }
        _ = win.TryStartNotificationBridgeAsync();

        SearchWindow.IndexApps();
        search = new SearchWindow(() => ShowSettings());
        dock = new DockManager(settings, win);
        Dispatcher.BeginInvoke(() =>
        {
            if (settings.DockEnabled) dock.Start();
            if (bench == null) ApplyTaskbar();
            search.Prepare();
        }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => dock.Rebuild());

        if (bench != null) { _ = win.RunBenchAsync(bench, search, dock); return; }
        BuildTray();
        if (firstRun)
        {
            settings.Save();
            // After the dock and taskbar are set up (queued above at the same priority), so the window shows their real state.
            Dispatcher.BeginInvoke(() => ShowSettings(welcome: true), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
    }

    public void ToggleSearch()
    {
        if (settings.SearchEnabled) search?.Toggle();
    }

    public void ShowSettings(bool welcome = false)
    {
        if (settingsWindow == null)
        {
            settingsWindow = new SettingsWindow(settings, Apply, welcome);
            settingsWindow.Closed += (_, _) => settingsWindow = null;
            settingsWindow.Show();
        }
        if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
        settingsWindow.Activate();
    }

    /// <summary>Settings changed: bring everything on screen up to date.</summary>
    void Apply(bool look)
    {
        if (look) Theme.Apply(settings);
        win?.ApplySettings();
        if (dock == null) return;
        if (!settings.DockEnabled) dock.Stop();
        else if (look) { dock.Stop(); dock.Start(); }
        else dock.Start();
        ApplyTaskbar();
    }

    public void PokeDock() => dock?.Poke();

    /// <summary>Quit without leaving anything changed: the taskbar comes back, settings and timers are saved.</summary>
    public void Quit()
    {
        if (tray != null) tray.Visible = false;
        settingsWindow?.Close();
        Shutdown();
    }

    void ApplyTaskbar()
    {
        if (settings.HideTaskbar && settings.DockEnabled) Taskbar.Hide();
        else Taskbar.Restore();
    }

    /// <summary>The panic key.</summary>
    public void GiveTaskbarBack()
    {
        settings.HideTaskbar = false;
        settings.Save();
        Taskbar.Restore();
    }

    /// <summary>--taskbar-test file: hide it, then die without cleaning up, so the guard has to do its job.</summary>
    void TaskbarTest(string file)
    {
        System.IO.File.WriteAllText(file, $"visible before: {Taskbar.Visible}\n");
        bool hid = Taskbar.Hide();
        System.IO.File.AppendAllText(file, $"hidden by us: {hid}\n");
        if (!hid) { Shutdown(); return; }
        Thread.Sleep(2000);
        System.IO.File.AppendAllText(file, $"visible while running: {Taskbar.Visible}\n");
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    void BuildTray()
    {
        tray = new System.Windows.Forms.NotifyIcon { Text = "MiNotch", Icon = MakeIcon(), Visible = true };
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Open island", null, (_, _) => win!.Expand(null));
        menu.Items.Add("Quick search", null, (_, _) => ToggleSearch());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Bring back the Windows taskbar", null, (_, _) => GiveTaskbarBack());
        menu.Items.Add("Quit MiNotch (taskbar comes back)", null, (_, _) => Quit());
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, a) => { if (a.Button == System.Windows.Forms.MouseButtons.Left) ShowSettings(); };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        dock?.Stop();
        if (Taskbar.HiddenByUs) Taskbar.Restore();
        win?.SaveState();
        if (tray != null) { tray.Visible = false; tray.Dispose(); }
        base.OnExit(e);
    }

    public static bool StartupEnabled()
    {
        if (StorePackage.Packaged) return StorePackage.StartupEnabled();
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue("MiNotch") != null || k?.GetValue("MonnyNotch") != null;
    }

    public static void SetStartup(bool on)
    {
        if (StorePackage.Packaged) { StorePackage.SetStartup(on); return; }
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        k.DeleteValue("MonnyNotch", false); // the name before 0.9
        if (on) k.SetValue("MiNotch", $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue("MiNotch", false);
    }

    /// <summary>The app's own icon (MiNotch), at the tray's size; the old drawn pill if that fails.</summary>
    static System.Drawing.Icon MakeIcon()
    {
        try
        {
            var res = GetResourceStream(new Uri("pack://application:,,,/minotch.ico"));
            if (res != null) using (res.Stream) return new System.Drawing.Icon(res.Stream, System.Windows.Forms.SystemInformation.SmallIconSize);
        }
        catch { }
        try
        {
            var bmp = new System.Drawing.Bitmap(32, 32);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                using var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddArc(1, 8, 16, 16, 90, 180);
                path.AddArc(15, 8, 16, 16, 270, 180);
                path.CloseFigure();
                using var ink = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 12, 12, 14));
                using var edge = new System.Drawing.Pen(System.Drawing.Color.FromArgb(160, 255, 255, 255), 1.5f);
                g.FillPath(ink, path);
                g.DrawPath(edge, path);
                using var dot = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 0xD4, 0xAF, 0x37));
                g.FillEllipse(dot, 19, 12, 8, 8);
            }
            return System.Drawing.Icon.FromHandle(bmp.GetHicon());
        }
        catch { return System.Drawing.SystemIcons.Application; }
    }
}
