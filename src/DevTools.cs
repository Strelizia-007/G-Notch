using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// For people who write programs: who listens on a port, tidy JSON, ping, filler text.
static class DevTools
{
    [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(IntPtr to, ref int size, bool order, int family, int kind, int zero);
    // the programs that listen on a port, over IPv4 and IPv6
    internal static List<int> Listen(int port)
    {
        var l = new List<int>(); foreach (int family in new[] { 2, 23 }) { int size = 0; GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, 3, 0); if (size == 0) continue; size += 4096; var p = Marshal.AllocHGlobal(size); try { if (GetExtendedTcpTable(p, ref size, false, family, 3, 0) != 0) continue; int n = Marshal.ReadInt32(p), row = family == 2 ? 24 : 56, at = family == 2 ? 8 : 20, id = family == 2 ? 20 : 52; for (int i = 0; i < n; i++) { int o = 4 + i * row, q = Marshal.ReadInt32(p, o + at); if (((q & 0xFF) << 8 | q >> 8 & 0xFF) == port) l.Add(Marshal.ReadInt32(p, o + id)); } } finally { Marshal.FreeHGlobal(p); } } return l.Distinct().ToList();
    }
    // JSON with line breaks and two spaces a step, or null when the brackets don't fit
    internal static string Tidy(string s)
    {
        s = s.Trim(); if (s.Length < 2 || s[0] != '{' && s[0] != '[') return null; var b = new StringBuilder(); var open = new Stack<char>(); bool text = false; Action line = () => { b.Append("\r\n").Append(' ', open.Count * 2); };
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; if (text) { b.Append(c); if (c == '\\' && i + 1 < s.Length) b.Append(s[++i]); else if (c == '"') text = false; continue; } if (char.IsWhiteSpace(c)) continue; if (open.Count == 0 && i > 0) return null;
            if (c == '"') { text = true; b.Append(c); } else if (c == '{' || c == '[') { b.Append(c); open.Push(c); int j = i + 1; while (j < s.Length && char.IsWhiteSpace(s[j])) j++; if (j < s.Length && s[j] == (c == '{' ? '}' : ']')) { b.Append(s[j]); open.Pop(); i = j; } else line(); } else if (c == '}' || c == ']') { if (open.Count == 0 || open.Pop() != (c == '}' ? '{' : '[')) return null; line(); b.Append(c); } else if (c == ',') { b.Append(c); line(); } else if (c == ':') b.Append(": "); else b.Append(c);
        }
        return open.Count == 0 && !text ? b.ToString() : null;
    }
    internal static string Lorem(int words) { var w = "lorem ipsum dolor sit amet consectetur adipiscing elit sed do eiusmod tempor incididunt ut labore et dolore magna aliqua ut enim ad minim veniam quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur excepteur sint occaecat cupidatat non proident sunt in culpa qui officia deserunt mollit anim id est laborum".Split(' '); var b = new StringBuilder(); bool big = true; for (int i = 0; i < words; i++) { string x = w[i % w.Length]; if (b.Length > 0) b.Append(' '); b.Append(big ? char.ToUpper(x[0]) + x.Substring(1) : x); big = false; if (i == words - 1 || i % 13 == 12) { b.Append('.'); big = true; } } return b.ToString(); }

    public static List<Orders.Order> Say(string q, string low)
    {
        var to = new List<Orders.Order>(); Action<string, string, string, Action> add = (g, t, k, a) => to.Add(new Orders.Order { Glyph = g, Text = t, Kind = k, Act = a });
        var m = Regex.Match(low, @"^(?:kill )?port\s+(\d{1,5})$"); int port; if (m.Success && int.TryParse(m.Groups[1].Value, out port) && port > 0 && port < 65536) { var who = Listen(port); if (who.Count == 0) add("\uE968", "Port " + port + " is free", "Nothing listens there", null); foreach (int id in who) { int me = id; string name = "process " + id; try { using (var p = Process.GetProcessById(id)) name = p.ProcessName; } catch (ArgumentException) { } catch (InvalidOperationException) { } if (id <= 4) add("\uE968", "Port " + port + ": Windows itself", "Process " + id, null); else add("\uE968", "Port " + port + ": " + name, "Enter ends it, process " + id, () => End(me, name, port)); } }
        if (low == "json" || low == "format json" || low == "tidy json") { string s = null; try { if (Clipboard.ContainsText()) s = Clipboard.GetText(); } catch (Exception) { } string t = s == null || s.Length > 5000000 ? null : Tidy(s); add("\uE943", t == null ? "Copy some JSON first" : "Tidy the JSON you copied, " + t.Split('\n').Length + " lines", "Clipboard", t == null ? (Action)null : () => Quick.Copy(t, false)); }
        m = Regex.Match(low, @"^lorem(?:\s+ipsum)?(?:\s+(\d{1,4}))?$"); if (m.Success) { int n = m.Groups[1].Success ? Math.Max(1, int.Parse(m.Groups[1].Value)) : 50; add("\uE8C8", "Filler text, " + n + " words", "Enter copies it", () => Quick.Copy(Lorem(n), false)); }
        m = Regex.Match(low, @"^ping\s+([a-z0-9][a-z0-9.-]{1,80})$"); if (m.Success) { string host = m.Groups[1].Value; add("\uE968", "Ping " + host, "Four times", () => Ping(host)); }
        m = Regex.Match(q, @"^watch\s+(\S+)$", RegexOptions.IgnoreCase); string web = m.Success ? MyKeys.Web(m.Groups[1].Value) : null; if (web != null) add("\uE7B3", "Watch " + Sites.Short(web), "Tells you when it is down", () => { if (Sites.Add(web)) App.Open(new SitesPanel()); });
        return to;
    }
    static void End(int id, string name, int port) { try { using (var p = Process.GetProcessById(id)) { p.Kill(); p.WaitForExit(2000); } Osd.Show("\uE74D", name + " ended, port " + port + " is free", -1); } catch (Exception e) { App.Log("port " + port + ": " + e.Message); Osd.Show("\uE783", "Windows won't let " + name + " be ended", -1); } }
    static async void Ping(string host)
    {
        Osd.Show("\uE968", "Ping " + host + "\u2026", -1); var l = new List<long>(); string bad = "no answer"; for (int i = 0; i < 4; i++) { try { using (var p = new System.Net.NetworkInformation.Ping()) { var r = await p.SendPingAsync(host, 2500); if (r.Status == System.Net.NetworkInformation.IPStatus.Success) l.Add(r.RoundtripTime); } } catch (System.Net.NetworkInformation.PingException) { bad = "not found"; break; } if (i < 3) await Task.Delay(250); } Osd.Show(l.Count > 0 ? "\uE968" : "\uE783", host + ": " + (l.Count == 0 ? bad : Math.Round(l.Average()) + " ms" + (l.Count < 4 ? ", " + (4 - l.Count) + " of 4 lost" : "")), -1);
    }
}

