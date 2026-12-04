using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MonnyNotch;

public partial class MainWindow : Window
{
    enum Mode { Compact, Hud, Notice, Alert, Expanded }

    // Island sizes (device-independent pixels), taken from prototype/index.html
    const double OpenW = 396, OpenR = 24, TopGap = 6;
    static readonly Dictionary<string, double> PaneHeight = new()
    {
        ["calls"] = 222, ["agents"] = 236, ["reminders"] = 286, ["tools"] = 248, ["media"] = 200, ["notes"] = 256, ["shelf"] = 186, ["clipboard"] = 226, ["controls"] = 246, ["today"] = 322, ["clock"] = 208,
    };
    string currentTab = "media";

    /// <summary>The open card is drawn this much smaller than its design size (Settings > Look > Open size). The resting line and pills keep their size.</summary>
    double OpenScale => Math.Clamp(settings.OpenScale, 0.7, 1.0);

    readonly Settings settings;
    readonly MediaService media = new();
    readonly AudioEndpoint audio = new();
    readonly SystemStats stats = new();
    readonly ObservableCollection<ShelfItem> shelf = new();
    readonly ObservableCollection<ClipItem> clips = new();
    readonly DispatcherTimer fast = new() { Interval = TimeSpan.FromMilliseconds(33) };
    readonly DispatcherTimer slow = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer hoverTimer = new();
    readonly DispatcherTimer leaveTimer = new() { Interval = TimeSpan.FromMilliseconds(380) };
    readonly DispatcherTimer hudTimer = new() { Interval = TimeSpan.FromMilliseconds(1700) };
    readonly Random rng = new();
    readonly System.Windows.Shapes.Rectangle[] bars;
    readonly double[] barH = new double[5];

    Mode mode = Mode.Compact;
    MediaInfo mediaInfo = new();
    string lastTrackKey = "";
    IntPtr hwnd;
    bool dragOut, ignoreNextClip, instant, selfTest, hiddenForFullscreen;
    float lastVol = -1; bool lastMute; bool? lastCaps;
    long tick, seconds;
    Point dragStart;

