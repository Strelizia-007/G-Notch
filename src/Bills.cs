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
using System.Windows.Threading;

// What has to be paid again and again, and when: "bill netflix 199 on 5". In data\bills.txt. It only reminds; it pays nothing.
static class Bills
{
    public class Bill { public string Name = ""; public decimal Much; public DateTime From; public char Every = 'm'; public DateTime Paid = DateTime.MinValue; }   // From: a day it was or is due; Every: w, m or y; Paid: the last due day that is done
    static readonly string File_ = Path.Combine(Settings.DataDir, "bills.txt"); static List<Bill> all; public static event Action Changed; static DispatcherTimer look; internal const int Soon = 1;
    public static List<Bill> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(b => b != null).ToList()); } }
    const string F = "yyyy-MM-dd"; static string D(DateTime d) { return d.ToString(F, CultureInfo.InvariantCulture); } static bool D(string s, out DateTime d) { return DateTime.TryParseExact(s, F, CultureInfo.InvariantCulture, DateTimeStyles.None, out d); }
    internal static string Write(Bill b) { return D(b.From) + "\t" + b.Every + "\t" + (b.Paid == DateTime.MinValue ? "" : D(b.Paid)) + "\t" + b.Much.ToString(CultureInfo.InvariantCulture) + "\t" + Regex.Replace(b.Name, @"[\t\r\n]", " "); }
    internal static Bill Read(string s) { var p = s.Split(new[] { '\t' }, 5); DateTime f, d = DateTime.MinValue; decimal m; return p.Length == 5 && D(p[0], out f) && p[1].Length == 1 && "wmy".Contains(p[1]) && (p[2].Length == 0 || D(p[2], out d)) && decimal.TryParse(p[3], NumberStyles.Number, CultureInfo.InvariantCulture, out m) ? new Bill { From = f, Every = p[1][0], Paid = d, Much = m, Name = p[4] } : null; }
    static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    public static void Add(Bill b) { All.Add(b); Save(); } public static void Remove(Bill b) { All.Remove(b); Save(); }
    // the n-th time after the first; the 31st becomes the last day of a short month, and the 31st again after it
    static DateTime Nth(Bill b, int n) { return b.Every == 'w' ? b.From.AddDays(7 * n) : b.Every == 'y' ? b.From.AddYears(n) : b.From.AddMonths(n); }
    public static DateTime Due(Bill b) { int n = 0; while (n < 6000 && Nth(b, n) <= b.Paid) n++; return Nth(b, n); }
    public static double AMonth(Bill b) { return (double)b.Much * (b.Every == 'w' ? 52 / 12.0 : b.Every == 'y' ? 1 / 12.0 : 1); }
    // paid: it moves on to its next day, and what you paid is noted in your spending
    public static void Pay(Bill b) { if (!All.Contains(b)) return; b.Paid = Due(b); Save(); Money.Add(new Money.Entry { On = DateTime.Today, Much = b.Much, Kind = Money.Guess(b.Name), What = b.Name }); Osd.Show("\uE73E", b.Name + " paid", -1); }
    public static string When(DateTime d, DateTime today) { int n = (d - today).Days; return n == 0 ? "due today" : n == 1 ? "due tomorrow" : n < 0 ? "was due " + (n == -1 ? "yesterday" : -n + " days ago") : "in " + n + " days"; }

    // "netflix 199 on 5", "rent 8,000 on 1st", "insurance 5000 every year on 3 march", "maid 500 every week on friday"
    internal static Bill Parse(string s, DateTime today, bool dayFirst)
    {
        char every = 'm'; var m = Regex.Match(s, @"\b(?:every (week|month|year)|(weekly|monthly|yearly))\b", RegexOptions.IgnoreCase); if (m.Success) { every = char.ToLower((m.Groups[1].Value + m.Groups[2].Value)[0]); s = s.Remove(m.Index, m.Length); } s = Regex.Replace(s.Trim(), @"\s+", " ");
        DateTime from = today; m = Regex.Match(s, @" (?:on|from|due)(?: the)? (.+)$", RegexOptions.IgnoreCase); if (m.Success) { string w = m.Groups[1].Value; var n = Regex.Match(w, @"^(\d{1,2})(?:st|nd|rd|th)?$", RegexOptions.IgnoreCase); if (n.Success) { int d = int.Parse(n.Groups[1].Value); if (d < 1 || d > 31) return null; var first = new DateTime(today.Year, today.Month, 1); while (DateTime.DaysInMonth(first.Year, first.Month) < d || first.AddDays(d - 1) < today) first = first.AddMonths(1); from = first.AddDays(d - 1); } else if (!BigDays.Date(w, today, dayFirst, out from)) return null; s = s.Substring(0, m.Index); }
        var e = Money.Parse(s, today); return e == null || e.What.Length == 0 ? null : new Bill { Name = e.What, Much = e.Much, From = from, Every = every };
    }
    public static string State { get { var l = All.OrderBy(Due).FirstOrDefault(); return l == null ? "Nothing to pay" : l.Name + " " + When(Due(l), DateTime.Today); } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(bills?|subscriptions?|due)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE8C7", Text = "Bills and subscriptions", Kind = State, Act = () => App.Open(new BillsPanel()) };
        var m = Regex.Match(q, @"^(?:bill|subscription|subscribe)\s+(.+)$", RegexOptions.IgnoreCase); if (!m.Success) yield break; var b = Parse(m.Groups[1].Value, DateTime.Today, BigDays.DayFirst); if (b != null) yield return new Orders.Order { Emoji = Money.Looks[Money.Guess(b.Name)], Text = "Remember " + b.Name + ", " + Money.Says(b.Much) + ", " + Says(b), Kind = "Bill", Act = () => { Add(b); Osd.Show("\uE8C7", b.Name + " " + When(Due(b), DateTime.Today), -1); } };
    }
    public static string Says(Bill b) { return b.Every == 'w' ? "every " + b.From.ToString("dddd") : b.Every == 'y' ? "every " + b.From.ToString("d MMMM") : "each month on the " + b.From.Day; }
    // once a day, from nine o'clock, for all that is due by tomorrow or late by less than a week
    internal static List<Bill> Told(List<Bill> l, DateTime now, string last) { return now.Hour < 9 || last == D(now) ? new List<Bill>() : l.Where(b => { int n = (Due(b) - now.Date).Days; return n <= Soon && n > -7; }).OrderBy(Due).ToList(); }
    public static void Start() { look = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; look.Tick += (s, e) => { look.Interval = TimeSpan.FromMinutes(20); if (!Settings.Enabled || All.Count == 0) return; var l = Told(All, DateTime.Now, Settings.Get("bills.told", "")); if (l.Count == 0) return; Settings.Set("bills.told", D(DateTime.Today)); var one = l[0]; if (l.Count == 1) Notify.Own("bills", one.Name + ", " + Money.Says(one.Much), char.ToUpper(When(Due(one), DateTime.Today)[0]) + When(Due(one), DateTime.Today).Substring(1), Tuple.Create("I paid it", (Action)(() => Pay(one))), Tuple.Create("Show", (Action)(() => App.Open(new BillsPanel())))); else Notify.Own("bills", l.Count + " bills, " + Money.Says(l.Sum(b => b.Much)), string.Join(", ", l.Select(b => b.Name)), Tuple.Create("Show", (Action)(() => App.Open(new BillsPanel())))); }; look.Start(); }
}

class BillsPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly TextBlock sum = UI.Text("", 12.5, UI.Grey, FontWeights.SemiBold), says = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); const string hint = "Paid ones move on to their next day and are noted in your spending.";
    public BillsPanel() : base(450)
    {
        Title = "Bills and subscriptions"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; sum.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(sum, Dock.Right); head.Children.Add(sum); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var box = Kit.Input("Netflix 199 on 5, or insurance 5000 yearly on 3 march"); box.Margin = new Thickness(0, 8, 0, 0); Body.Children.Add(box); says.Text = hint; says.Margin = new Thickness(4, 6, 0, 0); Body.Children.Add(says); Func<Bills.Bill> read = () => Bills.Parse(box.Text, DateTime.Today, BigDays.DayFirst); box.TextChanged += (s, e) => { var b = read(); says.Text = b == null ? hint : "Enter adds " + b.Name + ", " + Money.Says(b.Much) + ", " + Bills.Says(b); }; box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var b = read(); if (b == null) return; box.Text = ""; Bills.Add(b); };
        Bills.Changed += Fill; Closed += (s, e) => Bills.Changed -= Fill; Loaded += (s, e) => box.Focus(); Fill();
    }
    void Fill()
    {
        list.Children.Clear(); var l = Bills.All.OrderBy(Bills.Due).ToList(); sum.Text = l.Count == 0 ? "" : Money.Says((decimal)Math.Round(l.Sum(b => Bills.AMonth(b)))) + " a month"; if (l.Count == 0) { var none = UI.Text("Nothing here yet. You hear about each one the day before.", 13, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(4, 4, 0, 6); list.Children.Add(none); } int i = 0;
        foreach (var x in l)
        {
            var b = x; var due = Bills.Due(b); int n = (due - DateTime.Today).Days; int k = Money.Guess(b.Name); var tone = n < 0 ? Color.FromRgb(0xF0, 0x5E, 0x58) : n <= 1 ? Color.FromRgb(0xF4, 0xA0, 0x3C) : Money.Tones[k]; var d = new DockPanel { Margin = new Thickness(11, 9, 7, 9) };
            // the ring fills as the day comes near
            double whole = b.Every == 'w' ? 7 : b.Every == 'y' ? 365 : 30; var ring = new Grid { Width = 46, Height = 46, Margin = new Thickness(0, 0, 12, 0) }; ring.Children.Add(new DueRing(Math.Max(.03, Math.Min(1, 1 - n / whole)), tone)); var pic = Emoji.Picture(Money.Looks[k], 20); pic.HorizontalAlignment = HorizontalAlignment.Center; pic.VerticalAlignment = VerticalAlignment.Center; ring.Children.Add(pic); d.Children.Add(ring);
            var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var much = UI.Text(Money.Says(b.Much), 14.5, UI.White, FontWeights.Bold); much.VerticalAlignment = VerticalAlignment.Center; much.Margin = new Thickness(0, 0, 8, 0); r.Children.Add(much); r.Children.Add(UI.IconButton("\uE73E", 12, () => Bills.Pay(b), "I paid it")); r.Children.Add(UI.IconButton("\uE711", 9, () => Bills.Remove(b), "Delete")); DockPanel.SetDock(r, Dock.Right); d.Children.Add(r);
            var name = UI.Text(b.Name, 14, UI.White, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, UI.Text(Bills.When(due, DateTime.Today) + " \u00B7 " + due.ToString("ddd, d MMM") + (b.Every == 'y' ? " \u00B7 yearly" : b.Every == 'w' ? " \u00B7 weekly" : ""), 11.5, n <= 1 ? Mat.S(tone) : UI.Grey, FontWeights.Normal) } }); var card = new Border { CornerRadius = new CornerRadius(17), Background = UI.Tile, Margin = new Thickness(0, 0, 6, 7), Child = d }; list.Children.Add(card); if (Motions.Any && !IsLoaded && i < 8) Mat.Pop(card, 40 + i * 45); i++;
        }
    }
    class DueRing : FrameworkElement
    {
        readonly double want; readonly Color c; double at, v;
        public DueRing(double want, Color c) { this.want = want; this.c = c; if (!Motions.Any) at = want; Loaded += (s, e) => { if (Motions.Any) new SpringRun(dt => { v += ((want - at) * 60 - v * 11) * dt; at += v * dt; InvalidateVisual(); return Math.Abs(want - at) + Math.Abs(v) > .002; }).Go(); }; }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth, r = w / 2 - 2.5, a = Math.Max(0, Math.Min(.9999, at)) * 2 * Math.PI; d.DrawEllipse(null, new Pen(Mat.S(Color.FromArgb(0x26, 255, 255, 255)), 3.6), new Point(w / 2, w / 2), r, r); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(w / 2, w / 2 - r), false, false); x.ArcTo(new Point(w / 2 + Math.Sin(a) * r, w / 2 - Math.Cos(a) * r), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, true); } g.Freeze(); d.DrawGeometry(null, new Pen(Mat.S(c), 3.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); }
    }
}
