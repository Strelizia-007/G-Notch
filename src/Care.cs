using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

// ---- the diary: what each day held, as four numbers: focus minutes, focus rounds, treats and quiz rounds. After them, name and minutes of each subject you picked; an older version reads past those.
// Kept in data\germu.txt, one line a day with tabs between. The bond is the sum of all of it, so no day is ever dropped (about 6 KB a year). UI thread only.
static class Diary
{
    public class Day { public int Minutes, Rounds, Treats, Quiz; public readonly Dictionary<string, int> Subjects = new Dictionary<string, int>(); public int Points { get { return Rounds + Treats + Quiz; } } }
    static readonly string File_ = Path.Combine(Settings.DataDir, "germu.txt"); static Dictionary<string, Day> all; static readonly Dictionary<string, Day> none = new Dictionary<string, Day>();
    internal static Dictionary<string, Day> Demo;   // for the pictures and --trace: shown instead, never saved
    public static Dictionary<string, Day> All { get { return Demo ?? Real; } } public static Dictionary<string, Day> Real { get { return Load() ? all : none; } }

    static bool Load()   // false: there is a diary but it can't be read now, so nothing may be written over it
    {
        if (all != null) return true;
        try { all = File.Exists(File_) ? Read(File.ReadAllLines(File_)) : new Dictionary<string, Day>(); return true; }
        catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("diary: " + e.Message); return false; }
    }
    internal static Dictionary<string, Day> Read(IEnumerable<string> lines)
    {
        var d = new Dictionary<string, Day>(); DateTime at; var n = new int[4];
        foreach (var l in lines) { var p = l.Split('\t'); if (p.Length < 5 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out at) || !Enumerable.Range(0, 4).All(i => int.TryParse(p[i + 1], out n[i]) && n[i] >= 0)) continue; var day = d[p[0]] = new Day { Minutes = n[0], Rounds = n[1], Treats = n[2], Quiz = n[3] }; int min; for (int i = 5; i + 1 < p.Length; i += 2) if (p[i].Length > 0 && int.TryParse(p[i + 1], out min) && min > 0) Subjects.Add(day, p[i], min); }
        return d;
    }
    internal static IEnumerable<string> Write(Dictionary<string, Day> d) { return d.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => string.Join("\t", x.Key, x.Value.Minutes, x.Value.Rounds, x.Value.Treats, x.Value.Quiz) + string.Concat(x.Value.Subjects.Select(s => "\t" + s.Key + "\t" + s.Value))); }

    public static void Add(int minutes, int rounds, int treats, int quiz, string subject = "")
    {
        if (!Load()) return; int before = Bond.LevelOf(Points(all)); string key = ScreenTime.Key(DateTime.Today); Day d; if (!all.TryGetValue(key, out d)) all[key] = d = new Day(); d.Minutes += minutes; d.Rounds += rounds; d.Treats += treats; d.Quiz += quiz; if (subject.Length > 0 && minutes > 0) Subjects.Add(d, subject, minutes);
        try { Settings.Write(File_, Write(all)); }   // a crash halfway leaves the old one whole
        catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("diary: " + e.Message); }
        int now = Bond.LevelOf(Points(all)); Bond.Forget(); if (now > before) Bond.Tell(now);
    }
    public static int Points(Dictionary<string, Day> d) { return d.Values.Sum(x => x.Points); }
}

// ---- the bond: grows a point with every treat, focus round and quiz round, and never goes down ----
static class Bond
{
    static readonly int[] Steps = { 0, 5, 15, 30, 50, 80, 120, 170, 230, 300 };   // points for level 1 to 10: a normal study day brings about 8
    static readonly Tuple<int, string, string>[] Gifts = { Tuple.Create(3, "bow", "a red bow"), Tuple.Create(5, "glasses", "round glasses"), Tuple.Create(7, "scarf", "a warm scarf"), Tuple.Create(10, "cap", "a graduation cap") };
    internal static int Pretend; static int points = -1;   // Pretend: a level to look at, for --trace
    public static event Action<int> Grew;
    internal static int LevelOf(int p) { int l = 1; while (l < Steps.Length && p >= Steps[l]) l++; return l; }
    internal static double Part(int p) { int l = LevelOf(p); return l == Steps.Length ? 1 : (p - Steps[l - 1]) / (double)(Steps[l] - Steps[l - 1]); }
    internal static void Forget() { points = -1; }
    static int Points { get { if (points < 0) points = Diary.Points(Diary.Real); return points; } }
    public static int Level { get { return Pretend > 0 ? Pretend : LevelOf(Points); } }
    internal static void Tell(int level) { if (Grew != null) Grew(level); }
    public static string Gift(int level) { var g = Gifts.FirstOrDefault(x => x.Item1 == level); return g == null ? null : g.Item3; }

