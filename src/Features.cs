using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

// Timer / Pomodoro / Stopwatch. One runs at a time; the notch shows it while it runs.
static class FocusTimer
{
    public enum Kind { Timer, Pomodoro, Stopwatch }
    public static Kind Mode = Kind.Pomodoro;
    public static bool Running, OnBreak;
    public static TimeSpan Left, Elapsed, Total;   // Total: length of the current countdown, for the notch ring
    public static int Rounds;
    public static event Action Changed;
    static DateTime last;
    static readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

    static FocusTimer() { tick.Tick += (s, e) => Tick(); }

    public static bool Active { get { return Running || Left > TimeSpan.Zero || Elapsed > TimeSpan.Zero; } }

    public static void StartTimer(double minutes) { Mode = Kind.Timer; Left = Total = TimeSpan.FromMinutes(minutes); Go(); }
    public static void StartPomodoro() { Mode = Kind.Pomodoro; OnBreak = false; Left = Total = TimeSpan.FromMinutes(Settings.PomodoroWork); Go(); }
    // Pomodoro: jump to the break (or back to focus) now; a plain timer just ends
    public static void Skip() { if (Mode == Kind.Stopwatch) return; Left = TimeSpan.FromMilliseconds(1); Go(); }
    // 0..1 of the countdown still to go (the stopwatch fills once a minute)
    public static double Fraction { get { return Mode == Kind.Stopwatch ? Elapsed.Seconds / 60.0 : Total > TimeSpan.Zero ? Math.Max(0, Math.Min(1, Left.TotalSeconds / Total.TotalSeconds)) : 0; } }
    public static string Phase { get { return Mode == Kind.Stopwatch ? "Stopwatch" : Mode == Kind.Timer ? "Timer" : OnBreak ? "Break" : "Focus"; } }
    public static void StartStopwatch() { Mode = Kind.Stopwatch; Elapsed = TimeSpan.Zero; Go(); }
    public static void Pause() { Running = false; tick.Stop(); Fire(); }
    public static void Resume() { if (Active) Go(); }
    public static void Reset() { Running = false; tick.Stop(); Left = Elapsed = TimeSpan.Zero; OnBreak = false; Rounds = 0; Fire(); }

    static void Go() { Running = true; last = DateTime.Now; tick.Start(); Fire(); }

    static void Tick()
    {
        var now = DateTime.Now; var dt = now - last; last = now; bool skipped = Left <= TimeSpan.FromMilliseconds(1);   // Skip() leaves just that much
        if (Mode == Kind.Stopwatch) { Elapsed += dt; Fire(); return; }
        Left -= dt;
        if (Left > TimeSpan.Zero) { Fire(); return; }
        System.Media.SystemSounds.Asterisk.Play();
        if (Mode == Kind.Pomodoro)
        {
            if (!OnBreak) { Rounds++; if (!skipped) { Treats.Give("focus " + now.Ticks); Diary.Add((int)Math.Round(Total.TotalMinutes), 1, 0, 0); } Cards.Offer(); }
            OnBreak = !OnBreak;
            Left = Total = TimeSpan.FromMinutes(OnBreak ? Settings.PomodoroBreak : Settings.PomodoroWork);
            Osd.Show("\uE916", OnBreak ? "Break time · " + Settings.PomodoroBreak + " min" : "Focus · round " + (Rounds + 1), -1);
        }
        else { Left = TimeSpan.Zero; Running = false; tick.Stop(); Osd.Show("\uE916", "Timer done", -1); }
        Fire();
    }

    public static string Label()
    {
        var t = Mode == Kind.Stopwatch ? Elapsed : Left;
        return (t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") : ((int)t.TotalMinutes).ToString()) + ":" + t.Seconds.ToString("00");
    }

    static void Fire() { if (Changed != null) Changed(); }
}

// Tasks (with optional reminder time), notes and today's water count, saved in germu-notch\data.
static class Today
{
    public class TaskItem { public string Text; public bool Done; public DateTime? At; public bool Reminded, Treated; }
    public static readonly List<TaskItem> Tasks = new List<TaskItem>();
    static readonly string TasksFile = Path.Combine(Settings.DataDir, "tasks.txt");
    static readonly string NotesFile = Path.Combine(Settings.DataDir, "notes.txt");
    static readonly string WaterFile = Path.Combine(Settings.DataDir, "water.txt");
    static readonly DispatcherTimer check = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };

