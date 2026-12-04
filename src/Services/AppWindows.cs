using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MonnyNotch;

/// <summary>One window that would get a taskbar button.</summary>
internal sealed record AppWindow(IntPtr Handle, string Title, string? Exe, string? Aumid, Native.RECT Bounds, bool Minimized, bool ClickThrough);

/// <summary>Lists app windows (front to back) and reads the identity Windows uses to group them.</summary>
internal static class AppWindows
{
    static readonly Dictionary<uint, (string? exe, string? aumid, string name)> ids = new();
    static DateTime forget = DateTime.Now.AddMinutes(1);

    public static List<AppWindow> List()
    {
        var list = new List<AppWindow>();
        if (DateTime.Now > forget) { ids.Clear(); forget = DateTime.Now.AddMinutes(1); } // process numbers get reused
        int me = Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            bool appStyle = (ex & 0x40000) != 0; // WS_EX_APPWINDOW
            if (!appStyle && ((ex & Native.WS_EX_TOOLWINDOW) != 0 || (ex & Native.WS_EX_NOACTIVATE) != 0 || GetWindow(h, 4) != IntPtr.Zero)) return true;
            if (DwmGetWindowAttributeInt(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
            var title = new StringBuilder(256);
            if (GetWindowText(h, title, title.Capacity) == 0) return true;
            var cls = new StringBuilder(64);
            Native.GetClassName(h, cls, cls.Capacity);
            if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == me) return true;
            if (!ids.TryGetValue(pid, out var id)) ids[pid] = id = ReadProcess(pid);
            if (id.name.Equals("NotchPixel", StringComparison.OrdinalIgnoreCase)) return true; // another notch app's own surfaces
            if (Native.DwmGetWindowAttribute(h, 9, out var r, 16) != 0) Native.GetWindowRect(h, out r);
            list.Add(new AppWindow(h, title.ToString(), id.exe, WindowAumid(h) ?? id.aumid, r, Native.IsIconic(h), (ex & 0x20) != 0));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    static (string?, string?, string) ReadProcess(uint pid)
    {
        string? exe = null, aumid = null;
        var p = OpenProcess(0x1000, false, pid); // query limited information
        if (p != IntPtr.Zero)
        {
            var path = new StringBuilder(1024);
            int len = path.Capacity;
            if (QueryFullProcessImageName(p, 0, path, ref len)) exe = path.ToString();
            var id = new StringBuilder(256);
            uint idLen = (uint)id.Capacity;
            if (GetApplicationUserModelId(p, ref idLen, id) == 0) aumid = id.ToString();
            CloseHandle(p);
        }
        string name = exe != null ? Path.GetFileNameWithoutExtension(exe) : "";
        if (name.Length == 0) try { name = Process.GetProcessById((int)pid).ProcessName; } catch { }
        return (exe, aumid, name);
    }

    static string? WindowAumid(IntPtr h)
    {
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(h, ref iid, out var store) != 0) return null;
            return ReadAumid(store);
        }
        catch { return null; }
    }

    /// <summary>The app id stored on a shortcut file, if it has one.</summary>
    public static string? ShortcutAumid(string path)
    {
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref iid, out var store) != 0) return null;
            return ReadAumid(store);
        }
        catch { return null; }
    }

    static string? ReadAumid(IPropertyStore store)
    {
        try
        {
            var key = new PropertyKey { Format = new Guid("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), Id = 5 };
            store.GetValue(ref key, out var v);
            var s = v.Type == 31 ? Marshal.PtrToStringUni(v.Pointer) : null;
            PropVariantClear(ref v);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    /// <summary>Bring a window forward, or put it away if it is already in front.</summary>
    public static void Toggle(IntPtr h, bool isFront)
    {
        if (isFront) { ShowWindow(h, 6); return; } // minimise
        if (Native.IsIconic(h)) ShowWindow(h, 9);  // restore
        if (SetForegroundWindow(h) && Native.GetForegroundWindow() == h) return;
        // Windows refuses to hand the front to an app that is not in front itself (the island and dock never
        // take focus). A tap of Alt counts as fresh input, which lifts that lock for the next call.
        keybd_event(0x12, 0, 0, UIntPtr.Zero);
        keybd_event(0x12, 0, 2, UIntPtr.Zero);
        SetForegroundWindow(h);
    }

    public static void Close(IntPtr h) => PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero);

    public static void PressStart()
    {
        keybd_event(0x5B, 0, 0, UIntPtr.Zero);
        keybd_event(0x5B, 0, 2, UIntPtr.Zero);
    }

    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetWindowAttributeInt(IntPtr h, int attr, out int value, int size);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, int flags, StringBuilder path, ref int len);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref uint len, StringBuilder id);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore store);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr bc, int flags, ref Guid iid, out IPropertyStore store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Format; public int Id; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Pointer, Extra; }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int count);
        void GetAt(int index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
    }
}
