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
using System.Windows.Threading;

// Your own events, on this PC only (data\events.txt). They count for the notch's "next meeting" like those of a calendar link, and a card comes ten minutes before.
static class Agenda
{
    public enum Again { No, Daily, Weekly, Monthly, Yearly }
    public class Event
    {
        public string Title; public DateTime At; public bool AllDay; public Again Every;
        public bool On(DateTime day)
        {
            day = day.Date; var d = At.Date; if (day < d) return false; if (day == d) return true;
            switch (Every) { case Again.Daily: return true; case Again.Weekly: return day.DayOfWeek == d.DayOfWeek; case Again.Monthly: return day.Day == Math.Min(d.Day, DateTime.DaysInMonth(day.Year, day.Month)); case Again.Yearly: return day.Month == d.Month && day.Day == Math.Min(d.Day, DateTime.DaysInMonth(day.Year, day.Month)); } return false;
        }
        public string Link { get { return Meetings.LinkIn(Title); } } public string Name { get { string l = Link; if (l == null) return Title; string s = Tidy(Title.Replace(l, "")); return s.Length > 0 ? s : "Meeting"; } }   // a meeting's address may stand in the title
        public string Clock { get { return AllDay ? "All day" : At.ToString("t"); } }
    }
    static readonly string File_ = Path.Combine(Settings.DataDir, "events.txt"); static List<Event> all; public static event Action Changed;
    public static List<Event> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(e => e != null).ToList()); } }
    internal static string Write(Event e) { return e.At.ToString(e.AllDay ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\t" + (int)e.Every + "\t" + Regex.Replace(e.Title, @"[\t\r\n]", " "); }
    internal static Event Read(string line) { var p = line.Split(new[] { '\t' }, 3); DateTime d; int n; if (p.Length != 3 || !int.TryParse(p[1], out n) || n < 0 || n > 4 || !DateTime.TryParseExact(p[0], new[] { "yyyy-MM-dd", "yyyy-MM-dd HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null; return new Event { At = d, AllDay = p[0].Length == 10, Every = (Again)n, Title = p[2] }; }
    static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    public static void Add(Event e) { All.Add(e); Save(); }
    public static void Remove(Event e) { All.Remove(e); Save(); }
    public static int Import(IEnumerable<Meetings.Event> l) { int n = 0; foreach (var m in l.Where(m => !All.Any(e => e.At == m.Start && e.Name == m.Title)).Take(1000).ToList()) { All.Add(new Event { At = m.Start, Title = m.Title + (m.Link != null ? " " + m.Link : "") }); n++; } if (n > 0) Save(); return n; }

    // "Dentist tomorrow 15:30", "Team call every monday 10 am", "Mum's birthday 3 may yearly". Without a day it is the one given.
    internal static Event Parse(string s, DateTime day, DateTime today, bool dayFirst)
    {
        var e = new Event { At = day.Date, AllDay = true }; s = Regex.Replace(s.Trim(), @"\s+", " "); TimeSpan at;
        var m = Regex.Match(s, @"(?:\b(?:at|@)\s*)?\b(?:(\d{1,2})[:.](\d\d)\s*(am|pm)?|(\d{1,2})()\s*(am|pm))\b", RegexOptions.IgnoreCase); bool a = m.Groups[1].Success;
        if (m.Success && Zones.Hour(m.Groups[a ? 1 : 4].Value, m.Groups[a ? 2 : 5].Value, m.Groups[a ? 3 : 6].Value.ToLowerInvariant(), out at)) { e.AllDay = false; e.At = day.Date + at; s = Tidy(s.Remove(m.Index, m.Length)); }
        m = Regex.Match(s, @"\b(?:every (day|week|month|year)|(daily|weekly|monthly|yearly)|every (sun|mon|tue|wed|thu|fri|sat)[a-z]*)\b", RegexOptions.IgnoreCase); string left = null;
        if (m.Success) { string w = (m.Groups[1].Value + m.Groups[2].Value).ToLowerInvariant(); e.Every = m.Groups[3].Success || w.StartsWith("week") ? Again.Weekly : w.StartsWith("da") ? Again.Daily : w.StartsWith("month") ? Again.Monthly : Again.Yearly; left = m.Groups[3].Success ? m.Groups[3].Value : null; s = Tidy(s.Remove(m.Index, m.Length)); }
        if (left != null) { DateTime d; if (BigDays.Date(left, today.AddDays(-1), dayFirst, out d)) e.At = d + e.At.TimeOfDay; }
        else { var w = s.Split(' '); for (int i = 1; i < w.Length; i++) { DateTime d; string rest = string.Join(" ", w.Skip(i)); if (rest.StartsWith("on ", StringComparison.OrdinalIgnoreCase)) rest = rest.Substring(3); if (!BigDays.Date(rest, today, dayFirst, out d)) continue; e.At = d + e.At.TimeOfDay; s = string.Join(" ", w.Take(i)); break; } }
        s = Regex.Replace(s, @"\s+(on|at)$", "", RegexOptions.IgnoreCase).Trim(); if (s.Length == 0) return null; e.Title = char.ToUpper(s[0]) + (s.Length > 300 ? s.Substring(1, 299) : s.Substring(1)); return e;
    }
    static string Tidy(string s) { return Regex.Replace(s, @"\s+", " ").Trim(' ', ','); }
    public static Event Parse(string s, DateTime day) { return Parse(s, day, DateTime.Today, BigDays.DayFirst); }
    public static string Says(Event e) { return (e.Every == Again.Daily ? "every day" : e.Every == Again.Weekly ? "every " + e.At.ToString("dddd") : e.Every == Again.Monthly ? "every month on the " + e.At.Day + "." : e.Every == Again.Yearly ? "every year on " + e.At.ToString("d MMMM") : e.At.Date == DateTime.Today ? "today" : e.At.ToString("ddd, d MMMM")) + (e.AllDay ? "" : " at " + e.Clock); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, @"^(calendar|agenda|events?)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE787", Text = "Calendar", Kind = "Your events", Act = () => App.Open(new CalendarPanel()) };
        var m = Regex.Match(q, @"^event\s+(.+)$", RegexOptions.IgnoreCase); if (!m.Success) yield break; var e = Parse(m.Groups[1].Value, DateTime.Today); if (e != null) yield return new Orders.Order { Glyph = "\uE787", Text = "Add \u201C" + e.Title + "\u201D " + Says(e), Kind = "Calendar", Act = () => { Add(e); Osd.Show("\uE787", "In your calendar", -1); } };
    }

    // What there is on a day, from everywhere: your events, big days, classes and the calendar link. Kind: 0 yours, 1 big day, 2 others.
    public class Line { public string When, Title, Link; public TimeSpan Sort; public int Kind; public Event Mine; }
    public static List<Line> Of(DateTime day)
    {
        var l = All.Where(e => e.On(day)).Select(e => new Line { When = e.Clock, Title = e.Name, Link = e.Link, Sort = e.AllDay ? TimeSpan.FromSeconds(-1) : e.At.TimeOfDay, Mine = e }).ToList(); l.AddRange(BigDays.All.Where(d => d.On == day.Date).Select(d => new Line { When = "Big day", Title = d.Name, Sort = TimeSpan.FromSeconds(-2), Kind = 1 }));
        l.AddRange(Meetings.Of(day).Concat(Timetable.Events(day).Where(e => e.Start.Date == day.Date)).Select(e => new Line { When = e.Start.ToString("t"), Link = e.Link, Title = e.Title + (e.Room.Length > 0 ? ", " + e.Room : ""), Sort = e.Start.TimeOfDay, Kind = 2 })); return l.OrderBy(x => x.Sort).ToList();
    }
    public static IEnumerable<Meetings.Event> Soon(DateTime now) { return new[] { now.Date, now.Date.AddDays(1) }.SelectMany(d => All.Where(e => !e.AllDay && e.On(d)).Select(e => new Meetings.Event { Title = e.Name, Link = e.Link, Start = d + e.At.TimeOfDay })); }

    static DateTime last;
    public static void Start() { last = DateTime.Now; global::Notch.Second += () => { var now = DateTime.Now; if (now.Minute == last.Minute && now - last < TimeSpan.FromMinutes(1) && now >= last) return; var from = last; last = now; if (now > from) foreach (var e in Due(from, now)) Notify.Own("germu.event", e.Title, "At " + e.Start.ToString("t") + ", in 10 minutes", Meetings.Join(e)); }; }
    internal static List<Meetings.Event> Due(DateTime from, DateTime now) { return Soon(now).Where(e => e.Start.AddMinutes(-10) > from && e.Start.AddMinutes(-10) <= now && e.Start > now).ToList(); }
}

// One month as glass: the chosen day is a drop that glides to where you click, the months slide past.
class MonthView : Grid
{
    public DateTime Month, Chosen = DateTime.Today; public Action<DateTime> Picked; const double W = 50, H = 42; readonly Canvas stage = new Canvas { Width = 7 * W, Height = 6 * H, ClipToBounds = true }; readonly Border drop = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(13), Background = UI.Accent, IsHitTestVisible = false }; readonly TextBlock title = UI.Text("", 17, UI.White, FontWeights.SemiBold); Canvas page; readonly SpringRun run; readonly TranslateTransform at = new TranslateTransform(); readonly ScaleTransform size = new ScaleTransform(1, 1); double x, y, vx, vy, tx, ty;
    static int First { get { return (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; } }
    public MonthView()
    {
        Month = new DateTime(Chosen.Year, Chosen.Month, 1); drop.RenderTransformOrigin = new Point(.5, .5); drop.RenderTransform = new TransformGroup { Children = { size, at } }; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop();
        var head = new DockPanel { Margin = new Thickness(6, 0, 0, 8) }; var b = new StackPanel { Orientation = Orientation.Horizontal }; b.Children.Add(UI.IconButton("\uE76B", 12, () => Turn(-1), "Month before")); b.Children.Add(UI.IconButton("\uE787", 13, () => Go(DateTime.Today), "Today")); b.Children.Add(UI.IconButton("\uE76C", 12, () => Turn(1), "Next month")); DockPanel.SetDock(b, Dock.Right); head.Children.Add(b); title.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(title);
        var names = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Width = 7 * W, Margin = new Thickness(0, 0, 0, 2) }; var n = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames; for (int i = 0; i < 7; i++) { var t = UI.Text(n[(First + i) % 7], 11.5, UI.Grey, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; names.Children.Add(t); }
        Children.Add(new StackPanel { Children = { head, names, stage } }); stage.Children.Add(drop); Background = Brushes.Transparent; MouseWheel += (s, e) => { e.Handled = true; Turn(e.Delta < 0 ? 1 : -1); }; Fill(0); Move(false);
    }
    Point Place(DateTime d) { int i = (d - Month).Days + ((int)Month.DayOfWeek - First + 7) % 7; return new Point(i % 7 * W + (W - 36) / 2, i / 7 * H + 1); }
    public void Turn(int by) { if (Month.Year + by / 12 < 1901 || Month.Year > 2998) return; Month = Month.AddMonths(by); Fill(by); drop.Visibility = Chosen.Year == Month.Year && Chosen.Month == Month.Month ? Visibility.Visible : Visibility.Hidden; if (drop.Visibility == Visibility.Visible) Move(false); }
    public void Go(DateTime d) { Chosen = d.Date; var m = new DateTime(d.Year, d.Month, 1); int by = m.CompareTo(Month); Month = m; if (by != 0) Fill(by); else Ink(); drop.Visibility = Visibility.Visible; Move(by == 0); if (Picked != null) Picked(Chosen); }
    void Move(bool glide) { var p = Place(Chosen); tx = p.X; ty = p.Y; if (glide && Motions.Any) { run.Go(); return; } x = tx; y = ty; vx = vy = 0; at.X = x; at.Y = y; size.ScaleX = size.ScaleY = 1; }
    bool Step(double dt)
    {
        double k = 210, b = Motions.Brake(210, 19); vx += ((tx - x) * k - vx * b) * dt; vy += ((ty - y) * k - vy * b) * dt; x += vx * dt; y += vy * dt; bool more = Math.Abs(tx - x) + Math.Abs(ty - y) > .2 || Math.Abs(vx) + Math.Abs(vy) > 3; if (!more) { x = tx; y = ty; vx = vy = 0; }
        at.X = x; at.Y = y; double sx = Motions.Full ? Math.Min(.32, Math.Abs(vx) / 2600) : 0, sy = Motions.Full ? Math.Min(.32, Math.Abs(vy) / 2600) : 0; size.ScaleX = 1 + sx - sy * .5; size.ScaleY = 1 + sy - sx * .5; return more;
    }
    void Ink() { foreach (var c in page.Children.OfType<Border>()) { var d = (DateTime)c.Tag; var t = (TextBlock)((Grid)c.Child).Children[0]; bool on = d == Chosen; t.Foreground = on ? UI.OnAccent : d == DateTime.Today ? (Brush)UI.Accent : UI.White; t.FontWeight = on || d == DateTime.Today ? FontWeights.Bold : FontWeights.Normal; } }
    public void Fill(int way)
    {
        title.Text = Month.ToString("MMMM yyyy"); var old = page; page = new Canvas { Width = stage.Width, Height = stage.Height };
        for (int i = 0; i < DateTime.DaysInMonth(Month.Year, Month.Month); i++)
        {
            var d = Month.AddDays(i); var p = Place(d); var t = UI.Text(d.Day.ToString(), 14, UI.White, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 3);
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) }; foreach (var k in Agenda.Of(d).Select(l => l.Kind).Distinct().OrderBy(k => k)) dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, Margin = new Thickness(1, 0, 1, 0), Fill = k == 1 ? UI.B(0xFFFFC94D) : k == 0 ? UI.B(0xFF4CC2FF) : UI.B(0xB0A0A0A8) });
            var c = UI.Clickable(new Grid { Width = 36, Height = 36, Children = { t, dots } }, 13, () => Go(d), null); c.Tag = d; System.Windows.Automation.AutomationProperties.SetName(c, d.ToString("D")); Canvas.SetLeft(c, p.X); Canvas.SetTop(c, p.Y); page.Children.Add(c);
        }
        stage.Children.Add(page); Ink(); if (old == null) return; if (way == 0 || !Motions.Any) { stage.Children.Remove(old); return; }
        Action<Canvas, double, double, Action> slide = (c, from, to, then) => { var m = new TranslateTransform(from, 0); c.RenderTransform = m; var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(380)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .28, EasingMode = EasingMode.EaseOut }) }; if (then != null) a.Completed += (s, e) => then(); m.BeginAnimation(TranslateTransform.XProperty, a); };
        old.IsHitTestVisible = false; slide(old, 0, -way * stage.Width, () => stage.Children.Remove(old)); old.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(240))); slide(page, way * stage.Width, 0, null);
    }
}

