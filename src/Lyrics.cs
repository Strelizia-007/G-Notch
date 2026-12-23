using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Synced lyrics from lrclib.net (free, no account). Only asked when lyrics are on in Settings, one question at a time.
// Each song and app has one small file in data\lyrics: its lines, how far you shifted them and what you chose.
static class Lyrics
{
    public class Song { public string Title = "", Artist = "", Album = "", Lrc = ""; public double Length; }
    internal class Kept { public double Shift, Length; public long Day; public bool Off, Mine; public string Lrc = ""; }   // no Lrc but a Day: lrclib had nothing then
    static readonly List<Tuple<TimeSpan, string>> none = new List<Tuple<TimeSpan, string>>();
    static List<Tuple<TimeSpan, string>> raw = none, lines = none;
    static string key = ""; static volatile int turn; static int rounds; static double asked; static Kept kept;

    public static List<Tuple<TimeSpan, string>> Lines { get { return lines; } }   // as they are sung, with your shift
    public static List<Tuple<TimeSpan, string>> Raw { get { return raw; } }       // as they came: the same list for as long as the song's lines are the same
    public static double Shift { get { return kept == null ? 0 : kept.Shift; } }
    public static bool Off { get { return kept != null && kept.Off; } }
    public static event Action<int> Nudged;   // -1 earlier, 1 later

    // ---- which song ----
    public static async void Track()
    {
        if (!Settings.Lyrics || !Media.HasSession) { if (key.Length == 0) return; key = ""; turn++; kept = null; Put(none); return; }
        string title = Media.Title, artist = Media.Artist, k = artist + "|" + title + "|" + Media.App; double dur = Media.Duration.TotalSeconds; bool same = k == key;
        // some players tell the length a moment after the title, and an ad has a length of its own: looked at again then
        if (same && (dur <= 0 || Fits(dur, asked) && asked > 0 || rounds >= 6 || kept != null && (kept.Off || kept.Mine))) return;
        int me = ++turn; rounds = same ? rounds + 1 : 0; asked = dur; if (!same) { key = k; kept = null; pretend = false; Put(none); }
        try
        {
            string file = FileOf(k); var had = same && kept != null ? kept : await Disk(() => Open(file)); if (me != turn) return;
            kept = had; if (kept.Off) return;
            if (kept.Lrc.Length > 0 && (kept.Mine || Fits(kept.Length, dur))) { if (raw.Count == 0) Put(Parse(kept.Lrc)); return; }
            Put(none); if (kept.Lrc.Length == 0 && Today - kept.Day < 7 && (dur <= 0 || kept.Length > 0 && Fits(kept.Length, dur))) return;   // lrclib had nothing this week
            await Ask(me, title, artist, k);
        }
        catch (Exception e) { App.Log("lyrics: " + e.Message); }
    }

    static async Task Ask(int me, string title, string artist, string k)
    {
        await Task.Delay(700); if (me != turn) return;   // skipping through songs asks nothing
        double dur = asked = Media.Duration.TotalSeconds; if (dur > 0 && (dur < 40 || dur > 1200)) return;   // an ad, a mix
        for (int go = 0; go < 2; go++)
        {
            if (go > 0) await Task.Delay(4000); if (me != turn) return;
            bool answered = false; Song got = null;
            try { got = await Alone(() => Find(title, artist, dur, () => me == turn)); answered = true; }
            catch (Exception e) { if (go > 0 || !Slow(e)) App.Log("lyrics: " + (Slow(e) ? "lrclib.net didn't answer in time" : e is IOException ? e.Message : e.GetType().Name)); if (!Slow(e)) return; if (go > 0) quiet = DateTime.UtcNow.AddMinutes(1); }
            if (me != turn) return; if (!answered) continue;
            if (got == null) { if (kept.Lrc.Length > 0) return; kept.Length = dur; } else { kept.Lrc = got.Lrc; kept.Length = got.Length; kept.Mine = false; Put(Parse(got.Lrc)); }
            kept.Day = Today; Save(); return;
        }
    }

