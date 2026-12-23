using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// The clocks of other places. Every country and its time zones come from Windows itself (icu.dll), so most searches need no internet;
// a city Windows has no zone of its own for (Mumbai, San Francisco) is asked from Open-Meteo.
static class Zones
{
    public class Spot
    {
        public string Name, Country, Id; public bool Main; public int Cities;   // Id: Windows' name of the zone; Main: its best-known city in that country; Cities: how many share it there
        public TimeZoneInfo Zone { get { return TimeZoneInfo.FindSystemTimeZoneById(Id); } }
        public DateTime At(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone); }
        public string Where { get { return Country.Length > 0 && Country != Name ? Name + ", " + Country : Name; } }
    }

    [DllImport("icu.dll", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr ucal_openTimeZoneIDEnumeration(int kind, string region, IntPtr offset, out int err);
    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr uenum_unext(IntPtr e, out int n, out int err);
    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] static extern void uenum_close(IntPtr e);
    [DllImport("icu.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)] static extern int ucal_getWindowsTimeZoneID(string id, int n, StringBuilder win, int max, out int err);
    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ucal_getTimeZoneIDForWindowsID([MarshalAs(UnmanagedType.LPWStr)] string win, int n, [MarshalAs(UnmanagedType.LPStr)] string region, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder id, int max, out int err);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetUserDefaultGeoName(StringBuilder s, int n);

    static string WinId(string iana) { var b = new StringBuilder(128); int err; return ucal_getWindowsTimeZoneID(iana, -1, b, 128, out err) > 0 && err <= 0 ? b.ToString() : null; }
    static readonly Dictionary<string, string> today = new Dictionary<string, string> { { "Calcutta", "Kolkata" }, { "Katmandu", "Kathmandu" }, { "Saigon", "Ho Chi Minh City" }, { "Rangoon", "Yangon" }, { "Kiev", "Kyiv" }, { "Godthab", "Nuuk" } };   // names the zone list never updated
    static string City(string iana) { string c = iana.Substring(iana.LastIndexOf('/') + 1).Replace('_', ' '), now; return today.TryGetValue(c, out now) ? now : c; }

    static List<Spot> all;
    static List<Spot> All()
    {
        if (all != null) return all; var list = new List<Spot>(); var known = new HashSet<string>(TimeZoneInfo.GetSystemTimeZones().Select(z => z.Id));
        try
        {
            foreach (var r in CultureInfo.GetCultures(CultureTypes.SpecificCultures).Select(Region).Where(r => r != null && r.TwoLetterISORegionName.Length == 2).GroupBy(r => r.TwoLetterISORegionName).Select(g => g.First()))
            {
                int err, n; var e = ucal_openTimeZoneIDEnumeration(2, r.TwoLetterISORegionName, IntPtr.Zero, out err); if (e == IntPtr.Zero) continue; var mains = new Dictionary<string, string>();
                for (IntPtr p; (p = uenum_unext(e, out n, out err)) != IntPtr.Zero;)
                {
                    string iana = Marshal.PtrToStringUni(p), win = WinId(iana), main; if (win == null || !known.Contains(win)) continue;
                    if (!mains.TryGetValue(win, out main)) { var b = new StringBuilder(128); int bad; main = mains[win] = ucal_getTimeZoneIDForWindowsID(win, -1, r.TwoLetterISORegionName, b, 128, out bad) > 0 && bad <= 0 ? b.ToString() : iana; }
                    list.Add(new Spot { Name = City(iana), Country = r.EnglishName, Id = win, Main = main == iana });
                }
                uenum_close(e); foreach (var z in list.Where(s => s.Country == r.EnglishName).GroupBy(s => s.Id)) foreach (var s in z) s.Cities = z.Count();
            }
        }
        catch (Exception e) { App.Log("time zones: " + e.Message); }   // no icu.dll before Windows 10 1903: the internet still finds places
        list.Add(new Spot { Name = "UTC", Country = "", Id = "UTC", Main = true }); return all = list;
    }
    static RegionInfo Region(CultureInfo c) { try { return new RegionInfo(c.Name); } catch (ArgumentException) { return null; } }

    static readonly Dictionary<string, string> shortly = new Dictionary<string, string> { { "usa", "united states" }, { "us", "united states" }, { "america", "united states" }, { "uk", "united kingdom" }, { "england", "united kingdom" }, { "uae", "united arab emirates" }, { "korea", "south korea" }, { "gmt", "utc" } };
    internal static List<Spot> Find(string q, int most = 8)
    {
        q = Regex.Replace(q.Trim().ToLowerInvariant(), @"\s+", " "); string full; if (shortly.TryGetValue(q, out full)) q = full; if (q.Length < 2) return new List<Spot>();
        Func<string, string, bool> on = (s, w) => CultureInfo.InvariantCulture.CompareInfo.IsPrefix(s, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
        return All().Where(s => on(s.Name, q) || s.Main && on(s.Country, q)).OrderBy(s => on(s.Name, q) ? 0 : 1).ThenBy(s => on(s.Name, q) && s.Name.Length == q.Length ? 0 : 1).ThenBy(s => s.Main ? 0 : 1).ThenBy(s => s.Country).ThenByDescending(s => s.Cities).ThenByDescending(s => s.Zone.BaseUtcOffset).Take(most).ToList();
    }

    // What is known at once; the rest is asked once the typing rests, and then "again" runs.
    static readonly Dictionary<string, List<Spot>> asked = new Dictionary<string, List<Spot>>(StringComparer.OrdinalIgnoreCase); static string last;
    public static List<Spot> Search(string q, Action again)
    {
        q = q.Trim(); var here = Find(q); List<Spot> net; if (asked.TryGetValue(q, out net)) return here.Concat(net.Where(n => !here.Any(h => h.Name == n.Name && h.Id == n.Id))).Take(8).ToList();
        last = q; if (again != null && q.Length > 2 && !here.Any(h => string.Equals(h.Name, q, StringComparison.OrdinalIgnoreCase) || h.Country.StartsWith(q, StringComparison.OrdinalIgnoreCase))) Ask(q, again); return here;
    }
    static async void Ask(string q, Action again)
    {
        await Task.Delay(400); if (last != q || asked.ContainsKey(q)) return;
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) }) asked[q] = Read(await http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=5&language=en&name=" + Uri.EscapeDataString(q)));
            if (last == q) again();
        }
        catch (Exception e) { App.Log("find a city: " + e.Message); }
    }
    internal static List<Spot> Read(string json)
    {
        var to = new List<Spot>(); object list; if (!new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json).TryGetValue("results", out list)) return to;
        foreach (Dictionary<string, object> r in (ArrayList)list)
        {
            object zone, land; string win = r.TryGetValue("timezone", out zone) ? WinId(zone as string ?? "") : null; if (win == null) continue; r.TryGetValue("country", out land);
            var s = new Spot { Name = Clean(r["name"] as string), Country = Clean(land as string), Id = win }; if (!to.Any(t => t.Name == s.Name && t.Country == s.Country && t.Id == s.Id)) to.Add(s);
        }
        return to;
    }
    static string Clean(string s) { return (s ?? "").Replace("|", " ").Replace("\n", " ").Trim(); }

    // ---- your clocks: name|country|zone, with ; between them ----
    const string Start = "London|United Kingdom|GMT Standard Time;New York|United States|Eastern Standard Time;Tokyo|Japan|Tokyo Standard Time"; public const int Most = 8;
    public static string Saved { get { return Settings.Get("clock.zones", Start); } }
    public static List<Spot> Mine { get { return Parse(Saved); } }
    internal static List<Spot> Parse(string s)
    {
        var to = new List<Spot>(); foreach (var p in s.Split(';').Select(x => x.Split('|')).Where(p => p.Length == 3)) { var c = new Spot { Name = p[0], Country = p[1], Id = p[2] }; try { if (c.Zone != null) to.Add(c); } catch (Exception) { } }   // a zone this Windows doesn't have
        return to.Take(Most).ToList();
    }
    internal static string Write(IEnumerable<Spot> l) { return string.Join(";", l.Select(c => c.Name.Replace(";", " ") + "|" + c.Country.Replace(";", " ") + "|" + c.Id)); }
    public static void Keep(IEnumerable<Spot> l) { Settings.Set("clock.zones", Write(l)); }
    public static bool HomeOn { get { return Settings.Bool("clock.home", true); } }

    // The country Windows is set to, as long as this PC's clock really runs on one of its zones (not on a trip).
    public static RegionInfo Land { get { var b = new StringBuilder(9); return GetUserDefaultGeoName(b, 9) > 0 ? new RegionInfo(b.ToString()) : null; } }
    static string land;
    public static string Country
    {
        get
        {
            if (land != null) return land; land = "Local";
            try { var b = new StringBuilder(9); if (GetUserDefaultGeoName(b, 9) > 0) { string n = new RegionInfo(b.ToString()).EnglishName; if (All().Any(s => s.Country == n && s.Zone.BaseUtcOffset == TimeZoneInfo.Local.BaseUtcOffset)) land = n; } } catch (Exception e) { App.Log("country: " + e.Message); }
            return land;
        }
    }
    public static Spot Home { get { return new Spot { Name = Country, Country = "", Id = TimeZoneInfo.Local.Id }; } }

    // "Tomorrow, +3:30h"
    public static string Gap(DateTime there, DateTime here)
    {
        int m = (int)Math.Round((there - here).TotalMinutes / 15) * 15; string day = there.Date == here.Date ? "Today" : there.Date > here.Date ? "Tomorrow" : "Yesterday";
        return day + (m == 0 ? ", same time" : ", " + (m < 0 ? "-" : "+") + Math.Abs(m) / 60 + (m % 60 != 0 ? ":" + Math.Abs(m % 60).ToString("00") : "") + "h");
    }

    // The hours of today, here, that suit everybody: at work (9 to 6) if there are any, else awake (8 to 11 at night). from is -1 when there are none.
    public static string Meet(List<Spot> all, DateTime day, out int from)
    {
        foreach (var w in new[] { new { Says = "Everyone is at work ", A = 9, B = 18 }, new { Says = "Everyone is awake ", A = 8, B = 23 } })
        {
            int best = 0, start = -1, run = 0; for (int i = 0; i <= 48; i++)
            {
                bool ok = i < 48; if (ok) { var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.Date.AddMinutes(i * 30), DateTimeKind.Unspecified), TimeZoneInfo.Local); foreach (var s in all) { double h = s.At(utc).TimeOfDay.TotalHours; if (h < w.A || h + .5 > w.B) { ok = false; break; } } }
                if (ok) { run++; continue; } if (run > best) { best = run; start = i - run; } run = 0;
            }
            if (best > 0) { from = start * 30; return w.Says + day.Date.AddMinutes(from).ToString("t") + " to " + day.Date.AddMinutes(from + best * 30).ToString("t"); }
        }
        from = -1; return "No hour suits everyone";
    }

    // The search bar: "time in tokyo", and "5 pm in london" both ways round.
    public static List<Orders.Order> Say(string low, Action again)
    {
        var to = new List<Orders.Order>(); Action<string, Spot> add = (t, s) => to.Add(new Orders.Order { Glyph = "\uE774", Text = t, Kind = "Enter adds the clock", Act = () => Add(s) });
        var m = Regex.Match(low, @"^(?:time|clock)\s+(?:in|at)\s+(.{2,})$"); var utc = DateTime.UtcNow;
        if (m.Success) { foreach (var s in Search(m.Groups[1].Value, again).Take(4)) { var t = s.At(utc); add(t.ToString("t") + " in " + s.Where + " \u00B7 " + Gap(t, utc.ToLocalTime()), s); } return to; }
        m = Regex.Match(low, @"^(\d{1,2})(?:[:.](\d\d))?\s*(am|pm)?\s+in\s+(.{2,})$"); if (!m.Success || !m.Groups[2].Success && !m.Groups[3].Success) return to;
        TimeSpan at; if (!Hour(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, out at)) return to; var spot = Search(m.Groups[4].Value, again).FirstOrDefault(); if (spot == null) return to;
        try
        {
            var there = spot.At(utc).Date + at; var here = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(there, DateTimeKind.Unspecified), spot.Zone).ToLocalTime(); add(there.ToString("t") + " in " + spot.Name + " is " + here.ToString("t") + " here" + Other(here, there), spot);
            here = DateTime.Today + at; there = spot.At(TimeZoneInfo.ConvertTimeToUtc(here)); add(here.ToString("t") + " here is " + there.ToString("t") + " in " + spot.Name + Other(there, here), spot);
        }
        catch (ArgumentException) { }   // an hour the clocks skip in spring
        return to;
    }
    static string Other(DateTime a, DateTime b) { return a.Date == b.Date ? "" : a.Date > b.Date ? ", the next day" : ", the day before"; }
    internal static bool Hour(string h, string m, string half, out TimeSpan at)
    {
        int a = int.Parse(h), b = m.Length > 0 ? int.Parse(m) : 0; at = TimeSpan.Zero; if (b > 59 || (half.Length > 0 ? a < 1 || a > 12 : a > 23)) return false;
        if (half.Length > 0) a = a % 12 + (half == "pm" ? 12 : 0); at = new TimeSpan(a, b, 0); return true;
    }
    public static bool Add(Spot s)
    {
        var l = Mine; bool have = l.Any(x => x.Name == s.Name && x.Id == s.Id); if (!have && l.Count >= Most) { Osd.Show("\uE783", "Up to " + Most + " clocks", -1); return false; }
        if (!have) { l.Add(s); Keep(l); } Osd.Show("\uE774", s.Name + (have ? " is there already" : " added to your clocks"), -1); return !have;
    }
}

