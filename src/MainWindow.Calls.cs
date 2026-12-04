using System.Diagnostics;
using System.Media;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace MonnyNotch;

/// <summary>
/// Calls: one big mute, how long the microphone has been in use and by whom (read from Windows' own privacy
/// record), the devices in use, a level meter and a camera check.
/// </summary>
public partial class MainWindow
{
    DateTime? callSince;
    string callApp = "";

    /// <summary>The app using the microphone right now, or null. Windows writes stop time 0 while it is in use.</summary>
    internal static string? DeviceUser(string capability)
    {
        const string root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(root + capability);
            if (key == null) return null;
            string? Look(RegistryKey parent)
            {
                foreach (var name in parent.GetSubKeyNames())
                {
                    using var app = parent.OpenSubKey(name);
                    if (app == null) continue;
                    if (name == "NonPackaged") { if (Look(app) is string inner) return inner; continue; }
                    if (app.GetValue("LastUsedTimeStop") is long stop && stop == 0 && app.GetValue("LastUsedTimeStart") is long start && start > 0)
                    {
                        var path = name.Replace('#', '\\');
                        return path.Contains('\\') ? System.IO.Path.GetFileNameWithoutExtension(path) : path.Split('_')[0].Split('.').Last();
                    }
                }
                return null;
            }
            return Look(key);
        }
        catch { return null; }
    }

    /// <summary>Every two seconds: notice a call starting or ending.</summary>
    void CheckCall()
    {
        var who = DeviceUser("microphone");
        if (who != null && callSince == null)
        {
            callSince = DateTime.Now;
            callApp = who;
            Remember(MicOnGlyph, "Microphone in use", who);
            if (mode == Mode.Compact) UpdateCompact();
        }
        else if (who == null && callSince != null)
        {
            callSince = null;
            if (mode == Mode.Compact) UpdateCompact();
        }
        if (mode == Mode.Expanded && currentTab == "calls") DrawCall();
    }

    string CallClock => callSince is DateTime since ? Fmt(DateTime.Now - since) : "0:00";

    void DrawCall()
    {
        var (_, muted, ok) = mic.GetVolume();
        var red = (Brush)FindResource("Alert");
        CallMute.Background = !ok ? (Brush)FindResource("Card2") : muted ? red : new SolidColorBrush(Color.FromRgb(0x2F, 0xA3, 0x5A));
        CallMuteIcon.Text = muted ? MicOffGlyph : MicOnGlyph;
        CallMuteText.Text = !ok ? "No microphone" : muted ? "Muted. Click to talk" : "Live. Click to mute";
        CallTime.Text = CallClock;
        var camera = DeviceUser("webcam");
        CallState.Text = callSince != null ? "In use by " + callApp + (camera != null ? ", camera on" : "") : camera != null ? "Camera on: " + camera : "Microphone is not in use";
        CallOutput.Text = audio.DeviceName() ?? "No output";
        CallInput.Text = mic.DeviceName() ?? "No microphone";
        CallLevel.ScaleX = ok && !muted ? Math.Min(1, mic.Peak() * 2.5) : 0;
    }

    void CallMute_Click(object s, RoutedEventArgs e) { mic.ToggleMute(); DrawCall(); }
    void CallTest_Click(object s, RoutedEventArgs e) => SystemSounds.Asterisk.Play();
    void CallSound_Click(object s, RoutedEventArgs e) => OpenShell("ms-settings:sound");
    void CallCamera_Click(object s, RoutedEventArgs e) => OpenShell("microsoft.windows.camera:");

    void OpenShell(string target)
    {
        Collapse();
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
    }

    void ToggleMic()
    {
        mic.ToggleMute();
        var (_, muted, ok) = mic.GetVolume();
        if (!ok) return;
        lastMicMute = muted;
        ShowMicHud(muted);
        if (mode == Mode.Expanded && currentTab == "calls") DrawCall();
    }
}