    // what she wears: the newest gift, or the one picked by clicking her
    static string picked;   // while pretending, so nothing is saved
    public static string Wear { get { int l = Level; string w = Pretend > 0 ? picked ?? "" : Settings.Get("bond.wear", ""); if (w == "none") return ""; var mine = Gifts.Where(x => x.Item1 <= l); var g = mine.FirstOrDefault(x => x.Item2 == w) ?? mine.LastOrDefault(); return g == null ? "" : g.Item2; } }
    static void Change() { var l = Gifts.Where(x => x.Item1 <= Level).Select(x => x.Item2).Concat(new[] { "none" }).ToList(); string now = Wear; string next = l[(l.IndexOf(now.Length == 0 ? "none" : now) + 1) % l.Count]; if (Pretend > 0) picked = next; else Settings.Set("bond.wear", next); }

    public static UIElement Row()
    {
        if (!Settings.MascotOn) return null; int level = Level, n = Treats.Today_; bool some = Gifts[0].Item1 <= level; double part = Pretend > 0 ? .4 : Part(Points);
        var her = new Border { Background = Brushes.Transparent, Margin = new Thickness(0, 0, 14, 0) }; Action<string> show = kind => { var s = new GermuShow(kind, 96, Wear, part); her.Child = s; if (kind == "glad") s.Loaded += (o, e) => s.Play(); else s.Play(.6); }; show("glad");
        if (some) { her.Cursor = System.Windows.Input.Cursors.Hand; her.ToolTip = "Click to change what she wears"; her.MouseLeftButtonUp += (s, e) => { e.Handled = true; Change(); show(Wear.Length > 0 ? "wear" : "glad"); }; }
        var next = Gifts.FirstOrDefault(x => x.Item1 > level); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(UI.Text("Bond level " + level, 20, UI.White, FontWeights.SemiBold));
        words.Children.Add(UI.Text(n == 0 ? "No treats yet today" : n == 1 ? "1 treat for Germu today" : n + " treats for Germu today", 12, UI.Grey, FontWeights.Normal)); var more = UI.Text(next == null ? "As close as can be" : "Level " + next.Item1 + " brings " + next.Item3, 12, UI.Grey, FontWeights.Normal); more.Margin = new Thickness(0, 2, 0, 0); words.Children.Add(more);
        return new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(10, 8, 14, 8), Margin = new Thickness(0, 0, 0, 8), ToolTip = "Treats, focus rounds and quiz rounds bring you closer. It never goes down.", Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { her, words } } };
    }
}

