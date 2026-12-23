using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Every finished focus round grows a tree. Nothing is kept for it: the garden is read from the diary, so the same rounds always give the same garden.
static class Garden
{
    public class Tree { public double X, Y, Size; public int Kind; public DateTime Day; public string Subject; }   // X, Y: 0 to 1 on the island; Y also says who stands in front
    public static readonly string[] Spans = { "Week", "Month", "Year" }; public const int Most = 160;
    internal static List<Tree> Grow(Dictionary<string, Diary.Day> diary, DateTime today, int span)
    {
        var from = span == 0 ? today.AddDays(-6) : span == 1 ? today.AddDays(-29) : today.AddDays(-364); var l = new List<Tree>(); int n = 0; var kinds = diary.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => Subjects.Main(x.Value)).Where(s => s.Length > 0).Distinct().ToList();   // each subject gets the next kind, in the order they first came
        for (var d = from; d <= today; d = d.AddDays(1)) { Diary.Day x; if (!diary.TryGetValue(ScreenTime.Key(d), out x)) continue; string sub = Subjects.Main(x); for (int i = 0; i < x.Rounds && l.Count < 4000; i++) { var r = new Random(d.DayOfYear * 397 + d.Year * 7 + i * 7919); l.Add(new Tree { Day = d, Subject = sub, Kind = sub.Length > 0 ? kinds.IndexOf(sub) % 5 : r.Next(5), Size = .82 + r.NextDouble() * .4 }); } }
        l = l.Skip(Math.Max(0, l.Count - Most)).ToList(); foreach (var t in l) { double a = n * 2.39996, far = Math.Sqrt((n + .6) / Math.Max(9, l.Count + .6)) * .93; t.X = .5 + Math.Cos(a) * far * .5; t.Y = .5 + Math.Sin(a) * far * .5; n++; } return l;   // sunflower seeds: evenly spread, however many there are
    }
    public static string State { get { Diary.Day x; int n = Diary.All.TryGetValue(ScreenTime.Key(DateTime.Today), out x) ? x.Rounds : 0; return n == 0 ? "Grow a tree today" : n + (n == 1 ? " tree today" : " trees today"); } }
}

