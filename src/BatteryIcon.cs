using System.Windows;
using System.Windows.Media;

namespace MonnyNotch;

/// <summary>
/// An outlined battery. On mains power a lightning bolt sits in the middle; on battery the inside fills to
/// the level, turning red when low.
/// </summary>
public sealed class BatteryIcon : FrameworkElement
{
    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(nameof(Level), typeof(double), typeof(BatteryIcon),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PluggedProperty = DependencyProperty.Register(nameof(Plugged), typeof(bool), typeof(BatteryIcon),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public bool Plugged { get => (bool)GetValue(PluggedProperty); set => SetValue(PluggedProperty, value); }

    public BatteryIcon()
    {
        Width = 22;
        Height = 12;
        SetResourceReference(InkProperty, "Ink");
        SetResourceReference(BoltProperty, "Accent");
    }

    static readonly DependencyProperty InkProperty = DependencyProperty.Register("Ink", typeof(Brush), typeof(BatteryIcon),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty BoltProperty = DependencyProperty.Register("Bolt", typeof(Brush), typeof(BatteryIcon),
        new FrameworkPropertyMetadata(Brushes.Gold, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, body = w - 3;
        var ink = (Brush)GetValue(InkProperty);
        var accent = (Brush)GetValue(BoltProperty);
        dc.DrawRoundedRectangle(null, new Pen(ink, 1.2), new Rect(0.6, 0.6, body - 1.2, h - 1.2), 3, 3);
        dc.DrawRoundedRectangle(ink, null, new Rect(body + 0.5, h / 2 - 2.2, 2, 4.4), 1, 1);
        if (!Plugged)
        {
            var fill = Level <= 20 ? new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D)) : ink;
            dc.DrawRoundedRectangle(fill, null, new Rect(2.4, 2.4, Math.Max(1, (body - 4.8) * Math.Clamp(Level, 0, 100) / 100), h - 4.8), 1.5, 1.5);
            return;
        }
        double x = body / 2, y = h / 2;
        var bolt = new StreamGeometry();
        using (var g = bolt.Open())
        {
            g.BeginFigure(new Point(x + 1.6, y - 4.6), true, true);
            g.PolyLineTo(new[]
            {
                new Point(x - 3.2, y + 0.8), new Point(x - 0.4, y + 0.8), new Point(x - 1.6, y + 4.6),
                new Point(x + 3.2, y - 0.8), new Point(x + 0.4, y - 0.8),
            }, true, true);
        }
        dc.DrawGeometry(accent, null, bolt);
    }
}
