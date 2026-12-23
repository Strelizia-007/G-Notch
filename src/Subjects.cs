using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

// What a focus round is for: picked by hand, else the class that runs now, else nothing. The minutes go into the diary (Care.cs).
static class Subjects
{
    static bool byHand; static string[] pretend; public static string Now { get; private set; }
    static Subjects() { Now = ""; }
    public static void Round() { if (!byHand) Now = Class(Timetable.Events(DateTime.Now), DateTime.Now); }   // a round begins
    public static void Pick(string s) { byHand = true; Now = s; if (s.Length > 0 && pretend == null) Settings.Set("focus.subject", s); }
    public static void Clear() { byHand = false; Now = ""; }

    internal static string Class(IEnumerable<Meetings.Event> l, DateTime now) { var c = l.FirstOrDefault(x => x.Start <= now && x.End > now); return c == null ? "" : Clean(c.Title); }
    internal static string Clean(string s) { return s.Replace('\t', ' ').Trim(); }
    static readonly Regex exam = new Regex(@"(^|\s+)(final\s+|mid-?term\s+)?(exam|test|quiz|finals?|mid-?term)$", RegexOptions.IgnoreCase);   // "Physics exam" is for Physics
    internal static List<string> Known(string now, string last, IEnumerable<string> classes, IEnumerable<string> days) { return new[] { now, last }.Concat(classes).Concat(days.Select(d => exam.Replace(d.Trim(), ""))).Select(Clean).Where(s => s.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(8).ToList(); }
    static List<string> Mine()
    {
        if (pretend != null) return pretend.ToList(); IEnumerable<string> days = new string[0]; try { days = BigDays.All.Where(d => d.On >= DateTime.Today).OrderBy(d => d.On).Select(d => d.Name); } catch (IOException e) { App.Log("subjects: " + e.Message); }
        return Known(Now, Settings.Get("focus.subject", ""), Timetable.Today.Concat(Timetable.All.Where(l => l.Wrong == null)).Select(l => l.Name), days);
    }

    public static UIElement Row(FocusRing ring)
    {
        if (!FocusTimer.Active) Round(); ring.Name_(Now); var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; var all = Mine(); if (all.Count == 0) return row;
        Action paint = () => { foreach (var b in row.Children.OfType<Border>()) { bool on = (string)b.Tag == Now; b.Background = on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; } };
        foreach (var x in all) { string s = x; Tap b = null; b = (Tap)Kit.Pill(s, () => { bool off = s == Now; Pick(off ? "" : s); paint(); ring.Drop(b, off ? "" : s); }); b.Tag = s; b.Hands.On = () => s == Now; b.ToolTip = "What this focus round is for. Click again for none."; ((TextBlock)b.Child).MaxWidth = 130; row.Children.Add(b); }
        paint(); return row;
    }

    // ---- the week's bars and the evening ----
    public static string Main(Diary.Day d) { return d.Subjects.Count == 0 ? "" : d.Subjects.OrderByDescending(x => x.Value).First().Key; }
    public static string Says(Diary.Day d) { string m = Main(d); return m.Length == 0 ? "" : Week.Says(d.Subjects[m]) + " of " + m; }
    internal static Diary.Day Sum(IEnumerable<Diary.Day> l) { var r = new Diary.Day(); foreach (var d in l) { r.Minutes += d.Minutes; foreach (var s in d.Subjects) Add(r, s.Key, s.Value); } return r; }
    internal static void Add(Diary.Day d, string s, int min) { int n; d.Subjects.TryGetValue(s, out n); d.Subjects[s] = n + min; }
    internal static List<string> Top(Diary.Day week) { return week.Subjects.OrderByDescending(x => x.Value).Select(x => x.Key).Take(4).ToList(); }
    // minutes for each of the top ones, then all others, then rounds without a subject
    internal static int[] Parts(Diary.Day d, List<string> top) { var p = top.Select(s => { int n; return d.Subjects.TryGetValue(s, out n) ? n : 0; }).ToList(); int named = d.Subjects.Values.Sum(); p.Add(named - p.Sum()); p.Add(Math.Max(0, d.Minutes - named)); return p.ToArray(); }
    static Color Shade(int i, int top) { var a = UI.Accent.Color; return i == top ? Color.FromArgb(0x38, 255, 255, 255) : i > top ? Color.FromArgb(0x1E, 255, 255, 255) : i == 0 ? a : Theme.Shade(a, (a.R * 3 + a.G * 6 + a.B > 1800 ? new[] { 0, -.3, -.5, -.66 } : new[] { 0, -.4, .55, -.62 })[i], 255); }   // a light accent has no room for lighter ones
    // one brush for the whole bar, from the floor up; under is the part that lies below the floor
    internal static Brush Bar(int[] parts, double high, double under)
    {
        var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, high + under), EndPoint = new Point(0, 0) }; double at = 0, all = Math.Max(1, parts.Sum()), len = high + under;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == 0) continue; double to = at + parts[i] / all, a = at == 0 ? 0 : (under + at * high + .8) / len, z = (under + to * high - (to > .999 ? 0 : .8)) / len; var c = Shade(i, parts.Length - 2);
            if (at > 0) b.GradientStops.Add(new GradientStop(Colors.Transparent, a)); b.GradientStops.Add(new GradientStop(c, a)); b.GradientStops.Add(new GradientStop(c, z)); if (to < .999) b.GradientStops.Add(new GradientStop(Colors.Transparent, z)); at = to;
        }
        b.Freeze(); return b;
    }
    internal static FrameworkElement Legend(Diary.Day week)
    {
        var top = Top(week); var p = Parts(week, top); var row = new WrapPanel { Margin = new Thickness(2, 0, 0, 8) };
        for (int i = 0; i < p.Length; i++) if (p[i] > 0) { var t = UI.Text((i < top.Count ? top[i] : i == top.Count ? "Other" : "No subject") + "  " + Week.Says(p[i]), 11.5, UI.Grey, FontWeights.Normal); t.MaxWidth = 180; t.Margin = new Thickness(6, 0, 14, 0); row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4), Children = { new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(3), Background = UI.B(Argb(Shade(i, top.Count))) }, t } }); }
        return row;
    }
    static uint Argb(Color c) { return (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B); }

    internal static void Try()   // the panel with made-up subjects, one dropped in after a second; nothing is kept
    {
        string was = Now; bool hand = byHand; pretend = new[] { "Physics", "Maths", "History" }; var p = new FocusPanel(); p.Closed += (s, e) => { pretend = null; Now = was; byHand = hand; }; App.Open(p);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += (s, e) => { t.Stop(); if (p.IsLoaded) p.Chips.Children.OfType<Tap>().First().Hands.Press(); }; t.Start();
    }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        pretend = new[] { "Physics", "Maths", "History" }; Pick("Physics"); snap(new FocusPanel(), 360, Path.Combine(dir, "subjects.png"));
        var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (double t in new[] { .02, .12, .22, .32, .4, .46, .56, 1.5 }) { var g = new Grid { Width = 190, Height = 230 }; var r = new FocusRing { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 14) }; r.Big.Text = "25:00"; r.At(.8); r.Frame(t, new Point(-50, -122), "Physics"); g.Children.Add(r); row.Children.Add(g); }
        snap(new Window { Content = new Border { Background = UI.Panel, Child = row } }, 8 * 190, Path.Combine(dir, "film-subject.png")); pretend = null; Clear();
        Diary.Demo = Week.Sample(DateTime.Today.AddDays((7 - (int)DateTime.Today.DayOfWeek) % 7)); snap(new WeekPanel(), 400, Path.Combine(dir, "subjects-week.png")); Diary.Demo = null;
    }

    internal static void Test(Action<string, bool> check)
    {
        var l = Diary.Read(new[] { "2026-12-01\t50\t2\t3\t1", "2026-12-02\t75\t3\t0\t0\tPhysics\t50\tMaths = 2\t25", "2026-12-03\t25\t1\t0\t0\tPhysics\tx\tArt" }); var two = l["2026-12-02"];
        check("subjects: old days are read, broken subjects cost no minutes", l.Count == 3 && l["2026-12-01"].Subjects.Count == 0 && two.Subjects["Maths = 2"] == 25 && l["2026-12-03"].Minutes == 25 && l["2026-12-03"].Subjects.Count == 0);
        var lines = Diary.Write(l).ToList(); check("subjects: a day without one is written as before, and the older version finds its numbers first", lines[0] == "2026-12-01\t50\t2\t3\t1" && lines[1] == "2026-12-02\t75\t3\t0\t0\tPhysics\t50\tMaths = 2\t25" && Diary.Write(Diary.Read(lines)).SequenceEqual(lines));
        var w = Sum(l.Values); var top = Top(w); check("subjects: sums, the main one, and what has none", w.Minutes == 150 && top.SequenceEqual(new[] { "Physics", "Maths = 2" }) && Main(two) == "Physics" && Parts(w, top).SequenceEqual(new[] { 50, 25, 0, 75 }) && Parts(w, new List<string> { "Physics" }).SequenceEqual(new[] { 50, 25, 75 }) && Says(new Diary.Day()) == "");
        check("subjects: known ones, each once", Known("", "Art", new[] { "Physics", "Maths", "physics" }, new[] { "Physics exam", "Exam", "Biology final test" }).SequenceEqual(new[] { "Art", "Physics", "Maths", "Biology" }));
        var at = new DateTime(2026, 12, 21, 9, 0, 0); var ev = new[] { new Meetings.Event { Title = "Physics", Start = at, End = at.AddHours(1) } }; check("subjects: the class that runs now", Class(ev, at) == "Physics" && Class(ev, at.AddHours(1)) == "" && Class(ev, at.AddMinutes(-1)) == "");
    }
}

