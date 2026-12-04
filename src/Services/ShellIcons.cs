using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

/// <summary>
/// Real app icons from Windows itself: works for .lnk shortcuts, .exe files and Store apps
/// ("shell:AppsFolder\..."), with transparency. The dock uses this; so does --export-icons.
/// </summary>
public static class ShellIcons
{
    public static BitmapSource? Get(string pathOrParsingName, int size = 64)
    {
        IntPtr hbm = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            SHCreateItemFromParsingName(pathOrParsingName, IntPtr.Zero, ref iid, out var factory);
            // ICONONLY (0x4) | BIGGERSIZEOK (0x1): the app's own icon, never a file thumbnail
            if (factory.GetImage(new SIZE { cx = size, cy = size }, 0x4 | 0x1, out hbm) != 0 || hbm == IntPtr.Zero) return null;
            return FromHBitmap(hbm);
        }
        catch { return null; }
        finally { if (hbm != IntPtr.Zero) DeleteObject(hbm); }
    }

    /// <summary>Copies a 32-bit DIB section keeping its alpha (CreateBitmapSourceFromHBitmap drops it).</summary>
    static BitmapSource? FromHBitmap(IntPtr hbm)
    {
        var bm = new BITMAP();
        if (GetObject(hbm, Marshal.SizeOf<BITMAP>(), ref bm) == 0 || bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32) return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight), stride = bm.bmWidthBytes;
        var px = new byte[stride * h];
        Marshal.Copy(bm.bmBits, px, 0, px.Length);
        if (bm.bmHeight > 0) // bottom-up rows: flip
        {
            var flipped = new byte[px.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(px, y * stride, flipped, (h - 1 - y) * stride, stride);
            px = flipped;
        }
        var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
        src.Freeze();
        return src;
    }

    public static void SavePng(BitmapSource src, string file)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(src));
        using var fs = File.Create(file);
        enc.Save(fs);
    }

    /// <summary>
    /// --export-icons &lt;dir&gt;: writes one PNG per dock pin (read from NotchPixel's settings if present,
    /// plus a few system apps) and a downscaled copy of the current wallpaper, for the design prototype.
    /// </summary>
    public static int Export(string dir)
    {
        Directory.CreateDirectory(dir);
        var items = new List<(string name, string path)>();
        try
        {
            var np = Directory.GetDirectories(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages"), "KOREINDUSTRIES.NotchPixel_*").FirstOrDefault();
            var file = np == null ? null : Path.Combine(np, "LocalCache", "Roaming", "NotchPixel", "settings.json");
            if (file != null && File.Exists(file))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                foreach (var p in doc.RootElement.GetProperty("TaskbarPins").EnumerateArray())
                    items.Add((p.GetProperty("Name").GetString() ?? "app", p.GetProperty("Path").GetString() ?? ""));
            }
        }
        catch { }
        items.Add(("Settings", @"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"));
        items.Add(("Terminal", @"shell:AppsFolder\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App"));
        items.Add(("Start", @"C:\Windows\explorer.exe"));

        var manifest = new List<object>();
        foreach (var (name, path) in items)
        {
            var bmp = Get(path, 96);
            var slug = new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
            if (bmp != null) { SavePng(bmp, Path.Combine(dir, slug + ".png")); manifest.Add(new { name, file = slug + ".png" }); }
            Console.WriteLine($"{(bmp != null ? "ok  " : "MISS")} {name}");
        }
        File.WriteAllText(Path.Combine(dir, "icons.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

        try
        {
            var wp = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
            if (!string.IsNullOrEmpty(wp) && File.Exists(wp))
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 1600; bi.UriSource = new Uri(wp); bi.EndInit();
                var enc = new JpegBitmapEncoder { QualityLevel = 78 };
                enc.Frames.Add(BitmapFrame.Create(bi));
                using var fs = File.Create(Path.Combine(dir, "wallpaper.jpg"));
                enc.Save(fs);
                Console.WriteLine("ok   wallpaper");
            }
        }
        catch (Exception e) { Console.WriteLine("MISS wallpaper: " + e.Message); }
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int size, ref BITMAP bm);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
}
