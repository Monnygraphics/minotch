using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

/// <summary>
/// Pick any colour on any screen: the screens are photographed, the photo is shown full size, and a click
/// returns the colour under the mouse. Escape cancels.
/// </summary>
internal sealed class ColorPicker : Window
{
    readonly System.Drawing.Bitmap shot;
    readonly Action<string> done;
    readonly Border chip = new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 8, 0) };
    readonly TextBlock label = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13 };
    readonly Border tag;
    string hex = "";

    ColorPicker(Action<string> done)
    {
        this.done = done;
        var area = System.Windows.Forms.SystemInformation.VirtualScreen;
        shot = new System.Drawing.Bitmap(area.Width, area.Height);
        using (var g = System.Drawing.Graphics.FromImage(shot)) g.CopyFromScreen(area.Left, area.Top, 0, 0, area.Size);

        var handle = shot.GetHbitmap();
        BitmapSource picture;
        try { picture = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
        finally { DeleteObject(handle); }

        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Cursor = Cursors.Cross;
        Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(chip);
        line.Children.Add(label);
        tag = new Border { Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0D, 0x0C)), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7, 12, 7), Child = line, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var grid = new Grid();
        grid.Children.Add(new Image { Source = picture, Stretch = Stretch.Fill });
        grid.Children.Add(tag);
        Content = grid;

        MouseMove += (_, e) => Look(e.GetPosition(this));
        MouseLeftButtonUp += (_, _) => { var picked = hex; Close(); if (picked.Length > 0) done(picked); };
        MouseRightButtonUp += (_, _) => Close();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Closed += (_, _) => shot.Dispose();
    }

    void Look(Point at)
    {
        int x = (int)Math.Clamp(at.X / Math.Max(1, ActualWidth) * shot.Width, 0, shot.Width - 1);
        int y = (int)Math.Clamp(at.Y / Math.Max(1, ActualHeight) * shot.Height, 0, shot.Height - 1);
        var c = shot.GetPixel(x, y);
        hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        chip.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        label.Text = hex;
        tag.Margin = new Thickness(Math.Min(at.X + 18, ActualWidth - 130), Math.Min(at.Y + 18, ActualHeight - 50), 0, 0);
    }

    public static void Pick(Action<string> done)
    {
        var w = new ColorPicker(done);
        w.Show();
        w.Activate();
    }

    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
}
