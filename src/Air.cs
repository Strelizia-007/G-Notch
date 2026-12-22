using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

// Air quality (US scale) and UV beside the weather: asked right after the forecast, for the same rounded place, never more often.
static class Air
{
    public static double Aqi = double.NaN, Uv = double.NaN, UvMax = double.NaN;   // UvMax: the most today, from the forecast itself
    static DateTime at;   // when these were read
    public static bool On { get { return Settings.Bool("air.on", true); } }

    public static async Task Fetch(HttpClient http, double lat, double lon, Action done)
    {
        if (!On) return;
        try
        {
            string s = await http.GetStringAsync(string.Format(CultureInfo.InvariantCulture, "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={0:F2}&longitude={1:F2}&current=us_aqi,uv_index", lat, lon)); double a, u; Read(s, out a, out u);
            App.UI.BeginInvoke(new Action(() => { Aqi = a; Uv = u; at = DateTime.Now; done(); }));
        }
        catch (Exception e) { App.Log("air quality failed: " + e.GetBaseException().Message); }
    }
    internal static void Read(string json, out double aqi, out double uv) { var cur = (Dictionary<string, object>)new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json)["current"]; aqi = Num(cur, "us_aqi"); uv = Num(cur, "uv_index"); }
    static double Num(Dictionary<string, object> o, string key) { object v; return o.TryGetValue(key, out v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : double.NaN; }
    // the forecast's own "most UV today": the first of its days, or nothing
    internal static double Most(Dictionary<string, object> daily) { object v; var l = daily.TryGetValue("uv_index_max", out v) ? v as System.Collections.ArrayList : null; return l == null || l.Count == 0 || l[0] == null ? double.NaN : Convert.ToDouble(l[0], CultureInfo.InvariantCulture); }

    public static string AqiSays(double a) { return a <= 50 ? "Good" : a <= 100 ? "Fair" : a <= 150 ? "Poor" : a <= 200 ? "Unhealthy" : a <= 300 ? "Very unhealthy" : "Hazardous"; }
    public static string UvSays(double u) { u = Whole(u); return u < 3 ? "Low" : u < 6 ? "Moderate" : u < 8 ? "High" : u < 11 ? "Very high" : "Extreme"; }
    static double Whole(double v) { return Math.Round(v, MidpointRounding.AwayFromZero); }

    // for the forecast panel; null when there is nothing to say
    public static UIElement Row()
    {
        if (!On || double.IsNaN(Aqi) && double.IsNaN(Uv) || DateTime.Now - at > TimeSpan.FromHours(3)) return null; var p = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        Action<string, double, string> line = (name, v, word) => { if (double.IsNaN(v)) return; var d = new DockPanel(); var r = UI.Text(Whole(v) + "  " + word, 12, UI.White, FontWeights.SemiBold); DockPanel.SetDock(r, System.Windows.Controls.Dock.Right); d.Children.Add(r); d.Children.Add(UI.Text(name, 12, UI.Grey, FontWeights.Normal)); p.Children.Add(d); };
        line("Air quality", Aqi, AqiSays(Aqi)); line("UV now", Uv, UvSays(Uv)); var by = UI.Text("CAMS / Open-Meteo", 9.5, UI.Grey, FontWeights.Normal); by.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(by); return p;
    }

    internal static void Pretend(double aqi, double uv) { Aqi = aqi; Uv = UvMax = uv; at = DateTime.Now; }   // for tests
    // title and message for a bad day, or null
    internal static string[] Bad(double aqi, double uv)
    {
        bool a = aqi > 150, u = Whole(uv) >= 8; if (!a && !u) return null; string air = "Air quality " + Whole(aqi) + ", " + AqiSays(aqi).ToLowerInvariant(), sun = "UV up to " + Whole(uv);
        return a && u ? new[] { "Bad air and strong sun today", air + ". " + sun + "." } : a ? new[] { "Bad air today", air + ". Go easy outside." } : new[] { "Strong sun today", sun + ". Take sunscreen and shade." };
    }
    internal static void Look(DateTime now)
    {
        if (now.Hour < 6 || now.Hour >= 12 || at.Date != now.Date || !Settings.Enabled || !On) return; var s = Bad(Aqi, UvMax); string today = ScreenTime.Key(now);
        if (s == null || Settings.Get("air.last", "") == today || Native.IdleSeconds() > 60 || Native.ForegroundIsFullscreen()) return; Settings.Set("air.last", today); Notify.Own("germu.air", s[0], s[1]);
    }
}
