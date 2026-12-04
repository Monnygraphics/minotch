using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MonnyNotch;

public sealed record ClaudeSession(string Id, int Pid, string Title, string Folder, string State, string Detail, long Started, string HostId = "");

/// <summary>
/// Running Claude Code sessions, found without any setup. This carries over the separate Claude Session Widget:
/// it only reads ~/.claude/sessions and the session transcripts, and never the key files beside them.
/// </summary>
internal sealed class ClaudeSessions
{
    static readonly Regex TitleRx = new("\"customTitle\":\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);
    readonly string home = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
    readonly Dictionary<string, string> transcripts = new(), titles = new();
    readonly Dictionary<string, (long stamp, bool waiting)> waitingCache = new();

    public List<ClaudeSession> Read()
    {
        var list = new List<ClaudeSession>();
        var dir = System.IO.Path.Combine(home, "sessions");
        if (!Directory.Exists(dir)) return list;
        foreach (var file in Directory.GetFiles(dir, "*.json"))
        {
            try { if (ReadOne(file) is ClaudeSession s) list.Add(s); }
            catch { } // half-written or just removed; the next look picks it up
        }
        return list.OrderBy(s => s.State == "needs" ? 0 : s.State == "working" ? 1 : 2).ThenByDescending(s => s.Started).ToList();
    }

    ClaudeSession? ReadOne(string file)
    {
        using var doc = JsonDocument.Parse(Tail(file, 1024 * 1024));
        var o = doc.RootElement;
        string Text(string key) => o.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        if (!o.TryGetProperty("pid", out var p) || !p.TryGetInt32(out int pid)) return null;
        var id = Text("sessionId");
        if (id.Length == 0 || !IsClaude(pid)) return null;
        var cwd = Text("cwd");
        var folder = System.IO.Path.GetFileName(cwd.TrimEnd('\\', '/'));
        if (folder.Length == 0) folder = cwd;
        long started = o.TryGetProperty("startedAt", out var st) && st.TryGetInt64(out var n) ? n : 0;

        var transcript = Find(id);
        var updated = File.GetLastWriteTimeUtc(transcript ?? file);
        double age = Math.Max(0, (DateTime.UtcNow - updated).TotalSeconds);
        var title = Text("name");
        if (title.Length == 0 && transcript != null) title = Title(id, transcript);
        if (title.Length == 0) title = folder;

        var status = Text("status");
        bool busy = status == "busy" || (status.Length == 0 && age < 12);
        // Best guess, as before: idle with a tool call that has no result yet means it is waiting for an answer.
        bool waiting = transcript != null && !busy && age > 5 && Waiting(id, transcript, updated.Ticks);
        var state = waiting ? "needs" : busy ? "working" : "done";
        var detail = waiting ? "Waiting for you" : busy ? "Working" : "Idle, " + Ago(age);
        return new ClaudeSession(id, pid, title, folder, state, detail, started, Text("hostSessionId")); // hostSessionId: the Claude app's own id for it
    }

    static bool IsClaude(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.ProcessName.StartsWith("claude", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    string? Find(string id)
    {
        if (transcripts.TryGetValue(id, out var path) && File.Exists(path)) return path;
        var projects = System.IO.Path.Combine(home, "projects");
        if (!Directory.Exists(projects)) return null;
        foreach (var dir in Directory.GetDirectories(projects))
        {
            path = System.IO.Path.Combine(dir, id + ".jsonl");
            if (File.Exists(path)) return transcripts[id] = path;
        }
        return null;
    }

    string Title(string id, string path)
    {
        var found = TitleRx.Matches(Tail(path, 256 * 1024));
        if (found.Count == 0 && titles.TryGetValue(id, out var known)) return known;
        if (found.Count == 0) found = TitleRx.Matches(Tail(path, 8 * 1024 * 1024));
        var title = found.Count > 0 ? JsonSerializer.Deserialize<string>("\"" + found[^1].Groups[1].Value + "\"") ?? "" : "";
        return titles[id] = title;
    }

    bool Waiting(string id, string path, long stamp)
    {
        if (waitingCache.TryGetValue(id, out var hit) && hit.stamp == stamp) return hit.waiting;
        bool result = false;
        var lines = Tail(path, 1024 * 1024).Split('\n');
        for (int i = lines.Length - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (!line.Contains("\"type\":\"assistant\"") && !line.Contains("\"type\":\"user\"")) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var type = doc.RootElement.TryGetProperty("type", out var t) ? t.GetString() : "";
                if (type == "user") break;
                if (type != "assistant") continue;
                result = doc.RootElement.TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.Array
                         && c.EnumerateArray().Any(b => b.TryGetProperty("type", out var bt) && bt.GetString() == "tool_use");
                break;
            }
            catch (JsonException) { } // the first line of the tail may be cut
        }
        waitingCache[id] = (stamp, result);
        return result;
    }

    static string Tail(string path, int bytes)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        fs.Seek(Math.Max(0, fs.Length - bytes), SeekOrigin.Begin);
        using var reader = new StreamReader(fs, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    static string Ago(double s) => s < 60 ? "just now" : s < 3600 ? $"{(int)(s / 60)}m ago" : s < 86400 ? $"{(int)(s / 3600)}h ago" : $"{(int)(s / 86400)}d ago";

    static IntPtr claudeWindow;

    /// <summary>True when the Claude desktop app is open but minimised.</summary>
    public static bool DesktopMinimized()
    {
        if (claudeWindow == IntPtr.Zero || !IsWindow(claudeWindow))
        {
            claudeWindow = IntPtr.Zero;
            foreach (var p in Process.GetProcessesByName("claude"))
                using (p) if (claudeWindow == IntPtr.Zero) claudeWindow = p.MainWindowHandle;
        }
        return claudeWindow != IntPtr.Zero && Native.IsIconic(claudeWindow);
    }

    /// <summary>True when the Claude desktop app is the window in front.</summary>
    public static bool DesktopFocused()
    {
        DesktopMinimized();
        return claudeWindow != IntPtr.Zero && Native.GetForegroundWindow() == claudeWindow;
    }

    /// <summary>True while the Claude desktop app has a window, minimised or not. Closed to the tray counts as closed.</summary>
    public static bool DesktopOpen()
    {
        DesktopMinimized(); // finds the window if we have not yet
        return claudeWindow != IntPtr.Zero && Native.IsWindowVisible(claudeWindow);
    }

    static readonly Regex HostIdRx = new("^local_[A-Za-z0-9-]{1,64}$", RegexOptions.Compiled);

    /// <summary>Opens that exact session in the Claude desktop app through its claude://code/continue link.</summary>
    public static bool OpenInApp(string hostId)
    {
        if (!HostIdRx.IsMatch(hostId)) return false;
        try
        {
            Process.Start(new ProcessStartInfo("claude://code/continue?session=" + hostId) { UseShellExecute = true })?.Dispose();
            if (claudeWindow != IntPtr.Zero && IsWindow(claudeWindow)) AppWindows.Toggle(claudeWindow, false);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Bring forward the window the session lives in: walk up to the first parent that has one.</summary>
    public static bool Focus(int pid)
    {
        for (int depth = 0; depth < 12 && pid > 0; depth++)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) break;
                if (p.MainWindowHandle != IntPtr.Zero) { AppWindows.Toggle(p.MainWindowHandle, false); return true; }
                var info = new Basic();
                if (NtQueryInformationProcess(p.Handle, 0, ref info, Marshal.SizeOf<Basic>(), out _) != 0) break;
                pid = (int)info.Parent;
            }
            catch { break; }
        }
        return false;
    }

    [StructLayout(LayoutKind.Sequential)] struct Basic { public IntPtr Exit, Peb, Affinity, Priority, Id, Parent; }
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process, int infoClass, ref Basic info, int size, out int returned);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
}