// A small glass clock whose sky follows the hour there: blue by day, dark at night.
class Dial : FrameworkElement
{
    DateTime at; Brush face; int faceOf = -1; readonly double size;
    static readonly Pen edge = Line(0x70FFFFFF, 1), hour = Line(0xFFFFFFFF, 2.4), minute = Line(0xE6FFFFFF, 1.5); static readonly Brush gloss = Gloss();
    static Pen Line(uint c, double w) { var p = new Pen(UI.B(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
    static Brush Gloss() { var b = new LinearGradientBrush(Color.FromArgb(0x66, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90); b.Freeze(); return b; }
    public Dial(double size) { this.size = size; Width = Height = size; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; }
    public void Show(DateTime t) { if (t == at) return; at = t; InvalidateVisual(); }

    // 0 at night, 1 by day, soft around 6 in the morning and evening
    internal static double Light(double hour) { double x = Math.Max(0, Math.Min(1, .5 - Math.Cos(hour / 12 * Math.PI) * 1.6)); return x * x * (3 - 2 * x); }
    internal static Color Sky(double hour, bool deep)
    {
        double k = Light(hour), warm = 4 * k * (1 - k) * .55; Func<int, int, int, byte> mix = (n, d, w) => { double v = n + (d - n) * k; return (byte)(v + (w - v) * warm); };
        return deep ? Color.FromRgb(mix(14, 46, 196), mix(16, 116, 98), mix(40, 214, 92)) : Color.FromRgb(mix(52, 142, 255), mix(58, 200, 176), mix(112, 255, 120));
    }
    protected override void OnRender(DrawingContext d)
    {
        double r = size / 2, h = at.TimeOfDay.TotalHours; var c = new Point(r, r); int step = (int)(h * 6);
        if (step != faceOf) { faceOf = step; var b = new RadialGradientBrush(Sky(h, false), Sky(h, true)) { GradientOrigin = new Point(.35, .2), RadiusX = .75, RadiusY = .75 }; b.Freeze(); face = b; }
        d.DrawEllipse(face, edge, c, r - .5, r - .5); d.DrawEllipse(gloss, null, new Point(r, r * .56), r * .66, r * .42);
        Func<double, double, Point> on = (turn, far) => new Point(r + Math.Sin(turn * 2 * Math.PI) * far, r - Math.Cos(turn * 2 * Math.PI) * far);
        d.DrawLine(hour, c, on(h / 12, r * .46)); d.DrawLine(minute, c, on(h, r * .7)); d.DrawEllipse(Brushes.White, null, c, 1.6, 1.6);
    }
}

// Your clocks one under the other. The hands sweep in when they appear and spring along while the day slider moves.
class WorldRows : StackPanel
{
    class One { public Zones.Spot Spot; public Dial Dial; public TextBlock Time, Says; }
    readonly List<One> rows = new List<One>(); readonly SpringRun run; string shown; double lag = Motions.Full ? -200 : 0, speed; DateTime drawn;
    public double Shift;   // minutes from now
    public WorldRows() { run = new SpringRun(Step); Loaded += (s, e) => { if (lag != 0) run.Go(); }; Unloaded += (s, e) => run.Stop(); Look(); }
    public void MoveTo(double minutes) { lag += Shift - minutes; Shift = minutes; Look(); if (Motions.Any) run.Go(); else { lag = 0; Hands_(); } }

    public void Look()
    {
        string now = Zones.Saved + Zones.HomeOn; if (now != shown)
        {
            shown = now; drawn = DateTime.MinValue; Children.Clear(); rows.Clear(); var l = Zones.Mine; if (Zones.HomeOn) l.Insert(0, Zones.Home);
            foreach (var s in l)
            {
                var o = new One { Spot = s, Dial = new Dial(34) { Margin = new Thickness(0, 0, 9, 0) }, Time = UI.Text("", 17, UI.White, FontWeights.Light), Says = UI.Text("", 11, UI.Grey, FontWeights.Normal) }; rows.Add(o);
                var name = UI.Text(s.Name, 13, UI.White, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis; name.ToolTip = s.Where; o.Time.VerticalAlignment = VerticalAlignment.Center; o.Time.Margin = new Thickness(5, 0, 0, 0);
                var d = new DockPanel { Margin = new Thickness(0, 9, 0, 0) }; DockPanel.SetDock(o.Dial, Dock.Left); DockPanel.SetDock(o.Time, Dock.Right); d.Children.Add(o.Dial); d.Children.Add(o.Time); d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, o.Says } }); Children.Add(d);
            }
            if (rows.Count == 0) { var none = UI.Text("Add your cities in Settings > World clock.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; Children.Add(none); }
        }
        var n = DateTime.UtcNow.AddMinutes(Shift).AddSeconds(Shift == 0 ? 0 : 1);   // a second more: the chosen 22:15 must not read 22:14
        var utc = new DateTime(n.Year, n.Month, n.Day, n.Hour, n.Minute, 0, DateTimeKind.Utc); if (utc == drawn) return; drawn = utc; var here = utc.ToLocalTime();
        foreach (var o in rows) { var t = o.Spot.At(utc); o.Time.Text = t.ToString("t"); o.Says.Text = o.Spot.Id == TimeZoneInfo.Local.Id && o.Spot.Country.Length == 0 ? here.ToString("ddd, d MMM") : Zones.Gap(t, here); }
        Hands_();
    }
    void Hands_() { foreach (var o in rows) o.Dial.Show(o.Spot.At(drawn).AddMinutes(lag)); }
    bool Step(double dt)
    {
        for (double left = Math.Min(dt, .05); left > 0; left -= .008) { double t = Math.Min(left, .008); speed += (-lag * 70 - speed * Motions.Brake(70, 12)) * t; lag += speed * t; }
        bool more = Math.Abs(lag) > .3 || Math.Abs(speed) > 2; if (!more) lag = speed = 0; Hands_(); return more;
    }
}

// Today as a strip of sky, midnight to midnight here. Drag the drop to see what time it is everywhere at another hour; double-click for now.
class DayStrip : FrameworkElement
{
    readonly Hands hands = new Hands(); readonly Action<double> moved; double at; bool free = true; Brush sky;
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new HandsPeer(this, hands); }
    static double Now { get { return DateTime.Now.TimeOfDay.TotalMinutes; } }
    public DayStrip(Action<double> moved)
    {
        this.moved = moved; Height = 26; Cursor = Cursors.Hand; at = Now; ToolTip = "Drag to another hour. Double-click for now."; System.Windows.Automation.AutomationProperties.SetName(this, "Hour of the day");
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int h = 0; h <= 24; h++) b.GradientStops.Add(new GradientStop(Dial.Sky(h, true), h / 24.0)); b.Freeze(); sky = b;
        hands.Value = () => at / 1440; hands.To = v => Go(v * 1440);
        MouseLeftButtonDown += (s, e) => { e.Handled = true; if (e.ClickCount == 2) { free = true; at = Now; InvalidateVisual(); moved(0); return; } CaptureMouse(); From(e); };
        MouseMove += (s, e) => { if (IsMouseCaptured) From(e); }; MouseLeftButtonUp += (s, e) => ReleaseMouseCapture();
    }
    void From(MouseEventArgs e) { Go((e.GetPosition(this).X - 13) / Math.Max(1, ActualWidth - 26) * 1440); }
    void Go(double m) { free = false; at = Math.Max(0, Math.Min(1425, Math.Round(m / 15) * 15)); InvalidateVisual(); moved(at - Now); }
    public void Set(double m) { Go(m); }
    public double Tick() { if (free) { at = Now; InvalidateVisual(); return 0; } return at - Now; }   // the chosen hour stands still while time goes on
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, x = 13 + (w - 26) * at / 1440; d.DrawRoundedRectangle(sky, new Pen(UI.B(0x40FFFFFF), 1), new Rect(.5, 5.5, Math.Max(0, w - 1), 15), 7.5, 7.5);
        for (int h = 6; h < 24; h += 6) d.DrawEllipse(UI.B(0x80FFFFFF), null, new Point(13 + (w - 26) * h / 24, 13), 1.3, 1.3);
        d.DrawEllipse(UI.B(0x40000000), null, new Point(x, 14), 12, 12); d.DrawEllipse(UI.B(0xF2FFFFFF), null, new Point(x, 13), 11, 11); d.DrawEllipse(UI.B(0xFF3A3A40), null, new Point(x, 13), 3, 3);
    }
}
