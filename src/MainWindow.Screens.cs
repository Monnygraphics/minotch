using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>
/// A notch on every screen. There is still one island: the other screens carry a slim stand-in, and resting
/// on it brings the real island over. It goes home to the main screen when it closes.
/// </summary>
public partial class MainWindow
{
    readonly List<NotchStub> stubs = new();
    System.Drawing.Rectangle? visiting; // set while the island is on another screen

    System.Drawing.Rectangle HomeScreen => System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
    System.Drawing.Rectangle At => visiting ?? HomeScreen;

    /// <summary>The top centre of the screen the island is on, in device-independent pixels.</summary>
    Point TopCentre()
    {
        double k = Scale();
        return new Point((At.Left + At.Width / 2.0) / k, At.Top / k);
    }

    void BuildStubs()
    {
        foreach (var s in stubs) s.Close();
        stubs.Clear();
        if (selfTest || ReadOnly || !settings.IslandEnabled || !settings.IslandAllScreens || settings.HiddenUntilHover) return;
        foreach (var screen in System.Windows.Forms.Screen.AllScreens.Where(x => !x.Primary))
        {
            var stub = new NotchStub(screen.Bounds, settings, Visit);
            stubs.Add(stub);
            stub.Show();
        }
    }

    void Visit(System.Drawing.Rectangle screen)
    {
        if (mode == Mode.Alert) return;
        visiting = screen;
        PlaceWindow();
        foreach (var s in stubs) s.Stand(s.Screen != screen);
        Expand(null);
        engaged = true;
        BringToFront();
    }

    void GoHome()
    {
        if (visiting == null) return;
        visiting = null;
        PlaceWindow();
        foreach (var s in stubs) s.Stand(true);
    }

    sealed class NotchStub : Window
    {
        public System.Drawing.Rectangle Screen { get; }
        readonly DispatcherTimer wait = new();
        bool armed = true;

        public NotchStub(System.Drawing.Rectangle screen, Settings s, Action<System.Drawing.Rectangle> visit)
        {
            Screen = screen;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
            ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Title = "MonnyNotch stand-in";
            bool line = s.RestAsLine;
            Width = line ? 200 : 202;
            Height = line ? 8 : 42;
            var shape = new Border
            {
                Width = line ? 190 : 200, Height = line ? 5 : 34, VerticalAlignment = VerticalAlignment.Top, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, line || s.NotchShape ? 0 : 6, 0, 0),
                CornerRadius = s.NotchShape || line ? new CornerRadius(0, 0, line ? 3 : 17, line ? 3 : 17) : new CornerRadius(17),
            };
            shape.SetResourceReference(Border.BackgroundProperty, "Glass");
            shape.SetResourceReference(Border.BorderBrushProperty, "Hairline");
            Content = shape;
            wait.Interval = TimeSpan.FromMilliseconds(Math.Max(1, s.HoverDelayMs));
            wait.Tick += (_, _) => { wait.Stop(); armed = false; visit(Screen); };
            MouseEnter += (_, _) => { if (armed) wait.Start(); };
            MouseLeave += (_, _) => { wait.Stop(); armed = true; };
            MouseLeftButtonUp += (_, _) => visit(Screen);
            SourceInitialized += (_, _) =>
            {
                var h = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(h, Native.GWL_EXSTYLE, Native.GetWindowLong(h, Native.GWL_EXSTYLE) | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
                double k = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
                Left = (Screen.Left + Screen.Width / 2.0) / k - Width / 2;
                Top = Screen.Top / k;
            };
        }

        public void Stand(bool shown)
        {
            if (!shown) { wait.Stop(); Hide(); return; }
            // Coming back under a resting mouse must not call the island straight over again.
            double k = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
            armed = !(Native.GetCursorPos(out var p) && Math.Abs(p.X / k - (Left + Width / 2)) <= Width / 2 && p.Y / k - Top <= Height + 4 && p.Y / k >= Top);
            Show();
        }
    }
}
