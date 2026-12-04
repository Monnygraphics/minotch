using Windows.Devices.Power;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;

namespace MonnyNotch;

/// <summary>Wi-Fi and Bluetooth switches, connected network name, panel brightness and battery detail.</summary>
internal static class SystemControls
{
    public record RadioInfo(bool Available, bool On);

    static async Task<Radio?> FindAsync(RadioKind kind) => (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == kind);

    public static async Task<RadioInfo> GetRadioAsync(RadioKind kind)
    {
        try { var r = await FindAsync(kind); return new RadioInfo(r != null, r?.State == RadioState.On); }
        catch { return new RadioInfo(false, false); }
    }

    public static async Task<bool> SetRadioAsync(RadioKind kind, bool on)
    {
        try
        {
            if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) return false;
            var r = await FindAsync(kind);
            return r != null && await r.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed;
        }
        catch { return false; }
    }

    /// <summary>Name of the connected wireless network, from its Windows profile (no location permission needed).</summary>
    public static string? WifiName()
    {
        try
        {
            return NetworkInformation.GetConnectionProfiles()
                .FirstOrDefault(p => p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None)?.ProfileName;
        }
        catch { return null; }
    }

    // Brightness goes through WMI's scripting object, so no extra package is needed.
    static dynamic Wmi()
    {
        dynamic locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator")!)!;
        return locator.ConnectServer(".", @"root\WMI");
    }

    /// <summary>Built-in panel brightness 0-100, or null when the screen does not support it.</summary>
    public static int? GetBrightness()
    {
        try
        {
            foreach (dynamic o in Wmi().ExecQuery("SELECT * FROM WmiMonitorBrightness WHERE Active=TRUE"))
                return Convert.ToInt32(o.Properties_.Item("CurrentBrightness").Value);
        }
        catch { }
        return null;
    }

    public static void SetBrightness(int level)
    {
        try
        {
            foreach (dynamic m in Wmi().ExecQuery("SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
            {
                dynamic args = m.Methods_.Item("WmiSetBrightness").InParameters.SpawnInstance_();
                args.Properties_.Item("Timeout").Value = 1;
                args.Properties_.Item("Brightness").Value = (byte)Math.Clamp(level, 0, 100);
                m.ExecMethod_("WmiSetBrightness", args);
            }
        }
        catch { }
    }

    /// <summary>One line for the battery row, plus the time left (to empty, or to full while charging).</summary>
    public static (string text, string time, bool charging) BatteryLine()
    {
        var p = System.Windows.Forms.SystemInformation.PowerStatus;
        bool ac = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        if (p.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery))
            return ("No battery, on mains power", "", ac);
        int pct = (int)Math.Round(p.BatteryLifePercent * 100);
        bool charging = ac && pct < 100;
        double hours = 0;
        try
        {
            var r = Battery.AggregateBattery.GetReport();
            if (r.ChargeRateInMilliwatts is int rate && r.RemainingCapacityInMilliwattHours is int left)
            {
                if (rate > 0 && charging && r.FullChargeCapacityInMilliwattHours is int full) hours = (full - left) / (double)rate;
                else if (rate < 0 && !ac) hours = left / (double)-rate;
            }
        }
        catch { }
        if (hours <= 0 && !ac && p.BatteryLifeRemaining > 0) hours = p.BatteryLifeRemaining / 3600.0;
        var span = TimeSpan.FromHours(Math.Clamp(hours, 0, 99));
        string time = span.TotalMinutes < 1 ? "" : (span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes}m" : $"{span.Minutes}m") + (charging ? " to full" : " left");
        string state = charging ? "charging" : ac ? "plugged in" : "on battery";
        return ($"Battery {pct}%, {state}", time, charging);
    }
}