    // ---- your say ----
    public static void Nudge(int way)
    {
        if (raw.Count == 0 || kept == null) return;
        kept.Shift = Math.Max(-10, Math.Min(10, kept.Shift + .25 * way)); Shifted(); Save(); Scene.Nudge(way, Says(kept.Shift)); if (Nudged != null) Nudged(way);
    }
    public static string Says(double s) { return (s > 0 ? "+" : s < 0 ? "\u2212" : "") + Math.Abs(s).ToString("0.00", CultureInfo.InvariantCulture) + " s"; }
    public static void Hide(bool off)
    {
        if (kept == null) return; kept.Off = off; Save();
        if (off) { turn++; Put(none); } else if (kept.Lrc.Length > 0) Put(Parse(kept.Lrc)); else { key = ""; Track(); }
    }
    // everything lrclib has for this song, the ones with times and the nearest length first
    public static async Task<List<Song>> All()
    {
        string title = Media.Title, artist = Media.Artist; double dur = Media.Duration.TotalSeconds; var t = Tries(title, artist)[0];
        var l = await Alone(() => { var a = Ask(Search(t)); return a.Count > 0 || t.Item2.Length == 0 ? a : Ask("search?q=" + Uri.EscapeDataString(t.Item1)); });
        return l.OrderByDescending(s => s.Lrc.Length > 0).ThenBy(s => dur > 0 ? Math.Round(Math.Abs(s.Length - dur)) : 0).GroupBy(s => s.Artist + "|" + s.Album + "|" + Math.Round(s.Length)).Select(g => g.First()).Take(8).ToList();
    }
    public static string Key { get { return key; } }
    public static void Take(Song s, string song) { if (kept == null || song != key || s.Lrc.Length == 0) return; turn++; kept.Lrc = s.Lrc; kept.Length = s.Length; kept.Mine = true; kept.Off = false; kept.Day = Today; Put(Parse(s.Lrc)); Save(); }

    static void Put(List<Tuple<TimeSpan, string>> l) { raw = l; Shifted(); }
    static void Shifted() { var by = TimeSpan.FromSeconds(Shift); lines = by == TimeSpan.Zero ? raw : raw.Select(l => Tuple.Create(l.Item1 + by, l.Item2)).ToList(); }
    internal static void Pretend(string lrc, double shift) { turn++; key = Media.Artist + "|" + Media.Title + "|" + Media.App; asked = Media.Duration.TotalSeconds; rounds = 9; pretend = true; kept = new Kept { Lrc = lrc, Shift = shift, Mine = true }; Put(Parse(lrc)); }
    static bool pretend;   // made-up lines for a look: nothing is written

