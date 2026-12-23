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
using System.Windows.Media.Animation;

// Small things you want to do every day. Each has its days, its streak and a map of the last weeks; kept in data\habits.txt, a line each.
static class Habits
{
    public const int Most = 12;
    public class Habit
    {
        public string Name; public int Emoji; public readonly HashSet<DateTime> Days = new HashSet<DateTime>();
        // an unfinished today does not break it yet
        public int Streak(DateTime today) { int n = 0; for (var d = Days.Contains(today) ? today : today.AddDays(-1); Days.Contains(d); d = d.AddDays(-1)) n++; return n; }
        public int Best { get { int best = 0, n = 0; DateTime was = DateTime.MinValue; foreach (var d in Days.OrderBy(x => x)) { n = d == was.AddDays(1) ? n + 1 : 1; best = Math.Max(best, n); was = d; } return best; } }
        public int Lately(DateTime today) { return Enumerable.Range(0, 7).Count(i => Days.Contains(today.AddDays(-i))); }
    }
    static readonly string File_ = Path.Combine(Settings.DataDir, "habits.txt"); static List<Habit> all; public static event Action Changed;
    public static List<Habit> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(h => h != null).ToList()); } }
    internal static string Write(Habit h) { return h.Name.Replace('\t', ' ').Replace('\n', ' ') + "\t" + h.Emoji.ToString("X") + "\t" + string.Join(" ", h.Days.OrderBy(d => d).Select(d => d.ToString("yyyyMMdd", CultureInfo.InvariantCulture))); }
    internal static Habit Read(string line)
    {
        var p = line.Split('\t'); int e; if (p.Length != 3 || p[0].Trim().Length == 0) return null; var h = new Habit { Name = p[0], Emoji = int.TryParse(p[1], NumberStyles.HexNumber, null, out e) ? e : 0x2B50 };
        foreach (var x in p[2].Split(' ')) { DateTime d; if (DateTime.TryParseExact(x, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) h.Days.Add(d); } return h;
    }
    static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    public static bool Add(string name)
    {
        name = name.Trim(); if (name.Length == 0) return false; if (name.Length > 40) name = name.Substring(0, 40); if (All.Any(h => Same(h.Name, name))) return false; if (All.Count >= Most) { Osd.Show("\uE783", "Up to " + Most + " habits", -1); return false; }
        All.Add(new Habit { Name = char.ToUpper(name[0]) + name.Substring(1), Emoji = Guess(name) }); Save(); return true;
    }
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase); }
    public static void Remove(Habit h) { All.Remove(h); Save(); }
    public static void Tick(Habit h, DateTime day)
    {
        bool on = h.Days.Add(day); if (!on) h.Days.Remove(day); Save(); if (!on || day != DateTime.Today) return; Treats.Give("habit " + h.Name);
        int n = h.Streak(day); if (n == 7 || n == 30 || n == 100 || n == 365) Notify.Own("germu.habit", h.Name + ": " + n + " days in a row", n == 7 ? "A whole week. Keep it up." : n == 30 ? "A whole month!" : n == 100 ? "One hundred days!" : "A whole year!");
    }
    static readonly Dictionary<string, int> looks = new Dictionary<string, int> { { "read", 0x1F4D6 }, { "book", 0x1F4DA }, { "study", 0x1F4DA }, { "learn", 0x1F9E0 }, { "gym", 0x1F4AA }, { "workout", 0x1F4AA }, { "exercise", 0x1F4AA }, { "run", 0x1F3C3 }, { "walk", 0x1F6B6 }, { "water", 0x1F4A7 }, { "drink", 0x1F4A7 }, { "meditat", 0x1F9D8 }, { "yoga", 0x1F9D8 }, { "sleep", 0x1F634 }, { "code", 0x1F4BB }, { "coding", 0x1F4BB }, { "write", 0x270D }, { "journal", 0x1F4D3 }, { "piano", 0x1F3B9 }, { "guitar", 0x1F3B8 }, { "draw", 0x1F3A8 }, { "pray", 0x1F64F }, { "clean", 0x1F9F9 }, { "sugar", 0x1F36C }, { "fruit", 0x1F34E }, { "vegetable", 0x1F966 }, { "dog", 0x1F436 }, { "germu", 0x1F436 }, { "swim", 0x1F3CA }, { "cycl", 0x1F6B4 }, { "bike", 0x1F6B4 }, { "stretch", 0x1F938 }, { "vitamin", 0x1F48A }, { "medicine", 0x1F48A }, { "teeth", 0x1FAA5 }, { "phone", 0x1F4F5 }, { "smok", 0x1F6AD }, { "wake", 0x23F0 }, { "save", 0x1F4B0 }, { "money", 0x1F4B0 } };
    internal static int Guess(string name)
    {
        string low = name.ToLowerInvariant(); foreach (var l in looks) if (Regex.IsMatch(low, @"\b" + l.Key) && global::Emoji.Look.Knows(l.Value)) return l.Value;
        foreach (var w in low.Split(' ').Where(w => w.Length > 3)) { var hit = global::Emoji.Find(w, 1).FirstOrDefault(); if (hit != null && Regex.IsMatch(hit.Name, @"\b" + Regex.Escape(w) + @"\b")) return hit.Code; } return 0x2B50;
    }
    public static string State { get { return All.Count == 0 ? "Start one" : All.Count(h => h.Days.Contains(DateTime.Today)) + " of " + All.Count + " today"; } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^habits?$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE73E", Text = "Habits", Kind = State, Act = () => App.Open(new HabitPanel()) };
        var m = Regex.Match(q, @"^habit\s+(.+)$", RegexOptions.IgnoreCase); if (m.Success && !All.Any(h => Same(h.Name, m.Groups[1].Value.Trim()))) { string n = m.Groups[1].Value; yield return new Orders.Order { Glyph = "\uE710", Text = "New habit: " + n, Kind = "Every day", Act = () => { if (Add(n)) App.Open(new HabitPanel()); } }; }
        m = Regex.Match(q, @"^(?:did|done|habit)\s+(.{2,})$", RegexOptions.IgnoreCase); if (m.Success) foreach (var x in All.Where(h => !h.Days.Contains(DateTime.Today) && h.Name.IndexOf(m.Groups[1].Value.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).Take(3)) { var h = x; yield return new Orders.Order { Emoji = h.Emoji, Text = "Done today: " + h.Name, Kind = h.Streak(DateTime.Today) + 1 + " in a row", Act = () => { Tick(h, DateTime.Today); Osd.Show("\uE73E", h.Name + " \u00B7 " + h.Streak(DateTime.Today) + " in a row", -1); } }; }
    }
}

