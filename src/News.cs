using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Xml;
using System.Xml.Linq;

// Headlines from the feeds you choose (RSS or Atom), and what happened on this day (Wikipedia). Asked only while the panel is open.
static class News
{
    public class Item { public string Title, Link, From = ""; public DateTime? At; }
    public class Feed { public string Title = ""; public List<Item> Items = new List<Item>(); }
    const string First = "https://feeds.bbci.co.uk/news/world/rss.xml"; public const int Most = 6; public const string Today_ = "today";
    public static List<string> Feeds { get { return Settings.Get("news.feeds", First).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(); } set { Settings.Set("news.feeds", string.Join(" ", value)); } }
    static readonly Dictionary<string, Tuple<DateTime, Feed>> kept = new Dictionary<string, Tuple<DateTime, Feed>>();

    static string Plain(string s) { return Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(s ?? "", "<[^>]+>", " ")), @"\s+", " ").Trim(); }
    static string Web(string s) { Uri u; return Uri.TryCreate((s ?? "").Trim(), UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") ? u.AbsoluteUri : null; }   // a feed must not start programs
    internal static Feed Parse(string xml)
    {
        var f = new Feed(); XDocument d; using (var r = XmlReader.Create(new StringReader(xml.TrimStart('\uFEFF', ' ', '\r', '\n')), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 20000000 })) d = XDocument.Load(r);
        Func<XElement, string, XElement> child = (e, n) => e.Elements().FirstOrDefault(x => x.Name.LocalName == n && (x.Name.NamespaceName.Length == 0 || x.Name.Namespace == d.Root.Name.Namespace)); var top = d.Root.Name.LocalName == "feed" ? d.Root : d.Root.Elements().FirstOrDefault(x => x.Name.LocalName == "channel") ?? d.Root; var t = child(top, "title"); f.Title = t == null ? "" : Plain(t.Value);
        foreach (var i in d.Descendants().Where(x => x.Name.LocalName == "item" || x.Name.LocalName == "entry").Take(40))
        {
            var title = child(i, "title"); if (title == null) continue; var l = i.Elements().Where(x => x.Name.LocalName == "link").OrderBy(x => (string)x.Attribute("rel") == "alternate" ? 0 : 1).FirstOrDefault(); string link = Web(l == null ? null : (string)l.Attribute("href") ?? l.Value); var at = i.Elements().FirstOrDefault(x => x.Name.LocalName == "pubDate" || x.Name.LocalName == "published" || x.Name.LocalName == "updated" || x.Name.LocalName == "date");
            DateTimeOffset when; string s = Plain(title.Value); if (s.Length > 0 && link != null) f.Items.Add(new Item { Title = s, Link = link, At = at != null && DateTimeOffset.TryParse(Regex.Replace(at.Value.Trim(), @"\s(GMT|UT|UTC)$", " +0000"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out when) ? when.LocalDateTime : (DateTime?)null });
        }
        return f;
    }
    internal static Feed Past(string json)
    {
        var f = new Feed { Title = "On this day" }; object l; if (!new JavaScriptSerializer { MaxJsonLength = 30000000 }.Deserialize<Dictionary<string, object>>(json).TryGetValue("selected", out l)) return f;
        foreach (Dictionary<string, object> e in (ArrayList)l) { object text, year, pages; if (!e.TryGetValue("text", out text)) continue; e.TryGetValue("year", out year); string link = null; if (e.TryGetValue("pages", out pages) && ((ArrayList)pages).Count > 0) { var p = (Dictionary<string, object>)((ArrayList)pages)[0]; object t; if (p.TryGetValue("title", out t)) link = "https://en.wikipedia.org/wiki/" + Uri.EscapeDataString((string)t); } f.Items.Add(new Item { Title = Plain((string)text), Link = link, From = Convert.ToString(year, CultureInfo.InvariantCulture) }); }
        f.Items = f.Items.OrderByDescending(i => { int y; return int.TryParse(i.From, out y) ? y : 0; }).ToList(); return f;
    }
    public static async Task<Feed> Get(string url)
    {
        Tuple<DateTime, Feed> k; if (kept.TryGetValue(url, out k) && DateTime.Now - k.Item1 < TimeSpan.FromMinutes(url == Today_ ? 240 : 10) && k.Item1.Date == DateTime.Today) return k.Item2;
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) })
        {
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (compatible; G-Notch)"); http.MaxResponseContentBufferSize = 20000000; Feed f;
            if (url == Today_) f = Past(await http.GetStringAsync("https://api.wikimedia.org/feed/v1/wikipedia/en/onthisday/selected/" + DateTime.Today.ToString("MM/dd", CultureInfo.InvariantCulture))); else { var b = await http.GetByteArrayAsync(url); var m = Regex.Match(System.Text.Encoding.ASCII.GetString(b, 0, Math.Min(200, b.Length)), "encoding=[\"']([\\w-]+)"); System.Text.Encoding enc; try { enc = System.Text.Encoding.GetEncoding(m.Success ? m.Groups[1].Value : "utf-8"); } catch (ArgumentException) { enc = System.Text.Encoding.UTF8; } string s = enc.GetString(b); f = await Task.Run(() => Parse(s)); }
            kept[url] = Tuple.Create(DateTime.Now, f); return f;
        }
    }
    internal static string Ago(DateTime? at, DateTime now) { if (at == null) return ""; var t = now - at.Value; return t.TotalMinutes < 1 ? "now" : t.TotalMinutes < 60 ? (int)t.TotalMinutes + " min" : t.TotalHours < 24 ? (int)t.TotalHours + " h" : at.Value.ToString("d MMM"); }
    internal static string Host(string url) { Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return url; if (u.Host.EndsWith("bbci.co.uk")) return "BBC"; var p = Regex.Replace(u.Host, @"^(www|feeds?|rss|api)\.", "").Split('.'); return p[0].Length < 4 && p.Length > 2 ? p[1].ToUpper() : p[0].Length <= 4 ? p[0].ToUpper() : char.ToUpper(p[0][0]) + p[0].Substring(1); }
}

