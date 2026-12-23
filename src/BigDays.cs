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

// Days you look forward to (or have to be ready for), counted down. Saved in data\days.txt: date, tab, name.
static class BigDays
{
    public class Day { public DateTime On; public string Name; }
    static readonly string File_ = Path.Combine(Settings.DataDir, "days.txt"); static List<Day> all;
    public static List<Day> All { get { if (all == null) all = Settings.Lines(File_).Select(Read).Where(d => d != null).ToList(); return all; } }
    internal static Day Read(string line) { var p = line.Split(new[] { '\t' }, 2); DateTime d; return p.Length == 2 && p[1].Length > 0 && DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? new Day { On = d, Name = p[1] } : null; }
    internal static string Write(Day d) { return d.On.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + d.Name.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
    static void Save() { Settings.Write(File_, All.Select(Write)); }
    public static void Add(string name, DateTime on) { if (Has(name, on)) return; All.Add(new Day { Name = name, On = on }); Save(); }
    public static void Remove(Day d) { All.Remove(d); Save(); Planner.Drop(d); }
    public static bool Has(string name, DateTime on) { return All.Any(d => d.On == on && string.Equals(d.Name, name, StringComparison.CurrentCultureIgnoreCase)); }

    public static string In(int days) { return days == 0 ? "today" : days == 1 ? "tomorrow" : days == -1 ? "yesterday" : days > 0 ? "in " + days + " days" : -days + " days ago"; }
    public static string When(DateTime d) { return d.ToString(d.Year == DateTime.Today.Year ? "dddd, d MMMM" : "dddd, d MMMM yyyy"); }
    // the nearest one within 30 days, "Exam in 12 days", or ""
    public static string Line { get { return Nearest(All, DateTime.Today); } }
    internal static void Pretend(string name) { all = name == null ? null : new List<Day> { new Day { Name = name, On = DateTime.Today.AddDays(12) } }; }   // for pictures: not kept
    public static string Next { get { var d = All.Where(x => x.On >= DateTime.Today).OrderBy(x => x.On).FirstOrDefault(); return d == null ? "" : In((d.On - DateTime.Today).Days); } }
    internal static string Nearest(IEnumerable<Day> l, DateTime today) { var d = l.Where(x => x.On >= today && (x.On - today).Days <= 30).OrderBy(x => x.On).FirstOrDefault(); return d == null ? "" : d.Name + " " + In((d.On - today).Days); }

    static readonly string[] Months = { "january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december" }, Week = { "sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday" };
    internal static bool DayFirst { get { string p = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern; return p.IndexOf('d') < p.IndexOf('M'); } }

    // "14 march", "March 14th, 2027", "14/3", "2027-03-14", "tomorrow", "friday", "in 3 weeks". Without a year it is the next one.
    internal static bool Date(string s, DateTime today, bool dayFirst, out DateTime d)
    {
        d = today; s = Regex.Replace(s.Trim().ToLowerInvariant().TrimEnd('?', '.', '!').Replace(',', ' '), @"\s+", " ").Trim(); if (s.StartsWith("the ")) s = s.Substring(4);
        if (s == "today") return true; if (s == "tomorrow") { d = today.AddDays(1); return true; }
        var m = Regex.Match(s, @"^in (\d{1,4}) (day|week)s?$"); if (m.Success) { d = today.AddDays(int.Parse(m.Groups[1].Value) * (m.Groups[2].Value == "week" ? 7 : 1)); return true; }
        m = Regex.Match(s, @"^(?:next )?([a-z]+)\b\.? ?(.*)$"); int w = m.Success ? Name(Week, m.Groups[1].Value) : -1;
        if (w >= 0) { if (m.Groups[2].Length > 0) return Date(m.Groups[2].Value, today, dayFirst, out d); d = today.AddDays((w - (int)today.DayOfWeek + 6) % 7 + 1); return true; }   // "sunday 14 march": the date counts
        m = Regex.Match(s, @"^(\d{4})-(\d{1,2})-(\d{1,2})$"); if (m.Success) return Make(N(m, 1), N(m, 2), N(m, 3), today, out d);
        m = Regex.Match(s, @"^(\d{1,2})(?:st|nd|rd|th)? (?:of )?([a-z]+)\.?(?: (\d{4}))?$"); if (m.Success) return Make(N(m, 3), Name(Months, m.Groups[2].Value) + 1, N(m, 1), today, out d);
        m = Regex.Match(s, @"^([a-z]+)\.? (\d{1,2})(?:st|nd|rd|th)?(?: (\d{4}))?$"); if (m.Success) return Make(N(m, 3), Name(Months, m.Groups[1].Value) + 1, N(m, 2), today, out d);
        m = Regex.Match(s, @"^(\d{1,2})([/.-])(\d{1,2})(?:\2(\d{4}|\d{2}))?$"); if (!m.Success || m.Groups[2].Value == "." && !m.Groups[4].Success) return false;   // "1.5" is a number
        int a = N(m, 1), b = N(m, 3), y = N(m, 4); if (m.Groups[4].Length == 2) y += 2000; if (b > 12) dayFirst = false; else if (a > 12) dayFirst = true; return Make(y, dayFirst ? b : a, dayFirst ? a : b, today, out d);
    }
    static int N(Match m, int g) { return m.Groups[g].Success ? int.Parse(m.Groups[g].Value) : 0; }
    static int Name(string[] of, string s) { return s.Length < 3 ? -1 : Array.FindIndex(of, x => x.StartsWith(s)); }
    static bool Make(int y, int m, int day, DateTime today, out DateTime d)
    {
        d = today; if (m < 1 || m > 12 || day < 1) return false;
        if (y > 0) { if (day > DateTime.DaysInMonth(y, m)) return false; d = new DateTime(y, m, day); return true; }
        for (y = today.Year; y <= today.Year + 8; y++) if (day <= DateTime.DaysInMonth(y, m)) { d = new DateTime(y, m, day); if (d >= today) return true; }   // 29 February: the next leap year
        return false;
    }

    // "exam on 14 march": name and day. "days until 25 december", "25 december": a day without a name.
    internal static bool Ask(string q, DateTime today, bool dayFirst, out string name, out DateTime on)
    {
        name = ""; on = today; q = q.Trim(); if (Regex.IsMatch(q, @"^(task|todo|remind|note|define)\b", RegexOptions.IgnoreCase)) return false;
        var m = Regex.Match(q, @"^(?:how many days|how long|days|countdown)\s+(?:until|till|til|to)\s+(.+)$", RegexOptions.IgnoreCase); string rest = m.Success ? m.Groups[1].Value : q;
        if ((m.Success || Regex.IsMatch(q, @"\d.*[a-z]{3}|[a-z]{3}.*\d", RegexOptions.IgnoreCase) && !Regex.IsMatch(q, @"^in\s", RegexOptions.IgnoreCase)) && Date(rest, today, dayFirst, out on)) return on >= today;
        var n = Regex.Match(rest, @"^(.+)\s+on\s+(.+)$", RegexOptions.IgnoreCase); if (!n.Success || !Date(n.Groups[2].Value, today, dayFirst, out on) || on < today) return false;
        name = Regex.Replace(n.Groups[1].Value, @"\s+is$", "", RegexOptions.IgnoreCase).Trim(); if (name.Length > 60) name = name.Substring(0, 60).Trim(); if (name.Length > 0) name = char.ToUpper(name[0]) + name.Substring(1); return name.Length > 0;
    }
    public static bool Ask(string q, out string name, out DateTime on) { return Ask(q, DateTime.Today, DayFirst, out name, out on); }

    public static IEnumerable<Orders.Order> Read(string q, string low)
    {
        string name; DateTime on; var until = Regex.Match(low, @"^(?:how many days|how long|days|countdown)\s+(?:until|till|til|to)\s+(.{2,})$");
        if (Ask(q, out name, out on))
        {
            string in_ = In((on - DateTime.Today).Days); DateTime d = on; string n = name; bool kept = n.Length > 0 && Has(n, d);
            yield return new Orders.Order { Glyph = "\uE787", Text = n.Length > 0 ? n + " " + in_ + ", " + When(d) : When(d) + " is " + in_, Kind = kept ? "Kept" : n.Length > 0 ? "Enter keeps it" : "Enter to name and keep it", Act = () => { if (n.Length == 0 || kept) App.Open(new DaysPanel(n.Length == 0 ? " on " + d.ToString("d MMMM yyyy", CultureInfo.InvariantCulture) : "")); else { Add(n, d); Osd.Show("\uE787", n + " " + in_, -1); } } };
        }
        else if (until.Success) foreach (var d in All.Where(x => x.On >= DateTime.Today && x.Name.IndexOf(until.Groups[1].Value, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(x => x.On).Take(2))
            yield return new Orders.Order { Glyph = "\uE787", Text = d.Name + " " + In((d.On - DateTime.Today).Days) + ", " + When(d.On), Kind = "Big days", Act = () => App.Open(new DaysPanel("")) };
    }

    // on the day itself, once, from seven in the morning
    static string told; internal static void Again() { told = null; }   // for tests
    internal static void Look(DateTime at)
    {
        string today = ScreenTime.Key(at); if (told == today || at.Hour < 7) return; var l = All.Where(d => d.On == at.Date).ToList(); if (l.Count == 0) return;   // one added later today may still show
        if (Settings.Get("days.last", "") == today) { told = today; return; } if (!Settings.Enabled || Native.IdleSeconds() > 60 || Native.ForegroundIsFullscreen()) return;
        told = today; Settings.Set("days.last", today); Notify.Show(() => new DayParty(38), "germu.day", "Today: " + string.Join(", ", l.Select(d => d.Name)), When(at.Date));
    }
}

class DaysPanel : DropPanel
{
    readonly GlideRows list = new GlideRows(350, 8); readonly TextBlock none = UI.Text("Nothing yet", 12, UI.Grey, FontWeights.Normal); readonly HashSet<BigDays.Day> ticked = new HashSet<BigDays.Day>();
    public DaysPanel(string start) : base(400)
    {
        const string Hint = "Write what and when: Exam on 14 March. Enter adds it.";
        Body.Children.Add(Kit.Title("Big days")); var says = UI.Text(Hint, 11.5, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(2, 0, 0, 6); Body.Children.Add(says);
        var box = Kit.Input("What and when"); box.Text = start; box.MaxLength = 100; Body.Children.Add(box); Body.Children.Add(new ScrollViewer { Margin = new Thickness(-1, 10, -6, 0), Content = new StackPanel { Children = { none, list } }, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        box.TextChanged += (s, e) => { string n; DateTime d; says.Text = BigDays.Ask(box.Text, out n, out d) ? BigDays.When(d) + ", " + BigDays.In((d - DateTime.Today).Days) : Hint; };
        box.KeyDown += (s, e) =>
        {
            if (e.Key != Key.Enter || box.Text.Trim().Length == 0) return; string n; DateTime d;
            if (!BigDays.Ask(box.Text, out n, out d)) says.Text = "That is no day to come. Try: Exam on 14 March"; else if (n.Length == 0) says.Text = "Write what it is first: Exam on " + d.ToString("d MMMM"); else { BigDays.Add(n, d); box.Text = ""; Fill(); }
        };
        Loaded += (s, e) => { box.Focus(); box.CaretIndex = 0; }; Fill(); list.Settle();
    }
    // the nearest one is the big one. A block ticks down when its day is first seen here
    void Fill()
    {
        var today = DateTime.Today; none.Visibility = BigDays.All.Count == 0 ? Visibility.Visible : Visibility.Collapsed; var next = BigDays.All.Where(d => d.On >= today).OrderBy(d => d.On).FirstOrDefault(); int i = 0;
        list.Fill(BigDays.All.OrderBy(d => d.On < today).ThenBy(d => Math.Abs((d.On - today).Days)).Select(d => (object)Tuple.Create(d, d == next)), k => { var x = (Tuple<BigDays.Day, bool>)k; return Row(x.Item1, x.Item2, i++); });
    }
    FrameworkElement Row(BigDays.Day day, bool big, int place)
    {
        int n = (day.On - DateTime.Today).Days; var row = new DockPanel { Margin = big ? new Thickness(14, 13, 8, 13) : new Thickness(11, 8, 8, 8) }; var del = UI.IconButton("\uE711", 9, () => { BigDays.Remove(day); Fill(); }, "Delete"); DockPanel.SetDock(del, System.Windows.Controls.Dock.Right); row.Children.Add(del); Action plan = () => { string open = string.Join("\r\n", Planner.Of(day).Where(t => !t.Done && t.Text != Planner.Repeat).Select(t => t.Text)); Close(); App.Open(new PlanPanel(day, open, true)); };
        if (n > 0 && !big) { var p = UI.IconButton("\uE70B", 11, plan, "Plan it"); DockPanel.SetDock(p, System.Windows.Controls.Dock.Right); row.Children.Add(p); }
        var block = new TearOff(big ? 76 : 40, n); DockPanel.SetDock(block, System.Windows.Controls.Dock.Left); row.Children.Add(block); if (ticked.Add(day) && n >= 0 && place < 5) { int many = n == 0 ? 1 : big ? 5 : 2; double wait = .16 + .07 * place; block.Loaded += (s, e) => { block.Play(many, wait); many = 0; }; }
        var name = UI.Text(day.Name, big ? 17 : 13, n < 0 ? UI.Grey : UI.White, FontWeights.SemiBold); if (big) { name.TextWrapping = TextWrapping.Wrap; name.MaxHeight = 48; } var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(big ? 17 : 13, 0, 4, 0), Children = { name } }; if (big) { var left = UI.Text(char.ToUpper(BigDays.In(n)[0]) + BigDays.In(n).Substring(1), 13, UI.Accent, FontWeights.SemiBold); left.Margin = new Thickness(0, 3, 0, 1); words.Children.Add(left); }
        words.Children.Add(UI.Text(BigDays.When(day.On) + (big ? "" : ", " + BigDays.In(n)), 11.5, UI.Grey, FontWeights.Normal)); row.Children.Add(words); if (big && n > 0) { int open = Planner.Of(day).Count(t => !t.Done && t.Text != Planner.Repeat); var p = Kit.Pill(open == 0 ? "Plan it" : open == 1 ? "1 topic to go" : open + " topics to go", plan); p.HorizontalAlignment = HorizontalAlignment.Left; p.Margin = new Thickness(-2, 8, 0, 0); words.Children.Add(p); }
        var due = Planner.Of(day).Where(t => Planner.Due(t, DateTime.Today)).ToList(); var topics = new StackPanel { Margin = new Thickness(14, 0, 14, due.Count > 0 ? 8 : 0) }; Action paint = null; paint = () => { topics.Children.Clear(); foreach (var t in due) { var task = t; topics.Children.Add(TodayPanel.TaskRow(t.Text, t.Done, () => { task.Done = !task.Done; Today.Save(); paint(); }, null)); } }; paint();
        return new GlassRow(new StackPanel { Children = { row, topics } }, big ? 20 : 15, true, null, null) { Cursor = null };
    }
}
