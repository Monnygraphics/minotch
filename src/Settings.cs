using System.Text.Json;

namespace MonnyNotch;

/// <summary>Everything the user can tune. Saved as JSON in %APPDATA%\MiNotch\settings.json.</summary>
public sealed class Settings
{
    public string Accent { get; set; } = "#D4AF37";
    public string WeatherCity { get; set; } = "Nairobi";
    public double WeatherLat { get; set; } = -1.2864;
    public double WeatherLon { get; set; } = 36.8172;
    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    public bool HideInFullscreen { get; set; }
    public bool SlimWhenCovered { get; set; } = true;
    public bool HiddenUntilHover { get; set; }
    public bool RestAsLine { get; set; } = true;
    public bool FocusOnTop { get; set; } = true; // the activity pill: a running timer and the Claude light, small, at the top
    public string TimerStyle { get; set; } = "Digits"; // Digits | Hourglass | Both
    // Timers carry on across a restart.
    public bool FocusRunning { get; set; }
    public bool FocusBreakNow { get; set; }
    public double FocusLeftSeconds { get; set; }
    public bool CountdownRunning { get; set; }
    public double CountdownLeftSeconds { get; set; }
    public double CountdownTotalSeconds { get; set; }
    public DateTime? TimersSavedAt { get; set; }
    public int? Version { get; set; }
    public bool DockEnabled { get; set; } = true;
    public List<DockPin>? DockPins { get; set; }
    public bool Quiet { get; set; }
    public bool IslandEnabled { get; set; } = true;
    public bool NotchShape { get; set; }
    public double IslandScale { get; set; } = 1;
    public double OpenScale { get; set; } = 0.88; // the open card, 12% under its design size
    public bool Glass { get; set; } = true;
    public string Theme { get; set; } = "Glass";
    public bool FrostedGlass { get; set; } = true;
    public double GlassOpacity { get; set; } = 0.55; // how dense the glass is
    public bool IslandAllScreens { get; set; } = true;
    public bool ClaudeSessionsEnabled { get; set; } = true;
    public string PlayerWave { get; set; } = "Wave";
    public string DockHide { get; set; } = "Covered"; // Covered | Always | Never
    public bool DockIdleHide { get; set; } = true; // also hide every dock after a minute without input
    public string ClaudeFollow { get; set; } = "Both"; // Both | Notch | Dock | Off
    public string MicKey { get; set; } = "Ctrl+Alt+M";
    public string StripKey { get; set; } = "Ctrl+Alt+G";
    public string GameStripMode { get; set; } = "Off"; // Off | FullScreen | Always
    public string SecondZone { get; set; } = "GMT Standard Time";
    public string SecondZoneName { get; set; } = "London";
    public List<string> PinnedWidgets { get; set; } = new();
    public Dictionary<string, double[]> WidgetPlaces { get; set; } = new();
    public List<string> LauncherApps { get; set; } = new();
    public bool HighContrast { get; set; }
    public bool ReduceMotion { get; set; }
    public double DockIconSize { get; set; } = 22;
    public bool DockAllScreens { get; set; } = true;
    public bool DockPreviews { get; set; } = true;
    public bool DockSwell { get; set; } = true;
    public bool SearchEnabled { get; set; } = true;
    public bool HideTaskbar { get; set; } = true; // with the dock on; it always comes back on quit or crash
    public bool LocalApiEnabled { get; set; }
    public string LocalApiKey { get; set; } = "";
    public string OpenKey { get; set; } = "Ctrl+Alt+`";
    public string PlayKey { get; set; } = "Ctrl+Alt+Space";
    public string FocusKey { get; set; } = "Ctrl+Alt+F";
    public string SearchHotkeyText { get; set; } = "Ctrl+Space";
    public bool DockPlayer { get; set; } = true;
    public int NoticeSeconds { get; set; } = 3;
    public List<string> HiddenTabs { get; set; } = new();
    public bool ShowMicHud { get; set; } = true;
    public string CaptureFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "MiNotch");
    public bool ShowVolumeHud { get; set; } = true;
    public bool ShowCapsHud { get; set; } = true;
    public bool ShowBatteryHud { get; set; } = true;
    public bool ShowTrackHud { get; set; } = true;
    public bool MirrorNotifications { get; set; } = true; // read other apps' notifications into the Notifications tab
    public bool ShowAppNotices { get; set; } = true; // and pop them up on the island
    public bool TitleInPill { get; set; }
    public int ClipboardHistorySize { get; set; } = 12;
    public int ClipboardKeepHours { get; set; } = 10;
    public int HoverDelayMs { get; set; } = 150;
    public string LastTab { get; set; } = "media";
    public List<string> ShelfFiles { get; set; } = new();

    const int CurrentVersion = 2;
    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MiNotch");
    static string OldDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonnyNotch");

    /// <summary>
    /// MiNotch was called MonnyNotch before 0.9: bring its settings and reminders across. A file the old
    /// version saved later (it may have run on after the new folder appeared) wins over the copy here.
    /// The taskbar note belongs to the copy that wrote it and is left alone.
    /// </summary>
    static void MoveFromOldName()
    {
        try
        {
            if (!Directory.Exists(OldDir)) return;
            Directory.CreateDirectory(Dir);
            foreach (var file in Directory.GetFiles(OldDir))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith("taskbar", StringComparison.OrdinalIgnoreCase)) continue;
                var target = Path.Combine(Dir, name);
                if (!File.Exists(target) || File.GetLastWriteTimeUtc(file) > File.GetLastWriteTimeUtc(target)) File.Copy(file, target, true);
            }
        }
        catch { }
    }
    public static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            MoveFromOldName();
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
                if (string.Equals(s.Accent, "#F2A93A", StringComparison.OrdinalIgnoreCase)) s.Accent = "#D4AF37"; // the 0.1 default
                if (s.Version is null or < 2)
                {
                    // 0.9: the dock replaces the taskbar instead of sitting on top of it, and Claude shows at the top too.
                    if (s.DockEnabled) s.HideTaskbar = true;
                    if (s.ClaudeFollow == "Dock") s.ClaudeFollow = "Both";
                }
                s.Version = CurrentVersion;
                return s;
            }
        }
        catch { }
        return new Settings { Version = CurrentVersion };
    }

    public void OpenFile()
    {
        Save();
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(FilePath) { UseShellExecute = true }); } catch { }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