class NewsPanel : DropPanel
{
    readonly WrapPanel tabs = new WrapPanel(); readonly StackPanel list = new StackPanel(); string on; int asked;
    public NewsPanel() : base(470)
    {
        Title = "News"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("News")); Body.Children.Add(tabs); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 420, MinHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 6, 0, 0) });
        var box = Kit.Input("Add a feed: the address of an RSS feed"); box.Margin = new Thickness(0, 10, 0, 0); Body.Children.Add(box); box.KeyDown += async (s, e) =>
        {
            if (e.Key != Key.Enter) return; e.Handled = true; string url = MyKeys.Web(box.Text); var l = News.Feeds; if (url == null || l.Contains(url)) return; if (l.Count >= News.Most) { Note("Up to " + News.Most + " feeds. Right-click one to remove it."); return; } Note("Looking\u2026");
            try { var f = await News.Get(url); if (f.Items.Count == 0) { Note("No headlines at this address"); return; } } catch (Exception x) { App.Log("feed: " + x.Message); Note("That is no feed, or it doesn't answer"); return; } l.Add(url); News.Feeds = l; box.Text = ""; Show_(url);
        };
        Show_(News.Feeds.FirstOrDefault() ?? News.Today_);
    }
    void Note(string s) { list.Children.Clear(); var t = UI.Text(s, 13, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 6, 4, 0); list.Children.Add(t); }
    async void Show_(string url)
    {
        on = url; int mine = ++asked; tabs.Children.Clear();
        foreach (var x in News.Feeds.Concat(new[] { News.Today_ }))
        {
            string u = x; var b = Kit.Pill(u == News.Today_ ? "On this day" : News.Host(u), () => Show_(u)); bool me = u == on; b.Background = me ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = me ? UI.OnAccent : UI.White; tabs.Children.Add(b);
            if (u != News.Today_) { b.ToolTip = u + "\nRight-click removes it"; b.MouseRightButtonUp += (s, e) => { e.Handled = true; News.Feeds = News.Feeds.Where(f => f != u).ToList(); Show_(News.Feeds.FirstOrDefault() ?? News.Today_); }; }
        }
        Note("Looking\u2026"); News.Feed got; try { got = await News.Get(url); } catch (Exception e) { App.Log("news: " + e.Message); if (mine == asked) Note("No answer. Are you online?"); return; } if (mine != asked || !IsLoaded && !IsVisible && list.Children.Count == 0) return; list.Children.Clear(); int i = 0;
        foreach (var x in got.Items.Take(25))
        {
            var it = x; var d = new DockPanel { Margin = new Thickness(12, 9, 12, 9) }; string side = it.From.Length > 0 ? it.From : News.Ago(it.At, DateTime.Now); var w = UI.Text(side, 11.5, it.From.Length > 0 ? (Brush)UI.Accent : UI.Grey, FontWeights.SemiBold); w.Width = 48; w.Margin = new Thickness(0, 2, 6, 0); w.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(w); var t = UI.Text(it.Title, 13.5, UI.White, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; d.Children.Add(t);
            var card = UI.Clickable(d, 14, () => { if (it.Link == null) return; Close(); AppId.Launch(it.Link); }, null); card.Background = UI.Tile; card.Margin = new Thickness(0, 0, 6, 6); list.Children.Add(card); if (Motions.Any && i < 9) Mat.Pop(card, i * 34); i++;
        }
    }
}

