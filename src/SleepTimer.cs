using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// Stops the music after a while or after this song: the player's own volume goes down over the last 15 seconds, it is paused, and its volume is put back.
// Press play or pause, or change a volume meanwhile, and it lets go.
static class SleepTimer
{
    const double Long = 15; static readonly DispatcherTimer t = new DispatcherTimer(); static DateTime until, paused; static string song, app; static double total, len, master; static bool quiet; static int gone; static Fader fade; static float[] pretend; static bool plays;
    public static bool On { get; private set; } public static bool Fading { get { return fade != null; } } public static double Left; public static event Action Changed;   // Left: seconds, below 0 when the song doesn't say how long it is
    static bool Playing { get { return pretend != null ? plays : Media.Playing; } }
    static string Song { get { return Media.Title + "\n" + Media.Artist; } }
    static readonly DateTime began = DateTime.UtcNow; static readonly System.Diagnostics.Stopwatch run = System.Diagnostics.Stopwatch.StartNew(); static DateTime Clock { get { return began + run.Elapsed; } }   // setting the PC's clock changes nothing
    static SleepTimer() { t.Tick += (s, e) => Tick(); }

    public static void In(double minutes) { Start(null, minutes * 60); }
    public static void AfterSong() { if (!Media.HasSession) { Osd.Show("\uE708", "Nothing is playing", -1); return; } Start(Song, 0); }
    static void Start(string after, double seconds)
    {
        Stop(); song = after; total = seconds; until = Clock.AddSeconds(seconds); Left = Count(); gone = 0; On = true; t.Interval = TimeSpan.FromSeconds(1); t.Start(); Fire(); Osd.Show("\uE708", after != null ? "Music stops after this song" : "Music stops in " + Orders.Long(seconds / 60), -1);
    }
    static double Count() { return song == null ? Math.Max(0, (until - Clock).TotalSeconds) /* below zero means: not known */ : Media.Duration > TimeSpan.Zero ? Math.Max(0, (Media.Duration - Media.LivePosition()).TotalSeconds) : -1; }
    public static void Stop() { if (On) End(null); }
    public static void Quit() { Stop(); Fader.Last(); }   // G-Notch closes: the volume first
    static void End(string say) { if (fade != null) fade.Stop(); fade = null; t.Stop(); On = quiet = false; paused = DateTime.MinValue; pretend = null; Fire(); if (say != null) Osd.Show("\uE708", say, -1); }
    static void Fire() { if (Changed != null) Changed(); }

    static void Tick()
    {
        if (paused != DateTime.MinValue)   // the volume waits until it is really silent
        {
            double w = (Clock - paused).TotalSeconds; if (!Playing) quiet = true; if (Playing ? !quiet && w < 3 : w < .7) return; if (Playing && !quiet) App.Log("sleep timer: the player did not pause"); End(quiet ? "Music stopped" : "This player can't be paused"); return;
        }
        if (fade != null && (fade.Touched || !Playing || pretend == null && (Media.App != app || Math.Abs(Master() - master) > .004))) { if (App.Tracing) App.Log("sleep timer: gives way, touched " + fade.Touched + ", playing " + Playing + ", app " + (Media.App == app) + ", master " + (Master() - master)); End(Playing ? "Sleep timer off" : null); return; }
        if (song != null)
        {
            if (!Media.HasSession) { if (++gone > (fade == null ? 10 : 100)) End(null); return; } gone = 0;
            if (Song != song) { if (Left <= 3) { Pause(); return; } song = Song; }   // skipped by hand: the new one is "this song" now
        }
        Left = Count();
        if (fade == null && Playing && Left >= 0 && Left <= Long) Begin();
        if (fade != null && Left > len + 2) { fade.Stop(); fade = null; t.Interval = TimeSpan.FromSeconds(1); Fire(); }   // went back in the song
        if (fade != null) fade.Gain = Gain(Left, len);
        if (Left >= 0 && Left <= (song == null ? 0 : .4)) { if (Playing) Pause(); else End(null); }
    }
    static void Pause() { if (App.Tracing) App.Log("sleep timer: asks for a pause"); paused = Clock; t.Interval = TimeSpan.FromMilliseconds(100); if (pretend != null) { plays = false; App.Log("sleep timer: pause"); } else Media.Pause(); }
    static void Begin()
    {
        ReadAloud.MusicBack(); len = Math.Max(.5, Left); app = Media.App; master = pretend != null ? 0 : Master(); string id = app, called = pretend != null ? "" : Sources.Name(id); var lv = pretend; t.Interval = TimeSpan.FromMilliseconds(100);
        fade = new Fader(() => { if (lv != null) return Tuple.Create<Func<float[]>, Action<float[]>>(() => lv.ToArray(), v => { v.CopyTo(lv, 0); App.Log("sleep timer: volume " + string.Join(" ", v)); }); return FadeBack.Open(id, called); }); Fire();
    }
    static double Master() { try { return Audio.Volume + (Audio.Muted ? 2 : 0); } catch (Exception) { return 0; } }
    // Windows names a player one way and its sound another: by app id, by file, or only by the same name
    internal static AppVolume.Item Find(IList<AppVolume.Item> all, string id, string called)
    {
        Func<string, string, bool> same = (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase); if (id.Length == 0) return null; string file = id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? id.Substring(0, id.Length - 4) : id.Split('.')[0];
        return all.FirstOrDefault(x => same(x.Key, AppId.Key(id))) ?? all.FirstOrDefault(x => x.Path.Length > 0 && same(System.IO.Path.GetFileNameWithoutExtension(x.Path), System.IO.Path.GetFileName(file))) ?? all.FirstOrDefault(x => x.Path.Length > 0 && same(x.Name, called));
    }
    internal static float Gain(double left, double len) { double k = Math.Max(0, Math.Min(1, left / len)); return (float)(k * k); }

