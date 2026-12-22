using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

// The Stage scene: the song's cover (or the video its browser tab is playing) fills the desktop, with a player, the songs
// played lately and the sung words. The page draws it; this side keeps the list of songs, passes the video on from the
// Chrome helper, and acts on clicks: the page is behind the desktop icons and never sees the mouse itself.
static class Stage
{
    public static bool On { get { return Settings.Get("music.tpl", "off") == "stage"; } }
    public static bool Shown { get { return On && Media.HasSession && Settings.Enabled; } }

    // ---- the video ----
    static int round = 1; static string answer; static readonly AutoResetEvent answered = new AutoResetEvent(false); static readonly object one = new object();
    static DateTime filmAt = DateTime.MinValue;
    // The helper sends while this isn't 0. Another number: the page was opened or woken anew, so start again.
    public static int Round { get { return Shown && Desk.Awake ? round : 0; } }
    public static bool Streaming { get { return Shown && DateTime.UtcNow - filmAt < TimeSpan.FromSeconds(5); } }
    public static void StillPlaying() { filmAt = DateTime.UtcNow; }

    // {sdp} a connection offered by the tab, answered by the page; {url} a short clip the page can open itself. Runs on the helper's web thread.
    internal static string Offer(Dictionary<string, object> d)
    {
        object v; var js = new JavaScriptSerializer();
        if (Round == 0) return "{}";
        if (d.TryGetValue("url", out v)) { if (ClipAllowed(v as string)) Desk.Page("window.germuStream&&germuStream(" + js.Serialize(new { url = v }) + ")"); return "{}"; }
        if (!d.TryGetValue("sdp", out v) || !(v is string)) return "{}";
        answered.Set();   // an older offer still waiting gives way: its video has been replaced
        lock (one)
        {
            answered.Reset(); answer = null;
            Desk.Page("window.germuStream&&germuStream(" + js.Serialize(new { sdp = v }) + ")");
            return answered.WaitOne(4000) && answer != null ? js.Serialize(new { sdp = answer }) : "{}";
        }
    }
    static readonly string[] ClipHosts = { ".scdn.co", ".spotifycdn.com", ".mzstatic.com" };   // where Spotify and Apple Music keep the moving pictures of songs
    internal static bool ClipAllowed(string url)
    {
        Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo.Length == 0 && ClipHosts.Any(h => u.Host.EndsWith(h, StringComparison.OrdinalIgnoreCase));
    }

