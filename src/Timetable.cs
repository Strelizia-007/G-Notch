using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Your classes, one line each, kept in data\timetable.txt just as you typed them. The notch gets them through Meetings, like the calendar.
static class Timetable
{
    public class Lesson { public bool[] Days = new bool[7]; public TimeSpan From, To; public string Name = "", Room = "", Line = "", Wrong; }   // Wrong: why the line can't be read
    static readonly string File_ = Path.Combine(Settings.DataDir, "timetable.txt"); static string text; static List<Lesson> all; internal static List<Meetings.Event> Pretend;
    public static string Text { get { if (text == null) { try { text = Settings.Text(File_); } catch (Exception e) { App.Log("timetable: " + e.Message); return ""; } all = Parse(text); } return text; } }
    public static List<Lesson> All { get { return Text.Length == 0 ? new List<Lesson>() : all; } }
    public static bool Busy { get { return Text.Length == 0 && text == null; } }   // there is a file, but it can't be read now
    public static void Keep(string s) { text = s; all = Parse(s); try { Settings.Write(File_, s); } catch (Exception e) { App.Log("timetable: " + e.Message); Osd.Show("\uE783", "Could not save the timetable", -1); } }

    const string Day = "(mon(?:day)?|tue(?:s|sday)?|wed(?:s|nesday)?|thu(?:r|rs|rsday)?|fri(?:day)?|sat(?:urday)?|sun(?:day)?)", Clock = @"(\d{1,2})(?:[:.](\d{2}))?\s*([ap]m)?";
    static readonly Regex days = new Regex("^" + Day + @"(?:\s*[-\u2013]\s*" + Day + @")?(?:\s*(?:,|/|&|\band\b)\s*|\s+|(?=\d))", RegexOptions.IgnoreCase), times = new Regex("^" + Clock + @"\s*(?:-|\u2013|to)\s*" + Clock + @"(?![\d:.])\s*,?\s*(.*)$", RegexOptions.IgnoreCase);
    static int Number(string s) { return Array.IndexOf(new[] { "sun", "mon", "tue", "wed", "thu", "fri", "sat" }, s.Substring(0, 3).ToLowerInvariant()); }
    internal static List<Lesson> Parse(string s) { return s.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Select(Read).ToList(); }
    internal static Lesson Read(string line)
    {
        var l = new Lesson { Line = line }; string s = line; bool any = false; Func<string, Lesson> no = why => { l.Wrong = why; return l; };
        for (var d = days.Match(s); d.Success; d = days.Match(s)) { any = true; int a = Number(d.Groups[1].Value), b = d.Groups[2].Success ? Number(d.Groups[2].Value) : a; for (l.Days[a] = true; a != b; ) l.Days[a = (a + 1) % 7] = true; s = s.Substring(d.Length); }
        if (!any) return no("start with a day, like Mon"); var t = times.Match(s); if (!t.Success) return no("needs a time, like 9:00-10:00");
        string m1 = t.Groups[3].Value.ToLowerInvariant(), m2 = t.Groups[6].Value.ToLowerInvariant(); TimeSpan from, to; if (!At(t, 4, m2, out to)) return no("that time doesn't exist");
        if (!At(t, 1, m1.Length > 0 ? m1 : m2, out from)) return no("that time doesn't exist");
        if (m1.Length == 0 && m2 == "pm" && from >= to) At(t, 1, "am", out from);   // 11-1 pm
        if (m1.Length + m2.Length == 0 && from.Hours < 6) return no("that is at night. Write pm, or 13:00");
        if (from >= to) return no("ends before it starts"); l.From = from; l.To = to;
        string rest = t.Groups[7].Value.Trim(); int cut = rest.LastIndexOf(','); l.Name = (cut < 0 ? rest : rest.Substring(0, cut)).Trim(); l.Room = cut < 0 ? "" : rest.Substring(cut + 1).Trim(); return l.Name.Length == 0 ? no("needs a name") : l;
    }
    static bool At(Match t, int i, string half, out TimeSpan at)
    {
        int h = int.Parse(t.Groups[i].Value), m = t.Groups[i + 1].Success ? int.Parse(t.Groups[i + 1].Value) : 0; bool ok = m < 60 && (half.Length == 0 ? h < 24 : h >= 1 && h <= 12); if (half.Length > 0) h = h % 12 + (half == "pm" ? 12 : 0); at = new TimeSpan(h, m, 0); return ok;
    }

