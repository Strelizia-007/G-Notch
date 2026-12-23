using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

// A stress run: --selftest does this instead of the tests when a file germu-soak.txt with "<seed> [seconds]" lies in the temp folder. bash soak.sh <seed>... does it all.
// It runs in a second copy of this program on a Windows desktop of its own, so nothing is ever on your screen and it can't see your windows, taskbar or keys. A job
// keeps it from starting programs, from the clipboard and from the system's settings; its part of the registry is a file in its own folder, and the network leads nowhere.
static class Soak
{
    public static bool On;   // for the little that all this does not cover: keys sent, keys registered, the taskbar
    const string Desk_ = "GermuSoak";
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUP { public int cb; public string Reserved, Desktop, Title; public int X, Y, W, H, CX, CY, Fill, Flags; public short Show, More; public IntPtr P, In, Out, Err; }
    [StructLayout(LayoutKind.Sequential)] struct PROC { public IntPtr Process, Thread; public int Id, ThreadId; }
    [StructLayout(LayoutKind.Sequential)] struct LIMIT { public long A, B; public uint Flags; public UIntPtr Min, Max; public uint Active; public UIntPtr Affinity; public uint Priority, Class; public ulong I1, I2, I3, I4, I5, I6; public UIntPtr M1, M2, M3, M4; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, IntPtr a, IntPtr b, int flags, uint access, IntPtr c);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(int thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h, int what, StringBuilder s, int size, out int need);
    [DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder line, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string dir, ref STARTUP si, out PROC pi);
    [DllImport("kernel32.dll")] static extern int ResumeThread(IntPtr t);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr p, int code);
    [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr h, int ms);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int what, ref LIMIT l, int size);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int what, ref uint ui, int size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr p);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKey(string file, out IntPtr key, uint access, int options, int zero);
    [DllImport("advapi32.dll")] static extern int RegOverridePredefKey(IntPtr key, IntPtr to);
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int what);

    static readonly string Marker = Path.Combine(Path.GetTempPath(), "germu-soak.txt"), Report = Path.Combine(Path.GetTempPath(), "germu-soak-report.txt");
    public static bool Asked { get { return File.Exists(Marker); } }
    static bool Inside { get { var s = new StringBuilder(64); int n; return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, s, 128, out n) && s.ToString() == Desk_; } }

    public static int Run()
    {
        var ask = File.ReadAllText(Marker).Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries); int seed = int.Parse(ask[0]), seconds = ask.Length > 1 ? int.Parse(ask[1]) : 60;
        if (Inside) return Child(seed, seconds);
        if (!File.Exists(Path.Combine(Wallpaper.Root, "soak-folder"))) { File.WriteAllText(Report, "not run: this is not a folder made by soak.sh, and the run writes over settings"); return 1; }
        IntPtr desk = CreateDesktop(Desk_, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero), job = CreateJobObject(IntPtr.Zero, null); uint ui = 0x2 | 0x4 | 0x8 | 0x10 | 0x40 | 0x80;   // clipboard, system settings, screen settings, desktops, signing out
        var lim = new LIMIT { Flags = 0x8 | 0x2000, Active = 1 };   // one process, which ends with this one
        if (desk == IntPtr.Zero || !SetInformationJobObject(job, 4, ref ui, 4) || !SetInformationJobObject(job, 9, ref lim, Marshal.SizeOf(typeof(LIMIT)))) { File.WriteAllText(Report, "not run: no desktop or job"); return 1; }
        var si = new STARTUP { cb = Marshal.SizeOf(typeof(STARTUP)), Desktop = Desk_ }; PROC pi; string exe = Assembly.GetExecutingAssembly().Location;
        if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" --selftest"), IntPtr.Zero, IntPtr.Zero, false, 4, IntPtr.Zero, Wallpaper.Root, ref si, out pi)) return 1;
        if (!AssignProcessToJobObject(job, pi.Process)) { TerminateProcess(pi.Process, 1); File.WriteAllText(Report, "not run: no job"); return 1; }
        ResumeThread(pi.Thread); if (WaitForSingleObject(pi.Process, (seconds * 3 + 120) * 1000) != 0) { TerminateProcess(pi.Process, 1); File.AppendAllText(Report, "FAIL no end\r\n"); return 1; }
        return 0;
    }

    static int seed_; static Random r; static StreamWriter to; static readonly Queue<string> last = new Queue<string>(); static volatile string now = ""; static long nowAt; static int steps;
    static readonly Dictionary<string, int> wrong = new Dictionary<string, int>(); static readonly List<WeakReference> seen = new List<WeakReference>(); static readonly SortedDictionary<double, string> slow = new SortedDictionary<double, string>();
    static readonly string LogFile = Path.Combine(Wallpaper.Root, "germu.log"); static long logAt;
    static void Say(string s) { lock (wrong) to.WriteLine(s); }
    static void Wrong(string how, Exception e)
    {
        while (e.InnerException != null && (e is TargetInvocationException || e is AggregateException)) e = e.InnerException;
        Note(how + " " + e.GetType().Name + ": " + e.Message, e.ToString());
    }
    static void Note(string what, string all)
    {
        string key = System.Text.RegularExpressions.Regex.Replace(what + string.Join("", all.Split('\n').Where(l => l.TrimStart().StartsWith("at ") && !l.Contains(" System.") && !l.Contains(" MS.")).Take(2)), "[0-9]+", "#");
        lock (wrong) { int n; wrong.TryGetValue(key, out n); wrong[key] = n + 1; if (n > 0) return; to.WriteLine("---- step " + steps + ": " + what); to.WriteLine("last: " + string.Join(" > ", last)); to.WriteLine(string.Join("\n", all.Split('\n').Where(l => !l.Contains(" MS.") && !l.Contains("System.Windows.Threading")).Take(14).Select(l => l.Length > 260 ? l.Substring(0, 260) : l))); }
    }

    static int Child(int seed, int seconds)
    {
        On = true; seed_ = seed; r = new Random(seed); to = new StreamWriter(Report, false) { AutoFlush = true };
        IntPtr hive; int bad = RegLoadAppKey(Path.Combine(Wallpaper.Root, "soak.hiv"), out hive, 0xF003F, 0, 0); if (bad == 0) bad = RegOverridePredefKey(new IntPtr(unchecked((int)0x80000001)), hive);
        if (bad != 0 || Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software") != null) { Say("not run: the registry is not apart, " + bad); return 1; }
        try { Process.Start(new ProcessStartInfo("whoami.exe") { UseShellExecute = false, CreateNoWindow = true }); Say("not run: the job lets programs start"); return 1; } catch (Exception) { }
        System.Net.WebRequest.DefaultWebProxy = new System.Net.WebProxy("127.0.0.1", 9); Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", Settings.DataDir);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { Wrong("ENDED BY", (Exception)e.ExceptionObject); End(1); };
        TaskScheduler.UnobservedTaskException += (s, e) => Wrong("task", e.Exception);
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; App.UI = app.Dispatcher;
        app.DispatcherUnhandledException += (s, e) => { Wrong("ui", e.Exception); e.Handled = true; };
        var ui = Thread.CurrentThread; nowAt = Stopwatch.GetTimestamp();
        new Thread(() => { while (true) { Thread.Sleep(1000); if ((Stopwatch.GetTimestamp() - nowAt) / (double)Stopwatch.Frequency > 25) { Say("FAIL hangs in " + now + "\nlast: " + string.Join(" > ", last)); Say((string)typeof(SelfTest).GetMethod("Where", Any).Invoke(null, new object[] { ui })); End(1); } } }) { IsBackground = true }.Start();
        app.Startup += (s, e) => { try { Drive(seconds); } catch (Exception x) { Wrong("the run itself", x); } End(0); };
        app.Run(); return 0;
    }
    static void End(int code) { lock (wrong) { foreach (var w in wrong) to.WriteLine("count " + w.Value + "x " + w.Key); to.WriteLine("seed " + seed_ + ", " + steps + " steps, " + wrong.Count + " kinds of errors"); foreach (var x in slow.Reverse().Take(6)) to.WriteLine("slow " + x.Key.ToString("0") + " ms " + x.Value); to.Dispose(); } Process.GetCurrentProcess().Kill(); }

    // ---- reaching in ----
    const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
    static object Of(Type t, string field) { return t.GetField(field, Any).GetValue(null); }
    static void Do(object on, string method, params object[] a) { var t = on as Type ?? on.GetType(); t.GetMethods(Any).First(m => m.Name == method && m.GetParameters().Length == a.Length).Invoke(on is Type ? null : on, a); }
    static void Fire(Type t, string ev, params object[] a) { var d = (Delegate)Of(t, ev); if (d != null) d.DynamicInvoke(a); }
    static void Show_(string what) { Do(typeof(App), "Show_", what); }
    static global::Notch Pill { get { return (global::Notch)Of(typeof(App), "notch"); } }
    static T One<T>(params T[] of) { return of[r.Next(of.Length)]; }
    static string Text() { return One("", " ", "a", "Song (feat. Nobody) [Remastered 2011]", new string('W', 700), "\u05E9\u05DC\u05D5\u05DD \u0645\u0631\u062D\u0628\u0627", "\uD83D\uDC36\uD83C\uDFFD\u200D\u2642\uFE0F", "line\nbreak\ttab", "\uD83D", "%s{0}|;,=", "\u202Eright to left"); }
    static string Odd() { return One("", " ", "0", "1", "2", "-1", "7", "0.5", "2,5", "1.3", "60", "NaN", "Infinity", "-Infinity", "1E+308", "-99999", "2147483648", "true", "abc", "#zzzzzz", "#FF8800", "a|b|c", ";;,,||", "3;x;1", "C:\\nope\\gone.exe", "\uD83D\uDC36", new string('9', 400), "0:0", "99:99", "\\\\?\\DISPLAY#X#1"); }

    static void Pump(int ms) { var f = new DispatcherFrame(); if (ms == 0) App.UI.BeginInvoke(DispatcherPriority.Background, new Action(() => f.Continue = false)); else { var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; t.Start(); } Dispatcher.PushFrame(f); }
    static void Step(string name, Action go, int pump)
    {
        steps++; last.Enqueue(name.Length > 60 ? name.Substring(0, 60) : name); if (last.Count > 10) last.Dequeue(); now = name; long t = nowAt = Stopwatch.GetTimestamp(); File.WriteAllText(Report + ".now", string.Join(" > ", last));   // for an end so hard that nothing else is written
        try { go(); } catch (Exception e) { Wrong("step", e); }
        foreach (Window w in Application.Current.Windows) if (!seen.Any(s => s.Target == w)) seen.Add(new WeakReference(w));
        try { Pump(pump); } catch (Exception e) { Wrong("pump", e); }
        double ms = (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency - pump; slow[ms] = name + " (step " + steps + ")"; if (slow.Count > 12) slow.Remove(slow.Keys.First());
        if (!File.Exists(LogFile)) return; using (var f = new FileStream(LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { if (f.Length < logAt) logAt = 0; if (f.Length == logAt) return; f.Position = logAt; string s = new StreamReader(f).ReadToEnd(); logAt = f.Length; foreach (var p in System.Text.RegularExpressions.Regex.Split(s, @"(?m)^(?=\d{4}-\d\d-\d\d \d\d:\d\d:\d\d )").Where(x => System.Text.RegularExpressions.Regex.IsMatch(x, "Exception|error|failed", System.Text.RegularExpressions.RegexOptions.IgnoreCase) && !System.Text.RegularExpressions.Regex.IsMatch(x, "HttpRequestException|sending the request|DefaultDeviceOut"))) Note("log " + p.Split('\n')[0].Substring(20).Trim(), p); }
    }

    // ---- what it does ----
    static readonly Dictionary<string, string[]> valid = new Dictionary<string, string[]> {
        { "notch.style", global::Notch.Styles }, { "notch.surface", global::Notch.SurfaceNames }, { "notch.size", new[] { "0.85", "1", "1.15", "1.3" } }, { "dock.side", new[] { "0", "1", "2" } }, { "dock.icon", new[] { "20", "30", "48" } }, { "dock.zoom", new[] { "1", "1.5", "2" } },
        { "start.style", new[] { "groups", "drawer" } }, { "start.size", new[] { "0", "1", "2" } }, { "phone.fx", PhoneFx.Names }, { "notch.bright", new[] { "0.5", "1", "1.5" } }, { "accent.custom", new[] { "#FF8800", "#101010", "#FFFFFF" } } };
    const string Switches = "air.on altdrag.on arrange.on ascii.on bond.wear breaks.on call.on cards.focus desktops.on dock.autohide dock.badges dock.bin dock.search dock.sound downloads.on earbuds.on game.strip gear.on germu.enabled keys.on lang.on live.on mascot.on meet.on motion.calm music.lyrics notch.codes notch.floating notch.fshide notch.hide notch.logo notch.minimal notch.notify notch.osd notch.thin park.on phone.fxon prayer.hanafi privacy.dot recap.on record.clicks record.keys saver.on screentime.on share.hide shelf.shake sky.on switch.on usb.on water.nudge",
        Others = "lettercam.look copy.echo halo.style live.letters live.size shot.line walls.style walls.kind wallpaper.from wallpaper.keep keys.map cite.style record.sound record.voice reader.pace expander.on frame.ground frame.shape frame.room frame.round pulse.on glance.on podcast.speed podcast.volume radio.last radio.volume haze.on haze.deep tools.used piano.sound symbols.tab map.places sudoku.now sudoku.level sudoku.best0 type.sound type.last type.volume screentime.limits bills.told words.today words.won words.best plot.last party.newyear garden.span trivia.best discover.seen quiet.hours ring.items attend.ask attend.goal melt.best melt.now run.best metro.beats metro.bpm typing.best30 typing.best60 typing.secs battery.eighty alarm.tune breath.way air.last arrange.bar ascii.look bar.color cc.glass cc.hidden cc.order clock clock.home clock.style clock.zones colour.recent corners dark.at days.last dock.apps dock.folders dock.glass dock.groups dock.recent dock.removed emoji.last morning.last focus.break focus.subject focus.work live.video media.follow media.hidden meet.ics music.server music.style music.tpl note.stay plan.last prayer.method prompter.size prompter.speed read.rate recap.last reveal.delay screen.on sound.last sound.vol standby.after top.x water.goal weather.at weather.cities";
    // left out: light.when, light.warm, light.dim (they colour the real screen), sites (addresses on the internet), timers (they would ring), news.feeds (each is an address on the internet), speed.last (it is only written after a real test), alarms (they would ring), claude.on, phone.on, dark.auto, wallpaper.on, dnd.ours, weather.city (empty would ask Windows where you are), apps.by (its last page listens to the network)
    static readonly string[] On_ = Switches.Split(' '), Other = Others.Split(' ');
    static void Setting(bool odd)
    {
        int k = r.Next(3); string key = k == 0 ? One(valid.Keys.ToArray()) : k == 1 ? One(On_) : One(Other), v = odd || k == 2 ? Odd() : k == 0 ? One(valid[key]) : One("0", "1");
        now = key + "=" + v; last.Enqueue(now.Length > 50 ? now.Substring(0, 50) : now); Settings.Set(key, v);
    }
    static void Focus(Action start) { start(); if (FocusTimer.Running && FocusTimer.Mode != FocusTimer.Kind.Stopwatch && FocusTimer.Left < TimeSpan.FromMinutes(9)) FocusTimer.Left = TimeSpan.FromMinutes(9); }   // its end makes a sound
    static void Song()
    {
        Media.Title = Text(); Media.Artist = Text(); Media.App = One("", "Spotify.exe", "Chrome", "x!y"); Media.Playing = r.Next(3) > 0; Media.HasSession = r.Next(4) > 0; Media.Duration = One(TimeSpan.Zero, TimeSpan.FromSeconds(-5), TimeSpan.FromMinutes(3), TimeSpan.FromDays(400)); Media.Position = One(TimeSpan.Zero, TimeSpan.FromMinutes(2), TimeSpan.FromDays(500), TimeSpan.FromSeconds(-9));
        Media.ArtBytes = One(null, new byte[0], new byte[] { 1, 2, 3 }, cover); Do(typeof(Media), "Decode", new object[] { Media.ArtBytes }); Media.Art = Media.ArtBytes == cover ? (System.Windows.Media.Imaging.BitmapImage)typeof(Media).GetMethod("Decode", Any).Invoke(null, new object[] { cover }) : null; Fire(typeof(Media), "Changed");
    }
    static byte[] cover;
    static DateTime When() { var d = DateTime.Today; var month = new DateTime(d.Year, d.Month, 1).AddMonths(1); return One(DateTime.Now, d.AddDays(1).AddSeconds(-1), d.AddDays(1), month.AddSeconds(-1), month, d.AddDays(-1).AddHours(9), new DateTime(d.Year, 12, 31, 23, 59, 59), new DateTime(d.Year + 1, 1, 1), new DateTime(2028, 2, 29, 21, 30, 0), d.AddHours(9), d.AddHours(21.1)); }
    static void Screen_()
    {
        var home = typeof(Scr).GetProperty("S", Any).GetValue(null, null).GetType().GetField("Home", Any); var mon = (Scr.Mon)home.GetValue(typeof(Scr).GetProperty("S", Any).GetValue(null, null));
        mon.Px = One(mon.Is.Bounds, new System.Drawing.Rectangle(-1280, 0, 1280, 720), new System.Drawing.Rectangle(1920, -300, 3840, 2160), new System.Drawing.Rectangle(0, 0, 800, 600), new System.Drawing.Rectangle(0, 0, 1080, 1920)); Fire(typeof(Scr), "Moved", r.Next(2) == 0);
    }
    static Window[] Extra { get { var keep = new Window[] { Pill, (Window)Of(typeof(App), "dock") }; return Application.Current.Windows.Cast<Window>().Except(keep).ToArray(); } }
    static void Shut(Window w) { var p = w as DropPanel; if (p != null && r.Next(2) == 0) p.Leave(); else w.Close(); }

    static List<KeyValuePair<string, Action>> Acts()
    {
        var l = new List<KeyValuePair<string, Action>>(); Action<string, Action> add = (n, a) => l.Add(new KeyValuePair<string, Action>(n, a)); Action<string> show = n => add(n, () => Show_(n));
        foreach (var s in new[] { "recap", "evening", "my music", "my music try", "workspaces", "search s", "search 20% of 850", "search exam on 31 february", "prompter", "words one two three", "tools", "apps", "nextvideo", "updates", "days", "morning", "air 168 8.6", "air -1 NaN", "word serendipity", "word ", "cards", "quiz", "quiz demo", "party", "offer", "lang 0407", "lang FFFFFFFF",
            "gear 5", "gear -1", "gear 900", "desktop 2 4", "desktop 1 1", "desktop 9 3 1", "sources", "swap", "shake", "treat", "break eyes", "break stand", "break ", "week", "week demo", "week card", "bond 0", "bond 5", "bond 10", "focus", "widgets", "parked", "timetable", "class soon", "class on", "class off", "nap 20", "nap 0", "nap touch", "nap off", "aloud test", "aloud pause",
            "aloud faster", "aloud off", "draw test", "draw spot", "shield off", "plan", "plan card", "notes", "notes turn", "subject", "house", "reckeys Ctrl+Z Ctrl+Z click", "reckeys off", "who C:\\Windows\\win.ini", "clips", "clips x", "clips shred", "output", "lyrics sample 0.5", "lyrics later", "lyrics earlier", "lyrics other", "lyrics off", "lyrics on", "claude", "awakemenu", "notch", "settings", "accent FF8800",
            "accent 101010", "close", "sky 0", "sky 3", "script --show|a|--progress|999", "unread Discord",
            "emoji", "emoji heart", "luck 0", "luck 3", "qr hello", "alarms", "ring", "laps", "habits", "calendar", "news", "brief", "speed 86", "space C:\\Windows\\Media", "battery", "breathe", "typing 9", "typing 40", "metronome", "run", "run 9", "melt", "melt 60", "attendance", "money", "rings", "ring edit", "mood", "mood demo", "discover", "remap", "cite", "trim", "reader", "reader demo", "expander", "frame", "frame demo", "pulse", "magazine", "piano", "piano demo", "symbols", "daymap", "board", "board demo", "sudoku", "typesound", "moon", "bills", "bills demo", "elements", "element iron", "fiveword", "plot", "plot tan(x), 1/x", "snow", "fireworks", "newyear demo", "garden", "garden demo 9", "later", "later demo", "trivia", "trivia demo", "lamp", "guide", "guide Excel", "guide Yours", "focus year", "focus year demo", "tidy C:\\Windows\\Media", "twins", "twins C:\\Windows\\Media", "sites", "sites demo", "search port 80", "search lorem 9", "timers demo", "wifi demo", "search translate a to hindi", "search weather in paris", "search wifi", "cursor", "shot", "search :fire", "search password", "search 5 pm in london", "search time in tokyo" }) show(s);
        add("alarm", () => { var a = Alarms.Parse(One("7:30 weekdays ", "23:59 ", "12 am every day ", "x") + Text(), DateTime.Now); if (a != null) Alarms.Add(a); if (Alarms.All.Count > 4) { Alarms.All.Clear(); Alarms.Keep(); } }); add("alarm rings", () => Alarms.Ring(new Alarms.Item { Name = Text(), At = One(TimeSpan.Zero, TimeSpan.FromMinutes(1439)) }, true));
        add("habit", () => { Habits.Add(Text()); if (Habits.All.Count > 0) { var h = Habits.All[r.Next(Habits.All.Count)]; Habits.Tick(h, DateTime.Today.AddDays(-r.Next(3))); if (Habits.All.Count > 6) Habits.Remove(h); } }); add("event", () => { var e = Agenda.Parse(One("", "tomorrow ", "every monday 10:00 ", "31 february ") + Text() + One("", " 15:30", " on friday", " yearly"), When()); if (e != null) Agenda.Add(e); if (Agenda.All.Count > 9) Agenda.Remove(Agenda.All[0]); });
        add("attended", () => { Attendance.Add(One("Physics", Text()), DateTime.Now, r.Next(2), 1); if (Attendance.All.Count > 9) Attendance.Forget("Physics"); }); add("spent", () => { var e = Money.Parse(One("250 ", "", "1,200.50 on ") + Text(), DateTime.Today); if (e != null) Money.Add(e); if (Money.All.Count > 20) Money.Remove(Money.All[0]); });
        add("typed", () => { string q = One("", "event ", "habit ", "alarm ", "qr ", "time in ", ":", "close ", "pick ", "count ", "base64 ", "did ") + Text(); Orders.Read(q); }); add("clock", () => { var f = Zones.Find(One("a", "united", "to", Text())); if (f.Count > 0) Zones.Add(f[r.Next(f.Count)]); if (Zones.Mine.Count > 6) Zones.Keep(Zones.Mine.Take(1)); });
        add("control center", App.ShowControlCenter); add("control center edit", () => App.Open(ControlCenter.InEditMode())); add("layout editor", LayoutEditor.Toggle); add("standby", () => new Standby(r.Next(2) == 0).Show());
        add("start", () => App.Open(new StartPanel(500, 900))); add("drawer", () => App.Open(new StartPanel(500, 900, true, r.Next(3)))); add("mixer", () => App.Open(new MixerPanel())); add("screen time", () => App.Open(new ScreenTimePanel())); add("shelf", () => App.Open(new ShelfPanel())); add("today", () => App.Open(new TodayPanel()));
        add("text", () => App.Open(new TextPanel(Text()))); add("convert", () => App.Open(new ConvertPanel())); add("colour", () => App.Open(new ColourPanel(null))); add("wallshow", () => { var ws = WallShow.Demo(r.Next(11)); App.Open(ws); ws.Try("go " + r.Next(-4, 24)); ws.Try(r.Next(11).ToString()); }); add("shotline", () => { if (r.Next(4) == 0) ShotLine.Clear(); else ShotLine.Hang(HoldUp.Paint(System.Windows.Media.Colors.Teal, 40 + r.Next(600), 30 + r.Next(400)), null); }); add("halo", () => { Settings.Set("halo.style", Halo.Styles[r.Next(5)]); Halo.Flash(r.Next(2) == 0); }); add("holdup", () => App.Open(new HoldUp(System.Windows.Media.Colors.Teal))); add("colour2", () => App.Open(new ColourPanel(System.Windows.Media.Colors.Tomato))); add("quiz none", () => App.Open(new QuizPanel(new List<Cards.Card>(), false, true)));
        add("folder", () => App.Open(new FolderPop(Path.Combine(Wallpaper.Root, One("thumbs", "nope")), 300, 300))); add("group", () => App.Open(new GroupPop("Work", new[] { "C:\\Windows\\explorer.exe", "C:\\nope.exe" }, 300, 300, r.Next(2) == 0))); add("tray", () => App.Open(new TrayPop(new List<BgApps.App_>(), 300, 300)));
        add("menu", () => App.Open(new PopMenu(One(0.0, 500, -9000), 300).Header(Text()).Item("\uE8A7", Text(), () => { }).Line())); add("sources menu", () => App.Open(Sources.Menu())); add("arrange", () => { var w = new LayoutPick(); w.Show(); }); add("switch", () => Do(typeof(Switcher), "Step", One(1, -1, 100, -100))); add("switch end", () => Do(typeof(Switcher), "End", r.Next(2) == 0));
        foreach (var f in PhoneFx.Names.Except(PhoneShow.Names)) { var n = f; add("effect " + n, () => PhoneFx.Play(r.Next(2) == 0 ? null : Media.Art, n)); }
        foreach (var s in (IEnumerable)typeof(ConfigWindow).GetField("sections", Any).GetValue(new_)) { string t = (string)s.GetType().GetField("Title", Any).GetValue(s); add("page " + t, () => Show_("page " + t)); }
        Drop_();
        foreach (var k in DeskWidgets.Kinds) { var kind = k; add("widget " + k, () => { if (Open_.Count < 6) DeskWidgets.Add(kind, kind == "notes" || kind == "world" ? Text() : ""); }); }
        add("widget off", () => { if (Open_.Count > 0) DeskWidgets.Remove(Open_[r.Next(Open_.Count)]); });
        for (int i = 0; i < 3; i++) add("notch opens", () => Pill.Bench(true)); add("notch closes", () => Pill.Bench(false));
        foreach (var t in Enum.GetValues(typeof(global::Notch).GetNestedType("Tab", Any))) { object tab = t; add("tab " + t, () => { Pill.Bench(true); if (global::Notch.Mini) Do(Pill, "Choose", tab); }); }
        for (int i = 0; i < 4; i++) add("song", Song); add("song again", () => Fire(typeof(Media), "Changed"));
        for (int i = 0; i < 3; i++) add("card", () => Notify.Own(One("germu.x", "", "germu.water"), Text(), Text(), r.Next(2) == 0 ? new Tuple<string, Action>[0] : new[] { Tuple.Create<string, Action>(Text(), () => { }) }));
        add("card from an app", () => Fire(typeof(Notify), "Arrived", new Notify.Item { Id = (uint)r.Next(9), App = One(null, "", "Discord"), AppId = One(null, "", "a!b"), Title = Text(), Body = Text() }));
        add("unread", () => { if (r.Next(2) == 0) Notify.Unread.Clear(); else Notify.Unread.Add(new Notify.Waiting { Id = 1, App = Text(), AppId = "" }); Fire(typeof(Notify), "UnreadChanged"); });
        for (int i = 0; i < 2; i++) add("osd", () => Osd.Show("\uE995", Text(), One(-1, 0, .5, 1, 7, double.NaN))); add("downloaded", () => Fire(typeof(Downloads), "Finished", Text()));
        add("battery", () => { typeof(global::Notch).GetField("batDirty", Any).SetValue(Pill, true); Earbuds.Now = r.Next(2) == 0 ? new List<Earbuds.Device>() : new List<Earbuds.Device> { new Earbuds.Device { Name = Text(), Battery = One(-1, 0, 50, 100, 255), Connected = r.Next(2) == 0 } }; });
        for (int i = 0; i < 2; i++) add("script", () => ScriptShow.Heard(new ScriptShow.Item { Name = One("Build", "Upload", "Backup", "More"), Percent = One(-1, 0, 42, 100), Text = One(null, Text()), Done = r.Next(3) == 0 }));
        add("claude says", () => { var d = new Dictionary<string, object>(); foreach (var k in new[] { "session_id", "hook_event_name", "cwd", "prompt", "transcript_path" }) if (r.Next(5) > 0) d[k] = k == "hook_event_name" ? One("UserPromptSubmit", "Stop", "Notification", "SessionEnd", "x") : k == "session_id" ? One<object>("a", "b", 5) : One<object>("", Text(), null); ClaudeCode.Heard(d); });
        add("privacy", () => { Privacy.Mic = r.Next(2) == 0; Privacy.Camera = r.Next(2) == 0; }); add("meetings", () => typeof(Meetings).GetField("read", Any).SetValue(null, Enumerable.Range(0, r.Next(3)).Select(i => new Meetings.Event { Title = Text(), Room = Text(), Start = One(DateTime.Now.AddMinutes(4), When()) }).ToList()));
        for (int i = 0; i < 2; i++) add("screen", Screen_); add("screens looked at", () => Do(typeof(Scr), "Again"));
        add("pomodoro", () => Focus(FocusTimer.StartPomodoro)); add("stopwatch", FocusTimer.StartStopwatch); add("focus pause", FocusTimer.Pause); add("focus on", () => Focus(FocusTimer.Resume)); add("focus reset", FocusTimer.Reset);
        for (int i = 0; i < 2; i++) add("time", () => { var t = When(); Recap.Look(t); Planner.Look(t); BigDays.Again(); BigDays.Look(t); Air.Look(t); ScriptShow.Tick(t); }); add("notch time", () => { var t = When(); Pill.Meet(t); Do(Pill, "UpdateMascot", t); });
        add("bond", () => Fire(typeof(Bond), "Grew", r.Next(11))); add("accent", () => Theme.Keep(One("#FF8800", "", "zz", "#123456"))); add("colour of a photo", () => Theme.FromWallpaper(Path.Combine(Wallpaper.Root, "thumbs", One("clock-neon.jpg", "clock-flip.jpg")), false)); add("dock", () => { if (App.DockOn) App.RebuildDock(); else App.SetDock(true); }); add("dock off", () => App.SetDock(false));
        for (int i = 0; i < 12; i++) add("close one", () => { var w = Extra; if (w.Length > 0) Shut(w[r.Next(w.Length)]); });
        return l;
    }
    static object new_; static void Drop_() { ((Window)new_).Close(); new_ = null; }
    static List<DeskWidget> Open_ { get { return (List<DeskWidget>)Of(typeof(DeskWidgets), "open"); } }

    static void Calm()
    {
        Step("calm", () =>
        {
            foreach (var s in new[] { "nap off", "aloud off", "shield off", "reckeys off", "class off", "bond 0" }) Show_(s);
            ((IDictionary)Of(typeof(Settings), "values")).Clear(); Settings.Set("weather.city", "Nowhere"); FocusTimer.Reset(); Theme.Keep("#0A84FF"); foreach (var w in Open_.ToList()) DeskWidgets.Remove(w); Do(typeof(Scr), "Again"); App.SetDock(true); ScriptShow.Now.Clear(); Notify.Unread.Clear(); Earbuds.Now = new List<Earbuds.Device>();
            Media.Title = Media.Artist = Media.App = ""; Media.HasSession = Media.Playing = false; Media.Art = null; Media.ArtBytes = null; Fire(typeof(Media), "Changed"); Pill.Bench(false); foreach (var w in Extra) if (w.IsLoaded) w.Close();
        }, 9500); Step("calm", () => { foreach (var w in Extra) w.Close(); }, 600);   // the longest one-off clock is nine seconds
    }

    // ---- counting ----
    static SortedDictionary<string, long> Count()
    {
        for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); Pump(50); }
        var c = new SortedDictionary<string, long>(StringComparer.Ordinal); Action<string, long> add = (k, n) => { long was; c.TryGetValue(k, out was); c[k] = was + n; };
        var me = Process.GetCurrentProcess(); me.Refresh(); add(" private memory, KB", me.PrivateMemorySize64 >> 10); add(" managed memory, KB", GC.GetTotalMemory(true) >> 10); add(" GDI", GetGuiResources(me.Handle, 0)); add(" USER", GetGuiResources(me.Handle, 1)); add(" handles", me.HandleCount); add(" threads", me.Threads.Count);
        foreach (Window w in Application.Current.Windows) add("window " + w.GetType().Name, 1);
        var here = Application.Current.Windows.Cast<Window>().ToList(); foreach (var w in seen.Select(s => s.Target).OfType<Window>()) if (!here.Contains(w)) add("closed but kept " + w.GetType().Name, 1); here = null; seen.RemoveAll(s => s.Target == null);
        foreach (var t in Assembly.GetExecutingAssembly().GetTypes().Where(t => !t.ContainsGenericParameters && !t.IsInterface)) foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (f.IsLiteral || t == typeof(Soak) || f.Name.StartsWith("CS$")) continue; object v; try { v = f.GetValue(null); } catch (Exception) { continue; }
            var d = v as Delegate; if (d != null) { add("handlers " + t.Name + "." + f.Name, d.GetInvocationList().Length); if (d.GetInvocationList().Length > 1) foreach (var h in d.GetInvocationList()) add("   " + t.Name + "." + f.Name + " <- " + h.Method.DeclaringType.Name + "." + h.Method.Name, 1); } var l = v as ICollection; if (l != null) try { if (!t.Name.StartsWith("<")) add("list " + t.Name + "." + f.Name, l.Count); } catch (Exception) { }
        }
        var timers = (IEnumerable)typeof(Dispatcher).GetField("_timers", Any).GetValue(App.UI); foreach (var t in timers) { var h = (Delegate)typeof(DispatcherTimer).GetField("Tick", Any).GetValue(t); add("timer " + (h == null ? "none" : h.Method.DeclaringType.FullName + "." + h.Method.Name), 1); }
        var sys = (IDictionary)typeof(Microsoft.Win32.SystemEvents).GetField("_handlers", Any).GetValue(null); if (sys != null) foreach (ICollection x in sys.Values) add("handlers SystemEvents", x.Count);
        return c;
    }

    static void Drive(int seconds)
    {
        Say("seed " + seed_); using (var b = new System.Drawing.Bitmap(300, 300)) using (var m = new MemoryStream()) { using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.Teal); b.Save(m, System.Drawing.Imaging.ImageFormat.Png); cover = m.ToArray(); }
        Settings.Set("weather.city", "Nowhere"); Glide.Start(); Scr.Start(); var pill = new global::Notch(); typeof(App).GetField("notch", Any).SetValue(null, pill); pill.Show();
        // not started: what listens to the real PC (music, notifications, sound, keys, downloads, phone) or needs WebView2 (Desk, Scene, the big effects)
        foreach (var b in typeof(UI).GetFields(Any).Where(f => !((Freezable)(f.GetValue(null) as System.Windows.Media.Brush ?? System.Windows.Media.Brushes.Red)).IsFrozen)) { var f = (Freezable)b.GetValue(null); string n = b.Name; f.Changed += (s, e) => { if (f.IsFrozen) Note("frozen for ever: UI." + n, new StackTrace(true).ToString()); }; }   // shared, and recoloured later: whoever freezes one breaks every settings change after it
        foreach (var a in new Action[] { Private.Start, () => App.SetDock(true), Park.Start, Tiler.Start, DeskWidgets.Start, ScreenTime.Start, Recap.Start, Shield.Start, Corners.Start, Shake.Start, Desktops.Start }) Step("start " + a.Method.Name, a, 0);
        Step("settings made", () => new_ = new ConfigWindow(), 0); var acts = Acts(); foreach (var a in acts) Step(a.Key, a.Value, 60);
        Calm(); foreach (var a in acts) Step(a.Key, a.Value, 5); Calm(); var A = Count(); int n0 = steps;
        Action<double> half = sec =>
        {
            var w = Stopwatch.StartNew();
            while (w.Elapsed.TotalSeconds < sec) { int k = r.Next(10); int p = r.Next(60); int pump = p < 45 ? 0 : p < 59 ? r.Next(1, 30) : r.Next(100, 400); if (k < 3) Step("set", () => Setting(k == 0), pump); else { var a = acts[r.Next(acts.Count)]; Step(a.Key, a.Value, pump); if (k == 9) Step(a.Key + " again", a.Value, 0); } }
        };
        half(seconds / 2.0); Calm(); var B = Count(); int n1 = steps; half(seconds / 2.0); Calm(); var C = Count();
        Say("==== growth: after the warm-up, after " + (n1 - n0) + " steps, after " + (steps - n1) + " more"); foreach (var k in A.Keys.Union(B.Keys).Union(C.Keys).OrderBy(x => x, StringComparer.Ordinal)) { long a, b, c; A.TryGetValue(k, out a); B.TryGetValue(k, out b); C.TryGetValue(k, out c); if (k[0] == ' ' && k[1] != ' ' || c > a) Say(k + ": " + a + ", " + b + ", " + c); }
    }
}
