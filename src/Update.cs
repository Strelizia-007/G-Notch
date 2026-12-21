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
// Nothing is looked up until you press the button, and only this one project's releases are ever downloaded.
static class Update
{
    const string Repo = "https://api.github.com/repos/Strelizia-007/G-Notch/releases/latest", Files = "https://github.com/Strelizia-007/G-Notch/releases/download/";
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
        foreach (var d in new[] { "extension", "phone", "thumbs", "docs" }) if (Directory.Exists(Path.Combine(Wallpaper.Root, d))) i.Size += Directory.GetFiles(Path.Combine(Wallpaper.Root, d), "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length);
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

    // the newest release, or null when you have it already
    public static async Task<Info> Look()
    {
        string json; using (var c = Web()) using (var r = await c.GetAsync(Repo))
        {
            if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return null;   // no release yet
            r.EnsureSuccessStatusCode(); json = await r.Content.ReadAsStringAsync();
        }
        var i = Read(json); return Code(i.Version) > Code(App.Version) ? i : null;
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
                for (int n; (n = await from.ReadAsync(buf, 0, buf.Length)) > 0; ) { got += n; if (got > i.Size) throw new InvalidDataException("The download is larger than it should be."); await to.WriteAsync(buf, 0, n); progress(got / (double)i.Size); }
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
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string name = f.Substring(from.TrimEnd('\\').Length + 1), to = Path.Combine(root, name), keep = Path.Combine(old, name); if (name.StartsWith("data\\", StringComparison.OrdinalIgnoreCase)) continue;   // your settings are never in an update
                Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.CreateDirectory(Path.GetDirectoryName(keep));
                for (int n = 0; ; n++) try { if (File.Exists(to)) File.Copy(to, keep, true); done.Add(name); File.Copy(f, to, true); break; } catch (IOException) { if (n == 20) throw; System.Threading.Thread.Sleep(500); }
            }
        }
        catch (Exception e)
        {
            problem = e.Message; foreach (var name in done.Distinct()) try { string keep = Path.Combine(old, name), to = Path.Combine(root, name); if (File.Exists(keep)) File.Copy(keep, to, true); else File.Delete(to); } catch (Exception) { }
        }
        try { File.AppendAllText(Path.Combine(root, "germu.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + "update: " + (problem ?? App.Version + " installed") + Environment.NewLine); } catch (IOException) { }
        return problem == null ? 0 : 1;
    }

    public static string Bytes(long n) { return n >= 1 << 20 ? (n / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB" : Math.Max(1, n / 1024) + " KB"; }
}

// The small update window: a picture, what changed, the details, and one button that says what it will do.
class UpdateWindow : Window
{
    static UpdateWindow open;
    public static void Open() { if (open == null) { open = new UpdateWindow(); open.Closed += (s, e) => open = null; open.Show(); } open.Activate(); }

    readonly StackPanel news = new StackPanel(), facts = new StackPanel(); readonly TextBlock head = Set.T("", 21, true, null), note = Set.T("", 12, false, Skin.Soft), says = Set.T("", 14, true, Skin.OnPick), glyph = UI.Glyph("", 14, Skin.OnPick);
    readonly Border fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(15), Background = Skin.Track }; Border button;
    Update.Info found; bool busy;

    public UpdateWindow()
    {
        Skin.Refresh(); Title = App.Name + " updates"; Width = 430; Height = Math.Min(720, SystemParameters.WorkArea.Height - 40); ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Skin.Back; FontFamily = UI.Font; UseLayoutRounding = true;
        try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(Path.Combine(Wallpaper.Root, "germu.ico"))); } catch (Exception) { }
        SourceInitialized += (s, e) => ConfigWindow.TitleBar(this); ConfigWindow.ThinBars(this); Say("");
        var all = new DockPanel { Background = Skin.Back };
        var low = new StackPanel { Margin = new Thickness(18, 4, 18, 18) }; DockPanel.SetDock(low, Dock.Bottom); all.Children.Add(low);
        low.Children.Add(facts); note.Margin = new Thickness(4, 0, 4, 10); note.TextAlignment = TextAlignment.Center; low.Children.Add(note);
        says.TextWrapping = TextWrapping.NoWrap; glyph.Margin = new Thickness(0, 1, 9, 0); var face = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { glyph, says } };
        button = Set.Press(new Grid { Children = { fill, face } }, 15, Next, null); button.Height = 50; button.Background = Skin.Pick; low.Children.Add(button);
        var body = new StackPanel { Margin = new Thickness(18, 18, 18, 0) }; body.Children.Add(Banner()); head.Margin = new Thickness(4, 16, 0, 10); body.Children.Add(head); body.Children.Add(news);
        all.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }); Content = all;
        Fill(Update.Mine(), "Last update"); Face("\uE895", "Check for update"); Closed += (s, e) => busy = true;
    }

    // a little desktop with the notch at its top edge, Germu in it and the logo below
    static UIElement Banner()
    {
        var a = Theme.Accent; var g = new Grid { Height = 150 };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = new LinearGradientBrush(Color.FromRgb((byte)(a.R * .55), (byte)(a.G * .55), (byte)(a.B * .55)), Color.FromRgb(16, 16, 20), 60) });
        var bar = new DockPanel { Margin = new Thickness(12, 3, 12, 5), LastChildFill = false }; var dog = new Image { Source = Mascot.Get("A", Mood.Happy, 0), Width = 30, Height = 25 }; bar.Children.Add(dog);
        var t = UI.Text(DateTime.Now.ToString("HH:mm"), 12.5, Brushes.White, FontWeights.SemiBold); DockPanel.SetDock(t, Dock.Right); t.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(t);
        g.Children.Add(new Border { Width = 190, Height = 34, CornerRadius = new CornerRadius(0, 0, 16, 16), Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Child = bar });
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 26) };
        row.Children.Add(UI.PrismLogo(54)); var n = UI.Text(App.Name, 27, Brushes.White, FontWeights.Bold); n.Margin = new Thickness(14, 0, 0, 0); n.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(n); g.Children.Add(row); return g;
    }

    void Fill(Update.Info i, string title)
    {
        head.Text = title; news.Children.Clear(); var c = Set.Card(news);
        foreach (var n in i.News.Count > 0 ? i.News : new List<string[]> { new[] { "", "No notes for this version." } })
        {
            var p = new StackPanel { Margin = new Thickness(16, 11, 16, 11) }; if (n[0].Length > 0) p.Children.Add(Set.T(n[0], 13.5, true, null));
            var t = Set.T(n[1], 12.5, false, Skin.Soft); t.Margin = new Thickness(0, n[0].Length > 0 ? 2 : 0, 0, 0); p.Children.Add(t); Set.Add(c, p);
        }
        facts.Children.Clear(); facts.Children.Add(Set.Head("Update information")); var f = Set.Card(facts); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(16, 9, 16, 9) }; f.Children.Add(g);
        foreach (var x in new[] { new[] { App.Name + " version", i.Version }, new[] { "Build code", Update.Code(i.Version).ToString() }, new[] { "Size", Update.Bytes(i.Size) }, new[] { "Update date", i.Date } })
        { var p = new StackPanel { Margin = new Thickness(0, 4, 0, 4) }; p.Children.Add(Set.T(x[0], 11.5, false, Skin.Soft)); p.Children.Add(Set.T(x[1].Length > 0 ? x[1] : "\u2013", 13.5, true, null)); g.Children.Add(p); }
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
                Face("\uE895", "Checking for updates\u2026"); var look = Update.Look(); await Task.WhenAll(look, Task.Delay(700)); found = look.Result;   // long enough to read
                if (found != null) { Fill(found, "What's new"); Face("\uE896", "Download new version"); }
                else { Face("\uE73E", "Already on latest version"); await Task.Delay(2600); Face("\uE895", "Check for update"); }
            }
            else
            {
                string dir = await Update.Fetch(found, p => { fill.Width = button.ActualWidth * p; Face("\uE896", "Downloading update\u2026 " + Math.Round(p * 100) + "%"); });
                Face("\uE895", "Installing, G-Notch restarts\u2026"); await Task.Delay(600); Update.Install(dir); return;
            }
        }
        catch (Exception e)
        {
            var x = e is AggregateException ? e.InnerException : e; App.Log("update: " + x.Message); fill.Width = 0;
            Say(x is HttpRequestException || x is TaskCanceledException ? "Couldn't reach GitHub. Check your connection and try again." : x is UnauthorizedAccessException ? "G-Notch may not change its own folder. Move it to a folder of yours, for example Documents." : x.Message);
            Face(found == null ? "\uE895" : "\uE896", found == null ? "Check for update" : "Download new version");
        }
        busy = false; button.Cursor = System.Windows.Input.Cursors.Hand;
    }
}
