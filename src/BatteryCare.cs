using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// How much of the battery is left, how much of it still works, and how the last day went. A sample every five minutes in data\battery.txt, a day's worth.
static class BatteryCare
{
    public class Now { public double Design, Full, Left, Watt; public bool Plugged; public double Health { get { return Design > 0 && Full > 0 ? Math.Min(1, Full / Design) : 0; } } public double Level { get { return Full > 0 ? Math.Max(0, Math.Min(1, Left / Full)) : 0; } } }
    public static Now Read()
    {
        try { var r = Windows.Devices.Power.Battery.AggregateBattery.GetReport(); if (r.FullChargeCapacityInMilliwattHours == null || r.RemainingCapacityInMilliwattHours == null) return null; return new Now { Design = (r.DesignCapacityInMilliwattHours ?? 0) / 1000.0, Full = r.FullChargeCapacityInMilliwattHours.Value / 1000.0, Left = r.RemainingCapacityInMilliwattHours.Value / 1000.0, Watt = (r.ChargeRateInMilliwatts ?? 0) / 1000.0, Plugged = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online }; }
        catch (Exception e) { App.Log("battery: " + e.Message); return null; }
    }
    static readonly string File_ = Path.Combine(Settings.DataDir, "battery.txt"); public class Dot { public DateTime At; public int Level; public bool Plugged; } static List<Dot> day; static bool told;
    public static List<Dot> Day { get { return day ?? (day = Settings.Lines(File_).Select(Parse).Where(d => d != null).ToList()); } }
    internal static Dot Parse(string l) { var p = l.Split(' '); DateTime at; int n; return p.Length == 3 && DateTime.TryParseExact(p[0], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out at) && int.TryParse(p[1], out n) && n >= 0 && n <= 100 ? new Dot { At = at, Level = n, Plugged = p[2] == "1" } : null; }
    internal static string Line(Dot d) { return d.At.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture) + " " + d.Level + " " + (d.Plugged ? 1 : 0); }
    public static void Start() { var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) }; t.Tick += (s, e) => Sample(); t.Start(); Sample(); }
    static void Sample()
    {
        var p = System.Windows.Forms.SystemInformation.PowerStatus; if (p.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) || p.BatteryLifePercent > 1) return; var now = DateTime.Now; int level = (int)Math.Round(p.BatteryLifePercent * 100); bool on = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        Day.RemoveAll(d => d.At < now.AddHours(-24) || d.At > now); if (Day.Count > 0 && now - Day[Day.Count - 1].At < TimeSpan.FromMinutes(3)) return; Day.Add(new Dot { At = now, Level = level, Plugged = on }); try { Settings.Write(File_, Day.Select(Line)); } catch (IOException e) { App.Log("battery days: " + e.Message); }
        if (!on || level < 78) told = false; else if (!told && level >= 80 && Settings.Bool("battery.eighty", false)) { told = true; Notify.Own("germu.battery", "Charged to " + level + "%", "Pull the plug now and the battery lives longer."); }
    }
    internal static string Time(Now n) { double h = n.Watt < -.5 ? n.Left / -n.Watt : n.Watt > .5 ? (n.Full - n.Left) / n.Watt : 0; return h <= 0 || h > 48 ? "" : (h >= 1 ? (int)h + " h " : "") + (int)(h % 1 * 60) + " min " + (n.Watt < 0 ? "left" : "until full"); }
    internal static string Word(double health) { return health >= .9 ? "As good as new" : health >= .8 ? "Good" : health >= .65 ? "Worn, still fine" : "Tired, a new one would help"; }
}