class CalendarPanel : DropPanel
{
    readonly MonthView month = new MonthView(); readonly StackPanel list = new StackPanel(); readonly TextBlock day = UI.Text("", 13, UI.Accent, FontWeights.SemiBold), says = UI.Text("", 11.5, UI.Grey, FontWeights.Normal);
    const string Hint = "Like: Dentist 15:30, Team call every monday 10:00";
    public CalendarPanel() : base(398)
    {
        Title = "Calendar"; ConfigWindow.ThinBars(this); Body.Children.Add(month); day.Margin = new Thickness(6, 12, 0, 6); Body.Children.Add(day); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 190, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var box = Kit.Input("New event"); box.Margin = new Thickness(0, 8, 0, 0); Body.Children.Add(box); says.Text = Hint; says.Margin = new Thickness(4, 5, 0, 0); says.TextTrimming = TextTrimming.CharacterEllipsis;
        var foot = new DockPanel(); var from = UI.Clickable(Small("Import .ics"), 9, Import, "Events from a calendar file"); DockPanel.SetDock(from, Dock.Right); foot.Children.Add(from); foot.Children.Add(says); Body.Children.Add(foot);
        box.TextChanged += (s, e) => { var x = Agenda.Parse(box.Text, month.Chosen); says.Text = x == null ? Hint : "Enter adds it " + Agenda.Says(x); }; box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var x = Agenda.Parse(box.Text, month.Chosen); if (x == null) return; box.Text = ""; Agenda.Add(x); month.Go(x.At.Date); };
        month.Picked = d => Fill(); Agenda.Changed += All; Closed += (s, e) => Agenda.Changed -= All; Fill();
    }
    static TextBlock Small(string s) { var t = UI.Text(s, 11.5, UI.Grey, FontWeights.SemiBold); t.Margin = new Thickness(7, 5, 7, 4); return t; }
    void All() { month.Fill(0); Fill(); }
    void Fill()
    {
        day.Text = month.Chosen == DateTime.Today ? "Today" : BigDays.When(month.Chosen); list.Children.Clear(); var l = Agenda.Of(month.Chosen); if (l.Count == 0) { var none = UI.Text("Nothing planned", 13, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(6, 0, 0, 2); list.Children.Add(none); } int i = 0;
        foreach (var x in l)
        {
            var row = new DockPanel { Margin = new Thickness(11, 8, 6, 8) }; if (x.Mine != null) { var e = x.Mine; var del = UI.IconButton("\uE711", 9, () => Agenda.Remove(e), e.Every == Agenda.Again.No ? "Delete" : "Delete, with all its days"); DockPanel.SetDock(del, Dock.Right); row.Children.Add(del); }
            if (x.Link != null) { string l_ = x.Link; var join = Kit.Pill("Join", () => { Close(); AppId.Launch(l_); }); join.Margin = new Thickness(6, 0, 2, 0); join.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(join, Dock.Right); row.Children.Add(join); }
            var bar = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = x.Kind == 1 ? UI.B(0xFFFFC94D) : x.Kind == 0 ? UI.B(0xFF4CC2FF) : UI.B(0xB0A0A0A8), Margin = new Thickness(0, 1, 10, 1) }; row.Children.Add(bar); var t = UI.Text(x.Title, 13.5, UI.White, FontWeights.SemiBold); t.TextTrimming = TextTrimming.CharacterEllipsis; row.Children.Add(new StackPanel { Children = { t, UI.Text(x.When + (x.Mine != null && x.Mine.Every != Agenda.Again.No ? " \u00B7 " + x.Mine.Every.ToString().ToLower() : ""), 11.5, UI.Grey, FontWeights.Normal) } });
            var card = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 6, 6), Child = row }; list.Children.Add(card); if (IsLoaded && Motions.Any) Mat.Pop(card, i++ * 35);
        }
    }
    void Import()
    {
        Close(); var t = new System.Threading.Thread(() => { try { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a calendar file", Filter = "Calendar (*.ics)|*.ics" }; if (d.ShowDialog() != true) return; var l = Meetings.ParseIcs(File.ReadAllText(d.FileName)); App.UI.BeginInvoke(new Action(() => { int n = Agenda.Import(l); Osd.Show("\uE787", n == 0 ? "No new events in it" : n + (n == 1 ? " event added" : " events added"), -1); })); } catch (Exception e) { App.Log("calendar file: " + e.Message); } }); t.SetApartmentState(System.Threading.ApartmentState.STA); t.IsBackground = true; t.Start();
    }
}
