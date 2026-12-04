using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>A widget pinned to the desktop: drag it anywhere, it stays there and behind other windows.</summary>
internal sealed class DesktopWidget : Window
{
    public string Kind { get; }
    readonly MainWindow island;
    readonly StackPanel body = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(5) };

    public DesktopWidget(string kind, MainWindow island, Settings s)
    {
        Kind = kind;
        this.island = island;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false;
        ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.Height; Width = 210; Title = "MonnyNotch widget";
        FontFamily = (FontFamily)Application.Current.FindResource("UI");
        SetResourceReference(ForegroundProperty, "Ink");

        var close = new Button { Style = (Style)Application.Current.FindResource("IconButton"), Content = ((char)0xE711).ToString(), FontSize = 8, Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Right, ToolTip = "Unpin" };
        close.Click += (_, _) => Close();
        var stack = new StackPanel();
        stack.Children.Add(close);
        stack.Children.Add(body);
        var card = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Padding = new Thickness(14, 6, 8, 12), Child = stack };
        card.SetResourceReference(Border.BackgroundProperty, "DockFill");
        card.SetResourceReference(Border.BorderBrushProperty, "Hairline");
        Content = card;

        var spots = s.WidgetPlaces.TryGetValue(kind, out var at) && at.Length == 2 ? at : null;
        Left = spots?[0] ?? 120;
        Top = spots?[1] ?? (kind == "clock" ? 120 : 260);
        if (Left < SystemParameters.VirtualScreenLeft || Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 60) Left = 120;
        card.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { }
            s.WidgetPlaces[kind] = new[] { Left, Top };
            island.SaveState();
        };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Closed += (_, _) => timer.Stop();
        Refresh();
    }

    public void Refresh()
    {
        body.Children.Clear();
        if (Kind == "clock")
        {
            body.Children.Add(new TextBlock { Text = DateTime.Now.ToString("HH:mm"), FontSize = 34, FontWeight = FontWeights.Bold });
            body.Children.Add(new TextBlock { Text = DateTime.Now.ToString("dddd d MMMM"), FontSize = 11.5, Opacity = 0.7 });
            body.Children.Add(new TextBlock { Text = island.SecondClock(), FontSize = 11.5, Margin = new Thickness(0, 4, 0, 0) });
        }
        else
        {
            body.Children.Add(new TextBlock { Text = "To do", FontSize = 13, FontWeight = FontWeights.Bold });
            if (island.Todos.Count == 0) body.Children.Add(new TextBlock { Text = "Nothing left.", FontSize = 11.5, Opacity = 0.7 });
            foreach (var t in island.Todos.Take(8)) body.Children.Add(MainWindow.TodoRow(t, island.FinishTodo, 12));
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var h = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(h, Native.GWL_EXSTYLE, Native.GetWindowLong(h, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW);
        Native.SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); // to the back
    }
}