// Websites and servers of yours, looked at every five minutes. Two misses in a row and the notch says so; it says so again when they are back.
static class Sites
{
    public class Site { public string Url; public readonly List<int> Ms = new List<int>(); public int Bad; public string Why = ""; public DateTime At, Down; public bool Busy; }   // Ms: how long each answer took, -1 for none
    public const int Most = 12, Keep = 60; static List<Site> all; public static event Action Changed; static readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
    public static List<Site> All { get { return all ?? (all = Read(Settings.Get("sites", ""))); } }
    internal static List<Site> Read(string s) { return s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(u => SitesPanel.Address(u) != null).Take(Most).Select(u => new Site { Url = u }).ToList(); }
    internal static string Short(string u) { return Regex.Replace(u, @"^https?://(www\.)?|/$", ""); }
    static void Save() { Settings.Set("sites", string.Join(" ", All.Select(s => s.Url))); if (Changed != null) Changed(); }
    public static bool Add(string url) { if (All.Any(s => s.Url == url)) return true; if (All.Count >= Most) { Osd.Show("\uE783", "Up to " + Most + " sites", -1); return false; } var n = new Site { Url = url }; All.Add(n); Save(); Look(n); return true; }
    public static void Remove(Site s) { All.Remove(s); Save(); }
    public static void Start() { t.Tick += (s, e) => { if (All.Count > 0) foreach (var x in All.Where(x => DateTime.Now - x.At > TimeSpan.FromMinutes(x.Bad > 0 ? .9 : 4.9)).ToList()) Look(x); }; t.Start(); }
    static HttpClient http;
    public static async void Look(Site s)
    {
        if (s.Busy || !Settings.Enabled) return; s.Busy = true; s.At = DateTime.Now; int ms = -1; string why = "";
        try { if (http == null) { http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) }; http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (compatible; G-Notch)"); http.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true }; } var w = Stopwatch.StartNew(); using (var r = await http.GetAsync(s.Url, HttpCompletionOption.ResponseHeadersRead)) { int c = (int)r.StatusCode; if (c < 500) ms = (int)w.ElapsedMilliseconds; else why = "error " + c; } }
        catch (TaskCanceledException) { why = "no answer in 15 seconds"; } catch (Exception e) { var x = e; while (x.InnerException != null) x = x.InnerException; why = x is System.Net.Sockets.SocketException || x is System.Net.WebException ? "can't be reached" : x.Message; }
        s.Busy = false; if (ms < 0 && !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) return;   // this PC is offline: says nothing about the site
        string card = Heard(s, ms, why, DateTime.Now); if (card != null && All.Contains(s)) Notify.Own("germu.site", Short(s.Url) + (ms < 0 ? " is down" : " is back"), card, Tuple.Create<string, Action>("Open", () => AppId.Launch(s.Url))); if (Changed != null) Changed();
    }
    // the words of a card when something changed, else null
    internal static string Heard(Site s, int ms, string why, DateTime now) { s.Ms.Add(ms); if (s.Ms.Count > Keep) s.Ms.RemoveAt(0); s.Why = why; if (ms < 0) { if (++s.Bad == 1) s.Down = now; return s.Bad == 2 ? char.ToUpper(why[0]) + why.Substring(1) : null; } int was = s.Bad; s.Bad = 0; if (was < 2) return null; int min = (int)Math.Round((now - s.Down).TotalMinutes); return "It was away for " + (min < 1 ? "a moment" : min < 60 ? min + " min" : min / 60 + " h " + min % 60 + " min"); }
    public static string State { get { return All.Count == 0 ? "Watch your sites" : All.Any(s => s.Bad > 1) ? All.Count(s => s.Bad > 1) + " down" : All.Count + (All.Count == 1 ? " site fine" : " sites fine"); } }
}

