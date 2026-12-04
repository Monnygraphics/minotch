using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>What one dock button shows.</summary>
internal sealed record DockEntry(string Key, string Name, BitmapSource? Icon, bool Running, bool Active, IReadOnlyList<AppWindow> Windows, Action Click, Func<ContextMenu> Menu);

internal sealed record DockStatus(string Wifi, string Volume, int Battery, bool Plugged, string Time, string Date, BitmapSource? Art, string? Player, string? Timer, string? Ai, string AiTip);

/// <summary>
/// The bar for one monitor. It is fused to the bottom edge of the screen (flat bottom, small flares into
/// the frame). Under the mouse the icons swell a little, the top edge rises with them, a name tag appears
/// and, for open apps, live window previews. It slides down out of sight when a window needs the room.
/// </summary>
internal sealed class DockWindow : Window
{
    public const double BarH = 44;
    const double Head = 44, Flare = 12, Corner = 16, Side = 10, Spread = 36;
    readonly double IconSize, Cell, Swell, Lift, Rise;
    readonly bool previews;

    public System.Drawing.Rectangle Screen { get; }
    public bool Shown { get; private set; } = true;
    public bool Busy => menuOpen || preview != null;
    public bool Held { get; set; } // clicked: stays until a click somewhere else
    public bool PointerInPreview => preview?.IsMouseOver == true;

    sealed class AppCell
    {
        public required Border View;
        public required ScaleTransform Scale;
        public required TranslateTransform Move;
        public string Name = "";
        public DockEntry? Entry;
    }

    readonly StackPanel row = new() { Orientation = Orientation.Horizontal };
    readonly StackPanel apps = new() { Orientation = Orientation.Horizontal };
    readonly List<AppCell> cells = new();
    readonly AppCell startCell;
    readonly TextBlock wifi, volume, time, date, tagText;
    readonly BatteryIcon battery = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Border tag;
    readonly ImageBrush playerArt = new() { Stretch = Stretch.UniformToFill };
    readonly TextBlock playerGlyph;
    readonly Border playerCell, timerCell, claudeCell;
    readonly AiPulse pulse = new();
    readonly bool still;
    public Action OpenAgents = () => { };
    readonly TextBlock timerText;
    readonly System.Windows.Shapes.Path shape;
    readonly Grid body;
    readonly TranslateTransform slide = new(), tagMove = new();
    readonly DispatcherTimer anim = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
    PreviewWindow? preview;
    AppCell? hovered, previewFor;
    DateTime hoverSince, awaySince;
    double mouseX, shownX, strength;
    bool over, menuOpen;
    string signature = "";
    IntPtr hwnd;

