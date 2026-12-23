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

// What you spent, a line each: "spent 250 on lunch". A note for yourself, in data\money.txt on this PC only; it knows nothing of your bank.
static class Money
{
    public class Entry { public DateTime On; public decimal Much; public string What = ""; public int Kind; }
    public static readonly string[] Kinds = { "Food", "Travel", "Home", "Study", "Fun", "Clothes", "Health", "Other" }; public static readonly int[] Looks = { 0x1F35C, 0x1F68C, 0x1F3E0, 0x1F4DA, 0x1F3AE, 0x1F455, 0x1F48A, 0x1F4E6 };
    public static readonly Color[] Tones = { Color.FromRgb(0xF4, 0x9A, 0x4B), Color.FromRgb(0x4F, 0x9D, 0xF0), Color.FromRgb(0x5F, 0xC0, 0x8A), Color.FromRgb(0x9A, 0x7B, 0xF0), Color.FromRgb(0xF0, 0x6A, 0xA0), Color.FromRgb(0xE8, 0xC2, 0x4A), Color.FromRgb(0xF0, 0x6A, 0x62), Color.FromRgb(0x8A, 0x95, 0xA8) };
    static readonly string[] words = { "food lunch dinner breakfast tea coffee snack snacks restaurant pizza burger biryani groceries grocery milk juice swiggy zomato canteen meal meals bread fruit vegetables water cake sweets chocolate ice", "bus train taxi cab auto uber ola rapido fuel petrol diesel flight metro parking ticket travel trip toll bike", "rent electricity gas internet wifi recharge phone bill bills laundry soap repair furniture hostel sim mobile", "book books pen pens notebook exam fee fees course print prints printing xerox college school stationery tuition project lab", "movie movies game games netflix spotify party gift gifts concert cricket steam subscription youtube prime toy", "shirt shoes jeans dress clothes jacket haircut cap bag watch pants saree slippers", "medicine medicines doctor hospital gym pharmacy dentist tablet tablets checkup glasses" };
    internal static int Guess(string what) { var w = Regex.Split(what.ToLowerInvariant(), @"\W+"); for (int i = 0; i < words.Length; i++) if (w.Any(x => x.Length > 1 && (" " + words[i] + " ").Contains(" " + x + " "))) return i; return 7; }
    static readonly string File_ = Path.Combine(Settings.DataDir, "money.txt"); static List<Entry> all; public static event Action Changed;
    public static List<Entry> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(e => e != null).ToList()); } }
    internal static string Write(Entry e) { return e.On.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + e.Much.ToString(CultureInfo.InvariantCulture) + "\t" + e.Kind + "\t" + Regex.Replace(e.What, @"[\t\r\n]", " "); }
    internal static Entry Read(string l) { var p = l.Split(new[] { '\t' }, 4); DateTime d; decimal m; int k; return p.Length == 4 && DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && decimal.TryParse(p[1], NumberStyles.Number, CultureInfo.InvariantCulture, out m) && int.TryParse(p[2], out k) && k >= 0 && k < 8 ? new Entry { On = d, Much = m, Kind = k, What = p[3] } : null; }
    static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    public static void Add(Entry e) { All.Add(e); Save(); } public static void Remove(Entry e) { All.Remove(e); Save(); } public static void Turn(Entry e) { e.Kind = (e.Kind + 1) % 8; Save(); }
    static string sign; public static string Sign { get { if (sign == null) { sign = ""; try { var b = Zones.Land; sign = b == null ? RegionInfo.CurrentRegion.CurrencySymbol : b.CurrencySymbol; } catch (Exception e) { App.Log("currency: " + e.Message); } } return sign; } }
    public static string Says(decimal m) { return Sign + (m == Math.Truncate(m) ? m.ToString("#,0") : m.ToString("#,0.00")); }

    // "250 lunch", "1,200.50 on shoes yesterday", "lunch 250"
    internal static Entry Parse(string s, DateTime today)
    {
        s = Regex.Replace(s.Trim(), @"\s+", " "); var on = today; var m = Regex.Match(s, @"\s+(today|yesterday)$", RegexOptions.IgnoreCase); if (m.Success) { if (m.Groups[1].Value.ToLowerInvariant() == "yesterday") on = today.AddDays(-1); s = s.Substring(0, m.Index); }
        const string num = @"(?:rs\.?\s*|[^\w\s.,]\s*)?(\d{1,3}(?:,\d{2,3})+(?:\.\d{1,2})?|\d{1,9}(?:\.\d{1,2})?)(?:\s*(?:rs\.?|rupees|dollars|euros?|bucks))?"; m = Regex.Match(s, "^" + num + @"(?:\s+(?:on|for)?\s*(.+))?$", RegexOptions.IgnoreCase); string what, much; if (m.Success) { much = m.Groups[1].Value; what = m.Groups[2].Value; } else { m = Regex.Match(s, @"^(.+?)\s+" + num + "$", RegexOptions.IgnoreCase); if (!m.Success) return null; what = m.Groups[1].Value; much = m.Groups[2].Value; }
        decimal d; if (!decimal.TryParse(much.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out d) || d <= 0) return null; what = what.Trim(); if (what.Length > 60) what = what.Substring(0, 60); return new Entry { On = on, Much = d, Kind = Guess(what), What = what.Length == 0 ? "" : char.ToUpper(what[0]) + what.Substring(1) };
    }
    public static decimal Month(DateTime m) { return All.Where(e => e.On.Year == m.Year && e.On.Month == m.Month).Sum(e => e.Much); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, @"^(spent|spending|money|expenses?|budget)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE8C7", Text = "What you spent", Kind = Says(Month(DateTime.Today)) + " this month", Act = () => App.Open(new MoneyPanel()) };
        var m = Regex.Match(q, @"^(?:spent|paid|bought)\s+(.+)$", RegexOptions.IgnoreCase); if (!m.Success) yield break; var e = Parse(m.Groups[1].Value, DateTime.Today); if (e != null) yield return new Orders.Order { Emoji = Looks[e.Kind], Text = "Note " + Says(e.Much) + (e.What.Length > 0 ? " for " + e.What.ToLower() : "") + (e.On < DateTime.Today ? ", yesterday" : ""), Kind = Kinds[e.Kind], Act = () => { Add(e); Osd.Show("\uE8C7", Says(e.Much) + " \u00B7 " + Says(Month(DateTime.Today)) + " this month", -1); } };
    }
}

