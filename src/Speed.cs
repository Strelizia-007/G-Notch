using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// How fast the internet is right now, measured against speed.cloudflare.com: a few answers for the delay, then several downloads and uploads at once for some seconds each.
class SpeedTest
{
    public enum Part { Delay, Down, Up, Done, Failed }
    public volatile Part Now; public double Ping, Jitter, Down, Up; public string Problem = ""; long moved; readonly CancellationTokenSource stop = new CancellationTokenSource(); readonly List<HttpWebRequest> open = new List<HttpWebRequest>();
    const string Host = "https://speed.cloudflare.com/"; const double Seconds = 7;
    double live; public double Live { get { return Now == Part.Down || Now == Part.Up ? Volatile.Read(ref live) : 0; } }   // Mbit/s
    public long Used { get { return Interlocked.Read(ref total); } } long total;
    public void Stop() { stop.Cancel(); lock (open) foreach (var r in open.ToList()) r.Abort(); }

    HttpWebRequest Ask(string path)
    {
        var r = (HttpWebRequest)WebRequest.Create(Host + path); r.Timeout = r.ReadWriteTimeout = 8000; r.UserAgent = "Mozilla/5.0"; r.ServicePoint.ConnectionLimit = 12; r.Proxy = WebRequest.DefaultWebProxy; lock (open) open.Add(r); return r;
    }
    void Gone(HttpWebRequest r) { lock (open) open.Remove(r); }
    public void Run()
    {
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var times = new List<double>();
            int lost = 0; for (int i = 0; i < 9 && !stop.IsCancellationRequested; i++) { var w = Stopwatch.StartNew(); var r = Ask("__down?bytes=0"); r.Timeout = 2500; try { using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) s.ReadByte(); if (i > 0) times.Add(w.Elapsed.TotalMilliseconds); } catch (WebException) { if (++lost > 3) throw; } finally { Gone(r); } }   // the server leaves one hanging now and then; the first one also opens the connection
            if (stop.IsCancellationRequested) return; Ping = Middle(times); Jitter = times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).DefaultIfEmpty(0).Average();
            Now = Part.Down; Down = Measure(Pull); if (stop.IsCancellationRequested) return; Now = Part.Up; Up = Measure(Push); if (stop.IsCancellationRequested) return; if (Down <= 0) throw new WebException("nothing came"); Now = Part.Done;
        }
        catch (Exception e) { if (!stop.IsCancellationRequested) { App.Log("speed test: " + e.Message); Problem = "No answer from the test server. Are you online?"; Now = Part.Failed; } }
    }
    internal static double Middle(List<double> l) { if (l.Count == 0) return 0; var s = l.OrderBy(x => x).ToList(); return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2; }
    double Measure(Action<Func<bool>> work)
    {
        Interlocked.Exchange(ref moved, 0); Volatile.Write(ref live, 0); var w = Stopwatch.StartNew(); bool end = false; Func<bool> go = () => !Volatile.Read(ref end) && !stop.IsCancellationRequested; var all = Enumerable.Range(0, 6).Select(i => Task.Factory.StartNew(() => { while (go()) try { work(go); } catch (Exception) { if (go()) Thread.Sleep(300); } }, TaskCreationOptions.LongRunning)).ToArray();
        var marks = new List<Tuple<double, long>> { Tuple.Create(0.0, 0L) };
        while (w.Elapsed.TotalSeconds < Seconds && !stop.IsCancellationRequested) { Thread.Sleep(200); double t = w.Elapsed.TotalSeconds; long m = Interlocked.Read(ref moved); marks.Add(Tuple.Create(t, m)); var was = marks[Math.Max(0, marks.Count - 6)]; Volatile.Write(ref live, Rate(was, marks[marks.Count - 1])); }
        Volatile.Write(ref end, true); lock (open) foreach (var r in open.ToList()) r.Abort(); Task.WaitAll(all, 3000); return Best(marks);
    }
    static double Rate(Tuple<double, long> a, Tuple<double, long> b) { return b.Item1 <= a.Item1 ? 0 : (b.Item2 - a.Item2) * 8 / 1e6 / (b.Item1 - a.Item1); }
    // without the slow start: from two seconds on
    internal static double Best(List<Tuple<double, long>> m) { var from = m.FirstOrDefault(x => x.Item1 >= 2) ?? m[0]; return Rate(from, m[m.Count - 1]); }
    void Count(int n) { Interlocked.Add(ref moved, n); Interlocked.Add(ref total, n); }
    void Pull(Func<bool> go) { var r = Ask("__down?bytes=25000000"); try { using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) { var b = new byte[65536]; int n; while (go() && (n = s.Read(b, 0, b.Length)) > 0) Count(n); } } finally { Gone(r); } }
    static readonly byte[] junk = Junk(); static byte[] Junk() { var b = new byte[32768]; new Random(1).NextBytes(b); return b; }
    void Push(Func<bool> go)
    {
        var r = Ask("__up"); r.Method = "POST"; r.ContentType = "application/octet-stream"; r.AllowWriteStreamBuffering = false; r.ContentLength = 8000000;
        try { using (var s = r.GetRequestStream()) for (long left = r.ContentLength; left > 0; ) { if (!go()) { r.Abort(); return; } int n = (int)Math.Min(junk.Length, left); s.Write(junk, 0, n); left -= n; Count(n); } using (r.GetResponse()) { } } finally { Gone(r); }
    }
}

