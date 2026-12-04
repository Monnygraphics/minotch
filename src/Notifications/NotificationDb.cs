using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace MonnyNotch.Notifications;

public sealed class WinNotification
{
    public string AppId { get; init; } = "";
    public string AppName { get; init; } = "";
    public string Title { get; init; } = "";
    public string Body { get; init; } = "";
    public uint Id { get; init; }
    public DateTimeOffset ArrivedAt { get; init; }
}

/// <summary>
/// Reads other apps' notifications from the list Windows keeps for the signed-in person
/// (%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db). Read-only, through the SQLite
/// that ships inside Windows (winsqlite3.dll), so it needs no package, certificate or Developer Mode.
/// Nothing is written back and nothing leaves the PC.
/// </summary>
public sealed class NotificationDb : IDisposable
{
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications", "wpndatabase.db");

    public static bool Available => File.Exists(FilePath);

    public event Action<WinNotification>? Added;

    long lastId = -1;
    FileSystemWatcher? watcher;
    System.Threading.Timer? debounce, backstop;
    readonly object gate = new();
    readonly Dictionary<string, string> names = new();

    /// <summary>Starts watching. Notifications already on the list are returned once, newest first, up to <paramref name="backlog"/>.</summary>
    public List<WinNotification> Start(int backlog = 24)
    {
        var first = Read(-1, backlog);
        lastId = first.Count > 0 ? first.Max(n => (long)n.Id) : MaxId();
        var dir = Path.GetDirectoryName(FilePath)!;
        watcher = new FileSystemWatcher(dir, "wpndatabase.db*") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
        watcher.Changed += (_, _) => debounce?.Change(400, Timeout.Infinite);
        debounce = new System.Threading.Timer(_ => Poll(), null, Timeout.Infinite, Timeout.Infinite);
        watcher.EnableRaisingEvents = true;
        // File change events can be missed (Windows writes through a memory map), so look every few seconds too.
        backstop = new System.Threading.Timer(_ => Poll(), null, 4000, 4000);
        return first;
    }

    void Poll()
    {
        if (!Monitor.TryEnter(gate)) return;
        try { PollLocked(); } finally { Monitor.Exit(gate); }
    }

    void PollLocked()
    {
        lock (gate)
        {
            List<WinNotification> fresh;
            try { fresh = Read(lastId, 20); } catch { return; }
            if (fresh.Count == 0) return;
            lastId = Math.Max(lastId, fresh.Max(n => (long)n.Id));
            foreach (var n in fresh.OrderBy(n => n.Id)) Added?.Invoke(n);
        }
    }

    long MaxId()
    {
        long max = 0;
        Query("SELECT MAX(Id) FROM Notification", s => max = sqlite3_column_int64(s, 0));
        return max;
    }

    /// <summary>Toasts newer than <paramref name="afterId"/>, newest first.</summary>
    public List<WinNotification> Read(long afterId, int limit)
    {
        var list = new List<WinNotification>();
        Query("SELECT n.Id, h.PrimaryId, n.ArrivalTime, n.Payload FROM Notification n " +
              "JOIN NotificationHandler h ON h.RecordId = n.HandlerId " +
              $"WHERE n.Type = 'toast' AND n.Id > {afterId} ORDER BY n.Id DESC LIMIT {limit}", s =>
        {
            long id = sqlite3_column_int64(s, 0);
            string app = Text(s, 1);
            long filetime = sqlite3_column_int64(s, 2);
            int len = sqlite3_column_bytes(s, 3);
            string xml = len > 0 ? Marshal.PtrToStringUTF8(sqlite3_column_blob(s, 3), len) : "";
            var (title, body) = ParseToast(xml);
            if (title.Length == 0 && body.Length == 0) return;
            DateTimeOffset when;
            try { when = filetime > 0 ? DateTimeOffset.FromFileTime(filetime) : DateTimeOffset.Now; } catch { when = DateTimeOffset.Now; }
            list.Add(new WinNotification { Id = (uint)id, AppId = app, AppName = AppName(app), Title = title, Body = body, ArrivedAt = when });
        });
        return list;
    }

    static (string title, string body) ParseToast(string xml)
    {
        try
        {
            var doc = XDocument.Parse(xml.TrimEnd('\0'));
            var binding = doc.Descendants("binding").FirstOrDefault();
            var texts = (binding ?? doc.Root!).Descendants("text")
                .Where(t => t.Attribute("placement")?.Value != "attribution")
                .Select(t => t.Value.Trim()).Where(t => t.Length > 0).ToList();
            return (texts.ElementAtOrDefault(0) ?? "", string.Join("  ", texts.Skip(1)));
        }
        catch { return ("", ""); }
    }

