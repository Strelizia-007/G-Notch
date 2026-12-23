using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

// Everything Germu draws on the desktop lives in the desktop page (lively\index.html, shown by Desk): live video, the ASCII
// theme, music templates and word-by-word lyrics. Germu only writes two small files the page polls:
//   scene.js  what to show (video file, ASCII photo and look, accent, music template, lyric style)
//   music.js  the song, its cover and its synced lyric lines
// The web engine plays the video (hardware decoding when there is a GPU, software otherwise) and Desk rests the page
// while windows cover the desktop.
static class Scene
{
    static readonly string Dir = Wallpaper.Live;
    public static readonly string[] Videos = { ".mp4", ".webm", ".mov", ".mkv" };
    public static readonly string[] Templates = { "off", "orbit", "edge", "dots", "vinyl", "cassette", "half", "cascade", "stage" };
    // Half record, Cascade and Stage are whole scenes that show the sung words themselves, so the lyric style steps aside
    public static bool OwnWords { get { string t = Settings.Get("music.tpl", "off"); return t == "half" || t == "cascade" || t == "stage"; } }
    public static readonly string[] Clocks = { "glass", "flip", "analog", "stack", "words", "ring", "neon", "month" };
    public static readonly string[] Styles = { "off", "kinetic", "fisheye", "code", "chat", "stars", "clock", "page", "poster", "roll" };
    static string lastScene = "", lastMusic = "", artFile = "";
    static int artHash;
    static string artDots = "", artColor = "";
    static bool fetching, replaceOld;
    // the download, step by step, for the button in Settings: look, load, check, set (it is on the desktop now), none, fail; "" when there is nothing to say
    public static string Step = ""; public static double Part; public static event Action Moved;
    static void Tell(string step, double part = 0) { App.UI.BeginInvoke(new Action(() => { Step = step; Part = part; if (Moved != null) Moved(); })); }
    // "Ship Tracks over the sea" from .../Ship_Tracks_over_the_sea.webm
    internal static string Title(string url) { if (url.Length == 0) return ""; string n = Uri.UnescapeDataString(url.Split('?')[0]); return Path.GetFileNameWithoutExtension(n.Substring(n.LastIndexOf('/') + 1)).Replace('_', ' '); }
    public static string VideoName { get { try { return shownVideo.StartsWith("live-wm-") ? Title(LastUrl()) : ""; } catch (IOException) { return ""; } } }
    static volatile string shownVideo = "";
    static string shownAscii = "";

    // ---- colours follow the live video ----
    // A still frame of the shown video (its "poster", live-xxx.jpg next to it). Theme takes the accent from it while
    // live video is on, so the notch, dock icon and Windows accent match what you actually see.
    public static string ColourPhoto()
    {
        string ph = Settings.Get("ascii.photo", "");   // the ASCII theme covers the photo and the video: its photo sets the colours
        if (Settings.Bool("ascii.on", false) && ph.Length > 0 && File.Exists(ph)) return ph;
        string v = shownVideo;
        if (v.Length == 0 || !Settings.Bool("live.on", false)) return null;
        string poster = Path.Combine(Dir, Path.ChangeExtension(v, ".jpg"));
        return File.Exists(poster) ? poster : null;
    }

    static async Task FollowVideo(string video)
    {
        try
        {
            if (video.Length > 0)
            {
                string poster = Path.Combine(Dir, Path.ChangeExtension(video, ".jpg"));
                if (!File.Exists(poster)) await Frame(Path.Combine(Dir, video), poster);
            }
        }
        catch (Exception e) { App.Log("live colours: " + e.Message); }
        Theme.Reapply();   // live off (or no frame): back to the photo's colours
    }