    public static void Start()
    {
        if (File.Exists(TasksFile))
            foreach (var l in File.ReadAllLines(TasksFile))
            {
                var p = l.Split(new[] { '\t' }, 3);
                if (p.Length < 3) continue;
                DateTime at; bool hasAt = DateTime.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out at);
                Tasks.Add(new TaskItem { Done = p[0] == "1", Treated = p[0] == "1", At = hasAt ? at : (DateTime?)null, Text = p[2], Reminded = hasAt && at < DateTime.Now });
            }
        check.Tick += (s, e) => Remind(); check.Start();
    }

    public static void Save()
    {
        foreach (var t in Tasks.Where(t => t.Done && !t.Treated)) { t.Treated = true; Treats.Give("task " + t.Text); }
        File.WriteAllLines(TasksFile, Tasks.Select(t => (t.Done ? "1" : "0") + "\t" + (t.At.HasValue ? t.At.Value.ToString("s", CultureInfo.InvariantCulture) : "") + "\t" + t.Text.Replace("\t", " ").Replace("\n", " ")));
    }

    // "Call mom 18:30" -> reminder at 18:30 today (or tomorrow if that time has passed).
    public static TaskItem Add(string input) { var t = Parse(input, DateTime.Now); Tasks.Add(t); Save(); return t; }

    public static TaskItem Parse(string input, DateTime now)
    {
        var m = Regex.Match(input, @"^(.*?)\s*(?:@|at\s+)?(\d{1,2})[:.](\d{2})\s*$");
        var t = new TaskItem { Text = input.Trim() };
        if (m.Success && int.Parse(m.Groups[2].Value) < 24 && int.Parse(m.Groups[3].Value) < 60 && m.Groups[1].Value.Trim().Length > 0)
        {
            var at = now.Date.AddHours(int.Parse(m.Groups[2].Value)).AddMinutes(int.Parse(m.Groups[3].Value));
            if (at < now) at = at.AddDays(1);
            t.Text = m.Groups[1].Value.Trim(); t.At = at;
        }
        return t;
    }

    static void Remind()
    {
        foreach (var t in Tasks.Where(t => !t.Done && !t.Reminded && t.At.HasValue && t.At.Value <= DateTime.Now).ToList())
        {
            t.Reminded = true;
            System.Media.SystemSounds.Asterisk.Play();
            Osd.Show("\uE7ED", t.Text, -1);
        }
    }

    public static string Notes
    {
        get { return File.Exists(NotesFile) ? File.ReadAllText(NotesFile) : ""; }
        set { File.WriteAllText(NotesFile, value); }
    }

    public static int Water
    {
        get
        {
            if (!File.Exists(WaterFile)) return 0;
            var p = File.ReadAllText(WaterFile).Split(' ');
            int n; return p.Length == 2 && p[0] == DateTime.Today.ToString("yyyy-MM-dd") && int.TryParse(p[1], out n) ? n : 0;
        }
        set { File.WriteAllText(WaterFile, DateTime.Today.ToString("yyyy-MM-dd") + " " + Math.Max(0, value)); if (value >= Settings.WaterGoal) Treats.Give("water"); }
    }
}

// Apps you used most recently (by which app window was in front), newest first; saved in data\recent.txt.
// The dock's right half shows these: open apps always, closed ones only while there is room.
static class RecentApps
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "recent.txt");
    public static readonly List<string> Order = File.Exists(File_) ? File.ReadAllLines(File_).Where(p => p.Length > 0).ToList() : new List<string>();

    // Returns true when the order changed.
    public static bool Touch(string exe)
    {
        if (exe == null) return false;
        if (Order.Count > 0 && string.Equals(Order[0], exe, StringComparison.OrdinalIgnoreCase)) return false;
        Order.RemoveAll(p => string.Equals(p, exe, StringComparison.OrdinalIgnoreCase));
        Order.Insert(0, exe);
        if (Order.Count > 40) Order.RemoveRange(40, Order.Count - 40);
        try { File.WriteAllLines(File_, Order); } catch (IOException) { }
        return true;
    }

    // Which apps the right half shows, left to right: recently used first; open apps are never dropped,
    // closed ones fill up to `max` icons; open apps never brought to the front yet go last.
    public static List<string> Pick(IList<string> order, ICollection<string> running, ICollection<string> pinned, int max, Func<string, bool> exists)
    {
        var cmp = StringComparer.OrdinalIgnoreCase;
        var list = new List<string>();
        foreach (var e in order)
        {
            if (pinned.Contains(e, cmp) || list.Contains(e, cmp)) continue;
            bool open = running.Contains(e, cmp);
            if (open || (list.Count < max && exists(e))) list.Add(e);
        }
        foreach (var r in running.OrderBy(x => x, cmp)) if (!pinned.Contains(r, cmp) && !list.Contains(r, cmp)) list.Add(r);
        return list;
    }
}

// Files parked on the notch. Only the paths are stored; the files stay where they are.
static class Shelf
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "shelf.txt");
    public static List<string> Items = File.Exists(File_) ? File.ReadAllLines(File_).Where(p => File.Exists(p) || Directory.Exists(p)).ToList() : new List<string>();
    public static event Action Changed;

    public static void Add(IEnumerable<string> paths)
    {
        foreach (var p in paths) if (!Items.Contains(p, StringComparer.OrdinalIgnoreCase)) Items.Add(p);
        Save(); Osd.Show("\uE7B8", "Shelf · " + Items.Count + (Items.Count == 1 ? " item" : " items"), -1);
    }
    public static void Remove(string p) { Items.Remove(p); Save(); }
    public static void Clear() { Items.Clear(); Save(); }
    static void Save() { File.WriteAllLines(File_, Items); if (Changed != null) Changed(); }
}

