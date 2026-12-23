using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// The topics for a big day, spread over the days until then as ordinary tasks. Each shows up on its day; what isn't ticked off by the evening is spread again over the days that are left.
static class Planner
{
    internal const string Repeat = "Repeat everything";
    static string Key(BigDays.Day d) { return BigDays.Write(d).Replace('\t', ' '); }
    static DateTime On(string key) { DateTime d; return key.Length > 11 && DateTime.TryParseExact(key.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MaxValue; }
    // which day from today each topic comes on. left: whole days until then; the last of them stays free for repeating, unless it is the only one
    internal static int[] Spread(int topics, int left) { int days = Math.Max(1, left - 1); return Enumerable.Range(0, topics).Select(i => (int)((long)i * days / topics)).ToArray(); }

    // what belongs in today's list: every ordinary task, and the topics whose day has come
    internal static bool Due(Today.TaskItem t, DateTime today) { return t.For == null || today <= On(t.For) && t.At.HasValue && (t.Done ? t.At.Value.Date == today : t.At.Value.Date <= today); }
    public static IEnumerable<Today.TaskItem> Now { get { var today = DateTime.Today; return Today.Tasks.Where(t => Due(t, today)); } }
    public static List<Today.TaskItem> Of(BigDays.Day d) { string k = Key(d); return Today.Tasks.Where(t => t.For == k).ToList(); }
    public static string Name(Today.TaskItem t) { return t.For.Length > 11 ? t.For.Substring(11) : ""; }

    internal static List<string> Topics(string text) { return text.Split('\n').Select(l => Regex.Replace(l, @"^\s*(?:[-*\u2022]|\d{1,3}[.)])\s+", "").Replace('\t', ' ').Trim()).Where(l => l.Length > 0).Select(l => l.Length > 100 ? l.Substring(0, 100).Trim() : l).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(300).ToList(); }
    // the topics as they were typed now: ticked ones stay as they are, the open ones are laid out anew
    internal static void Plan(List<Today.TaskItem> all, string key, List<string> topics, DateTime today)
    {
        int left = (On(key) - today).Days; if (left < 1) return; all.RemoveAll(t => t.For == key && !t.Done); var done = all.Where(t => t.For == key).Select(t => t.Text).ToList(); var l = topics.Where(t => t != Repeat && !done.Contains(t, StringComparer.CurrentCultureIgnoreCase)).ToList(); var at = Spread(l.Count, left);
        for (int i = 0; i < l.Count; i++) all.Add(new Today.TaskItem { Text = l[i], For = key, At = today.AddDays(at[i]) }); if (l.Count > 0 && left > 1) all.Add(new Today.TaskItem { Text = Repeat, For = key, At = today.AddDays(left - 1) });
    }
    // on the day itself all that is open is for today, or ticking it would make it vanish from the list
    // missed ones take their place among the days that are left, in their old order. Nothing is added, only the days change
    internal static bool Move(List<Today.TaskItem> all, DateTime today)
    {
        bool any = false;
        foreach (var g in all.Where(t => t.For != null && !t.Done && t.At.HasValue).GroupBy(t => t.For).ToList())
        {
            int left = (On(g.Key) - today).Days; if (left < 0 || g.All(t => t.At.Value.Date >= today)) continue; any = true;
            var l = g.Where(t => t.Text != Repeat || left == 0).OrderBy(t => t.At).ToList(); var at = Spread(l.Count, left); for (int i = 0; i < l.Count; i++) l[i].At = today.AddDays(at[i]);
        }
        return any;
    }
    public static void Keep(BigDays.Day d, string text) { Plan(Today.Tasks, Key(d), Topics(text), DateTime.Today); Today.Save(); Settings.Set("plan.last", ScreenTime.Key(DateTime.Today)); }   // no card about what was just planned
    public static void Drop(BigDays.Day d) { string k = Key(d); if (Today.Tasks.RemoveAll(t => t.For == k && !t.Done) > 0) Today.Save(); }

    // every 20 seconds: a new day moves what was missed, and says once what is on, from seven in the morning
    internal static void Look(DateTime at)
    {
        if (Today.Tasks.All(t => t.For == null)) return; if (Move(Today.Tasks, at.Date)) Today.Save(); string today = ScreenTime.Key(at);
        if (at.Hour < 7 || !Settings.Enabled || Settings.Get("plan.last", "") == today || Native.IdleSeconds() > 60 || Native.ForegroundIsFullscreen()) return;
        Settings.Set("plan.last", today); var l = Today.Tasks.Where(t => t.For != null && !t.Done && Due(t, at.Date)).ToList(); if (l.Count > 0) Card(l);
    }
    static void Card(List<Today.TaskItem> l) { Notify.Own("germu.plan", "Today for " + string.Join(", ", l.Select(Name).Distinct()), string.Join(", ", l.Take(3).Select(t => t.Text)) + (l.Count > 3 ? " and " + (l.Count - 3) + " more" : ""), Tuple.Create<string, Action>("Open", () => App.Open(new DaysPanel("")))); }

    internal const string Sample = "Cells\nGenetics\nEvolution\nEcology\nPlants\nThe human body\nBacteria and viruses";
    static BigDays.Day Exam { get { return new BigDays.Day { Name = "Biology exam", On = DateTime.Today.AddDays(6) }; } }
    internal static void Try(string what)   // plan: the panel with a made-up exam. plan card: its morning card. Nothing is kept
    {
        if (what == "card") { var l = new List<Today.TaskItem>(); Plan(l, Key(Exam), Topics(Sample), DateTime.Today); Card(l.Take(2).ToList()); } else App.Open(new PlanPanel(Exam, Sample, false));
    }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        Func<string, string> to = n => System.IO.Path.Combine(dir, n + ".png"); snap(new PlanPanel(Exam, Sample, false), 440, to("plan")); snap(PlanTrack.Film(), 4 * 412, to("film-plan"));
        var days = BigDays.All.ToList(); var tasks = Today.Tasks.ToList(); BigDays.All.Clear(); BigDays.All.Add(Exam); BigDays.All.Add(new BigDays.Day { Name = "Trip to Lisbon", On = DateTime.Today.AddDays(143) }); Plan(Today.Tasks, Key(Exam), Topics(Sample), DateTime.Today); if (Now.Any(t => t.For != null)) Now.First(t => t.For != null).Done = true;   // nothing is saved
        snap(new DaysPanel(""), 400, to("plan-days")); snap(new TodayPanel(), 420, to("plan-today")); BigDays.All.Clear(); BigDays.All.AddRange(days); Today.Tasks.Clear(); Today.Tasks.AddRange(tasks);
    }

