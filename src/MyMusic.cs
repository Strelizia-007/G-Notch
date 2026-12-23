using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Your month in music: how long each song played, and how much on each day. One small text file per month, this month's
// and the one before; it never leaves this PC. Fed by Recap's own look every 20 seconds, while Recap is on.
static class MyMusic
{
    public class Song { public string Title, Artist; public int Sec; }
    public class Month
    {
        public DateTime First; public readonly Dictionary<string, Song> Songs = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase); public readonly int[] Days = new int[31];
        public int Total { get { return Days.Sum(); } }
        public int Best { get { return Total == 0 ? -1 : Array.IndexOf(Days, Days.Max()); } }
        public int Since { get { return Array.FindIndex(Days, d => d > 0); } }
        public List<Song> Top { get { return Songs.Values.OrderByDescending(s => s.Sec).Take(5).ToList(); } }
        public List<Song> Artists { get { return Songs.Values.GroupBy(s => s.Artist, StringComparer.OrdinalIgnoreCase).Select(g => new Song { Artist = g.Key, Title = g.Count() + (g.Count() == 1 ? " song" : " songs"), Sec = g.Sum(s => s.Sec) }).OrderByDescending(s => s.Sec).Take(5).ToList(); } }
        public bool Thin { get { return Total < 1800 || Songs.Count < 3; } }
        public void Add(int day, string title, string artist, int sec)
        {
            string key = title + "\t" + artist; Song s; if (!Songs.TryGetValue(key, out s)) Songs[key] = s = new Song { Title = title, Artist = artist }; s.Sec += sec; Days[day - 1] += sec;
        }
        public string[] Lines() { return Days.Select((s, i) => "day\t" + (i + 1) + "\t" + s).Where(l => !l.EndsWith("\t0")).Concat(Songs.Values.Select(s => "song\t" + s.Title + "\t" + s.Artist + "\t" + s.Sec)).ToArray(); }
        public static Month Of(DateTime at, IEnumerable<string> lines)
        {
            var m = new Month { First = new DateTime(at.Year, at.Month, 1) }; int n, d;
            foreach (var l in lines)
            {
                var p = l.Split('\t'); if (!int.TryParse(p[p.Length - 1], out n) || n <= 0) continue;
                if (p[0] == "day" && p.Length == 3 && int.TryParse(p[1], out d) && d > 0 && d < 32) m.Days[d - 1] = n; else if (p[0] == "song" && p.Length == 4) m.Songs[p[1] + "\t" + p[2]] = new Song { Title = p[1], Artist = p[2], Sec = n };
            }
            return m;
        }
    }
    static Month now; static DateTime last, saved; static bool played, writing;
    static string PathOf(DateTime m) { return Path.Combine(Settings.DataDir, "music-" + m.ToString("yyyy-MM", CultureInfo.InvariantCulture) + ".txt"); }
    static string Plain(string s) { return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim(); }
    static Month Read(DateTime m) { try { string f = PathOf(m); return Month.Of(m, File.Exists(f) ? File.ReadAllLines(f) : new string[0]); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("month in music: " + e.Message); return null; } }
    public static Month Now { get { var today = DateTime.Today; if (now == null || now.First.Month != today.Month || now.First.Year != today.Year) now = Read(today); return now ?? new Month { First = today.AddDays(1 - today.Day) }; } }
    public static Month Before { get { return Read(Now.First.AddMonths(-1)) ?? new Month { First = Now.First.AddMonths(-1) }; } }

    // the time since the last look goes to what is playing now; a longer gap means the PC slept, so it counts for nothing
    internal static void Heard()
    {
        var at = DateTime.Now; double gap = (at - last).TotalSeconds; bool was = played; last = at; played = Settings.Bool("recap.on", true) && Media.HasSession && Media.Playing && Media.Artist.Length > 0;
        if (!played || !was || gap <= 0 || gap > 45) return;
        var m = Now; if (now == null) return;   // the file is there but could not be read: never write over it
        m.Add(at.Day, Plain(Media.Title), Plain(Media.Artist), (int)Math.Round(gap)); if (writing || (at - saved).TotalSeconds < 60 && at.Day == saved.Day) return;
        writing = true; saved = at; var lines = m.Lines(); var first = m.First; Task.Run(() => { try { Save(PathOf(first), lines); Sweep(first); } catch (Exception e) { App.Log("month in music: " + e.Message); } writing = false; });
    }
    internal static void Save(string file, string[] lines) { Settings.Write(file, lines); }
    static void Sweep(DateTime first) { string old = Path.GetFileName(PathOf(first.AddMonths(-1))); foreach (var f in Directory.GetFiles(Settings.DataDir, "music-????-??.txt")) if (string.CompareOrdinal(Path.GetFileName(f), old) < 0) File.Delete(f); }

    internal static Month Sample()
    {
        var m = new Month { First = new DateTime(2026, 12, 1) }; var rnd = new Random(4); var l = new[] { "Harbour Lights|Paper Coast", "Marigold Afternoon|The Quiet Ferns", "Slow Trains North|Paper Coast", "Copper Rain|Lena Marsh", "Window Seat|Oslo Tapes", "Half a Moon|The Quiet Ferns", "Salt and Cedar|Paper Coast", "Night Bus|Kite Season" };
        for (int d = 3; d < 23; d++) for (int i = 0; i < l.Length; i++) { var p = l[i].Split('|'); if (rnd.Next(10) < 8 - i / 2) m.Add(d, p[0], p[1], (d == 12 ? 3 : 1) * (150 + rnd.Next(900) / (i + 1))); }
        return m;
    }
    internal static void Test(Action<string, bool> check)
    {
        var m = new Month { First = new DateTime(2026, 12, 1) }; m.Add(3, "A", "X", 100); m.Add(4, "a", "x", 200); m.Add(4, "B", "X", 50); m.Add(5, "C", "Y", 320); var r = Month.Of(m.First, m.Lines().Concat(new[] { "song\tbroken", "", "day\t40\t9", "song\tD\tZ\t-4" }));
        check("month in music: adds up, survives its file, and skips broken lines", r.Total == 670 && r.Songs.Count == 3 && r.Top[0].Title == "C" && r.Top[1].Sec == 300 && r.Artists[0].Artist == "X" && r.Artists[0].Sec == 350 && r.Best == 4 && r.Since == 2 && r.Thin && !Sample().Thin && new Month().Best == -1);
        string f = Path.Combine(Path.GetTempPath(), "germu-month.txt"); Save(f, m.Lines()); Save(f, new[] { "day\t1\t5" }); check("month in music: the file is replaced whole", File.ReadAllText(f).Trim() == "day\t1\t5" && !File.Exists(f + ".new")); File.Delete(f);
    }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        snap(new MusicPanel(Sample()), 400, Path.Combine(dir, "month.png")); var few = new Month { First = new DateTime(2026, 12, 1) }; few.Add(23, "Harbour Lights", "Paper Coast", 720); snap(new MusicPanel(few), 400, Path.Combine(dir, "month-thin.png")); snap(new MusicPanel(new Month { First = few.First }), 400, Path.Combine(dir, "month-none.png"));
        var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; foreach (double t in new[] { .12, .35, .6, .85, 1.1, 1.4, 1.8, 3 }) { var p = new MusicPanel(Sample()); p.At(t); var c = (FrameworkElement)p.Content; p.Content = null; c.Width = 400; row.Children.Add(c); } snap(new Window { Content = row }, 4 * 412, Path.Combine(dir, "month-strip.png"));
    }
}