    internal static List<Lesson> On(IEnumerable<Lesson> l, DateTime day) { return l.Where(x => x.Wrong == null && x.Days[(int)day.DayOfWeek]).OrderBy(x => x.From).ToList(); }
    public static List<Lesson> Today { get { return On(All, DateTime.Today); } }
    public static IEnumerable<Meetings.Event> Events(DateTime now) { if (Pretend != null) return Pretend; return new[] { now.Date, now.Date.AddDays(1) }.SelectMany(d => On(All, d).Select(x => new Meetings.Event { Title = x.Name, Room = x.Room, Start = d + x.From, End = d + x.To })); }
    internal static string Hours(Lesson l) { return l.From.ToString(@"h\:mm") + "\u2013" + l.To.ToString(@"h\:mm"); }
    static string Short(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1).TrimEnd() + "\u2026"; }
    // what the closed notch says; a running class has only its name, the line beside it says the rest
    internal static string Says(Meetings.Event c, DateTime now) { double min = (c.Start - now).TotalMinutes; return Short(c.Title, 24) + (min <= 0 ? "" : " in " + Math.Ceiling(min) + " min" + (c.Room.Length > 0 ? ", " + Short(c.Room, 16) : "")); }
    public static string State { get { if (All.Count == 0) return "Add your classes"; var now = DateTime.Now.TimeOfDay; var l = Today; var c = l.FirstOrDefault(x => x.To > now); return l.Count == 0 ? "No classes today" : c == null ? "Done for today" : Short(c.Name, 12) + (c.From <= now ? " now" : " at " + c.From.ToString(@"h\:mm")); } }

    public static IEnumerable<Orders.Order> Say(string low)
    {
        if (low.Length < 4 || !new[] { "class", "classes", "timetable" }.Any(w => w.StartsWith(low))) yield break; Action open = () => App.Open(new TimetablePanel());
        yield return new Orders.Order { Glyph = "\uE7BE", Text = "Timetable", Kind = State, Act = open }; foreach (var l in Today.Take(5)) yield return new Orders.Order { Glyph = "\uE823", Text = l.Name + (l.Room.Length > 0 ? ", " + l.Room : ""), Kind = Hours(l), Act = open };
    }

    internal static void Sample(string s) { text = s; all = Parse(s); }   // for pictures: not kept
    internal static void Try(string what)   // class soon | on | off
    {
        var now = DateTime.Now; Pretend = what == "off" ? null : new List<Meetings.Event> { new Meetings.Event { Title = "Physics", Room = "room 12", Start = now.AddMinutes(what == "soon" ? 9.9 : -25), End = now.AddMinutes(35) } };
    }

    internal static void Test(Action<string, bool> check)
    {
        Func<string, string> r = s => { var l = Read(s); return l.Wrong != null ? "no" : string.Concat(l.Days.Select((d, i) => d ? i.ToString() : "")) + " " + Hours(l).Replace('\u2013', '-') + " " + l.Name + "|" + l.Room; };
        check("timetable: days, times, name and room", r("Mon Wed 9:00-10:00 Physics, room 12") == "13 9:00-10:00 Physics|room 12" && r("tuesday, thu and Sat 14.30 \u2013 16 Art") == "246 14:30-16:00 Art|" && r("Fri-Mon 8-9 A, b, c") == "0156 8:00-9:00 A, b|c");
        check("timetable: 12 hour times", r("Mon 9-10:30 am X") == "1 9:00-10:30 X|" && r("Mon 1:15-2 pm X") == "1 13:15-14:00 X|" && r("Mon 11-1pm X") == "1 11:00-13:00 X|" && r("Mon 12pm to 1pm X") == "1 12:00-13:00 X|" && r("Mon 11am-12pm X") == "1 11:00-12:00 X|");
        check("timetable: what it can't read is marked and kept", new[] { "Physics", "Mon Physics", "Mon 9 Physics", "Mon 25-26 X", "Mon 9:70-10 X", "Mon 13pm-2pm X", "Mon 9-10", "Mon 23:00-1:00 X", "Mon 11pm-1am X", "Mon 10-10 X", "Mon 1:00-2:00 X", "Mon 9-100 X" }.All(s => r(s) == "no") && Parse("Mon 9-10 A\r\n\r\nhello").Count == 2);
        var day = new DateTime(2026, 12, 21); var two = Parse("Mon 9:30-11:00 B\nMon 9:00-10:00 A, r"); check("timetable: today's classes in order, overlaps both there", string.Join("", On(two, day).Select(x => x.Name)) == "AB" && On(two, day.AddDays(1)).Count == 0);
        var ev = On(two, day).Select(x => new Meetings.Event { Title = x.Name, Room = x.Room, Start = day + x.From, End = day + x.To }).ToList(); ev.Add(new Meetings.Event { Title = "M", Start = day.AddHours(12) });
        Func<int, int, string> at = (h, m) => { var e = Meetings.Pick(ev, day.AddHours(h).AddMinutes(m)); return e == null ? "" : e.Title; };
        check("timetable: one path with the calendar, soon before running, the later of two", at(8, 49) == "M" && at(8, 50) == "A" && at(9, 10) == "A" && at(9, 20) == "B" && at(9, 45) == "B" && at(10, 59) == "B" && at(11, 0) == "M" && at(12, 4) == "M" && at(12, 6) == "");
        check("timetable: words in the notch", Says(ev[0], day.AddHours(8.9)) == "A in 6 min, r" && Says(ev[0], day.AddHours(9)) == "A");
    }
}

