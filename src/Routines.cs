using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Threading;

// Your own reminders and daily tasks (Settings > Focus and health): at a time of day, or again and again between two times,
// on the days you pick. Those with one time are also daily tasks you can tick off in Tasks; the ticks start fresh every day.
// Saved in data\routines.txt, one per line: on, days, from, every, until, done on, text (tabs between).
static class Routines
{
    public class Item
    {
        public bool On = true; public int Days = 127;            // days: bit 0 is Monday
        public int At, Every, Until;                             // minutes after midnight; Every 0: once a day
        public string Text = "", Done = "";
        public bool Today(DateTime now) { return On && (Days >> ((int)now.DayOfWeek + 6) % 7 & 1) != 0; }
        public bool Ticked { get { return Done == Key(DateTime.Now); } }
    }
    public static readonly List<Item> All = new List<Item>();
    static readonly string File_ = Path.Combine(Settings.DataDir, "routines.txt");
    static readonly DispatcherTimer check = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
    static readonly List<Tuple<DateTime, string>> later = new List<Tuple<DateTime, string>>();   // snoozed
    static DateTime looked = DateTime.Now;

    static string Key(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

    public static void Start()
    {
        Settings.Load(File_, (l, late) => { All.InsertRange(0, l.Select(Parse).Where(i => i != null)); if (late) Save(); });
        looked = DateTime.Now; check.Tick += (s, e) => Look(DateTime.Now); check.Start();
    }
    public static void Save() { Settings.Write(File_, All.Select(Format)); }
    internal static string Format(Item i) { return string.Join("\t", i.On ? "1" : "0", i.Days, i.At, i.Every, i.Until, i.Done, i.Text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')); }
    internal static Item Parse(string line)
    {
        var p = line.Split(new[] { '\t' }, 7); int d, a, e, u;
        if (p.Length < 7 || !int.TryParse(p[1], out d) || !int.TryParse(p[2], out a) || !int.TryParse(p[3], out e) || !int.TryParse(p[4], out u) || a < 0 || a > 1439 || e < 0) return null;
        return new Item { On = p[0] == "1", Days = d & 127, At = a, Every = e, Until = u, Done = p[5], Text = p[6] };
    }

    static void Look(DateTime now)
    {
        foreach (var i in All) if (!(i.Every == 0 && i.Ticked) && Due(i, looked, now)) Say(i.Text);
        looked = now;
        foreach (var l in later.Where(l => l.Item1 <= now).ToList()) { later.Remove(l); Say(l.Item2); }
    }
    static void Say(string text) { System.Media.SystemSounds.Asterisk.Play(); Notify.Own("germu.task", text, ""); }

    // Did one of its times pass after the last look? After sleep only the latest one counts, so they never pile up.
    internal static bool Due(Item i, DateTime after, DateTime now)
    {
        if (!i.Today(now)) return false;
        int min = (int)now.TimeOfDay.TotalMinutes; if (min < i.At) return false;
        int at = i.At; if (i.Every > 0) at += (Math.Min(min, i.Until) - i.At) / i.Every * i.Every;
        return at >= i.At && now.Date.AddMinutes(at) > after;
    }

    public static void Snooze(string text) { later.Add(Tuple.Create(DateTime.Now.AddMinutes(10), text)); }
    public static void Tick(string text) { var i = All.FirstOrDefault(x => x.Text == text && x.Every == 0); if (i != null) Tick(i, true); }
    public static void Tick(Item i, bool done) { i.Done = done ? Key(DateTime.Now) : ""; Save(); if (done) Treats.Give("task " + i.Text); }

    // "9", "9:30", "21.15" to minutes after midnight, or -1
    public static int Minutes(string s)
    {
        var p = (s ?? "").Trim().Split(':', '.'); int h, m = 0;
        return p.Length <= 2 && int.TryParse(p[0], out h) && (p.Length == 1 || int.TryParse(p[1], out m)) && h >= 0 && h < 24 && m >= 0 && m < 60 ? h * 60 + m : -1;
    }
    public static string Time(int m) { return m / 60 + ":" + (m % 60).ToString("00"); }
    public static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    public static string Says(Item i)
    {
        string days = i.Days == 127 ? "Every day" : i.Days == 31 ? "Weekdays" : i.Days == 96 ? "Weekends" : string.Join(", ", DayNames.Where((d, n) => (i.Days >> n & 1) != 0));
        return days + (i.Every == 0 ? " at " + Time(i.At) : ", every " + (i.Every % 60 == 0 ? i.Every == 60 ? "hour" : i.Every / 60 + " hours" : i.Every + " minutes") + " from " + Time(i.At) + " to " + Time(i.Until));
    }
}
