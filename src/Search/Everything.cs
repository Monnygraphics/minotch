using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;

namespace MonnyNotch;

internal sealed record FileHit(string Name, string Folder, bool IsFolder)
{
    public string FullPath => Folder.Length == 0 ? Name : Folder.TrimEnd('\\') + "\\" + Name;
}

/// <summary>
/// Asks a running copy of Everything (voidtools) for files, using its documented window-message protocol.
/// Nothing is installed or changed; without Everything running there are simply no file results.
/// </summary>
internal sealed class Everything
{
    const int WM_COPYDATA = 0x004A, QueryW = 2, ReplyBase = 0x4D4E0000;
    readonly IntPtr reply;
    int serial;
    public event Action<List<FileHit>>? Results;

    public Everything(HwndSource source)
    {
        reply = source.Handle;
        source.AddHook(Hook);
    }

    static IntPtr Server => FindWindow("EVERYTHING_TASKBAR_NOTIFICATION", null);
    public static bool Running => Server != IntPtr.Zero;

    public bool Query(string text, int max = 60)
    {
        var server = Server;
        if (server == IntPtr.Zero) return false;
        serial = (serial + 1) & 0xFFFF;
        var search = Encoding.Unicode.GetBytes(text + "\0");
        var data = new byte[20 + search.Length];
        BitConverter.GetBytes((uint)reply.ToInt64()).CopyTo(data, 0);
        BitConverter.GetBytes((uint)(ReplyBase + serial)).CopyTo(data, 4);
        BitConverter.GetBytes((uint)max).CopyTo(data, 16);
        search.CopyTo(data, 20);
        var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var cds = new CopyData { Id = QueryW, Size = data.Length, Pointer = pin.AddrOfPinnedObject() };
            return SendMessageTimeout(server, WM_COPYDATA, reply, ref cds, 2, 500, out _) != IntPtr.Zero;
        }
        finally { pin.Free(); }
    }

    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg != WM_COPYDATA) return IntPtr.Zero;
        var cds = Marshal.PtrToStructure<CopyData>(l);
        long id = cds.Id.ToInt64();
        if (id < ReplyBase || id > ReplyBase + 0xFFFF) return IntPtr.Zero;
        handled = true;
        if (id != ReplyBase + serial) return new IntPtr(1); // an older keystroke's answer
        var list = new List<FileHit>();
        var data = new byte[cds.Size];
        Marshal.Copy(cds.Pointer, data, 0, cds.Size);
        if (data.Length >= 28)
        {
            int count = BitConverter.ToInt32(data, 20);
            for (int i = 0; i < count && 28 + i * 12 + 12 <= data.Length; i++)
            {
                int at = 28 + i * 12;
                list.Add(new FileHit(Text(data, BitConverter.ToInt32(data, at + 4)), Text(data, BitConverter.ToInt32(data, at + 8)),
                    (BitConverter.ToInt32(data, at) & 1) != 0));
            }
        }
        Results?.Invoke(list);
        return new IntPtr(1);
    }

    static string Text(byte[] d, int start)
    {
        int end = start;
        while (end + 1 < d.Length && (d[end] != 0 || d[end + 1] != 0)) end += 2;
        return start < 0 || start >= d.Length ? "" : Encoding.Unicode.GetString(d, start, end - start);
    }

    [StructLayout(LayoutKind.Sequential)] struct CopyData { public IntPtr Id; public int Size; public IntPtr Pointer; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, ref CopyData l, uint flags, uint timeout, out IntPtr result);
}
