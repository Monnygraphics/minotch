using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MonnyNotch;

/// <summary>
/// The music line, in several moods. The part already played moves with the sound: a wave, a zigzag, an
/// equaliser, beating dots or little flowers. The rest stays a quiet line.
/// </summary>
public partial class MainWindow
{
    internal static readonly string[] WaveStyles = { "Wave", "ZigZag", "Bars", "Dots", "Bloom" };
    double phase, swing = 0.6, progressFraction;

    void Progress_SizeChanged(object s, SizeChangedEventArgs e) => DrawProgress(progressFraction);

    /// <summary>Each fast tick while the music tab is open.</summary>
    void AnimateWave()
    {
        if (mode != Mode.Expanded || currentTab != "media" || !mediaInfo.IsPlaying || settings.ReduceMotion) return;
        phase += 0.32;
        double target = 0.25 + Math.Min(1, audio.Peak() * 1.8) * 0.75;
        swing += (target - swing) * 0.3;
        DrawProgress(progressFraction);
    }

    void DrawProgress(double frac)
    {
        progressFraction = frac;
        double width = ProgTrack.ActualWidth > 0 ? ProgTrack.ActualWidth : 370;
        double x = frac * width, mid = 11, a = mediaInfo.IsPlaying ? swing : 0.25;
        var style = WaveStyles.Contains(settings.PlayerWave) ? settings.PlayerWave : "Wave";
        bool filled = style is "Dots" or "Bloom";
        var geo = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var g = geo.Open())
        {
            void Line(Point from, params Point[] to) { g.BeginFigure(from, false, false); g.PolyLineTo(to, true, true); }
            void Dot(double cx, double cy, double r)
            {
                g.BeginFigure(new Point(cx - r, cy), true, true);
                g.ArcTo(new Point(cx + r, cy), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                g.ArcTo(new Point(cx - r, cy), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            }
            if (x > 1)
                switch (style)
                {
                    case "ZigZag":
                    {
                        var points = new List<Point>();
                        double shift = phase * 3 % 14;
                        for (double px = -14 + shift, i = 0; px <= x + 7; px += 7, i++)
                            if (px >= 0 && px <= x) points.Add(new Point(px, mid + (i % 2 == 0 ? -1 : 1) * (2 + 7 * a)));
                        if (points.Count > 1) Line(points[0], points.Skip(1).ToArray());
                        break;
                    }
                    case "Bars":
                        for (double px = 2; px < x; px += 5)
                        {
                            double h = 1.5 + 8 * a * Math.Abs(Math.Sin(px * 0.37 + phase) * Math.Cos(px * 0.13 - phase * 0.7));
                            Line(new Point(px, mid - h), new Point(px, mid + h));
                        }
                        break;
                    case "Dots":
                        for (double px = 4; px < x; px += 9)
                        {
                            double beat = 0.5 + 0.5 * Math.Sin(px * 0.09 - phase);
                            Dot(px, mid + Math.Sin(px * 0.05 - phase * 0.8) * 4 * a, 1.2 + 2.4 * a * beat);
                        }
                        break;
                    case "Bloom":
                        for (double px = 10; px < x - 4; px += 21)
                        {
                            double grow = 0.55 + a * (0.45 + 0.35 * Math.Sin(px * 0.2 - phase)), turn = phase * 0.35 + px;
                            double y = mid + Math.Sin(px * 0.06 - phase * 0.5) * 3 * a;
                            for (int petal = 0; petal < 5; petal++)
                            {
                                double t = turn + petal * Math.PI * 2 / 5;
                                Dot(px + Math.Cos(t) * 4.2 * grow, y + Math.Sin(t) * 4.2 * grow, 2.1 * grow);
                            }
                            Dot(px, y, 1.4 * grow);
                        }
                        break;
                    default:
                    {
                        var points = new List<Point>();
                        for (double px = 0; px <= x; px += 2) points.Add(new Point(px, mid + Math.Sin(px * 0.33 - phase) * (1.5 + 7 * a) * Math.Min(1, (x - px) / 18 + 0.25)));
                        if (points.Count > 1) Line(points[0], points.Skip(1).ToArray());
                        break;
                    }
                }
        }
        geo.Freeze();
        ProgWave.Data = geo;
        if (filled) { ProgWave.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Accent"); ProgWave.StrokeThickness = 0; }
        else { ProgWave.Fill = null; ProgWave.StrokeThickness = 2; }
        ProgRest.Margin = new Thickness(x, 0, 0, 0);
        ProgDot.Margin = new Thickness(Math.Clamp(x - 4, 0, width - 8), 0, 0, 0);
        ProgDot.Visibility = filled || style == "Bars" ? Visibility.Collapsed : Visibility.Visible;
    }

    void WaveStyle_Click(object s, RoutedEventArgs e)
    {
        int at = Array.IndexOf(WaveStyles, settings.PlayerWave);
        settings.PlayerWave = WaveStyles[(at + 1) % WaveStyles.Length];
        WaveButton.ToolTip = "Wave style: " + settings.PlayerWave;
        DrawProgress(progressFraction);
        SaveState();
    }
}
