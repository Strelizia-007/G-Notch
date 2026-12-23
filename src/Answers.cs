using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Answers of the search bar that come from elsewhere: a translation, the weather of a city, and the Wi-Fi you are on.
static class Answers
{
    static readonly Dictionary<string, Tuple<DateTime, string>> skies = new Dictionary<string, Tuple<DateTime, string>>(StringComparer.OrdinalIgnoreCase); static string last;
    public static List<Orders.Order> Say(string q, string low, Action again)
    {
        var to = new List<Orders.Order>(); Action<string, string, string, Action> add = (g, t, k, a) => to.Add(new Orders.Order { Glyph = g, Text = t, Kind = k, Act = a });
        string text, code, name; if (Wants(q, out text, out code, out name)) add("\uE8C1", "\u201C" + MyKeys.Short(text) + "\u201D in " + name, "Enter asks mymemory.translated.net", () => Translate(text, code));
        var m = Regex.Match(q, @"^weather\s+(?:in\s+|at\s+|for\s+)?(.{2,40})$", RegexOptions.IgnoreCase); if (m.Success) { string city = m.Groups[1].Value.Trim(); Tuple<DateTime, string> s; if (skies.TryGetValue(city, out s) && DateTime.Now - s.Item1 < TimeSpan.FromMinutes(20)) add("\uE753", s.Item2, "Open-Meteo", null); else if (again != null) { add("\uE753", "Looking at the sky of " + city + "\u2026", "Open-Meteo", null); Sky_(city, again); } }
        if (Regex.IsMatch(low, @"^(wifi|wi-fi)( qr| password| code)?$|^share (the )?wi-?fi$")) { string net = WifiNow.Name; if (net != null) add("\uE701", "Share \u201C" + net + "\u201D", "A QR code for a phone", () => WifiNow.Share()); }
        return to;
    }
    // "translate good morning to hindi", "good morning in french"? only with the word translate, so nothing is sent by accident
    internal static bool Wants(string q, out string text, out string code, out string name)
    {
        text = code = name = ""; var m = Regex.Match(q, @"^translate\s+(.+?)\s+(?:to|into|in)\s+([a-z]{3,})$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!m.Success) return false; int i = Array.FindIndex(ReadText.Names, n => n.StartsWith(m.Groups[2].Value, StringComparison.OrdinalIgnoreCase)); if (i < 0) return false; text = m.Groups[1].Value.Trim('"', '\u201C', '\u201D', ' '); code = ReadText.Codes[i]; name = ReadText.Names[i]; return text.Length > 0;
    }
    static async void Translate(string text, string code) { Osd.Show("\uE8C1", "Translating\u2026", -1); try { App.Open(new TextPanel(await ReadText.Translate(text, code))); } catch (Exception e) { App.Log("translate: " + e.Message); Osd.Show("\uE783", "No translation came back", -1); } }
    static async void Sky_(string city, Action again)
    {
        last = city; await Task.Delay(500); if (last != city) return; string s;
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) })
            {
                var p = await World.Find(http, city); if (p == null) s = "No place called " + city; else { var w = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(await http.GetStringAsync(string.Format(CultureInfo.InvariantCulture, "https://api.open-meteo.com/v1/forecast?latitude={0:F2}&longitude={1:F2}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1", p.Lat, p.Lon))); s = Line(p.Name, w); }
            }
        }
        catch (Exception e) { App.Log("weather elsewhere: " + e.Message); s = "No answer. Are you online?"; }
        skies[city] = Tuple.Create(DateTime.Now, s); if (last == city) again();
    }
    internal static string Line(string name, Dictionary<string, object> w) { var c = (Dictionary<string, object>)w["current"]; var d = (Dictionary<string, object>)w["daily"]; Func<string, double> day = k => Convert.ToDouble(((IEnumerable)d[k]).Cast<object>().First()); return name + ": " + Math.Round(Convert.ToDouble(c["temperature_2m"])) + "\u00B0, " + Weather.Describe(Convert.ToInt32(c["weather_code"])).ToLower() + ", " + Math.Round(day("temperature_2m_min")) + "\u00B0 to " + Math.Round(day("temperature_2m_max")) + "\u00B0 today, " + DateTime.UtcNow.AddSeconds(Convert.ToDouble(w["utc_offset_seconds"])).ToString("t") + " there"; }
}