    internal static void Test(Action<string, bool> check)
    {
        Func<int, int, string> s = (n, left) => string.Join(" ", Spread(n, left)); check("exam planner: spreads topics, the last day stays free", s(3, 10) == "0 3 6" && s(7, 4) == "0 0 0 1 1 2 2" && s(5, 6) == "0 1 2 3 4" && s(4, 2) == "0 0 0 0" && s(0, 5) == "");
        check("exam planner: one day left takes everything", s(3, 1) == "0 0 0"); check("exam planner: one topic a line, bullets and doubles go", string.Join("|", Topics(" 1. Cells\r\n- Genes\n\ncells\n3D shapes")) == "Cells|Genes|3D shapes");
        var day = new DateTime(2027, 3, 10); const string key = "2027-03-14 Exam"; var all = new List<Today.TaskItem> { new Today.TaskItem { Text = "Milk" }, new Today.TaskItem { Text = "Old", For = "2027-03-01 Test", At = new DateTime(2027, 2, 27) } }; Func<string> now = () => string.Join(" ", all.Where(t => t.For == key).Select(t => t.Text + (t.Done ? "+" : "") + (t.At.Value - day).Days));
        Plan(all, key, new List<string> { "a", "b", "c" }, day); bool ok = now() == "a0 b1 c2 " + Repeat + "3" && !Move(all, day); all[2].Done = true; ok &= Move(all, day.AddDays(2)) && now() == "a+0 b2 c2 " + Repeat + "3" && !Move(all, day.AddDays(2)); ok &= Move(all, day.AddDays(3)) && now() == "a+0 b3 c3 " + Repeat + "3" && Move(all, day.AddDays(4)) && now() == "a+0 b4 c4 " + Repeat + "4" && !Move(all, day.AddDays(4)) && !Move(all, day.AddDays(5)) && all.Count == 6; check("exam planner: missed ones move on, once, in order", ok);
        check("exam planner: only today's topics are in the list", string.Join(" ", all.Where(t => Due(t, day.AddDays(1))).Select(t => t.Text)) == "Milk" && all.Count(t => Due(t, day.AddDays(4))) == 4 && all.Count(t => Due(t, day.AddDays(5))) == 1);
        Plan(all, key, new List<string> { "A", "b", "d" }, day); check("exam planner: planning again doubles nothing", now() == "a+0 b0 d1 " + Repeat + "3"); check("exam planner: a topic is read back as it was kept", Today.Read(Today.Line(all[3])).For == key && Today.Read("0\t\tMilk").For == null && Today.Read("0\t\tMilk\t").For == null && Today.Read("x") == null);
    }
}