    // focus timer
    bool focusRunning, focusBreak;
    TimeSpan focusLeft;

    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(MainWindow),
        new PropertyMetadata(17.0, (d, e) => { var w = (MainWindow)d; w.Island.CornerRadius = w.Corners((double)e.NewValue); w.ClipShadow(); }));
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    public MainWindow(Settings s)
    {
        settings = s;
        InitializeComponent();
        bars = new[] { Bar0, Bar1, Bar2, Bar3, Bar4 };
        focusLeft = TimeSpan.FromMinutes(settings.FocusMinutes);
        if (!ReadOnly) RestoreTimers();
        hoverTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(0, settings.HoverDelayMs));

        ShelfList.ItemsSource = shelf;
        ClipList.ItemsSource = clips;
        foreach (var f in settings.ShelfFiles.Where(p => File.Exists(p) || Directory.Exists(p))) shelf.Add(new ShelfItem(f));
        shelf.CollectionChanged += (_, _) => { UpdateShelfHead(); ShelfHint.Visibility = shelf.Count == 0 ? Visibility.Visible : Visibility.Collapsed; };
        clips.CollectionChanged += (_, _) => { ClipHint.Visibility = clips.Count == 0 ? Visibility.Visible : Visibility.Collapsed; UpdateClipHead(); };
        UpdateClipHead();
        SetUpNotes();
        SetUpClips();
        SetUpHome();
        DrawSlots();
        if (!ReadOnly) LoadReminders();
        DrawReminders();
        Island.SizeChanged += (_, _) => ClipShadow();
        Root.SizeChanged += (_, _) => ClipShadow();
        ShelfHint.Visibility = shelf.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        Island.MouseEnter += (_, _) => { leaveTimer.Stop(); if (mode == Mode.Notice) hudTimer.Stop(); if (mode is not (Mode.Expanded or Mode.Alert)) hoverTimer.Start(); };
        Island.MouseLeave += (_, _) => { hoverTimer.Stop(); if (mode == Mode.Notice) hudTimer.Start(); if (!dragOut) leaveTimer.Start(); };
        Island.MouseLeftButtonUp += (_, _) => { if (mode is not (Mode.Expanded or Mode.Alert)) OpenFromPointer(); };
        Island.MouseWheel += Island_Wheel;
        Island.PreviewMouseDown += (_, _) => { if (mode == Mode.Expanded) held = true; };
        Island.DragEnter += Island_DragOver;
        Island.DragOver += Island_DragOver;
        Island.DragLeave += (_, _) => leaveTimer.Start();
        Island.Drop += Island_Drop;
        hoverTimer.Tick += (_, _) => { hoverTimer.Stop(); OpenFromPointer(); };
        leaveTimer.Tick += (_, _) => { leaveTimer.Stop(); if (!Island.IsMouseOver && !PointerOnIsland() && !dragOut && Mouse.Captured == null && !held && !TypingInIsland && !NoteBox.IsKeyboardFocused && !RemindText.IsKeyboardFocused && !RemindTime.IsKeyboardFocused && !TodoBox.IsKeyboardFocused) Collapse(); };
        hudTimer.Tick += (_, _) => { hudTimer.Stop(); EndHud(); };
        fast.Tick += (_, _) => FastTick();
        slow.Tick += (_, _) => SlowTick();

        media.Changed += info => Dispatcher.BeginInvoke(() => OnMedia(info));
        SystemEvents.PowerModeChanged += (_, e) =>
        {
            if (e.Mode == PowerModes.StatusChange) Dispatcher.BeginInvoke(ShowBatteryHud);
        };
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => { visiting = null; PlaceWindow(); UpdateZone(); BuildStubs(); });

        SelectTab(settings.LastTab);
        UpdateWidgets();
        UpdateCompact();
        ApplySettings();
    }

    // ------------------------------------------------------------------ window plumbing

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hwnd = new WindowInteropHelper(this).Handle;
        int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
        PlaceWindow();
    }

    void StartLive()
    {
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        RegisterKeys();
        Native.AddClipboardFormatListener(hwnd);
        fast.Start();
        slow.Start();
        StartIdle();
        _ = media.StartAsync();
        _ = LoadWeatherAsync();
        stats.Cpu();
        ApplyApi();
        RestorePinned();
        BuildStubs();
        Dispatcher.BeginInvoke(WarmUp, DispatcherPriority.ApplicationIdle);
        // Hand back the memory that was only needed while starting.
        var trim = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        trim.Tick += (_, _) => { trim.Stop(); GC.Collect(); Native.EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle); };
        trim.Start();
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (!selfTest) StartLive();
    }

    void PlaceWindow()
    {
        var top = TopCentre();
        Left = top.X - Width / 2;
        Top = top.Y;
    }

    IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY)
        {
            switch (w.ToInt32())
            {
                case 1: ToggleExpand(); break;
                case 2: media.PlayPause(); break;
                case 3: ToggleFocus(); break;
                case SearchHotkey: App.Current.ToggleSearch(); break;
                case PanicHotkey: App.Current.GiveTaskbarBack(); break;
                case MicHotkey: ToggleMic(); break;
                case StripHotkey: ToggleStrip(); break;
            }
            handled = true;
        }
        else if (msg == Native.WM_CLIPBOARDUPDATE)
        {
            Dispatcher.BeginInvoke(new Action(OnClipboard), DispatcherPriority.Background);
        }
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        if (hwnd != IntPtr.Zero)
        {
            for (int i = 1; i <= 7; i++) Native.UnregisterHotKey(hwnd, i);
            api?.Dispose();
            phone?.Dispose();
            strip?.Close();
            ClosePinned();
            StopIdle();
            Native.RemoveClipboardFormatListener(hwnd);
        }
        base.OnClosed(e);
    }

    public void SaveState()
    {
        if (selfTest || ReadOnly) return;
        settings.ShelfFiles = shelf.Select(s => s.Path).ToList();
        SaveTimers();
    }

    // ------------------------------------------------------------------ island states

    void AnimateIsland(double w, double h, double r, double ms)
    {
        if (Still || ms <= 0)
        {
            Island.BeginAnimation(WidthProperty, null); Island.BeginAnimation(HeightProperty, null); BeginAnimation(RadiusProperty, null);
            Island.Width = w; Island.Height = h; Radius = r;
            return;
        }
        var d = TimeSpan.FromMilliseconds(ms);
        var ease = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut };
        Island.BeginAnimation(WidthProperty, new DoubleAnimation(w, d) { EasingFunction = ease });
        Island.BeginAnimation(HeightProperty, new DoubleAnimation(h, d) { EasingFunction = ease });
        BeginAnimation(RadiusProperty, new DoubleAnimation(r, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    void FadeIn(UIElement el, int delayMs = 0)
    {
        el.Visibility = Visibility.Visible;
        if (Still) { el.BeginAnimation(OpacityProperty, null); el.Opacity = 1; return; }
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { BeginTime = TimeSpan.FromMilliseconds(delayMs) });
    }

    public void ToggleExpand()
    {
        if (mode == Mode.Expanded) Collapse(); else Expand(null);
    }

    string? returnTab;

    void OpenFromPointer()
    {
        if (ActivityTab() is string activity) { Expand(activity); return; }
        if (mode != Mode.Notice) { Expand(null); return; }
        var before = currentTab;
        Expand("notes");
        if (before != "notes") returnTab = before; // next ordinary open goes back to where the person was
    }

    public void Expand(string? tab)
    {
        if (!settings.IslandEnabled) return;
        if (tab != null && settings.HiddenTabs.Contains(tab)) tab = null;
        leaveTimer.Stop();
        hoverTimer.Stop();
        hudTimer.Stop();
        if (tab != null) SelectTab(tab);
        if (mode == Mode.Expanded) return;
        Frost();
        AlertView.Visibility = Visibility.Collapsed;
        mode = Mode.Expanded;
        engaged = false;
        if (currentTab == "notes") TabNotes.Tag = null;
        if (currentTab == "agents") DrawAgents();
        Hud.Visibility = Visibility.Collapsed;
        Compact.Visibility = Visibility.Collapsed;
        Notice.Visibility = Visibility.Collapsed;
        FadeIn(Expanded, 110);
        ApplyShape(430);
        UpdateMediaPanel();
        UpdateWidgets();
        if (currentTab == "controls" && !selfTest) _ = RefreshControlsAsync();
    }

    public void Collapse()
    {
        if (mode != Mode.Expanded) return;
        mode = Mode.Compact;
        held = false;
        Thaw();
        GoHome();
        zoneArmed = false; // do not spring straight back open under a resting pointer
        zoneSince = null;
        if (returnTab != null) { SelectTab(returnTab); returnTab = null; }
        Expanded.BeginAnimation(OpacityProperty, null);
        Expanded.Opacity = 0;
        Expanded.Visibility = Visibility.Collapsed;
        FadeIn(Compact, 120);
        UpdateCompact();
        if (ringing != null) ShowAlert();
    }

    /// <summary>The one place that decides how big the island is for what it is showing.</summary>
    void ApplyShape(double ms = 360)
    {
        double w, h, r;
        bool playing = mediaInfo.HasSession && mediaInfo.IsPlaying;
        switch (mode)
        {
            case Mode.Expanded: w = OpenW * OpenScale; h = (40 + PaneHeight[currentTab]) * OpenScale; r = OpenR * OpenScale; break;
            case Mode.Hud: w = 300; h = 38; r = 19; break;
            case Mode.Notice: w = 320; h = 44; r = 20; break;
            case Mode.Alert: w = 390; h = 62; r = 22; break;
            default: w = ClaudeOnNotch ? 270 : playing ? (settings.TitleInPill ? 330 : 210) : 200; h = 34; r = 17; break;
        }
        if (UpdateActivity() is double aw) { w = aw; h = 22; r = 11; Compact.Visibility = Visibility.Collapsed; }
        else if (mode == Mode.Compact && Compact.Visibility != Visibility.Visible) { Compact.Visibility = Visibility.Visible; Compact.Opacity = 1; }
        bool hidden = Tucked && settings.HiddenUntilHover, slim = Tucked && !hidden;
        if (slim) { w = SlimW; h = SlimH; r = 3; }
        if (hidden) { w = 200; h = 4; r = 2; }
        Island.Margin = new Thickness(0, Tucked || ActivityPill || settings.NotchShape ? 0 : TopGap, 0, 0);
        Island.Opacity = hidden ? 0 : 1; // alpha 0 also lets clicks through to the window underneath
        IslandContent.Opacity = Tucked ? 0 : 1;
        AnimateIsland(w, h, r, ms);
        UpdateShadow(playing);
        if (NeedsFast) Wake();
        if (!Tucked) { LinePulse.Visibility = Visibility.Collapsed; BringToFront(); }
    }

    void UpdateShadow(bool playing)
    {
        // A soft shadow under the open shapes, a gold glow round the music pill, nothing round the idle pill
        // (any shadow pixel would also swallow clicks meant for the window underneath).
        bool glow = mode == Mode.Compact && playing && !Tucked && !ActivityPill; // the activity pill stays plain: no stray pixels
        Shadow.Visibility = mode != Mode.Compact || glow ? Visibility.Visible : Visibility.Hidden;
        ClipShadow();
        IslandGlow.Color = glow ? ((SolidColorBrush)FindResource("Accent")).Color : Colors.Black;
        IslandGlow.Opacity = glow ? 0.55 : 0.4;
        IslandGlow.BlurRadius = glow ? 20 : 26;
        IslandGlow.ShadowDepth = glow ? 0 : 7;
        IslandGlow.Direction = 270;
    }

    /// <summary>Cuts the island's own shape out of the shadow layer, so no shadow sits behind the glass.</summary>
    void ClipShadow()
    {
        if (Root.ActualWidth <= 0) return;
        double w = Island.ActualWidth, h = Island.ActualHeight, r = Math.Min(Radius, h / 2);
        var rect = new Rect((Root.ActualWidth - w) / 2, Island.Margin.Top, w, h);
        ShadowHost.Clip = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, Root.ActualWidth, Root.ActualHeight)), new RectangleGeometry(rect, r, r));
    }

    void ShowNotice(string glyph, string title, string sub, ImageSource? image = null)
    {
        if (mode is Mode.Expanded or Mode.Alert || settings.Quiet || !settings.IslandEnabled) return;
        mode = Mode.Notice;
        Compact.Visibility = Visibility.Collapsed;
        Hud.Visibility = Visibility.Collapsed;
        NoticeIcon.Text = glyph;
        NoticeTitle.Text = title;
        NoticeSub.Text = sub;
        NoticeSub.Visibility = string.IsNullOrEmpty(sub) ? Visibility.Collapsed : Visibility.Visible;
        NoticeArt.ImageSource = image;
        NoticeArtBox.Visibility = image != null ? Visibility.Visible : Visibility.Collapsed;
        FadeIn(Notice, 80);
        ApplyShape(320);
        hudTimer.Stop();
        hudTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(settings.NoticeSeconds, 2, 15));
        hudTimer.Start();
    }

    void ShowHud(string glyph, string label, double? value, string valueText, Brush? tint = null)
    {
        if (mode is Mode.Expanded or Mode.Alert || settings.Quiet || !settings.IslandEnabled) return;
        mode = Mode.Hud;
        Compact.Visibility = Visibility.Collapsed;
        Notice.Visibility = Visibility.Collapsed;
        HudIcon.Text = glyph;
        HudIcon.Foreground = tint ?? (Brush)FindResource("Accent");
        HudLabel.Text = label;
        HudValue.Text = valueText;
        HudTrack.Visibility = value.HasValue ? Visibility.Visible : Visibility.Collapsed;
        var target = Math.Clamp(value ?? 0, 0, 1);
        if (instant) HudScale.ScaleX = target;
        else HudScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(160)));
        if (Hud.Visibility != Visibility.Visible) FadeIn(Hud, 80);
        ApplyShape(320);
        hudTimer.Stop();
        hudTimer.Interval = TimeSpan.FromMilliseconds(1800);
        hudTimer.Start();
    }

    void EndHud()
    {
        if (mode is not (Mode.Hud or Mode.Notice)) return;
        mode = Mode.Compact;
        Hud.Visibility = Visibility.Collapsed;
        Notice.Visibility = Visibility.Collapsed;
        FadeIn(Compact, 60);
        UpdateCompact();
    }

    void UpdateCompact()
    {
        bool playing = mediaInfo.HasSession && mediaInfo.IsPlaying;
        MiniArtBox.Visibility = playing && mediaInfo.Art != null ? Visibility.Visible : Visibility.Collapsed;
        MiniArt.ImageSource = mediaInfo.Art;
        MiniLeftText.Text = ClaudeOnNotch && callSince == null ? ClaudeSummary : callSince != null && Waiting == null ? (lastMicMute == true ? "Muted" : "Live") + "  " + callApp : WaitingOnLine && Waiting is AgentSession w1 ? (w1.Project.Length > 0 ? w1.Project : "Agent") + " needs you" : jobPercent != null && !focusRunning ? jobLabel : playing && settings.TitleInPill ? mediaInfo.Title : "";
        Bars.Visibility = playing && !focusRunning ? Visibility.Visible : Visibility.Collapsed;
        MiniRightText.Visibility = focusRunning || jobPercent != null || callSince != null ? Visibility.Visible : Visibility.Collapsed;
        MiniRightText.Text = focusRunning ? Fmt(focusLeft) : callSince != null ? CallClock : $"{jobPercent}%";
        MiniRightText.Foreground = focusBreak ? new SolidColorBrush(Color.FromRgb(0x7B, 0xD8, 0x8F)) : (Brush)FindResource("Accent");

        if (mode == Mode.Compact) ApplyShape();
    }

    // ------------------------------------------------------------------ timers

    void FastTick()
    {
        tick++;
        WatchPointer();
        DrawLine();
        AnimateWave();
        Pace();
        if (Bars.Visibility == Visibility.Visible && mode == Mode.Compact)
        {
            float peak = audio.Peak();
            for (int i = 0; i < bars.Length; i++)
            {
                double shape = i == 2 ? 1.0 : (i == 1 || i == 3 ? 0.8 : 0.6);
                double target = 3 + Math.Min(1, peak * 1.6) * 17 * shape * (0.45 + rng.NextDouble() * 0.55);
                barH[i] += (target - barH[i]) * 0.45;
                bars[i].Height = barH[i];
            }
        }
    }

    void CheckVolumeAndKeys()
    {
        var (v, m, ok) = audio.GetVolume();
        if (ok)
        {
            if (lastVol >= 0 && settings.ShowVolumeHud && (Math.Abs(v - lastVol) > 0.004 || m != lastMute))
            {
                bool silent = m || v < 0.005;
                ShowHud(silent ? "" : "", m ? "Muted" : "Volume", m ? 0 : v, m ? "" : $"{Math.Round(v * 100)}");
            }
            lastVol = v; lastMute = m;
        }
        bool caps = System.Windows.Forms.Control.IsKeyLocked(System.Windows.Forms.Keys.CapsLock);
        if (lastCaps.HasValue && caps != lastCaps && settings.ShowCapsHud)
            ShowHud("", caps ? "Caps Lock on" : "Caps Lock off", null, "");
        lastCaps = caps;
    }

    void SlowTick()
    {
        seconds++;
        if (focusRunning)
        {
            focusLeft -= TimeSpan.FromSeconds(1);
            if (focusLeft <= TimeSpan.Zero)
            {
                focusBreak = !focusBreak;
                focusLeft = TimeSpan.FromMinutes(focusBreak ? settings.BreakMinutes : settings.FocusMinutes);
                if (!settings.Quiet) SystemSounds.Asterisk.Play();
                Notify("\uE121", focusBreak ? "Focus done" : "Break over", focusBreak ? $"Take {settings.BreakMinutes} minutes" : "Back to it");
            }
            if (mode == Mode.Compact) MiniRightText.Text = Fmt(focusLeft);
        }

        if (mode == Mode.Expanded)
        {
            if (MediaPanel.Visibility == Visibility.Visible) UpdateProgress();
            if (TodayPanel.Visibility == Visibility.Visible) UpdateWidgets();
            if (ControlsPanel.Visibility == Visibility.Visible && seconds % 2 == 0) _ = RefreshControlsAsync();
        }

        if (seconds % 2 == 0) CheckCovered(); // Windows reports most changes; this catches full screen toggles
        if (seconds % 5 == 0) BringToFront();
        if (seconds % 3 == 0) CheckFullscreen();
        if (seconds % 10 == 0) { CheckVolumeAndKeys(); CheckMic(); } // also follows a change of output device
        ForgetStaleJob();
        CheckReminders();
        if (seconds % 2 == 0) CheckCall();
        if (seconds % 3 == 0) ScanClaude();
        if (callSince != null) { if (mode == Mode.Compact) UpdateCompact(); else if (mode == Mode.Expanded && currentTab == "calls") DrawCall(); }
        if (seconds % 2 == 0) UpdateStrip();
        if (seconds % 5 == 0) ForgetOldAgents();
        if (focusRunning && seconds % 1 == 0) App.Current.PokeDock();
        ClockTick();
        TickActivity();
        if (seconds % 5 == 0) KeepNotificationsRunning();
        if ((focusRunning || cdRunning) && seconds % 30 == 0) SaveTimers();
        if (resting) DrawLine();
        if (seconds % 60 == 0)
        {
            var cutoff = DateTime.Now.AddHours(-settings.ClipboardKeepHours);
            foreach (var old in clips.Where(c => !c.Pinned && c.When < cutoff).ToList()) clips.Remove(old);
        }
        if (seconds % 900 == 0) _ = LoadWeatherAsync();
    }

    void CheckFullscreen()
    {
        bool hide = false;
        if (settings.HideInFullscreen && Native.SHQueryUserNotificationState(out int st) == 0)
            hide = st == 2 || st == 3 || st == 4; // busy (fullscreen app), D3D fullscreen, presentation
        if (hide != hiddenForFullscreen)
        {
            hiddenForFullscreen = hide;
            Visibility = hide || !settings.IslandEnabled ? Visibility.Hidden : Visibility.Visible;
        }
    }

    // ------------------------------------------------------------------ media

    void OnMedia(MediaInfo info)
    {
        var key = info.Title + "|" + info.Artist;
        bool newTrack = info.IsPlaying && !string.IsNullOrEmpty(info.Title) && key != lastTrackKey && lastTrackKey != "";
        if (!string.IsNullOrEmpty(info.Title)) lastTrackKey = key;
        mediaInfo = info;
        Dispatcher.BeginInvoke(() => App.Current.PokeDock());
        UpdateMediaPanel();
        UpdateCompact();
        if (newTrack)
        {
            Remember("\uE8D6", info.Title, info.Artist, info.Art);
            if (settings.ShowTrackHud && mode is Mode.Compact or Mode.Notice) ShowNotice("\uE8D6", info.Title, info.Artist, info.Art);
        }
    }

    void UpdateMediaPanel()
    {
        var m = mediaInfo;
        MediaTitle.Text = m.HasSession ? (string.IsNullOrWhiteSpace(m.Title) ? "Unknown title" : m.Title) : "Nothing playing";
        MediaArtist.Text = m.HasSession ? m.Artist : "Play something in any media app";
        BigArt.ImageSource = m.Art;
        BigArtBox.Visibility = m.Art != null ? Visibility.Visible : Visibility.Collapsed;
        PlayGlyph.Text = m.IsPlaying ? "" : "";
        UpdateProgress();
    }

    void UpdateProgress()
    {
        var m = mediaInfo;
        double frac = 0;
        if (m.HasSession && m.Duration > TimeSpan.Zero)
        {
            var pos = m.LivePosition();
            frac = Math.Clamp(pos.TotalSeconds / m.Duration.TotalSeconds, 0, 1);
            PosText.Text = Fmt(pos);
            DurText.Text = "-" + Fmt(m.Duration - pos);
        }
        else { PosText.Text = " "; DurText.Text = ""; }
        DrawProgress(frac);
        SyncVolumeSliders();
    }

    bool syncingSliders;

    void SyncVolumeSliders()
    {
        var (v, m, ok) = audio.GetVolume();
        if (!ok) return;
        syncingSliders = true;
        MusicVol.Value = ControlVol.Value = m ? 0 : Math.Round(v * 100);
        syncingSliders = false;
        VolOut.Text = Math.Round(ControlVol.Value).ToString();
    }

    void Volume_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (VolOut != null) VolOut.Text = Math.Round(e.NewValue).ToString();
        if (!syncingSliders) audio.SetVolume((float)(e.NewValue / 100));
    }

    void Prev_Click(object s, RoutedEventArgs e) => media.Previous();
    void Next_Click(object s, RoutedEventArgs e) => media.Next();
    void Play_Click(object s, RoutedEventArgs e) => media.PlayPause();

    void Progress_MouseDown(object s, MouseButtonEventArgs e)
    {
        if (mediaInfo.Duration <= TimeSpan.Zero) return;
        double frac = e.GetPosition(ProgTrack).X / Math.Max(1, ProgTrack.ActualWidth);
        media.Seek(TimeSpan.FromSeconds(mediaInfo.Duration.TotalSeconds * Math.Clamp(frac, 0, 1)));
    }

    void Island_Wheel(object s, MouseWheelEventArgs e)
    {
        if (mode == Mode.Expanded) return;
        var (v, _, ok) = audio.GetVolume();
        if (!ok) return;
        audio.SetVolume(v + (e.Delta > 0 ? 0.02f : -0.02f));
        e.Handled = true;
    }

    // ------------------------------------------------------------------ tabs

    void SelectTab(string tab)
    {
        var rb = tab switch { "calls" => TabCalls, "agents" => TabAgents, "reminders" => TabReminders, "tools" => TabTools, "notes" => TabNotes, "controls" => TabControls, "shelf" => TabShelf, "clipboard" => TabClip, "today" => TabWidgets, "clock" => TabClock, _ => TabMedia };
        if (rb.IsChecked == true) Tab_Checked(rb, new RoutedEventArgs());
        else rb.IsChecked = true;
    }

    void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (WidgetsPanel == null) return; // during InitializeComponent
        string tab = sender == TabCalls ? "calls" : sender == TabAgents ? "agents" : sender == TabReminders ? "reminders" : sender == TabTools ? "tools" : sender == TabNotes ? "notes" : sender == TabControls ? "controls" : sender == TabShelf ? "shelf" : sender == TabClip ? "clipboard" : sender == TabWidgets ? "today" : sender == TabClock ? "clock" : "media";
        currentTab = tab;
        MediaPanel.Visibility = tab == "media" ? Visibility.Visible : Visibility.Collapsed;
        ShelfPanel.Visibility = tab == "shelf" ? Visibility.Visible : Visibility.Collapsed;
        ClipPanel.Visibility = tab == "clipboard" ? Visibility.Visible : Visibility.Collapsed;
        TodayPanel.Visibility = tab == "today" ? Visibility.Visible : Visibility.Collapsed;
        ClockPanel.Visibility = tab == "clock" ? Visibility.Visible : Visibility.Collapsed;
        if (tab == "clock") DrawClock();
        CallsPanel.Visibility = tab == "calls" ? Visibility.Visible : Visibility.Collapsed;
        if (tab == "calls" && !selfTest) DrawCall();
        AgentsPanel.Visibility = tab == "agents" ? Visibility.Visible : Visibility.Collapsed;
        RemindersPanel.Visibility = tab == "reminders" ? Visibility.Visible : Visibility.Collapsed;
        if (tab == "agents") { DrawAgents(); TabAgents.Tag = null; }
        if (tab == "reminders") DrawReminders();
        ToolsPanel.Visibility = tab == "tools" ? Visibility.Visible : Visibility.Collapsed;
        NotesPanel.Visibility = tab == "notes" ? Visibility.Visible : Visibility.Collapsed;
        if (tab == "notes" && mode == Mode.Expanded) TabNotes.Tag = null;
        ControlsPanel.Visibility = tab == "controls" ? Visibility.Visible : Visibility.Collapsed;
        if (tab == "controls" && !selfTest) _ = RefreshControlsAsync();
        if (tab == "today") UpdateWidgets();
        if (tab == "media") UpdateProgress();
        if (mode == Mode.Expanded) ApplyShape(300);
        settings.LastTab = tab;
    }

    void Gear_Click(object s, RoutedEventArgs e)
    {
        Collapse();
        App.Current.ShowSettings();
    }

    void ShelfClear_Click(object s, RoutedEventArgs e)
    {
        var picked = shelf.Where(x => x.Selected).ToList();
        if (picked.Count == 0) shelf.Clear();
        else picked.ForEach(x => shelf.Remove(x));
        UpdateShelfHead();
        SaveState();
    }
    void ClipClear_Click(object s, RoutedEventArgs e) { foreach (var c in clips.Where(c => !c.Pinned).ToList()) clips.Remove(c); }
    void UpdateClipHead() => ClipHead.Text = $"{clips.Count} kept for {settings.ClipboardKeepHours} hours · pinned ones stay";

    void ClipScroll_Wheel(object s, MouseWheelEventArgs e)
    {
        ClipScroll.ScrollToHorizontalOffset(ClipScroll.HorizontalOffset - e.Delta * 0.6);
        e.Handled = true;
    }

    // ------------------------------------------------------------------ shelf

    void Island_DragOver(object s, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.None; e.Handled = true; return; }
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        leaveTimer.Stop();
        if (!dragOut) Expand("shelf");
    }

    void Island_Drop(object s, DragEventArgs e)
    {
        if (dragOut || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        foreach (var f in files)
            if (!shelf.Any(x => string.Equals(x.Path, f, StringComparison.OrdinalIgnoreCase))) shelf.Add(new ShelfItem(f));
        SaveState();
        ShelfScroll.ScrollToRightEnd();
    }

    void ShelfTile_MouseDown(object s, MouseButtonEventArgs e)
    {
        dragStart = e.GetPosition(this);
        if (e.ClickCount == 2 && (s as FrameworkElement)?.Tag is ShelfItem it)
        {
            try { Process.Start(new ProcessStartInfo(it.Path) { UseShellExecute = true }); } catch { }
        }
    }

    void ShelfTile_MouseMove(object s, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || dragOut) return;
        if ((e.GetPosition(this) - dragStart).Length < 6) return;
        if ((s as FrameworkElement)?.Tag is not ShelfItem it) return;
        dragOut = true;
        try { DragDrop.DoDragDrop((DependencyObject)s, new DataObject(DataFormats.FileDrop, DragSet(it)), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); }
        finally
        {
            dragOut = false;
            if (!Island.IsMouseOver) leaveTimer.Start();
        }
    }

    void ShelfRemove_Click(object s, RoutedEventArgs e)
    {
        if ((s as FrameworkElement)?.Tag is ShelfItem it) { shelf.Remove(it); SaveState(); }
        e.Handled = true;
    }

    void ShelfScroll_Wheel(object s, MouseWheelEventArgs e)
    {
        ShelfScroll.ScrollToHorizontalOffset(ShelfScroll.HorizontalOffset - e.Delta * 0.6);
        e.Handled = true;
    }

    // ------------------------------------------------------------------ clipboard

    void OnClipboard()
    {
        if (ignoreNextClip) { ignoreNextClip = false; return; }
        if (TryTakeCapture()) return;
        try
        {
            // Respect password managers and apps that opt out of clipboard history.
            if (Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing")) return;
            if (Clipboard.ContainsData("CanIncludeInClipboardHistory") &&
                Clipboard.GetData("CanIncludeInClipboardHistory") is MemoryStream ms && ms.Length >= 4 && ms.ToArray()[0] == 0) return;

            ClipItem? item = null;
            if (Clipboard.ContainsText())
            {
                var t = Clipboard.GetText();
                if (!string.IsNullOrWhiteSpace(t)) item = new ClipItem { Kind = "text", Text = t };
            }
            else if (Clipboard.ContainsFileDropList())
            {
                var f = Clipboard.GetFileDropList().Cast<string>().ToArray();
                item = new ClipItem { Kind = "files", Files = f, Text = string.Join(", ", f.Select(Path.GetFileName)) };
            }
            else if (Clipboard.ContainsImage())
            {
                var img = Clipboard.GetImage();
                if (img != null) { img.Freeze(); item = new ClipItem { Kind = "image", Image = img, Text = $"Image  {img.PixelWidth} × {img.PixelHeight}" }; }
            }
            if (item == null) return;
            AddClip(item);
        }
        catch { /* clipboard busy; the next change will come through */ }
    }

    void AddClip(ClipItem item)
    {
        var dup = clips.FirstOrDefault(c => c.Kind == item.Kind && c.Text == item.Text);
        if (dup != null) clips.Remove(dup);
        if (dup?.Pinned == true) item.Pinned = true;
        clips.Insert(0, item);
        TrimClips();
    }

    void ClipItem_Click(object s, MouseButtonEventArgs e)
    {
        if ((s as FrameworkElement)?.Tag is not ClipItem it) return;
        try
        {
            ignoreNextClip = true;
            if (it.Kind == "files")
            {
                var sc = new System.Collections.Specialized.StringCollection();
                sc.AddRange(it.Files);
                Clipboard.SetFileDropList(sc);
            }
            else if (it.Kind == "image" && it.Image != null) Clipboard.SetImage(it.Image);
            else Clipboard.SetText(it.Text);
            clips.Remove(it);
            clips.Insert(0, it);
            Collapse();
            ShowHud("", "Copied", null, "");
        }
        catch { ignoreNextClip = false; }
    }

    // ------------------------------------------------------------------ today widgets

    void UpdateWidgets()
    {
        var now = DateTime.Now;
        WdWeek.Text = now.ToString("dddd").ToUpperInvariant();
        WdDay.Text = now.Day.ToString();
        WdMonth.Text = now.ToString("MMMM yyyy");
        WdTime.Text = now.ToString("HH:mm");
        WdAway.Text = SecondClock();
        WxCity.Text = settings.WeatherCity.ToUpperInvariant();

        FocusLabel.Text = focusBreak ? "BREAK" : "FOCUS";
        FocusTime.Text = Fmt(focusLeft);
        FocusStartBtn.Content = focusRunning ? "Pause" : "Start";

        if (seconds % 2 == 0 || mode != Mode.Expanded)
        {
            int cpu = stats.Cpu(), ram = stats.Ram();
            CpuText.Text = $"{cpu}%"; CpuScale.ScaleX = cpu / 100.0;
            RamText.Text = $"{ram}%"; RamScale.ScaleX = ram / 100.0;
            var (pct, ac) = stats.Battery();
            BatText.Text = pct.HasValue ? $"{pct}%{(ac ? " ⚡" : "")}" : "AC";
            BatScale.ScaleX = (pct ?? 100) / 100.0;
        }
    }

    async Task LoadWeatherAsync()
    {
        var w = await Weather.GetAsync(settings.WeatherLat, settings.WeatherLon);
        if (w == null) { WxDesc.Text = "Offline"; return; }
        var (text, glyph) = Weather.Describe(w.Code);
        WxTemp.Text = $"{Math.Round(w.Temp)}°";
        WxGlyph.Text = glyph;
        WxDesc.Text = text;
        WxRange.Text = $"H {Math.Round(w.Max)}°  ·  L {Math.Round(w.Min)}°";
    }

    void ShowBatteryHud()
    {
        if (!settings.ShowBatteryHud) return;
        var (pct, ac) = stats.Battery();
        if (!pct.HasValue) return;
        ShowHud(ac ? "" : "", ac ? "Charging" : "On battery", pct.Value / 100.0, $"{pct}%");
    }

    // ------------------------------------------------------------------ focus timer

    void ToggleFocus()
    {
        focusRunning = !focusRunning;
        TimerChanged();
        if (mode == Mode.Hud) EndHud();
        ShowHud("", focusRunning ? (focusBreak ? "Break running" : "Focus started") : "Timer paused", null, Fmt(focusLeft));
    }

    void FocusStart_Click(object s, RoutedEventArgs e)
    {
        focusRunning = !focusRunning;
        TimerChanged();
    }

    void FocusReset_Click(object s, RoutedEventArgs e)
    {
        focusRunning = false;
        focusBreak = false;
        focusLeft = TimeSpan.FromMinutes(settings.FocusMinutes);
        TimerChanged();
    }

    static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

}
