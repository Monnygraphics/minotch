using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonnyNotch;

public sealed class ShelfItem : System.ComponentModel.INotifyPropertyChanged
{
    bool selected;
    public bool Selected
    {
        get => selected;
        set { selected = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Selected))); }
    }
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff" };
    public string Path { get; }
    public string Name { get; }
    public ImageSource? Icon { get; }

    public ShelfItem(string path)
    {
        Path = path;
        Name = System.IO.Path.GetFileName(path.TrimEnd('\\'));
        if (string.IsNullOrEmpty(Name)) Name = path;
        Icon = LoadIcon(path);
    }

    static ImageSource? LoadIcon(string path)
    {
        try
        {
            if (ImageExt.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path))
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.DecodePixelWidth = 96;
                b.UriSource = new Uri(path);
                b.EndInit();
                b.Freeze();
                return b;
            }
            var info = new Native.SHFILEINFO();
            Native.SHGetFileInfo(path, 0, ref info, (uint)System.Runtime.InteropServices.Marshal.SizeOf(info), Native.SHGFI_ICON | Native.SHGFI_LARGEICON);
            if (info.hIcon == IntPtr.Zero) return null;
            var src = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            Native.DestroyIcon(info.hIcon);
            src.Freeze();
            return src;
        }
        catch { return null; }
    }
}

public sealed class ClipItem : System.ComponentModel.INotifyPropertyChanged
{
    bool pinned;
    public bool Pinned
    {
        get => pinned;
        set { pinned = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Pinned))); }
    }
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    public string Category => Kind switch
    {
        "files" => "Files", "image" => "Image",
        _ => Uri.TryCreate(Text.Trim(), UriKind.Absolute, out var u) && u.Scheme.StartsWith("http") ? "Link" : "Text",
    };
    public Brush Tint => new SolidColorBrush(Category switch
    {
        "Files" => Color.FromRgb(0xF5, 0xA6, 0x23), "Image" => Color.FromRgb(0x3D, 0xD6, 0x68),
        "Link" => Color.FromRgb(0x5E, 0xB8, 0xF5), _ => Color.FromRgb(0xD4, 0xAF, 0x37),
    });
    public string Card => Kind == "image" ? "" : Preview;

    public string Kind { get; init; } = "text"; // text | files | image
    public string Text { get; init; } = "";
    public string[] Files { get; init; } = Array.Empty<string>();
    public BitmapSource? Image { get; init; }
    public DateTime When { get; init; } = DateTime.Now;

    public string Preview
    {
        get
        {
            var t = Text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            return t.Length > 140 ? t[..140] + "…" : t;
        }
    }
    public string Glyph => Kind switch { "files" => "", "image" => "", _ => "" };
    public string Time => When.ToString("HH:mm");
}
