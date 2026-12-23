using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// More of the self-test, a method for each feature. App.SelfTest runs it.
static class Tests
{
    public static void Run(Action<string, bool> check) { Habits_(check); Agenda_(check); Speed_(check); Files_(check); Lens_(check); News_(check); Care_(check); Typing_(check); Shots_(check); Games_(check); Student_(check); Ring_(check); Answers_(check); Mood_(check); Dev_(check); Tidy_(check); Mix_(check); Discover_(check); Quick_(check); Paste_(check); Guide_(check); Evening_(check); Trivia_(check); Later_(check); Reckon_(check); Garden_(check); Party_(check); Plot_(check); FiveWord_(check); Elements_(check); Bills_(check); Moon_(check); Limits_(check); TypeSound_(check); Sudoku_(check); Kanban_(check); DayMap_(check); Symbols_(check); Piano_(check); Often_(check); Haze_(check); Radio_(check); Podcasts_(check); Magazine_(check); Glance_(check); Pulse_(check); Framer_(check); Expander_(check); Reader_(check); Hear_(check); QrLong_(check); Tiny_(check); Cite_(check); Remap_(check); Row_(check); Walls_(check); Spread_(check); HoldUp_(check); WallShow_(check); ShotLine_(check); Letters_(check); Halo_(check); LetterCam_(check); Pup_(check); Reel_(check); Tour_(check); Standby_(check); Feels_(check); See_(check); Trim_(check); WayUp_(check); }

    // a picture that is white above and black below must come back that way: as a thumbnail, and as a film of the screen recorder's kind
    static void WayUp_(Action<string, bool> check)
    {
        string f = Path.Combine(Path.GetTempPath(), "germu-up-" + Guid.NewGuid().ToString("N") + ".png"); try { using (var b = new System.Drawing.Bitmap(400, 300)) { using (var g = System.Drawing.Graphics.FromImage(b)) { g.Clear(System.Drawing.Color.Black); g.FillRectangle(System.Drawing.Brushes.White, 0, 0, 400, 100); } b.Save(f, System.Drawing.Imaging.ImageFormat.Png); } var t = ShellIcon.Thumb(f, 200); var top = new byte[4]; var low = new byte[4]; if (t != null) { t.CopyPixels(new System.Windows.Int32Rect(t.PixelWidth / 2, 8, 1, 1), top, 4, 0); t.CopyPixels(new System.Windows.Int32Rect(t.PixelWidth / 2, t.PixelHeight - 8, 1, 1), low, 4, 0); } check("thumbnails: the right way up", t == null || top[0] > 200 && low[0] < 60); } finally { try { File.Delete(f); } catch (IOException) { } }
    }

    static void Hear_(Action<string, bool> check)
    {
        var h = new Hear(); Func<int, float, float[]> tone = (n, v) => Enumerable.Repeat(v, n * 2).ToArray(); h.Add(tone(480, .5f), 480, 500); h.Add(tone(480, .25f), 480, 980); h.Add(tone(480, 1), 480, 48000); var a = new float[20]; h.Mix(475, a); var gap = new float[20]; h.Mix(20000, gap); var late = new float[20]; h.Mix(48000 - 480 - 480 + 100, late); var none = new float[20]; h.Mix(60000, none); h.Mix(-50, none);
        check("recorded sound: each piece where it was heard, silence between", a[0] == .5f && a[19] == .25f && gap.All(v => v == 0) && late.All(v => v == 1) && none.All(v => v == 0)); var twice = new float[20]; h.Mix(0, twice); h.Mix(0, twice); check("recorded sound: two sources are added", twice.All(v => v == 1));
    }

