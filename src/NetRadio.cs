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
using System.Windows.Threading;
using WP = Windows.Media.Playback;

// Internet radio. The stations come from radio-browser.info, a free list kept by its listeners; the sound comes straight from the station. Windows' own player plays it, so it stands in the notch like any song.
static class NetRadio
{
    public class Station { public string Name = "", Url = "", Tags = "", Land = ""; public int Rate; }
    static readonly string File_ = Path.Combine(Settings.DataDir, "radio.txt"); static List<Station> kept; public static event Action Changed; static WP.MediaPlayer player; static DispatcherTimer late; public static Station Now; public static string Says = "";   // Says: what is wrong, or that it connects
    public static List<Station> Kept { get { return kept ?? (kept = Settings.Lines(File_).Select(Read).Where(s => s != null).ToList()); } }
    static string One(string s) { return Regex.Replace(s ?? "", @"[\t\r\n]+", " ").Trim(); } internal static string Write(Station s) { return One(s.Url) + "\t" + One(s.Name) + "\t" + One(s.Tags) + "\t" + One(s.Land) + "\t" + s.Rate; }
    internal static Station Read(string l) { var p = l.Split('\t'); int r; return p.Length == 5 && Good(p[0]) && p[1].Length > 0 && int.TryParse(p[4], out r) ? new Station { Url = p[0], Name = p[1], Tags = p[2], Land = p[3], Rate = r } : null; }
    internal static bool Good(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && !Regex.IsMatch(u.AbsolutePath, @"\.(m3u8?|pls|asx|xspf)$", RegexOptions.IgnoreCase); }
    public static bool Has(Station s) { return Kept.Any(k => k.Url == s.Url); }
    public static void Keep(Station s) { if (Kept.RemoveAll(k => k.Url == s.Url) == 0) Kept.Insert(0, s); Settings.Write(File_, Kept.Select(Write)); Tell(); } static void Tell() { if (Changed != null) Changed(); }

