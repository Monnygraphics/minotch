using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>
/// How present the island is: full pill, a thin strip when a maximised window covers it, or fully
/// invisible ("hide until hover"). Also watches the pointer at the top centre of the screen, so the
/// tucked-away island can be opened without putting a click-blocking window there.
/// </summary>
public partial class MainWindow
{
    const double ZoneW = 280, ZoneH = 14, SlimW = 190, SlimH = 5;

    bool covered;       // a maximised or full-screen window is in front, over the island's spot
    bool held;          // the open island was clicked: it stays until a click somewhere else
    bool engaged;       // the pointer has been on the open island, so leaving it should close it
    bool zoneArmed = true;
    DateTime? zoneSince;

    /// <summary>A running focus or break timer comes out of the line as a small pill with the time left.</summary>
    bool TimerPill => mode == Mode.Compact && settings.FocusOnTop && focusRunning && callSince == null && !WaitingOnLine && !ClaudeOnNotch;

    bool Tucked => mode == Mode.Compact && !ClaudeOnNotch && !TimerPill && (settings.HiddenUntilHover || settings.RestAsLine || (settings.SlimWhenCovered && covered));

    public void RefreshPresence()
    {
        if (mode == Mode.Compact) ApplyShape();
    }

    /// <summary>While tucked away as a line, a gold thread moves with the sound, or shows the focus time left.</summary>
    void DrawLine()
    {
        bool playing = mediaInfo.HasSession && mediaInfo.IsPlaying;
        if (!Tucked || settings.HiddenUntilHover || (!playing && !focusRunning && jobPercent == null && !WaitingOnLine))
        {
            LinePulse.Visibility = Visibility.Collapsed;
            return;
        }
        double target;
        LinePulse.Fill = WaitingOnLine ? new SolidColorBrush(StateColour("needs")) : (Brush)FindResource("Accent");
        if (WaitingOnLine) target = lineWidth = SlimW - 12;
        else if (jobPercent is int done && !focusRunning) target = lineWidth = Math.Max(4, (SlimW - 12) * done / 100.0);
        else if (settings.ReduceMotion && !focusRunning) target = lineWidth = 90;
        else if (focusRunning)
        {
            double total = (focusBreak ? settings.BreakMinutes : settings.FocusMinutes) * 60.0;
            target = (SlimW - 12) * Math.Clamp(focusLeft.TotalSeconds / Math.Max(1, total), 0, 1);
        }
        else target = 26 + Math.Min(1, audio.Peak() * 1.6) * (SlimW - 40) * (0.75 + rng.NextDouble() * 0.25);
        lineWidth += (target - lineWidth) * 0.35;
        if (Math.Abs(LinePulse.Width - lineWidth) >= 2) LinePulse.Width = Math.Max(2, lineWidth); // redraw only when it shows
        LinePulse.Visibility = Visibility.Visible;
    }

    double lineWidth;

    /// <summary>Whatever window is in front, the opened island goes above it.</summary>
    void BringToFront()
    {
        if (hwnd != IntPtr.Zero) Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    /// <summary>Pointer position in device-independent pixels on the primary screen.</summary>
    Point? Pointer()
    {
        if (!Native.GetCursorPos(out var p)) return null;
        double k = Scale();
        return new Point(p.X / k, p.Y / k);
    }

    double Scale() => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;

    bool InTopCentre(Point p, double w, double h)
    {
        var top = TopCentre();
        return p.Y >= top.Y && p.Y <= top.Y + h && Math.Abs(p.X - top.X) <= w / 2;
    }

    bool PointerOnIsland() =>
        Pointer() is Point p && (InTopCentre(p, ZoneW, ZoneH) || InTopCentre(p, Island.ActualWidth * UiScale, (Island.Margin.Top + Island.ActualHeight) * UiScale));

    void WatchPointer()
    {
        if (!settings.IslandEnabled || hiddenForFullscreen || Pointer() is not Point p) return;
        bool inZone = InTopCentre(p, ZoneW, ZoneH);
        if (!inZone) { zoneArmed = true; zoneSince = null; }

        if (Tucked && inZone && zoneArmed)
        {
            zoneSince ??= DateTime.Now;
            if ((DateTime.Now - zoneSince.Value).TotalMilliseconds >= settings.HoverDelayMs)
            {
                zoneSince = null;
                Expand(null);
            }
            return;
        }

        if (mode != Mode.Expanded) return;
        if (held)
        {
            leaveTimer.Stop();
            if (Native.MouseDown && !PointerOnIsland() && Mouse.Captured == null && !dragOut) { held = false; Collapse(); }
            return;
        }
        if (PointerOnIsland() || dragOut || Mouse.Captured != null) { engaged = true; leaveTimer.Stop(); }
        else if (engaged && !leaveTimer.IsEnabled) leaveTimer.Start();
    }

    void CheckCovered()
    {
        bool now = settings.SlimWhenCovered && ForegroundCoversIsland() is bool b ? b : false;
        if (now == covered) return;
        covered = now;
        if (mode == Mode.Compact) ApplyShape();
    }

    /// <summary>Null when we cannot tell (our own window is in front), which keeps the last answer.</summary>
    bool? ForegroundCoversIsland()
    {
        var fg = Native.GetForegroundWindow();
        if (fg == hwnd) return covered;
        if (fg == IntPtr.Zero || !Native.IsWindowVisible(fg) || Native.IsIconic(fg)) return false;
        var name = new System.Text.StringBuilder(64);
        Native.GetClassName(fg, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;

        var info = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFO>() };
        if (!Native.GetMonitorInfo(Native.MonitorFromWindow(fg, 2), ref info) || (info.dwFlags & 1) == 0) return false; // primary only
        if (Native.DwmGetWindowAttribute(fg, 9, out var r, 16) != 0 && !Native.GetWindowRect(fg, out r)) return false;

        var m = info.rcMonitor;
        bool full = r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
        if (!full && !Native.IsZoomed(fg)) return false;
        double k = Scale(), mid = (m.Left + m.Right) / 2.0;
        return r.Top <= m.Top + TopGap * k && r.Left <= mid - 100 * k && r.Right >= mid + 100 * k;
    }
}
