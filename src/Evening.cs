using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Warmer and darker light for the evening, set in the graphics card's own colour table, so it costs nothing and is not in screenshots.
// What the table was before (a colour profile, say) is kept in data\light.bin and put back when this is off, when G-Notch closes, and after a crash.
static class Evening
{
    [StructLayout(LayoutKind.Sequential)] struct RAMP { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 768)] public ushort[] V; }
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string device, string port, IntPtr mode); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h); [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr h, ref RAMP r); [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr h, ref RAMP r);
    static readonly string File_ = Path.Combine(Settings.DataDir, "light.bin"); static readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) }, glide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
    static Dictionary<string, ushort[]> before; static double at, dimAt; static bool peek; public static bool Refused { get; private set; } public static event Action Changed;
    public static readonly string[] Ids = { "off", "sun", "on" };
    public static int Mode { get { return Math.Max(0, Array.IndexOf(Ids, Settings.Get("light.when", "off"))); } set { Settings.Set("light.when", Ids[Math.Max(0, Math.Min(2, value))]); } }
    public static double Warm { get { return Settings.Num("light.warm", .55, 0, 1); } } public static double Dim { get { return Settings.Num("light.dim", 0, 0, 1); } }

    // how much each of red, green and blue keeps: 0 is daylight, 1 is candle light; never less than half, which is as far as Windows lets a table go
    internal static double[] Gains(double warm, double dim)
    {
        double k = (6500 - Math.Max(0, Math.Min(1, warm)) * 3300) / 100, g = 99.47 * Math.Log(k) - 161.12, b = 138.52 * Math.Log(k - 10) - 305.04; const double g0 = 99.47 * 4.17438727 - 161.12, b0 = 138.52 * 4.00733319 - 305.04; double low = 1 - .45 * Math.Max(0, Math.Min(1, dim)); return new[] { 1, g / g0, b / b0 }.Select(x => Math.Max(.51, Math.Min(1, x) * low)).ToArray();
    }
    internal static ushort[] Table(ushort[] was, double[] gain) { var r = new ushort[768]; for (int c = 0; c < 3; c++) for (int i = 0; i < 256; i++) r[c * 256 + i] = (ushort)Math.Round(was[c * 256 + i] * gain[c]); return r; }
    static ushort[] Plain() { return Enumerable.Range(0, 768).Select(i => (ushort)(i % 256 * 257)).ToArray(); }
    // 0 by day, 1 at night, sliding for forty minutes round sunset and sunrise. NaN: no sunset known, then 7 PM and 7 AM
    internal static double Part(double hour, double rise, double set) { if (double.IsNaN(rise) || double.IsNaN(set)) { rise = 7; set = 19; } Func<double, double, double> up = (from, now) => Math.Max(0, Math.Min(1, (now - from + 1 / 3.0) * 1.5)); return hour > 12 ? up(set, hour) : 1 - up(rise, hour); }

    static void Each(Action<string, IntPtr> a) { foreach (var s in System.Windows.Forms.Screen.AllScreens) { var h = CreateDC("DISPLAY", s.DeviceName, null, IntPtr.Zero); if (h == IntPtr.Zero) continue; try { a(s.DeviceName, h); } finally { DeleteDC(h); } } }
    static void Remember()
    {
        if (before != null) return; before = new Dictionary<string, ushort[]>(); Each((n, h) => { var r = new RAMP { V = new ushort[768] }; if (GetDeviceGammaRamp(h, ref r)) before[n] = r.V; });
        try { using (var w = new BinaryWriter(File.Create(File_))) foreach (var b in before) { w.Write(b.Key); foreach (var v in b.Value) w.Write(v); } } catch (IOException e) { App.Log("evening light: " + e.Message); }
    }
    static Dictionary<string, ushort[]> Kept() { var d = new Dictionary<string, ushort[]>(); try { if (File.Exists(File_)) using (var r = new BinaryReader(File.OpenRead(File_))) while (r.BaseStream.Position < r.BaseStream.Length) { string n = r.ReadString(); d[n] = Enumerable.Range(0, 768).Select(i => r.ReadUInt16()).ToArray(); } } catch (Exception e) { App.Log("evening light: " + e.Message); } return d; }
    static void Apply(double warm, double dim)
    {
        Remember(); var g = Gains(warm, dim); bool ok = true; Each((n, h) => { ushort[] was; if (!before.TryGetValue(n, out was)) was = before[n] = Plain(); var r = new RAMP { V = Table(was, g) }; ok &= SetDeviceGammaRamp(h, ref r); }); if (Refused != !ok) { Refused = !ok; if (!ok) App.Log("evening light: Windows did not take the table"); if (Changed != null) Changed(); }
    }
    static void Restore(Dictionary<string, ushort[]> to) { Each((n, h) => { ushort[] was; var r = new RAMP { V = to.TryGetValue(n, out was) ? was : Plain() }; SetDeviceGammaRamp(h, ref r); }); try { File.Delete(File_); } catch (IOException) { } before = null; }

    public static void Start()
    {
        if (File.Exists(File_)) { var k = Kept(); if (k.Count > 0) Restore(k); }   // G-Notch ended without putting it back
        t.Tick += (s, e) => Look(); glide.Tick += (s, e) => Step(); Settings.Changed += Look; Look();
    }
    public static void Quit() { t.Stop(); glide.Stop(); if (before != null) Restore(before); at = dimAt = 0; }
    static double Now { get { int m = Settings.Enabled ? Mode : 0; if (peek) return 1; if (m != 1) return m == 2 ? 1 : 0; double rise = double.NaN, set = double.NaN; var d = AutoDark.Sun(DateTime.Now); if (d != null) { rise = d.Item1; set = d.Item2; } return Part(DateTime.Now.TimeOfDay.TotalHours, rise, set); } }
    static double goal, dimGoal;
    static void Look() { double n = Now; goal = Warm * n; dimGoal = Dim * n; t.IsEnabled = Settings.Enabled && Mode > 0; if (Math.Abs(goal - at) + Math.Abs(dimGoal - dimAt) > .004) glide.Start(); else if (before != null && at + dimAt > 0) Apply(at, dimAt); }   // again now and then: games and a new screen take the table away
    static void Step() { at += (goal - at) * .14; dimAt += (dimGoal - dimAt) * .14; if (Math.Abs(goal - at) + Math.Abs(dimGoal - dimAt) < .004) { at = goal; dimAt = dimGoal; glide.Stop(); } if (at + dimAt < .003 && goal + dimGoal == 0) { glide.Stop(); at = dimAt = 0; if (before != null) Restore(before); return; } Apply(at, dimAt); }
    // while the panel is open you see what you choose, also at noon
    public static void Peek(bool on) { if (peek == on) return; peek = on; Look(); }
    public static string State { get { return Mode == 0 ? "Off" : Mode == 2 ? "On" : at > .01 ? "On until sunrise" : "From sunset"; } }
    // for the self-test: a step nobody can see, there and back
    internal static bool Try() { bool same = true; int n = 0; Each((name, h) => { var a = new RAMP { V = new ushort[768] }; if (!GetDeviceGammaRamp(h, ref a)) return; n++; var b = new RAMP { V = a.V }; same &= SetDeviceGammaRamp(h, ref b); }); return n == 0 || same; }
}