// The start of your day on one card: sky, weather, what is planned, tasks and habits.
class MorningPanel : DropPanel
{
    static string Hello { get { int h = DateTime.Now.Hour; return h < 5 ? "Good night" : h < 12 ? "Good morning" : h < 17 ? "Good afternoon" : "Good evening"; } }
    public MorningPanel() : base(400)
    {
        Title = Hello; ConfigWindow.ThinBars(this); var sky = new Sunrise { Height = 128, Margin = new Thickness(-6, -6, -6, 12) }; var hi = UI.Text(Hello, 25, Brushes.White, FontWeights.SemiBold); var day = UI.Text(DateTime.Now.ToString("dddd, d MMMM"), 13, UI.B(0xE0FFFFFF), FontWeights.Normal); Body.Children.Add(new Grid { Children = { sky, new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 0, 26), Children = { hi, day } } } });
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -8, 2) }; bool known = !double.IsNaN(Weather.Temp); g.Children.Add(RecapPanel.Cell(known ? Weather.Icon(Weather.Code) : "\uE753", known ? Math.Round(Weather.Temp) + "\u00B0" : "\u2013", known ? Weather.Describe(Weather.Code) + ", up to " + Math.Round(Weather.Max) + "\u00B0" : "no forecast yet"));
        int done, all; Recap.Tasks(out done, out all); g.Children.Add(RecapPanel.Cell("\uE73E", all - done == 0 ? "None" : (all - done).ToString(), all - done == 1 ? "task open" : "tasks open")); g.Children.Add(RecapPanel.Cell("\uEA8F", Alarms.State == "None set" ? "None" : Alarms.State.Replace("Next in ", ""), Alarms.State == "None set" ? "no alarm" : "until the next alarm")); g.Children.Add(RecapPanel.Cell("\uE734", Habits.All.Count == 0 ? "\u2013" : Habits.All.Count(h => h.Days.Contains(DateTime.Today)) + " of " + Habits.All.Count, "habits done")); Body.Children.Add(g);
        var l = Agenda.Of(DateTime.Today).Where(x => x.Sort < TimeSpan.Zero || x.Sort > DateTime.Now.TimeOfDay).Take(4).ToList(); if (BigDays.Line.Length > 0) Line("\uE787", BigDays.Line, ""); foreach (var x in l) Line("\uE823", x.Title, x.When); if (l.Count == 0) Line("\uE823", "Nothing planned for today", "");
        var foot = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; foot.Children.Add(Kit.Pill("Calendar", () => App.Open(new CalendarPanel()))); foot.Children.Add(Kit.Pill("Tasks", () => App.Open(new TodayPanel()))); foot.Children.Add(Kit.Pill("News", () => App.Open(new NewsPanel()))); Body.Children.Add(foot);
    }
    void Line(string glyph, string s, string side) { var d = new DockPanel { Margin = new Thickness(6, 7, 4, 3) }; var w = UI.Text(side, 12.5, UI.Grey, FontWeights.Normal); w.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(w, Dock.Right); d.Children.Add(w); var g = UI.Glyph(glyph, 14, UI.Accent); g.Width = 26; g.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(g); var t = UI.Text(s, 13.5, UI.White, FontWeights.SemiBold); t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(t); Body.Children.Add(d); }

    // Once a day, the first time you are there after five in the morning.
    internal static bool Due(DateTime at, string last, bool on, double idle, bool full) { return on && at.Hour >= 5 && at.Hour < 12 && last != ScreenTime.Key(at) && idle < 60 && !full; }
    public static void Look(DateTime at)
    {
        if (!Settings.Enabled || !Due(at, Settings.Get("morning.last", ""), Settings.Bool("morning.on", true), Native.IdleSeconds(), Native.ForegroundIsFullscreen())) return; Settings.Set("morning.last", ScreenTime.Key(at)); var p = new List<string>(); if (!double.IsNaN(Weather.Temp)) p.Add(Weather.Describe(Weather.Code) + ", up to " + Math.Round(Weather.Max) + "\u00B0");
        var next = Agenda.Of(at.Date).FirstOrDefault(x => x.Sort > at.TimeOfDay); if (next != null) p.Add(next.Title + " at " + next.When); if (BigDays.Line.Length > 0) p.Add(BigDays.Line); if (p.Count > 0) Notify.Own("germu.morning", "Good morning", string.Join(" \u00B7 ", p), Tuple.Create<string, Action>("Your day", () => App.Open(new MorningPanel())));
    }

    // The sun comes up over soft hills, as high as the hour says; at night it is the moon.
    class Sunrise : FrameworkElement
    {
        readonly SpringRun run; double y, v; readonly double hour = DateTime.Now.TimeOfDay.TotalHours; double High { get { return hour < 5 || hour > 20 ? .55 : .25 + .6 * Math.Sin(Math.Max(0, Math.Min(1, (hour - 5) / 14)) * Math.PI); } } bool Night { get { return hour < 5 || hour > 19.5; } }
        public Sunrise() { y = Motions.Full ? -.35 : High; run = new SpringRun(dt => { v += ((High - y) * 14 - v * Motions.Brake(14, 5.2)) * dt; y += v * dt; bool more = Math.Abs(High - y) + Math.Abs(v) > .002; InvalidateVisual(); return more; }); Loaded += (s, e) => { if (y != High) run.Go(); }; Unloaded += (s, e) => run.Stop(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 20, 20)); d.DrawRectangle(new LinearGradientBrush(Dial.Sky(hour, true), Dial.Sky(hour, false), 90), null, new Rect(0, 0, w, h)); if (Night) { var r = new Random(4); for (int i = 0; i < 34; i++) d.DrawEllipse(UI.B(0xB0FFFFFF), null, new Point(r.NextDouble() * w, r.NextDouble() * h * .7), .5 + r.NextDouble() * .7, .5 + r.NextDouble() * .7); }
            var c = new Point(w * .74, h * (1 - y) + 4); var glow = Night ? Color.FromRgb(0xDD, 0xE4, 0xFF) : Color.FromRgb(0xFF, 0xE2, 0x9A); d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xA0, glow.R, glow.G, glow.B), Color.FromArgb(0, glow.R, glow.G, glow.B)), null, c, 82, 82); d.DrawEllipse(new RadialGradientBrush(Colors.White, glow) { GradientOrigin = new Point(.38, .32) }, null, c, 21, 21); if (Night) d.DrawEllipse(new SolidColorBrush(Dial.Sky(hour, true)) { Opacity = .55 }, null, new Point(c.X + 8, c.Y - 5), 17, 17);
            for (int i = 0; i < 2; i++) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(0, h), true, true); for (int k = 0; k <= 24; k++) x.LineTo(new Point(w * k / 24, h * (.80 + i * .11) - Math.Sin(k * .33 + i * 2.1) * h * .055), true, true); x.LineTo(new Point(w, h), true, true); } g.Freeze(); d.DrawGeometry(UI.B(i == 0 ? 0x55101828 : 0x8A0C121E), null, g); } d.Pop();
        }
    }
}
