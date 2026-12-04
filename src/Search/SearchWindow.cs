using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

internal sealed record SearchHit(string Title, string Detail, string Kind, string? IconPath, Action Run, Action? Reveal = null);

/// <summary>
/// Quick search: apps, Windows settings pages, sums, and files through Everything. The window is built once
/// at startup and only hidden afterwards, so it appears at once.
/// </summary>
internal sealed class SearchWindow : Window
{
    const int Shown = 7;

    static readonly (string title, string uri)[] Pages =
    {
        ("Bluetooth and devices", "ms-settings:bluetooth"), ("Wi-Fi settings", "ms-settings:network-wifi"), ("Sound settings", "ms-settings:sound"),
        ("Display settings", "ms-settings:display"), ("Battery and power", "ms-settings:powersleep"), ("Installed apps", "ms-settings:appsfeatures"),
        ("Windows Update", "ms-settings:windowsupdate"), ("Taskbar settings", "ms-settings:taskbar"), ("Startup apps", "ms-settings:startupapps"),
    };

    static volatile List<(string name, string id)> apps = new();
    readonly TextBox box;
    readonly StackPanel list = new();
    readonly TextBlock foot;
    readonly Action openSettings;
    readonly Dictionary<string, BitmapSource?> icons = new(StringComparer.OrdinalIgnoreCase);
    Everything? everything;
    List<SearchHit> hits = new(), local = new();
    int selected;