    // A frame of the video: the same picture File Explorer shows as its thumbnail (any format Windows can play).
    static async Task Frame(string video, string jpg)
    {
        var file = await WinRt.Run(Windows.Storage.StorageFile.GetFileFromPathAsync(video));
        var thumb = await WinRt.Run(file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 480));
        if (thumb == null || thumb.Type != Windows.Storage.FileProperties.ThumbnailType.Image) throw new InvalidOperationException("Windows has no frame for this video");
        File.WriteAllBytes(jpg, await WinRt.ReadAll(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(thumb)));
    }

    // "Next video" in the config: download another Commons video; the old one goes once the new one is ready.
    public static void NextVideo()
    {
        if (fetching) { Status("Still downloading the next video…"); return; }
        Status("Downloading another video…");
        replaceOld = true; FetchCommons();
    }
    public static bool Fetching { get { return fetching; } }
    static string LastUrl() { string f = Path.Combine(Dir, "live-wm-source.txt"); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; }

    public static void Start()
    {
        Settings.Changed += Write;
        Theme.Changed += Write;
        Notch.Second += WriteMusic;
        Write();
    }

    // ---- scene.js ----
    static void Write()
    {
        try
        {
            string video = "";
            if (Settings.Bool("live.on", false))
            {
                string own = Settings.Get("live.video", "");
                if (own.Length > 0 && File.Exists(own)) video = Copy(own, "live-");
                else
                {
                    video = Existing("live-wm-");
                    if (video == "") FetchCommons();
                }
            }
            string ascii = "";
            string photo = Settings.Get("ascii.photo", "");
            if (Settings.Bool("ascii.on", false) && photo.Length > 0 && File.Exists(photo)) ascii = AsciiData(photo);
            Sweep("live-", video);
            if (video != shownVideo) { shownVideo = video; Task.Run(() => FollowVideo(video)); }
            string asciiNow = ascii.Length > 0 ? photo : "";
            if (asciiNow != shownAscii) { shownAscii = asciiNow; Task.Run(() => Theme.Reapply()); }   // ASCII on, off or a new photo: colours follow
            var a = Theme.Accent;
            var scene = new Dictionary<string, object>
            {
                { "video", video }, { "ascii", ascii }, { "look", Settings.Get("ascii.look", "photo") }, { "letters", video.Length > 0 && Settings.Bool("live.letters", false) }, { "size", Math.Max(0, Array.IndexOf(Walls.Sizes, Settings.Get("live.size", "Fine"))) },
                { "accent", string.Format("#{0:X2}{1:X2}{2:X2}", a.R, a.G, a.B) },
                { "ink", Theme.DeskInk() },
                { "template", Settings.Get("music.tpl", "off") }, { "style", Settings.Get("music.style", "off") }, { "clock", Settings.Get("clock.style", "glass") }, { "beat", Beat.Url }, { "low", Settings.Bool("dock.on", true) && Settings.DockSide == 0 }
            };
            string js = "window.GERMU_SCENE = " + new JavaScriptSerializer().Serialize(scene) + ";";
            if (js == lastScene) return;
            lastScene = js;
            File.WriteAllText(Path.Combine(Dir, "scene.js"), js);
            DeskLayout.Write();   // the player stands higher over a dock at the bottom
            Desk.Page("window.germuScene && germuScene()");   // now, not at the page's next look (every 2 s)
        }
        catch (Exception e) { App.Log("scene: " + e.Message); }
    }

    // Your file is copied next to the page (the page can only load files beside it); re-copied only when it changes.
    static string Copy(string src, string prefix)
    {
        var fi = new FileInfo(src);
        string name = prefix + ((uint)(fi.FullName.ToLowerInvariant() + fi.Length + fi.LastWriteTimeUtc.Ticks).GetHashCode()).ToString("x8") + fi.Extension.ToLowerInvariant();
        string dest = Path.Combine(Dir, name);
        if (!File.Exists(dest)) File.Copy(src, dest);
        return name;
    }

    // The page can't read pixels of local images (Chromium blocks it), so Germu samples the photo: one colour per character cell.
    const int AsciiCols = 160, AsciiRows = 56;   // 16:9 screen, character cells about 1.6x taller than wide
    static string asciiKey = "";
    static string AsciiData(string photo)
    {
        var fi = new FileInfo(photo);
        string id = ((uint)(fi.FullName + fi.Length + fi.LastWriteTimeUtc.Ticks).GetHashCode()).ToString("x8");
        if (id == asciiKey) return id;
        string hex = Sample(File.ReadAllBytes(photo), AsciiCols, AsciiRows);
        File.WriteAllText(Path.Combine(Dir, "ascii.js"), "window.GERMU_ASCII = { id: \"" + id + "\", cols: " + AsciiCols + ", rows: " + AsciiRows + ", px: \"" + hex + "\" };");
        asciiKey = id;
        return id;
    }

    // Image cover-fitted into cols x rows, as "rrggbb" per cell, row by row.
    internal static string Sample(byte[] image, int cols, int rows)
    {
        using (var src = new System.Drawing.Bitmap(new MemoryStream(image)))
        using (var small = new System.Drawing.Bitmap(cols, rows))
        {
            using (var g = System.Drawing.Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                // cells are 1.6x taller than wide on screen, so the target's on-screen aspect is cols : rows*1.6
                double k = Math.Max(cols / (double)src.Width, rows * 1.6 / src.Height);
                double w = src.Width * k, h = src.Height * k / 1.6;
                g.DrawImage(src, (float)((cols - w) / 2), (float)((rows - h) / 2), (float)w, (float)h);
            }
            var sb = new System.Text.StringBuilder(cols * rows * 6);
            for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) { var c = small.GetPixel(x, y); sb.Append(c.R.ToString("x2")).Append(c.G.ToString("x2")).Append(c.B.ToString("x2")); }
            return sb.ToString();
        }
    }

    static string Existing(string prefix)
    {
        var f = Directory.GetFiles(Dir, prefix + "*").Where(p => Videos.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderByDescending(p => Path.GetFileName(p), StringComparer.Ordinal).FirstOrDefault();   // the name holds the moment it came
        return f == null ? "" : Path.GetFileName(f);
    }

    // Old copies go once they are no longer shown; the downloaded Commons video stays for the next time live is on.
    static void Sweep(string prefix, string keep)
    {
        foreach (var f in Directory.GetFiles(Dir, prefix + "*"))
        {
            string n = Path.GetFileName(f);
            if (n == keep || n.StartsWith("live-wm-") || (keep.Length > 0 && n == Path.ChangeExtension(keep, ".jpg"))) continue;
            try { File.Delete(f); } catch (IOException) { }   // the page still has it open: next change cleans it
        }
    }

    // ---- free video from Wikimedia Commons (when live is on and you picked none): WebM, 1280 px or wider, under 120 MB, Defender-scanned ----
    static async void FetchCommons()
    {
        if (fetching) return;
        fetching = true; bool done = false; Tell("look");
        string part = Path.Combine(Dir, "live-wm-download.part"), stem = "";
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("G-Notch/1.8 (desktop wallpaper)");   // Wikimedia asks every client for a User-Agent
                // a category listing, not a search: Commons search is often "too busy" for API clients
                string q = "https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=categorymembers&gcmtype=file&gcmlimit=50"
                         + "&gcmtitle=" + Uri.EscapeDataString("Category:Time-lapse videos of clouds")
                         + "&prop=videoinfo&viprop=url|size|mime&viurlwidth=640";   // viurlwidth adds a still frame (thumburl) for the colours
                // Commons answers video details for 50 files at a time, so walk the category page by page: the first
                // pages are old .ogv files the page cannot play, the WebM ones come later. At most 10 pages.
                var pages = new List<Dictionary<string, object>>();
                string cont = "";
                for (int page = 0; page < 10; page++)
                {
                    var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(await http.GetStringAsync(q + cont));
                    if (!root.ContainsKey("query")) { App.Log("commons: no answer (" + (root.ContainsKey("error") ? ((Dictionary<string, object>)root["error"])["code"] : "?") + "), retrying in 10 minutes"); Retry(); return; }
                    pages.AddRange(((Dictionary<string, object>)((Dictionary<string, object>)root["query"])["pages"]).Values.Cast<Dictionary<string, object>>());
                    if (!root.ContainsKey("continue")) break;
                    cont = string.Concat(((Dictionary<string, object>)root["continue"]).Select(kv => "&" + kv.Key + "=" + Uri.EscapeDataString(Convert.ToString(kv.Value))));
                }
                var picks = new List<string>(); var thumbs = new Dictionary<string, string>();
                foreach (var p in pages)
                {
                    if (!p.ContainsKey("videoinfo") || !(p["videoinfo"] is System.Collections.ArrayList)) continue;
                    var vi = (Dictionary<string, object>)((System.Collections.ArrayList)p["videoinfo"])[0];
                    string url = vi["url"] as string, mime = vi["mime"] as string ?? "";
                    if (!vi.ContainsKey("size") || !vi.ContainsKey("width")) continue;
                    long size = Convert.ToInt64(vi["size"]); int w = Convert.ToInt32(vi["width"]);
                    if (Pick(url, mime, size, w)) { picks.Add(url); string th = vi.ContainsKey("thumburl") ? vi["thumburl"] as string : null; if (th != null && (th.StartsWith("https://upload.wikimedia.org/") || th.StartsWith("https://thumb.wikimedia.org/"))) thumbs[url] = th; }
                }
                picks = picks.Distinct().ToList();
                if (picks.Count == 0) { App.Log("commons: no suitable video found"); Status("No new video found on Wikimedia Commons"); done = true; Tell("none"); return; }
                string chosen = picks[new Random().Next(picks.Count)];
                for (int tries = 0; tries < 5 && replaceOld && LastUrl() == chosen; tries++) chosen = picks[new Random().Next(picks.Count)];   // Next video: a different one
                using (var r = await http.GetAsync(chosen, HttpCompletionOption.ResponseHeadersRead))
                {
                    r.EnsureSuccessStatusCode();
                    long whole = r.Content.Headers.ContentLength ?? 0, got = 0; int shownAt = -1, n; var buf = new byte[81920];
                    using (var fs = File.Create(part)) using (var from = await r.Content.ReadAsStreamAsync())
                        while (true) { var next = from.ReadAsync(buf, 0, buf.Length); if (await Task.WhenAny(next, Task.Delay(30000)) != next) throw new IOException("the download stood still"); if ((n = next.Result) == 0) break;   // the client's own time limit ends at the first byte
                            await fs.WriteAsync(buf, 0, n); got += n; int pc = whole > 0 ? (int)(got * 100 / whole) : 0; if (pc != shownAt) { shownAt = pc; Tell("load", pc / 100.0); } }
                    if (whole > 0 && got != whole) throw new IOException("the download stopped early");
                }
                if (!IsWebm(part)) { File.Delete(part); App.Log("commons: download was not a WebM video, deleted"); return; }
                Tell("check", 1); bool clean = await Task.Run(() => Wallpaper.Clean(part));
                if (!clean) { File.Delete(part); App.Log("commons: Defender flagged the downloaded video, deleted: " + chosen); return; }
                stem = "live-wm-" + DateTime.UtcNow.Ticks;
                File.Move(part, Path.Combine(Dir, stem + ".webm"));
                File.WriteAllText(Path.Combine(Dir, "live-wm-source.txt"), chosen);
                string thumb;
                if (thumbs.TryGetValue(chosen, out thumb))
                    try
                    {
                        string jp = Path.Combine(Dir, stem + ".jpg");
                        File.WriteAllBytes(jp + ".part", await http.GetByteArrayAsync(thumb));
                        if (await Task.Run(() => Wallpaper.Clean(jp + ".part"))) File.Move(jp + ".part", jp); else File.Delete(jp + ".part");
                    }
                    catch (Exception e) { App.Log("commons: still frame: " + e.Message); }   // no frame: Windows' video API makes one
                if (replaceOld)
                    foreach (var f in Directory.GetFiles(Dir, "live-wm-*").Where(f => !Path.GetFileName(f).StartsWith(stem) && !f.EndsWith("source.txt")))
                        try { File.Delete(f); } catch (IOException) { }   // still open in the page: Sweep-free, deleted next time
                App.Log("commons: live wallpaper " + chosen);
            }
            lastScene = ""; Write(); done = true; bool set = shownVideo == stem + ".webm" && lastScene.Length > 0; Tell(set ? "set" : ""); Status(set ? "New live wallpaper is set" : "New live wallpaper ready");
        }
        catch (Exception e) { App.Log("commons: " + e.Message + ", retrying in 10 minutes"); Status("Video download failed, trying again in 10 minutes"); try { File.Delete(part); } catch (Exception) { } Retry(); }
        finally { fetching = false; replaceOld = false; if (!done) Tell("fail"); }
    }

    // a short line in the notch, so a click on Next video always gets an answer
    internal static void Status(string text) { App.UI.BeginInvoke(new Action(() => Osd.Show("\uE91B", text, -1))); }

    static async void Retry()
    {
        await Task.Delay(TimeSpan.FromMinutes(10));
        lastScene = ""; Write();   // fetches again only if live is still on with no video of your own
    }

    // only real Commons uploads, WebM (the web engine plays it), wide enough for a screen, at most 1080p (4K is heavy without a graphics card), small enough to download
    internal static bool Pick(string url, string mime, long size, int width)
    {
        return url != null && url.StartsWith("https://upload.wikimedia.org/") && mime == "video/webm" && width >= 1280 && width <= 1920 && size > 0 && size < 120L * 1024 * 1024;
    }

    static bool IsWebm(string file)
    {
        var b = new byte[4];
        using (var f = File.OpenRead(file)) if (f.Read(b, 0, 4) < 4) return false;
        return b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3;   // EBML header (WebM/Matroska)
    }

    // ---- music.js: written each second, only when something changed; the page moves the position on by itself ----
    static void WriteMusic()
    {
        try
        {
            bool want = Settings.Get("music.tpl", "off") != "off" || Settings.Get("music.style", "off") != "off";
            if (Stage.On) Stage.Note();
            var m = new Dictionary<string, object> { { "on", want && Media.HasSession } };
            if (want && Media.HasSession)
            {
                int h = Media.ArtBytes == null ? 0 : Media.ArtBytes.Length ^ Media.Title.GetHashCode();
                if (h != artHash)
                {
                    artHash = h;
                    string old = artFile;
                    artFile = Media.ArtBytes == null ? "" : "art-" + ((uint)h).ToString("x8") + ".img";
                    if (artFile.Length > 0) File.WriteAllBytes(Path.Combine(Dir, artFile), Media.ArtBytes);   // shown as an <img> (drawing is allowed, reading pixels is not)
                    if (old.Length > 0 && old != artFile) try { File.Delete(Path.Combine(Dir, old)); } catch (IOException) { }
                    artDots = ""; artColor = "";
                    try { if (Media.ArtBytes != null) { artDots = Sample(Media.ArtBytes, 24, 15); using (var b = new System.Drawing.Bitmap(new MemoryStream(Media.ArtBytes))) { var c = Theme.Dominant(b); artColor = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); } } } catch (Exception) { }   // 24x15 cells = a square cover in 1.6-tall cells
                }
                m["playing"] = Media.Playing; m["title"] = Media.Title; m["artist"] = Media.Artist; m["art"] = artFile; m["dots"] = artDots; m["color"] = artColor;
                m["dur"] = Media.Duration.TotalSeconds;
                m["lines"] = Lyrics.Lines.Select(l => new object[] { Math.Round(l.Item1.TotalSeconds, 2), l.Item2 }).ToArray();
            }
            string key = new JavaScriptSerializer().Serialize(m);
            // position only re-sent when it drifts (seek, pause): writing it every second would rewrite the file every second
            double pos = Media.LivePosition().TotalSeconds;
            if (key == lastMusic && Math.Abs(pos - Expected()) < 1.5) return;
            lastMusic = key; sentPos = pos; sentAt = DateTime.UtcNow; sentPlaying = Media.Playing;
            m["pos"] = Math.Round(pos, 2); m["stamp"] = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            File.WriteAllText(Path.Combine(Dir, "music.js"), "window.GERMU_MUSIC = " + new JavaScriptSerializer().Serialize(m) + ";");
        }
        catch (Exception e) { lastMusic = ""; artHash = -1; App.Log("music page: " + e.Message); }   // written again at the next look
    }
    // your shift of the lyrics: written at once, and the lines on the desktop give way like a tape
    public static void Nudge(int way, string says) { if (Media.HasSession && Wallpaper.On) { WriteMusic(); Desk.Latest("tape", "window.germuTape&&germuTape(" + way + ",'" + says + "')"); } }
    internal static void BenchMusic() { WriteMusic(); }
    static double sentPos; static DateTime sentAt; static bool sentPlaying;
    static double Expected() { return sentPlaying ? sentPos + (DateTime.UtcNow - sentAt).TotalSeconds : sentPos; }
}
