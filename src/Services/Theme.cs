using System.Windows;
using System.Windows.Media;

namespace MonnyNotch;

/// <summary>Olympus Glass, with the choices a person can make: accent colour, glass on or off, higher contrast.</summary>
internal static class Theme
{
    public static void Apply(Settings s)
    {
        Color accent;
        try { accent = (Color)ColorConverter.ConvertFromString(s.Accent); }
        catch { accent = Color.FromRgb(0xD4, 0xAF, 0x37); }
        Color A(byte a) => Color.FromArgb(a, accent.R, accent.G, accent.B);
        bool hc = s.HighContrast;

        Set("Accent", accent);
        var surface = s.Theme switch
        {
            "Black" => Color.FromRgb(0, 0, 0), "Graphite" => Color.FromRgb(0x1D, 0x1D, 0x1F), "Midnight" => Color.FromRgb(0x0C, 0x13, 0x22),
            _ => Color.FromRgb(0x0E, 0x0D, 0x0C),
        };
        bool glass = s.Theme == "Glass";
        double dense = Math.Clamp(s.GlassOpacity, 0.3, 0.95);
        Set("Glass", hc ? Colors.Black : Color.FromArgb(glass ? (byte)(dense * 255) : (byte)0xFF, surface.R, surface.G, surface.B));
        Set("DockFill", hc ? Colors.Black : Color.FromArgb(glass ? (byte)(Math.Min(1, dense + 0.08) * 255) : (byte)0xFF, surface.R, surface.G, surface.B));
        Set("Hairline", hc ? accent : s.Theme == "Black" ? Color.FromArgb(0x22, 255, 255, 255) : A(0x47));
        Set("GoldSoft", A(hc ? (byte)0x66 : (byte)0x33));
        Set("Ink", hc ? Colors.White : Color.FromRgb(0xF6, 0xF1, 0xE3));
        Set("Muted", hc ? Color.FromRgb(0xE9, 0xE3, 0xD0) : Color.FromRgb(0xA5, 0x9F, 0x8E));
        Set("Card", Color.FromArgb(hc ? (byte)0x22 : (byte)0x0E, 255, 255, 255));
        Set("Card2", Color.FromArgb(hc ? (byte)0x3A : (byte)0x1A, 255, 255, 255));
    }

    static void Set(string key, Color c)
    {
        var brush = new SolidColorBrush(c);
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }
}