    public SearchWindow(Action openSettings)
    {
        this.openSettings = openSettings;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; Width = 580; SizeToContent = SizeToContent.Height; Title = "MiNotch Search";
        FontFamily = (FontFamily)Application.Current.FindResource("UI");

        box = new TextBox { FontSize = 18, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(6, 4, 6, 4) };
        box.SetResourceReference(TextBox.ForegroundProperty, "Ink");
        box.SetResourceReference(TextBox.CaretBrushProperty, "Accent");
        System.Windows.Automation.AutomationProperties.SetName(box, "Search apps, files and settings");
        var holder = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 6, 8, 6), Child = box };
        holder.SetResourceReference(Border.BackgroundProperty, "Card");
        foot = new TextBlock { FontSize = 11, Margin = new Thickness(4, 6, 4, 0), HorizontalAlignment = HorizontalAlignment.Center };
        foot.SetResourceReference(TextBlock.ForegroundProperty, "Muted");

        var stack = new StackPanel();
        stack.Children.Add(holder);
        stack.Children.Add(list);
        stack.Children.Add(foot);
        var card = new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), Padding = new Thickness(10), Child = stack };
        card.SetResourceReference(Border.BackgroundProperty, "DockFill");
        card.SetResourceReference(Border.BorderBrushProperty, "Hairline");
        Content = card;

        box.TextChanged += (_, _) => Search();
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) => Hide();
    }

    /// <summary>Reads the list of installed apps in the background, once.</summary>
    public static void IndexApps()
    {
        var t = new Thread(() =>
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
                var found = new List<(string, string)>();
                foreach (dynamic item in shell.NameSpace("shell:AppsFolder").Items()) found.Add(((string)item.Name, (string)item.Path));
                apps = found;
            }
            catch { }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    /// <summary>Creates the window handle ahead of the first use.</summary>
    public void Prepare()
    {
        if (everything != null) return;
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).EnsureHandle())!;
        everything = new Everything(source);
        everything.Results += AddFiles;
        everything.Query("monnynotch", 1); // the first question is the slow one, so ask it now
    }

    public void Toggle()
    {
        if (IsVisible) { Hide(); return; }
        Prepare();
        if (!Everything.Running) FileIndex.Refresh();
        var screen = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
        double k = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        Left = (screen.Left + screen.Width / 2.0) / k - Width / 2;
        Top = (screen.Top + screen.Height * 0.22) / k;
        box.Text = "";
        Search();
        Show();
        Activate();
        Native.SetForegroundWindow(new WindowInteropHelper(this).Handle);
        box.Focus();
    }

    void Search()
    {
        var q = box.Text.Trim();
        local = new List<SearchHit>();
        if (Sum(q) is string answer)
            local.Add(new SearchHit(answer, "Enter copies the answer", "=", null, () => Clipboard.SetText(answer)));
        var matching = apps.Where(a => q.Length == 0 || a.name.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(a => a.name.Length).Take(q.Length == 0 ? Shown : 4);
        foreach (var (name, id) in matching)
            local.Add(new SearchHit(name, "Application", "APP", @"shell:AppsFolder\" + id, () => Process.Start("explorer.exe", $"\"shell:AppsFolder\\{id}\"")));
        if (q.Length > 1)
        {
            if ("monnynotch settings".Contains(q, StringComparison.OrdinalIgnoreCase))
                local.Add(new SearchHit("MiNotch settings", "Change look and features", "SET", null, openSettings));
            foreach (var (title, uri) in Pages.Where(p => p.title.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(2))
                local.Add(new SearchHit(title, "Windows settings", "SET", null, () => Open(uri)));
        }
        selected = 0;
        bool asked = q.Length > 1 && everything?.Query(q) == true;
        foot.Text = asked || q.Length <= 1 ? (Everything.Running ? "Files by Everything  ·  Ctrl+Enter shows the folder" : "Start Everything to find files too") : "Everything is not running, so no files";
        Draw(local);
        if (!asked && q.Length > 1)
        {
            AddFiles(FileIndex.Find(q));
            foot.Text = "Searching your Desktop, Documents, Downloads, Pictures and Videos";
        }
    }

    void AddFiles(List<FileHit> files)
    {
        var q = box.Text.Trim();
        var best = files
            .OrderBy(f => f.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(f => f.Folder.Contains("\\AppData\\", StringComparison.OrdinalIgnoreCase) || f.Folder.Contains("\\ProgramData\\", StringComparison.OrdinalIgnoreCase) || f.Folder.StartsWith("C:\\Windows", StringComparison.OrdinalIgnoreCase) || f.Folder.Contains('$') ? 1 : 0)
            .ThenBy(f => f.Folder.Length)
            .Take(Math.Max(3, Shown - local.Count))
            .Select(f => new SearchHit(f.Name, f.Folder, f.IsFolder ? "DIR" : Ext(f.Name), f.FullPath, () => Open(f.FullPath),
                () => Process.Start("explorer.exe", $"/select,\"{f.FullPath}\"")));
        Draw(local.Concat(best).ToList());
    }

    static string Ext(string name)
    {
        var e = System.IO.Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
        return e.Length is > 0 and <= 4 ? e : "FILE";
    }

    static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
    }

    internal static string? Sum(string q)
    {
        if (q.Length < 3 || q.IndexOfAny(new[] { '+', '-', '*', '/' }) < 1 || q.Any(c => !"0123456789+-*/(). ".Contains(c))) return null;
        try
        {
            // decimals, so that 7/2 is 3.5 and not 3
            var typed = System.Text.RegularExpressions.Regex.Replace(q, @"(?<![\d.])(\d+)(?![\d.])", "$1.0");
            var v = Convert.ToDouble(new DataTable().Compute(typed, null), CultureInfo.InvariantCulture);
            return double.IsFinite(v) ? v.ToString("0.##########", CultureInfo.InvariantCulture) : null;
        }
        catch { return null; }
    }

    void Draw(List<SearchHit> found)
    {
        hits = found.Take(Shown + 2).ToList();
        selected = Math.Clamp(selected, 0, Math.Max(0, hits.Count - 1));
        list.Children.Clear();
        for (int i = 0; i < hits.Count; i++) list.Children.Add(Row(hits[i], i));
        Mark();
    }

    Border Row(SearchHit hit, int index)
    {
        var line = new DockPanel();
        BitmapSource? icon = null;
        if (hit.IconPath != null && !icons.TryGetValue(hit.IconPath, out icon)) icons[hit.IconPath] = icon = ShellIcons.Get(hit.IconPath, 48);
        FrameworkElement face;
        if (icon != null) face = new Image { Source = icon, Width = 26, Height = 26 };
        else
        {
            var kind = new TextBlock { Text = hit.Kind, FontSize = 9.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            kind.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            var chip = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Child = kind };
            chip.SetResourceReference(Border.BackgroundProperty, "Card2");
            face = chip;
        }
        DockPanel.SetDock(face, Dock.Left);
        line.Children.Add(face);
        var title = new TextBlock { Text = hit.Title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        var detail = new TextBlock { Text = hit.Detail, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var words = new StackPanel { Margin = new Thickness(11, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(title);
        words.Children.Add(detail);
        line.Children.Add(words);
        var row = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 3, 0, 0), Child = line, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        row.MouseMove += (_, _) => { if (selected != index) { selected = index; Mark(); } };
        row.MouseLeftButtonUp += (_, _) => { selected = index; Run(false); };
        return row;
    }

    void Mark()
    {
        for (int i = 0; i < list.Children.Count; i++)
        {
            var row = (Border)list.Children[i];
            if (i == selected) row.SetResourceReference(Border.BackgroundProperty, "GoldSoft");
            else row.Background = Brushes.Transparent;
        }
    }

    void Run(bool reveal)
    {
        if (selected >= hits.Count) return;
        var hit = hits[selected];
        Hide();
        try { if (reveal && hit.Reveal != null) hit.Reveal(); else hit.Run(); } catch { }
    }

    void OnKey(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Hide();
        else if (e.Key == Key.Down) { selected = Math.Min(selected + 1, hits.Count - 1); Mark(); }
        else if (e.Key == Key.Up) { selected = Math.Max(selected - 1, 0); Mark(); }
        else if (e.Key == Key.Enter) Run((Keyboard.Modifiers & ModifierKeys.Control) != 0);
        else return;
        e.Handled = true;
    }

    /// <summary>For --selftest: type a word, wait for the answers, and draw the window off screen.</summary>
    public async Task SnapshotAsync(string file, string text)
    {
        Prepare();
        await Task.Delay(2500); // the app list loads in the background
        ShowActivated = false;
        Left = -3000; Top = 0;
        Show();
        box.Text = text;
        await Task.Delay(1500);
        UpdateLayout();
        var face = (FrameworkElement)Content;
        var pic = new RenderTargetBitmap((int)face.ActualWidth, (int)face.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        pic.Render(face);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(pic));
        using (var to = System.IO.File.Create(file)) png.Save(to);
        Hide();
    }

    /// <summary>For --bench: time from asking Everything to having its answer, without showing the window.</summary>
    public async Task<double?> TimeFileQueryAsync(string text)
    {
        Prepare();
        var done = new TaskCompletionSource();
        void Got(List<FileHit> _) => done.TrySetResult();
        everything!.Results += Got;
        var clock = Stopwatch.StartNew();
        try
        {
            if (!everything.Query(text)) return null;
            return await Task.WhenAny(done.Task, Task.Delay(3000)) == done.Task ? clock.Elapsed.TotalMilliseconds : null;
        }
        finally { everything.Results -= Got; }
    }
}
