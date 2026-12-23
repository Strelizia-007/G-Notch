using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// How long an app may be in front of you a day. It tells you five minutes before and when the time is over, and never closes or blocks anything.
static class Limits
{
    // kept as chrome:60|Steam:120, in minutes. A short name stands for every app that has it in its name
    internal static Dictionary<string, int> Read(string s) { var r = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); foreach (string p in s.Split('|')) { int i = p.LastIndexOf(':'), n; if (i > 0 && int.TryParse(p.Substring(i + 1), out n) && n > 0) r[p.Substring(0, i)] = n; } return r; }
    internal static string Write(Dictionary<string, int> d) { return string.Join("|", d.Select(p => p.Key.Replace('|', ' ') + ":" + p.Value)); }
    static string from; static Dictionary<string, int> kept; static Dictionary<string, int> All { get { string s = Settings.Get("screentime.limits", ""); if (kept == null || s != from) { from = s; kept = Read(s); } return kept; } }
    internal static string Rule(Dictionary<string, int> all, string app) { return all.ContainsKey(app) ? app : all.Keys.Where(k => app.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0).OrderByDescending(k => k.Length).FirstOrDefault(); }   // the full name first, then the longest part
    // minutes a day, 0: no limit
    public static int Of(string app) { string k = Rule(All, app); return k == null ? 0 : All[k]; }
    public static void Set_(string app, int minutes) { var d = new Dictionary<string, int>(All, StringComparer.OrdinalIgnoreCase); string k = Rule(d, app); if (k != null) d.Remove(k); if (minutes > 0) d[app] = minutes; Settings.Set("screentime.limits", Write(d)); }
    static readonly int[] steps = { 0, 30, 60, 120, 180, 240 }; public static int After(int minutes) { return steps.FirstOrDefault(s => s > minutes); }
    static readonly Dictionary<string, int> more = new Dictionary<string, int>(); static string day;   // the extra minutes you gave today
    public static int Extra(string app) { int n; return day == ScreenTime.Key(DateTime.Now) && more.TryGetValue(app, out n) ? n : 0; }
    // 0: nothing to say, 1: five minutes left, 2: over
    internal static int Crossed(int before, int now, int limit) { return limit <= 0 ? 0 : before < limit && now >= limit ? 2 : limit > 600 && before < limit - 300 && now >= limit - 300 ? 1 : 0; }
    public static void Look(string app, int before, int now)
    {
        int m = Of(app); if (m == 0) return; string today = ScreenTime.Key(DateTime.Now); if (day != today) { day = today; more.Clear(); } int say = Crossed(before, now, (m + Extra(app)) * 60); if (say == 0) return;
        if (say == 1) { Osd.Show("\uE916", app + ": 5 minutes left", -1); return; } Notify.Own("limits", "Enough " + app + " for today?", "You had it in front of you for " + ScreenTime.Says(now) + ".", Tuple.Create("15 more minutes", (Action)(() => more[app] = Extra(app) + Math.Max(15, now / 60 - m - Extra(app) + 15))), Tuple.Create("Show", (Action)(() => App.Open(new ScreenTimePanel()))));
    }
    // "1.5 hours", "90 min", "1h 30m"
    internal static int Minutes(string s) { var m = Regex.Match(s.Trim(), @"^(?:(\d{1,2}(?:\.\d+)?) ?(?:h|hr|hrs|hours?))? ?(?:(\d{1,4}) ?(?:m|min|mins|minutes?))?$", RegexOptions.IgnoreCase); if (!m.Success || m.Length == 0) return 0; double h = m.Groups[1].Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0; return Math.Min(1440, (int)Math.Round(h * 60) + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0)); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, @"^limit (.+?) (?:to )?(\d.*|off|none)$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string app = m.Groups[1].Value.Trim(); int n = Minutes(m.Groups[2].Value); bool off = !char.IsDigit(m.Groups[2].Value[0]); if (n == 0 && !off) yield break;
        yield return new Orders.Order { Glyph = "\uE916", Text = off ? "No limit for " + app : "Limit " + app + " to " + ScreenTime.Says(n * 60) + " a day", Kind = ScreenTime.On || off ? "It only tells you" : "Also turns on screen time", Act = () => { Set_(app, off ? 0 : n); if (!off && !ScreenTime.On) Settings.Set("screentime.on", true); Osd.Show("\uE916", off ? "No limit for " + app : app + ", " + ScreenTime.Says(n * 60) + " a day", -1); } };
    }
}