// Synced lyrics from lrclib.net (free, no account). Only asked when lyrics are on in Settings.
static class Lyrics
{
    static List<Tuple<TimeSpan, string>> lines = new List<Tuple<TimeSpan, string>>();
    static string key = "";

    public static void Track()
    {
        if (!Settings.Lyrics || !Media.HasSession) { lines = new List<Tuple<TimeSpan, string>>(); key = ""; return; }
        string k = Media.Artist + "|" + Media.Title;
        if (k == key) return;
        key = k; lines = new List<Tuple<TimeSpan, string>>();
        Fetch(Media.Title, Media.Artist, Media.Duration, k);
    }

    // the site is slow at times: once more after a while, if the song still plays
    static async void Fetch(string title, string artist, TimeSpan dur, string k, bool again = false)
    {
        bool late = false;
        try
        {
            var q = Clean(title, artist);
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("G-Notch/1.8");
                var json = new JavaScriptSerializer();
                string lrc = null;
                // exact match first; then a search, since browsers and YouTube give titles like "Song (Official Video)"
                var r = await http.GetAsync("https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(q.Item1) + "&artist_name=" + Uri.EscapeDataString(q.Item2)
                    + (dur > TimeSpan.Zero ? "&duration=" + (int)dur.TotalSeconds : ""));
                if (r.IsSuccessStatusCode)
                {
                    var d = json.Deserialize<Dictionary<string, object>>(await r.Content.ReadAsStringAsync());
                    lrc = d.ContainsKey("syncedLyrics") ? d["syncedLyrics"] as string : null;
                }
                if (lrc == null)
                {
                    r = await http.GetAsync("https://lrclib.net/api/search?q=" + Uri.EscapeDataString((q.Item2 + " " + q.Item1).Trim()));
                    if (r.IsSuccessStatusCode)
                        foreach (Dictionary<string, object> d in json.Deserialize<object[]>(await r.Content.ReadAsStringAsync()))
                        {
                            var s = d.ContainsKey("syncedLyrics") ? d["syncedLyrics"] as string : null;
                            double len = d.ContainsKey("duration") && d["duration"] != null ? Convert.ToDouble(d["duration"], CultureInfo.InvariantCulture) : 0;
                            if (s == null) continue;
                            if (dur > TimeSpan.Zero && len > 0 && Math.Abs(len - dur.TotalSeconds) > 8) continue;   // another version of the song
                            lrc = s; break;
                        }
                }
                if (lrc == null || k != key) return;
                lines = Parse(lrc);
            }
        }
        catch (Exception e) { late = !again && (e is TaskCanceledException || e is HttpRequestException); if (!late) App.Log("lyrics: " + (e is TaskCanceledException ? "lrclib.net didn't answer in time" : e.Message)); }
        if (late) { await Task.Delay(4000); if (k == key) Fetch(title, artist, dur, k, true); }
    }

    // "Artist - Song (Official Video) [4K]" by "Artist - Topic" -> ("Song", "Artist")
    public static Tuple<string, string> Clean(string title, string artist)
    {
        string t = Regex.Replace(title ?? "", @"\s*[\(\[][^\)\]]*[\)\]]", "");
        t = Regex.Replace(t, @"\s+(ft\.?|feat\.?)\s.*$", "", RegexOptions.IgnoreCase).Trim();
        string a = Regex.Replace(artist ?? "", @"\s*-\s*Topic$|VEVO$", "", RegexOptions.IgnoreCase).Trim();
        int dash = t.IndexOf(" - ");
        if (dash > 0) { a = t.Substring(0, dash).Trim(); t = t.Substring(dash + 3).Trim(); }   // video titles name the artist first
        return Tuple.Create(t, a);
    }

    public static List<Tuple<TimeSpan, string>> Parse(string lrc)
    {
        var list = new List<Tuple<TimeSpan, string>>();
        foreach (Match m in Regex.Matches(lrc, @"^\[(\d+):(\d+(?:\.\d+)?)\](.*)$", RegexOptions.Multiline))
            list.Add(Tuple.Create(TimeSpan.FromMinutes(int.Parse(m.Groups[1].Value)) + TimeSpan.FromSeconds(double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)), m.Groups[3].Value.Trim()));
        return list;
    }

    public static List<Tuple<TimeSpan, string>> Lines { get { return lines; } }

    public static string Line(TimeSpan pos)
    {
        string cur = "";
        foreach (var l in lines) { if (l.Item1 > pos) break; cur = l.Item2; }
        return cur;
    }
}