    // what the volumes should be now, and what they go back to. Anything that isn't as it was put, a person has changed
    internal class Dimmer
    {
        readonly float[] was; float[] put; public Dimmer(float[] now) { was = put = now; }
        static bool Moved(float a, float b) { return Math.Abs(a - b) > .004; }
        public float[] Step(float[] now, float gain) { return now.Where((v, i) => Moved(v, put[i])).Any() ? null : put = was.Select(v => v * gain).ToArray(); }   // null: changed by hand
        public float[] Back(float[] now) { return now.Select((v, i) => Moved(v, put[i]) ? v : was[i]).ToArray(); }
    }
    internal class Fader
    {
        internal static readonly object One = new object(); volatile bool stop; public volatile bool Touched; public volatile float Gain = 1; readonly Thread th;
        public Fader(Func<Tuple<Func<float[]>, Action<float[]>>> open)
        {
            th = new Thread(() =>
            {
                lock (One) try   // one at a time: a second one would take the lowered volume for the real one
                {
                    var v = open(); if (v == null) { App.Log("sleep timer: no volume to fade"); return; } var d = new Dimmer(v.Item1());
                    try { while (!stop) { var next = d.Step(v.Item1(), Gain); if (next == null) { Touched = true; break; } v.Item2(next); Thread.Sleep(80); } } finally { v.Item2(d.Back(v.Item1())); FadeBack.Drop(); }
                }
                catch (Exception e) { App.Log("sleep timer: " + e.Message); }
            }) { IsBackground = true }; th.Start();
        }
        public void Stop() { stop = true; } public void Wait() { th.Join(1000); } public static void Last() { if (Monitor.TryEnter(One, 1000)) Monitor.Exit(One); }   // the one still putting its volume back
    }

    // ---- where it is asked for and seen ----
    public static string Label { get { if (Left < 0) return "This song"; int s = (int)Math.Ceiling(Left); return (s >= 3600 ? s / 3600 + ":" + (s / 60 % 60).ToString("00") : (s / 60).ToString()) + ":" + (s % 60).ToString("00"); } }
    public static double Part { get { double all = song == null ? total : Media.Duration.TotalSeconds; return Left < 0 || all <= 0 ? .5 : Math.Min(1, Left / all); } }
    public static PopMenu Fill(PopMenu m)
    {
        if (On) return m.Item("\uE708", "Don't stop the music", Stop).Line(); if (Media.App.Length == 0) return m;
        return m.Item("\uE708", "Stop after this song", AfterSong).Item("\uE708", "Stop in 30 minutes", () => In(30)).Item("\uE708", "Stop in an hour", () => In(60)).Line();
    }
    public static IEnumerable<Orders.Order> Say(string low)
    {
        low = low.Replace("the music", "music"); if (On && low.Length >= 6 && "stop music".StartsWith(low)) yield return new Orders.Order { Glyph = "\uE708", Text = "Don't stop the music", Kind = Label, Act = Stop };
        if (low.Length >= 6 && "stop music after this song".StartsWith(low)) yield return new Orders.Order { Glyph = "\uE708", Text = "Stop the music after this song", Kind = "Sleep timer", Act = AfterSong };
        double min; if (low.StartsWith("stop music in ") && Orders.Minutes(low.Substring(11), out min)) yield return new Orders.Order { Glyph = "\uE708", Text = "Stop the music in " + Orders.Long(min), Kind = "Sleep timer", Act = () => In(min) };
    }
    internal static void Try(string what)   // nap <seconds>: a pretended player, nothing real is touched. nap touch: its volume changes by hand
    {
        if (what == "touch") { if (pretend != null) pretend[0] = .9f; return; } if (what == "off") { Stop(); return; } Start(null, double.Parse(what)); pretend = new[] { .5f, .8f }; plays = true;
    }

