using System.Text.Json;

namespace MonnyNotch;

/// <summary>Everything the user can tune. Saved as JSON in %APPDATA%\MonnyNotch\settings.json.</summary>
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
    public bool FocusOnTop { get; set; } = true; // a running timer shows its time in a small pill at the top
    public bool DockEnabled { get; set; } = true;
    public List<DockPin>? DockPins { get; set; }
    public bool Quiet { get; set; }
    public bool IslandEnabled { get; set; } = true;
    public bool NotchShape { get; set; }
    public double IslandScale { get; set; } = 1;
    public bool Glass { get; set; } = true;
    public string Theme { get; set; } = "Glass";
    public bool FrostedGlass { get; set; } = true;
    public double GlassOpacity { get; set; } = 0.55; // how dense the glass is
    public bool IslandAllScreens { get; set; } = true;
    public bool ClaudeSessionsEnabled { get; set; } = true;
    public string PlayerWave { get; set; } = "Wave";
    public string DockHide { get; set; } = "Covered"; // Covered | Always | Never
    public string ClaudeFollow { get; set; } = "Dock"; // Both | Notch | Dock | Off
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
    public bool HideTaskbar { get; set; }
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
    public string CaptureFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "MonnyNotch");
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

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonnyNotch");
    public static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
                if (string.Equals(s.Accent, "#F2A93A", StringComparison.OrdinalIgnoreCase)) s.Accent = "#D4AF37"; // the 0.1 default
                return s;
            }
        }
        catch { }
        return new Settings();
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