// A glass dial from 0 to 1000 Mbit/s. The needle swings on a spring and drags its light behind it.
class SpeedDial : FrameworkElement
{
    static readonly double[] Marks = { 0, 5, 10, 25, 50, 100, 250, 500, 1000 }; double at, v, to; readonly SpringRun run; const double S = 250;
    public SpeedDial() { Width = S; Height = 196; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); }
    internal static double Turn(double mbit) { if (mbit <= 0) return 0; if (mbit >= 1000) return 1; int i = 1; while (Marks[i] < mbit) i++; return (i - 1 + (mbit - Marks[i - 1]) / (Marks[i] - Marks[i - 1])) / (Marks.Length - 1); }
    public void To(double mbit) { to = Turn(mbit); if (Motions.Any) run.Go(); else { at = to; InvalidateVisual(); } }
    bool Step(double dt) { v += ((to - at) * 60 - v * Motions.Brake(60, 9)) * dt; at += v * dt; bool more = Math.Abs(to - at) + Math.Abs(v) > .001; if (!more) at = to; InvalidateVisual(); return more; }
    static Point On(double t, double r) { double a = (-225 + 270 * t) * Math.PI / 180; return new Point(S / 2 + Math.Cos(a) * r, S / 2 + Math.Sin(a) * r); }
    static Geometry Arc(double from, double t, double r) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(On(from, r), false, false); c.ArcTo(On(t, r), new Size(r, r), 0, (t - from) * 270 > 180, SweepDirection.Clockwise, true, false); } g.Freeze(); return g; }
    protected override void OnRender(DrawingContext d)
    {
        double t = Math.Max(0, Math.Min(1.02, at)), r = 106; Func<Brush, double, Pen> pen = (b, w) => new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; d.DrawGeometry(null, pen(UI.B(0x26FFFFFF), 13), Arc(0, 1, r)); d.DrawGeometry(null, pen(UI.B(0x22FFFFFF), 1), Arc(0, 1, r + 7));
        if (t > .004) { for (int i = 12; i > 0; i--) { double a = Math.Max(0, t - i * .028), b = Math.Max(0, t - (i - 1) * .028); if (b - a > .001) { d.PushOpacity(.10 + .06 * (12 - i)); d.DrawGeometry(null, new Pen(UI.Accent, 13), Arc(a, b, r)); d.Pop(); } } d.PushOpacity(.42); d.DrawGeometry(null, pen(UI.Accent, 13), Arc(0, t, r)); d.Pop(); }
        for (int i = 0; i < Marks.Length; i++) { double m = i / (Marks.Length - 1.0); var f = new FormattedText(Marks[i].ToString("0"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11, m <= t ? UI.White : UI.Grey, 1.25); var p = On(m, r - 21); d.DrawText(f, new Point(p.X - f.Width / 2, p.Y - f.Height / 2)); }
        var tip = On(t, r - 34); var c = new Point(S / 2, S / 2); var side = new Vector(-(tip.Y - c.Y), tip.X - c.X); side.Normalize(); var n = new StreamGeometry(); using (var g = n.Open()) { g.BeginFigure(tip, true, true); g.LineTo(c + side * 4.5, true, true); g.LineTo(c - side * 4.5, true, true); } n.Freeze(); d.DrawGeometry(UI.White, null, n); d.DrawEllipse(UI.B(0xFF2A2A30), new Pen(UI.White, 3), c, 9, 9);
    }
}

