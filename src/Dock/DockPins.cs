using System.Text.Json;

namespace MonnyNotch;

public sealed class DockPin
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
}

/// <summary>A pin plus what we need to recognise its running windows.</summary>
internal sealed class PinIdentity
{
    public DockPin Pin { get; }
    public string? Aumid { get; }
    public string? Exe { get; }
    public bool IsWebApp { get; }

    public PinIdentity(DockPin pin)
    {
        Pin = pin;
        const string apps = @"shell:AppsFolder\";
        if (pin.Path.StartsWith(apps, StringComparison.OrdinalIgnoreCase)) { Aumid = pin.Path[apps.Length..]; return; }
        if (pin.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { Exe = pin.Path; return; }
        if (!pin.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return;
        Aumid = AppWindows.ShortcutAumid(pin.Path);
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(pin.Path);
            string target = link.TargetPath, args = link.Arguments;
            if (!string.IsNullOrEmpty(target)) Exe = target;
            IsWebApp = args.Contains("--app", StringComparison.OrdinalIgnoreCase);
        }
        catch { }
        if (Aumid == "Microsoft.Windows.Explorer") Exe = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    }

    public bool Owns(AppWindow w)
    {
        if (Aumid != null && string.Equals(Aumid, w.Aumid, StringComparison.OrdinalIgnoreCase)) return true;
        // Browser web apps share the browser's exe, so they only ever match by app id.
        if (IsWebApp || Exe == null || w.Exe == null || (w.Aumid?.Contains("_crx_") ?? false)) return false;
        return string.Equals(System.IO.Path.GetFileName(Exe), System.IO.Path.GetFileName(w.Exe), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>First run: start from the pins already kept in NotchPixel's own settings file, if it is installed.</summary>
    public static List<DockPin> FirstRun()
    {
        try
        {
            var packages = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
            var np = Directory.GetDirectories(packages, "KOREINDUSTRIES.NotchPixel_*").FirstOrDefault();
            var file = np == null ? null : System.IO.Path.Combine(np, "LocalCache", "Roaming", "NotchPixel", "settings.json");
            if (file != null && File.Exists(file))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                return doc.RootElement.GetProperty("TaskbarPins").EnumerateArray()
                    .Select(p => new DockPin { Name = p.GetProperty("Name").GetString() ?? "App", Path = p.GetProperty("Path").GetString() ?? "" })
                    .Where(p => p.Path.Length > 0).ToList();
            }
        }
        catch { }
        // Otherwise the shortcuts already pinned to the Windows taskbar.
        try
        {
            var bar = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            var found = Directory.GetFiles(bar, "*.lnk").Select(f => new DockPin { Name = System.IO.Path.GetFileNameWithoutExtension(f), Path = f }).ToList();
            if (found.Count > 0) return found;
        }
        catch { }
        return new List<DockPin> { new() { Name = "File Explorer", Path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe") } };
    }
}
