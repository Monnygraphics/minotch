using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MonnyNotch;

/// <summary>
/// The settings window. Every switch here does something; nothing is listed that is not built. Changes apply
/// at once and are saved.
/// </summary>
internal sealed class SettingsWindow : Window
{
    static readonly string[] Sections = { "General", "Look", "Notch", "Features", "Dock", "Pop-ups", "Access", "Search", "Keys", "AI", "Privacy" };
    static readonly (string key, string name)[] Tabs =
        { ("media", "Music"), ("notes", "Notifications"), ("shelf", "Shelf"), ("clipboard", "Clipboard"), ("controls", "Controls"), ("today", "Today"), ("clock", "Clock"), ("tools", "Tools"), ("agents", "AI agents"), ("reminders", "Reminders"), ("calls", "Calls") };

    readonly Settings s;
    readonly Action<bool> apply; // true when the look changed
    readonly StackPanel nav = new() { Margin = new Thickness(10) };
    readonly StackPanel pane = new() { Margin = new Thickness(16, 10, 16, 18) };
    readonly ScrollViewer scroll;
    string section = "General";

    public SettingsWindow(Settings settings, Action<bool> apply, bool welcome)
    {
        s = settings;
        this.apply = apply;
        Title = "MiNotch settings"; try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/minotch.ico")); } catch { } Width = 660; Height = 560; MinWidth = 560; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x12, 0x11, 0x0F));
        FontFamily = (FontFamily)Application.Current.FindResource("UI");
        SetResourceReference(ForegroundProperty, "Ink");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        scroll = new ScrollViewer { Content = pane, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(nav);
        grid.Children.Add(scroll);
        Content = grid;
        Build(welcome);
        SourceInitialized += (_, _) => Native.DarkTitleBar(this);
    }

    void Build(bool welcome = false)
    {
        nav.Children.Clear();
        foreach (var name in Sections)
        {
            var b = new Button { Content = name, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 1, 0, 1) };
            b.Style = (Style)Application.Current.FindResource("NavButton");
            if (name == section) b.SetResourceReference(BackgroundProperty, "GoldSoft");
            b.Click += (_, _) => { section = name; Build(); scroll.ScrollToTop(); };
            nav.Children.Add(b);
        }
        pane.Children.Clear();
        if (welcome) Note("Welcome to MiNotch. The notch rests as a line at the top centre: rest your mouse there. Want the dock too? Switch on Bottom dock below: it takes the Windows taskbar's place while MiNotch runs, and the taskbar comes back when you quit. Set your weather city under Privacy.");
        switch (section)
        {
            case "General":
                Head("Startup");
                Switch("Start with Windows", "Opens by itself when you sign in", App.StartupEnabled(), App.SetStartup);
                Button_("Quit MiNotch", "Closes the notch and the dock. The Windows taskbar comes back as it was. Nothing is deleted", "Quit", () => App.Current.Quit());
                Head("Main parts");
                Switch("Island at the top", "Turn the whole notch off", s.IslandEnabled, v => s.IslandEnabled = v);
                Switch("Bottom dock", "Takes the Windows taskbar's place while MiNotch runs; off keeps the Windows taskbar", s.DockEnabled, v => s.DockEnabled = v);
                Head("Windows taskbar");
                Switch("Hide the Windows taskbar", "Comes back when MiNotch quits or crashes. Ctrl+Alt+Shift+Backspace also brings it back", s.HideTaskbar, v => s.HideTaskbar = v);
                if (s.HideTaskbar && !Taskbar.HiddenByUs) Note("Something else is already hiding the taskbar, or the dock is off, so it was left alone.");
                break;
            case "Look":
                Head("Surface");
                Choice("Theme", "Glass is see-through; the others are solid", new[] { ("Glass", "Glass"), ("Black", "Black"), ("Graphite", "Graphite"), ("Midnight", "Midnight") }, s.Theme, v => s.Theme = v, look: true);
                Choice("Transparency", "How much shows through the glass", new[] { ("Very clear", 0.38), ("Clear", 0.55), ("Balanced", 0.72), ("Dense", 0.9) }, s.GlassOpacity, v => s.GlassOpacity = v, look: true);
                Switch("Frosted glass", "Blurs what is behind the card as it opens", s.FrostedGlass, v => s.FrostedGlass = v);
                Colours("Accent colour", "Lines, dots and sliders");
                Choice("Music wave", "How the player line moves", MainWindow.WaveStyles.Select(w => (w, w)).ToArray(), s.PlayerWave, v => s.PlayerWave = v);
                Head("Size");
                Choice("Island size", "Smaller or larger", new[] { ("Small", 0.9), ("Normal", 1.0), ("Large", 1.15), ("Extra large", 1.3) }, s.IslandScale, v => s.IslandScale = v);
                Choice("Open size", "How big the island is when it opens; the resting line and pills stay the same", new[] { ("Small", 0.82), ("Medium", 0.88), ("Large", 1.0) }, s.OpenScale, v => s.OpenScale = v, look: true);
                Choice("Dock icon size", "Small is the default", new[] { ("Small", 22.0), ("Medium", 26.0) }, s.DockIconSize, v => s.DockIconSize = v, look: true);
                break;
            case "Notch":
                Head("Shape");
                Choice("Shape", "A floating pill, or joined to the top edge", new[] { ("Floating pill", false), ("Notch", true) }, s.NotchShape, v => s.NotchShape = v);
                Switch("A notch on every screen", "Resting on another screen brings the island there", s.IslandAllScreens, v => s.IslandAllScreens = v);
                Head("Behaviour");
                Switch("Rest as a thin line", "Opens when you rest on it", s.RestAsLine, v => s.RestAsLine = v);
                Switch("Activity at the top", "A tiny pill for a running timer and the Claude light, side by side when both are on", s.FocusOnTop, v => s.FocusOnTop = v);
                Choice("Timer looks like", "On the activity pill", new[] { ("Digits", "Digits"), ("Hourglass", "Hourglass"), ("Both", "Both") }, s.TimerStyle, v => s.TimerStyle = v);
                Switch("Hide until hover", "Completely invisible at rest", s.HiddenUntilHover, v => s.HiddenUntilHover = v);
                Switch("Slim when a window covers it", "Used when it does not rest as a line", s.SlimWhenCovered, v => s.SlimWhenCovered = v);
                Switch("Hide in full-screen apps", "Games and films", s.HideInFullscreen, v => s.HideInFullscreen = v);
                Choice("Hover delay", "Time before it opens", new[] { ("None", 0), ("Short", 150), ("Medium", 400), ("Long", 800) }, s.HoverDelayMs, v => s.HoverDelayMs = v);
                break;
            case "Features":
                Head("Island tabs");
                foreach (var (key, name) in Tabs)
                    Switch(name, "Show this tab", !s.HiddenTabs.Contains(key), v =>
                    {
                        s.HiddenTabs.Remove(key);
                        if (!v && s.HiddenTabs.Count < Tabs.Length - 1) s.HiddenTabs.Add(key); // one tab always stays
                    });
                break;
            case "Dock":
                Head("Behaviour");
                Switch("Automatically hide the dock", "Touch the bottom edge to bring it up. It stays on the desktop", s.DockHide == "Always", v => { s.DockHide = v ? "Always" : "Covered"; Dispatcher.BeginInvoke(new Action(() => Build())); }, look: true);
                if (s.DockHide != "Always")
                    Choice("When auto-hide is off", "A click on the dock keeps it open until you click elsewhere", new[] { ("Make room for windows", "Covered"), ("Always show", "Never") }, s.DockHide, v => s.DockHide = v, look: true);
                Switch("Hide when the PC is idle", "After 60 seconds with no input, unless you are on the desktop", s.DockIdleHide, v => s.DockIdleHide = v, look: true);
                Switch("A dock on every screen", "Off keeps it on the main screen only", s.DockAllScreens, v => s.DockAllScreens = v, look: true);
                Switch("Window previews", "Pictures when you rest on an open app", s.DockPreviews, v => s.DockPreviews = v, look: true);
                Switch("Icons swell under the mouse", "Off keeps the dock still", s.DockSwell, v => s.DockSwell = v, look: true);
                Switch("Play button", "Cover art and play or pause while there is music", s.DockPlayer, v => s.DockPlayer = v, look: true);
                Note("Right-click a dock icon to pin, unpin or close it.");
                break;
            case "Pop-ups":
                Head("Show a pop-up for");
                Switch("Volume", "When it changes", s.ShowVolumeHud, v => s.ShowVolumeHud = v);
                Switch("Microphone", "Muted or on", s.ShowMicHud, v => s.ShowMicHud = v);
                Switch("Charger", "Plugged in or out", s.ShowBatteryHud, v => s.ShowBatteryHud = v);
                Switch("Caps Lock", "On or off", s.ShowCapsHud, v => s.ShowCapsHud = v);
                Switch("Track changes", "A new song or video", s.ShowTrackHud, v => s.ShowTrackHud = v);
                Switch("Other apps' notifications", "WhatsApp, mail, calendar and the rest, as they arrive", s.ShowAppNotices, v => s.ShowAppNotices = v);
                Head("Windows notifications");
                Switch("Keep them in the Notifications tab", "Read from the list Windows already keeps for you. Stays on this PC, in memory only. Takes effect at the next start", s.MirrorNotifications, v => s.MirrorNotifications = v);
                Head("Game strip");
                Choice("Show the strip", "Processor, graphics, memory, network and clock", new[] { ("Off", "Off"), ("In full screen", "FullScreen"), ("Always", "Always") }, s.GameStripMode, v => s.GameStripMode = v);
                Head("Manners");
                Switch("Quiet", "No pop-ups. The history still records", s.Quiet, v => s.Quiet = v);
                Choice("Messages stay for", "Longer gives more time to read", new[] { ("3 seconds", 3), ("5 seconds", 5), ("8 seconds", 8) }, s.NoticeSeconds, v => s.NoticeSeconds = v);
                break;
            case "Access":
                Head("Accessibility");
                Switch("Reduce motion", "No springs, swell or moving line", s.ReduceMotion, v => s.ReduceMotion = v, look: true);
                Switch("Higher contrast", "Solid black, brighter text and edges", s.HighContrast, v => s.HighContrast = v, look: true);
                Choice("Island size", "Everything in the island grows", new[] { ("Small", 0.9), ("Normal", 1.0), ("Large", 1.15), ("Extra large", 1.3) }, s.IslandScale, v => s.IslandScale = v);
                break;
            case "Search":
                Head("Quick search");
                Switch("Quick search", "Apps, settings, sums and files", s.SearchEnabled, v => s.SearchEnabled = v, look: true);
                Note(Everything.Running ? "Everything is running, so every file is included." : "Without Everything, your Desktop, Documents, Downloads, Pictures and Videos are searched. Everything (voidtools.com) covers the whole PC.");
                break;
            case "Keys":
                Head("Shortcuts");
                Shortcut("Open the island", s.OpenKey, v => s.OpenKey = v);
                Shortcut("Play or pause", s.PlayKey, v => s.PlayKey = v);
                Shortcut("Focus timer", s.FocusKey, v => s.FocusKey = v);
                Shortcut("Mute the microphone", s.MicKey, v => s.MicKey = v);
                Shortcut("Game strip", s.StripKey, v => s.StripKey = v);
                Shortcut("Quick search", s.SearchHotkeyText, v => s.SearchHotkeyText = v);
                Fact("Bring back the Windows taskbar", "Ctrl+Alt+Shift+Backspace");
                Note("Click a shortcut, then press the new keys. Quick search is on: " + App.SearchKey);
                break;
            case "AI":
                Head("Claude sessions");
                Switch("Show running Claude Code sessions", "Read from this PC; no setup needed", s.ClaudeSessionsEnabled, v => s.ClaudeSessionsEnabled = v);
                Choice("Show session status", "A light by the dock's bell and on the activity pill at the top: red when a session needs you, gold while working, a slow blink while idle. Shown while Claude is minimised or needs you. Click it to see the sessions", new[] { ("Dock light", "Dock"), ("Dock and notch", "Both"), ("Notch", "Notch"), ("Nowhere", "Off") }, s.ClaudeFollow, v => s.ClaudeFollow = v);
                Head("Scripts and AI tools");
                Switch("Let tools on this PC post to the island", "Only 127.0.0.1, and only with your secret key", s.LocalApiEnabled, v => s.LocalApiEnabled = v);
                if (s.LocalApiEnabled)
                {
                    Button_("Secret key", "Needed by every script that posts", "Copy", () => { if (s.LocalApiKey.Length > 0) Clipboard.SetText(s.LocalApiKey); });
                    Fact("Address", "http://127.0.0.1:" + LocalApi.Port);
                }
                Note("tools\\agent-hook.ps1 feeds the AI agents tab. tools\\notch.ps1 in the project sends a message or a progress bar. docs\\AI-HOOKS.md shows how to connect Claude Code and render scripts.");
                break;
            case "Privacy":
                Head("Clipboard");
                Note("The clipboard history stays in memory only. Copies that password managers mark private are skipped.");
                Choice("Keep copies", "How many", new[] { ("6", 6), ("12", 12), ("24", 24) }, s.ClipboardHistorySize, v => s.ClipboardHistorySize = v);
                Head("Weather");
                Entry("City", "Only the city's rough position is sent to Open-Meteo", s.WeatherCity, SetCity);
                Head("Second clock");
                Choice("City", "Shown under the date", new[] { ("London", "GMT Standard Time"), ("New York", "Eastern Standard Time"), ("Dubai", "Arabian Standard Time"), ("Tokyo", "Tokyo Standard Time") }, s.SecondZone, v => { s.SecondZone = v; s.SecondZoneName = v switch { "Eastern Standard Time" => "New York", "Arabian Standard Time" => "Dubai", "Tokyo Standard Time" => "Tokyo", _ => "London" }; });
                Head("Screenshots");
                Button_("Screenshot folder", s.CaptureFolder, "Choose", () =>
                {
                    var d = new Microsoft.Win32.OpenFolderDialog { Title = "Where should screenshots go?" };
                    if (d.ShowDialog(this) == true) { s.CaptureFolder = d.FolderName; Changed(false); Build(); }
                });
                Head("Settings file");
                Button_("Edit by hand", Settings.FilePath, "Open", s.OpenFile);
                break;
        }
    }