class TimetablePanel : DropPanel
{
    public TimetablePanel() : base(440)
    {
        Body.Children.Add(Kit.Title("Classes today")); var now = new StackPanel { Margin = new Thickness(0, 0, 0, 12) }; Body.Children.Add(now);
        var hint = UI.Text("One class a line. For example: Mon Wed 9:00-10:00 Physics, room 12", 11.5, UI.Grey, FontWeights.Normal); hint.Margin = new Thickness(2, 0, 0, 6); Body.Children.Add(hint);
        var box = Kit.Input("Your classes. They save as you type"); box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.Height = 170; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; box.Text = Timetable.Text; if (Timetable.Busy) { box.IsReadOnly = true; hint.Text = "Your classes can't be read right now. Close this and open it again."; } Body.Children.Add(box);
        var odd = new StackPanel { Margin = new Thickness(2, 8, 2, 0) }; Body.Children.Add(odd); bool changed = false;
        Action paint = () =>
        {
            now.Children.Clear(); odd.Children.Clear(); var at = DateTime.Now.TimeOfDay; var l = Timetable.Today; if (l.Count == 0) { var none = UI.Text(Timetable.All.Count == 0 ? "No classes yet" : "None today", 13, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(2, 0, 0, 0); now.Children.Add(none); }
            foreach (var x in l)
            {
                bool on = x.From <= at && x.To > at; Brush ink = x.To <= at ? UI.Grey : on ? UI.Accent : UI.White; var row = new DockPanel { Margin = new Thickness(2, 4, 2, 4) }; var t = UI.Text(Timetable.Hours(x), 13, ink, FontWeights.Normal); t.Width = 104; row.Children.Add(t);
                if (x.Room.Length > 0) { var where = UI.Text(x.Room, 12.5, UI.Grey, FontWeights.Normal); where.MaxWidth = 120; where.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel.SetDock(where, System.Windows.Controls.Dock.Right); row.Children.Add(where); } var n = UI.Text(x.Name, 13, ink, FontWeights.SemiBold); n.TextTrimming = TextTrimming.CharacterEllipsis; row.Children.Add(n); now.Children.Add(row);
            }
            foreach (var x in Timetable.All.Where(x => x.Wrong != null)) { var t = UI.Text("Not read: \u201C" + x.Line + "\u201D " + x.Wrong, 12, UI.B(0xFFFFB454), FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 4); odd.Children.Add(t); }
        }; paint();
        Action keep = () => { if (!changed) return; changed = false; Timetable.Keep(box.Text); }; var save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; save.Tick += (s, e) => { save.Stop(); keep(); paint(); };
        box.TextChanged += (s, e) => { changed = true; save.Stop(); save.Start(); }; Closed += (s, e) => { save.Stop(); keep(); }; Loaded += (s, e) => { box.Focus(); box.CaretIndex = box.Text.Length; };
    }
}

// The bell beside the class: pushed once, it swings out like a real one.
class Bell
{
    readonly RotateTransform turn = new RotateTransform(); readonly SpringRun run; double x, v;
    public Bell(TextBlock glyph) { glyph.RenderTransformOrigin = new Point(.5, .1); glyph.RenderTransform = turn; run = new SpringRun(Step); }
    public void Ring() { if (!Motions.Any) return; v += 520; run.Go(); }
    bool Step(double time) { for (; time > 0; time -= .004) Notch.Step(ref x, ref v, 0, Math.Min(.004, time), 320, 4.6); bool more = Math.Abs(x) > .3 || Math.Abs(v) > 4; if (!more) x = v = 0; turn.Angle = x; return more; }
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 8 };
        foreach (int ms in new[] { 0, 50, 110, 180, 260, 340, 520, 1500 }) { var g = UI.Glyph("\uEA8F", 40, UI.Accent); var b = new Bell(g); b.v = 520; for (int i = 0; i < ms; i += 4) b.Step(.004); all.Children.Add(new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(18), Margin = new Thickness(3), Height = 84, Child = g }); } return new Window { Content = all };
    }
}

