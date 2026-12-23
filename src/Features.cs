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
    public static void StartPomodoro() { Mode = Kind.Pomodoro; OnBreak = false; Subjects.Round(); Left = Total = TimeSpan.FromMinutes(Settings.PomodoroWork); Go(); }
    // Pomodoro: jump to the break (or back to focus) now; a plain timer just ends
    public static void Skip() { if (Mode == Kind.Stopwatch) return; Left = TimeSpan.FromMilliseconds(1); Go(); }
    // 0..1 of the countdown still to go (the stopwatch fills once a minute)
    public static double Fraction { get { return Mode == Kind.Stopwatch ? Elapsed.Seconds / 60.0 : Total > TimeSpan.Zero ? Math.Max(0, Math.Min(1, Left.TotalSeconds / Total.TotalSeconds)) : 0; } }
    public static string Phase { get { return Mode == Kind.Stopwatch ? "Stopwatch" : Mode == Kind.Timer ? "Timer" : OnBreak ? "Break" : "Focus"; } }
    public static readonly List<TimeSpan> Laps = new List<TimeSpan>();   // when each was taken, oldest first
    public static void Lap() { if (Mode != Kind.Stopwatch || !Running || Laps.Count >= 200) return; Laps.Add(Elapsed); Fire(); }
    public static void StartStopwatch() { Mode = Kind.Stopwatch; Elapsed = TimeSpan.Zero; Laps.Clear(); Go(); }
    public static void Pause() { Running = false; tick.Stop(); Fire(); }
    public static void Resume() { if (Active) Go(); }
    public static void Reset() { Running = false; Laps.Clear(); tick.Stop(); Left = Elapsed = TimeSpan.Zero; OnBreak = false; Rounds = 0; Subjects.Clear(); Fire(); }

    public static bool InRound { get { return Running && Mode == Kind.Pomodoro && !OnBreak; } }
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
            if (!OnBreak) { Rounds++; if (!skipped) { Treats.Give("focus " + now.Ticks); Diary.Add((int)Math.Round(Total.TotalMinutes), 1, 0, 0, Subjects.Now); } Cards.Offer(); }
            OnBreak = !OnBreak; if (!OnBreak) Subjects.Round();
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

    internal static string Exact(TimeSpan t) { return (t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") : t.Minutes.ToString()) + ":" + t.Seconds.ToString("00") + "." + (t.Milliseconds / 10).ToString("00"); }
    static void Fire() { if (Changed != null) Changed(); }
}

// Tasks (with optional reminder time), notes and today's water count, saved in germu-notch\data.
static class Today
{
    public class TaskItem { public string Text; public bool Done; public DateTime? At; public string For; public bool Reminded, Treated; }
    public static readonly List<TaskItem> Tasks = new List<TaskItem>();
    static readonly string TasksFile = Path.Combine(Settings.DataDir, "tasks.txt");
    static readonly string WaterFile = Path.Combine(Settings.DataDir, "water.txt");
    static readonly DispatcherTimer check = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };

    public static void Start()
    {
        Settings.Load(TasksFile, (l, late) => { Tasks.InsertRange(0, l.Select(Read).Where(t => t != null)); if (late) Save(); });
        check.Tick += (s, e) => Remind(); check.Start();
    }

    public static void Save()
    {
        foreach (var t in Tasks.Where(t => t.Done && !t.Treated)) { t.Treated = true; Treats.Give("task " + t.Text); }
        Settings.Write(TasksFile, Tasks.Select(Line));
    }
    // done, time, text, and for a topic the big day it belongs to (see Planner)
    internal static string Line(TaskItem t) { return (t.Done ? "1" : "0") + "\t" + (t.At.HasValue ? t.At.Value.ToString("s", CultureInfo.InvariantCulture) : "") + "\t" + t.Text.Replace("\t", " ").Replace("\n", " ") + (t.For != null ? "\t" + t.For : ""); }
    internal static TaskItem Read(string line)
    {
        var p = line.Split('\t'); if (p.Length < 3) return null; DateTime at; bool hasAt = DateTime.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out at);
        return new TaskItem { Done = p[0] == "1", Treated = p[0] == "1", At = hasAt ? at : (DateTime?)null, Text = p[2], For = p.Length > 3 && p[3].Length > 0 ? p[3] : null, Reminded = hasAt && at < DateTime.Now };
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
        foreach (var t in Tasks.Where(t => t.For == null && !t.Done && !t.Reminded && t.At.HasValue && t.At.Value <= DateTime.Now).ToList())
        {
            t.Reminded = true;
            System.Media.SystemSounds.Asterisk.Play();
            Osd.Show("\uE7ED", t.Text, -1);
        }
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
    static readonly string[] saved = Settings.Lines(File_);
    public static List<string> Items = saved.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
    static List<string> away = saved.Where(Away).ToList();   // on a drive that isn't plugged in now: back at the next start with it
    internal static bool Away(string p) { return p.Length > 3 && !Directory.Exists(p.Substring(0, 3)); }
    public static event Action Changed;

    public static void Add(IEnumerable<string> paths)
    {
        foreach (var p in paths) if (!Items.Contains(p, StringComparer.OrdinalIgnoreCase)) Items.Add(p);
        Save(); Osd.Show("\uE7B8", "Shelf · " + Items.Count + (Items.Count == 1 ? " item" : " items"), -1);
    }
    public static void Put(string p) { Items.Remove(p); Items.Add(p); Save(); }   // without the words in the notch
    public static void Remove(string p) { Items.Remove(p); Save(); }
    public static void Clear() { Items.Clear(); away.Clear(); Save(); }
    static void Save() { Settings.Write(File_, Items.Concat(away.Except(Items))); if (Changed != null) Changed(); }
}
