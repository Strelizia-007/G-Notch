using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// The Chrome helper (the "extension" folder) talks to G-Notch here, on this PC only. Windows doesn't know whether a song is
// in your liked songs, so the helper reads the heart or tick of the music site's own player. It sends the title, liked or
// not and which site it is; for the Stage scene also the picture of the video that tab is playing.
static class Liked
{
    public const int Port = 47617;
    static string title = ""; static bool? liked; static volatile bool want; static DateTime at = DateTime.MinValue, seen = DateTime.MinValue; static string site = "", told = "";
    public static event Action Changed;

    public static void Start()
    {
        try { new Http(IPAddress.Loopback, Port, "liked", Answer); } catch (Exception e) { App.Log("liked: " + e.Message); }
        Media.Changed += () => { if (Changed != null) Changed(); };
    }
    public static bool Heard { get { return DateTime.UtcNow - at < TimeSpan.FromSeconds(8); } }
    // null: not known (no helper, another player, or another song)
    public static bool? State { get { return Heard && SameSong(title, Media.Title) ? liked : null; } }
    public static string Site { get { return Heard && SameSong(title, Media.Title) ? site : ""; } }
    public static void Toggle() { want = true; }   // the helper presses the site's own button on its next look, a second later at most

    // the helper says hello once a minute while Chrome is open, and each second from a music tab
    public static bool Live { get { return DateTime.UtcNow - seen < TimeSpan.FromSeconds(100); } }
    public static string Version { get { return Settings.Get("helper.version", ""); } }   // of the helper that was here last; empty: never added
    static string newest, quality = "";
    public static string Newest
    {
        get
        {
            if (newest == null) try { newest = Regex.Match(File.ReadAllText(Path.Combine(Wallpaper.Root, "extension", "manifest.json")), "\"version\":\\s*\"([0-9.]+)\"").Groups[1].Value; } catch (Exception) { newest = ""; }
            return newest;
        }
    }
    static void Seen(string version)
    {
        bool was = Live; seen = DateTime.UtcNow;
        if (!Regex.IsMatch(version, @"^[0-9.]{1,12}$") || was && version == Version) return;
        App.UI.BeginInvoke(new Action(() => { if (version != Version) Settings.Set("helper.version", version); if (Changed != null) Changed(); }));
    }

    internal static bool SameSong(string a, string b)
    {
        a = Regex.Replace(a ?? "", @"\s+", " ").Trim(); b = Regex.Replace(b ?? "", @"\s+", " ").Trim();   // Chrome shows two spaces in a title as one
        return a.Length > 0 && b.Length > 0 && (a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase));
    }
    internal static bool Allowed(string origin) { return origin != null && origin.StartsWith("chrome-extension://"); }

    static Http.Res Json(string s) { return Http.Res.Of(s, "application/json"); }
    static Http.Res Answer(Http.Req q, IPAddress from)
    {
        string origin; q.Head.TryGetValue("Origin", out origin);
        if (!Allowed(origin) || q.Method != "POST") return Http.Res.No(403);   // a web page can't pretend to be an extension: Chrome writes this line itself
        if (q.Path != "/liked" && q.Path != "/hello" && q.Path != "/stream") return Http.Res.No(404);
        var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(q.Text(q.Path == "/stream" ? 65536 : 2048));
        object o;
        if (q.Path == "/stream") return Json(Stage.Offer(d));
        if (q.Path == "/hello")
        {
            string v = d.TryGetValue("version", out o) ? o as string ?? "" : ""; Seen(v);
            if (v == Newest || Newest.Length == 0 || told == v) return Json("{}");
            told = v; return Json("{\"update\":true}");   // once per run: a helper loaded from another folder can't get newer
        }
        // the first helper (1.0) only knew /liked, and sent no site
        string where = d.TryGetValue("site", out o) ? o as string ?? "" : ""; Seen(where.Length > 0 && Version.Length > 0 && Version != "1.0" ? Version : where.Length > 0 ? Newest : "1.0");
        string name = d.TryGetValue("title", out o) ? o as string ?? "" : ""; bool mine = SameSong(name, Media.Title);
        if (!mine && Heard && SameSong(title, Media.Title)) return Json("{}");   // another tab, while the one that is playing is known
        bool? was = State;
        d.TryGetValue("liked", out o); title = name; liked = o as bool?; site = where; at = DateTime.UtcNow;
        if (was != State) App.UI.BeginInvoke(new Action(() => { if (Changed != null) Changed(); }));
        string q0 = d.TryGetValue("quality", out o) ? o as string ?? "" : ""; if (q0 != quality && Regex.IsMatch(q0, "^[A-Za-z0-9 ]{1,60}$")) App.Log("YouTube quality: " + (quality = q0));
        bool press = want && State.HasValue; want = false;
        bool film = mine && d.TryGetValue("video", out o) && o is bool && (bool)o; int round = film ? Stage.Round : 0; if (round != 0) Stage.StillPlaying();
        return Json("{\"press\":" + (press ? "true" : "false") + ",\"watch\":" + round + "}");
    }
}
