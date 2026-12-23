using System;
using System.Threading.Tasks;
using System.Windows.Threading;

// Windows' dark and light mode by the sun or by the clock. It switches once at each change, so a choice by hand stays until the next one.
static class AutoDark
{
    public static readonly string[] Ids = { "off", "sun", "clock" };
    static readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
    public static int Mode { get { return Math.Max(0, Array.IndexOf(Ids, Settings.Get("dark.auto", "off"))); } set { Settings.Set("dark.auto", Ids[value], "dark.at", ""); } }   // chosen just now: follow it at once
    static int was;
    public static void Start() { t.Tick += (s, e) => Look(); Sync(); Settings.Changed += Sync; }
    static void Sync() { int m = Settings.Enabled ? Mode : 0; if (m == was) return; was = m; t.IsEnabled = m > 0; if (m > 0) Look(); }

    // Which stretch of day or night this is: "2026-12-22d", "2026-12-22n". One night keeps the name of the day it began on.
    // rise and set in hours; NaN where the sun stays up or down all day, and there it is just "d" or "n"
    internal static string Part(DateTime now, double rise, double set, bool north)
    {
        if (double.IsNaN(rise) || double.IsNaN(set)) return (now.Month >= 4 && now.Month <= 9) == north ? "d" : "n";
        double h = now.TimeOfDay.TotalHours; return (h < rise ? now.AddDays(-1) : now).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + (h >= rise && h < set ? "d" : "n");
    }
    // sunrise and sunset today where the weather is, in hours, or null when the place is not known
    internal static Tuple<double, double> Sun(DateTime now) { if (double.IsNaN(Weather.Lat)) Weather.Known(); if (double.IsNaN(Weather.Lat)) return null; DateTime there; var s = Prayer.Today(out there); return Tuple.Create(s[1], s[4]); }
    static void Look()
    {
        if (Mode == 1 && double.IsNaN(Weather.Lat)) Weather.Known(); string part;   // the place the weather found last, without asking anyone
        if (Mode == 1 && !double.IsNaN(Weather.Lat)) { DateTime there; var sun = Prayer.Today(out there); part = Part(there, sun[1], sun[4], Weather.Lat >= 0); } else part = Part(DateTime.Now, 7, 19, true);
        if (part == Settings.Get("dark.at", "")) return; Settings.Set("dark.at", part); bool dark = part.EndsWith("n");
        Task.Run(() => { try { if (DarkMode.On != dark) DarkMode.On = dark; } catch (Exception e) { App.Log("dark by time: " + e.Message); } });   // telling every window can take seconds when one doesn't answer
    }
}
