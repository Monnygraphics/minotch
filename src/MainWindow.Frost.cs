using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

/// <summary>
/// Frosted glass: as the card opens, the patch of screen behind it is photographed once, shrunk far down
/// (which blurs it) and laid under a dark tint. One picture per opening, nothing kept, nothing running.
/// </summary>
public partial class MainWindow
{
    void Frost()
    {
        if (selfTest || !settings.FrostedGlass || settings.HighContrast || settings.Theme != "Glass" || hwnd == IntPtr.Zero) return;
        try
        {
            double k = Scale() , u = UiScale;
            double w = OpenW * OpenScale * u, h = (40 + PaneHeight[currentTab]) * OpenScale * u, top = (settings.NotchShape ? 0 : TopGap) * u;
            var centre = TopCentre();
            double mid = centre.X;
            top += centre.Y;
            int pw = (int)(w * k), ph = (int)(h * k);
            using var shot = new System.Drawing.Bitmap(pw, ph);
            using (var g = System.Drawing.Graphics.FromImage(shot))
                g.CopyFromScreen((int)((mid - w / 2) * k), (int)(top * k), 0, 0, shot.Size);
            using var small = new System.Drawing.Bitmap(Math.Max(1, pw / 18), Math.Max(1, ph / 18));
            using (var g = System.Drawing.Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(shot, 0, 0, small.Width, small.Height);
            }
            using var ms = new MemoryStream();
            small.Save(ms, System.Drawing.Imaging.ImageFormat.Bmp);
            ms.Position = 0;
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.StreamSource = ms;
            picture.EndInit();
            picture.Freeze();
            var drawing = new DrawingGroup();
            drawing.Children.Add(new ImageDrawing(picture, new Rect(0, 0, 100, 100)));
            drawing.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(settings.GlassOpacity, 0.3, 0.95) * 255), 0x0E, 0x0D, 0x0C)), null, new RectangleGeometry(new Rect(0, 0, 100, 100))));
            RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.Linear);
            Island.Background = new DrawingBrush(drawing);
        }
        catch { Thaw(); }
    }

    void Thaw() => Island.SetResourceReference(Border.BackgroundProperty, "Glass");
}
