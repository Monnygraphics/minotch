using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

/// <summary>Whole-screen shot, screen recording and your own app slots, on the Tools tab.</summary>
public partial class MainWindow
{
    const int Slots = 6;

    void DrawSlots()
    {
        SlotRow.Children.Clear();
        for (int i = 0; i < Slots; i++)
        {
            int index = i;
            var path = i < settings.LauncherApps.Count ? settings.LauncherApps[i] : "";
            var face = new Grid { Width = 34, Height = 34 };
            if (path.Length > 0 && ShellIcons.Get(path, 48) is BitmapSource icon) face.Children.Add(new Image { Source = icon, Width = 28, Height = 28 });
            else
            {
                var mark = new TextBlock { Text = path.Length > 0 ? System.IO.Path.GetFileNameWithoutExtension(path)[..1] : "+", FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                mark.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                face.Children.Add(mark);
            }
            var b = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("WideTile"), Content = face, Padding = new Thickness(0), Height = 44,
                ToolTip = path.Length > 0 ? System.IO.Path.GetFileNameWithoutExtension(path) + "\nRight-click to remove" : "Add an app or file",
            };
            b.Click += (_, _) => UseSlot(index);
            b.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                if (index < settings.LauncherApps.Count) { settings.LauncherApps[index] = ""; SaveState(); DrawSlots(); }
            };
            SlotRow.Children.Add(b);
        }
    }

    void UseSlot(int i)
    {
        while (settings.LauncherApps.Count < Slots) settings.LauncherApps.Add("");
        var path = settings.LauncherApps[i];
        if (path.Length > 0) { OpenShell(path); return; }
        Collapse();
        var pick = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Add to the launcher", DereferenceLinks = false, Filter = "Apps, shortcuts and files|*.*",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
        };
        if (pick.ShowDialog() != true) return;
        settings.LauncherApps[i] = pick.FileName;
        SaveState();
        DrawSlots();
        Expand("tools");
    }

    async void FullShot_Click(object s, RoutedEventArgs e)
    {
        Collapse();
        await Task.Delay(350);
        try
        {
            var area = System.Windows.Forms.SystemInformation.VirtualScreen;
            using var shot = new System.Drawing.Bitmap(area.Width, area.Height);
            using (var g = System.Drawing.Graphics.FromImage(shot)) g.CopyFromScreen(area.Left, area.Top, 0, 0, area.Size);
            var folder = CaptureFolder();
            Directory.CreateDirectory(folder);
            var path = System.IO.Path.Combine(folder, $"Screen {DateTime.Now:yyyy-MM-dd HH-mm-ss}.png");
            shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            shelf.Add(new ShelfItem(path));
            SaveState();
            Notify(CameraGlyph, "Screen captured", "Saved to captures and added to the shelf");
        }
        catch { ShowHud(CameraGlyph, "Could not capture the screen", null, ""); }
    }

    /// <summary>Windows 11's own recorder (Snipping Tool) opens on Win+Shift+R.</summary>
    async void Record_Click(object s, RoutedEventArgs e)
    {
        Collapse();
        await Task.Delay(300);
        byte[] keys = { 0x5B, 0x10, 0x52 }; // Win, Shift, R
        foreach (var k in keys) keybd_event(k, 0, 0, UIntPtr.Zero);
        foreach (var k in keys.Reverse()) keybd_event(k, 0, 2, UIntPtr.Zero);
    }

    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
}
