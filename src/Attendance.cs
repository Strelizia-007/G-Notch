using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Which classes you were in, for the share many schools ask for. Counted from the timetable when you want, or by hand; kept in data\attendance.txt.
static class Attendance
{
    public class Mark { public DateTime At; public string Subject; public int There, All; }   // one class: 1/1 or 0/1; what you had before you began to count: 20/25
    static readonly string File_ = Path.Combine(Settings.DataDir, "attendance.txt"); static List<Mark> all; public static event Action Changed;
    public static List<Mark> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(m => m != null).ToList()); } }
    internal static string Write(Mark m) { return m.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\t" + m.There + "/" + m.All + "\t" + Regex.Replace(m.Subject, @"[\t\r\n]", " "); }
    internal static Mark Read(string l) { var p = l.Split(new[] { '\t' }, 3); DateTime d; if (p.Length != 3) return null; var n = Regex.Match(p[1], @"^(\d{1,4})/(\d{1,4})$"); if (!n.Success || !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null; var m = new Mark { At = d, Subject = p[2], There = int.Parse(n.Groups[1].Value), All = int.Parse(n.Groups[2].Value) }; return m.There <= m.All ? m : null; }
    static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase); }
    public static void Add(string subject, DateTime at, int there, int all_) { All.RemoveAll(m => Same(m.Subject, subject) && m.At == at); All.Add(new Mark { Subject = subject, At = at, There = there, All = all_ }); Save(); }
    public static void Undo(string subject) { int i = All.FindLastIndex(m => Same(m.Subject, subject)); if (i >= 0) { All.RemoveAt(i); Save(); } }
    public static void Forget(string subject) { All.RemoveAll(m => Same(m.Subject, subject)); Save(); }
    public static int Goal { get { return (int)Settings.Num("attend.goal", 75, 1, 99); } }
    public static List<Tuple<string, int, int>> Sums { get { return All.GroupBy(m => m.Subject, StringComparer.CurrentCultureIgnoreCase).Select(g => Tuple.Create(g.First().Subject, g.Sum(m => m.There), g.Sum(m => m.All))).Concat(Timetable.All.Where(l => l.Wrong == null).Select(l => l.Name).Distinct(StringComparer.CurrentCultureIgnoreCase).Where(n => !All.Any(m => Same(m.Subject, n))).Select(n => Tuple.Create(n, 0, 0))).OrderBy(s => s.Item3 == 0 ? 2 : (double)s.Item2 / s.Item3).ToList(); } }

    // how many you may still miss (0 or more), or how many you must go to now (below 0)
    internal static int Room(int there, int all_, int goal) { if (there * 100 >= goal * all_) return (there * 100 - goal * all_) / goal; int lack = goal * all_ - there * 100, each = 100 - goal; return -((lack + each - 1) / each); }
    internal static string Says(int there, int all_, int goal) { if (all_ == 0) return "Nothing counted yet"; int r = Room(there, all_, goal); return r > 0 ? "You can miss " + r + " more" : r == 0 ? "Don't miss the next one" : r == -1 ? "Go to the next one" : "Go to the next " + -r; }

    // ---- asked after each class, if you want ----
    public static bool Ask { get { return Settings.Bool("attend.ask", false); } }
    static DateTime last;
    public static void Start() { last = DateTime.Now; global::Notch.Second += () => { var now = DateTime.Now; if (now.Minute == last.Minute && now - last < TimeSpan.FromMinutes(1) && now >= last) return; var from = last; last = now; if (Ask && now > from) foreach (var c in Over(Timetable.Events(now.Date), from, now)) Question(c.Title, c.Start); }; }
    internal static List<Meetings.Event> Over(IEnumerable<Meetings.Event> l, DateTime from, DateTime now) { return l.Where(e => e.Class && e.End > from && e.End <= now && now - e.End < TimeSpan.FromHours(3)).ToList(); }
    static void Question(string s, DateTime at) { Notify.Own("germu.class", "Were you in " + s + "?", "", Tuple.Create<string, Action>("Yes", () => Tell(s, at, 1)), Tuple.Create<string, Action>("No", () => Tell(s, at, 0)), Tuple.Create<string, Action>("It was off", () => { })); }
    static void Tell(string s, DateTime at, int there) { Add(s, at, there, 1); var x = Sums.First(y => Same(y.Item1, s)); Osd.Show("\uE7BE", s + " " + Math.Round(100.0 * x.Item2 / x.Item3) + "% \u00B7 " + Says(x.Item2, x.Item3, Goal), -1); }
    public static string State { get { var l = Sums.Where(s => s.Item3 > 0).ToList(); if (l.Count == 0) return "Keep your " + Goal + "%"; int low = l.Count(s => s.Item2 * 100 < Goal * s.Item3); return low == 0 ? "All above " + Goal + "%" : low + " below " + Goal + "%"; } }
}