class SitesPanel : DropPanel
{
    readonly StackPanel list = new StackPanel();
    public SitesPanel() : base(430)
    {
        Title = "Your sites"; ConfigWindow.ThinBars(this); var head = new DockPanel(); var now = Kit.Pill("Look now", () => { foreach (var s in Sites.All) Sites.Look(s); }); DockPanel.SetDock(now, Dock.Right); head.Children.Add(now); head.Children.Add(Kit.Title("Your sites")); Body.Children.Add(head); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 6, 0, 0) });
        var box = Kit.Input("Add one, like example.com or http://my-server:8080"); box.Margin = new Thickness(0, 6, 0, 0); Body.Children.Add(box); box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; string u = Address(box.Text); if (u != null && Sites.Add(u)) box.Text = ""; }; Sites.Changed += Fill; Closed += (s, e) => Sites.Changed -= Fill; Fill();
    }
    // an address without a dot is one in your own network, and only with http written out
    internal static string Address(string s) { s = s.Trim(); string w = MyKeys.Web(s); if (w != null) return w; Uri u; return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && u.Host.Length > 0 ? u.AbsoluteUri : null; }
    void Fill()
    {
        list.Children.Clear(); if (Sites.All.Count == 0) { var none = UI.Text("G-Notch looks at them every five minutes while it runs, and the notch says when one is down or back.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(4, 0, 4, 4); list.Children.Add(none); }
        foreach (var x in Sites.All.OrderByDescending(s => s.Bad > 0))
        {
            var s = x; var d = new DockPanel { Margin = new Thickness(13, 11, 8, 11) }; var ink = s.Ms.Count == 0 ? UI.B(0xFF8A95A8) : s.Bad > 0 ? UI.B(0xFFFF6B62) : UI.B(0xFF45D07A); var dot = new Grid { Width = 22, Height = 22, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center }; var wave = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = ink, Opacity = .5, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1) }; dot.Children.Add(wave); dot.Children.Add(new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = ink }); d.Children.Add(dot);
            if (Motions.Any) { var a = new System.Windows.Media.Animation.DoubleAnimation(1, 2.3, TimeSpan.FromSeconds(1.7)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }; System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, 30); wave.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, a); wave.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, a); var f = new System.Windows.Media.Animation.DoubleAnimation(.5, 0, TimeSpan.FromSeconds(1.7)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }; System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(f, 30); wave.BeginAnimation(OpacityProperty, f); }
            var del = UI.IconButton("\uE711", 9, () => Sites.Remove(s), "Don't watch it"); DockPanel.SetDock(del, Dock.Right); d.Children.Add(del); if (s.Ms.Count > 1) { var g = new Spark(s.Ms.ToList(), 96, 30) { VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(g, Dock.Right); d.Children.Add(g); } var n = UI.Text(Sites.Short(s.Url), 14, UI.White, FontWeights.SemiBold); n.TextTrimming = TextTrimming.CharacterEllipsis; n.ToolTip = s.Url; int good = s.Ms.Count(v => v >= 0); d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Children = { n, UI.Text(s.Ms.Count == 0 ? "Looking\u2026" : s.Bad > 0 ? "Down since " + s.Down.ToString("t") + ", " + s.Why : s.Ms.Last() + " ms" + (good < s.Ms.Count ? ", " + Math.Round(100.0 * good / s.Ms.Count) + "% there" : ""), 12, UI.Grey, FontWeights.Normal) } });
            list.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Margin = new Thickness(0, 0, 6, 7), Child = d });
        }
    }
    class Spark : FrameworkElement
    {
        readonly List<int> l; public Spark(List<int> l, double w, double h) { this.l = l; Width = w; Height = h; }
        protected override void OnRender(DrawingContext d) { double top = Math.Max(50, l.Max()) * 1.1, step = Width / (Sites.Keep - 1), x0 = Width - (l.Count - 1) * step; Point? was = null; var pen = new Pen(UI.B(0xE0FFFFFF), 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; for (int i = 0; i < l.Count; i++) { double x = x0 + i * step; if (l[i] < 0) { d.DrawRectangle(UI.B(0xFFFF6B62), null, new Rect(x - .8, 2, 1.8, Height - 4)); was = null; continue; } var p = new Point(x, Height - 2 - (Height - 6) * l[i] / top); if (was != null) d.DrawLine(pen, was.Value, p); was = p; } }
    }
}