    internal static void Test(Action<string, bool> check)
    {
        var was = new[] { .37f, 1f, 0f }; var d = new Dimmer(was); var now = d.Step(was, Gain(7.5, 15)); bool ok = now[0] == .37f * .25f && now[1] == .25f && d.Step(now, 0).All(v => v == 0); check("sleep timer: fades every stream and puts back exactly what was there", ok && d.Back(new float[3]).SequenceEqual(new[] { .37f, 1f, 0f }));
        d = new Dimmer(was); now = d.Step(was, .25f); now = new[] { now[0], .6f, now[2] }; check("sleep timer: a volume changed by hand wins, the others go back", d.Step(now, .2f) == null && d.Back(now).SequenceEqual(new[] { .37f, .6f, 0f }));
        foreach (bool touch in new[] { false, true })
        {
            var lv = new[] { .37f, 1f }; var fd = new Fader(() => Tuple.Create<Func<float[]>, Action<float[]>>(() => lv.ToArray(), v => v.CopyTo(lv, 0))) { Gain = .25f }; Thread.Sleep(250); bool low = lv[1] == .25f; if (touch) { lv[1] = .7f; Thread.Sleep(250); } else fd.Stop(); fd.Wait();
            check("sleep timer: the running fade ends as it began" + (touch ? ", changed by hand" : ""), low && fd.Touched == touch && lv[0] == .37f && lv[1] == (touch ? .7f : 1f));
        }
        var two = new[] { .37f, 1f }; Func<float, Fader> fader = g => new Fader(() => Tuple.Create<Func<float[]>, Action<float[]>>(() => two.ToArray(), v => v.CopyTo(two, 0))) { Gain = g }; var first = fader(.25f); Thread.Sleep(250); first.Stop(); var second = fader(.5f); Thread.Sleep(300); bool half = two[1] == .5f; second.Stop(); second.Wait();
        check("sleep timer: a fade right after another keeps the real volume", half && two[0] == .37f && two[1] == 1f);
        check("sleep timer: from full to silence, never beyond", Gain(20, 15) == 1 && Gain(15, 15) == 1 && Gain(0, 15) == 0 && Gain(-1, 15) == 0 && Gain(5, 15) < Gain(6, 15));
        var all = new[] { "C:\\a\\Spotify.exe|C:\\a\\Spotify.exe|Spotify", "C:\\b\\chrome.exe|C:\\b\\chrome.exe|Google Chrome", "C:\\c\\firefox.exe|C:\\c\\firefox.exe|Firefox", AppId.Key("Ms.Zune_8!App") + "|C:\\d\\Player.exe|Media Player" }.Select(x => new AppVolume.Item { Key = x.Split('|')[0], Path = x.Split('|')[1], Name = x.Split('|')[2] }).ToList(); Func<string, string, string> f = (id, name) => { var x = Find(all, id, name); return x == null ? "" : x.Name; };
        check("sleep timer: finds the player's volume", f("Spotify.exe", "") == "Spotify" && f("Chrome", "") == "Google Chrome" && f("Chrome._crx_abc", "Web") == "Google Chrome" && f("308046B0AF4A39CB", "Firefox") == "Firefox" && f("Ms.Zune_8!App", "") == "Media Player" && f("Other.exe", "Other") == "" && f("", "") == "");
        Func<string, string> says = q => string.Join("|", Orders.Read(q).Where(o => o.Glyph == "\uE708" || o.Kind == "Timer").Select(o => o.Text)); check("sleep timer: typed", says("stop music in 30 min") == "Stop the music in 30 min" && says("stop the music in 1 h") == "Stop the music in 1 h" && says("stop music after this song") == "Stop the music after this song");
    }
}