class PlanPanel : DropPanel
{
    public PlanPanel(BigDays.Day day, string text, bool real) : base(440)
    {
        int left = (day.On - DateTime.Today).Days; bool changed = false; Body.Children.Add(Kit.Title(day.Name + " " + BigDays.In(left))); var says = UI.Text("", 12, UI.Grey, FontWeights.Normal); says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(2, 0, 0, 8); Body.Children.Add(says);
        var box = Kit.Input("The topics, one a line"); box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.MinHeight = 110; box.MaxHeight = 220; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; box.Text = text; Body.Children.Add(box);
        var track = new PlanTrack(392, left) { Margin = new Thickness(0, 12, 0, 2) }; Body.Children.Add(track); var foot = new DockPanel { Margin = new Thickness(2, 0, 2, 12) }; var end = UI.Text(day.Name, 11.5, UI.Accent, FontWeights.SemiBold); end.MaxWidth = 220; DockPanel.SetDock(end, System.Windows.Controls.Dock.Right); foot.Children.Add(end); foot.Children.Add(UI.Text("Today", 11.5, UI.Grey, FontWeights.Normal)); Body.Children.Add(foot);
        Action paint = () =>
        {
            int n = Planner.Topics(box.Text).Count(t => t != Planner.Repeat), days = Math.Max(1, left - 1), most = (n + days - 1) / days; track.Deal(n);
            says.Text = n == 0 ? "Write the topics, one a line. They are spread over the days until then." : n + (n == 1 ? " topic" : " topics") + (left == 1 ? ", all today" : (most > 1 ? ", up to " + most + " a day" : n == 1 ? "" : ", one at a time") + ". The last day is for repeating.");
        };
        box.TextChanged += (s, e) => { changed = true; paint(); }; paint(); if (!real) track.Settle();
        Action keep = () => { if (real && changed) Planner.Keep(day, box.Text); changed = false; }; Closed += (s, e) => keep();   // a click beside it must not lose what was typed
        Body.Children.Add(new WrapPanel { Children = { Kit.Pill("Plan it", () => { keep(); Close(); if (real) App.Open(new DaysPanel("")); }) } }); Loaded += (s, e) => { box.Focus(); box.CaretIndex = box.Text.Length; };
    }
}

