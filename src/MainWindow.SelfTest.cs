using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>`--selftest dir` renders every island state to PNG with made-up data. It never saves settings.</summary>
public partial class MainWindow
{
    public async Task RunSelfTestAsync(string outDir)
    {
        selfTest = true;
        instant = true;
        Directory.CreateDirectory(outDir);
        // MINOTCH_SNAP_CLEAR=1 renders on a see-through background, for Store screenshots.
        Root.Background = Environment.GetEnvironmentVariable("MINOTCH_SNAP_CLEAR") == "1" ? Brushes.Transparent
            : new LinearGradientBrush(Color.FromRgb(0x2B, 0x32, 0x45), Color.FromRgb(0x5A, 0x4A, 0x3E), 90);
        shelf.Clear();
        settings.HiddenUntilHover = false; settings.SlimWhenCovered = true; settings.TitleInPill = false; settings.Quiet = false; settings.RestAsLine = false;
        mediaInfo = new MediaInfo();
        await Task.Delay(300);

        UpdateCompact();
        UpdateMediaPanel();
        Snap(outDir, "01-idle");

        var art = FakeArt();
        mediaInfo = new MediaInfo
        {
            HasSession = true, IsPlaying = true, Title = "Harbour Lights", Artist = "The Quiet Rooms", Art = art,
            Position = TimeSpan.FromSeconds(83), Duration = TimeSpan.FromSeconds(214),
        };
        UpdateMediaPanel();
        UpdateCompact();
        for (int i = 0; i < 5; i++) { barH[i] = 4 + i % 3 * 5; bars[i].Height = barH[i]; }
        Snap(outDir, "02-music-pill");

        focusRunning = true; focusLeft = TimeSpan.FromMinutes(18.5); UpdateCompact();
        Snap(outDir, "03-focus-pill");
        focusRunning = false; focusLeft = TimeSpan.FromMinutes(settings.FocusMinutes); UpdateCompact();

        var speaker = ((char)0xE767).ToString();
        settings.RestAsLine = true; UpdateCompact();
        lineWidth = 110; focusRunning = true; focusLeft = TimeSpan.FromMinutes(15); UpdateCompact(); DrawLine();
        Snap(outDir, "04d-timer-on-top");
        settings.FocusOnTop = false; UpdateCompact(); DrawLine();
        Snap(outDir, "04d-line-with-activity");
        settings.FocusOnTop = true;
        focusRunning = false; focusLeft = TimeSpan.FromMinutes(settings.FocusMinutes); UpdateCompact(); DrawLine();
        Snap(outDir, "04e-line-resting");
        settings.RestAsLine = false;
        covered = true; UpdateCompact();
        Snap(outDir, "04-slim-strip");
        settings.HiddenUntilHover = true; UpdateCompact();
        Snap(outDir, "04b-hidden-until-hover");
        ShowHud(speaker, "Volume", 0.40, "40");
        Snap(outDir, "04c-hud-while-hidden");
        hudTimer.Stop(); EndHud();
        settings.HiddenUntilHover = false; covered = false; UpdateCompact();

        ShowHud("", "Volume", 0.62, "62");
        Snap(outDir, "05-hud-volume");
        hudTimer.Stop(); EndHud();

        ShowNotice("", "Screenshot copied to clipboard", "Saved to captures and added to the shelf");
        Snap(outDir, "07-notice");
        hudTimer.Stop(); EndHud();

        Expand("media");
        Snap(outDir, "10-tab-music");
        foreach (var w in WaveStyles) { settings.PlayerWave = w; swing = 0.85; phase = 2.2; progressFraction = 0.72; DrawProgress(0.72); Snap(outDir, "90-wave-" + w); }
        settings.PlayerWave = "Wave";

        SelectTab("notes");
        Snap(outDir, "11-tab-notifications-empty");
        Collapse();
        Remember(((char)0xE8D6).ToString(), "Harbour Lights", "The Quiet Rooms", art);
        Remember(((char)0xE121).ToString(), "Focus done", "Take 5 minutes");
        if (Environment.GetEnvironmentVariable("MINOTCH_SNAP_CLEAR") == "1")
        {
            // Made-up notifications for promo pictures (names and messages are not real).
            var bell = ((char)0xE7E7).ToString();
            Remember(bell, "Amani Otieno", "WhatsApp  ·  Are we still on for 3pm?");
            Remember(bell, "Design review in 10 minutes", "Calendar  ·  Studio room 2");
            Remember(bell, "Your invoice was paid", "Mail  ·  KES 48,000 received");
            Remember(bell, "Wanjiru", "Messages · phone  ·  Landed safely, call you later");
        }
        Snap(outDir, "01b-idle-after-notices");
        Expand("media");
        Snap(outDir, "10b-tab-music-unread-dot");
        SelectTab("notes");
        Snap(outDir, "11b-tab-notifications");

        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var f in new[] { Path.Combine(win, "notepad.exe"), Path.Combine(win, "explorer.exe"), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
            if (File.Exists(f) || Directory.Exists(f)) shelf.Add(new ShelfItem(f));
        SelectTab("shelf");
        Snap(outDir, "12-tab-shelf");

        AddClip(new ClipItem { Text = "https://example.com", When = DateTime.Now.AddMinutes(-42) });
        AddClip(new ClipItem { Text = "Meeting moved to 14:00, same link.", When = DateTime.Now.AddMinutes(-20) });
        AddClip(new ClipItem { Kind = "files", Text = "brief-v3.pdf, moodboard.png", When = DateTime.Now.AddMinutes(-9) });
        AddClip(new ClipItem { Text = "Thanks, sending the final files tonight.", When = DateTime.Now.AddMinutes(-2) });
        SelectTab("clipboard");
        Snap(outDir, "13-tab-clipboard");

        SelectTab("controls");
        await RefreshControlsAsync();
        // Pictures for the public page and videos must not carry this PC's network or device names.
        if (Environment.GetEnvironmentVariable("MINOTCH_SNAP_CLEAR") == "1") { WifiSub.Text = "Home Wi-Fi"; }
        Snap(outDir, "14-tab-controls");
        ShowMicState(false, "Muted");
        Snap(outDir, "14b-tab-controls-mic-muted");
        File.WriteAllText(Path.Combine(outDir, "readings.txt"),
            $"wifi={WifiSub.Text}\nbluetooth={BtSub.Text}\nmic={mic.DeviceName()}\noutput={audio.DeviceName()}\n" +
            $"brightness={(BrightRow.Visibility == Visibility.Visible ? BrightOut.Text : "unsupported")}\nbattery={BatteryRowText.Text} | {BatteryRowTime.Text}\n");
        Collapse();
        ShowMicHud(true);
        Snap(outDir, "06-hud-mic-muted");
        hudTimer.Stop(); EndHud();
        SaveCapture(FakeArt(), null, Path.Combine(outDir, "captures"));
        Snap(outDir, "07b-notice-screenshot");
        hudTimer.Stop(); EndHud();
        Expand(null);

        stats.Cpu(); await Task.Delay(500);
        await LoadWeatherAsync();
        SelectTab("today");
        UpdateWidgets();
        Snap(outDir, "15-tab-today");

        var panel = new SettingsWindow(settings, _ => { }, false);
        panel.Show();
        foreach (var name in new[] { "General", "Look", "Notch", "Dock", "Keys", "AI", "Privacy" })
        {
            panel.Show(name);
            panel.UpdateLayout();
            await Task.Delay(120);
            var face = (FrameworkElement)panel.Content;
            var pic = new RenderTargetBitmap((int)face.ActualWidth, (int)face.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var back = new DrawingVisual();
            using (var dc = back.RenderOpen()) dc.DrawRectangle(panel.Background, null, new Rect(0, 0, face.ActualWidth, face.ActualHeight));
            pic.Render(back);
            pic.Render(face);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(pic));
            using var to = File.Create(Path.Combine(outDir, "30-settings-" + name + ".png"));
            png.Save(to);
        }
        panel.Close();

        settings.Glass = false; settings.NotchShape = true; settings.IslandScale = 1.15; settings.Accent = "#35C7B5"; settings.HiddenTabs.Add("clipboard");
        Theme.Apply(settings); ApplySettings(); Expand("media");
        Snap(outDir, "40-solid-notch-teal-larger");

        Collapse();
        settings.HiddenTabs.Clear(); settings.IslandScale = 1; settings.NotchShape = false;
        settings.Glass = true; settings.Accent = new Settings().Accent; Theme.Apply(settings); // back to the default look for the rest
        ApplySettings();
        agents.Clear();
        UpdateAgent(new AgentUpdate("1", "Claude Code", "storefront", "Fix tax rounding at checkout", "Allow Bash?", "needs"));
        UpdateAgent(new AgentUpdate("2", "Claude Code", "api", "Rate limits for the public API", "", "done"));
        UpdateAgent(new AgentUpdate("3", "Claude Code", "notch", "Redesign the agents tab", "Edit MainWindow.Agents.cs", "working"));
        hudTimer.Stop(); EndHud(); UpdateCompact();
        Snap(outDir, "60-pill-agent-waiting");
        Expand("agents");
        Snap(outDir, "61-tab-agents");
        Collapse(); settings.ClaudeFollow = "Both"; claudeAway = true; UpdateCompact();
        Snap(outDir, "66-pill-claude-minimised");
        // The activity pill: Claude alone, Claude with a timer, each timer style, idle Claude.
        settings.RestAsLine = true;
        UpdateCompact(); Snap(outDir, "67a-activity-claude-needs");
        focusRunning = true; focusLeft = TimeSpan.FromMinutes(12.25); settings.TimerStyle = "Digits"; UpdateCompact();
        Snap(outDir, "67b-activity-claude-and-timer");
        settings.TimerStyle = "Hourglass"; UpdateCompact(); Snap(outDir, "67c-activity-hourglass");
        settings.TimerStyle = "Both"; UpdateCompact(); Snap(outDir, "67d-activity-both");
        agents.Clear(); settings.TimerStyle = "Digits"; UpdateCompact(); Snap(outDir, "67e-activity-timer-only");
        focusRunning = false; focusLeft = TimeSpan.FromMinutes(settings.FocusMinutes);
        UpdateAgent(new AgentUpdate("4", "Claude Code", "notch", "Quiet session", "", "done"));
        UpdateCompact(); Snap(outDir, "67f-activity-claude-idle");
        agents.Clear(); settings.RestAsLine = false; claudeAway = false; UpdateCompact();
        cdLeft = TimeSpan.FromMinutes(4.5); cdTotal = TimeSpan.FromMinutes(5); cdRunning = true;
        reminders.Add(new Reminder { Text = "Alarm  07:30", Due = DateTime.Today.AddDays(1).AddHours(7.5), Base = DateTime.Today.AddDays(1).AddHours(7.5) });
        Expand("clock"); calcBox!.Text = "12.5% of 2400 = 2400*12.5%"; calcBox.Text = "2400*12.5%";
        Snap(outDir, "68-tab-clock");
        Collapse(); cdRunning = false;
        claudeAway = true;
        UpdateAgent(new AgentUpdate("1", "Claude Code", "storefront", "Fix tax rounding at checkout", "Allow Bash?", "needs"));
        UpdateAgent(new AgentUpdate("2", "Claude Code", "api", "Rate limits for the public API", "", "done"));
        UpdateAgent(new AgentUpdate("3", "Claude Code", "notch", "Redesign the agents tab", "Edit MainWindow.Agents.cs", "working"));
        claudeAway = false; Expand("agents");
        reminders = new() { new Reminder { Text = "Send the invoice", Due = DateTime.Now.AddHours(2), Base = DateTime.Now.AddHours(2) }, new Reminder { Text = "Stand-up with the design team", Due = DateTime.Now.AddDays(1), Base = DateTime.Now.AddDays(1), Repeat = "weekdays" } };
        SelectTab("reminders"); RemindText.Text = "Call the dentist";
        Snap(outDir, "62-tab-reminders");
        Collapse();
        ringing = reminders[1]; ShowAlert();
        Snap(outDir, "63-reminder-ringing");
        Answer(false);
        Expand("clipboard");
        clips[0].Pinned = true;
        Snap(outDir, "64-tab-clipboard-cards");
        SelectTab("shelf");
        if (shelf.Count > 1) { shelf[0].Selected = shelf[1].Selected = true; UpdateShelfHead(); }
        Snap(outDir, "65-tab-shelf-selected");
        Collapse();
        todos = new() { new Todo { Text = "Send the invoice" }, new Todo { Text = "Book the dentist" } }; DrawTodos();
        Expand("today"); UpdateWidgets();
        Snap(outDir, "70-tab-today-todo");
        SelectTab("calls"); DrawCall();
        Snap(outDir, "71-tab-calls");
        var strip1 = new GameStrip(); strip1.Show(); await Task.Delay(2300);
        var sv = (FrameworkElement)strip1.Content;
        var sp = new RenderTargetBitmap((int)sv.ActualWidth * 2, (int)sv.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32); sp.Render(sv);
        var se = new PngBitmapEncoder(); se.Frames.Add(BitmapFrame.Create(sp));
        using (var f1 = File.Create(Path.Combine(outDir, "72-game-strip.png"))) se.Save(f1);
        strip1.Close();
        var address = "http://192.168.100.100:51234/0123456789abcdef0123/";
        var qr = new DrawingVisual(); using (var dc = qr.RenderOpen()) dc.DrawImage(QrCode.Draw(address), new Rect(0, 0, 410, 410));
        var qb = new RenderTargetBitmap(410, 410, 96, 96, PixelFormats.Pbgra32); qb.Render(qr);
        var qe = new PngBitmapEncoder(); qe.Frames.Add(BitmapFrame.Create(qb));
        using (var f2 = File.Create(Path.Combine(outDir, "73-qr.png"))) qe.Save(f2);
        File.WriteAllText(Path.Combine(outDir, "73-qr.txt"), address);
        await PhoneSelfTest(outDir);
        Collapse(); SelectTab("tools"); Expand("tools");
        Snap(outDir, "16-tab-tools");
        SearchWindow.IndexApps();
        await new SearchWindow(() => { }).SnapshotAsync(Path.Combine(outDir, "50-search.png"), "note");

        var pics = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        foreach (var (lvl, on) in new[] { (100.0, true), (62.0, false), (14.0, false) }) pics.Children.Add(new BatteryIcon { Level = lvl, Plugged = on, Margin = new Thickness(8) });
        pics.Measure(new Size(300, 60)); pics.Arrange(new Rect(pics.DesiredSize));
        var bi = new RenderTargetBitmap((int)pics.ActualWidth * 8, (int)pics.ActualHeight * 8, 768, 768, PixelFormats.Pbgra32); bi.Render(pics);
        var be = new PngBitmapEncoder(); be.Frames.Add(BitmapFrame.Create(bi));
        using (var bf = File.Create(Path.Combine(outDir, "80-battery.png"))) be.Save(bf);

        settings.ClaudeFollow = "Dock"; claudeOpen = true;
        UpdateAgent(new AgentUpdate("1", "Claude Code", "storefront", "Fix tax rounding", "", "working")); hudTimer.Stop(); EndHud();

        await new DockManager(settings, this).SnapshotAsync(Path.Combine(outDir, "20-dock.png"));

        Application.Current.Shutdown();
    }

    /// <summary>The phone page on this PC only: right secret works, wrong secret does not, a file goes both ways.</summary>
    async Task PhoneSelfTest(string outDir)
    {
        var sample = Path.Combine(outDir, "sample.txt");
        File.WriteAllText(sample, "from the shelf");
        var pressed = new List<string>(); var got = new List<string>();
        using var server = PhoneServer.Start(() => new[] { sample }, p => got.Add(p), k => pressed.Add(k), Path.Combine(outDir, "inbox"), System.Net.IPAddress.Loopback)!;
        using var http = new System.Net.Http.HttpClient();
        var page = await http.GetStringAsync(server.Address);
        var file = await http.GetStringAsync(server.Address + "f/0");
        var wrong = await http.GetAsync(new Uri(new Uri(server.Address), "/nope/f/0"));
        await http.PostAsync(server.Address + "key/play", null);
        await http.PostAsync(server.Address + "up/..%2F..%2Fevil.txt", new System.Net.Http.StringContent("from the phone"));
        await Task.Delay(300);
        File.WriteAllText(Path.Combine(outDir, "phone.txt"),
            $"page lists file: {page.Contains("sample.txt")}\ndownload: {file == "from the shelf"}\nwrong secret: {(int)wrong.StatusCode}\nkey: {string.Join(",", pressed)}\n" +
            $"upload stayed in inbox: {got.Count == 1 && Path.GetDirectoryName(got[0]) == Path.Combine(outDir, "inbox")}\n");
    }

    void Snap(string dir, string name)
    {
        Root.UpdateLayout();
        ClipShadow();
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        // MINOTCH_SNAP_SCALE=3 (or 4) renders sharper pictures, for video.
        int x = int.TryParse(Environment.GetEnvironmentVariable("MINOTCH_SNAP_SCALE"), out var k) && k is >= 1 and <= 4 ? k : 2;
        var rtb = new RenderTargetBitmap((int)(Root.ActualWidth * UiScale) * x, (int)(Root.ActualHeight * UiScale) * x, 96 * x, 96 * x, PixelFormats.Pbgra32);
        rtb.Render(Root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(Path.Combine(dir, name + ".png"));
        enc.Save(fs);
    }

    static BitmapSource FakeArt()
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xF2, 0x8C, 0x5A), Color.FromRgb(0x3A, 0x2A, 0x6A), 45), null, new Rect(0, 0, 300, 300));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 0xFF, 0xD8, 0x8A)), null, new Point(190, 120), 60, 60);
        }
        var rtb = new RenderTargetBitmap(300, 300, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }
}