    static void QrLong_(Action<string, bool> check)
    {
        // the dots of three codes that were compared with an independent maker of QR codes, as one number each
        Func<string, string> sum = t => { var m = Qr.Make(t); ulong h = 14695981039346656037; int n = m.GetLength(0); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) h = unchecked((h ^ (m[y, x] ? 1ul : 0ul)) * 1099511628211); return n + ":" + h.ToString("x"); }; bool tooLong = false; try { Qr.Make(new string('x', Qr.Most + 1)); } catch (ArgumentException) { tooLong = true; }
        check("QR codes: as an independent maker draws them", sum("https://example.com") == "33:e9a575da11ae6bcd" && sum(new string('x', 200)) == "53:acfc0fa19ce45d3b" && sum(new string('x', Qr.Most)) == "97:2404e215bb2d3691" && tooLong);
    }

    static void Tiny_(Action<string, bool> check)
    {
        var n = new Dictionary<IntPtr, string> { { (IntPtr)1, "Inbox - Mail" }, { (IntPtr)2, "Mail rules" }, { (IntPtr)3, "" }, { (IntPtr)4, "Song" } }; var w = new Dictionary<IntPtr, string> { { (IntPtr)1, "c:\\a\\chrome.exe" }, { (IntPtr)2, "c:\\a\\notepad.exe" }, { (IntPtr)3, "c:\\a\\ghost.exe" }, { (IntPtr)4, "c:\\a\\player.exe" } }; Func<string, int> pick = s => (int)Tiny.Pick(w, h => n[h], s); check("mini window: found by its title first, then by its program", pick("mail") == 2 && pick("inbox") == 1 && pick("PLAYER") == 4 && pick("ghost") == 0 && pick("nothing") == 0 && !Tiny.Say("minimize").Any());
    }

    static void Cite_(Action<string, bool> check)
    {
        var a = new Cite.Source { Kind = "article", Title = "On Owls", In = "Nature", Year = 1953, Volume = "171", Issue = "4356", Pages = "737-738", Doi = "10.1/x", People = { new Cite.Person { First = "James D.", Last = "Watson" }, new Cite.Person { First = "Jean-Paul", Last = "Crick" } } }; Func<Cite.Source, int, string> w = (s, i) => Cite.Plain(Cite.Write(s, i));
        check("references: an article in every style", w(a, 0) == "Watson, J. D., & Crick, J.-P. (1953). On Owls. Nature, 171(4356), 737\u2013738. https://doi.org/10.1/x" && w(a, 1) == "Watson, James D., and Jean-Paul Crick. \u201COn Owls.\u201D Nature, vol. 171, no. 4356, 1953, pp. 737\u201338, https://doi.org/10.1/x." && w(a, 2) == "Watson, James D., and Jean-Paul Crick. 1953. \u201COn Owls.\u201D Nature 171 (4356): 737\u201338. https://doi.org/10.1/x." && w(a, 3) == "Watson, J.D. and Crick, J.-P. (1953) \u2018On Owls\u2019, Nature, 171(4356), pp. 737\u2013738. Available at: https://doi.org/10.1/x." && w(a, 4).StartsWith("@article{watson1953,") && w(a, 4).Contains("737--738"));
        var b = Cite.Book("{\"ISBN:1\":{\"title\":\"Mr. Fox\",\"authors\":[{\"name\":\"Roald Dahl\"}],\"publishers\":[{\"name\":\"Puffin\"}],\"publish_date\":\"October 1, 1988\"}}"); var p = Cite.Page("<title>Big Owls - The Site</title><meta property='og:site_name' content='The Site'><meta name=\"author\" content=\"Ann de Vries\"><meta property='article:published_time' content='2024-05-03T10:00:00Z'>", "https://www.site.org/a"); p.Seen = "2026-12-23";
        check("references: books and pages", w(b, 0) == "Dahl, R. (1988). Mr. Fox. Puffin." && w(b, 1) == "Dahl, Roald. Mr. Fox. Puffin, 1988." && Cite.Book("{}") == null && w(p, 0) == "de Vries, A. (2024, May 3). Big Owls. The Site. https://www.site.org/a" && w(p, 1).EndsWith("The Site, 3 May 2024, www.site.org/a. Accessed 23 Dec. 2026.") && w(new Cite.Source { Title = "X", In = "Y", Url = "u" }, 0) == "X. (n.d.). Y. u");
        var c = new Cite.Source { Kind = "chapter", Title = "How owls hear in the dark", In = "Night life", Publisher = "Reed", Year = 2020, Pages = "10-19", People = { new Cite.Person { First = "Ann", Last = "Lee" } } }; check("references: a chapter, and the letters of titles", w(c, 0) == "Lee, A. (2020). How owls hear in the dark. In Night life (pp. 10\u201319). Reed." && w(c, 1) == "Lee, Ann. \u201CHow Owls Hear in the Dark.\u201D Night Life, Reed, 2020, pp. 10\u201319." && w(c, 2) == "Lee, Ann. 2020. \u201CHow Owls Hear in the Dark.\u201D In Night Life, 10\u201319. Reed." && w(c, 3) == "Lee, A. (2020) \u2018How owls hear in the dark\u2019, in Night life. Reed, pp. 10\u201319." && Cite.Headline("the iPhone and DNA: a self-made story of it") == "The iPhone and DNA: A Self-Made Story of It" && Cite.Page("<title>Owl - Wikipedia</title>", "https://en.wikipedia.org/wiki/Owl").In == "Wikipedia" && Cite.Page("<title>Owl - Wikipedia</title>", "https://en.wikipedia.org/wiki/Owl").Title == "Owl" && Cite.Page("<title>Cats - and dogs</title>", "https://x.org/").Title == "Cats - and dogs"); check("references: page ranges", Cite.Brief("646-674", true) == "646\u201374" && Cite.Brief("103-104", true) == "103\u20134" && Cite.Brief("103-104", false) == "103\u201304" && Cite.Brief("100-104", true) == "100\u2013104" && Cite.Brief("96-101", true) == "96\u2013101" && Cite.Brief("e12", true) == "e12" && Cite.Brief("1190-1203", true) == "1190\u2013203" && Cite.Brief("1496-1500", true) == "1496\u2013500"); check("references: numbers are known", Cite.Isbn("978-0-14-032872-1") == "9780140328721" && Cite.Isbn("0-306-40615-2") == "0306406152" && Cite.Isbn("9780140328722") == null && Cite.Isbn("080442957X") != null && Cite.Doi("see https://doi.org/10.1038/171737a0.") == "10.1038/171737a0" && Cite.Doi("10.5") == null); var u = Cite.Unpack(Cite.Pack(a)); string h = Cite.Html("<p>\u20B9</p>"); check("references: kept and copied", u != null && w(u, 0) == w(a, 0) && Cite.Unpack("x") == null && h.Contains("StartHTML:0000000105") && Encoding.UTF8.GetByteCount(h) == int.Parse(System.Text.RegularExpressions.Regex.Match(h, @"EndHTML:(\d+)").Groups[1].Value));
    }

    static void Remap_(Action<string, bool> check)
    {
        var d = Remap.Read("14:1B 91:B3 5B:41 41:00 junk 13:13"); check("changed keys: read, and none that would lock you out", d.Count == 2 && d[0x14] == 0x1B && Remap.Read(Remap.Write(d)).Count == 2 && Remap.Wrong(0x5B, 0x41) != null && Remap.Wrong(0x41, 0) != null && Remap.Wrong(0x14, 0) == null && Remap.Wrong(0x14, 0x14) != null && Remap.Name(0x14) == "Caps Lock" && Remap.Name(0x41) == "A" && Remap.Name(0x74) == "F5" && Remap.Say("make caps lock act as esc").Count() == 1 && !Remap.Say("make tea as usual").Any());
        check("changed keys: others pass, and so does what G-Notch sends", !Remap.Key(0x42, true, false, false) && !Remap.Key(0x42, false, false, false) && !Remap.Key(0x14, true, true, true));
    }

    static void Row_(Action<string, bool> check) { bool c; check("closed notch: the time in the middle, and no hole when one side is longer", Notch.Row(50, 34, 60, out c) == 170 && c && Notch.Row(50, 34, 140, out c) == 244 && !c && Notch.Row(50, 0, 60, out c) == 122 && !c); }

    static void Walls_(Action<string, bool> check)
    {
        bool more; var p = Walls.Photos("{\"data\":[{\"purity\":\"sfw\",\"path\":\"https://w.wallhaven.cc/a.jpg\",\"url\":\"u\",\"resolution\":\"2560x1440\",\"thumbs\":{\"large\":\"https://th.wallhaven.cc/a.jpg\"}},{\"purity\":\"sketchy\",\"path\":\"https://w.wallhaven.cc/b.jpg\",\"thumbs\":{\"large\":\"https://th.wallhaven.cc/b.jpg\"}},{\"purity\":\"sfw\",\"path\":\"https://evil.example/c.jpg\",\"thumbs\":{\"large\":\"https://th.wallhaven.cc/c.jpg\"}}],\"meta\":{\"current_page\":1,\"last_page\":3}}", out more); check("wallpapers: only safe ones, only from where they should come", p.Count == 1 && more && p[0].Size == "2560 \u00D7 1440");
        var f = Walls.Films("<source srcset=/i/c/364x205/media/12/red-moon.3840x2160.jpg.webp><source srcset=/i/c/364x205/media/12/red-moon.3840x2160.jpg type=image/jpeg><img src=/i/c/364x205/media/12/red-moon.3840x2160.jpg><img src=/i/c/48x48/media/9/menu.3840x2160.jpg>"); check("wallpapers: moving ones are read, the page's menu is not", f.Count == 1 && f[0].Title == "Red Moon" && f[0].File == "https://motionbgs.com/dl/hd/12" && Walls.FilmUrl(1, "", 2) == "https://motionbgs.com/tag:anime/2/" && Walls.FilmUrl(-1, "a b", 1) == "https://motionbgs.com/search?q=a%20b" && Walls.Slug("?Cherry blossom!") == "cherry-blossom" && Walls.Say("wallpaper of samurai").Count() == 1 && Walls.Kinds.All(k => k.Length == 4));
    }

    static void Spread_(Action<string, bool> check) { check("settings in full screen: both columns about as long, in order", Spread.Cut(new[] { 100.0, 100, 100, 100 }) == 2 && Spread.Cut(new[] { 500.0, 100, 100, 100 }) == 1 && Spread.Cut(new[] { 100.0, 100, 100, 500 }) == 3 && Spread.Cut(new[] { 100.0 }) == 1); }

    static void HoldUp_(Action<string, bool> check)
    {
        // a red thing fills a third of the picture; the room is yellowish, and the camera opens up in the dark
        Func<double, byte> enc = x => { x = Math.Max(0, Math.Min(1, x)); return (byte)Math.Round(255 * (x <= .0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - .055)); }; double[] thing = { .06, .08, .5 }, wall = { .4, .4, .4 }, room = { .05, .1, .14 };
        foreach (double gain in new[] { 1.0, 1.8 }) { var lit = new byte[900 * 4]; var dark = new byte[900 * 4]; for (int i = 0; i < 900; i++) for (int c = 0; c < 3; c++) { bool near = i % 3 == 0; double r = near ? thing[c] : wall[c]; lit[i * 4 + c] = enc(r * (room[c] + (near ? .9 : .002))); dark[i * 4 + c] = enc(r * room[c] * gain); }
            var got = HoldUp.Real(lit, dark); check("what colour is it: the room's light taken off, camera " + gain, Math.Abs(got.R - enc(.5 * 1.04)) < 8 && Math.Abs(got.G - enc(.08 * 1.04)) < 8 && Math.Abs(got.B - enc(.06 * 1.04)) < 8); }
        check("what colour is it: names, and something new in front", HoldUp.Called(System.Windows.Media.Color.FromRgb(250, 130, 118)) == "Salmon" && HoldUp.Called(System.Windows.Media.Color.FromRgb(1, 2, 126)) == "Navy" && HoldUp.Apart(new byte[] { 10, 10, 10, 0 }, new byte[] { 50, 50, 50, 0 }) == 40 && HoldUp.Say("what colour is this").Count() == 1 && !HoldUp.Say("what colour is the sky").Any());
    }

    static void WallShow_(Action<string, bool> check)
    {
        for (int st = 0; st < Lay.Names.Length; st++) foreach (double w in new[] { 1536.0, 1280 })
        {
            double h = w * 9 / 16; bool ok = true, moves = true, mine = true; var mid = Lay.At(st, 6, 6, w, h); ok &= mid.X > 0 && mid.X < w && mid.Y > h * .2 && mid.Y < h * .8 && mid.O == 1 && mid.Dark < .01 && Lay.Hits(mid, new System.Windows.Point(mid.X, mid.Y));
            for (int i = 0; i < 20; i++) { var p = Lay.At(st, i, 6, w, h); ok &= p.P.Length == 48 && p.P.All(x => !double.IsNaN(x.X) && !double.IsInfinity(x.X) && !double.IsNaN(x.Y)) && !double.IsNaN(p.X + p.Y + p.W + p.H + p.O + p.Z); if (i != 6) mine &= p.Z < mid.Z && (p.W * p.H < mid.W * mid.H * 1.01 || st == 6); }
            for (double at = 5; at < 7; at += .01) { var a = Lay.At(st, 6, at, w, h); var b = Lay.At(st, 6, at + .01, w, h); moves &= Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < w * .02 && Math.Abs(a.W - b.W) < w * .02; }
            check("wallpaper show: " + Lay.Names[st] + " at " + w + (ok ? "" : " wrong place") + (mine ? "" : " not in front") + (moves ? "" : " jumps"), ok && mine && moves);
        }
        var one = Lay.At(0, 6, 6, 1536, 864); var full = Lay.Between(one, Lay.Full(1536, 864), 1); check("wallpaper show: the chosen one fills the screen", full.X == 768 && full.W == 1536 && Math.Abs(full.P.Max(p => p.X) - 768) < 1 && Math.Abs(full.P.Min(p => p.Y) + 432) < 1 && WallShow_Say("wallpaper show") && !WallShow_Say("wallpaper space"));
    }
    static bool WallShow_Say(string q) { return Walls.Say(q).First().Text == "Wallpaper show"; }

    static void ShotLine_(Action<string, bool> check)
    {
        double a = 24, v = 0, most = 0; for (int i = 0; i < 60 * 8; i++) { ShotLine.Swing(ref a, ref v, 1 / 240.0); most = Math.Max(most, -a); } bool swings = most > 12 && most < 24; for (int i = 0; i < 240 * 5; i++) ShotLine.Swing(ref a, ref v, 1 / 240.0);
        check("screenshot line: a card swings past its peg and comes to rest", swings && Math.Abs(a) < .2); check("screenshot line: every card has its place, and a sheet is there for every phone effect", ShotLine.Place(1) - ShotLine.Place(0) > 100 && PhoneShow.Names.All(n => File.Exists(FxPicture.Sheet(n))) && PhoneFx.Names.Length == PhoneFx.Says.Length && PhoneFx.Groups.SelectMany(g => g.Item2).OrderBy(n => n).SequenceEqual(PhoneFx.Names.OrderBy(n => n)));
    }

    static void Letters_(Action<string, bool> check)
    {
        var l = new[] { "a", "b", "c" }.Select(n => new Walls.Item { Page = "https://motionbgs.com/" + n }).ToList(); check("a new video every day: once a day, and never one you had", Walls.Due("2026-12-22", new DateTime(2026, 12, 23, 9, 0, 0)) && !Walls.Due("2026-12-23", new DateTime(2026, 12, 23, 23, 0, 0)) && Walls.Choose(l, new[] { l[0].Page, l[2].Page }, 77) == l[1] && Walls.Choose(l, l.Select(i => i.Page).ToArray(), 1) == null);
        string js = File.ReadAllText(Path.Combine(Wallpaper.Live, "scene-view.js")); check("video in letters: the page has its canvas and its sizes", js.Contains("[14, 20, 30][sc.size") && Walls.Sizes.Length == 3 && File.ReadAllText(Path.Combine(Wallpaper.Live, "index.html")).Contains("id=\"film\""));
    }

    static void Halo_(Action<string, bool> check)
    {
        var box = new System.Windows.Rect(300, 0, 200, 34); var hang = Halo.Edge(box, 17, false, 2, 100).Bounds; var drop = Halo.Edge(box, 17, true, 2, 100).Bounds;
        check("notch light: around the notch, along the edge of the screen, never over it", hang.Left < 200 && hang.Right > 600 && hang.Top >= 0 && Math.Abs(hang.Bottom - 36) < .5 && Math.Abs(drop.Width - 204) < .5 && Halo.Edge(new System.Windows.Rect(0, 0, 20, 10), 60, false, 0, 0).Bounds.Height <= 10.5);
        check("notch light: comes at once and goes by itself", Halo.Bright(0) == 0 && Halo.Bright(.3) == 1 && Halo.Bright(1.5) < 1 && Halo.Bright(2) == 0);
    }

    static void LetterCam_(Action<string, bool> check)
    {
        const int w = 320, h = 180; var cam = new byte[w * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { byte v = (byte)(x < w / 2 ? 240 : 10); int i = (y * w + x) * 4; cam[i] = cam[i + 1] = cam[i + 2] = v; } double lo, hi; LetterCam.Range(cam, out lo, out hi); var to = new int[1920 * 1080]; bool ok = true; var sw = System.Diagnostics.Stopwatch.StartNew(); long took = 0;
        for (int look = 0; look < LetterCam.Looks.Length; look++) { var f = LetterCam.Font(look); sw.Restart(); LetterCam.Draw(cam, w, h, to, f, look, System.Windows.Media.Colors.Teal, lo, hi, 5); took = Math.Max(took, sw.ElapsedMilliseconds); long left = 0, right = 0; for (int y = 0; y < 1080; y += 3) for (int x = 0; x < 960; x += 3) { left += to[y * 1920 + x] >> 8 & 255; right += to[y * 1920 + 960 + x] >> 8 & 255; } ok &= right > left * 5 + 1000; }
        check("letters mirror: bright is dense, dark is empty, and left is left as in a mirror (" + took + " ms a picture)", ok && lo < .1 && hi > .9); check("copies: short, on one line", ClipHistory.Echo("a\r\n  b") == "a b" && ClipHistory.Echo(new string('x', 40)).Length == 26 && ClipHistory.Echo(null) == "Picture copied");
    }

    static void Pup_(Action<string, bool> check)
    {
        bool rests = true, near = true; foreach (Mood a in Enum.GetValues(typeof(Mood))) foreach (Mood z in Enum.GetValues(typeof(Mood))) { var now = Mascot.Of(a, 0).Numbers(); var goal = Mascot.Of(z, 2).Numbers(); var speed = new double[now.Length]; int n = 0; while (Pup.Step(now, speed, goal, 1 / 60.0) && n < 400) { n++; near &= now[0] > -.6 && now[0] < 1.6 && now[4] > -.3 && now[4] < 1.4; } rests &= n < 200 && now.SequenceEqual(goal); }
        check("Germu: flows from every mood to every other and comes to rest", rests && near); check("Germu: only what floats keeps moving", Mascot.Round_(Mood.Idle) == 0 && Mascot.Round_(Mood.Love) > 0 && Mascot.NightActs.Contains(Mood.Stargaze));
    }

    static void Reel_(Action<string, bool> check)
    {
        var r = Recorder.Tall(new System.Drawing.Rectangle(0, 0, 1920, 1080)); check("reel: a phone-shaped strip in the middle, made full size; other areas stay as they are", r.Width == 608 && r.Height == 1080 && r.X == 656 && Recorder.Out(r) == new System.Drawing.Size(1080, 1920) && Recorder.Out(new System.Drawing.Rectangle(0, 0, 640, 360)) == new System.Drawing.Size(640, 360) && Recorder.Out(new System.Drawing.Rectangle(0, 0, 300, 900)).Width == 300 && Recorder.Say("record a reel").Count() == 1 && !Recorder.Say("reel in").Any());
    }

    static void Tour_(Action<string, bool> check) { check("demo: its lines fit a phone-shaped picture", Tour.Rows("Wallpapers in eleven styles", 19).SequenceEqual(new[] { "Wallpapers in", "eleven styles" }) && Tour.Rows("Hello", 19).Length == 1 && Tour.Say_("demo reel").Count() == 2 && !Tour.Say_("demolition").Any()); }

    static void Standby_(Action<string, bool> check) { var noon = new DateTime(2026, 12, 23, 12, 0, 0); check("standby: Germu sleeps at night and is glad of music", Enumerable.Range(0, 20).All(i => Standby.Does(noon.AddHours(14), true, i) == Mood.Sleep) && Enumerable.Range(0, 20).All(i => Standby.Does(noon, true, i) != Mood.Sleep) && Enumerable.Range(0, 20).Select(i => Standby.Does(noon, false, i)).Distinct().Count() > 4); }

    static void Feels_(Action<string, bool> check) { check("Germu: takes messages each in her own way", Mascot.Feels("Discord") == Mood.Surprised && Mascot.Feels(null) == Mood.Surprised && Mascot.Feels("germu.download") == Mood.Treat && Mascot.Feels("germu.battery") == Mood.Yawn && Mascot.Feels("germu.meet") == Mood.Surprised && Mascot.Feels("germu.recap") == Mood.Love); }

    static void See_(Action<string, bool> check) { var i = new Walls.Item { Film = true, File = "https://motionbgs.com/dl/hd/123", Page = "https://motionbgs.com/red-moon" }; string a = Walls.Glimpse(i); i.Page = "https://motionbgs.com/../x"; string b = Walls.Glimpse(i); i.Page = "https://motionbgs.com/red-moon"; i.File = "https://elsewhere.com/dl/hd/123"; check("wallpaper show: moving ones play a small film, only from their own site", a == "https://motionbgs.com/media/123/red-moon.960x540.mp4" && b == null && Walls.Glimpse(i) == null); }

    static void Trim_(Action<string, bool> check)
    {
        Func<double, double, bool, string> e = (a, b, m) => { Trim.Ends(ref a, ref b, 10, m); return a + " " + b; }; check("trim: the ends stay in the film and apart", e(-1, 12, true) == "0 10" && e(5, 4, true) == "3.75 4" && e(5, 4, false) == "5 5.25" && e(9.9, 10, false) == "9.9 10" && Trim.Film("a.MP4") && !Trim.Film("a.png"));
        check("trim: size and rate", Trim.Fit(1920, 1080, 1280).Equals(Tuple.Create(1280, 720)) && Trim.Fit(1081, 1921, 1280).Item2 == 1280 && Trim.Fit(641, 361, 1280).Equals(Tuple.Create(640, 360)) && Trim.Rate(0, 1920 * 1080, false) > Trim.Rate(0, 1920 * 1080, true) && Trim.Rate(2000000, 1920 * 1080, false) == 2200000 && Trim.Rate(500000, 640 * 360, true) == 300000 && Trim.Clock(75.2) == "1:15.2");
    }

    static void Reader_(Action<string, bool> check)
    {
        var w = Reader.Words("One  two \u2014 three\n\nincomprehensibilities well-considered-arguments."); check("speed reader: words", w.Count == 8 && w[5] == "well-" && w[1] == "two \u2014" && w.All(x => x.Length <= 16) && string.Concat(w).Replace("-", "").Contains("incomprehensibilities") && Reader.Words("  ").Count == 0 && Reader.Words(new string('x', 500)).All(x => x.Length <= 16));
        check("speed reader: where the eye rests, and for how long", Reader.Pivot("a") == 0 && Reader.Pivot("word") == 1 && Reader.Pivot("reading") == 2 && Reader.Pivot("\"Hello,") == 2 && Reader.Pivot("...") <= 2 && Reader.Pivot("extraordinary") == 3 && Reader.Hold("end.") > Reader.Hold("end,") && Reader.Hold("end,") > Reader.Hold("end") && Reader.Hold("extraordinarily") > Reader.Hold("cat"));
    }

    static void Expander_(Action<string, bool> check)
    {
        var l = new List<Expander.Item> { new Expander.Item { Short = ";m", Text = "a" }, new Expander.Item { Short = ";mail", Text = "b" }, new Expander.Item { Short = "brb", Text = "c" } }; Func<string, string> hit = s => { bool e; var i = Expander.Match(l, s, out e); return i == null ? "" : i.Text + (e ? "+" : ""); };
        check("expander: only the whole word", hit("hello ;m") == "a" && hit("x;m") == "a" && hit("brb") == "" && hit("brb ") == "c+" && hit("ok brb.") == "c+" && hit("abrb ") == "" && hit("brbs ") == "" && hit("me@brb.") == "" && hit("") == "" && Expander.Good(";a") && !Expander.Good("a") && !Expander.Good("a b"));
        var r = Expander.Read(Expander.Write(new Expander.Item { Short = ";x", Text = "one\r\ntwo\t\\n" })); int from; string f = Expander.Fill("Dear {cursor}, {time} {clipboard}", new DateTime(2026, 1, 2, 3, 4, 0), () => "{date}", out from); check("expander: kept, and filled in", r.Text == "one\ntwo\t\\n" && Expander.Read("x") == null && f == "Dear , " + new DateTime(2026, 1, 2, 3, 4, 0).ToString("t") + " {date}" && from == f.Length - 5);
    }

    static void Framer_(Action<string, bool> check)
    {
        System.Windows.Size w; var a = Framer.Lay(1000, 500, .1, 0, out w); bool plain = w.Width == 1200 && w.Height == 700 && a.X == 100 && a.Y == 100; bool shapes = true; for (int i = 1; i < 5; i++) { var r = Framer.Lay(1000, 500, .05, i, out w); double want = new[] { 0, 16 / 9.0, 4 / 3.0, 1, 9 / 16.0 }[i]; shapes = shapes && Math.Abs(w.Width / w.Height - want) < .01 && r.X >= 49 && r.Y >= 49 && Math.Abs(r.X * 2 + r.Width - w.Width) < 1; }
        var px = new byte[40 * 20 * 4]; for (int i = 0; i < px.Length; i += 4) { px[i + 2] = 255; px[i + 3] = 255; } var p = System.Windows.Media.Imaging.BitmapSource.Create(40, 20, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, px, 160); var o = Framer.Draw(p, 6, .1, 0, 0); var mid = new byte[4]; o.CopyPixels(new System.Windows.Int32Rect(o.PixelWidth / 2, o.PixelHeight / 2, 1, 1), mid, 4, 0); var own = Framer.Own(p); check("frame: sizes, shapes, and the picture stays as it was", plain && shapes && o.PixelWidth == 48 && o.PixelHeight == 28 && mid[2] == 255 && mid[1] == 0 && own[0].R > own[1].R && own[1].G < 20);
    }

    static void Pulse_(Action<string, bool> check)
    {
        var d = new Dictionary<string, Pulse.Day>(); d["2026-12-23"] = new Pulse.Day { Keys = 5, Clicks = 2, Way = 1234.4, Wheel = 7 }; d["2026-12-23"].Hours[9] = 5; for (int i = 0; i < 420; i++) d[new DateTime(2025, 1, 1).AddDays(i).ToString("yyyy-MM-dd")] = new Pulse.Day { Keys = i }; var r = Pulse.Read(Pulse.Write(d).Concat(new[] { "x", "2026-01-01\t1\t2\t3\t4\t5" })); var x = r["2026-12-23"];
        check("your numbers: kept and read back, for a year and a bit", r.Count == 400 && x.Keys == 5 && x.Clicks == 2 && x.Way == 1234 && x.Wheel == 7 && x.Hours[9] == 5 && x.Hours.Sum() == 5 && Pulse.Like(100) == "Just begun" && Pulse.Like(105000).Contains("football") && Pulse.Like(9000000).Contains("Everest") && Pulse.Pages(3600) == "About 2 pages" && Pulse.Pages(10) == "Not a page yet");
    }

    static void Glance_(Action<string, bool> check)
    {
        Func<string, string> k = p => Glance.Of(p, false).ToString(); check("glance: what a file is", k("a.JPG") == "Picture" && k("b.mp4") == "Film" && k("c.flac") == "Sound" && k("d.cs") == "Text" && k("README") == "Text" && k("e.zip") == "Pack" && k("f.exe") == "Other" && k("g.pdf") == "Pages" && Glance.Of("x.zip", true) == Glance.Kind.Folder);
        Func<byte[], string> w = b => Glance.Words(b, b.Length); check("glance: text in every coding, and only text", w(Encoding.UTF8.GetBytes("a\u20B9")) == "a\u20B9" && w(new byte[] { 0xEF, 0xBB, 0xBF, 65 }) == "A" && w(new byte[] { 0xFF, 0xFE, 65, 0 }) == "A" && w(new byte[] { 0xFE, 0xFF, 0, 65 }) == "A" && w(new byte[] { 77, 90, 0, 3 }) == null && w(new byte[0]) == "" && Glance.Away((System.IO.FileAttributes)0x400020) && !Glance.Away(System.IO.FileAttributes.Archive));
        check("glance: keys pass through when no file list is in front", !Glance.Key_(0x1B, true) && !Glance.Key_(0x1B, false) && !Glance.Key_(0x41, true) && !Glance.Key_(0x41, false));
    }

    static void Magazine_(Action<string, bool> check)
    {
        var p = Magazine.Parse("{\"image\":{\"thumbnail\":{\"source\":\"https://thumb.wikimedia.org/a/960px-x.jpg?u=1\"},\"image\":{\"source\":\"https://upload.wikimedia.org/a/x.jpg\",\"width\":4000,\"height\":2600},\"artist\":{\"text\":\"Ann\"},\"license\":{\"type\":\"CC0\"},\"description\":{\"text\":\" A\\n hill \"}},\"tfa\":{\"titles\":{\"normalized\":\"T\"},\"extract\":\"E\",\"content_urls\":{\"desktop\":{\"page\":\"https://evil.example/x\"}}},\"dyk\":[{\"text\":\"... that owls can turn their heads far?\"},{\"text\":\"\"}],\"mostread\":{\"articles\":[{\"titles\":{\"normalized\":\"Moon\"},\"content_urls\":{\"desktop\":{\"page\":\"https://en.wikipedia.org/wiki/Moon\"}}}]}}", DateTime.Today);
        check("page of the day: read, and only from Wikimedia", p.About == "A hill" && p.By == "Ann" && p.Large.Contains("/1920px-") && Magazine.Fits(p) && p.Link == "" && p.Facts.Count == 1 && p.Facts[0] == "Owls can turn their heads far." && p.Read.Count == 1 && Magazine.Parse("{}", DateTime.Today).Picture == "" && !Magazine.Fits(Magazine.Parse("{}", DateTime.Today)) && Magazine.Bigger("a/960px-x", "whole", 1200) == "whole");
    }

    static void Podcasts_(Action<string, bool> check)
    {
        var s = Podcasts.Found("{\"results\":[{\"collectionName\":\"A\",\"artistName\":\"B\",\"feedUrl\":\"https://x.org/f\",\"artworkUrl100\":\"https://x.org/p\"},{\"collectionName\":\"no feed\"},{\"collectionName\":\"C\",\"feedUrl\":\"https://x.org/f\"}]}"); var e = Podcasts.Episodes("<?xml version='1.0'?><rss xmlns:itunes='http://www.itunes.com/dtds/podcast-1.0.dtd'><channel><item><title>Old</title><pubDate>Mon, 02 Nov 2026 04:08:10 +1100</pubDate><enclosure url='https://x.org/1.mp3' type='audio/mpeg'/><itunes:duration>1:02:03</itunes:duration></item><item><title> New  one </title><pubDate>Tue, 03 Nov 2026 10:00:00 EST</pubDate><enclosure url='https://x.org/2.mp3' type='audio/mpeg'/><itunes:duration>95</itunes:duration></item><item><title>No sound</title></item><item><title>Film</title><enclosure url='https://x.org/3.mp4' type='video/mp4'/></item></channel></rss>", s[0]);
        check("podcasts: shows and episodes are read", s.Count == 1 && s[0].Art == "https://x.org/p" && e.Count == 2 && e[0].Title == "New one" && e[0].Length == 95 && e[1].Length == 3723 && e[1].On.ToUniversalTime() == new DateTime(2026, 11, 1, 17, 8, 10) && Podcasts.Seconds("x") == 0 && Podcasts.Clock(3723) == "1:02:03" && Podcasts.Clock(65) == "1:05");
        List<Podcasts.Show> l; Dictionary<string, int> at; Podcasts.Episode last; Podcasts.Read(Podcasts.Write(s, new Dictionary<string, int> { { "https://x.org/1.mp3", 77 }, { "https://x.org/2.mp3", -1 } }, e[0]).Concat(new[] { "rubbish", "", "show\tx" }), out l, out at, out last); check("podcasts: kept and read back", l.Count == 1 && l[0].Name == "A" && at.Count == 2 && at["https://x.org/2.mp3"] == -1 && last.Title == "New one" && last.Length == 95);
    }

    static void Radio_(Action<string, bool> check)
    {
        var l = NetRadio.Parse("[{\"name\":\" A\\tB \",\"url_resolved\":\"https://x.org/a.mp3\",\"codec\":\"MP3\",\"bitrate\":128,\"tags\":\"lofi,chill, study ,x,more\",\"countrycode\":\"IN\",\"hls\":0},{\"name\":\"a b\",\"url_resolved\":\"https://x.org/b\",\"codec\":\"MP3\"},{\"name\":\"C\",\"url_resolved\":\"file:///c:/x.mp3\",\"codec\":\"MP3\"},{\"name\":\"D\",\"url_resolved\":\"https://x.org/d\",\"codec\":\"OGG\"},{\"name\":\"E\",\"url_resolved\":\"https://x.org/e.m3u8\",\"codec\":\"AAC\"},{\"name\":\"F\",\"url\":\"http://x.org/f\",\"url_resolved\":null,\"codec\":\"AAC+\",\"hls\":0}]");
        check("radio: only stations that can be played, each once", l.Count == 2 && l[0].Name == "A B" && l[0].Tags == "lofi, chill, study" && l[0].Rate == 128 && l[1].Url == "http://x.org/f" && NetRadio.Parse("[]").Count == 0); var r = NetRadio.Read(NetRadio.Write(l[0])); check("radio: kept and read back", r.Name == "A B" && r.Url == l[0].Url && r.Land == "IN" && NetRadio.Read("x") == null && NetRadio.Read("file:///c:/a\tb\t\t\t1") == null && NetRadio.Say("radio lofi").Count() == 1 && !NetRadio.Say("radioactive").Any());
    }

    static void Haze_(Action<string, bool> check) { check("haze: behind apps, not over the desktop, a film or our own panels", Haze.Way("Chrome_WidgetWin_1", false, false) == 1 && Haze.Way("Progman", false, false) == 0 && Haze.Way("", false, false) == 0 && Haze.Way("x", false, true) == 0 && Haze.Way("x", true, false) == -1 && Haze.Way("#32768", false, false) == -1 && Haze.Say("haze").Any() && !Haze.Say("hazel").Any()); }

    static void Often_(Action<string, bool> check)
    {
        string k = ""; for (int i = 0; i < 4; i++) { k = Often.After(k, "Board"); k = Often.After(k, "Board"); k = Often.After(k, "Alarms"); } string two = k; for (int i = 0; i < 3; i++) k = Often.After(k, "Sudoku"); string far = k; for (int i = 0; i < 150; i++) far = Often.After(far, "Moon"); check("tools: the ones you open most come first, in a full row", Often.Top(two, 3, x => true).Count == 0 && string.Join(" ", Often.Top(k, 3, x => true)) == "Board Alarms Sudoku" && Often.Top(far, 1, x => true)[0] == "Moon" && Limits.Read(far).Values.Sum() < 100 && Often.Top("", 3, x => true).Count == 0 && Often.Top(k, 3, x => x != "Board").Count == 0);
        var all = ToolsPanel.Groups.SelectMany(g => g.Skip(1)).ToList(); check("tools: each in one group", all.Count == all.Distinct().Count());
    }

    static void Piano_(Action<string, bool> check)
    {
        bool fine = true; for (int k = 0; k < Piano.Sounds.Length; k++) { var f = Piano.Make(k); float most = f.Max(v => Math.Abs(v)); fine = fine && most > .5 && most <= .81 && Math.Abs(f[0]) < .05 && Math.Abs(f.Last()) < .01 && !f.Any(float.IsNaN); } check("piano: every sound is loud enough, never too loud, and ends in silence", fine);
        check("piano: notes and keys", Piano.Name(0) == "C4" && Piano.Name(-1) == "B3" && Piano.Name(21) == "A5" && Piano.Black(1) && !Piano.Black(4) && Piano.Black(-2) && Piano.Keys.Length == 18 && Piano.Keys.Distinct().Count() == 18 && Piano.Joy.Split(',').Length == 30);
    }

    static void Symbols_(Action<string, bool> check)
    {
        check("symbols: each has a name, and is found by it", Symbols.All.Count > 200 && Symbols.All.All(o => o.Text.Length > 0 && o.Name.Length > 1) && Symbols.Find("rupee")[0].Text == "\u20B9" && Symbols.Find("right arr")[0].Text == "\u2192" && Symbols.Find("half")[0].Text == "\u00BD" && Symbols.Find("shrug")[0].Text.StartsWith("\u00AF\\_(") && Symbols.Find("qqq").Count == 0 && Symbols.Find("").Count == 0 && Symbols.All.Where(o => o.Group < 6).All(o => o.Text.Length == 1));
        check("symbols: morse both ways, and spelling", Symbols.Morse("sos 1") == "... --- ... / .----" && Symbols.Morse("... --- ... / .----") == "SOS 1" && Symbols.Spell("ab1") == "Alfa Bravo One");
        Func<string, string, string> s = (a, b) => { var l = Symbols.Solve(a, b); return l == null ? "?" : string.Join(" ", l.Select(v => Formula.Tidy(Math.Round(v, 6)))); }; check("solving for x", s("x^2 - 5x + 6", "0") == "2 3" && s("2x + 3", "11") == "4" && s("x^2 - 2x + 1", "0") == "1" && s("x^2 + 1", "0") == "" && s("x^3", "x") == "-1 0 1" && s("e^x", "10") == "2.302585" && s("3", "3") == "?" && s("apples", "3") == "?" && Symbols.Say("y = 2x").Count == 0);
        TimeSpan t; check("bedtime: whole sleep cycles", Symbols.Clock("7 am", out t) && t.TotalHours == 7 && Symbols.Beds(t)[0] == new TimeSpan(21, 45, 0) && Symbols.Beds(t)[1] == new TimeSpan(23, 15, 0) && Symbols.Wakes(new TimeSpan(23, 15, 0))[1] == new TimeSpan(7, 0, 0) && Symbols.Clock("6:30", out t) && !Symbols.Clock("soon", out t));
    }

    static void DayMap_(Action<string, bool> check)
    {
        Func<double, double, bool> land = (lat, lon) => DayMap.Land[(int)((DayMap.North - lat) / 2) * DayMap.Wide + (int)((lon + 180) / 2)]; check("day map: land and sea are where they belong", DayMap.Land.Length == DayMap.Wide * DayMap.High && land(23, 79) && land(40, -100) && land(-25, 134) && land(-10, -55) && land(20, 10) && !land(0, -30) && !land(-20, 80) && !land(30, -150));
        var s = DayMap.Sun(new DateTime(2026, 6, 21, 12, 0, 0)); var d = DayMap.Sun(new DateTime(2026, 12, 21, 0, 0, 0)); check("day map: the sun stands where it should", Math.Abs(s.Y - 23.44) < .05 && Math.Abs(s.X) < 1.2 && Math.Abs(d.Y + 23.44) < .05 && Math.Abs(Math.Abs(d.X) - 180) < 1.5 && Math.Abs(DayMap.Sun(new DateTime(2026, 3, 20, 14, 46, 0)).Y) < .05 && DayMap.Light(s, 23.4, 0) > .99 && DayMap.Light(s, -70, 0) < 0 && DayMap.Light(s, 0, 180) < -.9);
        var p = DayMap.Read("New York 40.7 -74|Here -1.5 2"); check("day map: places are read", p.Count == 2 && p["new york"].X == -74 && p["Here"].Y == -1.5 && DayMap.Read("").Count == 0 && DayMap.Read("x|y 1").Count == 0);
    }

    static void Kanban_(Action<string, bool> check)
    {
        var l = "a0 b0 c0 d1 e2".Split(' ').Select(s => new Kanban.Card { Text = s.Substring(0, 1), Column = s[1] - '0' }).ToList(); Func<string> now = () => string.Join(" ", Enumerable.Range(0, 3).Select(i => string.Concat(l.Where(c => c.Column == i).Select(c => c.Text)))); var a = l[0];
        Kanban.Move(l, a, 0, 2); string one = now(); Kanban.Move(l, a, 0, 1); string two = now(); Kanban.Move(l, a, 1, 0); string three = now(); Kanban.Move(l, a, 2, 5); string four = now(); Kanban.Move(l, a, 0, 0); check("board: cards go where they are dropped", one == "bca d e" && two == "bac d e" && three == "bc ad e" && four == "bc d ea" && now() == "abc d e" && l.Count == 5);
        var r = Kanban.Read(Kanban.Write(new Kanban.Card { Column = 2, Tone = 3, Text = "x\ty\nz" })); check("board: kept and read back", r.Column == 2 && r.Tone == 3 && r.Text == "x y z" && Kanban.Read("3\t0\tx") == null && Kanban.Read("0\t0\t ") == null && Kanban.Read("") == null && Kanban.Say("board game").Count() == 1 && Kanban.Say("keyboard").Count() == 0);
    }

    static void Sudoku_(Action<string, bool> check)
    {
        bool one = true; var few = new int[3]; var clock = System.Diagnostics.Stopwatch.StartNew(); for (int s = 0; s < 6; s++) { var a = new int[81]; var g = Sudoku.Make(s % 3, new Random(s), a); var b = new int[81]; one = one && Sudoku.Solve((int[])g.Clone(), 2, Enumerable.Range(1, 9).ToArray(), b) == 1 && b.SequenceEqual(a) && Enumerable.Range(0, 81).All(i => a[i] >= 1 && a[i] <= 9 && !Sudoku.Clash(a, i) && (g[i] == 0 || g[i] == a[i])); few[s % 3] = g.Count(x => x > 0); } check("sudoku: exactly one solution, fewer numbers when harder, made quickly", one && few[0] > few[1] && few[1] > few[2] && few[2] < 32 && clock.ElapsedMilliseconds < 5000);
        var m = new Sudoku.Game { Level = 1, Seconds = 75 }; m.Given = Sudoku.Make(1, new Random(3), m.Answer); m.Now = (int[])m.Given.Clone(); int free = Array.IndexOf(m.Given, 0); m.Now[free] = m.Answer[free] % 9 + 1; m.Notes[free] = 0x22; var r = Sudoku.Read(Sudoku.Write(m)); check("sudoku: kept as you left it", r != null && r.Level == 1 && r.Seconds == 75 && r.Now.SequenceEqual(m.Now) && r.Answer.SequenceEqual(m.Answer) && r.Notes[free] == 0x22 && !r.Done && Sudoku.Read("") == null && Sudoku.Read("1 5 " + new string('0', 81) + " " + new string('0', 81) + " " + string.Join(",", new int[81])) == null && Sudoku.Clock(75) == "1:15");
    }

    static void TypeSound_(Action<string, bool> check)
    {
        bool fine = true; for (int k = 1; k <= TypeSound.Names.Length; k++) for (int s = 0; s < 3; s++) foreach (bool d in new[] { true, false }) { var f = TypeSound.Make(k, s, d); float most = f.Max(v => Math.Abs(v)); fine = fine && !f.Any(float.IsNaN) && most > .5 && most <= .81 && Math.Abs(f[0]) < .1 && Math.Abs(f.Last()) < .01; } check("typing sounds: each is loud enough, never too loud, and ends in silence", fine);
        check("typing sounds: keys sit where they are", TypeSound.Place('Q') < TypeSound.Place('P') && TypeSound.Place('A') < TypeSound.Place('L') && TypeSound.Place('Z') < TypeSound.Place('M') && TypeSound.Place(0x0D) > .9 && TypeSound.Size(0x20) == 1 && TypeSound.Size(0x0D) == 2 && TypeSound.Size('A') == 0 && Enumerable.Range(0, 256).All(k => TypeSound.Place(k) >= 0 && TypeSound.Place(k) <= 1));
    }

    static void Limits_(Action<string, bool> check)
    {
        var d = Limits.Read("chrome:60|Google Chrome:90|x|:5|Steam:0|A:B:30"); check("limits: kept, and the full name goes first", d.Count == 3 && d["A:B"] == 30 && Limits.Rule(d, "Google Chrome") == "Google Chrome" && Limits.Rule(d, "Chrome Canary") == "chrome" && Limits.Rule(d, "Steam") == null && Limits.Read(Limits.Write(d)).Count == 3);
        check("limits: told once before and once when over", Limits.Crossed(3295, 3300, 3600) == 1 && Limits.Crossed(3300, 3305, 3600) == 0 && Limits.Crossed(3595, 3600, 3600) == 2 && Limits.Crossed(3600, 3605, 3600) == 0 && Limits.Crossed(0, 5, 0) == 0 && Limits.After(0) == 30 && Limits.After(90) == 120 && Limits.After(240) == 0);
        check("limits: the words", Limits.Minutes("2 hours") == 120 && Limits.Minutes("1.5 h") == 90 && Limits.Minutes("1h 30m") == 90 && Limits.Minutes("45 min") == 45 && Limits.Minutes("5") == 0 && Limits.Minutes("") == 0 && Limits.Say("limit chrome 2 hours").Count() == 1 && Limits.Say("limit chrome off").Count() == 1 && Limits.Say("limited edition 2").Count() == 0);
    }

    static void Moon_(Action<string, bool> check)
    {
        Func<DateTime, double, DateTime, bool> near = (from, p, real) => Math.Abs((Moon.Next(from, p) - real).TotalMinutes) < 25;   // against the published times, in UTC
        check("moon: full, new and quarters when they really were", near(new DateTime(2000, 1, 1), 0, new DateTime(2000, 1, 6, 18, 14, 0)) && near(new DateTime(2000, 1, 7), 180, new DateTime(2000, 1, 21, 4, 40, 0)) && near(new DateTime(2025, 1, 1), 180, new DateTime(2025, 1, 13, 22, 27, 0)) && near(new DateTime(2024, 4, 1), 0, new DateTime(2024, 4, 8, 18, 21, 0)));
        var m = Moon.Now(new DateTime(1992, 4, 12)); check("moon: Meeus' own example", Math.Abs(m.Lon - 133.16) < .06 && Math.Abs(m.Lat + 3.229) < .1 && Math.Abs(m.Far - 368410) < 400);
        var r = Moon.Rises(new DateTime(2025, 1, 13, 6, 0, 0), 51.48, 0); check("moon: a full moon rises about sunset and sets about sunrise", r[0] != null && r[1] != null && Math.Abs(r[0].Value.TimeOfDay.TotalHours - 15.9) < 1 && Math.Abs(r[1].Value.TimeOfDay.TotalHours - 8.3) < 1.2 && Moon.Coming(new DateTime(2026, 12, 23), 3)[0].Item1 == "Quadrantids" && Moon.Coming(new DateTime(2026, 12, 14), 1)[0].Item1 == "Geminids");
    }

    static void Bills_(Action<string, bool> check)
    {
        var t = new DateTime(2026, 12, 23); Func<string, string> p = s => { var x = Bills.Parse(s, t, true); return x == null ? "" : x.Name + " " + x.Much.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + x.Every + " " + x.From.ToString("yyyyMMdd"); };
        check("bills: read from words", p("netflix 199 on 5") == "Netflix 199 m 20270105" && p("rent 8,000 on 31st") == "Rent 8000 m 20261231" && p("insurance 5000 yearly on 3 march") == "Insurance 5000 y 20270303" && p("wifi 599") == "Wifi 599 m 20261223" && p("gym 300 every week on 23") == "Gym 300 w 20261223" && p("199 on 5") == "" && p("netflix on 5") == "" && p("netflix 199 on 45") == "");
        var b = new Bills.Bill { Name = "Rent\t1", Much = 80.5m, From = new DateTime(2027, 1, 31) }; var days = new List<string>(); for (int i = 0; i < 3; i++) { b.Paid = Bills.Due(b); days.Add(Bills.Due(b).ToString("MMdd")); } var r = Bills.Read(Bills.Write(b)); check("bills: the 31st in short months, and kept", string.Join(" ", days) == "0228 0331 0430" && r.Name == "Rent 1" && r.Much == 80.5m && r.From == b.From && r.Paid == b.Paid && r.Every == 'm' && Bills.Read("x") == null);
        var l = new List<Bills.Bill> { new Bills.Bill { From = t.AddDays(1) }, new Bills.Bill { From = t.AddDays(2) }, new Bills.Bill { From = t.AddDays(-3) }, new Bills.Bill { From = t.AddDays(-9) } }; check("bills: told once a day, the day before", Bills.Told(l, t.AddHours(10), "").Count == 2 && Bills.Told(l, t.AddHours(8), "").Count == 0 && Bills.Told(l, t.AddHours(10), "2026-12-23").Count == 0 && Bills.When(t, t) == "due today" && Bills.When(t.AddDays(-1), t) == "was due yesterday");
    }

    static void Elements_(Action<string, bool> check)
    {
        var a = Elements.All; Func<int, string> at = z => a[z - 1].Sign + " " + a[z - 1].Row + "/" + a[z - 1].Column + " " + a[z - 1].Kind; check("elements: each in its place", a.Length == 118 && a.All(e => e.Row < 8 ? e.Kind < 8 : e.Kind == e.Row) && Enumerable.Range(0, 10).Select(k => a.Count(e => e.Kind == k)).SequenceEqual(new[] { 7, 7, 6, 6, 6, 6, 12, 38, 15, 15 }) && a.Select(e => e.Sign).Distinct().Count() == 118 && a.Select(e => e.Row * 100 + e.Column).Distinct().Count() == 118 && at(1) == "H 1/1 0" && at(2) == "He 1/18 1" && at(5) == "B 2/13 4" && at(26) == "Fe 4/8 7" && at(57) == "La 8/3 8" && at(71) == "Lu 8/17 8" && at(72) == "Hf 6/4 7" && at(79) == "Au 6/11 7" && at(92) == "U 9/6 9" && at(118) == "Og 7/18 1" && at(17) == "Cl 3/17 5" && at(82) == "Pb 6/14 6");
        check("elements: electrons add up", a.All(e => e.Shells.Sum() == e.No && e.Shells.Length == (e.No == 46 ? 4 : e.Row > 7 ? e.Row - 2 : e.Row)) && string.Join(" ", a[25].Shells) == "2 8 14 2" && string.Join(" ", a[10].Shells) == "2 8 1" && string.Join(" ", a[117].Shells) == "2 8 18 32 32 18 8");
        Func<string, double> m = s => Math.Round(Elements.Mole(s), 2); check("elements: the mass of a formula", m("H2O") == 18.02 && m("Ca(OH)2") == 74.09 && m("CuSO4.5H2O") == 249.68 && m("NaCl") == 58.44 && m("CO") == 28.01 && m("Co") == 58.93 && m("C6H12O6") == 180.16 && m("H\u2082O") == 18.02 && new[] { "Xx", "h2o", "Ca(OH", "Ca)2", "2", "()" }.All(s => Elements.Mole(s) == 0) && Elements.Find("gold").No == 79 && Elements.Find("Fe").No == 26 && Elements.Find("8").Sign == "O" && Elements.Find("119") == null && Elements.Say("mass effect").Count == 0);
    }

    static void FiveWord_(Action<string, bool> check)
    {
        Func<string, string, string> m = (g, w) => string.Join("", FiveWord.Marks(g, w)); check("five letters: marks, with double letters", m("crane", "crane") == "22222" && m("speed", "erase") == "10110" && m("allow", "llama") == "12100" && m("eerie", "elder") == "21100" && m("mummy", "money") == "20002" && m("books", "robot") == "12100");
        var d = new DateTime(2026, 12, 23); var l = Enumerable.Range(0, FiveWord.Count).Select(i => FiveWord.Of(d.AddDays(i))).ToList(); check("five letters: a word a day, none twice", l.All(w => w.Length == 5 && w.All(c => c >= 'a' && c <= 'z')) && l.Distinct().Count() == FiveWord.Count && FiveWord.Count > 400 && FiveWord.Of(d.AddDays(-9999)).Length == 5);
        string one = FiveWord.Won("", d), two = FiveWord.Won(one, d.AddDays(1)); check("five letters: days in a row", FiveWord.Streak(one, d) == 1 && FiveWord.Streak(two, d.AddDays(1)) == 2 && FiveWord.Streak(two, d.AddDays(2)) == 2 && FiveWord.Streak(two, d.AddDays(3)) == 0 && FiveWord.Streak(FiveWord.Won(two, d.AddDays(9)), d.AddDays(9)) == 1 && FiveWord.Tried("20261223 crane,plant", d).Count == 2 && FiveWord.Tried("20261223 crane,plant", d.AddDays(1)).Count == 0 && FiveWord.Tried("", d).Count == 0);
    }

    static void Plot_(Action<string, bool> check)
    {
        bool u, y; Func<string, double, double> v = (s, x) => { var f = Formula.Read(s, out u, out y); return f == null ? double.NaN : Math.Round(f(x), 6); };
        check("graphs: formulas are read the way they are written", v("2x^2 - 3", 2) == 5 && v("-x^2", 3) == -9 && v("2^3^2", 0) == 512 && v("sin(x)/x", Math.PI / 2) == Math.Round(2 / Math.PI, 6) && v("3 sin 2x", Math.PI / 4) == 3 && v("(x+1)(x-1)", 3) == 8 && v("sin^2 x + cos^2 x", 1.3) == 1 && v("e^-x", 1) == Math.Round(1 / Math.E, 6) && v("|x - 5|", 2) == 3 && v("\u221A(x)", 9) == 3 && v("sqrt x + 1", 9) == 4 && v("exp(x)", 0) == 1 && v("x^(1/3)", -8) == -2 && v("1/2x", 4) == 2 && v("x\u00B2", 4) == 16);
        check("graphs: sums with functions", v("sin 30\u00B0", 0) == .5 && v("5!", 0) == 120 && v("sqrt(2)", 0) == 1.414214 && v("log(1000) + ln(e)", 0) == 4 && v("2pi", 0) == 6.283185 && Formula.Say("sqrt(16)")[0].Text == "4" && Formula.Say("plot x^2, x").Count == 1);
        check("graphs: words are not formulas", new[] { "chrome", "exam 5", "e", "pi", "excel 2016", "x", "tan", "5 apples", "plot twist", "2 +", "(((((", "1 2", "sin", new string('(', 190), "850 + 20%", "12*3" }.All(q => Formula.Say(q).Count(o => o.Kind != "Graph") == 0 || q == "e" || q == "pi") && Formula.Say("plot twist").Count == 0 && Formula.Say("12*3").Count == 0);
        var z = Formula.Zeros(Formula.Read("x^2 - 4", out u, out y), -10, 10.3); check("graphs: where it meets zero", z.Count == 2 && Math.Abs(z[0] + 2) < 1e-6 && Math.Abs(z[1] - 2) < 1e-6 && Formula.Zeros(Formula.Read("1/x", out u, out y), -10, 10.3).Count == 0 && Formula.Zeros(Formula.Read("1/x", out u, out y), -10, 10).Count == 0 && PlotView.Nice(2.2) == 2 && PlotView.Nice(.09) == .1);
    }

    static void Party_(Action<string, bool> check)
    {
        check("party: midnight is met to the second", Party.Wait(new DateTime(2026, 12, 31, 23, 59, 50)).TotalSeconds < 11 && Party.Wait(new DateTime(2026, 12, 23)) == TimeSpan.FromHours(1) && Party.Midnight(new DateTime(2027, 1, 1, 0, 0, 1)) && !Party.Midnight(new DateTime(2027, 1, 1, 0, 3, 0)) && !Party.Midnight(new DateTime(2026, 12, 31, 23, 59, 59)));
        bool ends = true; foreach (bool snow in new[] { true, false }) { var k = new Party.Sky(1536, 864, snow, "Happy 2027"); int most = 0, i = 0; for (; i < 6000 && !k.Over; i++) { k.Step(.016, new System.Windows.Point(700, 400)); most = Math.Max(most, k.Count); } ends = ends && k.Over && most > 60 && most <= 900; } check("party: snow and fireworks end by themselves and stay few", ends);
    }

    static void Garden_(Action<string, bool> check)
    {
        var t = new DateTime(2026, 12, 23); var d = new Dictionary<string, Diary.Day>(); for (int i = 0; i < 400; i++) d[ScreenTime.Key(t.AddDays(-i))] = new Diary.Day { Rounds = i % 3 }; var w = Garden.Grow(d, t, 0); var m = Garden.Grow(d, t, 1); var y = Garden.Grow(d, t, 2); var again = Garden.Grow(d, t, 1);
        check("garden: a tree for each round, on the island, the same each time", w.Count == 6 && m.Count == Enumerable.Range(0, 30).Sum(i => i % 3) && y.Count == Garden.Most && y.Last().Day == m.Last().Day && y.All(x => Math.Pow(x.X - .5, 2) + Math.Pow(x.Y - .5, 2) <= .25) && m.Select(x => x.X + x.Kind).SequenceEqual(again.Select(x => x.X + x.Kind)) && Garden.Grow(new Dictionary<string, Diary.Day>(), t, 2).Count == 0);
    }

    static void Reckon_(Action<string, bool> check)
    {
        var t = new DateTime(2026, 12, 23); Func<string, string> c = q => { var l = Reckon.Of(q, t, true); return l.Count == 0 ? "" : l[0][3]; };
        check("everyday sums: bills, discounts, loans", c("split 1200 by 4") == "300" && c("split 1,000 among 4 with 10% tip") == "275" && c("20% off 1500") == "1200" && c("1500 with 20% off") == "1200" && c("from 80 to 100") == "25" && c("emi 100000 at 12% for 12 months") == "8884.88" && c("loan 1200 at 0% for 1 year") == "100" && c("split 5 by 0") == "");
        check("everyday sums: marks, ages and days", c("cgpa 8 9 7.5") == "8.17" && c("need 75 have 70 exam 40%") == "82.5" && c("need 90 have 50 exam 20%") == "250" && c("born 24 december 2004") == "21" && c("age 23/12/2004") == "22" && c("days from 1 january 2027 to 31 january 2027") == "30" && c("bmi 70 kg 175 cm") == "22.86" && c("roman 1994") == "MCMXCIV");
        check("everyday sums: only when meant", new[] { "split", "born", "age of empires", "need milk", "average", "from a to b", "emi", "roman holiday", "days until 25 december" }.All(q => c(q) == ""));
    }

    static void Later_(Action<string, bool> check)
    {
        string page = "<html><title>  A &amp; B\n</title><meta property=\"og:title\" content=\"It's fine\"><p class='x'>" + string.Join(" ", Enumerable.Repeat("word", 660)) + "</p></html>"; check("reading list: title and time from the page", Later.Title(page) == "It's fine" && Later.Title("<title>A &amp;\n B</title>") == "A & B" && Later.Title("x") == "" && Later.Minutes(page) == 3 && Later.Minutes("<p>short</p>") == 0);
        var l = new Later.Link { Url = "https://x.org/a", Title = "T\tU", At = new DateTime(2026, 12, 23, 9, 5, 0), Read = true, Min = 4 }; var b = Later.Parse(Later.Write(l)); check("reading list: kept and read back", b.Url == l.Url && b.Title == "T U" && b.At == l.At && b.Read && b.Min == 4 && Later.Parse("x") == null && Later.Say("later example.com/a").Count == 1 && Later.Say("latest").Count == 0);
    }

    static void Trivia_(Action<string, bool> check)
    {
        var l = Trivia.Read("{\"response_code\":0,\"results\":[{\"difficulty\":\"hard\",\"question\":\"Who%20wrote%20%22Emma%22%3F\",\"correct_answer\":\"Jane%20Austen\",\"incorrect_answers\":[\"A\",\"B\",\"C\"]},{\"difficulty\":\"easy\",\"question\":\"Q\",\"correct_answer\":\"1\",\"incorrect_answers\":[\"2\"]}]}", new Random(1)); check("trivia: read, easy ones first, the right answer among them", l.Count == 2 && l[0].Level == 0 && l[1].Text == "Who wrote \"Emma\"?" && l[1].All.Count == 4 && l[1].All.Contains("Jane Austen") && Trivia.Read("{\"response_code\":5,\"results\":[]}", new Random()).Count == 0 && Trivia.Points(2, 0) == 400 && Trivia.Points(0, 60) == 100 && Trivia.Names.Length == Trivia.Ids.Length && Trivia.Looks.Length == Trivia.Ids.Length);
        check("word of the day: all complete, none twice", DayWords.All.All(w => w.Split('|').Length == 3 && w.Split('|').All(x => x.Length > 1)) && DayWords.All.Select(w => w.Split('|')[0]).Distinct().Count() == DayWords.All.Length);
    }

    static void Evening_(Action<string, bool> check)
    {
        var day = Evening.Gains(0, 0); var warm = Evening.Gains(1, 0); var dark = Evening.Gains(1, 1); check("evening light: daylight changes nothing, warm takes blue first", day.All(x => Math.Abs(x - 1) < .002) && warm[0] == 1 && warm[1] < .95 && warm[2] < warm[1] && warm[2] >= .5 && dark[0] < .6 && dark[0] > .5);
        check("evening light: comes round sunset, goes round sunrise", Evening.Part(12, 6.5, 18.2) == 0 && Evening.Part(22, 6.5, 18.2) == 1 && Evening.Part(2, 6.5, 18.2) == 1 && Evening.Part(9, 6.5, 18.2) == 0 && Math.Abs(Evening.Part(18.2, 6.5, 18.2) - .5) < .01 && Evening.Part(20, double.NaN, double.NaN) == 1);
        var t = Evening.Table(Enumerable.Range(0, 768).Select(i => (ushort)(i % 256 * 257)).ToArray(), new[] { 1, .8, .51 }); check("evening light: the table stays within what Windows takes" + (Evening.Try() ? "" : " (this screen has none)"), t[255] == 65535 && t[511] == 52428 && t[767] == 33423 && t[256] == 0);
    }

    static void Guide_(Action<string, bool> check)
    {
        var all = KeyGuide.Lists.ToDictionary(x => x.Key, x => KeyGuide.Split(x.Value)); check("shortcut guide: every row has keys and a meaning", all.All(x => x.Value.Count > 7 && x.Value.All(r => r[0].Trim().Length > 0 && r[1].Trim().Length > 2 && !r[1].Contains("|"))) && all["Excel"][0][0] == "Ctrl+;" && all["Excel"][0][1] == "Today's date"); check("shortcut guide: knows the app you were in", KeyGuide.Of(@"C:\x\chrome.exe") == "Browser" && KeyGuide.Of(@"C:\x\EXCEL.EXE") == "Excel" && KeyGuide.Of("shell:AppsFolder\\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App") == "Terminal" && KeyGuide.Of(null) == null && KeyGuide.Of("x.exe") == null);
    }

    static void Paste_(Action<string, bool> check)
    {
        check("paste as: links lose what follows you, and nothing else", PasteAs.Clean("https://x.org/a?utm_source=n&id=7&fbclid=zz#top") == "https://x.org/a?id=7#top" && PasteAs.Clean("https://x.org/a?utm_source=n") == "https://x.org/a" && PasteAs.Clean("https://x.org/?q=a%20b&ref=1") == "https://x.org/?q=a%20b&ref=1" && PasteAs.Clean("not a link") == null && PasteAs.Clean("file:///c:/x") == null);
        Func<string, string, string> way = (s, n) => PasteAs.Of(s).Where(w => w.Name == n).Select(w => w.Text).FirstOrDefault(); check("paste as: only shapes that change something", way("a\r\n  b", "On one line") == "a b" && way("1. a\n* b", "As a list") == "- a\r\n- b" && way("abc", "small letters") == null && way("ABC", "CAPITALS") == null && way("{\"a\":1}", "Tidy JSON") != null && FocusYear.Shade(0) == 0 && FocusYear.Shade(25) == 1 && FocusYear.Shade(300) == 4);
    }

    static void Quick_(Action<string, bool> check)
    {
        var typed = new[] { "t", "te", "tea", "tea 5", "tea 5 min", "wea", "calc", "chrome", "spent 2", "event den", "translate good mor", "close sp", "time in to", ":fi", "emoji", "port 80", "exam on 1" }; foreach (var q in typed) Orders.Read(q); double worst = 0, all = 0; string slow = ""; foreach (var q in typed) { var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 3; i++) Orders.Read(q); double ms = w.Elapsed.TotalMilliseconds / 3; all += ms; if (ms > worst) { worst = ms; slow = q; } }
        check("search bar: answers while you type (" + (all / typed.Length).ToString("0.0") + " ms a letter, at most " + worst.ToString("0") + " for " + slow + ")", all / typed.Length < 25 && worst < 120);
    }

    static void Discover_(Action<string, bool> check)
    {
        var bad = Discover.All.Where(t => t.Do[0] == '>' ? !t.Do.StartsWith(">weather") && !t.Do.StartsWith(">left half") && Orders.Read(t.Do.Substring(1)).Count == 0 : Discover.Panel_(t.Do) == null).Select(t => t.Name).ToList(); var dark = Discover.All.Where(t => !Emoji.Look.Knows(t.Look)).Select(t => t.Name).ToList();
        check("discover: everything in it can be tried" + (bad.Count > 0 ? ", not: " + string.Join(", ", bad) : ""), bad.Count == 0 && Discover.All.Select(t => t.Name).Distinct().Count() == Discover.All.Length); check("discover: every picture is there" + (dark.Count > 0 ? ", not: " + string.Join(", ", dark) : ""), dark.Count == 0);
    }

    static void Mix_(Action<string, bool> check)
    {
        check("focus sounds: up to three together, the oldest goes", Sounds.With(null, "rain") == "rain" && Sounds.With("rain", "fire") == "rain+fire" && Sounds.With("rain+fire", "rain") == "fire" && Sounds.With("rain", "rain") == null && Sounds.With("rain+fire+fan", "night") == "fire+fan+night");
        int n = 0; double top = 0, sum = 0; short first = 0, end = 0; Sounds.Make("fire+night+waves", (at, l, r) => { n++; top = Math.Max(top, Math.Abs((double)l)); sum += (double)l * l; if (at == 0) first = l; if (at == Sounds.Frames - 1) end = l; }); double loud = Math.Sqrt(sum / n) / 32767; check("focus sounds: a mix is whole, neither too loud nor silent, and closes on itself (" + loud.ToString("0.000") + ")", n == Sounds.Frames && loud > .01 && loud < .3 && Math.Abs(first - end) < 9000 && Math.Abs(Sounds.Swell(0, 0) - Sounds.Swell(Sounds.Frames - 1, 0)) < .01);
    }

    static void Tidy_(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "germu-tidy-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(Path.Combine(dir, "Pictures")); Directory.CreateDirectory(Path.Combine(dir, "deep")); try
        {
            Action<string, string> w = (n, s) => { string p = Path.Combine(dir, n); File.WriteAllText(p, s); File.SetCreationTime(p, DateTime.Now.AddHours(-2)); File.SetLastWriteTime(p, DateTime.Now.AddHours(-2)); }; w("a.jpg", "1"); w("b.pdf", "2"); w("c.crdownload", "3"); w("noend", "4"); w("Pictures\\a.jpg", "old"); File.WriteAllText(Path.Combine(dir, "new.png"), "5"); var l = Tidy.Loose(dir, DateTime.Now); var done = Tidy.Move(l);
            bool there = File.ReadAllText(Path.Combine(dir, "Pictures", "a.jpg")) == "old" && File.ReadAllText(Path.Combine(dir, "Pictures", "a (2).jpg")) == "1" && File.Exists(Path.Combine(dir, "Documents", "b.pdf")) && File.Exists(Path.Combine(dir, "new.png")) && File.Exists(Path.Combine(dir, "c.crdownload")) && File.Exists(Path.Combine(dir, "noend")); int back = Tidy.Back(done);
            check("tidy: known kinds move, nothing is written over, new ones stay", l.Count == 2 && there); check("tidy: Undo brings all back and takes empty folders away", back == 2 && File.ReadAllText(Path.Combine(dir, "a.jpg")) == "1" && File.Exists(Path.Combine(dir, "b.pdf")) && !Directory.Exists(Path.Combine(dir, "Documents")) && Directory.Exists(Path.Combine(dir, "Pictures")));
            var big = new byte[90000]; new Random(3).NextBytes(big); var other = (byte[])big.Clone(); other[89999] ^= 1; foreach (var n in new[] { "x.bin", "x (1).bin", "deep\\y.bin" }) File.WriteAllBytes(Path.Combine(dir, n), big); File.WriteAllBytes(Path.Combine(dir, "z.bin"), other); var t = Twins.Find(dir, System.Threading.CancellationToken.None, p => { });
            check("duplicates: the same to the last byte, and the copy never comes first", t.Count == 1 && t[0].Files.Count == 3 && !t[0].Files[0].EndsWith("x (1).bin") && !t[0].Files.Any(f => f.EndsWith("z.bin")));
        }
        finally { Directory.Delete(dir, true); }
    }

    static void Dev_(Action<string, bool> check)
    {
        string j = DevTools.Tidy("{\"a\":[1,{\"b\":\"x, {y}\\\" z\"}],\"e\":{}, \"f\":[]}"); check("JSON: tidied, texts untouched, broken ones refused", j == "{\r\n  \"a\": [\r\n    1,\r\n    {\r\n      \"b\": \"x, {y}\\\" z\"\r\n    }\r\n  ],\r\n  \"e\": {},\r\n  \"f\": []\r\n}" && DevTools.Tidy("{\"a\":[1}") == null && DevTools.Tidy("hello") == null && DevTools.Tidy("{} x") == null && DevTools.Tidy("[1,2") == null);
        var t = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); t.Start(); int port = ((System.Net.IPEndPoint)t.LocalEndpoint).Port; var who = DevTools.Listen(port); t.Stop(); check("ports: finds who listens", who.SequenceEqual(new[] { System.Diagnostics.Process.GetCurrentProcess().Id }) && DevTools.Listen(port).Count == 0 && DevTools.Lorem(3) == "Lorem ipsum dolor.");
        var s = new Sites.Site(); var now = new DateTime(2026, 12, 23, 9, 0, 0); check("sites: down after two misses, back once", Sites.Heard(s, 90, "", now) == null && Sites.Heard(s, -1, "error 502", now) == null && Sites.Heard(s, -1, "error 502", now.AddMinutes(1)) == "Error 502" && Sites.Heard(s, -1, "error 502", now.AddMinutes(2)) == null && Sites.Heard(s, 80, "", now.AddMinutes(12)) == "It was away for 12 min" && Sites.Heard(s, 80, "", now) == null && Sites.Read("https://a.org/ http://my-server:8080/ x").Count == 2 && SitesPanel.Address("my-server:80") == null && SitesPanel.Address("http://my-server:8080") != null);
    }

    static void Mood_(Action<string, bool> check)
    {
        var a = Moods.Read(new[] { "2026-12-23\t4\tA good one", "2026-12-24\t9\tx", "bad" }); check("mood: kept and read back", a.Count == 1 && a.First().Value.Note == "A good one" && Moods.Write(a).Single() == "2026-12-23\t4\tA good one" && Moods.Sum(new[] { 4, 4, 5 }) == "3 days, mostly good" && Moods.Say("today was great").Count() == 1 && Moods.Say("moody").Count() == 0);
        TimeSpan f, t; Func<double, TimeSpan> h = TimeSpan.FromHours; check("quiet hours: also over midnight", Quiet.Read("22:00-7:00", out f, out t) && Quiet.In(h(23), f, t) && Quiet.In(h(3), f, t) && !Quiet.In(h(7), f, t) && !Quiet.In(h(12), f, t) && Quiet.Read("1 pm to 2:30 pm", out f, out t) && Quiet.In(h(14), f, t) && !Quiet.In(h(15), f, t) && !Quiet.Read("late", out f, out t) && !Quiet.Read("7-7", out f, out t));
        check("emoji: smile finds the smiling ones", Emoji.Find("smile", 20).Count > 8 && Emoji.Find("dance", 9).Count > 0 && Emoji.Find("cat", 5)[0].Name.StartsWith("cat"));
    }

    static void Answers_(Action<string, bool> check)
    {
        string t, c, n; check("translate: only when asked, and to a known language", Answers.Wants("translate good morning to hindi", out t, out c, out n) && t == "good morning" && c == "hi" && Answers.Wants("Translate how to cook in French", out t, out c, out n) && t == "how to cook" && c == "fr" && !Answers.Wants("translate x to klingon", out t, out c, out n) && !Answers.Wants("good morning in french", out t, out c, out n));
        string s, k; string x = "<WLANProfile><name>Prof</name><SSIDConfig><SSID><hex>41</hex><name>My; Home</name></SSID></SSIDConfig><authentication>WPA2PSK</authentication><keyMaterial>a:b&amp;c</keyMaterial></WLANProfile>"; check("Wi-Fi: the code phones read", WifiNow.Code(x, out s, out k) == "WIFI:T:WPA;S:My\\; Home;P:a\\:b&c;;" && s == "My; Home" && k == "a:b&c" && WifiNow.Code("<SSID><name>Free</name></SSID>", out s, out k) == "WIFI:T:nopass;S:Free;;");
        var l = Timers.Read(Timers.Write(new[] { new Timers.One { Name = "Tea; green", End = new DateTime(2026, 12, 23, 10, 0, 0), Total = 300 } }) + ";bad|1|x"); check("timers: kept and read back", l.Count == 1 && l[0].Name == "Tea  green" && l[0].Total == 300 && l[0].End.Hour == 10 && Timers.Left(TimeSpan.FromSeconds(3725)) == "1:02:05" && Timers.Left(TimeSpan.FromSeconds(-4)) == "0:00");
    }

    static void Ring_(Action<string, bool> check)
    {
        check("ring: the piece you point at", Ring.At(0, -100, 8, 40) == 0 && Ring.At(100, 0, 8, 40) == 2 && Ring.At(0, 100, 8, 40) == 4 && Ring.At(-100, 0, 8, 40) == 6 && Ring.At(-5, -100, 8, 40) == 0 && Ring.At(10, 10, 8, 40) == -1 && Ring.At(50, 50, 0, 40) == -1);
        Func<int, bool, long, bool> t = FindCursor.Tap; t(65, true, 0); bool a = t(0xA2, true, 1000) | t(0xA2, false, 1080), b = t(0xA2, true, 1200) | t(0xA2, false, 1280); t(65, true, 2000); bool c = t(0xA2, true, 3000) | t(67, true, 3040) | t(0xA2, false, 3100) | t(0xA2, true, 3200) | t(0xA2, false, 3260); t(65, true, 4000); bool d = t(0xA2, true, 5000) | t(0xA2, true, 5030) | t(0xA2, false, 5900) | t(0xA2, true, 6000) | t(0xA2, false, 6050); t(65, true, 7000);
        check("find the cursor: two taps of Ctrl, not Ctrl+C or a long press", !a && b && !c && !d);
    }

    static void Student_(Action<string, bool> check)
    {
        bool right = true; for (int all = 1; all < 60; all++) for (int there = 0; there <= all; there++) foreach (int g in new[] { 50, 75, 90 }) { int r = Attendance.Room(there, all, g); Func<int, int, bool> ok = (a, b) => a * 100 >= g * b; if (r >= 0 ? !(ok(there, all) && ok(there, all + r) && !ok(there, all + r + 1)) : !(!ok(there, all) && ok(there - r, all - r) && !ok(there - r - 1, all - r - 1))) right = false; } check("attendance: how many may be missed, or must follow", right && Attendance.Says(22, 25, 75) == "You can miss 4 more" && Attendance.Says(3, 4, 75) == "Don't miss the next one");
        string n; int x, y; var k = Attendance.Read(Attendance.Write(new Attendance.Mark { Subject = "Physics II", At = new DateTime(2026, 12, 23, 9, 0, 0), There = 1, All = 1 })); var d = new DateTime(2026, 12, 23, 10, 0, 0); var ev = new[] { new Meetings.Event { Title = "P", Start = d.AddHours(-1), End = d }, new Meetings.Event { Title = "M", Start = d } };
        check("attendance: read, kept, and asked once a class is over", AttendancePanel.Parse("Physics II 20 / 25", out n, out x, out y) && n == "Physics II" && x == 20 && y == 25 && !AttendancePanel.Parse("Physics 26/25", out n, out x, out y) && k.Subject == "Physics II" && Attendance.Read("2026-12-23 09:00\t2/1\tx") == null && Attendance.Over(ev, d.AddMinutes(-1), d).Count == 1 && Attendance.Over(ev, d, d.AddMinutes(1)).Count == 0);
        var t = d.Date; var a1 = Money.Parse("250 on lunch", t); var a2 = Money.Parse("shoes \u20B91,200.50 yesterday", t); var a3 = Money.Parse("80", t); check("spending: read from words", a1.Much == 250 && a1.What == "Lunch" && a1.Kind == 0 && a2.Much == 1200.5m && a2.On == t.AddDays(-1) && a2.Kind == 5 && a3.Much == 80 && a3.Kind == 7 && Money.Parse("nothing", t) == null && Money.Parse("0 tea", t) == null && Money.Parse("1,00,000 rent", t).Much == 100000 && Money.Read(Money.Write(a2)).Much == 1200.5m);
    }

    static void Games_(Action<string, bool> check)
    {
        int[] f, m; int won; var a = MeltPanel.Row(new[] { 1, 1, 1, 1 }, out f, out m, out won); int w1 = won; var b = MeltPanel.Row(new[] { 0, 2, 0, 2 }, out f, out m, out won); var c = MeltPanel.Row(new[] { 1, 2, 1, 2 }, out f, out m, out won); var d = MeltPanel.Row(new[] { 2, 1, 1, 0 }, out f, out m, out won);
        check("2048: a row melts once", a.SequenceEqual(new[] { 2, 2, 0, 0 }) && w1 == 8 && b.SequenceEqual(new[] { 3, 0, 0, 0 }) && c.SequenceEqual(new[] { 1, 2, 1, 2 }) && d.SequenceEqual(new[] { 2, 2, 0, 0 }) && won == 4);
        // nobody jumps: it ends soon. Somebody jumps in time: it can be played for a good while, whatever the seed
        var still = new RunPanel.World(1) { Going = true }; double t = 0; for (; t < 20 && !still.Dead; t += .008) still.Step(.008); int far = 0; for (int s = 0; s < 20; s++) { var w = new RunPanel.World(s) { Going = true }; for (double k = 0; k < 40 && !w.Dead; k += .008) { var next = w.Things.Where(x => x.Kind < 3 && x.X + x.W > RunPanel.World.DogX).OrderBy(x => x.X).FirstOrDefault(); if (next != null && w.Y <= .5 && next.X - RunPanel.World.DogX - 46 < w.Speed * .13) w.Jump(); w.Holding = w.Y > 0 && w.T % 9 < 9; w.Step(.008); } if (!w.Dead) far++; }
        check("Germu runs: ends without a jump, and can be played with one (" + far + " of 20)", still.Dead && t < 8 && far >= 16);
    }

    static void Shots_(Action<string, bool> check)
    {
        check("screenshots: told from pictures copied elsewhere", Shots.FromTool("SnippingTool", new[] { "Bitmap", "PNG" }) && Shots.FromTool("", new[] { "System.Drawing.Bitmap" }) && !Shots.FromTool("chrome", new[] { "Bitmap" }) && !Shots.FromTool("", new[] { "Bitmap", "HTML Format" }));
        string ics = "BEGIN:VEVENT\r\nSUMMARY:Standup\r\nDTSTART:20261221T093000\r\nDESCRIPTION:Join https://us02web.zoom.us/j/123?pwd=a\\nBye\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nSUMMARY:Lunch\r\nDTSTART:20261221T130000\r\nEND:VEVENT"; var l = Meetings.ParseIcs(ics); var e = Agenda.Parse("Team call https://meet.google.com/abc-defg-hij tomorrow 10:00", new DateTime(2026, 12, 23), new DateTime(2026, 12, 23), true);
        check("meetings: the address to join, and only of meeting services", l[0].Link == "https://us02web.zoom.us/j/123?pwd=a" && l[1].Link == null && Meetings.LinkIn("https://evil.example/zoom.us/j/1") == null && Meetings.LinkIn("http://zoom.us/j/1") == null && e.Name == "Team call" && e.Link == "https://meet.google.com/abc-defg-hij" && e.At == new DateTime(2026, 12, 24, 10, 0, 0));
        string dir = Path.Combine(Path.GetTempPath(), "germu-copy-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(dir); try
        {
            string zip = Path.Combine(dir, "a.zip"), bad = Path.Combine(dir, "b.zip"), to = Path.Combine(dir, "to"); Directory.CreateDirectory(to); using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create)) foreach (var n in new[] { "settings.txt", "notes/1.txt", "webview/x" }) using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(n); using (var z = System.IO.Compression.ZipFile.Open(bad, System.IO.Compression.ZipArchiveMode.Create)) foreach (var n in new[] { "settings.txt", "../evil.txt" }) using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(n);
            string own = Path.Combine(dir, "own.zip"); Backup.Save(own); using (var z = System.IO.Compression.ZipFile.OpenRead(own)) check("copy of the data: made, without the web caches", z.Entries.All(x => Backup.Goes(x.FullName))); File.WriteAllText(Path.Combine(to, "settings.txt"), "old"); Backup.Bring(zip, to); Backup.Bring(bad, to); check("copy of the data: comes back, and nothing lands outside", Backup.Wrong(zip) == null && Backup.Wrong(bad) != null && Backup.Wrong(Path.Combine(dir, "none")) != null && File.ReadAllText(Path.Combine(to, "settings.txt")) == "settings.txt" && File.Exists(Path.Combine(to, "notes", "1.txt")) && !Directory.Exists(Path.Combine(to, "webview")) && !File.Exists(Path.Combine(dir, "evil.txt")));
        }
        finally { Directory.Delete(dir, true); }
    }

    static void Typing_(Action<string, bool> check)
    {
        var want = new[] { "the", "quick", "fox" }; check("typing: only right words count", TypingPanel.Speed(want, new[] { "the", "quick", "fo" }, 60) == 12 / 5.0 && TypingPanel.Speed(want, new[] { "teh", "quick", "fx" }, 60) == 6 / 5.0 && TypingPanel.Speed(want, new[] { "" }, 0) == 0);
        var t = new DateTime(2026, 1, 1); check("metronome: speed from taps", MetronomePanel.FromTaps(Enumerable.Range(0, 5).Select(i => t.AddSeconds(i * .5)).ToList()) == 120 && MetronomePanel.FromTaps(new[] { t, t }) == 0 && MetronomePanel.Name(100) == "Andante");
    }

    static void Care_(Action<string, bool> check)
    {
        var sizes = new List<double> { 60, 25, 10, 4, 1 }; var box = new System.Windows.Rect(0, 0, 600, 300); var l = Space.Lay(sizes, box); double k = 600 * 300 / 100.0; bool apart = true; for (int i = 0; i < l.Count; i++) for (int j = 0; j < i; j++) { var x = System.Windows.Rect.Intersect(l[i], l[j]); if (!x.IsEmpty && x.Width > .01 && x.Height > .01) apart = false; }
        check("disk map: tiles as big as they should be, side by side", l.Count == 5 && apart && l.Select((r, i) => Math.Abs(r.Width * r.Height - sizes[i] * k) < .5 && r.Right < 600.01 && r.Bottom < 300.01).All(x => x) && Space.Lay(new double[0], box).Count == 0);
        string dir = Path.Combine(Path.GetTempPath(), "germu-space-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(Path.Combine(dir, "a", "b")); try { File.WriteAllBytes(Path.Combine(dir, "a", "b", "x"), new byte[3000]); File.WriteAllBytes(Path.Combine(dir, "y"), new byte[1000]); var n = Space.Scan(dir, System.Threading.CancellationToken.None, (b, p) => { }); check("disk map: sums folders inside folders", n.Size == 4000 && n.Files == 2 && n.Kids[0].Name == "a" && n.Kids[0].Kids[0].Up == n.Kids[0] && n.Kids[0].Size == 3000); } finally { Directory.Delete(dir, true); }
        var now = new BatteryCare.Now { Design = 50, Full = 40, Left = 20, Watt = -10 }; var d = BatteryCare.Parse("2026-12-23T07:05 81 1"); check("battery: health, time left and a kept day", now.Health == .8 && BatteryCare.Time(now) == "2 h 0 min left" && BatteryCare.Time(new BatteryCare.Now { Full = 40, Left = 20, Watt = 40 }) == "30 min until full" && d.Level == 81 && d.Plugged && BatteryCare.Line(d) == "2026-12-23T07:05 81 1" && BatteryCare.Parse("x 1 1") == null);
    }

    static void News_(Action<string, bool> check)
    {
        var a = News.Parse("<?xml version='1.0'?><rss xmlns:media='http://m'><channel><title>T &amp; Co</title><item><title><![CDATA[One <b>big</b> thing &amp; more]]></title><media:title>no</media:title><link>https://x.org/1</link><pubDate>Wed, 23 Dec 2026 08:00:00 GMT</pubDate></item><item><title>Bad</title><link>file:///c:/x.exe</link></item></channel></rss>");
        var b = News.Parse("<feed xmlns='http://www.w3.org/2005/Atom'><title>A</title><entry><title>Two</title><link rel='self' href='https://x.org/s'/><link rel='alternate' href='https://x.org/2'/><updated>2026-12-23T08:00:00Z</updated></entry></feed>");
        check("news: RSS and Atom, and only web links", a.Title == "T & Co" && a.Items.Count == 1 && a.Items[0].Title == "One big thing & more" && a.Items[0].At == new DateTime(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc).ToLocalTime() && b.Items.Single().Link == "https://x.org/2" && b.Items[0].At != null);
        var p = News.Past("{\"selected\":[{\"text\":\"Old\",\"year\":1500,\"pages\":[{\"title\":\"A_b\"}]},{\"text\":\"New\",\"year\":1999,\"pages\":[]}]}"); check("news: on this day, newest first", p.Items[0].Title == "New" && p.Items[1].Link.EndsWith("/A_b") && News.Host("https://feeds.bbci.co.uk/x") == "BBC" && News.Host("https://www.thehindu.com/a") == "Thehindu");
        var d = new DateTime(2026, 12, 23, 7, 0, 0); string k = ScreenTime.Key(d); check("morning: once, and only in the morning", MorningPanel.Due(d, "", true, 5, false) && !MorningPanel.Due(d, k, true, 5, false) && !MorningPanel.Due(d.AddHours(6), "", true, 5, false) && !MorningPanel.Due(d, "", true, 500, false) && !MorningPanel.Due(d, "", false, 5, false));
    }

    static void Lens_(Action<string, bool> check)
    {
        var px = new int[100]; for (int y = 2; y <= 6; y++) for (int x = 3; x <= 8; x++) px[y * 10 + x] = 0xFFFFFF; px[4 * 10 + 5] = 0xFAFAFA; var r = Lens.Reach(px, 10, 10, 4, 3); var e = Lens.Reach(px, 10, 10, 0, 0); check("ruler: runs to where the colour changes, over small shades", r.SequenceEqual(new[] { 3, 2, 8, 6 }) && Lens.Reach(px, 10, 10, 4, 4).SequenceEqual(r) && e.SequenceEqual(new[] { 0, 0, 9, 9 }));
        double o, l; check("breathe: in, hold and out", BreathPanel.Part(new[] { 4.0, 7, 8, 0 }, 2, out o, out l) == 0 && o == .5 && l == 2 && BreathPanel.Part(new[] { 4.0, 7, 8, 0 }, 5, out o, out l) == 1 && o == 1 && BreathPanel.Part(new[] { 4.0, 7, 8, 0 }, 19, out o, out l) == 0 && BreathPanel.Part(new[] { 5.0, 0, 5, 0 }, 5, out o, out l) == 2);
    }

    static void Files_(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "germu-files-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(dir);
        try
        {
            var l = new[] { "a.txt", "b.txt", "c.txt" }.Select(n => Path.Combine(dir, n)).ToList(); foreach (var p in l) File.WriteAllText(p, Path.GetFileName(p)); var names = l.Select(Path.GetFileName).ToList();
            check("new names: numbers, and find and replace", FileTools.Names(names, "Trip ##", "", "").SequenceEqual(new[] { "Trip 01.txt", "Trip 02.txt", "Trip 03.txt" }) && FileTools.Names(names, "x", "", "")[2] == "x 3.txt" && FileTools.Names(new List<string> { "IMG_1.jpg" }, "", "img_", "$1 ")[0] == "$1 1.jpg");
            check("new names: what can't be is refused", FileTools.Wrong(l, new List<string> { "a.txt", "a.txt", "c.txt" }) != null && FileTools.Wrong(l, new List<string> { "?.txt", "b.txt", "c.txt" }) != null && FileTools.Wrong(l, names) == "" && FileTools.Wrong(l.Take(2).ToList(), new List<string> { "c.txt", "b.txt" }) == "c.txt is there already" && FileTools.Wrong(l, new List<string> { "b.txt", "a.txt", "c.txt" }) == null);
            FileTools.Rename(l, new List<string> { "b.txt", "a.txt", "c.txt" }); check("new names: two files can swap", File.ReadAllText(l[0]) == "b.txt" && File.ReadAllText(l[1]) == "a.txt" && Directory.GetFiles(dir).Length == 3);
            bool threw = false; using (File.Open(l[2], FileMode.Open, FileAccess.Read, FileShare.None)) try { FileTools.Rename(l, new List<string> { "1.txt", "2.txt", "3.txt" }); } catch (IOException) { threw = true; } check("new names: all or none", threw && l.All(File.Exists) && Directory.GetFiles(dir).Length == 3);
            string shot = Path.Combine(dir, "shot.jpg"); var meta = new System.Windows.Media.Imaging.BitmapMetadata("jpg"); meta.CameraManufacturer = "SecretCam"; meta.SetQuery("/app1/ifd/gps/{ushort=1}", "N"); var dot = System.Windows.Media.Imaging.BitmapSource.Create(8, 8, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, new byte[8 * 24], 24); var enc = new System.Windows.Media.Imaging.JpegBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(dot, null, meta, null)); using (var f = File.Create(shot)) enc.Save(f);
            Func<string, string> raw = p => System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(p)); string clean = ShelfWork.Picture(shot, "jpg", 0, 95, " clean", true); check("photos: the hidden info is gone from the copy, not from the original", raw(shot).Contains("SecretCam") && !raw(clean).Contains("SecretCam") && !raw(clean).Contains("Exif") && !raw(FileTools.Pdf(new[] { shot })).Contains("SecretCam")); File.Delete(Path.Combine(dir, "shot.pdf"));
            string png = Path.Combine(dir, "p.png"); using (var b = new System.Drawing.Bitmap(300, 200)) b.Save(png, System.Drawing.Imaging.ImageFormat.Png); string pdf = FileTools.Pdf(new[] { png, png }), text = System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(pdf)); int x = int.Parse(System.Text.RegularExpressions.Regex.Match(text, @"startxref\n(\d+)").Groups[1].Value);
            check("pictures to PDF: two pages, and the table points at them", text.StartsWith("%PDF-1.4") && text.Contains("/Count 2") && text.Substring(x, 4) == "xref" && System.Text.RegularExpressions.Regex.Matches(text.Substring(x), @"(\d{10}) 00000 n").Cast<System.Text.RegularExpressions.Match>().Select((m, i) => text.Substring(int.Parse(m.Groups[1].Value)).StartsWith(i + 1 + " 0 obj")).All(ok => ok));
        }
        finally { Directory.Delete(dir, true); }
    }

    static void Speed_(Action<string, bool> check)
    {
        check("speed test: the dial", SpeedDial.Turn(0) == 0 && SpeedDial.Turn(1000) == 1 && SpeedDial.Turn(5000) == 1 && SpeedDial.Turn(50) == .5 && SpeedDial.Turn(75) > .5 && SpeedDial.Turn(75) < .625);
        var m = Enumerable.Range(0, 36).Select(i => Tuple.Create(i * .2, i < 10 ? 0L : (i - 10) * 250000L)).ToList(); check("speed test: counts without the slow start", Math.Abs(SpeedTest.Best(m) - 10) < .01 && SpeedTest.Middle(new List<double> { 9, 1, 5 }) == 5 && SpeedTest.Middle(new List<double>()) == 0);
        check("network: a VPN is told from Wi-Fi", NetWatch.IsVpn("ProtonVPN", "WireGuard Tunnel", System.Net.NetworkInformation.NetworkInterfaceType.Unknown) && NetWatch.IsVpn("Office", "WAN", System.Net.NetworkInformation.NetworkInterfaceType.Ppp) && !NetWatch.IsVpn("Wi-Fi", "Intel(R) Wi-Fi 6E AX211 160MHz", System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211));
    }

    static void Agenda_(Action<string, bool> check)
    {
        var today = new DateTime(2026, 12, 23); Func<string, Agenda.Event> p = s => Agenda.Parse(s, today, today, true); var a = p("dentist tomorrow 15:30"); var b = p("Team call every monday 10 am"); var c = p("Mum's birthday 3 may yearly"); var d = p("Lunch at 1 pm on friday"); var e = p("Buy 3 apples");
        check("calendar: events read from words", a.Title == "Dentist" && a.At == new DateTime(2026, 12, 24, 15, 30, 0) && !a.AllDay && b.Every == Agenda.Again.Weekly && b.At == new DateTime(2026, 12, 28, 10, 0, 0) && b.Title == "Team call" && c.Every == Agenda.Again.Yearly && c.AllDay && c.At == new DateTime(2027, 5, 3) && d.Title == "Lunch" && d.At == new DateTime(2026, 12, 25, 13, 0, 0) && e.Title == "Buy 3 apples" && e.At == today && p("15:30") == null);
        var end = new Agenda.Event { At = new DateTime(2026, 1, 31), Every = Agenda.Again.Monthly, AllDay = true, Title = "Rent" }; var leap = new Agenda.Event { At = new DateTime(2028, 2, 29), Every = Agenda.Again.Yearly, AllDay = true, Title = "x" };
        check("calendar: repeats, also at short months", end.On(new DateTime(2026, 2, 28)) && end.On(new DateTime(2026, 3, 31)) && !end.On(new DateTime(2026, 3, 30)) && !end.On(new DateTime(2025, 12, 31)) && leap.On(new DateTime(2029, 2, 28)) && b.On(new DateTime(2027, 1, 4)) && !b.On(new DateTime(2027, 1, 5)));
        var r = Agenda.Read(Agenda.Write(b)); check("calendar: kept and read back", r.At == b.At && r.Every == b.Every && r.Title == b.Title && Agenda.Read(Agenda.Write(c)).AllDay && Agenda.Read("x\t9\ty") == null);
    }

    static void Habits_(Action<string, bool> check)
    {
        var hd = new DateTime(2026, 12, 23); var hh = new Habits.Habit { Name = "Read", Emoji = 0x1F4D6 }; foreach (int hi in new[] { 1, 2, 3, 6, 7, 8, 9, 20 }) hh.Days.Add(hd.AddDays(-hi)); int hs = hh.Streak(hd), hl = hh.Lately(hd); hh.Days.Add(hd);
          check("habits: streaks, with today still open", hs == 3 && hh.Streak(hd) == 4 && hh.Best == 4 && hl == 4 && hh.Streak(hd.AddDays(2)) == 0);
          var hr_ = Habits.Read(Habits.Write(hh)); check("habits: kept and read back, with a fitting picture", hr_.Name == "Read" && hr_.Days.SetEquals(hh.Days) && hr_.Emoji == 0x1F4D6 && Habits.Read("broken") == null && Habits.Guess("Go to the gym") == 0x1F4AA && Habits.Guess("zzz") == 0x2B50);
    }
}