// ---- the week: Monday to today, beside the same days of the week before ----
static class Week
{
    public class Sum { public DateTime Monday; public int Upto, Days, Total, Treats, Best = -1, Streak, Before = -1; public int[] Now = new int[7], Then = new int[7]; public Diary.Day[] Each = new Diary.Day[7]; }   // Upto: today's place in the week; Before: -1 when that week was not counted from its start
    internal static Sum Of(Dictionary<string, Diary.Day> d, DateTime today)
    {
        int up = ((int)today.DayOfWeek + 6) % 7; var w = new Sum { Upto = up, Monday = today.Date.AddDays(-up) }; Func<DateTime, Diary.Day> at = x => { Diary.Day r; return d.TryGetValue(ScreenTime.Key(x), out r) ? r : new Diary.Day(); };
        for (int i = 0; i < 7; i++) { var a = i <= up ? at(w.Monday.AddDays(i)) : new Diary.Day(); w.Each[i] = a; w.Now[i] = a.Minutes; w.Then[i] = at(w.Monday.AddDays(i - 7)).Minutes; w.Treats += a.Treats; if (a.Points > 0) w.Days++; if (a.Minutes > 0 && (w.Best < 0 || a.Minutes > w.Now[w.Best])) w.Best = i; }
        w.Total = w.Now.Sum(); if (d.Keys.Any(k => string.CompareOrdinal(k, ScreenTime.Key(w.Monday.AddDays(-7))) <= 0)) w.Before = w.Then.Take(up + 1).Sum();
        var day = today.Date; if (at(day).Points == 0) day = day.AddDays(-1); while (at(day).Points > 0) { w.Streak++; day = day.AddDays(-1); }   // today is not over yet, so it can't break it
        return w;
    }
    public static bool Enough(Sum w) { return w.Days >= 2; }
    internal static string Says(int minutes) { return ScreenTime.Says(minutes * 60); }
    internal static string Beside(Sum w)
    {
        if (w.Before < 0) return "Nothing to compare with yet: the week before was not counted."; int more = w.Total - w.Before; string then = w.Upto == 6 ? "the week before" : "the week before up to " + w.Monday.AddDays(w.Upto).ToString("dddd");
        return more == 0 ? "The same as " + then + "." : Says(Math.Abs(more)) + (more > 0 ? " more than " : " less than ") + then + "." + (w.Then.Any(x => x > 0) ? " The thin lines are that week." : "");
    }
    internal static string Kind(Sum w)
    {
        if (w.Total == 0) return "No focus rounds this week, and that is fine. The treats were good."; if (w.Before <= 0) return "A good start. She was next to you the whole time.";
        double part = (double)w.Total / w.Before; return part > 1.1 ? "You gave it more this week. She is proud of you." : part < .9 ? "A lighter week. Rest is part of learning too." : "Calm and steady. That is how things stay in your head.";
    }
    // on Sunday evening the week takes the place of the day's card
    public static bool Card(DateTime at, bool always = false)
    {
        var w = Of(Diary.All, at); if (!always && (at.DayOfWeek != DayOfWeek.Sunday || !Enough(w))) return false;
        string say = string.Join(", ", new[] { w.Total > 0 ? Says(w.Total) + " of focus" : null, Subjects.Main(Subjects.Sum(w.Each)).Length > 0 ? Subjects.Says(Subjects.Sum(w.Each)) : null, w.Best >= 0 ? "best on " + w.Monday.AddDays(w.Best).ToString("dddd") : null, w.Treats > 0 ? w.Treats + (w.Treats == 1 ? " treat" : " treats") : null }.Where(x => x != null).Take(w.Total > 0 ? 2 : 3));
        Notify.Own("germu.recap", Settings.MascotOn ? "Your week with Germu" : "Your week", say, Tuple.Create<string, Action>("Open", () => App.Open(new WeekPanel()))); return true;
    }
    internal static Dictionary<string, Diary.Day> Sample(DateTime today) { var d = new Dictionary<string, Diary.Day>(); int[] m = { 50, 75, 25, 100, 0, 50, 75, 75, 125, 50, 150, 100, 25, 75 }; int up = ((int)today.DayOfWeek + 6) % 7; for (int i = 0; i < 8 + up; i++) d[ScreenTime.Key(today.AddDays(i - 7 - up))] = new Diary.Day { Minutes = m[i], Rounds = m[i] / 25, Treats = 1 + m[i] / 40 }; foreach (var x in d.Values.Where(x => x.Minutes > 25)) { Subjects.Add(x, "Physics", 25); Subjects.Add(x, x.Minutes % 50 == 0 ? "Maths" : "History", 25); if (x.Minutes > 100) Subjects.Add(x, "Maths", 25); } return d; }
}

