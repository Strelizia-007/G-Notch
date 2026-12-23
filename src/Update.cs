using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Settings > General > Check for updates. New versions are releases on GitHub: one zip with the app and its files.
// Opening Settings > General asks GitHub for the newest version's number, at most every six hours, so the button there can say whether there is one.
// Nothing is downloaded until you press the button, and only this one project's releases ever are.
static class Update
{
    const string Repo = "https://api.github.com/repos/xJoyal/G-Notch/releases/latest", Files = "https://github.com/xJoyal/G-Notch/releases/download/";
    static readonly string Dir = Path.Combine(Settings.DataDir, "update");

    public class Info { public string Version = "", Date = "", Url = "", Sha = ""; public long Size; public List<string[]> News = new List<string[]>(); }

    // "- **Title:** text" and "- text" lines, as title and description
    internal static List<string[]> Bullets(string md)
    {
        var all = new List<string[]>();
        foreach (var raw in md.Replace("\r", "").Split('\n'))
        {
            string l = raw.Trim(); if (!l.StartsWith("- ")) continue; l = l.Substring(2).Replace("`", "").Trim(); string head = "";
            int end = l.StartsWith("**") ? l.IndexOf("**", 2) : -1; if (end > 0) { head = l.Substring(2, end - 2).Trim().TrimEnd(':'); l = l.Substring(end + 2).Trim(); }
            l = l.Replace("**", ""); all.Add(new[] { head, l.Length > 0 ? char.ToUpper(l[0]) + l.Substring(1) : l });
        }
        return all;
    }
    // this version's own part of CHANGELOG.md
    internal static Info Section(string md, string version)
    {
        var i = new Info { Version = version }; string date = ""; bool mine = false; var text = new List<string>();
        foreach (var l in md.Replace("\r", "").Split('\n'))
        {
            if (l.StartsWith("## ")) { if (mine) break; date = l.Substring(3).Trim(); }
            else if (l.StartsWith("### ")) { if (mine) break; mine = l.Substring(4).Trim() == version; if (mine) i.Date = date; }
            else if (mine) text.Add(l);
        }
        i.News = Bullets(string.Join("\n", text)); return i;
    }
    public static Info Mine()
    {
        string f = Path.Combine(Wallpaper.Root, "CHANGELOG.md"); var i = Section(File.Exists(f) ? File.ReadAllText(f) : "", App.Version);
        foreach (var x in new[] { "*.exe", "*.dll" }.SelectMany(p => Directory.GetFiles(Wallpaper.Root, p))) i.Size += new FileInfo(x).Length;
        foreach (var d in new[] { "effects", "extension", "phone", "thumbs", "docs" }) if (Directory.Exists(Path.Combine(Wallpaper.Root, d))) i.Size += Directory.GetFiles(Path.Combine(Wallpaper.Root, d), "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length);
        return i;
    }

    // v1.8 is 108, v1.10 is 110, v2.0 is 200; 0 for anything else
    internal static int Code(string v) { var p = (v ?? "").TrimStart('v').Split('.'); int a, b; return p.Length == 2 && int.TryParse(p[0], out a) && int.TryParse(p[1], out b) && a >= 0 && b >= 0 && b < 100 ? a * 100 + b : 0; }

    internal static Info Read(string json)
    {
        var d = new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.Deserialize<Dictionary<string, object>>(json);
        var i = new Info { Version = d["tag_name"] as string ?? "", News = Bullets(d["body"] as string ?? "") };
        DateTime at; if (DateTime.TryParse(d["published_at"] as string, CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) i.Date = at.ToString("yyyy-MM-dd");
        foreach (Dictionary<string, object> a in (System.Collections.IEnumerable)d["assets"])
        {
            string name = a["name"] as string ?? "", url = a["browser_download_url"] as string ?? "", dig = a.ContainsKey("digest") ? a["digest"] as string ?? "" : "";
            if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !url.StartsWith(Files, StringComparison.Ordinal)) continue;
            i.Url = url; i.Size = Convert.ToInt64(a["size"]); i.Sha = dig.StartsWith("sha256:") ? dig.Substring(7) : ""; break;
        }
        return i;
    }

    static HttpClient Web() { var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }; c.DefaultRequestHeaders.Add("User-Agent", "G-Notch"); return c; }

    // what the last look found: null as long as nobody has looked, "" when this is the newest version
    public static string Newer; static DateTime looked;
    public static async Task Know() { if (DateTime.UtcNow - looked < TimeSpan.FromHours(6)) return; try { await Look(); } catch (Exception e) { App.Log("update: " + (e.InnerException ?? e).Message); } }