// The share as a thick glass ring with a notch where the goal is; it fills with a little swing.
class ShareRing : FrameworkElement
{
    readonly double d, to, goal; readonly bool none; double at, v; readonly SpringRun run; readonly Brush ink;
    public ShareRing(double d, int there, int all, int goal) { this.d = d; none = all == 0; to = none ? 0 : (double)there / all; this.goal = goal / 100.0; Width = Height = d; ink = none ? UI.Grey : to >= this.goal ? UI.B(0xFF45D07A) : to >= this.goal - .08 ? UI.B(0xFFFFC24B) : UI.B(0xFFFF6B62); at = Motions.Full ? 0 : to; run = new SpringRun(dt => { v += ((to - at) * 60 - v * Motions.Brake(60, 10)) * dt; at += v * dt; bool more = Math.Abs(to - at) + Math.Abs(v) > .002; if (!more) at = to; InvalidateVisual(); return more; }); Loaded += (s, e) => { if (at != to) run.Go(); }; Unloaded += (s, e) => run.Stop(); }
    protected override void OnRender(DrawingContext c)
    {
        double w = d * .11, r = d / 2 - w / 2; var m = new Point(d / 2, d / 2); c.DrawEllipse(null, new Pen(UI.B(0x24FFFFFF), w), m, r, r); double f = Math.Max(0, Math.Min(.9999, at)); Func<double, double, Point> on = (t, far) => new Point(m.X + Math.Sin(t * 2 * Math.PI) * far, m.Y - Math.Cos(t * 2 * Math.PI) * far);
        if (f > .004) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(on(0, r), false, false); x.ArcTo(on(f, r), new Size(r, r), 0, f > .5, SweepDirection.Clockwise, true, false); } g.Freeze(); c.DrawGeometry(null, new Pen(ink, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); } c.DrawLine(new Pen(Brushes.White, 2), on(goal, r - w * .75), on(goal, r + w * .5));
        var t_ = new FormattedText(none ? "\u2013" : Math.Round(to * 100) + "%", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), d * .23, UI.White, 1.25); c.DrawText(t_, new Point(m.X - t_.Width / 2, m.Y - t_.Height / 2));
    }
}

class AttendancePanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly TextBlock goal = UI.Text("", 12.5, UI.White, FontWeights.SemiBold);
    public AttendancePanel() : base(440)
    {
        Title = "Attendance"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var up = new StackPanel { Orientation = Orientation.Horizontal }; up.Children.Add(UI.IconButton("\uE738", 10, () => Set(-5), "Lower goal")); goal.VerticalAlignment = VerticalAlignment.Center; up.Children.Add(goal); up.Children.Add(UI.IconButton("\uE710", 10, () => Set(5), "Higher goal")); DockPanel.SetDock(up, Dock.Right); head.Children.Add(up); head.Children.Add(Kit.Title("Attendance")); Body.Children.Add(head);
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 430, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); var box = Kit.Input("What you have so far, like Physics 20/25"); box.Margin = new Thickness(0, 6, 0, 0); Body.Children.Add(box); box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; string n; int a, b; if (!Parse(box.Text, out n, out a, out b)) return; box.Text = ""; Attendance.Add(n, new DateTime(2000, 1, 1), a, b); };
        TextBlock w = null; var ask = Kit.Pill("Ask me after each class", () => { Settings.Set("attend.ask", !Attendance.Ask); w.Text = Attendance.Ask ? "You are asked after each class" : "Ask me after each class"; }); w = (TextBlock)ask.Child; if (Attendance.Ask) w.Text = "You are asked after each class"; ask.HorizontalAlignment = HorizontalAlignment.Left; ask.Margin = new Thickness(0, 10, 0, 0); ask.ToolTip = "For the classes in your timetable"; Body.Children.Add(ask); Attendance.Changed += Fill; Closed += (s, e) => Attendance.Changed -= Fill; Fill();
    }
    internal static bool Parse(string s, out string name, out int there, out int all) { name = ""; there = all = 0; var m = Regex.Match(s.Trim(), @"^(.+?)\s+(\d{1,4})\s*(?:/|of|out of)\s*(\d{1,4})$", RegexOptions.IgnoreCase); if (!m.Success) return false; name = m.Groups[1].Value; there = int.Parse(m.Groups[2].Value); all = int.Parse(m.Groups[3].Value); return all > 0 && there <= all; }
    void Set(int by) { Settings.Set("attend.goal", Math.Max(50, Math.Min(95, Attendance.Goal + by))); Fill(); }
    void Fill()
    {
        goal.Text = "Goal " + Attendance.Goal + "%"; list.Children.Clear(); var l = Attendance.Sums; if (l.Count == 0) { var none = UI.Text("Write your subjects below, or add your timetable in Tools and they come by themselves.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(4, 0, 4, 4); list.Children.Add(none); }
        foreach (var x in l)
        {
            var s = x; var d = new DockPanel { Margin = new Thickness(11) }; var ring = new ShareRing(62, s.Item2, s.Item3, Attendance.Goal); DockPanel.SetDock(ring, Dock.Left); d.Children.Add(ring); var b = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; b.Children.Add(UI.IconButton("\uE73E", 14, () => Attendance.Add(s.Item1, DateTime.Now, 1, 1), "I was there")); b.Children.Add(UI.IconButton("\uE711", 12, () => Attendance.Add(s.Item1, DateTime.Now, 0, 1), "I missed it")); if (s.Item3 > 0) b.Children.Add(UI.IconButton("\uE7A7", 13, () => Attendance.Undo(s.Item1), "Take the last one back")); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b);
            var n = UI.Text(s.Item1, 14.5, UI.White, FontWeights.SemiBold); n.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 6, 0), Children = { n, UI.Text(Attendance.Says(s.Item2, s.Item3, Attendance.Goal), 12.5, UI.White, FontWeights.Normal), UI.Text(s.Item3 == 0 ? "" : s.Item2 + " of " + s.Item3 + " classes", 11.5, UI.Grey, FontWeights.Normal) } });
            var card = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(20), Margin = new Thickness(0, 0, 6, 8), Child = d }; if (s.Item3 > 0) card.MouseRightButtonUp += (o, e) => { e.Handled = true; Hold = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true, Owner = this }.Header(s.Item1).Item("\uE74D", "Forget its " + s.Item3 + " classes", () => Attendance.Forget(s.Item1)); m.Closed += (a, z) => { Hold = false; Activate(); }; m.Show(); }; list.Children.Add(card);
        }
    }
}