// The emoji in a glass ring. The ring fills with the last seven days; ticked, it jumps, the glass lights up and sparks fly.
class HabitRing : Grid
{
    readonly System.Windows.Shapes.Path arc; readonly SpringRun run; readonly ScaleTransform size = new ScaleTransform(1, 1); readonly Border glow; readonly double d; double now, to, v, s = 1, vs; readonly Canvas sparks = new Canvas { IsHitTestVisible = false };
    public HabitRing(Habits.Habit h, double d, Action click)
    {
        this.d = d; Width = Height = d; Background = Brushes.Transparent; bool on = h.Days.Contains(DateTime.Today); now = to = h.Lately(DateTime.Today) / 7.0;
        glow = new Border { CornerRadius = new CornerRadius(d / 2), Background = UI.Accent, Opacity = on ? .34 : 0 }; Children.Add(new Border { CornerRadius = new CornerRadius(d / 2), Background = Mat.Down(Color.FromArgb(0x3C, 255, 255, 255), Color.FromArgb(0x12, 255, 255, 255)), BorderBrush = UI.B(0x30FFFFFF), BorderThickness = new Thickness(1) }); Children.Add(glow);
        arc = new System.Windows.Shapes.Path { Stroke = UI.Accent, StrokeThickness = d * .07, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }; Children.Add(arc);
        var pic = Emoji.Picture(h.Emoji, d * .46); pic.RenderTransformOrigin = new Point(.5, .5); pic.RenderTransform = size; pic.Opacity = on ? 1 : .72; Children.Add(pic); Children.Add(sparks); run = new SpringRun(Step); Unloaded += (s_, e) => run.Stop(); Draw(); if (click == null) return;
        Cursor = Cursors.Hand; var tap = UI.Clickable(new Border(), d / 2, click, null); System.Windows.Automation.AutomationProperties.SetName(tap, h.Name + (on ? ", done today" : ", not done today")); Children.Add(tap);
    }
    public void Burst(double from)
    {
        if (!Motions.Any) return; to = now; now = from; s = .55; vs = 0; run.Go(); if (!Motions.Full) return; var r = new Random();
        for (int i = 0; i < 12; i++)
        {
            double a = i / 12.0 * Math.PI * 2 + r.NextDouble() * .4, far = d * (.75 + r.NextDouble() * .5); var bit = new System.Windows.Shapes.Ellipse { Width = 5, Height = 5, Fill = i % 3 == 0 ? Brushes.White : i % 3 == 1 ? (Brush)UI.Accent : UI.B(0xFFFFC94D) }; Canvas.SetLeft(bit, d / 2 - 2.5); Canvas.SetTop(bit, d / 2 - 2.5); var t = new TranslateTransform(); bit.RenderTransform = t; sparks.Children.Add(bit);
            var time = TimeSpan.FromMilliseconds(560 + r.Next(200)); var ease = new CubicEase { EasingMode = EasingMode.EaseOut }; t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(Math.Cos(a) * far, time) { EasingFunction = ease }); t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Math.Sin(a) * far, time) { EasingFunction = ease }); var gone = new DoubleAnimation(1, 0, time); gone.Completed += (x, e) => sparks.Children.Remove(bit); bit.BeginAnimation(OpacityProperty, gone);
        }
    }
    bool Step(double dt)
    {
        v += ((to - now) * 90 - v * Motions.Brake(90, 13)) * dt; now += v * dt; vs += ((1 - s) * 320 - vs * Motions.Brake(320, 14)) * dt; s += vs * dt; bool more = Math.Abs(to - now) + Math.Abs(v) + Math.Abs(1 - s) + Math.Abs(vs) > .01; if (!more) { now = to; s = 1; } size.ScaleX = size.ScaleY = s; Draw(); return more;
    }
    void Draw()
    {
        double f = Math.Max(0, Math.Min(.9999, now)), r = d / 2 - d * .035, a = f * 2 * Math.PI; if (f < .01) { arc.Data = null; return; }
        var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(d / 2, d / 2 - r), false, false); c.ArcTo(new Point(d / 2 + Math.Sin(a) * r, d / 2 - Math.Cos(a) * r), new Size(r, r), 0, f > .5, SweepDirection.Clockwise, true, false); } g.Freeze(); arc.Data = g;
    }
}

