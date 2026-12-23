using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// How much you type, click, scroll and move the mouse. Only numbers: which key it was is not kept, not even for a moment. Off until you turn it on; in data\pulse.txt on this PC.
static class Pulse
{
    public class Day { public int Keys, Clicks, Wheel; public double Way; public int[] Hours = new int[24]; }   // Way: millimetres; Wheel: notches; Hours: keys in each hour
    static readonly string File_ = Path.Combine(Settings.DataDir, "pulse.txt"); static Dictionary<string, Day> all; static volatile bool on; static readonly bool[] down = new bool[256]; static int lastX = int.MinValue, lastY; static double mm = .18; static bool fresh; static DispatcherTimer save; public static event Action Beat;
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int what);
    public static bool On { get { return on; } } public static Dictionary<string, Day> All { get { return all ?? (all = Read(Settings.Lines(File_))); } }
    internal static Dictionary<string, Day> Read(IEnumerable<string> lines) { var r = new Dictionary<string, Day>(); foreach (string l in lines) { var p = l.Split('\t'); int k, c, w; double m; DateTime d; if (p.Length != 6 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) || !int.TryParse(p[1], out k) || !int.TryParse(p[2], out c) || !double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out m) || !int.TryParse(p[4], out w)) continue; var h = p[5].Split(','); int n; if (h.Length != 24) continue; r[p[0]] = new Day { Keys = k, Clicks = c, Way = m, Wheel = w, Hours = h.Select(x => int.TryParse(x, out n) ? n : 0).ToArray() }; } return r; }
    internal static List<string> Write(Dictionary<string, Day> d) { return d.OrderBy(p => p.Key, StringComparer.Ordinal).Skip(Math.Max(0, d.Count - 400)).Select(p => string.Join("\t", new[] { p.Key, p.Value.Keys.ToString(), p.Value.Clicks.ToString(), Math.Round(p.Value.Way).ToString(CultureInfo.InvariantCulture), p.Value.Wheel.ToString(), string.Join(",", p.Value.Hours) })).ToList(); }
    public static Day Of(DateTime d) { Day r; return All.TryGetValue(ScreenTime.Key(d), out r) ? r : new Day(); }
    static Day today; static DateTime todayIs; static Day Now { get { var t = DateTime.Today; if (today == null || todayIs != t) { string k = ScreenTime.Key(t); if (!All.TryGetValue(k, out today)) All[k] = today = new Day(); todayIs = t; } return today; } }
    static void Save() { if (!fresh || all == null) return; fresh = false; Settings.Write(File_, Write(all)); } public static void Clear() { all = new Dictionary<string, Day>(); today = null; fresh = false; if (File.Exists(File_)) File.Delete(File_); if (Beat != null) Beat(); }
    public static void Start()
    {
        try { using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) { var dc = g.GetHdc(); int w = GetDeviceCaps(dc, 4), px = GetDeviceCaps(dc, 118); g.ReleaseHdc(dc); if (w > 100 && px > 0) mm = w / (double)px; } } catch (Exception) { }
        Action sync = () => { bool want = Settings.Enabled && Settings.Bool("pulse.on", false); if (want == on) return; on = want; if (on) { if (save == null) { save = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) }; save.Tick += (s, e) => Save(); } var warm = Now; save.Start(); } else { save.Stop(); Save(); } }; sync(); Settings.Changed += sync; Application.Current.Exit += (s, e) => Save();
    }
    // from the hooks, on G-Notch's own thread: a few additions, no more
    public static void Key(int vk, bool press) { if (!on || vk < 0 || vk > 255) return; if (press == down[vk]) return; down[vk] = press; if (!press) return; var d = Now; d.Keys++; d.Hours[DateTime.Now.Hour]++; fresh = true; }
    public static void Mouse(int msg, IntPtr l) { if (msg == 0x200) { int x = Marshal.ReadInt32(l), y = Marshal.ReadInt32(l, 4); if (lastX != int.MinValue) { double dx = x - lastX, dy = y - lastY, n = Math.Sqrt(dx * dx + dy * dy); if (n < 900) { Now.Way += n * mm; fresh = true; } } lastX = x; lastY = y; } else if (msg == 0x201 || msg == 0x204 || msg == 0x207) { Now.Clicks++; fresh = true; } else if (msg == 0x20A) { Now.Wheel += Math.Max(1, Math.Abs((short)(Marshal.ReadInt32(l, 8) >> 16)) / 120); fresh = true; } }
    public static string Way(double mm) { double m = mm / 1000; return m >= 1000 ? (m / 1000).ToString("0.00", CultureInfo.CurrentCulture) + " km" : m.ToString(m < 10 ? "0.0" : "0", CultureInfo.CurrentCulture) + " m"; }
    // something to picture it by
    internal static string Like(double mm) { double m = mm / 1000; var l = new[] { Tuple.Create(1.0, "a big step"), Tuple.Create(12.0, "a bus"), Tuple.Create(25.0, "a swimming pool"), Tuple.Create(73.0, "a jumbo jet"), Tuple.Create(105.0, "a football pitch"), Tuple.Create(330.0, "the Eiffel Tower"), Tuple.Create(828.0, "the Burj Khalifa"), Tuple.Create(8849.0, "Mount Everest") }; var x = l.LastOrDefault(t => m >= t.Item1 * .8); if (x == null) return "Just begun"; double n = m / x.Item1; return n < 1.2 ? "About as long as " + x.Item2 : n.ToString(n < 3 ? "0.0" : "0") + " \u00D7 " + x.Item2; }
    internal static string Pages(int keys) { double p = keys / 1800.0; return p < .5 ? "Not a page yet" : p < 1.5 ? "About a page" : "About " + Math.Round(p).ToString("#,0") + " pages"; }
    public static string State { get { return on ? Now.Keys.ToString("#,0") + " keys today" : "Keys, clicks, metres"; } }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(pulse|my numbers|your numbers|key count|mouse distance|typing stats|keystrokes)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE9D2", Text = "Your numbers", Kind = State, Act = () => App.Open(new PulsePanel()) }; }
    internal static void Demo() { if (!App.Shooting) return; on = true; var r = new Random(3); all = new Dictionary<string, Day>(); for (int i = 0; i < 14; i++) { var d = new Day { Clicks = r.Next(900, 3200), Way = r.Next(150000, 620000), Wheel = r.Next(800, 4000) }; for (int h = 7; h < 23; h++) { d.Hours[h] = r.Next(0, 1400); d.Keys += d.Hours[h]; } all[ScreenTime.Key(DateTime.Today.AddDays(-i))] = d; } }
}

