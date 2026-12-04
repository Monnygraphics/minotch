using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>
/// Resting cheaply. When nothing moves, the fast timer stops. Windows reports volume, microphone and window
/// changes, and a tiny watcher off the main thread only wakes the app when the pointer reaches the top
/// centre or Caps Lock flips.
/// </summary>
public partial class MainWindow
{
    System.Threading.Timer? sentinel;
    WinEvents? windowEvents;
    volatile bool resting;
    int zoneLeft, zoneRight, zoneBottom;
    bool sentinelCaps;

    void StartIdle()
    {
        audio.Changed += () => Dispatcher.BeginInvoke(CheckVolumeAndKeys);
        mic.Changed += () => Dispatcher.BeginInvoke(CheckMic);
        CheckVolumeAndKeys();
        CheckMic();
        windowEvents = new WinEvents(() => { CheckCovered(); if (mode != Mode.Compact || !Tucked) BringToFront(); });
        UpdateZone();
        sentinelCaps = CapsOn;
        sentinel = new System.Threading.Timer(_ => Watch(), null, 100, 100);
    }

    static bool CapsOn => System.Windows.Forms.Control.IsKeyLocked(System.Windows.Forms.Keys.CapsLock);

    /// <summary>The top-centre zone in screen pixels, kept where the watcher thread can read it.</summary>
    void UpdateZone()
    {
        double k = Scale(), mid = System.Windows.SystemParameters.PrimaryScreenWidth / 2;
        zoneLeft = (int)((mid - ZoneW / 2) * k);
        zoneRight = (int)((mid + ZoneW / 2) * k);
        zoneBottom = (int)(ZoneH * k);
    }

    void Watch() // runs off the main thread
    {
        if (!resting) return;
        bool caps = System.Windows.Forms.Control.IsKeyLocked(System.Windows.Forms.Keys.CapsLock);
        if (caps != sentinelCaps) { sentinelCaps = caps; Dispatcher.BeginInvoke(CheckVolumeAndKeys); }
        if (Native.GetCursorPos(out var p) && p.Y >= 0 && p.Y <= zoneBottom && p.X >= zoneLeft && p.X <= zoneRight)
            Dispatcher.BeginInvoke(Wake);
        else if (!zoneArmed) Dispatcher.BeginInvoke(() => zoneArmed = true);
    }

    bool NeedsFast => mode is not (Mode.Compact or Mode.Alert) || zoneSince != null || dragOut || (mediaInfo.HasSession && mediaInfo.IsPlaying);

    void Wake()
    {
        resting = false;
        if (!fast.IsEnabled && !selfTest && hwnd != IntPtr.Zero) fast.Start();
    }

    void StopIdle()
    {
        sentinel?.Dispose();
        windowEvents?.Dispose();
    }
}