// The network this PC is on, and its password as Windows keeps it for you. Asked only when you share it, never written anywhere.
static class WifiNow
{
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, IntPtr r, out int got, out IntPtr h); [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r); [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr list); [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr h, ref Guid id, int what, IntPtr r, out int size, out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanGetProfile(IntPtr h, ref Guid id, string name, IntPtr r, out IntPtr xml, ref int flags, IntPtr access);
    static T Ask<T>(Func<IntPtr, Guid, string, T> then) where T : class
    {
        IntPtr h; int v; if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return null; try
        {
            IntPtr l; if (WlanEnumInterfaces(h, IntPtr.Zero, out l) != 0) return null; try { int n = Marshal.ReadInt32(l); for (int i = 0; i < n; i++) { var at = IntPtr.Add(l, 8 + i * 532); var id = (Guid)Marshal.PtrToStructure(at, typeof(Guid)); if (Marshal.ReadInt32(at, 528) != 1) continue; IntPtr d; int size; if (WlanQueryInterface(h, ref id, 7, IntPtr.Zero, out size, out d, IntPtr.Zero) != 0) continue; try { return then(h, id, Marshal.PtrToStringUni(IntPtr.Add(d, 8))); } finally { WlanFreeMemory(d); } } } finally { WlanFreeMemory(l); }   // state 1: connected; opcode 7: the connection, whose third field is its profile
        }
        catch (Exception e) { App.Log("Wi-Fi: " + e.Message); } finally { WlanCloseHandle(h, IntPtr.Zero); } return null;
    }
    public static string Name { get { try { return Ask((h, id, name) => name); } catch (DllNotFoundException) { return null; } } }
    static string Esc(string s) { return Regex.Replace(s, "([\\\\;,:\"])", "\\$1"); }
    // what phones read: WIFI:T:WPA;S:name;P:password;;
    internal static string Code(string xml, out string ssid, out string key) { Func<string, string> tag = t => { var m = Regex.Match(xml, "<" + t + ">(.*?)</" + t + ">", RegexOptions.Singleline); return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value) : ""; }; var s = Regex.Match(xml, "<SSID>.*?<name>(.*?)</name>", RegexOptions.Singleline); ssid = s.Success ? System.Net.WebUtility.HtmlDecode(s.Groups[1].Value) : tag("name"); key = tag("keyMaterial"); return key.Length == 0 ? "WIFI:T:nopass;S:" + Esc(ssid) + ";;" : "WIFI:T:" + (tag("authentication") == "WEP" ? "WEP" : "WPA") + ";S:" + Esc(ssid) + ";P:" + Esc(key) + ";;"; }
    public static void Share()
    {
        string xml = Ask((h, id, name) => { IntPtr p; int flags = 4; if (WlanGetProfile(h, ref id, name, IntPtr.Zero, out p, ref flags, IntPtr.Zero) != 0) return null; string x = Marshal.PtrToStringUni(p); WlanFreeMemory(p); return x; }); if (xml == null) { Osd.Show("\uE783", "Windows does not give this network's details", -1); return; }
        string ssid, key; string code = Code(xml, out ssid, out key); if (Regex.IsMatch(xml, "<protected>true</protected>") || xml.Contains("<useOneX>true</useOneX>")) { Osd.Show("\uE783", "This network has personal logins, a code can't share it", -1); return; } if (System.Text.Encoding.UTF8.GetByteCount(code) > 78) { Osd.Show("\uE783", "The name and password are too long for the code", -1); return; } App.Open(new WifiPanel(ssid, key, code));
    }
}

class WifiPanel : DropPanel
{
    public WifiPanel(string ssid, string key, string code) : base(310)
    {
        Title = "Share Wi-Fi"; Body.Children.Add(Kit.Title("Share Wi-Fi")); var img = new Image { Source = Qr.Picture(code), Width = 224, Height = 224 }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor); var card = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(20), Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Center, Child = img }; Body.Children.Add(card); Mat.Pop(card, 90);
        var n = UI.Text(ssid, 17, UI.White, FontWeights.SemiBold); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 12, 0, 2); Body.Children.Add(n); var t = UI.Text("Point a phone's camera at it to join", 12.5, UI.Grey, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(t); if (key.Length == 0) return;
        TextBlock w = null; bool shown = false; var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) }; var see = Kit.Pill("Show the password", () => { shown = !shown; w.Text = shown ? key : "Show the password"; }); w = (TextBlock)see.Child; row.Children.Add(see); row.Children.Add(Kit.Pill("Copy it", () => Quick.Copy(key, true))); Body.Children.Add(row);
    }
}

