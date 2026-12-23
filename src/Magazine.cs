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
using System.Windows.Media.Imaging;

// Wikipedia's page of the day: a picture with its story, an article, things you may not know, and what everybody reads.
static class Magazine
{
    public class Page { public DateTime Day; public string Picture = "", Large = "", About = "", By = "", Licence = "", Source = "", Article = "", Text = "", Link = ""; public int Wide, High; public List<string> Facts = new List<string>(); public List<Tuple<string, string>> Read = new List<Tuple<string, string>>(); }   // Read: a title and its address
    static readonly Dictionary<DateTime, Page> kept = new Dictionary<DateTime, Page>();
    static object At(object o, string path) { foreach (string k in path.Split('/')) { var d = o as Dictionary<string, object>; if (d == null || !d.TryGetValue(k, out o)) return null; } return o; } static string T(object o, string path) { return Regex.Replace(At(o, path) as string ?? "", @"\s+", " ").Trim(); } static int N(object o, string path) { var v = At(o, path); return v is int ? (int)v : 0; }
    static bool Ours(string url, string host) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host.EndsWith(host, StringComparison.Ordinal); }
    // the same picture 1920 wide, which Wikimedia makes when it is asked for; a smaller one as it is
    internal static string Bigger(string thumb, string whole, int wide) { return wide > 1920 && Regex.IsMatch(thumb, @"/\d+px-") ? Regex.Replace(thumb, @"/\d+px-", "/1920px-") : whole; }
    internal static Page Parse(string json, DateTime day)
    {
        var d = new JavaScriptSerializer { MaxJsonLength = 20000000 }.Deserialize<Dictionary<string, object>>(json); var p = new Page { Day = day, Picture = T(d, "image/thumbnail/source"), About = T(d, "image/description/text"), By = T(d, "image/artist/text"), Licence = T(d, "image/license/type"), Source = T(d, "image/file_page"), Wide = N(d, "image/image/width"), High = N(d, "image/image/height"), Article = T(d, "tfa/titles/normalized"), Text = T(d, "tfa/extract"), Link = T(d, "tfa/content_urls/desktop/page") }; if (!Ours(p.Picture, ".wikimedia.org")) p.Picture = ""; string whole = T(d, "image/image/source"); if (p.Picture.Length > 0 && Ours(whole, ".wikimedia.org")) p.Large = Bigger(p.Picture, whole, p.Wide); if (!Ours(p.Link, ".wikipedia.org")) p.Link = ""; if (!Ours(p.Source, ".wikimedia.org")) p.Source = "";
        var facts = At(d, "dyk") as ArrayList; if (facts != null) p.Facts = facts.Cast<object>().Select(x => Regex.Replace(T(x, "text"), @"^(\.\.\.|\u2026)\s*(that\s+)?", "").TrimEnd('?')).Where(x => x.Length > 10).Select(x => char.ToUpper(x[0]) + x.Substring(1) + ".").Take(4).ToList(); var read = At(d, "mostread/articles") as ArrayList; if (read != null) p.Read = read.Cast<object>().Select(x => Tuple.Create(T(x, "titles/normalized"), T(x, "content_urls/desktop/page"))).Where(x => x.Item1.Length > 0 && Ours(x.Item2, ".wikipedia.org")).Take(6).ToList(); return p;
    }
    static HttpClient Http(int seconds) { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(seconds), MaxResponseContentBufferSize = 40000000 }; h.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "G-Notch"); return h; }
    public static async Task<Page> Of(DateTime day) { Page p; if (kept.TryGetValue(day, out p)) return p; try { using (var h = Http(15)) { string j = System.Text.Encoding.UTF8.GetString(await h.GetByteArrayAsync("https://api.wikimedia.org/feed/v1/wikipedia/en/featured/" + day.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture))); p = await Task.Run(() => Parse(j, day)); if (kept.Count > 12) kept.Clear(); kept[day] = p; return p; } } catch (Exception e) { App.Log("magazine: " + e.Message); return null; } }
    public static bool Fits(Page p) { return p.Large.Length > 0 && p.Wide >= 1600 && p.Wide >= p.High * 1.25; }   // wide enough for a desktop
    // into the row of coming wallpapers, first in line; G-Notch then takes it as it takes any other
    public static async Task<string> Hang(Page p)
    {
        if (!Wallpaper.On) return "Wallpapers are off in the settings"; try { byte[] b; using (var h = Http(60)) b = await h.GetByteArrayAsync(p.Large); if (b.Length < 1000) return "The picture could not be loaded"; string file = Path.Combine(Wallpaper.Pool, "day-" + p.Day.ToString("yyyyMMdd") + ".jpg"); bool good = await Task.Run(() => { Directory.CreateDirectory(Wallpaper.Pool); if (b[0] == 0xFF && b[1] == 0xD8) File.WriteAllBytes(file, b); else { var f = BitmapFrame.Create(new MemoryStream(b), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); var e = new JpegBitmapEncoder { QualityLevel = 93 }; e.Frames.Add(f); using (var s = File.Create(file)) e.Save(s); } if (Wallpaper.Clean(file)) { File.SetCreationTimeUtc(file, new DateTime(2000, 1, 1)); return true; } File.Delete(file); return false; }); if (!good) return "Defender did not like this picture"; Settings.Set("live.on", false, "ascii.on", false, "wallpaper.keep", true); await App.NextWallpaper(); return "On your desktop"; } catch (Exception e) { App.Log("magazine picture: " + e.Message); return "The picture could not be loaded"; }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(today|picture of the day|photo of the day|did you know|article of the day|wikipedia today|magazine)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE8A1", Text = "Picture and page of the day", Kind = "From Wikipedia", Act = () => App.Open(new MagazinePanel()) }; }
}