    // the newest release, or null when you have it already
    public static async Task<Info> Look()
    {
        string json; using (var c = Web()) using (var r = await c.GetAsync(Repo))
        {
            if (r.StatusCode == System.Net.HttpStatusCode.NotFound) { looked = DateTime.UtcNow; Newer = ""; return null; }   // no release yet
            r.EnsureSuccessStatusCode(); json = await r.Content.ReadAsStringAsync();
        }
        var i = Read(json); bool more = Code(i.Version) > Code(App.Version); looked = DateTime.UtcNow; Newer = more ? i.Version : ""; return more ? i : null;
    }

    // Downloads, checks and unpacks next to the settings; returns the unpacked folder.
    public static async Task<string> Fetch(Info i, Action<double> progress)
    {
        if (i.Url.Length == 0 || i.Sha.Length != 64) throw new InvalidDataException("This release has no file G-Notch can check.");
        Clear(); Directory.CreateDirectory(Dir); string zip = Path.Combine(Dir, "G-Notch.zip"), into = Path.Combine(Dir, "new");
        using (var c = Web()) using (var r = await c.GetAsync(i.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            r.EnsureSuccessStatusCode(); long got = 0; var buf = new byte[1 << 16];
            using (var from = await r.Content.ReadAsStreamAsync()) using (var to = File.Create(zip))
                while (true)
                {
                    var next = from.ReadAsync(buf, 0, buf.Length); if (await Task.WhenAny(next, Task.Delay(30000)) != next) throw new IOException("The download stood still. Try again.");   // the time limit of the client ends at the first byte
                    int n = next.Result; if (n == 0) break; got += n; if (got > i.Size) throw new InvalidDataException("The download is larger than it should be."); await to.WriteAsync(buf, 0, n); progress(got / (double)i.Size);
                }
        }
        await Task.Run(() =>
        {
            using (var h = SHA256.Create()) using (var f = File.OpenRead(zip)) if (!string.Equals(BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""), i.Sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The download is damaged. Try again.");
            if (!Wallpaper.Clean(zip)) throw new InvalidDataException("Microsoft Defender stopped this download.");
            ZipFile.ExtractToDirectory(zip, into); File.Delete(zip);
            if (!File.Exists(Path.Combine(into, "GermuNotch.exe"))) throw new InvalidDataException("This release has no app in it.");
        });
        return into;
    }
    public static void Clear() { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); }

    // The new version puts itself in place once this one has closed, so a running file is never overwritten.
    public static void Install(string from)
    {
        string probe = Path.Combine(Wallpaper.Root, "update.tmp"); File.WriteAllText(probe, ""); File.Delete(probe);   // a folder G-Notch may not write to: say so now, not after closing
        Process.Start(new ProcessStartInfo(Path.Combine(from, "GermuNotch.exe"), "--install " + Process.GetCurrentProcess().Id + " \"" + Wallpaper.Root.TrimEnd('\\') + "\"") { UseShellExecute = false });
        Application.Current.Shutdown();
    }

    // Runs in the new version, from its own folder. Every file it replaces is kept until all are in place; if one fails, all go back.
    public static int Finish(string from, string root, int waitFor)
    {
        if (waitFor != 0) try { using (var p = Process.GetProcessById(waitFor)) p.WaitForExit(20000); } catch (ArgumentException) { }   // it has closed already
        string old = Path.Combine(Path.GetDirectoryName(from.TrimEnd('\\')), "old"); var done = new List<string>(); string problem = null;
        try
        {
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories).OrderBy(f => f.EndsWith("\\GermuNotch.exe", StringComparison.OrdinalIgnoreCase)))   // the app last: cut off half way, the old one still starts and offers the update again
            {
                string name = f.Substring(from.TrimEnd('\\').Length + 1), to = Path.Combine(root, name), keep = Path.Combine(old, name); if (name.StartsWith("data\\", StringComparison.OrdinalIgnoreCase)) continue;   // your settings are never in an update
                Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.CreateDirectory(Path.GetDirectoryName(keep));
                for (int n = 0; ; n++) try { if (File.Exists(to)) File.Copy(to, keep, true); done.Add(name); File.Copy(f, to + ".new", true); if (File.Exists(to)) File.Replace(to + ".new", to, null); else File.Move(to + ".new", to); break; } catch (Exception e) { if (n == 20 || !(e is IOException || e is UnauthorizedAccessException)) throw; System.Threading.Thread.Sleep(500); }
            }
        }
        catch (Exception x)
        {
            problem = x.Message; foreach (var name in done.Distinct()) try { string keep = Path.Combine(old, name), to = Path.Combine(root, name); File.Delete(to + ".new"); if (File.Exists(keep)) File.Copy(keep, to, true); else File.Delete(to); } catch (Exception) { }
        }
        try { File.AppendAllText(Path.Combine(root, "germu.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + "update: " + (problem ?? App.Version + " installed") + Environment.NewLine); } catch (IOException) { }
        return problem == null ? 0 : 1;
    }

    public static string Bytes(long n) { return n >= 1 << 20 ? (n / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB" : Math.Max(1, n / 1024) + " KB"; }
}

// The small update window, square with round corners, floating without a title bar: a picture, what changed, the details, and one button that says what it will do.
class UpdateWindow : Window
{
    static UpdateWindow open;
    public static void Open() { if (open == null) { open = new UpdateWindow(); open.Closed += (s, e) => open = null; open.Show(); open.Arrive(); } open.Activate(); }

    readonly StackPanel news = new StackPanel(), facts = new StackPanel(); readonly RotateTransform spin = new RotateTransform(); readonly ScaleTransform size = new ScaleTransform(1, 1), pop = new ScaleTransform(1, 1); readonly TranslateTransform logo = new TranslateTransform(); bool leaving;
    readonly TextBlock head = Set.T("", 17, true, null), note = Set.T("", 12, false, Skin.Soft), says = Set.T("", 14, true, Skin.OnPick), glyph = UI.Glyph("", 14, Skin.OnPick);
    readonly Border fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(23), Background = Skin.Track }; Border button;
    Update.Info found; bool busy;

    public UpdateWindow()
    {
        Skin.Refresh(); Title = App.Name + " updates"; Width = 452; Height = 472; WindowStyle = WindowStyle.None; AllowsTransparency = true; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Brushes.Transparent; FontFamily = UI.Font; UseLayoutRounding = true;
        try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(Path.Combine(Wallpaper.Root, "germu.ico"))); } catch (Exception) { }
        ConfigWindow.ThinBars(this); Say("");
        var all = new DockPanel { Margin = new Thickness(14) };
        var low = new StackPanel { Margin = new Thickness(6, 8, 6, 4) }; DockPanel.SetDock(low, Dock.Bottom); all.Children.Add(low);
        low.Children.Add(facts); note.Margin = new Thickness(4, 0, 4, 8); note.TextAlignment = TextAlignment.Center; low.Children.Add(note);
        says.TextWrapping = TextWrapping.NoWrap; glyph.Margin = new Thickness(0, 1, 9, 0); glyph.RenderTransformOrigin = new Point(.5, .5); glyph.RenderTransform = new TransformGroup { Children = { spin, pop } };
        var face = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { glyph, says } };
        button = Set.Press(new Grid { Children = { fill, face } }, 23, Next, null); button.Height = 46; button.Background = Skin.Pick; low.Children.Add(button);
        var top = Banner(); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); head.Margin = new Thickness(10, 12, 0, 8); DockPanel.SetDock(head, Dock.Top); all.Children.Add(head);
        all.Children.Add(new ScrollViewer { Content = news, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(6, 0, 6, 0) });
        Content = new Border { Margin = new Thickness(16), CornerRadius = new CornerRadius(38), Background = Skin.Back, BorderBrush = Skin.Line, BorderThickness = new Thickness(1), Child = all, RenderTransform = size, RenderTransformOrigin = new Point(.5, .5), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 3, Opacity = .4 } };
        MouseLeftButtonDown += (s, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove(); }; KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) Leave(); };
        Fill(Update.Mine(), "Last update"); Face("\uE895", "Check for update"); Closed += (s, e) => busy = true;
    }

    static System.Windows.Media.Animation.DoubleAnimation Move(double from, double to, int ms, System.Windows.Media.Animation.IEasingFunction ease) { return new System.Windows.Media.Animation.DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease }; }
    static bool Still { get { return !Motions.Full; } }   // Windows' own "animation effects" switch
    static System.Windows.Media.Animation.IEasingFunction Soft(double a) { return new System.Windows.Media.Animation.BackEase { Amplitude = a, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }; }
    internal void Arrive()   // springs up; the logo hops in after it
    {
        Motions.FadeIn(this); if (Still) return; size.BeginAnimation(ScaleTransform.ScaleXProperty, Move(.72, 1, 420, Soft(.55))); size.BeginAnimation(ScaleTransform.ScaleYProperty, Move(.72, 1, 420, Soft(.55))); BeginAnimation(OpacityProperty, Move(0, 1, 180, null));
        var hop = Move(34, 0, 620, new System.Windows.Media.Animation.ElasticEase { Oscillations = 2, Springiness = 5 }); hop.BeginTime = TimeSpan.FromMilliseconds(120); logo.BeginAnimation(TranslateTransform.YProperty, hop);
    }
    void Leave()
    {
        if (leaving) return; leaving = true; if (Still) { Motions.FadeOut(this, Close); return; } var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn }; var a = Move(1, 0, 170, ease); a.Completed += (s, e) => Close();
        size.BeginAnimation(ScaleTransform.ScaleXProperty, Move(1, .8, 170, ease)); size.BeginAnimation(ScaleTransform.ScaleYProperty, Move(1, .8, 170, ease)); BeginAnimation(OpacityProperty, a);
    }
    void Turn(bool on) { if (on && !Still) spin.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }); else spin.BeginAnimation(RotateTransform.AngleProperty, null); }
    void Pop() { if (Still) return; pop.BeginAnimation(ScaleTransform.ScaleXProperty, Move(.2, 1, 420, Soft(1.4))); pop.BeginAnimation(ScaleTransform.ScaleYProperty, Move(.2, 1, 420, Soft(1.4))); }

    // a little desktop with the notch at its top edge, Germu in it and the logo below
    UIElement Banner()
    {
        var a = Theme.Accent; var g = new Grid { Height = 112 };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(25), Background = new LinearGradientBrush(Color.FromRgb((byte)(a.R * .55), (byte)(a.G * .55), (byte)(a.B * .55)), Color.FromRgb(16, 16, 20), 60) });
        var dog = new Image { Source = Mascot.Get(Mood.Happy, 0), Width = 26, Height = 21, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 1, 0, 3) }; var t = UI.Text(DateTime.Now.ToString("HH:mm"), 11.5, Brushes.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 12, 0);
        g.Children.Add(new Border { Width = 150, Height = 28, CornerRadius = new CornerRadius(0, 0, 14, 14), Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Child = new Grid { Children = { dog, t } } });
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 18), RenderTransform = logo };
        row.Children.Add(UI.PrismLogo(44)); var n = UI.Text(App.Name, 23, Brushes.White, FontWeights.Bold); n.Margin = new Thickness(12, 0, 0, 0); n.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(n); g.Children.Add(row);
        var x = UI.IconButton("\uE711", 11, Leave, "Close"); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, 8, 8, 0); x.MouseLeftButtonDown += (s, e) => e.Handled = true;   /* else the window starts to be dragged and the click never arrives */ g.Children.Add(x); return g;
    }

    void Fill(Update.Info i, string title)
    {
        head.Text = title; news.Children.Clear(); var c = Set.Card(news);
        foreach (var n in i.News.Count > 0 ? i.News : new List<string[]> { new[] { "", "No notes for this version." } })
        {
            var p = new StackPanel { Margin = new Thickness(16, 11, 16, 11) }; if (n[0].Length > 0) p.Children.Add(Set.T(n[0], 13.5, true, null));
            var t = Set.T(n[1], 12.5, false, Skin.Soft); t.Margin = new Thickness(0, n[0].Length > 0 ? 2 : 0, 0, 0); p.Children.Add(t); Set.Add(c, p);
        }
        facts.Children.Clear(); var f = Set.T(string.Join("   \u00B7   ", new[] { i.Version, Update.Bytes(i.Size), i.Date, "build " + Update.Code(i.Version) }.Where(x => !string.IsNullOrEmpty(x))), 11.5, false, Skin.Soft); f.HorizontalAlignment = HorizontalAlignment.Center; f.Margin = new Thickness(0, 0, 0, 9); facts.Children.Add(f);
    }
    void Face(string icon, string text) { glyph.Text = icon; says.Text = text; }
    void Say(string text) { note.Text = text; note.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }

    async void Next()
    {
        if (busy) return; busy = true; button.Cursor = null; Say("");
        try
        {
            if (found == null)
            {
                Face("\uE895", "Checking for updates\u2026"); Turn(true); var look = Update.Look(); await Task.WhenAll(look, Task.Delay(700)); found = look.Result; Turn(false); Pop();   // long enough to read
                if (found != null) { Fill(found, "What's new"); Face("\uE896", "Download new version"); }
                else { Face("\uE73E", "Already on latest version"); await Task.Delay(2600); Face("\uE895", "Check for update"); }
            }
            else
            {
                string dir = await Update.Fetch(found, p => { fill.Width = button.ActualWidth * p; Face("\uE896", "Downloading update\u2026 " + Math.Round(p * 100) + "%"); });
                Face("\uE895", "Installing, G-Notch restarts\u2026"); Turn(true); await Task.Delay(600); Update.Install(dir); return;
            }
        }
        catch (Exception e)
        {
            var x = e is AggregateException ? e.InnerException : e; App.Log("update: " + x.Message); fill.Width = 0; Turn(false);
            Say(x is HttpRequestException || x is TaskCanceledException ? "Couldn't reach GitHub. Check your connection and try again." : x is UnauthorizedAccessException ? "G-Notch may not change its own folder. Move it to a folder of yours, for example Documents." : x.Message);
            Face(found == null ? "\uE895" : "\uE896", found == null ? "Check for update" : "Download new version");
        }
        busy = false; button.Cursor = System.Windows.Input.Cursors.Hand;
    }
}