// A glass battery with something alive in it: the liquid sloshes when it comes, bubbles rise while it charges.
class LiquidBattery : FrameworkElement
{
    readonly double w, h, level; readonly bool charging; double t, y, v, tilt = .5, vt; readonly SpringRun run; readonly Brush deep, back; readonly bool pale; static readonly Random r = new Random(5); readonly double[][] bubbles = Enumerable.Range(0, 12).Select(i => new[] { r.NextDouble(), r.NextDouble(), 1.5 + r.NextDouble() * 3, .25 + r.NextDouble() * .35 }).ToArray();
    public LiquidBattery(double w, double h, double level, bool charging) { this.w = w; this.h = h; this.level = level; this.charging = charging; Width = w; Height = h; var c = level <= .2 && !charging ? Color.FromRgb(0xFF, 0x5A, 0x52) : charging ? Color.FromRgb(0x3E, 0xD6, 0x6B) : Theme.Shade(Theme.Accent, 0, 255); pale = level > .5 && Skin.Light(c) > 150; deep = Mat.Down(Theme.Shade(c, .35, 255), c); back = new SolidColorBrush(c) { Opacity = .38 }; back.Freeze(); y = Motions.Full ? 0 : level; if (!Motions.Full) tilt = 0; run = new SpringRun(Step); Loaded += (s, e) => { if (Motions.Any) run.Go(); }; Unloaded += (s, e) => run.Stop(); }
    bool Step(double dt) { t += dt; v += ((level - y) * 26 - v * Motions.Brake(26, 5)) * dt; y += v * dt; vt += (-tilt * 40 - vt * 2.4) * dt; tilt += vt * dt; InvalidateVisual(); return true; }
    Geometry Wave(Rect b, double phase, double amp) { var g = new StreamGeometry(); double top = b.Bottom - b.Height * Math.Max(0, Math.Min(1.05, y)); using (var c = g.Open()) { c.BeginFigure(new Point(b.Left, b.Bottom), true, true); for (int i = 0; i <= 28; i++) { double k = i / 28.0; c.LineTo(new Point(b.Left + b.Width * k, top + Math.Sin(k * 7 + t * 2.1 + phase) * amp + (k - .5) * tilt * 34), true, true); } c.LineTo(new Point(b.Right, b.Bottom), true, true); } g.Freeze(); return g; }
    protected override void OnRender(DrawingContext d)
    {
        double cap = w * .05; var shell = new Rect(1, 1, w - cap - 6, h - 2); double c = h * .27; d.DrawRoundedRectangle(UI.B(0x55FFFFFF), null, new Rect(w - cap - 2, h * .33, cap, h * .34), 4, 4); d.DrawRoundedRectangle(UI.B(0x24000000), new Pen(UI.B(0x80FFFFFF), 2), shell, c, c); var inn = shell; inn.Inflate(-6, -6); double ic = c - 6; d.PushClip(new RectangleGeometry(inn, ic, ic)); d.DrawGeometry(back, null, Wave(inn, 1.7, 4.5)); d.DrawGeometry(deep, null, Wave(inn, 0, 3.2));
        if (charging) foreach (var b in bubbles) { double p = (t * b[3] + b[1]) % 1, top = inn.Bottom - inn.Height * y; d.DrawEllipse(UI.B(0x70FFFFFF), null, new Point(inn.Left + inn.Width * b[0] + Math.Sin(t * 2 + b[1] * 9) * 3, inn.Bottom - (inn.Bottom - top) * p), b[2] * (1 - p * .4), b[2] * (1 - p * .4)); } d.Pop();
        d.DrawRoundedRectangle(Mat.Down(Color.FromArgb(0x60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Rect(inn.X + 4, inn.Y + 2, inn.Width - 8, inn.Height * .36), ic, ic); var f = new FormattedText(Math.Round(level * 100) + "%", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), h * .34, Brushes.White, 1.25); var at = new Point(shell.X + (shell.Width - f.Width) / 2, shell.Y + (shell.Height - f.Height) / 2); d.PushOpacity(.35); f.SetForegroundBrush(pale ? Brushes.White : Brushes.Black); d.DrawText(f, new Point(at.X, at.Y + 1.5)); d.Pop(); f.SetForegroundBrush(pale ? UI.B(0xFF1C1C22) : Brushes.White); d.DrawText(f, at);
    }
}

class BatteryPanel : DropPanel
{
    public BatteryPanel() : base(380)
    {
        Title = "Battery"; Body.Children.Add(Kit.Title("Battery")); var n = BatteryCare.Read(); if (n == null) { var none = UI.Text("This PC has no battery, or Windows says nothing about it.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; Body.Children.Add(none); return; }
        Body.Children.Add(new LiquidBattery(330, 104, n.Level, n.Plugged && n.Watt > .5) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 10) }); string time = BatteryCare.Time(n); var line = UI.Text(n.Plugged ? n.Watt > .5 ? "Charging with " + n.Watt.ToString("0.0") + " W" : "Plugged in, not charging" : "Using " + Math.Abs(n.Watt).ToString("0.0") + " W", 13.5, UI.White, FontWeights.SemiBold); line.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(line); if (time.Length > 0) { var t = UI.Text(time, 12.5, UI.Grey, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(t); }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 12, -8, 0) }; g.Children.Add(RecapPanel.Cell("\uE95E", n.Health > 0 ? Math.Round(n.Health * 100) + "%" : "\u2013", n.Health > 0 ? BatteryCare.Word(n.Health) : "health unknown")); g.Children.Add(RecapPanel.Cell("\uE83F", n.Full.ToString("0.0") + " Wh", n.Design > 0 ? "of " + n.Design.ToString("0.0") + " Wh when new" : "when full")); Body.Children.Add(g);
        if (BatteryCare.Day.Count > 2) { var h = UI.Text("The last 24 hours", 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(4, 4, 0, 6); Body.Children.Add(h); Body.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(16), Padding = new Thickness(10), Child = new Chart(BatteryCare.Day.ToList(), 306, 74) }); }
        TextBlock w = null; Func<bool> on = () => Settings.Bool("battery.eighty", false); var pill = Kit.Pill("Tell me at 80%", () => { Settings.Set("battery.eighty", !on()); w.Text = on() ? "You are told at 80%" : "Tell me at 80%"; }); w = (TextBlock)pill.Child; if (on()) w.Text = "You are told at 80%"; pill.ToolTip = "A battery that is not always full lives longer"; pill.HorizontalAlignment = HorizontalAlignment.Left; pill.Margin = new Thickness(0, 10, 0, 0); Body.Children.Add(pill);
    }
    class Chart : FrameworkElement
    {
        readonly List<BatteryCare.Dot> l; public Chart(List<BatteryCare.Dot> l, double w, double h) { this.l = l; Width = w; Height = h; }
        protected override void OnRender(DrawingContext d)
        {
            var end = DateTime.Now; Func<BatteryCare.Dot, Point> at = x => new Point(Width * (1 - (end - x.At).TotalHours / 24), Height - 12 - (Height - 14) * x.Level / 100); for (int i = 1; i < l.Count; i++) { if (l[i].At - l[i - 1].At > TimeSpan.FromMinutes(20)) continue; var a = at(l[i - 1]); var b = at(l[i]); var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(a.X, Height - 12), true, true); c.LineTo(a, false, false); c.LineTo(b, false, false); c.LineTo(new Point(b.X, Height - 12), false, false); } g.Freeze(); var ink = l[i].Plugged ? Color.FromRgb(0x3E, 0xD6, 0x6B) : Colors.White; d.DrawGeometry(new SolidColorBrush(ink) { Opacity = .2 }, null, g); d.DrawLine(new Pen(new SolidColorBrush(ink), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, a, b); }
            for (int h = 0; h < 24; h += 6) { var x = end.AddHours(-h); var f = new FormattedText(h == 0 ? "now" : x.ToString("t"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 9.5, UI.Grey, 1.25); d.DrawText(f, new Point(Math.Max(0, Width * (1 - h / 24.0) - f.Width), Height - 11)); }
        }
    }
}
