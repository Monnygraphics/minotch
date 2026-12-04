using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

/// <summary>
/// Live window previews above a dock button. Windows draws the pictures itself (DWM thumbnails), which
/// only works on a solid window, so this one is not see-through; Windows rounds its corners.
/// </summary>
internal sealed class PreviewWindow : Window
{
    const double CardW = 156, ThumbW = 140, ThumbH = 82, Pad = 6, HeadH = 22;

    readonly List<IntPtr> thumbs = new();
    readonly List<AppWindow> windows;
    IntPtr hwnd;

    public PreviewWindow(IReadOnlyList<AppWindow> list, BitmapSource? icon, Action done)
    {
        windows = list.Take(4).ToList();
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
        Width = windows.Count * CardW + Pad * 2; Height = HeadH + ThumbH + Pad * 3; Title = "MonnyNotch Preview";
        Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0D, 0x0C));
        FontFamily = (FontFamily)Application.Current.FindResource("UI");
        Foreground = (Brush)Application.Current.FindResource("Ink");

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(Pad) };
        foreach (var w in windows)
        {
            var close = new Button { Style = (Style)Application.Current.FindResource("IconButton"), Content = ((char)0xE711).ToString(), FontSize = 8, Width = 18, Height = 18 };
            close.Click += (_, e) => { e.Handled = true; AppWindows.Close(w.Handle); done(); };
            var head = new DockPanel { Height = HeadH };
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
            if (icon != null)
            {
                var i = new Image { Source = icon, Width = 13, Height = 13, Margin = new Thickness(0, 0, 6, 0) };
                DockPanel.SetDock(i, Dock.Left);
                head.Children.Add(i);
            }
            head.Children.Add(new TextBlock { Text = w.Title, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var card = new StackPanel { Width = ThumbW, Margin = new Thickness((CardW - ThumbW) / 2, 0, (CardW - ThumbW) / 2, 0) };
            card.Children.Add(head);
            card.Children.Add(new Border { Height = ThumbH, Margin = new Thickness(0, Pad, 0, 0), Background = (Brush)Application.Current.FindResource("Card"), CornerRadius = new CornerRadius(6) });
            var hit = new Border { Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Child = card };
            hit.MouseLeftButtonUp += (_, _) => { AppWindows.Toggle(w.Handle, false); done(); };
            row.Children.Add(hit);
        }
        Content = new Border { BorderBrush = (Brush)Application.Current.FindResource("Hairline"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = row };
        row.Margin = new Thickness(Pad - 1);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hwnd = new WindowInteropHelper(this).Handle;
        int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(hwnd, 33, ref round, 4);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        double k = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        for (int i = 0; i < windows.Count; i++)
        {
            if (DwmRegisterThumbnail(hwnd, windows[i].Handle, out var t) != 0) continue;
            thumbs.Add(t);
            double x = Pad + i * CardW + (CardW - ThumbW) / 2, y = Pad + HeadH + Pad, w = ThumbW, h = ThumbH;
            if (DwmQueryThumbnailSourceSize(t, out var size) == 0 && size.X > 0 && size.Y > 0)
            {
                double fit = Math.Min(ThumbW / size.X, ThumbH / (double)size.Y); // keep the window's shape
                w = size.X * fit; h = size.Y * fit; x += (ThumbW - w) / 2; y += (ThumbH - h) / 2;
            }
            var props = new ThumbProps
            {
                Flags = 0x1 | 0x4 | 0x8, Opacity = 255, Visible = true,
                Destination = new Native.RECT { Left = (int)(x * k), Top = (int)(y * k), Right = (int)((x + w) * k), Bottom = (int)((y + h) * k) },
            };
            DwmUpdateThumbnailProperties(t, ref props);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        foreach (var t in thumbs) DwmUnregisterThumbnail(t);
        thumbs.Clear();
        base.OnClosed(e);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ThumbProps
    {
        public int Flags;
        public Native.RECT Destination, Source;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible, SourceClientAreaOnly;
    }

    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out Native.POINT size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref ThumbProps props);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
}
