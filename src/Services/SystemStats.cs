using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MonnyNotch;

internal sealed class SystemStats
{
    long pIdle, pTotal;

    public int Cpu()
    {
        if (!Native.GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        long total = kernel + user; // kernel time includes idle time
        long dIdle = idle - pIdle, dTotal = total - pTotal;
        pIdle = idle; pTotal = total;
        return dTotal <= 0 ? 0 : (int)Math.Round(100.0 * (dTotal - dIdle) / dTotal);
    }

    public int Ram()
    {
        var m = new Native.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        return Native.GlobalMemoryStatusEx(ref m) ? (int)m.dwMemoryLoad : 0;
    }

    /// <summary>Battery percent (0-100) and whether it is on mains power; null percent = no battery.</summary>
    public (int? pct, bool charging) Battery()
    {
        var p = System.Windows.Forms.SystemInformation.PowerStatus;
        bool ac = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        if (p.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)) return (null, ac);
        return ((int)Math.Round(p.BatteryLifePercent * 100), ac);
    }
}

/// <summary>Current weather from Open-Meteo (free, no key, only coarse city coordinates are sent).</summary>
internal static class Weather
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    public record Result(double Temp, int Code, double Max, double Min);

    public static async Task<Result?> GetAsync(double lat, double lon)
    {
        try
        {
            var url = FormattableString.Invariant(
                $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.##}&longitude={lon:0.##}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1");
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
            var cur = doc.RootElement.GetProperty("current");
            var d = doc.RootElement.GetProperty("daily");
            return new Result(cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("weather_code").GetInt32(),
                d.GetProperty("temperature_2m_max")[0].GetDouble(), d.GetProperty("temperature_2m_min")[0].GetDouble());
        }
        catch { return null; }
    }

    public static (string text, string glyph) Describe(int code) => code switch
    {
        0 => ("Clear sky", ""),
        1 => ("Mostly clear", ""),
        2 => ("Partly cloudy", ""),
        3 => ("Overcast", ""),
        45 or 48 => ("Fog", ""),
        >= 51 and <= 57 => ("Drizzle", ""),
        >= 61 and <= 67 => ("Rain", ""),
        >= 71 and <= 77 => ("Snow", ""),
        >= 80 and <= 82 => ("Showers", ""),
        >= 95 => ("Thunderstorm", ""),
        _ => ("—", ""),
    };
}