// The time left stands beside a waning moon. It rises when you ask for it, and sets as the music fades.
partial class Notch
{
    readonly TranslateTransform moonAt = new TranslateTransform(); int moon;   // 0 none, 1 up, 2 setting
    void HearSleep() { SleepTimer.Changed += Moon; Closed += (s, e) => SleepTimer.Changed -= Moon; }
    void Moon()
    {
        int now = !SleepTimer.On || FocusTimer.Active ? 0 : SleepTimer.Fading ? 2 : 1, was = moon; bool wide = now != was;
        if (now > 0) { string says = SleepTimer.Label; if (says != timerText.Text || wide) { wide |= says.Length != timerText.Text.Length; timerText.Text = says; ring.Fill = fgA; ring.StrokeThickness = 0; ring.Data = Crescent(SleepTimer.Part); } }
        if (now != was) { moon = now; if (now == 0) { ring.Fill = null; ring.StrokeThickness = 2.2; ring.RenderTransform = null; if (FocusTimer.Active) timerText.Text = FocusTimer.Label(); } else if (was == 0) ring.RenderTransform = new TransformGroup { Children = { new RotateTransform(-24, 7, 7), moonAt } }; Glide(was, now); }
        if (wide) Layout();
    }
    void Glide(int was, int now)
    {
        double from = was == 0 ? 13 : moonAt.Y, dim = was == 0 ? .1 : timerText.Opacity, to = now == 2 ? 9 : 0, light = now == 2 ? .15 : 1, s = now == 2 ? Math.Max(.5, SleepTimer.Left) : .42; var all = new UIElement[] { ring, timerText };
        moonAt.BeginAnimation(TranslateTransform.YProperty, null); moonAt.Y = to; foreach (var e in all) { e.BeginAnimation(OpacityProperty, null); e.Opacity = light; } if (!Motions.Any || now == 0) return;
        IEasingFunction ease = now == 2 ? (IEasingFunction)new QuadraticEase { EasingMode = EasingMode.EaseIn } : new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut }; Func<double, double, IEasingFunction, DoubleAnimation> go = (a, b, by) => { var d = new DoubleAnimation(a, b, TimeSpan.FromSeconds(s)) { EasingFunction = by, FillBehavior = FillBehavior.Stop }; if (now == 2) Timeline.SetDesiredFrameRate(d, 15); return d; };
        moonAt.BeginAnimation(TranslateTransform.YProperty, go(from, to, ease)); foreach (var e in all) e.BeginAnimation(OpacityProperty, go(dim, light, null));
    }
    // 1: full, 0: a thin sickle
    static Geometry Crescent(double part)
    {
        double lit = .16 + .84 * Math.Max(0, Math.Min(1, part)), x = 6.6 * Math.Abs(2 * lit - 1); var f = new PathFigure { StartPoint = new Point(7, .4), IsClosed = true };
        f.Segments.Add(new ArcSegment(new Point(7, 13.6), new Size(6.6, 6.6), 0, false, SweepDirection.Counterclockwise, false)); f.Segments.Add(new ArcSegment(new Point(7, .4), new Size(Math.Max(.01, x), 6.6), 0, false, lit > .5 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, false)); var g = new PathGeometry { Figures = { f } }; g.Freeze(); return g;
    }
    internal static Window MoonFilm()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 8 }; int i = 0;
        foreach (var x in new[] { "1|30:00", ".75|22:30", ".5|15:00", ".25|7:30", ".02|0:15", ".01|0:10", ".005|0:05", "0|0:01" })
        {
            var p = x.Split('|'); double part = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), set = Math.Max(0, i++ - 4) / 3.0; var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 1 - .85 * set, LayoutTransform = new ScaleTransform(1.6, 1.6) };
            row.Children.Add(new Path { Width = 14, Height = 14, Data = Crescent(part), Fill = UI.Accent, Margin = new Thickness(0, 0, 5, 0), RenderTransform = new TransformGroup { Children = { new RotateTransform(-24, 7, 7), new TranslateTransform(0, 9 * set * set) } } }); row.Children.Add(UI.Text(p[1], 13, UI.Accent, FontWeights.SemiBold)); all.Children.Add(new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(18), Margin = new Thickness(3), Height = 60, Child = row });
        }
        return new Window { Content = all };
    }
}

static class Study
{
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        Func<string, string> to = n => System.IO.Path.Combine(dir, n + ".png"); var at = DateTime.Now.TimeOfDay; string d = DateTime.Now.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture); Timetable.Sample(d + " 9:00-10:00 Physics, room 12\n" + d + " 11:00-12:30 History of Art, hall B\n" + d + " 12:30-23:59 Maths\nMon Chemistry\n");
        snap(new TimetablePanel(), 440, to("timetable")); snap(new ToolsPanel(), 570, to("tools-timetable")); snap(Bell.Film(), 8 * 84, to("film-bell")); snap(Notch.MoonFilm(), 8 * 124, to("film-moon"));
        string app = Media.App; Media.App = "Spotify.exe"; snap(Sources.Menu(), 250, to("sleep-menu")); Media.App = app; foreach (var q in new[] { "class", "stop music in 30 min" }) { var o = new SearchPanel(); o.Try(q); snap(o, 736, to("ask-" + q.Split(' ')[0])); }
        foreach (var w in new[] { "soon", "on" }) { Timetable.Try(w); Notch.Closed_(dir, "class-" + w, snap); } Timetable.Try("off"); Timetable.Sample(""); SleepTimer.Try("1500"); Notch.Closed_(dir, "nap", snap); SleepTimer.Stop();
    }
}
