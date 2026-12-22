using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

// Prayer times from the sun's position, worked out on this PC. The place and its clock come from Weather.
static class Prayer
{
    public static readonly string[] Names = { "Fajr", "Sunrise", "Dhuhr", "Asr", "Maghrib", "Isha" };
    public static readonly string[] Methods = { "Muslim World League", "Umm al-Qura", "Egypt", "Karachi", "North America" };
    static readonly double[] FajrAt = { 18, 18.5, 19.5, 18, 15 }, IshaAt = { 17, 0, 17.5, 18, 15 };   // degrees below the horizon; Umm al-Qura: 90 minutes after Maghrib
    public static int Method { get { return Math.Max(0, Math.Min(Methods.Length - 1, (int)Settings.Num("prayer.method", 0))); } }

    static double Sin(double d) { return Math.Sin(d * Math.PI / 180); }
    static double Cos(double d) { return Math.Cos(d * Math.PI / 180); }
    static double Deg(double r) { return r * 180 / Math.PI; }

    // hours after midnight on that place's clock; NaN where the sun never gets that low (far north in summer)
    public static double[] Times(DateTime day, double lat, double lon, double utc, int method, bool hanafi)
    {
        double d = (day.Date - new DateTime(2000, 1, 1)).TotalDays + .5 - 1.0 + (12 - lon / 15) / 24;   // days since J2000 at the place's noon
        double g = 357.529 + .98560028 * d, q = 280.459 + .98564736 * d, l = q + 1.915 * Sin(g) + .02 * Sin(2 * g), e = 23.439 - .00000036 * d;
        double ra = Deg(Math.Atan2(Cos(e) * Sin(l), Cos(l))) / 15, dec = Deg(Math.Asin(Sin(e) * Sin(l))), eq = q / 15 - ra; eq -= 24 * Math.Round(eq / 24);
        double noon = 12 + utc - lon / 15 - eq;
        Func<double, double> until = a => Deg(Math.Acos((-Sin(a) - Sin(lat) * Sin(dec)) / (Cos(lat) * Cos(dec)))) / 15;   // hours from noon until the sun is a degrees under the horizon
        double asr = -Deg(Math.Atan(1 / ((hanafi ? 2 : 1) + Math.Tan(Math.Abs(lat - dec) * Math.PI / 180)))), set = noon + until(.833);
        return new[] { noon - until(FajrAt[method]), noon - until(.833), noon, noon + until(asr), set, method == 1 ? set + 1.5 : noon + until(IshaAt[method]) };
    }
    public static double[] Today(out DateTime there)
    {
        there = DateTime.UtcNow.AddHours(Weather.Utc); return Times(there, Weather.Lat, Weather.Lon, Weather.Utc, Method, Settings.Bool("prayer.hanafi", false));
    }
    public static string Clock(double h) { return double.IsNaN(h) ? "\u2013" : DateTime.Today.AddMinutes(Math.Round((h + 48) % 24 * 60)).ToString("t"); }
}

// The weather and time of other cities, for the World weather widget. Asks Open-Meteo with the city names only while such a widget is out.
static class World
{
    public class Place { public string Name; public double Lat, Lon, Utc, Temp = double.NaN; public int Code; }
    public static List<Place> Places = new List<Place>(); public static string Problem = "";
    static string asked; static DateTime at; static bool busy;

    public static string[] Wanted { get { return Settings.Get("weather.cities", "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Take(6).ToArray(); } }

    // the first place Open-Meteo knows by this name, or null
    public static async Task<Place> Find(HttpClient http, string name)
    {
        var r = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(await http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&language=en&name=" + Uri.EscapeDataString(name)));
        object list; if (!r.TryGetValue("results", out list) || ((ArrayList)list).Count == 0) return null;
        var p = (Dictionary<string, object>)((ArrayList)list)[0]; return new Place { Name = (string)p["name"], Lat = Convert.ToDouble(p["latitude"]), Lon = Convert.ToDouble(p["longitude"]) };
    }

    public static async void RefreshIfOld()
    {
        string want = string.Join(",", Wanted); if (busy || want == asked && DateTime.Now - at < TimeSpan.FromMinutes(30)) return;
        busy = true; asked = want; at = DateTime.Now;
        try
        {
            var found = new List<Place>(); var missing = new List<string>();
            if (want.Length > 0) using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
            {
                foreach (var n in Wanted) { var p = await Find(http, n); if (p != null) found.Add(p); else missing.Add(n); }
                if (found.Count > 0)
                {
                    Func<Func<Place, double>, string> all = f => string.Join(",", found.Select(p => f(p).ToString("F2", CultureInfo.InvariantCulture)));
                    var o = new JavaScriptSerializer().DeserializeObject(await http.GetStringAsync("https://api.open-meteo.com/v1/forecast?current=temperature_2m,weather_code&timezone=auto&latitude=" + all(p => p.Lat) + "&longitude=" + all(p => p.Lon)));
                    var rows = o as object[] ?? new[] { o };   // one city: a single answer instead of a list
                    for (int i = 0; i < rows.Length && i < found.Count; i++)
                    {
                        var w = (Dictionary<string, object>)rows[i]; var c = (Dictionary<string, object>)w["current"];
                        found[i].Utc = Convert.ToDouble(w["utc_offset_seconds"]) / 3600; found[i].Temp = Convert.ToDouble(c["temperature_2m"]); found[i].Code = Convert.ToInt32(c["weather_code"]);
                    }
                }
            }
            Places = found; Problem = missing.Count > 0 ? "Not found: " + string.Join(", ", missing) : "";
        }
        catch (Exception e) { App.Log("world weather: " + e.Message); at = DateTime.Now.AddMinutes(-28); }   // no connection: again in two minutes
        busy = false;
    }
}

// Standby by itself once nobody has touched the PC for the chosen minutes. Never over a full-screen app or while something keeps the screen on, like a video or a call.
static class AutoStandby
{
    [StructLayout(LayoutKind.Sequential)] struct LAST { public uint size, tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l);
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr i, uint il, out uint state, uint sl);
    public static readonly double[] Minutes = { 0, 3, 5, 10, 20 };
    static Standby shown;

    internal static bool Due(double minutes, double idleSeconds, bool busy) { return minutes > 0 && idleSeconds >= minutes * 60 && !busy; }
    public static void Start()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        t.Tick += (s, e) =>
        {
            double after = Settings.Num("standby.after", 0); if (after <= 0 || !Settings.Enabled || shown != null) return;
            var l = new LAST { size = 8 }; if (!GetLastInputInfo(ref l)) return; double idle = unchecked((uint)Environment.TickCount - l.tick) / 1000.0; if (idle < after * 60) return;
            uint state; bool video = CallNtPowerInformation(16, IntPtr.Zero, 0, out state, 4) == 0 && (state & 2) != 0;   // an app asked Windows to keep the screen on
            if (!Due(after, idle, video || Recorder.On || Native.ForegroundIsFullscreen())) return;
            shown = new Standby(true); shown.Closed += (a, b) => shown = null; shown.Show();
        };
        t.Start();
    }
}
