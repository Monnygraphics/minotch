using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>
/// Windows tells us when a window opens, closes, moves or takes focus, so nothing has to keep
/// asking. Bursts are gathered into one call a moment later.
/// </summary>
internal sealed class WinEvents : IDisposable
{
    delegate void Callback(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    readonly Callback callback; // kept alive for as long as Windows may call it
    readonly List<IntPtr> hooks = new();
    readonly DispatcherTimer settle = new() { Interval = TimeSpan.FromMilliseconds(200) };

    public WinEvents(Action changed)
    {
        settle.Tick += (_, _) => { settle.Stop(); changed(); };
        callback = (_, _, hwnd, idObject, _, _, _) =>
        {
            if (hwnd == IntPtr.Zero || idObject != 0 || GetAncestor(hwnd, 2) is var top && top != IntPtr.Zero && top != hwnd) return; // whole windows only
            if (!settle.IsEnabled) settle.Start();
        };
        Add(0x0003, 0x0003); // foreground
        Add(0x000A, 0x000B); // move or size ended
        Add(0x0016, 0x0017); // minimise
        Add(0x8001, 0x8003); // destroyed, shown, hidden
        Add(0x8017, 0x8018); // cloaked, uncloaked
    }

    void Add(uint from, uint to)
    {
        var h = SetWinEventHook(from, to, IntPtr.Zero, callback, 0, 0, 0x0002); // out of context, skip our own process
        if (h != IntPtr.Zero) hooks.Add(h);
    }

    public void Dispose()
    {
        settle.Stop();
        foreach (var h in hooks) UnhookWinEvent(h);
        hooks.Clear();
    }

    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, Callback cb, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
}
