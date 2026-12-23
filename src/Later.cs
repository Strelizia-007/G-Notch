using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Links to read when there is time, in data\later.txt. The title is asked from the page itself, once, when you save it.
static class Later
{
    public class Link { public string Url, Title = ""; public DateTime At; public bool Read; public int Min; }   // Min: how long it takes to read, about; 0: not known
    static readonly string File_ = Path.Combine(Settings.DataDir, "later.txt"); static List<Link> all; public static event Action Changed;
    public static List<Link> All { get { return all ?? (all = Settings.Lines(File_).Select(Parse).Where(l => l != null).ToList()); } }
    internal static string Write(Link l) { return l.At.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture) + "\t" + (l.Read ? 1 : 0) + "\t" + l.Min + "\t" + l.Url + "\t" + Regex.Replace(l.Title, @"[\t\r\n]", " "); }
    internal static Link Parse(string s) { var p = s.Split(new[] { '\t' }, 5); DateTime d; int n; return p.Length == 5 && DateTime.TryParseExact(p[0], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && int.TryParse(p[2], out n) && MyKeys.Web(p[3]) != null ? new Link { At = d, Read = p[1] == "1", Min = n, Url = p[3], Title = p[4] } : null; }
    static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    public static void Remove(Link l) { All.Remove(l); Save(); } public static void Mark(Link l, bool read) { l.Read = read; Save(); }
    public static async void Add(string url)
    {
        url = PasteAs.Clean(url) ?? url; var old = All.FirstOrDefault(x => x.Url == url); if (old != null) { old.Read = false; old.At = DateTime.Now; Save(); Osd.Show("\uE8A4", "On your reading list already", -1); return; } var l = new Link { Url = url, At = DateTime.Now }; All.Add(l); while (All.Count > 500) All.Remove(All.Where(x => x.Read).OrderBy(x => x.At).FirstOrDefault() ?? All[0]); Save(); Osd.Show("\uE8A4", "Saved for later", -1);
        try { using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 6000000 }) { http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"); using (var r = await http.GetAsync(url)) { string kind = r.Content.Headers.ContentType == null ? "" : r.Content.Headers.ContentType.MediaType ?? ""; if (!kind.Contains("html")) return; string page = Encoding.UTF8.GetString(await r.Content.ReadAsByteArrayAsync()); int min; string t = await Task.Run(() => Title(page)); min = await Task.Run(() => Minutes(page)); if (t.Length == 0 && min == 0) return; l.Title = t; l.Min = min; if (All.Contains(l)) Save(); } } } catch (Exception e) { App.Log("reading list: " + e.Message); }
    }
    static string Plain(string s) { return Regex.Replace(System.Net.WebUtility.HtmlDecode(s), @"\s+", " ").Trim(); }
    internal static string Title(string page) { var m = Regex.Match(page, "<meta[^>]+property=[\"']og:title[\"'][^>]*content=(?:\"([^\"]+)\"|'([^']+)')", RegexOptions.IgnoreCase); if (!m.Success) m = Regex.Match(page, "<title[^>]*>([^<]+)()</title>", RegexOptions.IgnoreCase); if (!m.Success) return ""; string s = Plain(m.Groups[1].Value + m.Groups[2].Value); return s.Length > 200 ? s.Substring(0, 199) + "\u2026" : s; }
    // the words of its paragraphs at 220 a minute; pages that fill themselves by script have none to count
    internal static int Minutes(string page) { int words = 0; foreach (Match m in Regex.Matches(page, @"<p[\s>](.*?)</p>", RegexOptions.IgnoreCase | RegexOptions.Singleline)) words += Regex.Matches(Regex.Replace(m.Groups[1].Value, "<[^>]+>", " "), @"\w+").Count; return words < 120 ? 0 : Math.Max(1, (int)Math.Round(words / 220.0)); }
    internal static string Copied() { try { if (Clipboard.ContainsText()) { string s = Clipboard.GetText().Trim(); if (s.Length < 2000 && Regex.IsMatch(s, "^https?://", RegexOptions.IgnoreCase)) return MyKeys.Web(s); } } catch (Exception) { } return null; }
    public static string State { get { int n = All.Count(l => !l.Read); return n == 0 ? "Nothing waits" : n + (n == 1 ? " waits" : " wait"); } }
    public static List<Orders.Order> Say(string q)
    {
        var to = new List<Orders.Order>(); var m = Regex.Match(q, @"^(?:later|read later|save)\s+(\S+\.\S+)$", RegexOptions.IgnoreCase); string url = m.Success ? MyKeys.Web(m.Groups[1].Value) : null; bool ask = Regex.IsMatch(q, "^(later|read later|reading list|to read)$", RegexOptions.IgnoreCase); if (ask) { url = Copied(); if (url != null && All.Any(l => l.Url == (PasteAs.Clean(url) ?? url) && !l.Read)) url = null; }
        if (url != null) { string u = url; to.Add(new Orders.Order { Glyph = "\uE710", Text = "Save for later: " + MyKeys.Short(Sites.Short(u)), Kind = ask ? "The link you copied" : "Reading list", Act = () => Add(u) }); } if (ask) to.Add(new Orders.Order { Glyph = "\uE8A4", Text = "Reading list", Kind = State, Act = () => App.Open(new LaterPanel()) }); return to;
    }
}

class LaterPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly TextBox find = Kit.Input("Paste a link to save it, or search"); bool done;
    public LaterPanel() : base(480)
    {
        Title = "Reading list"; ConfigWindow.ThinBars(this); var head = new DockPanel(); TextBlock w = null; var old = Kit.Pill("Read ones", () => { done = !done; w.Text = done ? "To read" : "Read ones"; Fill(); }); w = (TextBlock)old.Child; DockPanel.SetDock(old, Dock.Right); head.Children.Add(old); var luck = Kit.Pill("Open one", () => { var l = Later.All.Where(x => !x.Read).ToList(); if (l.Count > 0) Go(l[Quick.Any(l.Count)]); }); luck.ToolTip = "Any one of them"; DockPanel.SetDock(luck, Dock.Right); head.Children.Add(luck); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); find.Margin = new Thickness(0, 0, 0, 10); Body.Children.Add(find); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 430, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        find.TextChanged += (s, e) => { string t = find.Text.Trim(); if (Regex.IsMatch(t, @"^https?://\S+\.\S+$", RegexOptions.IgnoreCase) && Keyboard.IsKeyDown(Key.V)) { string u = MyKeys.Web(t); if (u != null) { find.Text = ""; Later.Add(u); return; } } Fill(); }; find.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; string u = find.Text.Contains(".") ? MyKeys.Web(find.Text) : null; if (u == null) return; e.Handled = true; find.Text = ""; Later.Add(u); }; Later.Changed += Fill; Closed += (s, e) => Later.Changed -= Fill; Loaded += (s, e) => find.Focus(); Fill();
    }
    void Go(Later.Link l) { Close(); AppId.Launch(l.Url); Later.Mark(l, true); }
    void Fill()
    {
        list.Children.Clear(); string q = find.Text.Trim(); var l = Later.All.Where(x => q.Length > 0 ? (x.Title + " " + x.Url).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 : x.Read == done).OrderByDescending(x => x.At).Take(80).ToList(); if (l.Count == 0) { var none = UI.Text(q.Length > 0 ? "Press Enter to save it, if it is a link." : done ? "Nothing read yet." : "Copy a link anywhere, then type later in the search bar.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(4, 0, 4, 4); list.Children.Add(none); } int i = 0;
        foreach (var x in l)
        {
            var k = x; string host = Sites.Short(k.Url).Split('/')[0]; var d = new DockPanel { Margin = new Thickness(12, 10, 6, 10) }; int hue = host.Sum(c => c) % 8; d.Children.Add(new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 12, 0), Background = Mat.Down(Theme.Shade(Money.Tones[hue], .2, 255), Money.Tones[hue]), BorderBrush = UI.B(0x40FFFFFF), BorderThickness = new Thickness(1), Child = Letter(host), VerticalAlignment = VerticalAlignment.Center }); var b = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; b.Children.Add(UI.IconButton(k.Read ? "\uE7A7" : "\uE73E", 12, () => Later.Mark(k, !k.Read), k.Read ? "Read it again" : "I read it")); b.Children.Add(UI.IconButton("\uE711", 9, () => Later.Remove(k), "Delete")); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b);
            var t = UI.Text(k.Title.Length > 0 ? k.Title : Sites.Short(k.Url), 13.5, k.Read ? UI.Grey : UI.White, FontWeights.SemiBold); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 38; t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { t, UI.Text(host + (k.Min > 0 ? " \u00B7 " + k.Min + " min" : "") + " \u00B7 " + (k.At.Date == DateTime.Today ? "today" : k.At.ToString("d MMM")), 11.5, UI.Grey, FontWeights.Normal) } }); var card = UI.Clickable(d, 17, () => Go(k), k.Url); card.Background = UI.Tile; card.Margin = new Thickness(0, 0, 6, 7); list.Children.Add(card); if (Motions.Any && !IsLoaded && i < 8) Mat.Pop(card, 40 + i * 35); i++;
        }
    }
    static TextBlock Letter(string host) { var t = UI.Text(host.Substring(0, 1).ToUpper(), 18, Brushes.White, FontWeights.Bold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; return t; }
}