    // ---- what the page says: "new", "sdp ...", "zones [[id,x,y,w,h],...]" (fractions of the screen) ----
    class Zone { public string Id; public Rect At; }
    static string filmSize;
    static volatile Zone[] zones = new Zone[0];
    public static void FromPage(string m)
    {
        if (m == "new") { Interlocked.Increment(ref round); return; }
        if (m.StartsWith("sdp ")) { answer = m.Substring(4); answered.Set(); return; }
        if (m.StartsWith("film ")) { string size = new string(m.Substring(5).Take(20).Where(c => char.IsDigit(c) || c == 'x').ToArray()); if (size != filmSize) App.Log("video on Stage: " + size); filmSize = size; return; }
        if (m.StartsWith("zones ")) zones = ReadZones(m.Substring(6));
    }
    static Zone[] ReadZones(string json)
    {
        Func<object, double> n = o => Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture);
        return new JavaScriptSerializer().Deserialize<object[][]>(json).Select(z => new Zone { Id = (string)z[0], At = new Rect(n(z[1]), n(z[2]), Math.Max(0, n(z[3])), Math.Max(0, n(z[4]))) }).ToArray();
    }
    public static string Hit(double x, double y) { if (!Shown || !Desk.Awake) return null; var z = zones.FirstOrDefault(q => q.At.Contains(x, y)); return z == null ? null : z.Id; }

    public static void Click(string id, double x)
    {
        var z = zones.FirstOrDefault(q => q.Id == id); int i;
        if (id == "prev") Media.Previous();
        else if (id == "play") Media.PlayPause();
        else if (id == "next") Media.Next();
        else if (id == "seek" && z != null && Media.Duration > TimeSpan.Zero) Media.Seek(TimeSpan.FromTicks((long)(Media.Duration.Ticks * Math.Max(0, Math.Min(1, (x - z.At.X) / z.At.Width)))));
        else if (id == "search" && z != null) new SearchBox(z.At).Show();
        else if (id.StartsWith("song") && int.TryParse(id.Substring(4), out i) && i < recent.Count) Open(recent[i]["title"] + " " + recent[i]["artist"], recent[i]["site"]);
    }

    // ---- songs played lately: only kept while Stage is on, only on this PC (lively\recent.js) ----
    const int Most = 5;
    static List<Dictionary<string, string>> recent; static string noted = "";
    static string File_ { get { return Path.Combine(Wallpaper.Live, "recent.js"); } }
    static void Load()
    {
        recent = new List<Dictionary<string, string>>();
        try { if (File.Exists(File_)) { string t = File.ReadAllText(File_); int i = t.IndexOf('['); recent = new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.Deserialize<List<Dictionary<string, string>>>(t.Substring(i, t.LastIndexOf(']') - i + 1)); } }
        catch (Exception e) { App.Log("recent songs: " + e.Message); }
    }
    public static void Note()   // once a second while Stage is on
    {
        if (recent == null) Load();
        string site = Liked.Site, key = Media.Title + "|" + Media.Artist + "|" + (Media.ArtBytes == null ? 0 : Media.ArtBytes.Length) + site;
        if (key == noted || !Media.HasSession || !Media.Playing) return;
        noted = key;
        var old = recent.FirstOrDefault(r => r["title"] == Media.Title && r["artist"] == Media.Artist);
        if (site.Length == 0 && old != null) site = old["site"];
        recent.Remove(old);
        recent.Insert(0, new Dictionary<string, string> { { "title", Media.Title }, { "artist", Media.Artist }, { "site", site }, { "art", Small(Media.ArtBytes) } });
        if (recent.Count > Most) recent.RemoveRange(Most, recent.Count - Most);
        File.WriteAllText(File_, "window.GERMU_RECENT = " + new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.Serialize(recent) + ";");
        Desk.Page("window.germuRecent&&germuRecent()");
    }
    static string Small(byte[] art)
    {
        if (art == null) return "";
        try
        {
            using (var src = System.Drawing.Image.FromStream(new MemoryStream(art))) using (var b = new System.Drawing.Bitmap(160, 160))
            {
                using (var g = System.Drawing.Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; float k = Math.Max(160f / src.Width, 160f / src.Height); g.DrawImage(src, (160 - src.Width * k) / 2, (160 - src.Height * k) / 2, src.Width * k, src.Height * k); }
                using (var m = new MemoryStream()) { b.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); return "data:image/jpeg;base64," + Convert.ToBase64String(m.ToArray()); }
            }
        }
        catch (Exception) { return ""; }   // a cover Windows can't read: the page shows its colour instead
    }

    // the song's or your words, looked up on the music site it was heard on (YouTube when unknown)
    internal static string Address(string words, string site)
    {
        string q = Uri.EscapeDataString(words.Trim());
        switch (site)
        {
            case "open.spotify.com": return "https://open.spotify.com/search/" + q;
            case "music.youtube.com": return "https://music.youtube.com/search?q=" + q;
            case "music.apple.com": return "https://music.apple.com/search?term=" + q;
            case "soundcloud.com": return "https://soundcloud.com/search?q=" + q;
            default: return "https://www.youtube.com/results?search_query=" + q;
        }
    }
    static void Open(string words, string site)
    {
        string url = Address(words, site);
        try { Process.Start(new ProcessStartInfo("chrome.exe", url) { UseShellExecute = true }); }
        catch (Exception) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) { App.Log("open: " + e.Message); } }
    }
    static string LastSite() { if (Liked.Site.Length > 0) return Liked.Site; var r = recent == null ? null : recent.FirstOrDefault(x => x["site"].Length > 0); return r == null ? "" : r["site"]; }

    // The page can't be typed in, so the search box is a small window right over its search button.
    class SearchBox : Window
    {
        public SearchBox(Rect at)
        {
            double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Width = 340; Height = 46; Left = Math.Min(w - 350, at.Right * w - 340); Top = at.Y * h + (at.Height * h - 46) / 2;
            var t = new System.Windows.Controls.TextBox { FontSize = 15, Foreground = Brushes.White, CaretBrush = Brushes.White, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 120 };
            System.Windows.Automation.AutomationProperties.SetName(t, "Search music");
            Content = new System.Windows.Controls.Border { Background = UI.B(0xF2141419), BorderBrush = UI.Accent, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(23), Padding = new Thickness(18, 0, 18, 0), Child = t };
            bool shut = false; Action close = () => { if (!shut) { shut = true; Close(); } };
            t.KeyDown += (s, e) => { if (e.Key == Key.Escape) close(); if (e.Key == Key.Enter && t.Text.Trim().Length > 0) { string q = t.Text; close(); Open(q, LastSite()); } };
            Deactivated += (s, e) => close(); Loaded += (s, e) => { Activate(); t.Focus(); };
        }
    }
}