// The month as a mixtape: the reels run and the tape winds over while the hours count up, and its label is written by hand
class MusicPanel : DropPanel
{
    readonly MyMusic.Month m; readonly TextBlock big = UI.Text("", 30, UI.White, FontWeights.Light); readonly List<ScaleTransform> bars = new List<ScaleTransform>(); readonly List<ScaleTransform> days = new List<ScaleTransform>(); Mixtape tape; DateTime began; bool moving;
    public MusicPanel() : this(MyMusic.Now) { }
    internal MusicPanel(MyMusic.Month month) : base(400)
    {
        m = month; string name = m.First.ToString("MMMM"); int total = m.Total; Body.Children.Add(Kit.Title("Your month in music"));
        if (total < 60) { Body.Children.Add(Say(Settings.Bool("recap.on", true) ? "Nothing counted in " + name + " yet. Play some music, and your month appears here." : "Counting is off. Turn on Recap in Notch > Extras to count what you listen to.", 13, UI.White, 0, 14)); }
        else
        {
            tape = new Mixtape(name, m.Songs.Count + (m.Songs.Count == 1 ? " song" : " songs")) { Width = 176, Height = 112, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(3), Margin = new Thickness(8, 0, 2, 0) }; DockPanel.SetDock(tape, System.Windows.Controls.Dock.Right);
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(big); left.Children.Add(Say("of music in " + name + (m.Since > 0 ? ", counted since the " + Nth(m.Since + 1) : ""), 12.5, UI.Grey, 2, 0));
            Body.Children.Add(new DockPanel { Children = { tape, left }, Margin = new Thickness(2, 0, 0, 14) });
            if (m.Thin) Body.Children.Add(Say("Not much to go on yet. The list gets better the more you listen.", 12.5, UI.White, 0, 12)); else Body.Children.Add(DayRow());
            Body.Children.Add(List("Songs", m.Top, false)); if (m.Artists.Count > 1 || !m.Thin) Body.Children.Add(List("Artists", m.Artists, true));
        }
        var foot = new WrapPanel(); foot.Children.Add(Kit.Pill("Today", () => App.Open(new RecapPanel())));
        if (month == MyMusic.Now) { var b = MyMusic.Before; if (b.Total >= 60) foot.Children.Add(Kit.Pill(b.First.ToString("MMMM"), () => { Close(); App.Open(new MusicPanel(b)); })); } Body.Children.Add(foot);
        At(9); Loaded += (s, e) => { if (tape == null || !Motions.Full) return; began = DateTime.UtcNow; At(0); moving = true; CompositionTarget.Rendering += Frame; }; Closed += (s, e) => Stop();
    }
    static TextBlock Say(string s, double size, Brush ink, double above, double below) { var t = UI.Text(s, size, ink, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, above, 2, below); return t; }
    internal static string Nth(int d) { return d + (d % 10 == 1 && d != 11 ? "st" : d % 10 == 2 && d != 12 ? "nd" : d % 10 == 3 && d != 13 ? "rd" : "th"); }
    static Brush Lit(byte top, byte low) { var b = new LinearGradientBrush(Color.FromArgb(top, 255, 255, 255), Color.FromArgb(low, 255, 255, 255), 90); b.Freeze(); return b; }
    static Brush Accent(double angle) { var b = new LinearGradientBrush(Theme.Shade(Theme.Accent, .4, 255), Theme.Accent, angle); b.Freeze(); return b; }
    // a slim bar for every day; the brightest is the day with most music
    UIElement DayRow()
    {
        int n = DateTime.DaysInMonth(m.First.Year, m.First.Month), most = Math.Max(1, m.Days.Max()), best = m.Best; var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Height = 40, Margin = new Thickness(0, 0, 0, 0) }; Brush rest = Lit(0x96, 0x4A), none = UI.B(0x22FFFFFF), top = Accent(90);
        for (int i = 0; i < n; i++)
        {
            var up = new ScaleTransform(1, 1); days.Add(up); var bar = new Border { Height = m.Days[i] == 0 ? 3 : Math.Max(5, 40.0 * m.Days[i] / most), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(1.5, 0, 1.5, 0), Background = i == best ? top : m.Days[i] == 0 ? none : rest, RenderTransform = up, RenderTransformOrigin = new Point(.5, 1) };
            g.Children.Add(new Border { Background = Brushes.Transparent, Child = bar, ToolTip = m.Days[i] == 0 ? null : m.First.AddDays(i).ToString("ddd d") + ", " + ScreenTime.Says(m.Days[i]) });
        }
        return new StackPanel { Children = { g, Say("Most music on " + m.First.AddDays(best).ToString("dddd") + " the " + Nth(best + 1) + ", " + ScreenTime.Says(m.Days[best]), 12.5, UI.White, 7, 14) } };
    }
    UIElement List(string head, List<MyMusic.Song> l, bool artists)
    {
        var p = new StackPanel(); for (int i = 0; i < l.Count; i++)
        {
            var s = l[i]; string name = artists ? s.Artist : s.Title, more = artists ? s.Title : s.Artist; var time = UI.Text(ScreenTime.Says(s.Sec), 11.5, UI.Grey, FontWeights.Normal); time.VerticalAlignment = VerticalAlignment.Center; time.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(time, System.Windows.Controls.Dock.Right);
            var both = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontFamily = time.FontFamily, FontSize = 13, Foreground = UI.White, VerticalAlignment = VerticalAlignment.Center }; both.Inlines.Add(new System.Windows.Documents.Run(name) { FontWeight = FontWeights.SemiBold }); both.Inlines.Add(new System.Windows.Documents.Run("   " + more) { Foreground = UI.Grey, FontSize = 11.5 });
            var wide = new ScaleTransform(1, 1); bars.Add(wide); var bar = new Border { CornerRadius = new CornerRadius(1.5), Height = 3, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(4, 334.0 * s.Sec / l[0].Sec), Background = i == 0 ? Accent(0) : UI.B(0x66FFFFFF), RenderTransform = wide };
            p.Children.Add(new Grid { Height = 27, Margin = new Thickness(0, 0, 0, 1), ToolTip = name + "\n" + more, Children = { new DockPanel { Margin = new Thickness(0, 0, 0, 4), Children = { time, both } }, bar } });
        }
        var t = UI.Text(head, 11.5, UI.Grey, FontWeights.SemiBold); t.Margin = new Thickness(0, 0, 0, 3); p.Children.Insert(0, t); return new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 11, 14, 9), Margin = new Thickness(0, 0, 0, 10), Child = p };
    }
    internal void At(double t)   // seconds since it opened
    {
        if (tape == null) return; double k = 1 - Math.Pow(1 - Math.Max(0, Math.Min(1, (t - .1) / 1.5)), 3); big.Text = ScreenTime.Says(t > 1.7 ? m.Total : (int)(m.Total * k)); tape.At(t, k);
        for (int i = 0; i < days.Count; i++) days[i].ScaleY = Math.Max(0, GermuShow.Sp(t - .1 - i * .016, 12, .5)); for (int i = 0; i < bars.Count; i++) bars[i].ScaleX = Math.Max(0, GermuShow.Sp(t - .2 - i * .045, 10, .92));
    }
    void Frame(object s, EventArgs e) { double t = (DateTime.UtcNow - began).TotalSeconds; At(t); if (t > 2.4) { At(9); Stop(); } }
    void Stop() { if (moving) { moving = false; CompositionTarget.Rendering -= Frame; } }
}