class SpeedPanel : DropPanel
{
    SpeedTest test; readonly SpeedDial dial = new SpeedDial(); readonly System.Windows.Threading.DispatcherTimer look = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; readonly TextBlock big = UI.Text("0", 34, UI.White, FontWeights.Light), what = UI.Text("", 12.5, UI.Grey, FontWeights.SemiBold), last = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); readonly TextBlock[] cells = new TextBlock[3]; readonly Border again;
    public SpeedPanel(bool start) : base(340)
    {
        Title = "Speed test"; Body.Children.Add(Kit.Title("Speed test")); dial.HorizontalAlignment = HorizontalAlignment.Center; big.HorizontalAlignment = what.HorizontalAlignment = HorizontalAlignment.Center; big.VerticalAlignment = VerticalAlignment.Bottom; Body.Children.Add(new Grid { Children = { dial, big } }); what.Margin = new Thickness(0, 0, 0, 12); Body.Children.Add(what);
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -8, 0) }; for (int i = 0; i < 3; i++) { cells[i] = UI.Text("\u2013", 19, UI.White, FontWeights.SemiBold); g.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(16), Padding = new Thickness(12, 8, 6, 9), Margin = new Thickness(0, 0, 8, 0), Child = new StackPanel { Children = { UI.Text(new[] { "Download", "Upload", "Delay" }[i], 11.5, UI.Grey, FontWeights.SemiBold), cells[i] } } }); } Body.Children.Add(g);
        last.Margin = new Thickness(4, 10, 0, 8); last.TextWrapping = TextWrapping.Wrap; Body.Children.Add(last); again = Kit.Pill("Start", Go); again.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(again); Before(); look.Tick += (s, e) => Look(); Closed += (s, e) => { look.Stop(); if (test != null) test.Stop(); }; if (start) Loaded += (s, e) => Go();
    }
    void Before() { var p = Settings.Get("speed.last", "").Split('|'); last.Text = p.Length == 4 ? "Last time " + p[1] + " down, " + p[2] + " up, " + p[0] : "Measured with speed.cloudflare.com. It moves as much data as your line can in 14 seconds."; what.Text = "Mbit/s"; }
    void Go() { if (test != null && look.IsEnabled) return; Before(); foreach (var c in cells) c.Text = "\u2013"; big.Text = "0"; dial.To(0); again.Visibility = Visibility.Hidden; test = new SpeedTest(); var t = test; Task.Factory.StartNew(t.Run, TaskCreationOptions.LongRunning); look.Start(); }
    internal static string Says(double m) { return m >= 100 ? Math.Round(m).ToString("0") : m.ToString("0.0", CultureInfo.CurrentCulture); }
    void Look()
    {
        var p = test.Now; if (p > SpeedTest.Part.Delay && p != SpeedTest.Part.Failed) cells[2].Text = Math.Round(test.Ping) + " ms"; if (p > SpeedTest.Part.Down && p != SpeedTest.Part.Failed) cells[0].Text = Says(test.Down); what.Text = p == SpeedTest.Part.Delay ? "Asking how long an answer takes" : p == SpeedTest.Part.Down ? "Download, Mbit/s" : p == SpeedTest.Part.Up ? "Upload, Mbit/s" : "";
        if (p == SpeedTest.Part.Down || p == SpeedTest.Part.Up) { big.Text = Says(test.Live); dial.To(test.Live); return; } if (p == SpeedTest.Part.Delay) return;
        look.Stop(); again.Visibility = Visibility.Visible; ((TextBlock)again.Child).Text = "Again"; if (p == SpeedTest.Part.Failed) { what.Text = test.Problem; big.Text = "0"; dial.To(0); return; }
        cells[1].Text = Says(test.Up); big.Text = Says(test.Down); dial.To(test.Down); what.Text = Means(test.Down); last.Text = "Used " + Math.Round(test.Used / 1e6) + " MB. The delay swings by " + Math.Round(test.Jitter) + " ms."; Settings.Set("speed.last", DateTime.Now.ToString("d MMM, HH:mm") + "|" + Says(test.Down) + "|" + Says(test.Up) + "|" + Math.Round(test.Ping));
    }
    internal static string Means(double m) { return m >= 100 ? "Mbit/s, plenty for everything" : m >= 25 ? "Mbit/s, fine for 4K video" : m >= 8 ? "Mbit/s, fine for HD video and calls" : m >= 3 ? "Mbit/s, enough for calls" : "Mbit/s, pages will load slowly"; }
    internal void Pretend(double m) { cells[0].Text = Says(m); cells[1].Text = "18.4"; cells[2].Text = "23 ms"; big.Text = Says(m); dial.To(m); what.Text = Means(m); }
}

// Says when the internet goes and comes back, and when a VPN connects. Waits three seconds first, as a change of network looks like a loss for a moment.
static class NetWatch
{
    static bool? online; static string vpn; static readonly System.Windows.Threading.DispatcherTimer rest = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
    public static void Start() { rest.Tick += (s, e) => { rest.Stop(); Look(); }; NetworkChange.NetworkAddressChanged += (s, e) => App.UI.BeginInvoke(new Action(() => { rest.Stop(); rest.Start(); })); Look(); }
    internal static bool IsVpn(string name, string about, NetworkInterfaceType kind) { return kind == NetworkInterfaceType.Ppp || Regex.IsMatch(name + " " + about, @"\bvpn\b|wireguard|wintun|openvpn|\btap-|proton|nordlynx|mullvad|tailscale|zerotier|anyconnect|fortinet|globalprotect|cloudflare warp", RegexOptions.IgnoreCase); }
    static async void Look()
    {
        bool now = false; string on = null;
        await Task.Run(() => { try { foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)) { bool v = IsVpn(n.Name, n.Description, n.NetworkInterfaceType); if (v && n.GetIPProperties().UnicastAddresses.Any(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)) on = on ?? n.Name; if (!v && n.GetIPProperties().GatewayAddresses.Count > 0) now = true; } } catch (NetworkInformationException e) { App.Log("network: " + e.Message); now = online ?? true; on = vpn; } });
        if (online != null && Settings.Bool("net.on", true)) { if (online != now) Osd.Show(now ? "\uE701" : "\uEB55", now ? "Back online" : "No connection", -1); else if (vpn != on) Osd.Show("\uE705", on != null ? "VPN on \u00B7 " + on : "VPN off", -1); } online = now; vpn = on;
    }
}