class WeekPanel : DropPanel
{
    readonly List<Tuple<TranslateTransform, double>> bars = new List<Tuple<TranslateTransform, double>>(); readonly TextBlock big = UI.Text("", 32, UI.White, FontWeights.Light); readonly Week.Sum w; readonly ScaleTransform size = new ScaleTransform(1, 1); DateTime began; bool moving, gone; Diary.Day all; bool split;
    const double Slot = 92; const int Lead = 120, Each = 45;
    static bool Still { get { return !Motions.Full; } }
    protected override bool Springs { get { return false; } }   // its own way in and out
    public WeekPanel() : base(400)
    {
        w = Week.Of(Diary.All, DateTime.Today); Body.Children.Add(Kit.Title(Settings.MascotOn ? "Your week with Germu" : "Your week")); var when = UI.Text(w.Monday.ToString("d MMMM") + " to " + w.Monday.AddDays(6).ToString("d MMMM"), 12.5, UI.Grey, FontWeights.Normal);
        if (!Week.Enough(w)) { Body.Children.Add(when); var t = UI.Text("Not enough to show yet. Finish a focus round or a task on two days of a week, and your week appears here.", 13, UI.White, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 10, 0, 14); Body.Children.Add(t); }
        else
        {
            all = Subjects.Sum(w.Each); split = all.Subjects.Count > 0; big.Text = Week.Says(w.Total); Body.Children.Add(big); when.Text = "in focus rounds, " + when.Text; Body.Children.Add(when); Body.Children.Add(Bars()); if (split) Body.Children.Add(Subjects.Legend(all));
            var beside = UI.Text(Week.Beside(w), 12.5, UI.White, FontWeights.Normal); beside.TextWrapping = TextWrapping.Wrap; beside.Margin = new Thickness(2, 0, 0, 12); Body.Children.Add(beside);
            var cells = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 0, -8, 4) }; cells.Children.Add(RecapPanel.Cell("\uE734", w.Best < 0 ? "None" : w.Monday.AddDays(w.Best).ToString("ddd"), "best day")); cells.Children.Add(RecapPanel.Cell("\uE73E", w.Streak.ToString(), w.Streak == 1 ? "day in a row" : "days in a row")); cells.Children.Add(RecapPanel.Cell("\uEB51", w.Treats.ToString(), w.Treats == 1 ? "treat" : "treats"));
            for (int i = 0; i < cells.Children.Count; i++) Pop((FrameworkElement)cells.Children[i], 380 + i * 50); Body.Children.Add(cells);
        }
        if (Settings.MascotOn) { var her = new GermuShow("glad", 88, Bond.Wear, 1) { Margin = new Thickness(0, 0, 12, 0) }; her.Loaded += (s, e) => her.Play(); var kind = UI.Text(Week.Enough(w) ? Week.Kind(w) : "She has just started to count.", 13, UI.White, FontWeights.SemiBold); kind.TextWrapping = TextWrapping.Wrap; var row = new DockPanel(); DockPanel.SetDock(her, System.Windows.Controls.Dock.Left); row.Children.Add(her); row.Children.Add(kind); var tile = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(10, 8, 16, 8), Margin = new Thickness(0, 0, 0, 10), Child = row }; Pop(tile, 540); Body.Children.Add(tile); }
        var foot = new WrapPanel(); foot.Children.Add(Kit.Pill("Today", () => App.Open(new RecapPanel()))); foot.Children.Add(Kit.Pill("Garden", () => App.Open(new GardenPanel()))); foot.Children.Add(Kit.Pill("The whole year", () => App.Open(new FocusYear()))); Body.Children.Add(foot);
        var c = (FrameworkElement)Content; c.RenderTransformOrigin = new Point(.5, 0); c.RenderTransform = size; Loaded += (s, e) => Arrive(); Closed += (s, e) => Stop(); Closing += Leave;
    }
    // seven glass slots; the accent one is the best day (or, with subjects, each has its shade), the thin lines are the week before
    UIElement Bars()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-3, 14, -3, 10) }; int most = Math.Max(60, Math.Max(w.Now.Max(), w.Before >= 0 ? w.Then.Max() : 0)); var a = Theme.Accent;
        var best = new LinearGradientBrush(Theme.Shade(a, .4, 255), a, 90); best.Freeze(); var rest = new LinearGradientBrush(Color.FromArgb(0x96, 255, 255, 255), Color.FromArgb(0x4A, 255, 255, 255), 90); rest.Freeze(); var glass = new LinearGradientBrush(Color.FromArgb(0x16, 255, 255, 255), Color.FromArgb(0x2C, 255, 255, 255), 90); glass.Freeze(); var edge = UI.B(0x24FFFFFF);
        for (int i = 0; i < 7; i++)
        {
            double h = w.Now[i] == 0 ? 0 : Math.Max(10, (Slot - 20) * w.Now[i] / most); var move = new TranslateTransform(); bars.Add(Tuple.Create(move, h));
            // the bar is longer than it shows, so it never lifts off the floor when it springs past its height
            var bar = new Border { Height = h + 24, CornerRadius = new CornerRadius(8), Margin = new Thickness(3, 0, 3, -21), VerticalAlignment = VerticalAlignment.Bottom, Background = split ? Subjects.Bar(Subjects.Parts(w.Each[i], Subjects.Top(all)), h, 24) : i == w.Best ? best : rest, RenderTransform = move, BorderBrush = UI.B(0x59FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Visibility = h > 0 ? Visibility.Visible : Visibility.Collapsed };
            var slot = new Grid { Height = Slot, Width = 38, Clip = new RectangleGeometry(new Rect(0, 0, 38, Slot), 11, 11), Children = { new Border { Background = glass, BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Opacity = i > w.Upto ? .45 : 1 }, bar } };
            if (w.Before >= 0 && w.Then[i] > 0) slot.Children.Add(new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = UI.B(0xB3FFFFFF), Margin = new Thickness(7, 0, 7, 3 + (Slot - 20) * w.Then[i] / most), VerticalAlignment = VerticalAlignment.Bottom });
            var l = UI.Text(w.Monday.AddDays(i).ToString("ddd"), 11, i == w.Upto ? UI.White : UI.Grey, i == w.Upto ? FontWeights.SemiBold : FontWeights.Normal); l.HorizontalAlignment = HorizontalAlignment.Center; l.Margin = new Thickness(0, 5, 0, 0);
            g.Children.Add(new StackPanel { Background = Brushes.Transparent, Children = { slot, l }, ToolTip = i > w.Upto ? null : (w.Now[i] == 0 ? "No focus rounds" : Week.Says(w.Now[i])) + (w.Before >= 0 && w.Then[i] > 0 ? ", the week before " + Week.Says(w.Then[i]) : "") });
        }
        return g;
    }
    internal void At(double t)   // seconds since it opened
    {
        for (int i = 0; i < bars.Count; i++) bars[i].Item1.Y = (bars[i].Item2 + 4) * (1 - GermuShow.Sp(t - (Lead + i * Each) / 1000.0, 11, .48));
        if (Week.Enough(w)) big.Text = Week.Says((int)Math.Round(w.Total * (1 - Math.Pow(1 - Math.Max(0, Math.Min(1, (t - .1) / .8)), 3))));
    }
    static void Pop(FrameworkElement e, int after)
    {
        if (Still) return; var up = new TranslateTransform(); e.RenderTransform = up; var y = new DoubleAnimation(20, 0, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(after), EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } }; var o = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { BeginTime = TimeSpan.FromMilliseconds(after) };
        e.Loaded += (s, a) => { e.Opacity = 0; up.Y = 20; o.Completed += (x, z) => { e.BeginAnimation(OpacityProperty, null); e.Opacity = 1; }; y.Completed += (x, z) => { up.BeginAnimation(TranslateTransform.YProperty, null); up.Y = 0; }; up.BeginAnimation(TranslateTransform.YProperty, y); e.BeginAnimation(OpacityProperty, o); };
    }
    void Arrive()
    {
        if (Still) return; var soft = new BackEase { Amplitude = .22, EasingMode = EasingMode.EaseOut }; size.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.9, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = soft }); size.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.74, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = soft });
        began = DateTime.UtcNow; At(0); moving = true; CompositionTarget.Rendering += Frame;
    }
    void Frame(object s, EventArgs e) { double t = (DateTime.UtcNow - began).TotalSeconds; At(t); if (t > 1.9) { At(9); Stop(); } }
    void Stop() { if (moving) { moving = false; CompositionTarget.Rendering -= Frame; } }
    void Leave(object s, System.ComponentModel.CancelEventArgs e)
    {
        if (gone || !Motions.Any || !IsVisible) return; e.Cancel = true; gone = true; IsHitTestVisible = false; if (Still) { Motions.FadeOut(this, Close); return; } var ease = new CubicEase { EasingMode = EasingMode.EaseIn }; var o = new DoubleAnimation(0, TimeSpan.FromMilliseconds(170)); o.Completed += (x, z) => Close();
        size.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.93, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease }); size.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.8, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease }); BeginAnimation(OpacityProperty, o);
    }
}