// The last weeks as small glass tiles, a column a week, today at the end. A tile glows when its day was done; click one to change it.
class HabitMap : FrameworkElement
{
    const int Weeks = 18; const double Cell = 17; readonly Habits.Habit h; readonly DateTime first; int over = -1; readonly DateTime born = DateTime.Now; readonly SpringRun run; double t; static readonly Brush off = UI.B(0x20FFFFFF), edge = UI.B(0x30FFFFFF); readonly Brush lit;
    public HabitMap(Habits.Habit h)
    {
        this.h = h; var today = DateTime.Today; first = today.AddDays(-((int)today.DayOfWeek + 6) % 7 - (Weeks - 1) * 7); Width = Weeks * Cell; Height = 7 * Cell; Cursor = Cursors.Hand; var a = Theme.Accent; lit = Mat.Down(Theme.Shade(a, .35, 255), a);
        MouseMove += (s, e) => { int n = At(e.GetPosition(this)); if (n == over) return; over = n; ToolTip = n < 0 ? null : first.AddDays(n).ToString("ddd, d MMMM") + (h.Days.Contains(first.AddDays(n)) ? " \u00B7 done" : ""); InvalidateVisual(); }; MouseLeave += (s, e) => { over = -1; InvalidateVisual(); };
        MouseLeftButtonUp += (s, e) => { int n = At(e.GetPosition(this)); if (n >= 0) { e.Handled = true; Habits.Tick(h, first.AddDays(n)); } };
        run = new SpringRun(dt => { t += dt; InvalidateVisual(); return t < 1; }); t = Motions.Full ? 0 : 2; Loaded += (s, e) => { if (t < 1) run.Go(); }; Unloaded += (s, e) => run.Stop();
    }
    int At(Point p) { int n = (int)(p.X / Cell) * 7 + (int)(p.Y / Cell); return p.X < 0 || p.Y < 0 || p.Y >= 7 * Cell || first.AddDays(n) > DateTime.Today ? -1 : n; }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height));
        for (int n = 0; n < Weeks * 7; n++)
        {
            var day = first.AddDays(n); if (day > DateTime.Today) break; double x = n / 7 * Cell, y = n % 7 * Cell, p = Math.Max(0, Math.Min(1, (t - (Weeks - n / 7.0) * .022) / .32)); p = p >= 1 ? 1 : 1 - Math.Pow(1 - p, 3) * Math.Cos(p * 4); double w = (Cell - 4) * Math.Max(0, p); bool on = h.Days.Contains(day);
            d.DrawRoundedRectangle(on ? lit : off, n == over ? new Pen(Brushes.White, 1.4) : day == DateTime.Today ? new Pen(UI.Accent, 1.2) : null, new Rect(x + (Cell - w) / 2, y + (Cell - w) / 2, w, w), 4, 4); if (on && w > 8) d.DrawRoundedRectangle(edge, null, new Rect(x + 3, y + 3, Cell - 6, 4), 2, 2);
        }
    }
}

class HabitPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); Habits.Habit open, just; double was;
    public HabitPanel() : base(400)
    {
        Title = "Habits"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("Habits")); var box = Kit.Input("New habit, like Read ten pages"); Body.Children.Add(box); box.KeyDown += (s, e) => { if (e.Key == Key.Enter && Habits.Add(box.Text)) { e.Handled = true; box.Text = ""; } };
        list.Margin = new Thickness(0, 10, 0, 0); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 470, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); Habits.Changed += Fill; Closed += (s, e) => Habits.Changed -= Fill; Loaded += (s, e) => { if (Habits.All.Count == 0) box.Focus(); }; Fill();
    }
    internal void Show_(Habits.Habit h) { open = h; Fill(); }
    void Fill()
    {
        list.Children.Clear(); var today = DateTime.Today; if (Habits.All.Count == 0) { var none = UI.Text("Write one thing you want to do every day and press Enter. Tick it each day and watch the streak grow.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(4, 0, 4, 4); list.Children.Add(none); }
        foreach (var x in Habits.All)
        {
            var h = x; bool on = h.Days.Contains(today); int n = h.Streak(today); var row = new DockPanel(); var ring = new HabitRing(h, 52, () => { was = h.Lately(today) / 7.0; just = on ? null : h; Habits.Tick(h, today); }); DockPanel.SetDock(ring, Dock.Left); row.Children.Add(ring); if (just == h) { double from = was; ring.Loaded += (s, e) => ring.Burst(from); just = null; }
            if (n > 0) { var fire = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 4, 0), ToolTip = n == 1 ? "One day" : n + " days in a row" }; fire.Children.Add(Emoji.Picture(0x1F525, 19)); var c = UI.Text(n.ToString(), 17, UI.White, FontWeights.SemiBold); c.Margin = new Thickness(5, 0, 0, 0); fire.Children.Add(c); DockPanel.SetDock(fire, Dock.Right); row.Children.Add(fire); }
            var name = UI.Text(h.Name, 14.5, UI.White, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis; var says = UI.Text(on ? "Done today" : n > 0 ? "Keep the streak going" : "Not yet today", 12, UI.Grey, FontWeights.Normal); var tap = UI.Clickable(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 6, 4, 6), Children = { name, says } }, 12, () => { open = open == h ? null : h; Fill(); }, "See the last weeks"); row.Children.Add(tap);
            var all = new StackPanel { Children = { row } }; if (open == h)
            {
                var map = new HabitMap(h) { Margin = new Thickness(2, 12, 0, 8), HorizontalAlignment = HorizontalAlignment.Left }; all.Children.Add(map); var foot = new DockPanel(); var del = UI.IconButton("\uE74D", 13, () => new PopMenu(Left + Width / 2, Top + ActualHeight).Header("Delete " + h.Name + " and its " + h.Days.Count + " days?").Item("\uE74D", "Delete", () => Habits.Remove(h)).Show(), "Delete"); DockPanel.SetDock(del, Dock.Right); foot.Children.Add(del); int since = h.Days.Count; var sum = UI.Text("Best streak " + h.Best + " \u00B7 " + since + (since == 1 ? " day" : " days") + " in all", 12, UI.Grey, FontWeights.Normal); sum.VerticalAlignment = VerticalAlignment.Center; sum.Margin = new Thickness(2, 0, 0, 0); foot.Children.Add(sum); all.Children.Add(foot);
            }
            list.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(20), Padding = new Thickness(11), Margin = new Thickness(0, 0, 6, 8), Child = all });
        }
    }
}
