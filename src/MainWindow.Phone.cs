using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>Shows the code to scan, and carries out what the phone asks.</summary>
public partial class MainWindow
{
    PhoneServer? phone;
    Window? phoneWindow;
    string[] phoneFiles = Array.Empty<string>();

    void Phone_Click(object s, RoutedEventArgs e)
    {
        Collapse();
        if (phoneWindow != null) { phoneWindow.Activate(); return; }
        var picked = shelf.Any(x => x.Selected) ? shelf.Where(x => x.Selected) : shelf;
        phoneFiles = picked.Select(x => x.Path).Where(File.Exists).ToArray();
        var inbox = System.IO.Path.Combine(CaptureFolder(), "from phone");
        phone = PhoneServer.Start(() => phoneFiles,
            path => Dispatcher.BeginInvoke(() => { shelf.Add(new ShelfItem(path)); SaveState(); Notify(CameraGlyph, "Received from phone", System.IO.Path.GetFileName(path)); }),
            key => Dispatcher.BeginInvoke(() => PhoneKey(key)), inbox);
        if (phone == null) { ShowHud(CameraGlyph, "No home network found", null, ""); return; }
        phoneWindow = PhoneCard(phone.Address, phoneFiles.Length);
        var watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        watch.Tick += (_, _) => { if (phone != null && (DateTime.Now - phone.LastSeen).TotalMinutes >= 10) phoneWindow?.Close(); };
        watch.Start();
        phoneWindow.Closed += (_, _) => { watch.Stop(); phone?.Dispose(); phone = null; phoneWindow = null; };
        phoneWindow.Show();
        phoneWindow.Activate();
    }

    internal Window PhoneCard(string address, int count)
    {
        var w = new Window
        {
            Title = "MonnyNotch: to your phone", Width = 340, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true,
            Background = new SolidColorBrush(Color.FromRgb(0x12, 0x11, 0x0F)), Foreground = (Brush)FindResource("Ink"), FontFamily = (FontFamily)FindResource("UI"),
        };
        var stack = new StackPanel { Margin = new Thickness(20) };
        stack.Children.Add(new System.Windows.Controls.Image { Source = QrCode.Draw(address), Width = 230, Height = 230 });
        TextBlock Line(string t, double size, double top, double dim) => new() { Text = t, FontSize = size, Opacity = dim, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, top, 0, 0) };
        stack.Children.Add(Line("Scan with your phone's camera, on the same Wi-Fi.", 13, 12, 1));
        stack.Children.Add(Line(count == 0 ? "Your phone can send files here and use the remote." : $"{count} file(s) from the shelf are ready. Your phone can also send files back and use the remote.", 11.5, 6, 0.75));
        stack.Children.Add(Line("Windows may ask to allow MonnyNotch on private networks. Closes after 10 quiet minutes, or when you close this window.", 11, 8, 0.6));
        stack.Children.Add(new System.Windows.Controls.TextBox { Text = address, IsReadOnly = true, FontSize = 11, Margin = new Thickness(0, 10, 0, 0), TextAlignment = TextAlignment.Center });
        w.Content = stack;
        w.SourceInitialized += (_, _) => Native.DarkTitleBar(w);
        return w;
    }

    void PhoneKey(string key)
    {
        void Tap(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); keybd_event(vk, 0, 2, UIntPtr.Zero); }
        switch (key)
        {
            case "play": media.PlayPause(); break;
            case "next": media.Next(); break;
            case "prev": media.Previous(); break;
            case "louder": Tap(0xAF); break;
            case "quieter": Tap(0xAE); break;
            case "mute": Tap(0xAD); break;
            case "forward": Tap(0x27); break; // right arrow
            case "back": Tap(0x25); break;
            case "lock": LockWorkStation(); break;
        }
    }

    [DllImport("user32.dll")] static extern bool LockWorkStation();
}