    // ---- the files ----
    static readonly string Dir = Path.Combine(Settings.DataDir, "lyrics"); const int Most = 300;
    static long Today { get { return DateTime.UtcNow.Ticks / TimeSpan.TicksPerDay; } }
    static string FileOf(string k) { using (var h = SHA1.Create()) return Path.Combine(Dir, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(k)), 0, 12).Replace("-", "").ToLowerInvariant() + ".txt"); }
    static Task last = Task.FromResult(0);
    static Task<T> Disk<T>(Func<T> work) { var t = last.ContinueWith(x => work(), TaskScheduler.Default); last = t; return t; }   // one after another, so an older shift never lands on a newer one
    static Kept Open(string file)
    {
        try { var k = Read(Settings.Text(file)); if (k == null) return new Kept(); File.SetLastWriteTimeUtc(file, DateTime.UtcNow); return k; }   // heard again: the last to be thrown away
        catch (Exception e) { App.Log("lyrics file: " + e.Message); return new Kept(); }
    }
    static void Save()
    {
        if (pretend) return; string file = FileOf(key), text = Write(kept);
        Disk(() =>
        {
            try { Directory.CreateDirectory(Dir); Settings.Write(file, text); foreach (var old in new DirectoryInfo(Dir).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).Skip(Most)) old.Delete(); }
            catch (Exception e) { App.Log("lyrics file: " + e.Message); }
            return 0;
        });
    }
    internal static string Write(Kept k) { return string.Format(CultureInfo.InvariantCulture, "1|{0:0.##}|{1:0.##}|{2}|{3}{4}\n", k.Shift, k.Length, k.Day, k.Off ? "o" : "", k.Mine ? "m" : "") + k.Lrc; }
    internal static Kept Read(string text)
    {
        int n = text.IndexOf('\n'); if (n < 0) return null; var p = text.Substring(0, n).Trim().Split('|'); double shift, length; long day;
        if (p.Length != 5 || p[0] != "1" || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out shift) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out length) || !long.TryParse(p[3], out day)) return null;
        return new Kept { Shift = Math.Max(-10, Math.Min(10, shift)), Length = length, Day = day, Off = p[4].Contains("o"), Mine = p[4].Contains("m"), Lrc = text.Substring(n + 1) };
    }

    // ---- lrclib.net ----
    static readonly SemaphoreSlim one = new SemaphoreSlim(1); static HttpClient http; static DateTime quiet;   // quiet: not asked before this
    static bool Slow(Exception e) { return e is TaskCanceledException || e is HttpRequestException; }
    static async Task<T> Alone<T>(Func<T> ask)
    {
        await one.WaitAsync();
        try { return await Task.Run(ask); } finally { one.Release(); }
    }
    static List<Song> Ask(string what)
    {
        if (DateTime.UtcNow < quiet) throw new IOException("lrclib.net is left alone for a moment");
        if (http == null) { http = new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 8 << 20 }; http.DefaultRequestHeaders.UserAgent.ParseAdd("G-Notch"); }
        using (var r = http.GetAsync("https://lrclib.net/api/" + what).GetAwaiter().GetResult())
        {
            if ((int)r.StatusCode == 429) { var w = r.Headers.RetryAfter == null ? null : r.Headers.RetryAfter.Delta; quiet = DateTime.UtcNow.AddSeconds(Math.Max(120, Math.Min(3600, w.HasValue ? w.Value.TotalSeconds : 0))); throw new IOException("lrclib.net asks for a pause"); }
            if ((int)r.StatusCode >= 500) throw new HttpRequestException("lrclib.net " + (int)r.StatusCode);
            return r.IsSuccessStatusCode ? Songs(r.Content.ReadAsStringAsync().GetAwaiter().GetResult()) : new List<Song>();
        }
    }
    internal static List<Song> Songs(string json)
    {
        var o = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.DeserializeObject(json); var all = o as object[] ?? new[] { o };
        Func<Dictionary<string, object>, string, string> s = (d, n) => { object v; return d.TryGetValue(n, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; };
        return all.OfType<Dictionary<string, object>>().Select(d => { double len; double.TryParse(s(d, "duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out len); string lrc = s(d, "syncedLyrics"); return new Song { Title = s(d, "trackName"), Artist = s(d, "artistName"), Album = s(d, "albumName"), Length = len, Lrc = Parse(lrc).Count > 0 ? lrc : "" }; }).ToList();
    }
    static string Search(Tuple<string, string> t) { return "search?track_name=" + Uri.EscapeDataString(t.Item1) + (t.Item2.Length > 0 ? "&artist_name=" + Uri.EscapeDataString(t.Item2) : ""); }
    // the likeliest name, then the other readings of the title, last the exact question: the site may look elsewhere for that one, which can take long. Four questions at most
    static Song Find(string title, string artist, double dur, Func<bool> wanted)
    {
        var t = Tries(title, artist); if (t[0].Item1.Length == 0) return null; var ask = new List<string>();
        ask.Add(Search(t[0])); ask.AddRange((t.Count > 1 ? t.Skip(1).Take(2) : t).Select(x => "search?q=" + Uri.EscapeDataString((x.Item2 + " " + x.Item1).Trim())));
        if (t[0].Item2.Length > 0) ask.Add("get?track_name=" + Uri.EscapeDataString(t[0].Item1) + "&artist_name=" + Uri.EscapeDataString(t[0].Item2) + (dur > 0 ? "&duration=" + (int)Math.Round(dur) : ""));
        foreach (var q in ask) { if (!wanted()) return null; var s = Best(Ask(q), t, dur); if (s != null) return s; }
        return null;
    }

    // ---- is it this song? ----
    internal const double Close = 4;   // seconds: another cut of the song has its lines elsewhere
    internal static bool Fits(double length, double dur) { return length <= 0 || dur <= 0 || Math.Abs(length - dur) <= Close; }
    internal static Song Best(IEnumerable<Song> all, List<Tuple<string, string>> tries, double dur)
    {
        return all.Where(s => s.Lrc.Length > 0 && Fits(s.Length, dur) && tries.Any(t => Title(s.Title, t.Item1) && (Artist(s.Artist, t.Item2) || dur > 0 && s.Length > 0 && Math.Abs(s.Length - dur) <= 1.5 && Norm(t.Item1).Length >= 8)))   // an uploader's name says nothing: then a long title and the very same length
            .OrderBy(s => tries.Any(t => Artist(s.Artist, t.Item2)) ? 0 : 1).ThenBy(s => dur > 0 ? Math.Round(Math.Abs(s.Length - dur)) : 0).ThenBy(s => tries.Any(t => Norm(s.Title) == Norm(t.Item1)) ? 0 : 1).FirstOrDefault();
    }
    static bool Title(string a, string b) { string x = Norm(Bare(Quiet(a))); return x.Length > 0 && x == Norm(Bare(Quiet(b))); }
    static bool Artist(string a, string b)
    {
        string x = Norm(a); if (x.Length == 0) return false;
        return Regex.Split(b, @"\s*(?:,|&|;|/|\bx\b|\band\b|\bfeat\.?|\bft\.?)\s*", RegexOptions.IgnoreCase).Concat(new[] { b }).Select(Norm).Any(y => y.Length > 0 && (x == y || y.Length > 2 && x.Length > 2 && (x.Contains(y) || y.Contains(x))));
    }
    // letters and digits only, without accents
    internal static string Norm(string s) { return new string((s ?? "").Replace("&", "and").Normalize(NormalizationForm.FormKD).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(); }

    const RegexOptions I = RegexOptions.IgnoreCase;
    const string Extra = @"official|video|audio|lyrics?|visuali[sz]er|remaster(ed)?|hd|hq|4k|m/?v|explicit|feat|ft|featuring|prod|with|version|edit|mono|stereo|live|sub(s|titles|titled)?|from|deluxe|bonus";
    static readonly Regex extras = new Regex(@"\s*(\([^()]*\b(" + Extra + @")\b[^()]*\)|\[[^\[\]]*\b(" + Extra + @")\b[^\[\]]*\])", I);
    static readonly Regex tail = new Regex(@"^((\d{4}\s+)?(digital(ly)?\s+)?remaster(ed)?(\s+version)?(\s+\d{4})?|(official\s+)?((hd|music|lyrics?)\s+)?(video|audio|visuali[sz]er)(\s+(hd|hq|4k))?|(official\s+)?lyrics?|(radio|single|album|original)\s+(edit|version|mix)|live(\s+(at|in|from|on)\s.*|\s+\d{4})?|from\s+[""\u201C'].*|mono|stereo|bonus track|topic|hd|hq|4k)$", I);
    static readonly Regex end = new Regex(@"\s+(official\s+((music|lyrics?|hd)\s+)?(video|audio|visuali[sz]er)|(lyrics?|music)\s+video|with\s+lyrics|lyrics|hd|hq|4k)$", I);
    static readonly Regex guest = new Regex(@"\s+(ft|feat|featuring)\b\.?\s.+?(?=\s+[-\u2013\u2014]\s|$)", I);

    // the extras of browsers and YouTube taken off: "(Official Video)", "- Remastered 2011", "feat. X", "| Label"
    internal static string Quiet(string title)
    {
        string t = extras.Replace(title ?? "", ""); int bar = t.IndexOf('|'); if (bar > 0) t = t.Substring(0, bar); t = guest.Replace(t, "");
        var p = Regex.Split(t.Trim(), @"\s+[-\u2013\u2014]\s+"); t = string.Join(" - ", p.Where((x, i) => i == 0 || !tail.IsMatch(x.Trim())));
        t = Regex.Replace(end.Replace(t, ""), @"\s+", " ").Trim(); return t.Length > 0 ? t : (title ?? "").Trim();
    }
    static string Bare(string t) { string b = Regex.Replace(t, @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim(); return b.Length > 0 ? b : t; }

    // What the title may mean, the likeliest first: (song, artist)
    internal static List<Tuple<string, string>> Tries(string title, string artist)
    {
        string t = Quiet(title), a = Regex.Replace(artist ?? "", @"\s*-\s*Topic$|\s*VEVO$|\s+Official(\s+Channel)?$", "", I).Trim(); a = guest.Replace(a, ""); var l = new List<Tuple<string, string>>(); Action<string, string> add = (x, y) => l.Add(Tuple.Create(x.Trim(' ', '"', '\u201C', '\u201D'), y.Trim()));
        int dash = t.IndexOf(" - "); var q = Regex.Match(t, @"^(.+?)\s+[""\u201C]([^""\u201C\u201D]+)[""\u201D]$"); string left = dash > 0 ? t.Substring(0, dash) : q.Success ? q.Groups[1].Value : null, right = dash > 0 ? t.Substring(dash + 3) : q.Success ? q.Groups[2].Value : null;
        if (left == null) add(t, a);
        else if (a.Length > 0 && Artist(right, a) && !Artist(left, a)) { add(left, a); add(t, a); }          // "Song - Artist"
        else { add(right, left); add(t, a); if (dash > 0 && !Artist(left, a)) add(left, right); }             // video titles name the artist first
        if (Bare(l[0].Item1) != l[0].Item1) l.Insert(1, Tuple.Create(Bare(l[0].Item1), l[0].Item2));
        string lead = Regex.Split(l[0].Item2, @"\s*(?:,|;|&|\sx\s)\s*", I)[0]; if (lead.Length > 0 && lead != l[0].Item2) l.Insert(1, Tuple.Create(Bare(l[0].Item1), lead));
        return l.Distinct().ToList();
    }

    public static List<Tuple<TimeSpan, string>> Parse(string lrc)
    {
        var list = new List<Tuple<TimeSpan, string>>();
        foreach (Match m in Regex.Matches(lrc, @"^\[(\d{1,3}):(\d+(?:\.\d+)?)\](.*)$", RegexOptions.Multiline))
            list.Add(Tuple.Create(TimeSpan.FromMinutes(int.Parse(m.Groups[1].Value)) + TimeSpan.FromSeconds(double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)), m.Groups[3].Value.Trim()));
        return list;
    }

    public static string Line(TimeSpan pos)
    {
        string cur = "";
        foreach (var l in lines) { if (l.Item1 > pos) break; cur = l.Item2; }
        return cur;
    }

    internal static void Test(Action<string, bool> check)
    {
        Func<string, string, string> first = (t, a) => { var x = Tries(t, a)[0]; return x.Item1 + " / " + x.Item2; }; Func<string, string, double, Song> song = (t, a, len) => new Song { Title = t, Artist = a, Length = len, Lrc = "[00:01.00]la" };
        check("lyrics: video extras come off", first("The Tides - Harbour Lights (Official Video) [4K Remaster]", "The Tides") == "Harbour Lights / The Tides" && first("Harbour Lights", "The Tides - Topic") == "Harbour Lights / The Tides" && first("The Tides ft. Mara - Harbour Lights | North Label", "NorthVEVO") == "Harbour Lights / The Tides" && first("The Tides \u2013 Harbour Lights Official Music Video", "x") == "Harbour Lights / The Tides");
        check("lyrics: streaming extras come off", first("Harbour Lights - Remastered 2011", "The Tides") == "Harbour Lights / The Tides" && first("Harbour Lights - 2011 Remaster", "The Tides") == "Harbour Lights / The Tides" && first("Harbour Lights - Live at the Pier", "The Tides") == "Harbour Lights / The Tides" && first("Harbour Lights (feat. Mara)", "The Tides") == "Harbour Lights / The Tides");
        check("lyrics: real words stay", first("The Tides - Live Forever", "x") == "Live Forever / The Tides" && first("The Tides - Video Games", "x") == "Video Games / The Tides" && first("(Never) Going Home", "The Tides") == "(Never) Going Home / The Tides" && first("Lyrics", "The Tides") == "Lyrics / The Tides" && first("(Official Video)", "") == "(Official Video) / ");
        check("lyrics: artist after the song, or in front of quotes", first("Harbour Lights - The Tides", "The Tides") == "Harbour Lights / The Tides" && first("The Tides \"Harbour Lights\"", "North") == "Harbour Lights / The Tides");
        var tr = Tries("Harbour Lights", "The Tides"); check("lyrics: only a song of the same length", Best(new[] { song("Harbour Lights", "The Tides", 243), song("Harbour Lights (Remastered)", "Tides", 201) }, tr, 200).Length == 201 && Best(new[] { song("Harbour Lights", "The Tides", 206) }, tr, 200) == null);
        check("lyrics: never another song or artist", Best(new[] { song("Harbour Nights", "The Tides", 200), song("Harbour Lights", "Someone", 203), new Song { Title = "Harbour Lights", Artist = "The Tides", Length = 200 } }, tr, 200) == null && Best(new[] { song("Harbour Lights", "Someone", 200) }, tr, 0) == null && Best(new[] { song("H\u00E1rbour lights!", "The T\u00EDdes & Mara", 200) }, tr, 200) != null);
        check("lyrics: an unknown uploader needs the very same length", Best(new[] { song("Harbour Lights", "The Tides", 200) }, Tries("Harbour Lights", "MusicUploads"), 201) != null && Best(new[] { song("Harbour Lights", "The Tides", 203) }, Tries("Harbour Lights", "MusicUploads"), 200) == null);
        var k = Read(Write(new Kept { Shift = -.75, Length = 200.5, Day = 9, Off = true, Lrc = "[00:01.00]la\n[00:02.00]lo" })); check("lyrics: kept and read back", k.Shift == -.75 && k.Length == 200.5 && k.Day == 9 && k.Off && !k.Mine && Parse(k.Lrc).Count == 2 && Read("") == null && Read("1|x|2|3|\n") == null);
        check("lyrics: the shift in words", Says(.5) == "+0.50 s" && Says(-.25) == "\u22120.25 s" && Says(0) == "0.00 s");
        var js = Songs("[{\"trackName\":\"A\",\"artistName\":\"B\",\"albumName\":null,\"duration\":200.4,\"syncedLyrics\":\"[00:01.00]la\"},{\"trackName\":\"C\",\"syncedLyrics\":null}]"); check("lyrics: the site's answer", js.Count == 2 && js[0].Length == 200.4 && js[0].Lrc.Length > 0 && js[0].Album == "" && js[1].Lrc == "" && Songs("{\"trackName\":\"A\"}").Count == 1);
    }
}