    public DockWindow(System.Drawing.Rectangle screen, Settings settings, Action start, Action search, Action controls, Action notices, Action playPause)
    {
        Screen = screen;
        IconSize = Math.Clamp(settings.DockIconSize, 18, 30);
        Cell = IconSize + 18;
        bool moving = settings.DockSwell && !settings.ReduceMotion;
        Swell = moving ? 0.32 : 0;
        Lift = moving ? 5 : 0;
        Rise = moving ? 8 : 0;
        previews = settings.DockPreviews;
        still = settings.ReduceMotion;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight; Title = "MonnyNotch Dock";
        FontFamily = (FontFamily)Application.Current.FindResource("UI");
        Foreground = Res("Ink"); UseLayoutRounding = true;

        startCell = MakeCell(Glyph(0xF0E2, 16, "Accent"), "Start");
        startCell.View.MouseLeftButtonUp += (_, _) => start();
        row.Children.Add(startCell.View);
        row.Children.Add(apps);
        row.Children.Add(new Rectangle { Width = 1, Height = 20, Fill = Res("Hairline"), Margin = new Thickness(7, 0, 5, 0) });
        playerGlyph = Glyph(0xE768, 11, "Ink");
        var player = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        player.Children.Add(new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), Background = playerArt, Margin = new Thickness(0, 0, 7, 0) });
        player.Children.Add(playerGlyph);
        playerCell = StatusCell(player, playPause, 50);
        playerCell.Visibility = Visibility.Collapsed;
        row.Children.Add(playerCell);
        timerText = new TextBlock { FontSize = 11.5, FontFamily = (FontFamily)Application.Current.FindResource("Mono"), Foreground = Res("Accent"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        timerCell = StatusCell(timerText, controls, 52);
        timerCell.Visibility = Visibility.Collapsed;
        row.Children.Add(timerCell);
        if (settings.SearchEnabled) row.Children.Add(StatusCell(Glyph(0xE721, 12, "Ink"), search, 26));
        wifi = Glyph(0xE701, 12, "Ink"); volume = Glyph(0xE767, 12, "Ink");
        row.Children.Add(StatusCell(wifi, controls, 26));
        row.Children.Add(StatusCell(volume, controls, 26));
        row.Children.Add(StatusCell(battery, controls, 30));
        time = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        date = new TextBlock { FontSize = 9, Foreground = Res("Muted"), HorizontalAlignment = HorizontalAlignment.Center };
        var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; clock.Children.Add(time); clock.Children.Add(date);
        row.Children.Add(StatusCell(clock, controls, 70));
        claudeCell = StatusCell(pulse, () => OpenAgents(), 28);
        claudeCell.Visibility = Visibility.Collapsed;
        row.Children.Add(claudeCell);
        row.Children.Add(StatusCell(Glyph(0xEA8F, 12, "Ink"), notices, 30));
        row.VerticalAlignment = VerticalAlignment.Bottom;
        row.Margin = new Thickness(Flare + Side, 0, Flare + Side, 0);
        row.HorizontalAlignment = HorizontalAlignment.Left;

        shape = new System.Windows.Shapes.Path
        {
            Fill = Res("DockFill"), Stroke = Res("Hairline"), StrokeThickness = 1,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        tagText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold };
        tag = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xF5, 0x0E, 0x0D, 0x0C)), BorderBrush = Res("Hairline"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11), Padding = new Thickness(11, 3, 11, 4), Child = tagText, RenderTransform = tagMove,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Hidden, IsHitTestVisible = false,
        };
        var tags = new Canvas { IsHitTestVisible = false };
        tags.Children.Add(tag);
        body = new Grid { Height = Head + BarH, RenderTransform = slide };
        body.Children.Add(shape);
        body.Children.Add(row);
        body.Children.Add(tags);
        Content = body;
        body.PreviewMouseDown += (_, _) => Held = true;

        body.MouseMove += (_, e) => { over = true; mouseX = e.GetPosition(body).X; anim.Start(); };
        body.MouseLeave += (_, _) => { over = false; anim.Start(); };
        anim.Tick += (_, _) => Frame();
        row.LayoutUpdated += (_, _) => { if (Math.Abs(BarWidth - body.Width) > 0.5 || double.IsNaN(body.Width)) DrawShape(); };
        SizeChanged += (_, _) => { Place(); DrawShape(); };
    }

    static Brush Res(string key) => (Brush)Application.Current.FindResource(key);

    static TextBlock Glyph(int code, double size, string brush) => new()
    {
        Text = ((char)code).ToString(), FontFamily = (FontFamily)Application.Current.FindResource("Icons"), FontSize = size,
        Foreground = Res(brush), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    AppCell MakeCell(FrameworkElement icon, string name, params UIElement[] under)
    {
        var scale = new ScaleTransform(1, 1);
        var move = new TranslateTransform();
        var lifted = new Grid { RenderTransformOrigin = new Point(0.5, 0.7), Margin = new Thickness(0, 0, 0, 4) };
        lifted.Children.Add(icon);
        lifted.RenderTransform = new TransformGroup { Children = { scale, move } };
        var g = new Grid();
        g.Children.Add(lifted);
        foreach (var u in under) g.Children.Add(u);
        var view = new Border { Width = Cell, Height = BarH, Background = Brushes.Transparent, Child = g, Cursor = Cursors.Hand };
        return new AppCell { View = view, Scale = scale, Move = move, Name = name };
    }

    Border StatusCell(UIElement content, Action click, double width)
    {
        var b = new Border { Width = width, Height = BarH, Background = Brushes.Transparent, Child = content, Cursor = Cursors.Hand };
        b.MouseLeftButtonUp += (_, _) => click();
        return b;
    }

    public void SetStatus(DockStatus s)
    {
        wifi.Text = s.Wifi; volume.Text = s.Volume; battery.Level = s.Battery; battery.Plugged = s.Plugged;
        time.Text = s.Time; date.Text = s.Date;
        claudeCell.Visibility = s.Ai != null ? Visibility.Visible : Visibility.Collapsed;
        if (s.Ai != null) { pulse.Set(s.Ai, still); claudeCell.ToolTip = s.AiTip; }
        timerCell.Visibility = s.Timer != null ? Visibility.Visible : Visibility.Collapsed;
        if (s.Timer != null) timerText.Text = s.Timer;
        playerCell.Visibility = s.Player != null ? Visibility.Visible : Visibility.Collapsed;
        if (s.Player != null) { playerGlyph.Text = s.Player; playerArt.ImageSource = s.Art; }
    }

    public void SetApps(IReadOnlyList<DockEntry> entries)
    {
        var next = string.Join("|", entries.Select(e => $"{e.Key},{e.Running},{e.Active}"));
        if (next == signature || menuOpen) return;
        signature = next;
        ClosePreview();
        apps.Children.Clear();
        cells.Clear();
        hovered = null;
        foreach (var e in entries)
        {
            FrameworkElement icon = e.Icon != null
                ? new Image { Source = e.Icon, Width = IconSize, Height = IconSize }
                : new TextBlock { Text = e.Name.Length > 0 ? e.Name[..1] : "?", FontSize = 14, FontWeight = FontWeights.Bold, Width = IconSize, TextAlignment = TextAlignment.Center };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            var dot = new Rectangle
            {
                Width = e.Active ? 14 : 4, Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = Res(e.Active ? "Accent" : "Muted"),
                VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3),
                Visibility = e.Running ? Visibility.Visible : Visibility.Hidden,
            };
            var cell = MakeCell(icon, e.Name, dot);
            cell.Entry = e;
            cell.View.MouseLeftButtonUp += (_, _) => { ClosePreview(); e.Click(); };
            var menu = e.Menu();
            cell.View.ContextMenu = menu;
            menu.Opened += (_, _) => { menuOpen = true; ClosePreview(); };
            menu.Closed += (_, _) => menuOpen = false;
            cells.Add(cell);
            apps.Children.Add(cell.View);
        }
    }

    IEnumerable<AppCell> AllCells() => cells.Prepend(startCell);

    double CentreOf(AppCell c) => c.View.TranslatePoint(new Point(Cell / 2, 0), body).X;

    /// <summary>One step of the hover motion; the timer stops itself once everything is at rest.</summary>
    void Frame()
    {
        bool held = over || preview != null;
        strength += ((held ? 1 : 0) - strength) * 0.25;
        if (over) shownX = strength < 0.05 ? mouseX : shownX + (mouseX - shownX) * 0.45;

        AppCell? nearest = null;
        foreach (var c in AllCells())
        {
            double at = CentreOf(c), f = Math.Exp(-Math.Pow((at - shownX) / Spread, 2)) * strength;
            c.Scale.ScaleX = c.Scale.ScaleY = 1 + Swell * f;
            c.Move.Y = -Lift * f;
            if (over && Math.Abs(at - mouseX) <= Cell / 2) nearest = c;
        }
        if (over && nearest != hovered) { hovered = nearest; hoverSince = DateTime.Now; }
        if (!over) hovered = null;
        UpdatePreview();

        var target = previewFor ?? hovered;
        bool showTag = preview == null && target != null && over;
        tag.Visibility = showTag ? Visibility.Visible : Visibility.Hidden;
        if (showTag)
        {
            tagText.Text = target!.Name;
            tag.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            tagMove.X = Math.Clamp(CentreOf(target) - tag.DesiredSize.Width / 2, 0, Math.Max(0, body.ActualWidth - tag.DesiredSize.Width));
            tagMove.Y = Head - Rise - 28;
        }
        DrawShape();

        if (!held && strength < 0.01)
        {
            strength = 0;
            foreach (var c in AllCells()) { c.Scale.ScaleX = c.Scale.ScaleY = 1; c.Move.Y = 0; }
            DrawShape();
            anim.Stop();
        }
    }

    void UpdatePreview()
    {
        bool onPreview = preview?.IsMouseOver == true;
        if (preview != null)
        {
            if (onPreview || (over && hovered == previewFor)) awaySince = DateTime.Now;
            else if ((DateTime.Now - awaySince).TotalMilliseconds > 280) ClosePreview();
        }
        if (!previews || !over || menuOpen || hovered?.Entry is not { Windows.Count: > 0 } entry || hovered == previewFor) return;
        if ((DateTime.Now - hoverSince).TotalMilliseconds < (preview == null ? 450 : 150)) return;
        ClosePreview();
        var cell = hovered!;
        double k = Scale;
        var w = new PreviewWindow(entry.Windows, entry.Icon, ClosePreview);
        double mid = Left + CentreOf(cell);
        w.Left = Math.Clamp(mid - w.Width / 2, Screen.Left / k + 4, Math.Max(Screen.Left / k + 4, Screen.Right / k - w.Width - 4));
        w.Top = Screen.Bottom / k - BarH - Rise - w.Height - 6;
        w.MouseEnter += (_, _) => anim.Start();
        w.MouseLeave += (_, _) => anim.Start();
        preview = w;
        previewFor = cell;
        awaySince = DateTime.Now;
        w.Show();
    }

    public void ClosePreview()
    {
        var w = preview;
        preview = null;
        previewFor = null;
        hoverSince = DateTime.Now;
        w?.Close();
        if (w != null) anim.Start();
    }

    /// <summary>The width its buttons actually need (hidden ones need none).</summary>
    double BarWidth => row.Children.OfType<FrameworkElement>().Sum(c => c.DesiredSize.Width) + 2 * (Flare + Side);

    /// <summary>The bar outline: flares into the frame, rounded shoulders, and a top edge that rises under the mouse.</summary>
    void DrawShape()
    {
        double width = BarWidth, bottom = Head + BarH, top = Head + 0.5;
        if (width <= 2 * (Flare + Side)) return;
        double left = Flare, right = width - Flare;
        double Y(double x) => top - Rise * strength * Math.Exp(-Math.Pow((x - shownX) / (Spread * 1.25), 2));
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            var arc = new Size(Flare, Flare);
            g.BeginFigure(new Point(0, bottom), true, false);
            g.ArcTo(new Point(left, bottom - Flare), arc, 0, false, SweepDirection.Counterclockwise, true, true);
            g.LineTo(new Point(left, Y(left) + Corner), true, true);
            g.QuadraticBezierTo(new Point(left, Y(left)), new Point(left + Corner, Y(left + Corner)), true, true);
            for (double x = left + Corner + 4; x < right - Corner; x += 4) g.LineTo(new Point(x, Y(x)), true, true);
            g.LineTo(new Point(right - Corner, Y(right - Corner)), true, true);
            g.QuadraticBezierTo(new Point(right, Y(right)), new Point(right, Y(right) + Corner), true, true);
            g.LineTo(new Point(right, bottom - Flare), true, true);
            g.ArcTo(new Point(width, bottom), arc, 0, false, SweepDirection.Counterclockwise, true, true);
        }
        shape.Data = geo;
        body.Width = width;
    }

    /// <summary>For --selftest: hold the hover pose over one app.</summary>
    public void PoseHover(int index)
    {
        UpdateLayout();
        if (index >= cells.Count) return;
        over = true; strength = 1; mouseX = shownX = CentreOf(cells[index]);
        hovered = cells[index]; hoverSince = DateTime.Now.AddMinutes(1);
        Frame();
        anim.Stop();
        UpdateLayout();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hwnd = new WindowInteropHelper(this).Handle;
        int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
        Place();
    }

    protected override void OnClosed(EventArgs e)
    {
        anim.Stop();
        preview?.Close();
        base.OnClosed(e);
    }

    public double Scale => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;

    void Place()
    {
        double k = Scale;
        Left = (Screen.Left + Screen.Width / 2.0) / k - ActualWidth / 2;
        Top = Screen.Bottom / k - Head - BarH;
    }

    /// <summary>The bar's footprint in screen pixels, whether or not it is showing.</summary>
    public Native.RECT Footprint()
    {
        double k = Scale, half = Math.Max(ActualWidth, 200) * k / 2, mid = Screen.Left + Screen.Width / 2.0;
        return new Native.RECT { Left = (int)(mid - half), Right = (int)(mid + half), Top = (int)(Screen.Bottom - BarH * k), Bottom = Screen.Bottom };
    }

    public void BringToFront()
    {
        if (hwnd != IntPtr.Zero && preview == null) Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    public void SetShown(bool shown)
    {
        if (shown == Shown) return;
        Shown = shown;
        if (shown) { Show(); BringToFront(); }
        else { ClosePreview(); over = false; anim.Start(); }
        var move = new DoubleAnimation(shown ? 0 : BarH + 2, TimeSpan.FromMilliseconds(shown ? 220 : 180))
        { EasingFunction = new CubicEase { EasingMode = shown ? EasingMode.EaseOut : EasingMode.EaseIn } };
        if (!shown) move.Completed += (_, _) => { if (!Shown) Hide(); }; // gone entirely, so nothing blocks clicks
        slide.BeginAnimation(TranslateTransform.YProperty, move);
    }
}