class MoneyPanel : DropPanel
{
    DateTime month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); readonly StackPanel list = new StackPanel(), legend = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) }; readonly TextBlock name = UI.Text("", 16, UI.White, FontWeights.SemiBold), says = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); readonly Grid pie = new Grid { Width = 170, Height = 170 }; int only = -1;
    public MoneyPanel() : base(430)
    {
        Title = "What you spent"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(4, 0, 0, 10) }; var b = new StackPanel { Orientation = Orientation.Horizontal }; b.Children.Add(UI.IconButton("\uE76B", 12, () => { month = month.AddMonths(-1); only = -1; Fill(); }, "Month before")); b.Children.Add(UI.IconButton("\uE76C", 12, () => { month = month.AddMonths(1); only = -1; Fill(); }, "Next month")); DockPanel.SetDock(b, Dock.Right); head.Children.Add(b); name.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(name); Body.Children.Add(head);
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; DockPanel.SetDock(pie, Dock.Left); top.Children.Add(pie); top.Children.Add(legend); Body.Children.Add(top); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        const string hint = "Click a picture in the list to change its kind."; var box = Kit.Input("250 lunch, or shoes 1200 yesterday"); box.Margin = new Thickness(0, 8, 0, 0); Body.Children.Add(box); says.Text = hint; says.Margin = new Thickness(4, 5, 0, 0); Body.Children.Add(says); box.TextChanged += (s, e) => { var x = Money.Parse(box.Text, DateTime.Today); says.Text = x == null ? hint : "Enter notes " + Money.Says(x.Much) + (x.What.Length > 0 ? " for " + x.What.ToLower() : "") + ", " + Money.Kinds[x.Kind].ToLower(); }; box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var x = Money.Parse(box.Text, DateTime.Today); if (x == null) return; box.Text = ""; month = new DateTime(x.On.Year, x.On.Month, 1); only = -1; Money.Add(x); };
        Money.Changed += Fill; Closed += (s, e) => Money.Changed -= Fill; Loaded += (s, e) => box.Focus(); Fill();
    }
    void Fill()
    {
        name.Text = month.ToString("MMMM yyyy"); var l = Money.All.Where(e => e.On.Year == month.Year && e.On.Month == month.Month).ToList(); var sums = Enumerable.Range(0, 8).Select(k => l.Where(e => e.Kind == k).Sum(e => e.Much)).ToArray(); decimal all = sums.Sum(), was = Money.Month(month.AddMonths(-1)); pie.Children.Clear(); pie.Children.Add(new Pie(sums.Select(s => (double)s).ToArray(), 170)); var big = UI.Text(Money.Says(all), 20, UI.White, FontWeights.SemiBold); big.HorizontalAlignment = HorizontalAlignment.Center; var small = UI.Text(was > 0 ? all <= was ? Money.Says(was - all) + " under last" : Money.Says(all - was) + " over last" : "this month", 10.5, UI.Grey, FontWeights.Normal); small.HorizontalAlignment = HorizontalAlignment.Center; pie.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { big, small } });
        legend.Children.Clear(); foreach (int i in Enumerable.Range(0, 8).Where(i => sums[i] > 0).OrderByDescending(i => sums[i]).Take(6)) { int k = i; var d = new DockPanel { Margin = new Thickness(7, 4, 7, 4) }; var dot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = Mat.S(Money.Tones[k]), Margin = new Thickness(0, 1, 9, 0) }; d.Children.Add(dot); var m = UI.Text(Money.Says(sums[k]), 12.5, UI.White, FontWeights.SemiBold); DockPanel.SetDock(m, Dock.Right); d.Children.Add(m); d.Children.Add(UI.Text(Money.Kinds[k], 12.5, only == k ? UI.White : UI.Grey, FontWeights.Normal)); var tap = UI.Clickable(d, 9, () => { only = only == k ? -1 : k; Fill(); }, "Show only these"); if (only == k) tap.Background = UI.Tile; legend.Children.Add(tap); }
        list.Children.Clear(); var shown = l.Where(e => only < 0 || e.Kind == only).Select((e, i) => new { e, i }).OrderByDescending(x => x.e.On).ThenByDescending(x => x.i).Select(x => x.e).Take(100).ToList(); if (shown.Count == 0) { var none = UI.Text("Nothing noted. In the search bar: spent 250 on lunch", 13, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(6, 2, 0, 4); list.Children.Add(none); } DateTime day = DateTime.MinValue;
        foreach (var x in shown)
        {
            var e = x; if (e.On != day) { day = e.On; var h = UI.Text(day == DateTime.Today ? "Today" : day == DateTime.Today.AddDays(-1) ? "Yesterday" : day.ToString("ddd, d MMM"), 11.5, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(6, 3, 0, 4); list.Children.Add(h); }
            var d = new DockPanel { Margin = new Thickness(8, 5, 5, 5) }; d.Children.Add(UI.Clickable(new Border { Padding = new Thickness(5), Child = Emoji.Picture(Money.Looks[e.Kind], 19) }, 9, () => Money.Turn(e), Money.Kinds[e.Kind] + ". Click for another")); var del = UI.IconButton("\uE711", 9, () => Money.Remove(e), "Delete"); DockPanel.SetDock(del, Dock.Right); d.Children.Add(del); var m = UI.Text(Money.Says(e.Much), 13.5, UI.White, FontWeights.SemiBold); m.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(m, Dock.Right); d.Children.Add(m); var t = UI.Text(e.What.Length > 0 ? e.What : Money.Kinds[e.Kind], 13.5, UI.White, FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(8, 0, 6, 0); t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(t); list.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 6, 5), Child = d });
        }
    }
    // The month as a ring of glass pieces that swing open one after the other.
    class Pie : FrameworkElement
    {
        readonly double[] part; readonly double d; double t; readonly SpringRun run; public Pie(double[] s, double d) { double all = s.Sum(); part = s.Select(x => all > 0 ? x / all : 0).ToArray(); this.d = d; Width = Height = d; t = Motions.Full ? 0 : 1; double v = 0; run = new SpringRun(dt => { v += ((1 - t) * 50 - v * Motions.Brake(50, 9.5)) * dt; t += v * dt; bool more = Math.Abs(1 - t) + Math.Abs(v) > .002; if (!more) t = 1; InvalidateVisual(); return more; }); Loaded += (a, e) => { if (t < 1) run.Go(); }; Unloaded += (a, e) => run.Stop(); }
        protected override void OnRender(DrawingContext c)
        {
            double w = d * .13, r = d / 2 - w / 2 - 2, at = 0; var m = new Point(d / 2, d / 2); c.DrawEllipse(null, new Pen(UI.B(0x1EFFFFFF), w), m, r, r); Func<double, double, Point> on = (k, far) => new Point(m.X + Math.Sin(k * 2 * Math.PI) * far, m.Y - Math.Cos(k * 2 * Math.PI) * far); int many = part.Count(p => p > 0);
            for (int i = 0; i < part.Length; i++) { if (part[i] <= 0) continue; double gap = many > 1 ? .006 : 0, a = at * t + gap, b = Math.Min((at + part[i]) * t - gap, .99995); at += part[i]; if (b <= a) continue; var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(on(a, r), false, false); x.ArcTo(on(b, r), new Size(r, r), 0, b - a > .5, SweepDirection.Clockwise, true, false); } g.Freeze(); c.DrawGeometry(null, new Pen(Mat.S(Money.Tones[i]), w), g); var g2 = new StreamGeometry(); using (var x = g2.Open()) { x.BeginFigure(on(a, r + w * .3), false, false); x.ArcTo(on(b, r + w * .3), new Size(r + w * .3, r + w * .3), 0, b - a > .5, SweepDirection.Clockwise, true, false); } g2.Freeze(); c.DrawGeometry(null, new Pen(UI.B(0x40FFFFFF), w * .22), g2); }
        }
    }
}
