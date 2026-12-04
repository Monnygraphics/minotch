using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace MonnyNotch;

/// <summary>
/// The Claude light, on the dock and on the activity pill at the top.
/// Needs you: a red pulse that keeps going until you answer. Working: a gold pulse.
/// Idle: a very slow blink, about one breath every five seconds. With Reduce motion it holds still.
/// </summary>
internal sealed class AiPulse : Grid
{
    static readonly Color Red = Color.FromRgb(0xFF, 0x45, 0x3A);
    readonly Ellipse core, ring;
    readonly ScaleTransform grow = new(1, 1);
    string state = "", now = "";
    readonly DispatcherTimer beat = new() { Interval = TimeSpan.FromMilliseconds(220) };
    int step, steps = 8;

    public AiPulse() : this(false) { }

    public AiPulse(bool small)
    {
        double c = small ? 6 : 7, r = small ? 11 : 15;
        core = new Ellipse { Width = c, Height = c };
        ring = new Ellipse { Width = r, Height = r, StrokeThickness = small ? 1 : 1.2, RenderTransformOrigin = new Point(0.5, 0.5) };
        Width = Height = small ? 12 : 18;
        HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center;
        ring.RenderTransform = grow;
        core.HorizontalAlignment = ring.HorizontalAlignment = HorizontalAlignment.Center;
        core.VerticalAlignment = ring.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(ring);
        Children.Add(core);
        beat.Tick += (_, _) => Step();
        IsVisibleChanged += (_, _) => { if (!IsVisible) beat.Stop(); else if (state.Length > 0 && !state.EndsWith("True")) beat.Start(); };
        Unloaded += (_, _) => beat.Stop();
    }

    public void Set(string next, bool still)
    {
        var key = next + still;
        if (key == state) return;
        state = key;
        now = next;
        Brush colour = next == "needs" ? new SolidColorBrush(Red)
            : (Brush)Application.Current.FindResource(next == "working" ? "Accent" : "Muted");
        core.Fill = ring.Stroke = colour;
        beat.Stop();
        grow.ScaleX = grow.ScaleY = 1;
        core.Opacity = 1;
        ring.Opacity = next == "idle" ? 0 : 0.8;
        if (still) { if (next == "idle") core.Opacity = 0.6; return; }
        step = 0;
        if (next == "idle") { steps = 24; beat.Interval = TimeSpan.FromMilliseconds(210); } // about five seconds a breath
        else { steps = next == "needs" ? 5 : 8; beat.Interval = TimeSpan.FromMilliseconds(220); }
        beat.Start();
    }

    /// <summary>A few frames a second instead of a smooth animation: these surfaces are drawn without a graphics device.</summary>
    void Step()
    {
        step = (step + 1) % steps;
        double t = step / (double)steps;
        if (now == "idle")
        {
            core.Opacity = 0.2 + 0.7 * (0.5 + 0.5 * Math.Cos(t * 2 * Math.PI));
            return;
        }
        grow.ScaleX = grow.ScaleY = 0.55 + 0.6 * t;
        ring.Opacity = 0.95 * (1 - t);
    }
}