    void Changed(bool look)
    {
        s.Save();
        apply(look);
    }

    async void SetCity(string city)
    {
        if (city.Length == 0 || city == s.WeatherCity) return;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            var json = await http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city));
            using var doc = JsonDocument.Parse(json);
            var first = doc.RootElement.GetProperty("results")[0];
            s.WeatherCity = first.GetProperty("name").GetString() ?? city;
            s.WeatherLat = first.GetProperty("latitude").GetDouble();
            s.WeatherLon = first.GetProperty("longitude").GetDouble();
            Changed(false);
            if (section == "Privacy") Build();
        }
        catch { MessageBox.Show(this, "That city could not be found. Check the spelling and your connection.", "MiNotch"); }
    }

    // ---------------------------------------------------------------- row builders

    void Head(string text)
    {
        var t = new TextBlock { Text = text.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.Bold, Margin = new Thickness(2, 10, 0, 4) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        pane.Children.Add(t);
    }

    void Note(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 2, 4) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        pane.Children.Add(t);
    }

    void Row(string label, string help, FrameworkElement? control)
    {
        var line = new DockPanel();
        if (control != null)
        {
            System.Windows.Automation.AutomationProperties.SetName(control, label);
            control.VerticalAlignment = VerticalAlignment.Center;
            control.Margin = new Thickness(12, 0, 0, 0);
            DockPanel.SetDock(control, Dock.Right);
            line.Children.Add(control);
        }
        var name = new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold };
        var sub = new TextBlock { Text = help, FontSize = 11, TextWrapping = TextWrapping.Wrap };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(name);
        words.Children.Add(sub);
        line.Children.Add(words);
        var card = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 5), Child = line };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        pane.Children.Add(card);
    }

    void Switch(string label, string help, bool value, Action<bool> set, bool look = false)
    {
        var t = new ToggleButton { Style = (Style)Application.Current.FindResource("Switch"), IsChecked = value };
        t.Click += (_, _) => { set(t.IsChecked == true); Changed(look); };
        Row(label, help, t);
    }

    void Choice<T>(string label, string help, (string name, T value)[] options, T current, Action<T> set, bool look = false)
    {
        var group = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (name, value) in options)
        {
            var b = new Button { Content = name, Style = (Style)Application.Current.FindResource("NavButton"), Margin = new Thickness(2, 0, 0, 0), Padding = new Thickness(8, 4, 8, 4), FontSize = 11 };
            if (Equals(value, current)) b.SetResourceReference(BackgroundProperty, "GoldSoft");
            else b.SetResourceReference(BackgroundProperty, "Card");
            b.Click += (_, _) => { set(value); Changed(look); Build(); };
            group.Children.Add(b);
        }
        if (options.Length > 2) { group.HorizontalAlignment = HorizontalAlignment.Left; group.Margin = new Thickness(0, 6, 0, 0); Row(label, help, null); ((StackPanel)((DockPanel)((Border)pane.Children[^1]).Child).Children[0]).Children.Add(group); }
        else Row(label, help, group);
    }

    void Colours(string label, string help)
    {
        var group = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var hex in new[] { "#D4AF37", "#F2A93A", "#35C7B5", "#7AA2FF", "#E5707A" })
        {
            var dot = new Button { Width = 24, Height = 24, Margin = new Thickness(4, 0, 0, 0), Style = (Style)Application.Current.FindResource("Dot"), Background = (Brush)new BrushConverter().ConvertFromString(hex)! };
            dot.BorderBrush = string.Equals(hex, s.Accent, StringComparison.OrdinalIgnoreCase) ? Brushes.White : Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetName(dot, "Accent " + hex);
            dot.Click += (_, _) => { s.Accent = hex; Changed(true); Build(); };
            group.Children.Add(dot);
        }
        Row(label, help, group);
    }

    void Entry(string label, string help, string value, Action<string> set)
    {
        var box = new TextBox { Text = value, Width = 150, Padding = new Thickness(6, 4, 6, 4), BorderThickness = new Thickness(1), Background = Brushes.Transparent };
        box.SetResourceReference(TextBox.ForegroundProperty, "Ink");
        box.SetResourceReference(TextBox.CaretBrushProperty, "Ink");
        box.SetResourceReference(TextBox.BorderBrushProperty, "Hairline");
        box.LostFocus += (_, _) => set(box.Text.Trim());
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) set(box.Text.Trim()); };
        Row(label, help, box);
    }

    void Button_(string label, string help, string text, Action click)
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.FindResource("PillButton") };
        b.Click += (_, _) => click();
        Row(label, help, b);
    }

    void Fact(string label, string value)
    {
        var t = new TextBlock { Text = value, FontSize = 12, FontFamily = (FontFamily)Application.Current.FindResource("Mono") };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Row(label, "", t);
    }

    void Shortcut(string label, string value, Action<string> set)
    {
        var b = new Button { Content = value, Style = (Style)Application.Current.FindResource("PillButton") };
        b.Click += (_, _) => { b.Content = "Press keys"; b.Focusable = true; b.Focus(); };
        b.PreviewKeyDown += (_, e) =>
        {
            if ((string)b.Content != "Press keys") return;
            e.Handled = true;
            if (e.Key == System.Windows.Input.Key.Escape) { b.Content = value; return; }
            if (Hotkey.FromPress(e) is string text) { set(text); Changed(false); Build(); }
        };
        Row(label, "", b);
    }

    /// <summary>For --selftest.</summary>
    public void Show(string name) { section = name; Build(); }
}