class EveningPanel : DropPanel
{
    readonly WrapPanel ways = new WrapPanel(); readonly Lamp lamp = new Lamp(); readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    public EveningPanel() : base(380)
    {
        Title = "Evening light"; Body.Children.Add(Kit.Title(Title)); Body.Children.Add(lamp); ways.Margin = new Thickness(0, 14, 0, 6); foreach (var x in new[] { "Off", "From sunset", "Always" }) { int n = ways.Children.Count; ways.Children.Add(Kit.Pill(x, () => { Evening.Mode = n; Fill(); })); } Body.Children.Add(ways);
        Action<string, string, string, double, Action<double>> slide = (name, glyph, key, v, live) => { var h = UI.Text(name, 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(4, 8, 0, 6); Body.Children.Add(h); var b = new BarSlider(glyph) { Value = v }; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Changed += x => { Settings.Set(key, Math.Round(x, 2)); live(x); }; Body.Children.Add(b); };
        slide("How warm", "\uE706", "light.warm", Evening.Warm, x => lamp.Set(x, Evening.Dim)); slide("How much darker", "\uE708", "light.dim", Evening.Dim, x => lamp.Set(Evening.Warm, x)); says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(4, 12, 4, 0); Body.Children.Add(says); lamp.Set(Evening.Warm, Evening.Dim); Loaded += (s, e) => { if (!App.Shooting && Evening.Mode > 0) Evening.Peek(true); }; Closed += (s, e) => { Evening.Peek(false); Evening.Changed -= Fill; }; Evening.Changed += Fill; Fill();
    }
    void Fill() { int m = Evening.Mode; for (int i = 0; i < 3; i++) { var b = (Border)ways.Children[i]; b.Background = i == m ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = i == m ? UI.OnAccent : UI.White; } if (IsLoaded && !App.Shooting) Evening.Peek(m > 0); says.Text = Evening.Refused ? "Your graphics driver does not allow it. Windows' own night light may work." : m == 0 ? "Warmer, darker light is easier on tired eyes." : "You see it while this is open. " + (m == 1 ? "Then it comes slowly round sunset and goes at sunrise. " : "") + "Turn Windows' night light off, or both add up."; }
    // a window onto the evening: the lamp glows as warm and as bright as the screen will be
    class Lamp : FrameworkElement
    {
        double warm, dim, w, d, vw, vd, t; readonly SpringRun run; public Lamp() { Height = 120; run = new SpringRun(dt => { t += dt; vw += ((warm - w) * 60 - vw * Motions.Brake(60, 12)) * dt; w += vw * dt; vd += ((dim - d) * 60 - vd * Motions.Brake(60, 12)) * dt; d += vd * dt; bool more = Math.Abs(warm - w) + Math.Abs(dim - d) + Math.Abs(vw) + Math.Abs(vd) > .004; InvalidateVisual(); return more; }); Unloaded += (s, e) => run.Stop(); }
        public void Set(double warm, double dim) { this.warm = warm; this.dim = dim; if (Motions.Any) run.Go(); else { w = warm; d = dim; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext c)
        {
            double W = ActualWidth, H = ActualHeight; var g = Evening.Gains(w, d); Func<int, int, int, Color> m = (r, q, b) => Color.FromRgb((byte)(r * g[0]), (byte)(q * g[1]), (byte)(b * g[2])); c.PushClip(new RectangleGeometry(new Rect(0, 0, W, H), 20, 20)); c.DrawRectangle(new LinearGradientBrush(m(0x5C, 0x72, 0xB8), m(0xE8, 0xC8, 0xD8), 90), null, new Rect(0, 0, W, H)); var at = new Point(W * .5, H * .38); var glow = m(255, 246, 236); c.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xD0, glow.R, glow.G, glow.B), Color.FromArgb(0, glow.R, glow.G, glow.B)), null, at, 120, 90); c.DrawLine(new Pen(new SolidColorBrush(m(40, 40, 52)), 2), new Point(at.X, 0), new Point(at.X, at.Y - 20)); c.DrawGeometry(new SolidColorBrush(m(52, 54, 70)), null, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} Q{2} {3} {4} {1} Z", at.X - 34, at.Y + 4, at.X, at.Y - 46, at.X + 34))); c.DrawEllipse(new SolidColorBrush(glow), null, new Point(at.X, at.Y + 6), 12, 9); c.DrawRectangle(new SolidColorBrush(m(92, 66, 52)), null, new Rect(0, H - 22, W, 22));
            for (int i = 0; i < 5; i++) { double x = W * .5 + (i - 2) * 26 - 9, h = 24 + i * 7 % 13; var tone = new[] { m(0xE0, 0x6A, 0x5A), m(0xF0, 0xC0, 0x60), m(0x6A, 0xB0, 0x8A), m(0x6A, 0x8A, 0xD8), m(0xB8, 0x7A, 0xC8) }[i]; c.DrawRoundedRectangle(new SolidColorBrush(tone), null, new Rect(x, H - 22 - h, 18, h), 2, 2); } c.Pop();
        }
    }
}