// A small cassette in your accent colour, drawn in the real millimetres (100.4 x 63.8) like the desktop scene's
class Mixtape : Viewbox
{
    const double L = 29, R = 71.4, Y = 32, Min = 10.6, Max = 20.4; static readonly FontFamily Hand = new FontFamily("Segoe Print, Ink Free, Segoe UI"); readonly RotateTransform[] turn = { new RotateTransform(), new RotateTransform() }; readonly ScaleTransform[] wound = { new ScaleTransform(), new ScaleTransform() }; readonly ScaleTransform pen = new ScaleTransform(1, 1);
    static Brush Go(Color a, Color b, double angle) { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }
    static Color C(uint c) { return Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static Pen P(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
    static System.Windows.Controls.Image Pic(double x, double y, double w, double h, Action<DrawingContext> draw)
    {
        var d = new DrawingGroup(); using (var c = d.Open()) { c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); draw(c); } d.ClipGeometry = new RectangleGeometry(new Rect(0, 0, w, h)); d.Freeze(); var s = new DrawingImage(d); s.Freeze(); var i = new System.Windows.Controls.Image { Source = s, Width = w, Height = h, Stretch = Stretch.Fill }; Canvas.SetLeft(i, x); Canvas.SetTop(i, y); return i;
    }
    static void Screw(DrawingContext c, double x, double y) { c.DrawEllipse(Go(C(0xFFF4F4F6), C(0xFF606168), 45), P(UI.B(0x66000000), .4), new Point(x, y), 1.5, 1.5); c.DrawLine(P(UI.B(0xCC1A1A1E), .4), new Point(x - .9, y - .5), new Point(x + .9, y + .5)); c.DrawLine(P(UI.B(0xCC1A1A1E), .4), new Point(x + .5, y - .9), new Point(x - .5, y + .9)); }
    public Mixtape(string name, string under, Color? dye = null)   // dye: a song's own tape, in its cover's colour
    {
        var a = dye ?? Theme.Accent; Func<double, byte, Color> t = (k, alpha) => Color.FromArgb(alpha, (byte)Math.Min(255, a.R * k), (byte)Math.Min(255, a.G * k), (byte)Math.Min(255, a.B * k)); var all = new Canvas { Width = 100.4, Height = 65.5 }; Child = all; var shell = new Rect(.4, .4, 99.6, 63);
        all.Children.Add(Pic(0, 0, 100.4, 65.5, c =>
        {
            for (int i = 0; i < 4; i++) c.DrawRoundedRectangle(UI.B(0x24000000), null, new Rect(.2 + i * .3, 1 + i * .5, 99.8 - i * .6, 64.2 - i * .5), 4, 4);
            c.DrawRoundedRectangle(UI.B(0xFF17181C), null, shell, 3.6, 3.6); c.DrawRoundedRectangle(Go(t(.8, 0xB8), t(.5, 0xA0), 55), null, shell, 3.6, 3.6); foreach (double x in new[] { L, R }) c.DrawEllipse(null, P(UI.B(0x1EFFFFFF), .5), new Point(x, Y), 21.6, 21.6);
        }));
        for (int n = 0; n < 2; n++)
        {
            double x = n == 0 ? L : R; var pack = Pic(x - Max, Y - Max, 2 * Max, 2 * Max, c =>
            {
                var o = new Point(Max, Max); c.DrawEllipse(UI.B(0xFF38241A), null, o, Max, Max); for (double r = 11; r < Max; r += .62) c.DrawEllipse(null, P(UI.B((int)(r * 10) % 3 == 0 ? 0x40E2AA80u : 0x50000000u), .24), o, r, r);
                foreach (double at in new[] { -.9, 2.3 }) { var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(o, true, true); s.LineTo(new Point(Max + Max * Math.Cos(at), Max + Max * Math.Sin(at)), false, false); s.ArcTo(new Point(Max + Max * Math.Cos(at + .42), Max + Max * Math.Sin(at + .42)), new Size(Max, Max), 0, false, SweepDirection.Clockwise, false, false); } g.Freeze(); c.DrawGeometry(UI.B(0x2CFFE2C8), null, g); }
            });
            pack.RenderTransformOrigin = new Point(.5, .5); pack.RenderTransform = wound[n]; all.Children.Add(pack);
            var hub = Pic(x - 10.8, Y - 10.8, 21.6, 21.6, c =>
            {
                var o = new Point(10.8, 10.8); c.DrawEllipse(Go(C(0xFFFFFDF7), C(0xFFBDB8AC), 60), P(UI.B(0x55000000), .3), o, 10.6, 10.6); c.DrawEllipse(UI.B(0xFF101014), P(UI.B(0x55000000), .3), o, 5.6, 5.6);
                for (int i = 0; i < 6; i++) { c.PushTransform(new RotateTransform(i * 60, 10.8, 10.8)); c.DrawRoundedRectangle(UI.B(0xFFECE8DE), null, new Rect(10.05, 4.7, 1.5, 2.6), .4, .4); c.DrawEllipse(UI.B(0x30000000), null, new Point(10.8, 2.6), .85, .85); c.Pop(); }
                c.DrawLine(P(UI.B(0xAA463728), .4), new Point(8.6, .6), new Point(9.4, 3.8)); c.DrawLine(P(UI.B(0xAA463728), .4), new Point(13, .6), new Point(12.2, 3.8));
            });
            hub.RenderTransformOrigin = new Point(.5, .5); hub.RenderTransform = turn[n]; all.Children.Add(hub);
        }
        all.Children.Add(Pic(0, 0, 100.4, 63.8, c =>
        {
            c.DrawGeometry(Go(t(1.15, 0x50), t(.8, 0x38), 55), null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(shell, 3.6, 3.6), new GeometryGroup { FillRule = FillRule.Nonzero, Children = { new EllipseGeometry(new Point(L, Y), 6.4, 6.4), new EllipseGeometry(new Point(R, Y), 6.4, 6.4) } }));
            var foot = Geometry.Parse("M17,63.4 L20.4,49.6 L80,49.6 L83.4,63.4 Z"); c.DrawGeometry(Go(t(1.1, 0x70), t(.45, 0x90), 90), P(UI.B(0x55FFFFFF), .35), foot); foreach (double x in new[] { 27.5, 38, 62.4, 72.9 }) c.DrawEllipse(UI.B(0xD008080B), null, new Point(x, x > 30 && x < 70 ? 59.4 : 58), x > 30 && x < 70 ? 1.4 : 2.1, x > 30 && x < 70 ? 1.4 : 2.1);
            c.DrawRoundedRectangle(UI.B(0x12FFFFFF), P(UI.B(0x70FFFFFF), .3), new Rect(41.6, 27, 17.2, 10), 1.2, 1.2); c.DrawRoundedRectangle(null, P(Go(C(0xD0FFFFFF), C(0x30FFFFFF), 80), .55), shell, 3.4, 3.4);
            c.DrawRoundedRectangle(UI.B(0x40000000), null, new Rect(8.6, 5.8, 83.6, 17), 1.1, 1.1); c.DrawRoundedRectangle(Go(C(0xFFFBF6E9), C(0xFFE8DFC9), 40), null, new Rect(8.4, 5.1, 83.6, 17), 1.1, 1.1); for (int i = 0; i < 3; i++) c.DrawRectangle(new SolidColorBrush(t(1.1 - i * .25, 235)), null, new Rect(8.4, 19.4 + i * .85, 83.6, .65));
            c.DrawLine(P(UI.B(0x483C5082), .18), new Point(11, 14.4), new Point(89, 14.4)); foreach (double x in new[] { 4.3, 96.1 }) { Screw(c, x, 4.3); Screw(c, x, 59.5); } Screw(c, 50.2, 46);
        }));
        var ink = UI.B(0xFF1C2542); var title = new TextBlock { Text = dye == null ? name + " mix" : name, FontFamily = Hand, FontSize = 7.6, Foreground = ink, LineHeight = 10, LineStackingStrategy = LineStackingStrategy.BlockLineHeight }; Canvas.SetLeft(title, 11.4); Canvas.SetTop(title, 5.1); title.Clip = new RectangleGeometry(new Rect(-1, -4, 80, 20)) { Transform = pen }; all.Children.Add(title); if (dye != null) { title.Measure(new Size(9999, 99)); if (title.DesiredSize.Width > 76) title.FontSize = Math.Max(4.4, 7.6 * 76 / title.DesiredSize.Width); if (name.Any(x => x > 0x2FF && char.IsLetter(x))) { title.FontSize = Math.Min(6.2, title.FontSize); Canvas.SetTop(title, 6.3); } title.MaxWidth = 78; title.TextTrimming = TextTrimming.CharacterEllipsis; }
        var small = new TextBlock { Text = under, FontFamily = Hand, FontSize = 4, Foreground = UI.B(0xFF3C4663), Clip = new RectangleGeometry(new Rect(-1, -4, 80, 20)) { Transform = pen } }; if (dye != null) { small.MaxWidth = 78; small.TextTrimming = TextTrimming.CharacterEllipsis; } Canvas.SetLeft(small, 11.6); Canvas.SetTop(small, 13.2); all.Children.Add(small); At(9, 1);
    }
    // k: how much of the tape has run over; the full reel turns slower than the empty one
    internal void At(double t, double k)
    {
        double f = .12 + .62 * k, q = Min * Min, s = Max * Max - q, a = Math.Sqrt(Max * Max - s * f), b = Math.Sqrt(q + s * f), wobble = 1.2 * Math.Exp(-Math.Max(0, t - 1.6) * 5) * Math.Sin(Math.Max(0, t - 1.6) * 16);
        wound[0].ScaleX = wound[0].ScaleY = a / Max; wound[1].ScaleX = wound[1].ScaleY = b / Max; double full = 24000 / s; turn[0].Angle = -full * 2 * (Max - a) + wobble * 9; turn[1].Angle = -full * 2 * (b - Min) + wobble * 9; pen.ScaleX = Math.Max(0, Math.Min(1, (t - .45) / .75));
    }
}
