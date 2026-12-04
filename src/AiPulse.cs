using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace MonnyNotch;

/// <summary>
/// A small AI light for the dock. Still and dim while sessions are idle, a slow gold pulse while one is
/// working, a quicker amber pulse when one needs you. It only animates when there is something to say.
/// </summary>
internal sealed class AiPulse : Grid
{
    readonly Ellipse core = new() { Width = 7, Height = 7 };
    readonly Ellipse ring = new() { Width = 15, Height = 15, StrokeThickness = 1.2, RenderTransformOrigin = new Point(0.5, 0.5) };
    readonly ScaleTransform grow = new(1, 1);
    string state = "";
    readonly DispatcherTimer beat = new() { Interval = TimeSpan.FromMilliseconds(220) };
    int step, steps = 8;

    public AiPulse()
    {
        Width = 18; Height = 18; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center;
        ring.RenderTransform = grow;
        core.HorizontalAlignment = ring.HorizontalAlignment = HorizontalAlignment.Center;
        core.VerticalAlignment = ring.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(ring);
        Children.Add(core);
        beat.Tick += (_, _) => Step();
        IsVisibleChanged += (_, _) => { if (!IsVisible) beat.Stop(); else if (state.Length > 0 && !state.StartsWith("idle") && !state.EndsWith("True")) beat.Start(); };
        Unloaded += (_, _) => beat.Stop();
    }

    public void Set(string next, bool still)
    {
        var key = next + still;
        if (key == state) return;
        state = key;
        var colour = next == "needs" ? new SolidColorBrush(Color.FromRgb(0xF5, 0xA6, 0x23))
            : (Brush)Application.Current.FindResource(next == "working" ? "Accent" : "Muted");
        core.Fill = ring.Stroke = colour;
        beat.Stop();
        grow.ScaleX = grow.ScaleY = 1;
        ring.Opacity = next == "idle" ? 0.35 : 0.8;
        if (next == "idle" || still) return;
        steps = next == "needs" ? 4 : 8;
        step = 0;
        beat.Start();
    }

    /// <summary>A few frames a second instead of a smooth animation: the dock is redrawn without a graphics device.</summary>
    void Step()
    {
        step = (step + 1) % steps;
        double t = step / (double)steps;
        grow.ScaleX = grow.ScaleY = 0.55 + 0.6 * t;
        ring.Opacity = 0.95 * (1 - t);
    }
}