// ---- breaks: 20 minutes of use for the eyes, an hour for the legs. Two minutes away from the keyboard and mouse is a break for the eyes, five for both ----
class BreakClock
{
    const double Eyes = 20 * 60, Stand = 60 * 60, Away = 120, Rested = 300, Apart = 600;
    double eyes, stand;
    public void Pass(double sec, double idle) { if (sec > Away) idle = Math.Max(idle, sec); if (idle >= Rested) stand = 0; if (idle >= Away) { eyes = 0; return; } eyes += sec; stand += sec; }   // a long gap: the PC slept
    // never two close together: standing up waits ten minutes after a look away, and takes its place when both are nearly due
    public string Due { get { return eyes < Apart ? null : stand >= Stand || eyes >= Eyes && stand >= Stand - Apart ? "stand" : eyes >= Eyes ? "eyes" : null; } }
    public void Took(string which) { eyes = 0; if (which == "stand") stand = 0; }
}

partial class Notch
{
    const string BreakNote = "germu.break", BondNote = "germu.bond"; const double CareH = 92;
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    BreakClock rest = new BreakClock(); DateTime restAt = DateTime.MinValue, restQuiet = DateTime.MinValue, meetUntil = DateTime.MinValue; int grown;
    readonly Grid careBox = new Grid { Opacity = 0, IsHitTestVisible = false }; GermuShow careShow; double careW = 340;
    bool Caring { get { return noteShown != null && (noteShown.AppId == BreakNote || noteShown.AppId == BondNote) && NoteShowing; } }
    void BuildCare(Grid host) { host.Children.Add(careBox); Action<int> grew = l => { if (Settings.MascotOn) { grown = l; treatAt = DateTime.MinValue; } mascotKey = ""; }; Bond.Grew += grew; Closed += (s, e) => Bond.Grew -= grew; }