// The days until then, side by side. Each topic is dealt out like a card: it flies to its day, leans into the way, and lands on the others. The outlined card is for repeating.
class PlanTrack : Canvas
{
    class Card { public Border On; public double X, VX, Y = -26, VY, ToX, ToY, Wait, O; public bool Gone; public readonly RotateTransform Lean = new RotateTransform(); public readonly TranslateTransform At = new TranslateTransform(); }
    const double Floor = 92; readonly List<Card> cards = new List<Card>(); readonly SpringRun run; readonly int left; readonly double slot, start, wide; double tall = 15;
    public PlanTrack(double width, int left)
    {
        this.left = Math.Max(1, left); Width = width; Height = Floor + 10; ClipToBounds = false; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); slot = Math.Min(56, width / (this.left + 1)); start = (width - slot * (this.left + 1)) / 2; wide = Math.Max(2, slot - Math.Min(6, slot * .25));
        var g = new GeometryGroup(); for (int i = 0; i < this.left; i++) g.Children.Add(new RectangleGeometry(new Rect(start + i * slot + (slot - wide) / 2, Floor + 3, wide, 3), 1.5, 1.5)); Children.Add(new Path { Data = Mat.F(g), Fill = UI.Tile });
        Children.Add(new Path { Data = Mat.F(new RectangleGeometry(new Rect(start + this.left * slot + (slot - wide) / 2, Floor + 3, wide, 3), 1.5, 1.5)), Fill = UI.Accent }); var flag = UI.Glyph("\uE787", Math.Max(12, Math.Min(18, slot * .5)), UI.Accent); flag.Width = 24; flag.TextAlignment = TextAlignment.Center; SetLeft(flag, Math.Min(width - 20, start + (this.left + .5) * slot - 12)); SetTop(flag, Floor - 22); Children.Add(flag);
    }
    public void Deal(int n)
    {
        var at = Planner.Spread(n, left).ToList(); if (n > 0 && left > 1) at.Add(left - 1); int high = at.Count == 0 ? 1 : at.GroupBy(d => d).Max(x => x.Count()); tall = Math.Min(15, Math.Max(2, 84.0 / high - 2)); double gap = high > 25 ? 0 : 2; var stack = new Dictionary<int, int>(); var live = cards.Where(c => !c.Gone).ToList(); int fresh = 0;
        for (int i = 0; i < at.Count; i++)
        {
            bool last = left > 1 && i == at.Count - 1; Card c; if (i < live.Count) c = live[i]; else { c = new Card { X = Width / 2, Wait = .036 * Math.Min(12, fresh++), On = new Border { Width = wide, IsHitTestVisible = false, RenderTransformOrigin = new Point(.5, .5), Opacity = 0 } }; c.On.RenderTransform = new TransformGroup { Children = { c.Lean, c.At } }; cards.Add(c); Children.Add(c.On); }
            c.On.Height = tall; c.On.CornerRadius = new CornerRadius(Math.Min(4, Math.Min(tall, wide) / 3)); c.On.Background = last ? UI.Tile : Face; c.On.BorderBrush = last ? UI.Accent : Edge; c.On.BorderThickness = new Thickness(wide < 6 || tall < 5 ? 0 : 1); int below; stack.TryGetValue(at[i], out below); stack[at[i]] = below + 1; c.ToX = start + at[i] * slot + slot / 2; c.ToY = Floor - below * (tall + gap) - tall;
        }
        foreach (var c in live.Skip(at.Count)) c.Gone = true; run.Go();
    }
    static Brush Face { get { var c = UI.Accent.Color; return Mat.Down(Mat.Mix(c, Colors.White, .18), Mat.Mix(c, Colors.Black, .2)); } }
    static readonly Brush Edge = Mat.Down(Color.FromArgb(0x90, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255));
    internal void Settle() { run.Stop(); for (int i = 0; i < 600 && Step(.02); i++) { } }
    internal bool Step(double time)
    {
        bool more = false;
        foreach (var c in cards.ToList())
        {
            double t = time; if (c.Wait > 0) { c.Wait -= t; more = true; continue; } if (c.Gone) { c.O -= t / .16; c.At.Y -= t * 90; c.On.Opacity = Math.Max(0, c.O); if (c.O <= 0) { cards.Remove(c); Children.Remove(c.On); } more = true; continue; }
            for (; t > 0; t -= .004) { double dt = Math.Min(.004, t); Notch.Step(ref c.X, ref c.VX, c.ToX, dt, 190, Motions.Brake(190, 23)); Notch.Step(ref c.Y, ref c.VY, c.ToY, dt, 240, Motions.Brake(240, 19)); c.O = Math.Min(1, c.O + dt / .1); }
            bool still = Math.Abs(c.ToX - c.X) < .1 && Math.Abs(c.ToY - c.Y) < .1 && Math.Abs(c.VX) + Math.Abs(c.VY) < 2 && c.O >= 1; if (still) { c.X = c.ToX; c.Y = c.ToY; c.VX = c.VY = 0; } else more = true;
            c.Lean.Angle = Math.Max(-24, Math.Min(24, c.VX * .035)); c.At.X = c.X - wide / 2; c.At.Y = c.Y; c.On.Opacity = c.O;
        }
        return more;
    }
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (double at in new[] { .06, .14, .22, .32, .45, .7, .8, 1.6 }) { var p = new PlanTrack(360, 7) { Margin = new Thickness(18, 34, 18, 8) }; p.Deal(9); p.run.Stop(); bool less = false; for (double t = 0; t < at; t += .004) { if (t >= .72 && !less) { less = true; p.Deal(6); p.run.Stop(); } p.Step(.004); } g.Children.Add(new Border { Background = UI.B(0xFF2B2B2F), CornerRadius = new CornerRadius(18), Margin = new Thickness(6), Child = p }); }
        return new Window { Content = g };
    }
}
