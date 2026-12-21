using System;
using System.Collections.Generic;
using System.Net;
using System.Web.Script.Serialization;

// Is the song in your liked songs? Windows doesn't know, so a small Chrome helper (the "extension" folder) reads the heart or
// tick of the music site's own player and tells G-Notch, on this PC only. It sends the song's title and liked or not, nothing else.
static class Liked
{
    public const int Port = 47617;
    static string title = ""; static bool liked; static volatile bool want; static DateTime at = DateTime.MinValue;
    public static event Action Changed;

    public static void Start()
    {
        try { new Http(IPAddress.Loopback, Port, "liked", Answer); } catch (Exception e) { App.Log("liked: " + e.Message); }
        Media.Changed += () => { if (Changed != null) Changed(); };
    }
    public static bool Heard { get { return DateTime.UtcNow - at < TimeSpan.FromSeconds(8); } }
    // null: not known (no helper, another player, or another song)
    public static bool? State { get { return Heard && SameSong(title, Media.Title) ? liked : (bool?)null; } }
    public static void Toggle() { want = true; }   // the helper presses the site's own button on its next look, a second later at most

    internal static bool SameSong(string a, string b)
    {
        a = (a ?? "").Trim(); b = (b ?? "").Trim();
        return a.Length > 0 && b.Length > 0 && (a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase));
    }
    internal static bool Allowed(string origin) { return origin != null && origin.StartsWith("chrome-extension://"); }

    static Http.Res Answer(Http.Req q, IPAddress from)
    {
        string origin; q.Head.TryGetValue("Origin", out origin);
        if (!Allowed(origin) || q.Method != "POST" || q.Path != "/liked") return Http.Res.No(403);   // a web page can't pretend to be an extension: Chrome writes this line itself
        var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(q.Text(2048));
        object t, l; d.TryGetValue("title", out t); d.TryGetValue("liked", out l);
        bool? was = State;
        title = t as string ?? ""; liked = l is bool && (bool)l; at = DateTime.UtcNow;
        if (was != State) App.UI.BeginInvoke(new Action(() => { if (Changed != null) Changed(); }));
        bool press = want && State.HasValue; want = false;
        return Http.Res.Of(press ? "{\"press\":true}" : "{}", "application/json");
    }
}