    // Once a second. UtcNow: a clock that is set back an hour must not stop it.
    void CheckCare()
    {
        var now = DateTime.UtcNow; bool on = Settings.Enabled && Settings.Bool("breaks.on", false);
        if (Caring) { if (noteShown.AppId == BreakNote && Busy(now)) NextNote(true); return; }
        if (careShow != null) { careShow.Stop(); careShow = null; careBox.Children.Clear(); }
        if (!on) { if (restAt != DateTime.MinValue) { restAt = DateTime.MinValue; rest = new BreakClock(); } if (grown == 0) return; }
        if (now < restAt.AddSeconds(5)) return; if (on && restAt != DateTime.MinValue) rest.Pass((now - restAt).TotalSeconds, Native.IdleSeconds()); restAt = on ? now : DateTime.MinValue;
        if (NoteShowing || notes.Count > 0) { restQuiet = now.AddMinutes(2); return; }   // one thing at a time, with some quiet between
        string due = on && now >= restQuiet ? rest.Due : null; if (due == null && grown == 0 || !Settings.Enabled || expanded || dragOver || hop || treatAt != DateTime.MinValue || PopMenu.IsOpen || DateTime.Now < osdUntil || Busy(now)) return;
        if (grown > 0) { int l = grown; grown = 0; Celebrate(l); return; }
        rest.Took(due); Break(due);
    }
    // full screen, a game, a presentation, a call, a meeting, a recording, the teleprompter or a focus round
    // shortcut: a calendar entry has no end time here (a class has), so a meeting holds breaks for 45 minutes; read the end as well if that turns out wrong
    bool Busy(DateTime now)
    {
        int st; if (Native.ForegroundIsFullscreen() || SHQueryUserNotificationState(out st) == 0 && (st == 3 || st == 4) || Recorder.On || FocusTimer.Running && (FocusTimer.Mode == FocusTimer.Kind.Timer || FocusTimer.Mode == FocusTimer.Kind.Pomodoro && !FocusTimer.OnBreak)) return true;
        var m = Settings.Bool("meet.on", true) ? Meetings.Next : null; if (m != null && m.Start.ToUniversalTime() < now.AddMinutes(2)) meetUntil = (m.Class ? m.End : m.Start.AddMinutes(45)).ToUniversalTime(); if (now < meetUntil) return true;
        uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); if (Game.IsGame(Native.ProcessPath(pid))) return true;   // a game in a window too
        Privacy.Refresh(); return Privacy.Mic || Privacy.Camera || Application.Current.Windows.OfType<Prompter>().Any();
    }

    internal void Break(string which) { nextNudge = nextNudge > DateTime.Now.AddMinutes(5) ? nextNudge : DateTime.Now.AddMinutes(5); Care(BreakNote, which, which == "stand" ? "Stand up for a moment" : "Look far away for 20 seconds", "Click to skip", GermuShow.Close); }
    internal void Celebrate(int level) { string g = Bond.Gift(level); Care(BondNote, "bond", "Bond level " + level, g != null ? "She has " + g + " now" : "You two are getting closer", 5.6); }
    void Care(string id, string kind, string head, string say, double seconds)
    {
        noteShown = new Notify.Item { App = "Germu", AppId = id, Title = head, Body = "" }; noteUntil = DateTime.Now.AddSeconds(seconds); BuildCareBox(kind, head, say); if (hidden) { hidden = false; Visibility = Visibility.Visible; } Layout(); careShow.Play();
    }
    void BuildCareBox(string kind, string head, string say)
    {
        if (careShow != null) careShow.Stop(); careBox.Children.Clear(); careShow = new GermuShow(kind, 86, Bond.Wear, 1, SurfaceLight[Surface()]) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) }; careBox.Children.Add(careShow); bool bond = kind == "bond";
        var t = UI.Text(head, 15, fg, FontWeights.SemiBold); var s = UI.Text(say, 12, fg2, FontWeights.Normal); s.Margin = new Thickness(0, 3, 0, 0); careW = Math.Ceiling(Math.Max(TextWidth(t), TextWidth(s)) + 86 + 11 + 14 + 28); FrameworkElement top = t;
        if (bond)   // the number rolls over as the gift lands
        {
            int cut = head.LastIndexOf(' ') + 1, now = int.Parse(head.Substring(cut)); t.Text = head.Substring(0, cut); var was = UI.Text((now - 1).ToString(), 15, fg, FontWeights.SemiBold); var is_ = UI.Text(now.ToString(), 15, fgA, FontWeights.Bold); var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Children = { t, new Grid { ClipToBounds = true, Children = { was, is_ } } } }; top = row;
            if (Motions.Full) { Slide(was, TranslateTransform.YProperty, 0, -22, 1200, 420, 1, 0); Slide(is_, TranslateTransform.YProperty, 22, 0, 1200, 420, 0, 1); } else was.Visibility = Visibility.Hidden;
        }
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(86 + 11 + 14, 0, 0, 0), Children = { top, s } }; careBox.Children.Add(words); careBox.Clip = new RectangleGeometry(new Rect(0, -40, careW, CareH + 40), 34, 34);
        if (Motions.Full) { Slide(top, TranslateTransform.XProperty, 26, 0, 170, 460, 0, 1); Slide(s, TranslateTransform.XProperty, 26, 0, bond ? 1350 : 230, 460, 0, 1); }
    }
    static void Slide(FrameworkElement e, DependencyProperty p, double from, double to, int after, int ms, double o0, double o1)
    {
        var m = new TranslateTransform(); m.SetValue(p, from); e.RenderTransform = m; e.Opacity = o0; var at = TimeSpan.FromMilliseconds(after); m.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { BeginTime = at, EasingFunction = new BackEase { Amplitude = .45, EasingMode = EasingMode.EaseOut } }); e.BeginAnimation(OpacityProperty, new DoubleAnimation(o1, TimeSpan.FromMilliseconds(ms / 2)) { BeginTime = at });
    }

    // the break as it stands in the notch, for --render
    internal static void CarePictures_(string dir, Action<Window, double, string> snap)
    {
        foreach (var s in new[] { "classic", "mini", "horizon" }) foreach (var k in new[] { "eyes", "stand", "bond" })
        {
            Force = s; var n = new Notch(); if (k == "bond") n.Celebrate(5); else n.Break(k); n.careShow.Stop(); n.careShow.At(k == "bond" ? 1.6 : 3); if (n.springing) { CompositionTarget.Rendering -= n.Spring; n.springing = false; }
            n.pill.BeginAnimation(WidthProperty, null); n.pill.BeginAnimation(HeightProperty, null); n.pill.Width = n.goalW; n.pill.Height = n.goalH; n.Round(n.goalH); n.shape.Fit(n.goalW, n.goalH); foreach (var e in new UIElement[] { n.collapsed, n.open, n.osd, n.note, n.strip, n.expandedMedia, n.expandedIdle }) { e.BeginAnimation(OpacityProperty, null); e.Opacity = 0; } n.careBox.BeginAnimation(OpacityProperty, null); n.careBox.Opacity = 1;
            var words = (StackPanel)n.careBox.Children[1]; foreach (FrameworkElement e in words.Children) { e.BeginAnimation(OpacityProperty, null); e.Opacity = 1; e.RenderTransform = null; } if (k == "bond") { var g = (Grid)((StackPanel)words.Children[0]).Children[1]; g.Children[0].Visibility = Visibility.Hidden; g.Children[1].BeginAnimation(OpacityProperty, null); g.Children[1].Opacity = 1; g.Children[1].RenderTransform = null; }
            ((Grid)n.Content).Height = 104; snap(n, 720, Path.Combine(dir, "care-notch-" + s + "-" + k + ".png")); n.clock.Stop(); n.Close();
        }
        Force = null;
    }
}