class MagazinePanel : DropPanel
{
    const double Wide = 500, High = 296; readonly StackPanel page = new StackPanel(); readonly TextBlock date = UI.Text("", 13, UI.White, FontWeights.SemiBold); readonly ScrollViewer view; DateTime day = DateTime.Today; int turn;
    public MagazinePanel() : base(568)
    {
        Title = "Page of the day"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var b = new StackPanel { Orientation = Orientation.Horizontal }; b.Children.Add(UI.IconButton("\uE76B", 12, () => Go(-1), "The day before")); date.VerticalAlignment = VerticalAlignment.Center; date.Margin = new Thickness(6, 0, 6, 0); b.Children.Add(date); b.Children.Add(UI.IconButton("\uE76C", 12, () => Go(1), "The next day")); DockPanel.SetDock(b, Dock.Right); head.Children.Add(b); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); view = new ScrollViewer { Content = page, MaxHeight = Math.Max(360, Math.Min(640, Scr.H - 200)), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Body.Children.Add(view); PreviewKeyDown += (s, e) => { if (e.Key == Key.Left) Go(-1); else if (e.Key == Key.Right) Go(1); else return; e.Handled = true; }; if (App.Shooting) date.Text = "Today"; else Load_();
    }
    void Go(int n) { var to = day.AddDays(n); if (to > DateTime.Today || to < DateTime.Today.AddYears(-5)) return; day = to; Load_(); }
    async void Load_() { int my = ++turn; date.Text = day == DateTime.Today ? "Today" : day == DateTime.Today.AddDays(-1) ? "Yesterday" : day.ToString("d MMM yyyy"); if (page.Children.Count == 0) Note("Turning the page\u2026"); page.Opacity = .5; var p = await Magazine.Of(day); if (my != turn) return; page.Opacity = 1; view.ScrollToTop(); if (p == null) { page.Children.Clear(); Note("Wikipedia does not answer. Are you online?"); return; } Fill(p, null); }
    void Note(string s) { var t = UI.Text(s, 13, UI.Grey, FontWeights.Normal); t.Margin = new Thickness(4, 6, 4, 10); page.Children.Add(t); }
    static TextBlock Words(string s, double size, Brush b, int lines) { var t = UI.Text(s, size, b, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = size * 1.42; t.MaxHeight = t.LineHeight * lines; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }
    internal void Fill(Magazine.Page p, ImageSource pic)
    {
        page.Children.Clear(); int k = 0; Action<UIElement> put = x => { page.Children.Add(x); var f = x as FrameworkElement; if (Motions.Any && f != null) Mat.Pop(f, 30 + k++ * 60); }; if (p.Picture.Length > 0 || pic != null)
        {
            var g = new Grid { Width = Wide, Height = High, Margin = new Thickness(0, 0, 8, 10), HorizontalAlignment = HorizontalAlignment.Left, Clip = new RectangleGeometry(new Rect(0, 0, Wide, High), 22, 22) }; ImageSource src = pic; if (src == null) { var bm = new BitmapImage(); bm.BeginInit(); bm.UriSource = new Uri(p.Picture); bm.DecodePixelWidth = (int)(Wide * Scr.K); bm.EndInit(); src = bm; } bool tall = p.High > p.Wide * .8; g.Children.Add(new Border { Background = Mat.S(Color.FromRgb(0x14, 0x15, 0x1A)) });
            if (tall) g.Children.Add(new Image { Source = src, Stretch = Stretch.UniformToFill, Opacity = .45, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 40, KernelType = System.Windows.Media.Effects.KernelType.Gaussian }, CacheMode = new BitmapCache(.4) }); var zoom = new ScaleTransform(1, 1); var im = new Image { Source = src, Stretch = tall ? Stretch.Uniform : Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5), RenderTransform = zoom }; g.Children.Add(im);
            var foot = new Border { VerticalAlignment = VerticalAlignment.Bottom, Padding = new Thickness(18, 44, 18, 14), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0xD8, 0, 0, 0), 90) }; var words = Words(p.About, 13, Brushes.White, 3); words.Foreground = Brushes.White; foot.Child = new StackPanel { Children = { words, UI.Text("Photo: " + (p.By.Length > 60 ? p.By.Substring(0, 59) + "\u2026" : p.By) + (p.Licence.Length > 0 ? ", " + p.Licence : ""), 10.5, Mat.S(Color.FromArgb(0xB0, 255, 255, 255)), FontWeights.Normal) } }; g.Children.Add(foot);
            double at = 0, to = 0; SpringRun run = null; run = new SpringRun(dt => { at += (to - at) * Math.Min(1, dt * 7); zoom.ScaleX = zoom.ScaleY = 1 + at * .045; return Math.Abs(to - at) > .004; }); g.MouseEnter += (s, e) => { to = 1; if (Motions.Any) run.Go(); }; g.MouseLeave += (s, e) => { to = 0; if (Motions.Any) run.Go(); }; put(g);
            var ways = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) }; if (Magazine.Fits(p)) { TextBlock w = null; bool busy = false; var hang = Kit.Pill("Make it my wallpaper", async () => { if (busy) return; busy = true; w.Text = "Hanging it up\u2026"; w.Text = await Magazine.Hang(p); }); w = (TextBlock)hang.Child; ways.Children.Add(hang); } if (p.Source.Length > 0) ways.Children.Add(Kit.Pill("About the photo", () => AppId.Launch(p.Source))); if (ways.Children.Count > 0) put(ways);
        }
        Func<string, UIElement, Border> card = (name, x) => { var h = UI.Text(name, 11.5, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(0, 0, 0, 5); return new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(16, 12, 14, 13), Margin = new Thickness(0, 0, 8, 8), Child = new StackPanel { Children = { h, x } } }; };
        if (p.Article.Length > 0) { var t = UI.Text(p.Article, 16, UI.White, FontWeights.Bold); t.TextWrapping = TextWrapping.Wrap; var c = card("Article of the day", new StackPanel { Children = { t, Words(p.Text, 12.5, UI.Grey, 5) } }); if (p.Link.Length > 0) { c.Cursor = Cursors.Hand; c.ToolTip = "Read it"; c.MouseLeftButtonUp += (s, e) => { Close(); AppId.Launch(p.Link); }; } put(c); }
        if (p.Facts.Count > 0) { var l = new StackPanel(); foreach (string f in p.Facts) { var d = new DockPanel { Margin = new Thickness(0, 3, 0, 4) }; d.Children.Add(new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = UI.Accent, Margin = new Thickness(0, 7, 10, 0), VerticalAlignment = VerticalAlignment.Top }); d.Children.Add(Words(f, 12.5, UI.White, 4)); l.Children.Add(d); } put(card("Did you know?", l)); }
        if (p.Read.Count > 0) { var w = new WrapPanel(); foreach (var r in p.Read) { var x = r; w.Children.Add(Kit.Pill(x.Item1.Length > 34 ? x.Item1.Substring(0, 33) + "\u2026" : x.Item1, () => { Close(); AppId.Launch(x.Item2); })); } put(card("What everybody reads", w)); }
    }
}
