using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Devices.Radios;

namespace MonnyNotch;

/// <summary>The Controls tab: switches, sliders, battery, output device and screenshot.</summary>
public partial class MainWindow
{
    static readonly string MicOnGlyph = ((char)0xE720).ToString(), MicOffGlyph = ((char)0xEC54).ToString(),
        ChargingGlyph = ((char)0xEA93).ToString(), BatteryGlyph = ((char)0xEBAA).ToString(), CameraGlyph = ((char)0xE722).ToString();

    readonly AudioEndpoint mic = new(capture: true);
    bool? lastMicMute;
    bool refreshingControls;
    DateTime captureUntil = DateTime.MinValue;
    int captureRetries;
    int pendingBrightness = -1;
    bool brightnessBusy;

    async Task RefreshControlsAsync()
    {
        if (refreshingControls) return;
        refreshingControls = true;
        try
        {
            RefreshMicTile();
            QuietTile.IsChecked = settings.Quiet;
            QuietSub.Text = settings.Quiet ? "On" : "Off";
            SyncVolumeSliders();

            var (text, time, charging) = SystemControls.BatteryLine();
            BatteryRowText.Text = text;
            BatteryRowTime.Text = time;
            var power = System.Windows.Forms.SystemInformation.PowerStatus;
            BatteryRowIcon.Level = Math.Clamp(power.BatteryLifePercent, 0, 1) * 100;
            BatteryRowIcon.Plugged = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            OutputName.Text = audio.DeviceName() ?? "No output";

            var wifi = await SystemControls.GetRadioAsync(RadioKind.WiFi);
            var name = wifi.On ? await Task.Run(SystemControls.WifiName) : null;
            ShowRadio(WifiTile, WifiSub, wifi, name ?? "On");
            var bt = await SystemControls.GetRadioAsync(RadioKind.Bluetooth);
            ShowRadio(BtTile, BtSub, bt, "On");

            var bright = await Task.Run(SystemControls.GetBrightness);
            BrightRow.Visibility = bright.HasValue ? Visibility.Visible : Visibility.Collapsed;
            if (bright is int b && !brightnessBusy && Mouse.Captured == null)
            {
                syncingSliders = true;
                BrightSlider.Value = b;
                syncingSliders = false;
                BrightOut.Text = b.ToString();
            }
        }
        finally { refreshingControls = false; }
    }

    static void ShowRadio(ToggleButton tile, System.Windows.Controls.TextBlock sub, SystemControls.RadioInfo r, string onText)
    {
        tile.IsEnabled = r.Available;
        tile.IsChecked = r.On;
        sub.Text = !r.Available ? "None" : r.On ? onText : "Off";
    }

    async void Wifi_Click(object s, RoutedEventArgs e) => await ToggleRadioAsync(RadioKind.WiFi, WifiTile, WifiSub);
    async void Bluetooth_Click(object s, RoutedEventArgs e) => await ToggleRadioAsync(RadioKind.Bluetooth, BtTile, BtSub);

    /// <summary>Right-click a quick setting (Wi-Fi, Bluetooth, sound, brightness, notifications) for its full Windows page.</summary>
    void MoreSettings_RightClick(object s, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (s is not FrameworkElement f || f.Tag is not string uri) return;
        e.Handled = true;
        OpenShell(uri);
    }

    async Task ToggleRadioAsync(RadioKind kind, ToggleButton tile, System.Windows.Controls.TextBlock sub)
    {
        bool on = tile.IsChecked == true;
        sub.Text = on ? "Turning on" : "Turning off";
        if (!await SystemControls.SetRadioAsync(kind, on)) { sub.Text = "Not allowed"; return; }
        await Task.Delay(700);
        await RefreshControlsAsync();
    }

    void Mic_Click(object s, RoutedEventArgs e)
    {
        mic.ToggleMute();
        RefreshMicTile();
    }

    void RefreshMicTile()
    {
        var (_, muted, ok) = mic.GetVolume();
        MicTile.IsEnabled = ok;
        ShowMicState(ok && !muted, !ok ? "None" : muted ? "Muted" : "On");
    }