// More timers beside the first one: tea, and the eggs too. They ring like an alarm, and live through a restart.
static class Timers
{
    public class One { public string Name; public DateTime End; public double Total; }
    public const int Most = 8; static List<One> all; public static event Action Changed;
    public static List<One> All { get { return all ?? (all = Read(Settings.Get("timers", ""))); } }
    internal static string Write(IEnumerable<One> l) { return string.Join(";", l.Select(t => t.End.Ticks + "|" + t.Total.ToString(CultureInfo.InvariantCulture) + "|" + Regex.Replace(t.Name, @"[;|\r\n]", " "))); }
    internal static List<One> Read(string s) { var l = new List<One>(); foreach (var p in s.Split(';').Select(x => x.Split('|')).Where(p => p.Length == 3)) { long e; double t; if (long.TryParse(p[0], out e) && e > 0 && e < DateTime.MaxValue.Ticks && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out t) && t > 0) l.Add(new One { End = new DateTime(e), Total = t, Name = p[2] }); } return l; }
    static void Keep() { Settings.Set("timers", Write(All)); if (Changed != null) Changed(); }
    public static void Add(string name, double min) { if (All.Count >= Most) { Osd.Show("\uE783", "Up to " + Most + " more timers", -1); return; } name = name.Trim(); All.Add(new One { Name = name.Length == 0 ? "Timer" : char.ToUpper(name[0]) + name.Substring(1), End = DateTime.Now.AddMinutes(min), Total = min * 60 }); Keep(); Osd.Show("\uE916", All.Last().Name + " \u00B7 " + Orders.Long(min), -1); }
    public static void Drop(One t) { All.Remove(t); Keep(); }
    public static void Start() { global::Notch.Second += () => { if (All.Count == 0) return; var now = DateTime.Now; foreach (var t in All.Where(t => t.End <= now).ToList()) { Drop(t); if (now - t.End < TimeSpan.FromMinutes(10)) Alarms.Ring(new Alarms.Item { At = new TimeSpan(now.Hour, now.Minute, 0), Name = t.Name == "Timer" ? "Your timer is done" : t.Name + " is done" }); else Notify.Own("germu.alarm", t.Name + " was done at " + t.End.ToString("t"), "The PC was asleep or off."); } }; }
    internal static string Left(TimeSpan t) { if (t < TimeSpan.Zero) t = TimeSpan.Zero; int s = (int)Math.Ceiling(t.TotalSeconds); return (s >= 3600 ? s / 3600 + ":" + (s % 3600 / 60).ToString("00") : (s / 60).ToString()) + ":" + (s % 60).ToString("00"); }

    // the rows in the timer panel: a small ring that empties, the name, what is left
    public static StackPanel Rows(Window of)
    {
        var p = new StackPanel(); var live = new List<Action>(); Action fill = () => { live.Clear(); p.Children.Clear(); foreach (var x in All.OrderBy(t => t.End)) { var t = x; var d = new DockPanel { Margin = new Thickness(10, 7, 6, 7) }; var ring = new System.Windows.Shapes.Path { Stroke = UI.Accent, StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 24, Height = 24 }; d.Children.Add(new Grid { Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0), Children = { new System.Windows.Shapes.Ellipse { Stroke = UI.B(0x2AFFFFFF), StrokeThickness = 3 }, ring } }); var del = UI.IconButton("\uE711", 9, () => Drop(t), "Stop it"); DockPanel.SetDock(del, Dock.Right); d.Children.Add(del); var left = UI.Text("", 15, UI.White, FontWeights.SemiBold); left.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(left, Dock.Right); d.Children.Add(left); var n = UI.Text(t.Name, 13.5, UI.White, FontWeights.Normal); n.VerticalAlignment = VerticalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(n); p.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 0, 6), Child = d }); Action look = () => { var r = t.End - DateTime.Now; left.Text = Left(r); double f = Math.Max(.001, Math.Min(.9999, r.TotalSeconds / t.Total)), a = f * 2 * Math.PI; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(12, 1.5), false, false); c.ArcTo(new Point(12 + Math.Sin(a) * 10.5, 12 - Math.Cos(a) * 10.5), new Size(10.5, 10.5), 0, f > .5, SweepDirection.Clockwise, true, false); } g.Freeze(); ring.Data = g; }; look(); live.Add(look); } };
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; tick.Tick += (s, e) => { foreach (var a in live) a(); }; fill(); Changed += fill; tick.Start(); of.Closed += (s, e) => { tick.Stop(); Changed -= fill; }; return p;
    }
}