    // what the list answers, without the ones that can't be played and the same station twice
    internal static List<Station> Parse(string json)
    {
        var l = new List<Station>(); foreach (var o in (ArrayList)new JavaScriptSerializer { MaxJsonLength = 8000000 }.Deserialize<ArrayList>(json)) { var d = o as Dictionary<string, object>; if (d == null) continue; Func<string, string> g = k => { object v; return d.TryGetValue(k, out v) && v != null ? One(Convert.ToString(v, CultureInfo.InvariantCulture)) : ""; }; string url = g("url_resolved").Length > 0 ? g("url_resolved") : g("url"), name = g("name"); if (!Good(url) || name.Length == 0 || g("hls") == "1" || !Regex.IsMatch(g("codec"), "MP3|AAC", RegexOptions.IgnoreCase) || l.Any(s => s.Url == url || s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue; int rate; int.TryParse(g("bitrate"), out rate); l.Add(new Station { Name = name.Length > 80 ? name.Substring(0, 80) : name, Url = url, Tags = string.Join(", ", g("tags").Split(',').Select(t => t.Trim()).Where(t => t.Length > 1).Take(3)), Land = g("countrycode"), Rate = rate }); } return l;
    }
    public static async Task<List<Station>> Ask(string way)
    {
        Exception last = null; foreach (string server in new[] { "de1", "all" }) try { using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(9) }) { http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "G-Notch"); return Parse(await http.GetStringAsync("https://" + server + ".api.radio-browser.info/json/stations/search?limit=60&hidebroken=true&order=clickcount&reverse=true&" + way)); } } catch (Exception e) { last = e; } App.Log("radio: " + last.Message); return null;
    }

    public static double Volume { get { return Settings.Num("radio.volume", .6, 0, 1); } set { Settings.Set("radio.volume", Math.Round(value, 2)); if (player != null) player.Volume = value * value; } }
    public static void Play(Station s)
    {
        Podcasts.Stop(); Stop(); Now = s; Says = "Connecting\u2026"; Settings.Set("radio.last", Write(s).Replace('\t', '|')); try
        {
            var p = player = new WP.MediaPlayer { Volume = Volume * Volume }; var item = new WP.MediaPlaybackItem(Windows.Media.Core.MediaSource.CreateFromUri(new Uri(s.Url))); var show = item.GetDisplayProperties(); show.Type = Windows.Media.MediaPlaybackType.Music; show.MusicProperties.Title = s.Name; show.MusicProperties.Artist = "Radio"; item.ApplyDisplayProperties(show); Dress(item, show, s);
            p.MediaFailed += (o, e) => { string why = e.Error + " " + e.ErrorMessage; App.UI.BeginInvoke(new Action(() => { if (player == p) Fail("This station does not answer", why); })); }; p.PlaybackSession.PlaybackStateChanged += (o, e) => App.UI.BeginInvoke(new Action(() => { if (player != p) return; var st = p.PlaybackSession.PlaybackState; if (st == WP.MediaPlaybackState.Playing) { Says = ""; late.Stop(); } else if (st == WP.MediaPlaybackState.Paused) Says = "Paused"; Tell(); }));
            p.Source = item; p.Play(); if (late == null) { late = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; late.Tick += (o, e) => Fail("This station takes too long", "15 seconds"); } late.Stop(); late.Start();
        }
        catch (Exception e) { Fail("Windows can't play it", e.Message); } Tell();
    }
    internal static async void Test() { Settings.Hold("radio.volume", "0"); var l = await Ask("tag=lofi"); App.Log("radio test: " + (l == null ? "no answer" : l.Count + " stations")); if (l == null || l.Count == 0) return; for (int i = 0; i < Math.Min(3, l.Count); i++) { Play(l[i]); for (int k = 0; k < 32 && On && Says.Length > 0; k++) await Task.Delay(250); App.Log("radio test: " + l[i].Name + ": " + (On ? player.PlaybackSession.PlaybackState + " " + Says : "stopped, " + Says)); await Task.Delay(2500); if (On) App.Log("radio test: heard " + player.PlaybackSession.Position); Stop(); await Task.Delay(400); } }   // silent, from the trace commands
    public static Color Tone(Station s) { return Money.Tones[Math.Abs(s.Name.Sum(c => c)) % 7]; } public static string Letter(Station s) { return s.Name.Where(char.IsLetterOrDigit).Select(c => char.ToUpper(c).ToString()).FirstOrDefault() ?? "\u266A"; }
    // what the notch shows as its cover: the letter in its colour, with waves going out
    static byte[] Cover(Station s)
    {
        const int n = 240; var v = new DrawingVisual(); var c = Tone(s); using (var d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(Theme.Shade(c, .25, 255), Theme.Shade(c, -.45, 255), 60), null, new Rect(0, 0, n, n)); for (int i = 1; i <= 4; i++) d.DrawEllipse(null, new Pen(Mat.S(Color.FromArgb((byte)(110 - i * 22), 255, 255, 255)), 5), new Point(n / 2, n / 2), 34 + i * 26, 34 + i * 26); d.DrawEllipse(Mat.S(Color.FromArgb(0x50, 0, 0, 0)), null, new Point(n / 2, n / 2), 50, 50); var f = new FormattedText(Letter(s), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 62, Brushes.White); d.DrawText(f, new Point((n - f.Width) / 2, (n - f.Height) / 2)); }
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
    }
    static Windows.Storage.Streams.InMemoryRandomAccessStream dress;   // Windows reads it when it likes, so it must stay
    static async void Dress(WP.MediaPlaybackItem item, WP.MediaItemDisplayProperties show, Station s) { try { var into = new Windows.Storage.Streams.InMemoryRandomAccessStream(); using (var pen = new Windows.Storage.Streams.DataWriter(into)) { pen.WriteBytes(Cover(s)); await WinRt.Run(pen.StoreAsync()); pen.DetachStream(); } dress = into; show.Thumbnail = Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(into); item.ApplyDisplayProperties(show); } catch (Exception e) { App.Log("radio cover: " + e.Message); } }
    static void Fail(string says, string why) { App.Log("radio: " + why); var was = Now; Stop(); Now = was; Says = says; Tell(); }
    public static bool On { get { return player != null; } } public static void Stop() { if (late != null) late.Stop(); if (player != null) { var p = player; player = null; try { p.Pause(); p.Source = null; p.Dispose(); } catch (Exception e) { App.Log("radio: " + e.Message); } } Now = null; Says = ""; Tell(); }
    public static Station Last { get { return Read(Settings.Get("radio.last", "").Replace('|', '\t')); } } public static string State { get { return On ? Now.Name : Kept.Count > 0 ? Kept.Count + " saved" : "From all over the world"; } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (On && Regex.IsMatch(q, "^(stop( the)? radio|radio( off| stop)?)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE71A", Text = "Stop the radio", Kind = Now.Name, Act = Stop }; var m = Regex.Match(q, "^radio(?: (.+))?$", RegexOptions.IgnoreCase); if (!m.Success || m.Groups[1].Value == "off" || m.Groups[1].Value == "stop") yield break; string w = m.Groups[1].Value.Trim(); foreach (var s in Kept.Where(k => w.Length > 1 && k.Name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(2)) { var x = s; yield return new Orders.Order { Glyph = "\uE768", Text = "Play " + x.Name, Kind = "Radio", Act = () => Play(x) }; }
        var l = Last; if (w.Length == 0 && l != null && !On) yield return new Orders.Order { Glyph = "\uE768", Text = "Play " + l.Name, Kind = "Last station", Act = () => Play(l) }; yield return new Orders.Order { Glyph = "\uEC05", Text = w.Length == 0 ? "Radio" : "Find radio stations: " + w, Kind = "Internet radio", Act = () => App.Open(new RadioPanel(w)) };
    }
}

class RadioPanel : DropPanel
{
    static readonly string[] Tabs = { "Saved", "Popular", "Near you", "Lofi", "Jazz", "Classical", "Bollywood", "News" }; readonly WrapPanel tabs = new WrapPanel { Margin = new Thickness(0, 10, 0, 8) }; readonly StackPanel list = new StackPanel(); readonly TextBox find = Kit.Input("Find a station or a kind of music"); readonly Border bar; readonly TextBlock name = UI.Text("", 14, UI.White, FontWeights.SemiBold), says = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); readonly Waves waves = new Waves(); readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; int tab, turn; List<NetRadio.Station> shown = new List<NetRadio.Station>(); string note = "";
    public RadioPanel(string look) : base(470)
    {
        Title = "Radio"; ConfigWindow.ThinBars(this); tab = NetRadio.Kept.Count > 0 ? 0 : 1; Body.Children.Add(find); foreach (string t in Tabs) { int n = tabs.Children.Count; var b = Kit.Pill(t, () => { tab = n; find.Text = ""; Load_(); }); ((FrameworkElement)b.Child).Margin = new Thickness(9, 5, 9, 5); b.Margin = new Thickness(0, 0, 4, 4); tabs.Children.Add(b); } Body.Children.Add(tabs); Body.Children.Add(new ScrollViewer { Content = list, Height = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var d = new DockPanel { Margin = new Thickness(12, 10, 8, 10) }; DockPanel.SetDock(waves, Dock.Left); d.Children.Add(waves); var stop = UI.IconButton("\uE71A", 13, NetRadio.Stop, "Stop"); DockPanel.SetDock(stop, Dock.Right); d.Children.Add(stop); name.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(new StackPanel { Margin = new Thickness(12, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Children = { name, says } }); var vol = new BarSlider("\uE767") { Value = NetRadio.Volume, Margin = new Thickness(0, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(vol, "Volume of the radio"); vol.Changed += v => NetRadio.Volume = v; bar = new Border { Margin = new Thickness(0, 10, 0, 0), Child = new StackPanel { Children = { new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Margin = new Thickness(0, 0, 0, 8), Child = d }, vol } } }; Body.Children.Add(bar);
        find.TextChanged += (s, e) => { wait.Stop(); wait.Start(); }; wait.Tick += (s, e) => { wait.Stop(); Load_(); }; NetRadio.Changed += Show_; Closed += (s, e) => { NetRadio.Changed -= Show_; wait.Stop(); }; Loaded += (s, e) => find.Focus(); find.Text = look ?? ""; wait.Stop(); Load_();
    }
    async void Load_()
    {
        int my = ++turn; string q = find.Text.Trim(); note = ""; if (q.Length == 0 && tab == 0) { shown = NetRadio.Kept.ToList(); note = shown.Count == 0 ? "Press the heart of a station and it is kept here." : ""; Show_(); return; } if (App.Shooting) { Show_(); return; } shown = new List<NetRadio.Station>(); note = "Looking\u2026"; Show_(); string land = "US"; try { var r = Zones.Land; if (r != null) land = r.TwoLetterISORegionName; } catch (Exception) { }
        List<NetRadio.Station> l; if (q.Length > 0) { var both = await Task.WhenAll(NetRadio.Ask("name=" + Uri.EscapeDataString(q)), NetRadio.Ask("tag=" + Uri.EscapeDataString(q.ToLowerInvariant()))); l = both.All(x => x == null) ? null : both.Where(x => x != null).SelectMany(x => x).GroupBy(x => x.Url).Select(g => g.First()).Take(80).ToList(); } else l = await NetRadio.Ask(tab == 1 ? "" : tab == 2 ? "countrycode=" + land : "tag=" + Tabs[tab].ToLowerInvariant()); if (my != turn) return; shown = l ?? new List<NetRadio.Station>(); note = l == null ? "The list of stations does not answer. Are you online?" : l.Count == 0 ? "No station by that name." : ""; Show_();
    }
    internal void Try(List<NetRadio.Station> l) { shown = l; tab = 1; NetRadio.Now = l[0]; Show_(); }   // for pictures
    void Show_()
    {
        bool all = find.Text.Trim().Length > 0; for (int i = 0; i < tabs.Children.Count; i++) { var b = (Border)tabs.Children[i]; bool on = !all && i == tab; b.Background = on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; } var now = NetRadio.Now; bar.Visibility = now == null ? Visibility.Collapsed : Visibility.Visible; if (now != null) { name.Text = now.Name; says.Text = NetRadio.Says.Length > 0 ? NetRadio.Says : now.Tags.Length > 0 ? now.Tags : "On air"; } waves.On = now != null && NetRadio.Says.Length == 0; if (tab == 0 && !all) shown = NetRadio.Kept.ToList();
        list.Children.Clear(); if (note.Length > 0) { var t = UI.Text(note, 13, UI.Grey, FontWeights.Normal); t.Margin = new Thickness(4); list.Children.Add(t); } foreach (var x in shown)
        {
            var s = x; bool here = now != null && now.Url == s.Url; var d = new DockPanel { Margin = new Thickness(10, 8, 5, 8) }; var letter = UI.Text(NetRadio.Letter(s), 16, Brushes.White, FontWeights.Bold); letter.HorizontalAlignment = HorizontalAlignment.Center; letter.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Margin = new Thickness(0, 0, 11, 0), Background = Mat.Down(Theme.Shade(NetRadio.Tone(s), .2, 255), Theme.Shade(NetRadio.Tone(s), -.15, 255)), BorderBrush = Mat.S(Color.FromArgb(0x40, 255, 255, 255)), BorderThickness = new Thickness(1), Child = letter });
            bool has = NetRadio.Has(s); var heart = UI.IconButton(has ? "\uEB52" : "\uEB51", 14, () => NetRadio.Keep(s), has ? "Take it off your stations" : "Keep this station"); DockPanel.SetDock(heart, Dock.Right); d.Children.Add(heart); var n = UI.Text(s.Name, 13.5, UI.White, FontWeights.SemiBold); n.TextTrimming = TextTrimming.CharacterEllipsis; var u = UI.Text(string.Join(" \u00B7 ", new[] { s.Land, s.Rate > 0 ? s.Rate + " kbit/s" : "", s.Tags }.Where(k => k.Length > 0)), 11, UI.Grey, FontWeights.Normal); u.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { n, u } }); var card = UI.Clickable(d, 16, () => { if (NetRadio.On && NetRadio.Now.Url == s.Url) NetRadio.Stop(); else NetRadio.Play(s); }, null); System.Windows.Automation.AutomationProperties.SetName(card, s.Name); card.Background = here ? Mat.S(Color.FromArgb(0x48, UI.Accent.Color.R, UI.Accent.Color.G, UI.Accent.Color.B)) : UI.Tile; card.Margin = new Thickness(0, 0, 6, 6); list.Children.Add(card);
        }
    }
    // five bars that swing while it plays, and lie down when it stops
    class Waves : FrameworkElement
    {
        double t, up, last; bool on; readonly SpringRun run; public bool On { set { if (on == value) return; on = value; if (Motions.Any) run.Go(); else { up = on ? 1 : 0; InvalidateVisual(); } } }
        public Waves() { Width = 34; Height = 34; run = new SpringRun(dt => { t += dt; last += dt; up += ((on ? 1 : 0) - up) * Math.Min(1, dt * 6); if (last > 1 / 40.0) { last = 0; InvalidateVisual(); } return IsLoaded && (on && Motions.Full || Math.Abs((on ? 1 : 0) - up) > .01); }); Loaded += (s, e) => { if (on && Motions.Any) run.Go(); }; Unloaded += (s, e) => run.Stop(); }
        protected override void OnRender(DrawingContext d) { for (int i = 0; i < 5; i++) { double h = 4 + up * (12 + 12 * Math.Sin(t * (3.1 + i * .9) + i * 1.7) * Math.Sin(t * 1.3 + i)); h = Math.Max(4, h); d.DrawRoundedRectangle(UI.Accent, null, new Rect(3 + i * 6, 17 - h / 2, 4, h), 2, 2); } }
    }
}