// The time in a ring; a subject's chip hops up, falls in, and the ring gives under it.
class FocusRing : Grid
{
    const double R = 66, Fall = .38; public readonly TextBlock Big = UI.Text("", 34, UI.White, FontWeights.Light); readonly TextBlock name = UI.Text("", 12.5, UI.Accent, FontWeights.SemiBold), said = UI.Text("", 12, UI.OnAccent, FontWeights.SemiBold);
    readonly System.Windows.Shapes.Path line = new System.Windows.Shapes.Path { Stroke = UI.Accent, StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; readonly Ellipse wave = new Ellipse { Width = 2 * R, Height = 2 * R, Stroke = UI.Accent, StrokeThickness = 2, Opacity = 0, RenderTransformOrigin = new Point(.5, .5) }; readonly Border chip;
    readonly ScaleTransform give = new ScaleTransform(), out_ = new ScaleTransform(), grow = new ScaleTransform(), small = new ScaleTransform(); readonly TranslateTransform down = new TranslateTransform(), at = new TranslateTransform(); readonly SpringRun run; double t; Point from; string next = "";

    public FocusRing()
    {
        Width = Height = 2 * R + 12; HorizontalAlignment = HorizontalAlignment.Center; Big.HorizontalAlignment = name.HorizontalAlignment = HorizontalAlignment.Center; Big.Margin = new Thickness(0, 0, 0, 12); name.Margin = new Thickness(0, 44, 0, 0); name.MaxWidth = 96; name.RenderTransform = grow; name.RenderTransformOrigin = wave.RenderTransformOrigin;
        wave.RenderTransform = out_; said.Margin = new Thickness(12, 6, 12, 6); said.MaxWidth = 130; chip = new Border { Child = said, Background = UI.Accent, CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, IsHitTestVisible = false, RenderTransformOrigin = wave.RenderTransformOrigin, RenderTransform = new TransformGroup { Children = { small, at } } };
        Children.Add(new Grid { RenderTransformOrigin = wave.RenderTransformOrigin, RenderTransform = new TransformGroup { Children = { give, down } }, Children = { new Ellipse { Width = 2 * R, Height = 2 * R, Stroke = UI.Tile, StrokeThickness = 5 }, line, wave, Big, name } }); Children.Add(chip);
        run = new SpringRun(dt => { t += dt; Pose(); return t < 1.4; }); Unloaded += (s, e) => run.Stop();
    }
    public void Name_(string s) { name.Text = next = s; }
    public void At(double part)   // 0 to 1 still to go
    {
        if (part <= .001) { line.Data = null; return; } double a = Math.Min(.9999, part) * 2 * Math.PI, c = R + 6, r = R - 2.5; var g = new StreamGeometry(); using (var d = g.Open()) { d.BeginFigure(new Point(c, c - r), false, false); d.ArcTo(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, part > .5, SweepDirection.Clockwise, true, false); } g.Freeze(); line.Data = g;
    }
    public void Drop(FrameworkElement of, string s)
    {
        if (!Motions.Full) { run.Stop(); Name_(s); Motions.FadeIn(name); return; }
        name.Text = next; next = s; t = 0; from = of.TranslatePoint(new Point(of.ActualWidth / 2 - Width / 2, of.ActualHeight / 2 - Height / 2), this); run.Go();
    }
    internal void Frame(double at, Point start, string s) { next = s; t = at; from = start; said.Text = s; Pose(); }   // for pictures
    void Pose()
    {
        double p = Math.Min(1, t / Fall), u = Math.Max(0, t - Fall); bool any = next.Length > 0; const double floor = 22;
        if (p < 1) { grow.ScaleX = grow.ScaleY = 1; name.Opacity = 1 - p; said.Text = next; chip.Opacity = any ? 1 : 0; at.X = from.X * (1 - p); at.Y = from.Y + (floor - from.Y) * p * p - 26 * Math.Sin(Math.PI * Math.Min(1, p * 1.5)); small.ScaleX = 1 - .18 * p; small.ScaleY = 1 + .1 * Math.Sin(Math.PI * p) - .18 * p; return; }
        name.Text = next; chip.Opacity = Math.Max(0, 1 - u / .09); at.X = 0; at.Y = floor; small.ScaleX = .82 + 2 * u; small.ScaleY = Math.Max(.2, .82 - 5 * u); double k = GermuShow.Sp(u, 15, .5), hit = any ? Math.Exp(-6.5 * u) * Math.Sin(21 * u) : 0;
        grow.ScaleX = grow.ScaleY = .5 + .5 * k; name.Opacity = Math.Min(1, u / .12); give.ScaleX = 1 + .09 * hit; give.ScaleY = 1 - .09 * hit; down.Y = 9 * hit; out_.ScaleX = out_.ScaleY = 1 + .22 * Math.Min(1, u / .5); wave.Opacity = any && u < .5 ? .7 * (1 - u / .5) : 0;
    }
}