// The island in glass air: trees that stand in the wind, clouds by day, stars and fireflies at night, the newest tree shooting up.
class GardenView : FrameworkElement
{
    readonly double w, h; List<Garden.Tree> trees = new List<Garden.Tree>(); double t; readonly SpringRun run; int over = -1; readonly double hour = DateTime.Now.TimeOfDay.TotalHours; double still;
    static Color C(int c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static readonly Color[][] leaf = { new[] { C(0x7FD36B), C(0x2F8A45) }, new[] { C(0x4FB07A), C(0x1D6048) }, new[] { C(0xFFC4DA), C(0xE0719F) }, new[] { C(0xFFC861), C(0xDB7A2E) }, new[] { C(0x9BE0C4), C(0x3C9C8C) } }; static readonly Brush[] fill = leaf.Select(x => (Brush)Mat.F(new RadialGradientBrush(x[0], x[1]) { GradientOrigin = new Point(.35, .25) })).ToArray(), pine = leaf.Select(x => Mat.Down(x[0], x[1])).ToArray(); static readonly Brush bark = Mat.Down(C(0x9A6A44), C(0x5C3A24), 0), shade = Mat.S(Color.FromArgb(0x38, 0, 0, 0)), light = Mat.S(Color.FromArgb(0x4A, 255, 255, 255));
    public GardenView(double w, double h, bool live) { this.w = w; this.h = h; Width = w; Height = h; run = new SpringRun(dt => { t += dt; still += dt; if (still > 1 / 31.0 || t < 2.4) { still = 0; InvalidateVisual(); } return t < 2.6 || Motions.Full && IsVisible && (live || IsMouseOver); }); MouseEnter += (s, e) => { if (Motions.Full) run.Go(); }; Loaded += (s, e) => { if (Motions.Any) run.Go(); else { t = 9; InvalidateVisual(); } }; Unloaded += (s, e) => run.Stop(); MouseMove += (s, e) => { var p = e.GetPosition(this); int n = -1; double best = 24; for (int i = 0; i < trees.Count; i++) { var q = At(trees[i]); double d = Math.Abs(q.X - p.X) + Math.Abs(q.Y - 16 - p.Y) * .7; if (d < best) { best = d; n = i; } } if (n == over) return; over = n; ToolTip = n < 0 ? null : trees[n].Day.ToString("ddd, d MMMM") + (trees[n].Subject.Length > 0 ? "\n" + trees[n].Subject : ""); InvalidateVisual(); }; }
    public void Show(List<Garden.Tree> l) { trees = l.OrderBy(x => x.Y).ToList(); over = -1; t = Motions.Full ? 0 : 9; if (IsLoaded && Motions.Any) run.Go(); InvalidateVisual(); }
    double K { get { return Math.Max(.42, Math.Min(1, 5.2 / Math.Sqrt(Math.Max(1, trees.Count)))); } }
    Point At(Garden.Tree x) { return new Point(w * (.09 + .82 * x.X), h * (.43 + .36 * x.Y)); }
    protected override void OnRender(DrawingContext d)
    {
        bool night = hour < 6 || hour > 19; d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 20, 20)); d.DrawRectangle(new LinearGradientBrush(Dial.Sky(hour, true), Dial.Sky(hour, false), 90), null, new Rect(0, 0, w, h)); var r = new Random(5); if (night) for (int i = 0; i < 60; i++) d.DrawEllipse(light, null, new Point(r.NextDouble() * w, r.NextDouble() * h * .5), .5 + r.NextDouble() * .8, .5 + r.NextDouble() * .8); var sun = night ? C(0xDDE4FF) : C(0xFFE8A8); d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x80, sun.R, sun.G, sun.B), Color.FromArgb(0, sun.R, sun.G, sun.B)), null, new Point(w * .82, h * .17), 74, 74); d.DrawEllipse(Mat.S(sun), null, new Point(w * .82, h * .17), 15, 15);
        for (int i = 0; i < 3; i++) { double x = ((i * w * .42 + t * (5 + i * 2)) % (w + 140)) - 70, y = h * (.12 + i * .08); d.PushOpacity(night ? .12 : .5); foreach (var o in new[] { -18, 0, 19 }) d.DrawEllipse(Brushes.White, null, new Point(x + o, y - (o == 0 ? 6 : 0)), 19, 11); d.Pop(); }
        double rise = t >= 1 ? 0 : Math.Pow(1 - t, 3) * 60, hover = Motions.Full ? Math.Sin(t * .8) * 2.2 : 0; d.PushTransform(new TranslateTransform(0, rise + hover)); var c = new Point(w / 2, h * .62); double a = w * .455, b = h * .245; d.DrawGeometry(Mat.Down(C(0x8A5E3E), C(0x3E2618)), null, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} Q{2} {3} {4} {5} Q{6} {7} {8} {9} Q{10} {11} {12} {13} Q{14} {15} {16} {17} Z", c.X - a, c.Y, c.X - a * .8, c.Y + b * 1.2, c.X - a * .36, c.Y + b * 1.15, c.X - a * .2, c.Y + b * 1.75, c.X + a * .06, c.Y + b * 1.3, c.X + a * .3, c.Y + b * 1.6, c.X + a * .52, c.Y + b * 1.02, c.X + a * .86, c.Y + b * 1.05, c.X + a, c.Y))); d.DrawEllipse(night ? Mat.Down(C(0x3E6E58), C(0x24463C)) : Mat.Down(C(0x93D472), C(0x4E9A4C)), new Pen(light, 1), c, a, b); d.DrawEllipse(Mat.S(Color.FromArgb(0x1E, 255, 255, 255)), null, new Point(c.X - a * .2, c.Y - b * .35), a * .6, b * .42);
        for (int i = 0; i < 46; i++) { double q = r.NextDouble() * 6.283, f = Math.Sqrt(r.NextDouble()) * .94, x = c.X + Math.Cos(q) * f * a, y = c.Y + Math.Sin(q) * f * b; if (i % 5 == 0) { d.DrawEllipse(Mat.S(i % 2 == 0 ? C(0xFFF3B0) : C(0xFFB8D2)), null, new Point(x, y), 1.7, 1.3); } else d.DrawLine(new Pen(Mat.S(Color.FromArgb(0x50, 0x1E, 0x5A, 0x2C)), 1), new Point(x, y), new Point(x + 1.4, y - 3.4)); }
        double k = K; for (int i = 0; i < trees.Count; i++) { var x = trees[i]; double born = trees.Count > 1 ? .35 + (x.X + x.Y) * .45 : .4, p = Math.Max(0, Math.Min(1, (t - born) / .7)); if (p <= 0) continue; p = p >= 1 ? 1 : 1 + Math.Pow(2, -9 * p) * Math.Sin((p * 9 - .75) * 2.1); Tree_(d, At(x), x, k * x.Size * p, i == over); } if (night) for (int i = 0; i < 9; i++) { double q = t * (.3 + i * .04) + i * 2.1, on = Math.Pow(Math.Max(0, Math.Sin(t * 1.4 + i)), 2); d.PushOpacity(on); d.DrawEllipse(Mat.S(Color.FromArgb(0x50, 0xE4, 0xFF, 0x80)), null, new Point(c.X + Math.Cos(q) * a * .8, c.Y - 26 + Math.Sin(q * 1.7) * 32), 5, 5); d.DrawEllipse(Mat.S(C(0xF6FFC0)), null, new Point(c.X + Math.Cos(q) * a * .8, c.Y - 26 + Math.Sin(q * 1.7) * 32), 1.5, 1.5); d.Pop(); } d.Pop(); d.Pop();
    }
    void Tree_(DrawingContext d, Point at, Garden.Tree x, double s, bool on)
    {
        d.PushTransform(new TranslateTransform(at.X, at.Y)); d.PushTransform(new ScaleTransform(s, s)); d.DrawEllipse(shade, null, new Point(5, 1), 17, 5); double sway = Motions.Full ? Math.Sin(t * 1.3 + x.X * 7 + x.Y * 4) * 1.7 : 0; d.PushTransform(new SkewTransform(sway, 0)); var f = fill[x.Kind]; var edge = on ? new Pen(Brushes.White, 1.6) : null;
        if (x.Kind == 1) { d.DrawRoundedRectangle(bark, null, new Rect(-2.5, -12, 5, 13), 1.5, 1.5); for (int i = 0; i < 3; i++) { double y = -8 - i * 13, r = 18 - i * 4.2; d.DrawGeometry(pine[1], edge, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} Q0 {2} {3} {1} Q{4} {5} 0 {6} Q{7} {5} {0} {1} Z", -r, y, y + 5, r, r * .35, y - 12, y - 22, -r * .35))); } }
        else if (x.Kind == 4) { d.DrawGeometry(null, new Pen(bark, 4.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse("M0 0 Q-3 -18 4 -36")); for (int i = 0; i < 6; i++) { d.PushTransform(new RotateTransform(-86 + i * 34, 4, -36)); d.DrawGeometry(pine[4], edge, Geometry.Parse("M4 -36 Q13 -47 27 -38 Q14 -40 4 -34 Z")); d.Pop(); } d.DrawEllipse(bark, null, new Point(2, -34), 2.6, 2.6); d.DrawEllipse(bark, null, new Point(7, -33.5), 2.4, 2.4); }
        else { d.DrawRoundedRectangle(bark, null, new Rect(-2.8, -22, 5.6, 23), 2, 2); foreach (var q in x.Kind == 3 ? new[] { new[] { 0.0, -34, 12, 17 } } : new[] { new[] { -9.0, -28, 11, 10 }, new[] { 9.0, -29, 11, 10 }, new[] { 0.0, -39, 13, 12 }, new[] { 0.0, -28, 11, 9 } }) d.DrawEllipse(f, edge, new Point(q[0], q[1]), q[2], q[3]); d.DrawEllipse(light, null, new Point(-4, -42), 4.6, 3); if (x.Kind == 0 && x.Size > 1.05) foreach (var q in new[] { new Point(-10, -27), new Point(6, -36), new Point(10, -25) }) d.DrawEllipse(Mat.S(C(0xF0564A)), null, q, 2, 2); }
        d.Pop(); d.Pop(); d.Pop();
    }
}

class GardenPanel : DropPanel
{
    readonly GardenView view = new GardenView(520, 330, true); readonly WrapPanel ways = new WrapPanel(); readonly TextBlock says = UI.Text("", 13, UI.White, FontWeights.SemiBold); int span;
    public GardenPanel() : base(568)
    {
        Title = "Your garden"; span = (int)Settings.Num("garden.span", 1, 0, 2); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(ways, Dock.Right); head.Children.Add(ways); head.Children.Add(Kit.Title(Title)); foreach (var x in Garden.Spans) { int n = ways.Children.Count; ways.Children.Add(Kit.Pill(x, () => { span = n; Settings.Set("garden.span", n); Fill(); })); } Body.Children.Add(head); Body.Children.Add(view); var foot = new DockPanel { Margin = new Thickness(4, 12, 0, 0) }; var go = Kit.Pill("Grow one now", () => { if (!FocusTimer.Active) FocusTimer.StartPomodoro(); App.Open(new FocusPanel()); }); go.Margin = new Thickness(0); DockPanel.SetDock(go, Dock.Right); foot.Children.Add(go); says.VerticalAlignment = VerticalAlignment.Center; says.TextWrapping = TextWrapping.Wrap; foot.Children.Add(says); Body.Children.Add(foot); Fill();
    }
    void Fill() { for (int i = 0; i < 3; i++) { var b = (Border)ways.Children[i]; b.Background = i == span ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = i == span ? UI.OnAccent : UI.White; } var l = Garden.Grow(Diary.All, DateTime.Today, span); view.Show(l); says.Text = l.Count == 0 ? "Finish a focus round and the first tree grows." : l.Count + (l.Count == 1 ? " tree" : l.Count == Garden.Most ? " trees, the newest" : " trees") + " from your focus rounds. Each subject has its own kind."; }
}