static class CareTest
{
    internal static void Run(Action<string, bool> check)
    {
        Func<BreakClock, int, double, string> use = (c, min, idle) => { for (int i = 0; i < min * 12 && c.Due == null; i++) c.Pass(5, idle); return c.Due; }; var a = new BreakClock();
        check("breaks: the eyes after 20 minutes, not after 19", use(a, 19, 0) == null && use(a, 1, 0) == "eyes"); string order = ""; for (int i = 0; i < 6; i++) { string d = use(a, 70, 3); order += d[0]; a.Took(d); } check("breaks: every third one is for the legs", order == "eesees");
        var b = new BreakClock(); use(b, 19, 0); b.Pass(5, 125); check("breaks: two minutes away is a break for the eyes", use(b, 19, 0) == null); b = new BreakClock(); for (int i = 0; i < 55 * 12; i++) b.Pass(5, 0); b.Pass(8 * 3600, 1); check("breaks: after sleep both start again", b.Due == null && use(b, 19, 0) == null && use(b, 1, 0) == "eyes");
        b = new BreakClock(); for (int i = 0; i < 90 * 12; i++) b.Pass(5, 30); check("breaks: reading without touching anything counts, and a long wait asks for one break only", b.Due == "stand"); b.Took("stand"); check("breaks: nothing right after one", b.Due == null);
        b = new BreakClock(); for (int i = 0; i < 58 * 12; i++) b.Pass(5, 0); b.Took("eyes"); check("breaks: standing up keeps ten minutes away from the last one", use(b, 9, 0) == null && use(b, 2, 0) == "stand");

        var sun = new DateTime(2026, 12, 20); Func<int, int, int, Diary.Day> day = (m, r, t) => new Diary.Day { Minutes = m, Rounds = r, Treats = t }; var d1 = new Dictionary<string, Diary.Day> { { "2026-12-07", day(50, 2, 2) }, { "2026-12-13", day(25, 1, 1) }, { "2026-12-14", day(25, 1, 1) }, { "2026-12-16", day(0, 0, 1) }, { "2026-12-18", day(75, 3, 4) }, { "2026-12-19", day(75, 3, 3) }, { "2026-12-21", day(200, 8, 8) } };
        var w = Week.Of(d1, sun); check("week: sums, first best day, and the streak up to yesterday", w.Monday == new DateTime(2026, 12, 14) && w.Total == 175 && w.Treats == 9 && w.Days == 4 && w.Best == 4 && w.Streak == 2 && w.Before == 75 && Week.Beside(w) == "1 h 40 min more than the week before. The thin lines are that week.");
        w = Week.Of(d1, new DateTime(2026, 12, 14)); check("week: half a week is measured against the same half", w.Total == 25 && w.Before == 50 && w.Streak == 2 && !Week.Enough(w)); d1.Remove("2026-12-07"); w = Week.Of(d1, sun); check("week: a week that was not counted is not compared", w.Before == -1 && Week.Beside(w).StartsWith("Nothing to compare")); check("week: an empty diary", !Week.Enough(Week.Of(new Dictionary<string, Diary.Day>(), sun)) && Week.Of(new Dictionary<string, Diary.Day>(), sun).Best == -1);
        var back = Diary.Read(Diary.Write(d1).Concat(new[] { "junk", "2026-13-01\t1\t1\t1\t1", "2026-12-01\t-5\t0\t0\t0" })); check("diary: read and written the same, broken lines skipped", back.Count == d1.Count && Diary.Write(back).SequenceEqual(Diary.Write(d1)) && Diary.Points(back) == Diary.Points(d1));
        check("bond: levels and the way to the next one", Bond.LevelOf(0) == 1 && Bond.LevelOf(4) == 1 && Bond.LevelOf(5) == 2 && Bond.LevelOf(299) == 9 && Bond.LevelOf(300) == 10 && Bond.LevelOf(99999) == 10 && Bond.Part(10) == .5 && Bond.Part(5) == 0 && Bond.Part(400) == 1);
        bool calm = true; foreach (var k in new[] { "eyes", "stand", "bond", "glad" }) { var was = GermuShow.Find(k, 0, 1); for (double t = .01; t < 21; t += .01) { var p = GermuShow.Find(k, t, 1); if (Math.Abs(p.Y - was.Y) > 5 || Math.Abs(p.Turn - was.Turn) > .16 || Math.Abs(p.Roll - was.Roll) > 3 || Math.Abs(p.SY - was.SY) > .03 || Math.Abs(p.Hills - was.Hills) > 2 || Math.Abs(p.Lid - was.Lid) > .2 || p.Lid > 1.001 || p.Ring < was.Ring - .2 || double.IsNaN(p.Y + p.SX + p.Lids)) { calm = false; App.Log("care test: " + k + " jumps at " + t.ToString("0.00")); t = 99; } was = p; } } check("Germu's moves: no jump anywhere", calm);
    }
}
static class CarePictures
{
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        Action<string, string, string, double[]> strip = (n, kind, wear, at) => { snap(new Window { Content = GermuShow.Strip(kind, wear, at) }, at.Length * 194, Path.Combine(dir, "care-" + n + ".png")); };
        GermuShow.Dark = true; strip("eyes", "eyes", "", new[] { .22, .5, 1.2, 2.0, 7.2, 9.95, 12.5, 20.85 }); strip("bond", "bond", "cap", new[] { .3, .9, 1.12, 1.26, 1.5, 2.15, 2.7, 4.7 }); GermuShow.Dark = false; strip("stand", "stand", "", new[] { 1.4, 2.15, 2.45, 5.0, 7.3, 11.4, 14, 20.85 });
        var sheet = new WrapPanel { Background = UI.Black }; foreach (bool dark in new[] { true, false }) { GermuShow.Dark = dark; foreach (var x in Mascot.Wears) sheet.Children.Add(new GermuShow("glad", 190, x, .6)); } snap(new Window { Content = sheet }, 760, Path.Combine(dir, "care-wears.png")); GermuShow.Dark = null;
        var looks = new WrapPanel { Background = UI.Black }; foreach (int l in new[] { 3, 5, 7, 10 }) { Bond.Pretend = l; foreach (Mood m in Enum.GetValues(typeof(Mood))) looks.Children.Add(new Image { Source = Mascot.Get(m, 0), Width = 80, Height = 66, Margin = new Thickness(4) }); } snap(new Window { Content = looks }, 11 * 88, Path.Combine(dir, "care-looks.png"));
        Bond.Pretend = 5; snap(new RecapPanel(), 400, Path.Combine(dir, "recap.png")); Diary.Demo = Week.Sample(DateTime.Today.AddDays((7 - (int)DateTime.Today.DayOfWeek) % 7)); snap(new WeekPanel(), 400, Path.Combine(dir, "care-week.png"));
        var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (double t in new[] { .1, .2, .3, .4, .55, 2 }) { var p = new WeekPanel(); p.At(t); var c = (FrameworkElement)p.Content; p.Content = null; c.Width = 400; row.Children.Add(c); } snap(new Window { Content = row }, 6 * 412, Path.Combine(dir, "care-week-strip.png"));
        Diary.Demo = new Dictionary<string, Diary.Day>(); snap(new WeekPanel(), 400, Path.Combine(dir, "care-week-empty.png")); Diary.Demo = null; Bond.Pretend = 0;
    }
}
