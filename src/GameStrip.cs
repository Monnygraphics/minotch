using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MonnyNotch;

/// <summary>
/// A slim readout for games and renders: processor, graphics, memory, network and the clock. Clicks pass
/// straight through it. Frame rate and temperatures need rights or drivers an ordinary app does not have.
/// </summary>
internal sealed class GameStrip : Window
{
    readonly TextBlock text = new() { FontSize = 12, FontFamily = new FontFamily("Cascadia Mono, Consolas") };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly SystemStats stats = new();
    readonly Gpu gpu = new();
    long lastDown, lastUp;
    DateTime lastNet;

    public GameStrip()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false;
        ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Title = "MonnyNotch game strip";
        var card = new Border { CornerRadius = new CornerRadius(0, 0, 12, 12), Padding = new Thickness(14, 4, 14, 6), Child = text };
        card.SetResourceReference(Border.BackgroundProperty, "DockFill");
        text.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        Content = card;
        Top = 0;
        SizeChanged += (_, _) => Left = (SystemParameters.PrimaryScreenWidth - ActualWidth) / 2;
        timer.Tick += (_, _) => Read();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Read(); timer.Start(); } else timer.Stop(); };
        Closed += (_, _) => { timer.Stop(); gpu.Dispose(); };
    }

    void Read()
    {
        long down = 0, up = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var s = n.GetIPv4Statistics();
            down = Math.Max(down, s.BytesReceived);
            up = Math.Max(up, s.BytesSent);
        }
        double secs = Math.Max(0.5, (DateTime.Now - lastNet).TotalSeconds);
        string Rate(long now, long before) => lastNet == default ? "-" : Math.Max(0, now - before) / secs is var b && b > 1048576 ? $"{b / 1048576:0.0} MB/s" : $"{Math.Max(0, now - before) / secs / 1024:0} KB/s";
        var g = gpu.Read();
        text.Text = $"CPU {stats.Cpu(),3}%   GPU {(g.HasValue ? $"{g,3}%" : "  -")}   RAM {stats.Ram()}%   ↓ {Rate(down, lastDown)}   ↑ {Rate(up, lastUp)}   {DateTime.Now:HH:mm}";
        lastDown = down; lastUp = up; lastNet = DateTime.Now;
        var h = new WindowInteropHelper(this).Handle;
        if (h != IntPtr.Zero) Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var h = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(h, Native.GWL_EXSTYLE, Native.GetWindowLong(h, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20 /* click through */);
    }

    /// <summary>3D engine use across all processes, from Windows' own performance counters.</summary>
    sealed class Gpu : IDisposable
    {
        IntPtr query, counter;

        public Gpu()
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) { query = IntPtr.Zero; return; }
            if (PdhAddEnglishCounter(query, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out counter) != 0) counter = IntPtr.Zero;
            else PdhCollectQueryData(query);
        }

        public int? Read()
        {
            if (counter == IntPtr.Zero || PdhCollectQueryData(query) != 0) return null;
            int size = 0;
            PdhGetFormattedCounterArray(counter, 0x200, ref size, out _, IntPtr.Zero);
            if (size <= 0) return null;
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out int count, buffer) != 0) return null;
                int step = Marshal.SizeOf<Item>();
                double sum = 0;
                for (int i = 0; i < count; i++) sum += Marshal.PtrToStructure<Item>(buffer + i * step).Value;
                return (int)Math.Round(Math.Min(100, sum));
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        public void Dispose() { if (query != IntPtr.Zero) PdhCloseQuery(query); query = counter = IntPtr.Zero; }

        [StructLayout(LayoutKind.Sequential)] struct Item { public IntPtr Name; public uint Status; public double Value; }
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string? source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref int size, out int count, IntPtr buffer);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    }
}
