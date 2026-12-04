using System.Windows.Input;

namespace MonnyNotch;

/// <summary>Shortcuts written as text ("Ctrl+Alt+Space"), so people can choose their own.</summary>
internal static class Hotkey
{
    public static bool Parse(string text, out uint mods, out uint key)
    {
        mods = 0x4000; // no auto-repeat
        key = 0;
        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": mods |= 0x2; break;
                case "alt": mods |= 0x1; break;
                case "shift": mods |= 0x4; break;
                case "win": mods |= 0x8; break;
                case "`": key = 0xC0; break;
                case "space": key = 0x20; break;
                default:
                    if (part.Length == 1 && char.IsAsciiLetterOrDigit(part[0])) key = char.ToUpperInvariant(part[0]);
                    else if (Enum.TryParse<Key>(part, true, out var k)) key = (uint)KeyInterop.VirtualKeyFromKey(k);
                    break;
            }
        }
        return key != 0 && (mods & 0xB) != 0; // needs Ctrl, Alt or Win
    }

    /// <summary>Turns a key press into the same text, or null while only modifiers are down.</summary>
    public static string? FromPress(KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.Escape or Key.Tab) return null;
        var parts = new List<string>();
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (m.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (m.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(k switch { Key.Oem3 => "`", Key.Space => "Space", >= Key.D0 and <= Key.D9 => ((char)('0' + (k - Key.D0))).ToString(), _ => k.ToString() });
        var text = string.Join("+", parts);
        return Parse(text, out _, out _) ? text : null;
    }
}