partial class Notch
{
    Bell bell; GlassTube classLine; int classAt = -1; string rung = "";
    // the next meeting: a countdown from 30 minutes before, a card one minute before. A class: its name and room from 10 minutes before, then a line that fills while it runs
    internal bool Meet(DateTime now)
    {
        string mt = "", glyph = "\uE787"; int part = -1; var m = Settings.Bool("meet.on", true) ? Meetings.Next : null;
        if (m != null)
        {
            double mins = (m.Start - now).TotalMinutes; string key = m.Title + m.Start.Ticks;
            if (m.Class)
            {
                mt = Timetable.Says(m, now); glyph = mins > 0 ? "\uEA8F" : "\uE7BE"; if (mins <= 0) part = (int)(44 * -mins / (m.End - m.Start).TotalMinutes);
                if (mins > 0 && rung != key) { rung = key; if (bell == null) bell = new Bell(meetGlyph); bell.Ring(); }
            }
            else if (mins <= 30 && mins > -5) mt = mins <= 0 ? "Now" : Math.Ceiling(mins) + " min";
            if (mins <= 1 && mins > -2 && meetNoted != key) { meetNoted = key; Notify.Own("germu.meet", m.Title, (mins > 0 ? "Starts in a minute" : "Starting now") + (m.Room.Length > 0 ? ", " + m.Room : ""), Meetings.Join(m)); }
        }
        bool lay = meetText.Text.Length != mt.Length; if (meetText.Text != mt) meetText.Text = mt; if (meetGlyph.Text != glyph) meetGlyph.Text = glyph;
        if (part >= 0 && classLine == null) { classLine = new GlassTube(46, 6, fgA) { Margin = new Thickness(7, 1, 0, 0) }; meetBox.Children.Add(classLine); }
        if (part != classAt) { classAt = part; if (part >= 0) classLine.To(part / 44.0); }   // only when it is a pixel further, so nothing moves in between
        if (classLine != null) lay |= Show(classLine, part >= 0); return lay | Show(meetBox, mt.Length > 0);
    }
}