    /// <summary>The app's own name as the Start menu shows it, from its app id.</summary>
    string AppName(string appId)
    {
        if (names.TryGetValue(appId, out var known)) return known;
        string name = appId;
        // Phone Link passes on the phone's own apps: "...!YourPhoneNotifications_com.whatsapp.w4b".
        int phone = appId.IndexOf("!YourPhoneNotifications_", StringComparison.Ordinal);
        if (phone > 0) return names[appId] = PhoneApp(appId[(phone + 24)..]) + " · phone";
        if (appId.Contains("!YourPhoneMessages", StringComparison.Ordinal)) return names[appId] = "Messages · phone";
        if (appId.Contains("!YourPhoneCalls", StringComparison.Ordinal)) return names[appId] = "Calls · phone";
        try
        {
            var iid = typeof(IShellItem).GUID;
            SHCreateItemFromParsingName("shell:AppsFolder\\" + appId, IntPtr.Zero, ref iid, out var item);
            item.GetDisplayName(0, out var p);
            name = Marshal.PtrToStringUni(p) ?? appId;
            Marshal.FreeCoTaskMem(p);
        }
        catch
        {
            // Fall back to something readable: "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App" -> "WhatsAppDesktop".
            var core = appId.Split('!')[0].Split('_')[0];
            name = core.Contains('.') ? core[(core.LastIndexOf('.') + 1)..] : core;
        }
        return names[appId] = name;
    }

    static readonly Dictionary<string, string> phoneApps = new()
    {
        ["com.whatsapp"] = "WhatsApp", ["com.whatsapp.w4b"] = "WhatsApp Business", ["com.instagram.android"] = "Instagram",
        ["com.facebook.katana"] = "Facebook", ["com.facebook.orca"] = "Messenger", ["com.google.android.gm"] = "Gmail",
        ["org.telegram.messenger"] = "Telegram", ["com.zhiliaoapp.musically"] = "TikTok", ["com.linkedin.android"] = "LinkedIn",
        ["com.twitter.android"] = "X", ["com.safaricom.mysafaricom"] = "My Safaricom", ["com.google.android.youtube"] = "YouTube",
    };

    /// <summary>"com.example.notes" becomes "Notes" when the app is not a known one.</summary>
    static string PhoneApp(string package)
    {
        if (phoneApps.TryGetValue(package, out var n)) return n;
        var last = package.Split('.').Last();
        return last.Length == 0 ? package : char.ToUpperInvariant(last[0]) + last[1..];
    }

    /// <summary>Icon source for the app id, for ShellIcons.Get. Phone notifications use Phone Link's icon.</summary>
    public static string IconPath(string appId)
    {
        int bang = appId.IndexOf("!YourPhone", StringComparison.Ordinal);
        return "shell:AppsFolder\\" + (bang > 0 ? appId[..bang] + "!App" : appId);
    }

    void Query(string sql, Action<IntPtr> row)
    {
        // Read-only and with no write-ahead changes of our own; Windows keeps writing to it meanwhile.
        if (sqlite3_open_v2("file:" + FilePath.Replace('\\', '/') + "?mode=ro", out var db, SQLITE_OPEN_READONLY | SQLITE_OPEN_URI, IntPtr.Zero) != 0)
        {
            sqlite3_close(db);
            throw new IOException("Could not open the Windows notification list.");
        }
        try
        {
            sqlite3_busy_timeout(db, 1500);
            if (sqlite3_prepare_v2(db, sql, -1, out var stmt, IntPtr.Zero) != 0) throw new IOException(Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
            try { while (sqlite3_step(stmt) == SQLITE_ROW) row(stmt); }
            finally { sqlite3_finalize(stmt); }
        }
        finally { sqlite3_close(db); }
    }

    static string Text(IntPtr s, int col) => Marshal.PtrToStringUTF8(sqlite3_column_text(s, col)) ?? "";

    public void Dispose()
    {
        if (watcher != null) { watcher.EnableRaisingEvents = false; watcher.Dispose(); watcher = null; }
        debounce?.Dispose();
        backstop?.Dispose();
    }

    const int SQLITE_OPEN_READONLY = 0x1, SQLITE_OPEN_URI = 0x40, SQLITE_ROW = 100;
    const string Lib = "winsqlite3.dll";
    [DllImport(Lib, CharSet = CharSet.Ansi)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string file, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport(Lib)] static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int n, out IntPtr stmt, IntPtr tail);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib)] static extern long sqlite3_column_int64(IntPtr stmt, int col);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text(IntPtr stmt, int col);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int col);
    [DllImport(Lib)] static extern int sqlite3_column_bytes(IntPtr stmt, int col);
    [DllImport(Lib)] static extern IntPtr sqlite3_errmsg(IntPtr db);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, out IntPtr ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }
}