    void ShowMicState(bool live, string sub)
    {
        MicTile.IsChecked = live;
        MicSub.Text = sub;
        MicIcon.Text = sub == "Muted" ? MicOffGlyph : MicOnGlyph;
        if (sub == "Muted") MicIcon.Foreground = (Brush)FindResource("Alert");
        else MicIcon.ClearValue(System.Windows.Controls.TextBlock.ForegroundProperty);
    }

    void CheckMic()
    {
        var (_, muted, ok) = mic.GetVolume();
        if (!ok) { lastMicMute = null; return; }
        if (lastMicMute.HasValue && muted != lastMicMute)
        {
            if (settings.ShowMicHud) ShowMicHud(muted);
            if (mode == Mode.Expanded && currentTab == "controls") RefreshMicTile();
        }
        lastMicMute = muted;
    }

    void ShowMicHud(bool muted) =>
        ShowHud(muted ? MicOffGlyph : MicOnGlyph, muted ? "Microphone muted" : "Microphone on", null, "", muted ? (Brush)FindResource("Alert") : null);

    void Quiet_Click(object s, RoutedEventArgs e)
    {
        settings.Quiet = QuietTile.IsChecked == true;
        QuietSub.Text = settings.Quiet ? "On" : "Off";
        SaveState();
    }

    void Brightness_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        BrightOut.Text = Math.Round(e.NewValue).ToString();
        if (syncingSliders) return;
        pendingBrightness = (int)Math.Round(e.NewValue);
        _ = ApplyBrightnessAsync();
    }

    /// <summary>WMI is slow, so only the newest slider position is sent, one call at a time.</summary>
    async Task ApplyBrightnessAsync()
    {
        if (brightnessBusy) return;
        brightnessBusy = true;
        while (pendingBrightness >= 0)
        {
            int level = pendingBrightness;
            pendingBrightness = -1;
            await Task.Run(() => SystemControls.SetBrightness(level));
        }
        brightnessBusy = false;
    }

    // ------------------------------------------------------------------ screenshot

    async void Screenshot_Click(object s, RoutedEventArgs e)
    {
        Collapse();
        await Task.Delay(250); // let the card get out of the picture
        captureUntil = DateTime.Now.AddSeconds(60);
        captureRetries = 0;
        try { Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); }
        catch { captureUntil = DateTime.MinValue; ShowHud(CameraGlyph, "Screenshot tool not available", null, ""); }
    }

    /// <summary>Called on a clipboard change while we are waiting for the snip to arrive.</summary>
    bool TryTakeCapture()
    {
        if (DateTime.Now > captureUntil) return false;
        try
        {
            if (!Clipboard.ContainsImage()) return false;
            var png = (Clipboard.GetData("PNG") as MemoryStream)?.ToArray();
            var img = Clipboard.GetImage();
            if (img == null) return false;
            img.Freeze();
            captureUntil = DateTime.MinValue;
            AddClip(new ClipItem { Kind = "image", Image = img, Text = $"Screenshot {img.PixelWidth} × {img.PixelHeight}" });
            SaveCapture(img, png, CaptureFolder());
            return true;
        }
        catch
        {
            if (captureRetries++ < 4) _ = RetryCaptureAsync(); // clipboard still held by the snipping tool
            return false;
        }
    }

    async Task RetryCaptureAsync()
    {
        await Task.Delay(300);
        TryTakeCapture();
    }

    string CaptureFolder() => Directory.Exists(Path.GetPathRoot(settings.CaptureFolder))
        ? settings.CaptureFolder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "MiNotch");

    void SaveCapture(BitmapSource img, byte[]? png, string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"Screenshot {DateTime.Now:yyyy-MM-dd HH-mm-ss}.png");
            if (png != null) File.WriteAllBytes(path, png);
            else
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(img, PixelFormats.Bgr32, null, 0))); // clipboard alpha is often empty
                using var fs = File.Create(path);
                enc.Save(fs);
            }
            shelf.Add(new ShelfItem(path));
            SaveState();
            Notify(CameraGlyph, "Screenshot copied to clipboard", "Saved to captures and added to the shelf");
        }
        catch { Notify(CameraGlyph, "Screenshot copied to clipboard", "Could not save a file copy"); }
    }
}