class PulsePanel : DropPanel
{
    readonly StackPanel page = new StackPanel(); readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; readonly Count[] counts = { new Count(), new Count(), new Count(), new Count() }; readonly TextBlock[] likes = { Small(), Small(), Small(), Small() }; Bars hours, week;
    static TextBlock Small() { return UI.Text("", 11, UI.Grey, FontWeights.Normal); }
    public PulsePanel() : base(480) { Title = "Your numbers"; Body.Children.Add(Kit.Title(Title)); Body.Children.Add(page); t.Tick += (s, e) => Look(); Pulse.Beat += Fill; Closed += (s, e) => { t.Stop(); Pulse.Beat -= Fill; }; Fill(); t.Start(); }
    void Fill()
    {
        page.Children.Clear(); if (!Pulse.On) { var a = UI.Text("Counts how many keys you press, how often you click, and how far your mouse travels. Only the numbers are kept, on this PC. Which keys they were is never stored.", 13, UI.Grey, FontWeights.Normal); a.TextWrapping = TextWrapping.Wrap; a.LineHeight = 19; a.Margin = new Thickness(4, 2, 4, 12); page.Children.Add(a); page.Children.Add(new WrapPanel { Children = { Kit.Pill("Turn on", () => { Settings.Set("pulse.on", true); Fill(); }) } }); return; }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-4, 0, -4, 0) }; var glyphs = new[] { "\uE765", "\uE8B0", "\uE816", "\uE74A" }; var names = new[] { "Keys", "Clicks", "Mouse", "Scrolled" }; for (int i = 0; i < 4; i++) { var h = new StackPanel { Orientation = Orientation.Horizontal }; h.Children.Add(UI.Glyph(glyphs[i], 13, UI.Accent)); var n = UI.Text(names[i], 12, UI.Grey, FontWeights.SemiBold); n.Margin = new Thickness(8, 0, 0, 0); h.Children.Add(n); Loose(counts[i]); Loose(likes[i]); var c = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(20), Padding = new Thickness(16, 13, 10, 13), Margin = new Thickness(4), Child = new StackPanel { Children = { h, counts[i], likes[i] } } }; g.Children.Add(c); if (Motions.Any) Mat.Pop(c, 40 + i * 50); } page.Children.Add(g);
        Action<string, UIElement> part = (s, x) => { var h = UI.Text(s, 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(4, 12, 0, 8); page.Children.Add(h); page.Children.Add(x); }; part("Keys by the hour, today", hours = new Bars(432, 74, true)); part("Keys in the last two weeks", week = new Bars(432, 74, false)); var foot = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; foot.Children.Add(Kit.Pill("Stop counting", () => { Settings.Set("pulse.on", false); Fill(); })); TextBlock w = null; bool sure = false; var del = Kit.Pill("Delete all", () => { if (!sure) { sure = true; w.Text = "Really delete?"; return; } Pulse.Clear(); Fill(); }); w = (TextBlock)del.Child; foot.Children.Add(del); page.Children.Add(foot); Look();
    }
    static void Loose(FrameworkElement f) { var p = f.Parent as Panel; if (p != null) p.Children.Remove(f); }
    void Look() { if (!Pulse.On || hours == null) return; var d = Pulse.Of(DateTime.Today); counts[0].Set(d.Keys, null); counts[1].Set(d.Clicks, null); counts[2].Set(d.Way, Pulse.Way); counts[3].Set(d.Wheel * 14.0, Pulse.Way); likes[0].Text = Pulse.Pages(d.Keys); likes[1].Text = d.Clicks == 0 ? "None yet" : Math.Round(d.Keys / (double)d.Clicks, 1) + " keys for each"; likes[2].Text = Pulse.Like(d.Way); likes[3].Text = "About " + Math.Max(0, d.Wheel / 8) + " screens"; hours.Set(d.Hours.Select(x => (double)x).ToArray(), DateTime.Now.Hour, i => i % 6 == 0 ? i.ToString("00") : ""); week.Set(Enumerable.Range(0, 14).Select(i => (double)Pulse.Of(DateTime.Today.AddDays(i - 13)).Keys).ToArray(), 13, i => DateTime.Today.AddDays(i - 13).Day.ToString()); }

    // a number that runs up to its new value
    class Count : TextBlock { double at, to; Func<double, string> say; readonly SpringRun run; public Count() { FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); FontSize = 27; FontWeight = FontWeights.SemiBold; Foreground = UI.White; run = new SpringRun(dt => { at += (to - at) * Math.Min(1, dt * 6); bool on = Math.Abs(to - at) > Math.Max(.4, to * .0005); if (!on) at = to; Put(); return on; }); Unloaded += (s, e) => run.Stop(); } void Put() { Text = say == null ? Math.Round(at).ToString("#,0") : say(at); } public void Set(double v, Func<double, string> s) { say = s; if (v == to && at == to) { Put(); return; } to = v; if (Motions.Any) run.Go(); else { at = to; Put(); } } }
    class Bars : FrameworkElement
    {
        readonly double w, h; double[] v = new double[0], at = new double[0]; int now; Func<int, string> name; readonly SpringRun run; public Bars(double w, double h, bool many) { this.w = w; this.h = h; Width = w; Height = h + 16; HorizontalAlignment = HorizontalAlignment.Left; run = new SpringRun(dt => { bool on = false; for (int i = 0; i < v.Length; i++) { at[i] += (v[i] - at[i]) * Math.Min(1, dt * (5 + (v.Length - i) * .25)); if (Math.Abs(v[i] - at[i]) > .003) on = true; else at[i] = v[i]; } InvalidateVisual(); return on; }); Unloaded += (s, e) => run.Stop(); }
        public void Set(double[] x, int n, Func<int, string> s) { double most = Math.Max(1, x.Max()); v = x.Select(k => k / most).ToArray(); if (at.Length != v.Length) at = new double[v.Length]; now = n; name = s; if (Motions.Any) run.Go(); else at = (double[])v.Clone(); InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { double each = w / Math.Max(1, v.Length), bar = Math.Min(20, each * .68); for (int i = 0; i < v.Length; i++) { double x = i * each + (each - bar) / 2, t = Math.Max(3, at[i] * h); d.DrawRoundedRectangle(UI.Tile, null, new Rect(x, 0, bar, h), bar / 3, bar / 3); d.DrawRoundedRectangle(i == now ? (Brush)UI.Accent : Mat.S(Color.FromArgb(0x70, 255, 255, 255)), null, new Rect(x, h - t, bar, t), Math.Min(bar / 3, t / 2), Math.Min(bar / 3, t / 2)); string s = name(i); if (s.Length == 0) continue; var f = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, i == now ? UI.White : UI.Grey); d.DrawText(f, new Point(x + (bar - f.Width) / 2, h + 3)); } }
    }
}
