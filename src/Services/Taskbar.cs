using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MonnyNotch;

/// <summary>
/// Hides the Windows taskbar while MonnyNotch runs, and always gives it back: on quit, from a small second
/// process if MonnyNotch is killed or crashes, at the next start after a power cut, and from a panic key.
/// What it was like before is written to disk first.
/// </summary>
internal static class Taskbar
{
    sealed class Before { public int State { get; set; } }

    static string StateFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Settings.FilePath)!, "taskbar-before.json");
    public static bool HiddenByUs { get; private set; }
    static int ownState;

    static List<IntPtr> Bars()
    {
        var found = new List<IntPtr>();
        var main = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
        if (main != IntPtr.Zero) found.Add(main);
        for (var h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_SecondaryTrayWnd", null); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null))
            found.Add(h);
        return found;
    }

    public static bool Visible => Bars().Any(Native.IsWindowVisible);

    /// <summary>False when the taskbar was already hidden by something else, which we then leave alone.</summary>
    public static bool Hide()
    {
        if (HiddenByUs) return true;
        var bars = Bars();
        if (bars.Count == 0) return false;
        if (!bars.Any(Native.IsWindowVisible) && Process.GetProcessesByName("NotchPixel").Length > 0) return false;
        var data = Data();
        int state = (int)SHAppBarMessage(4, ref data); // get state
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(StateFile)!);
        File.WriteAllText(StateFile, JsonSerializer.Serialize(new Before { State = state }));
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--guard {Environment.ProcessId} {state}") { UseShellExecute = false }); }
        catch { File.Delete(StateFile); return false; } // no guard, no hiding
        HiddenByUs = true;
        ownState = state;
        data.lParam = (IntPtr)(state | 1); // auto-hide, so windows may use the whole screen
        SHAppBarMessage(10, ref data);
        Keep();
        return true;
    }

    /// <summary>Explorer brings the bar back now and then; put it away again.</summary>
    public static void Keep()
    {
        if (!HiddenByUs) return;
        if (!File.Exists(StateFile)) try { File.WriteAllText(StateFile, JsonSerializer.Serialize(new Before { State = ownState })); } catch { }
        foreach (var h in Bars()) if (Native.IsWindowVisible(h)) ShowWindow(h, 0);
    }

    /// <summary>Puts the taskbar back as it was. Safe to call at any time; does nothing if we never hid it.</summary>
    public static void Restore()
    {
        bool ours = HiddenByUs;
        HiddenByUs = false;
        if (!ours && !File.Exists(StateFile)) return;
        int state = ownState;
        try { state = JsonSerializer.Deserialize<Before>(File.ReadAllText(StateFile))?.State ?? 0; } catch { }
        var data = Data();
        data.lParam = (IntPtr)state;
        SHAppBarMessage(10, ref data);
        foreach (var h in Bars()) ShowWindow(h, 5);
        try { File.Delete(StateFile); } catch { }
    }

    /// <summary>The guard process: wait for MonnyNotch to end, however it ends, then restore.</summary>
    public static void Guard(int pid, int state)
    {
        try { Process.GetProcessById(pid).WaitForExit(); } catch { }
        // A newer MonnyNotch may already have taken over; then the taskbar is its business.
        if (Process.GetProcessesByName("MonnyNotch").Any(p => p.Id != Environment.ProcessId && p.StartTime > Process.GetCurrentProcess().StartTime.AddSeconds(1))) return;
        ownState = state;
        HiddenByUs = true; // so it is restored even if the note on disk has gone
        Restore();
    }

    static AppBarData Data() => new() { cbSize = Marshal.SizeOf<AppBarData>(), hWnd = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) };

    [StructLayout(LayoutKind.Sequential)]
    struct AppBarData { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage, uEdge; public Native.RECT rc; public IntPtr lParam; }

    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
}
