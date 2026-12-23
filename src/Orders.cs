using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// What the search bar can do itself: sums, conversions, timers and switches, straight from what you typed. Enter does the first one.
static class Orders
{
    public class Order { public int Emoji; public string Glyph, Text, Kind; public Action Act; }

    public static List<Order> Read(string q, Action again = null)
    {
        var to = new List<Order>(); q = q.Trim(); if (q.StartsWith(";")) return Snippets.Read(q); string low = q.ToLowerInvariant(); Action<string, string, string, Action> add = (g, t, k, a) => to.Add(new Order { Glyph = g, Text = t, Kind = k, Act = a });
        to.AddRange(BigDays.Read(q, low)); to.AddRange(Words.Read(low, again)); to.AddRange(Zones.Say(low, again)); to.AddRange(Quick.Read(q, low)); to.AddRange(Answers.Say(q, low, again)); to.AddRange(Alarms.Say(q)); to.AddRange(Habits.Say(q)); to.AddRange(Agenda.Say(q)); to.AddRange(Money.Say(q)); to.AddRange(Moods.Say(low)); to.AddRange(DevTools.Say(q, low)); to.AddRange(Later.Say(q)); to.AddRange(Reckon.Say(q)); to.AddRange(Formula.Say(q)); to.AddRange(Elements.Say(q)); to.AddRange(Bills.Say(q)); to.AddRange(Moon.Say(q)); to.AddRange(Limits.Say(q)); to.AddRange(TypeSound.Say(q)); to.AddRange(Kanban.Say(q)); to.AddRange(Symbols.Say(q)); to.AddRange(Piano.Say(q)); to.AddRange(Haze.Say(q)); to.AddRange(NetRadio.Say(q)); to.AddRange(Podcasts.Say(q)); to.AddRange(Magazine.Say(q)); to.AddRange(Pulse.Say(q)); to.AddRange(Framer.Say(q)); to.AddRange(Expander.Say(q)); to.AddRange(Reader.Say(q)); to.AddRange(Trim.Say(q)); to.AddRange(Tiny.Say(q)); to.AddRange(Cite.Say(q)); to.AddRange(Remap.Say(q)); to.AddRange(Walls.Say(q)); to.AddRange(HoldUp.Say(q)); to.AddRange(LetterCam.Say(q)); to.AddRange(Recorder.Say(q)); to.AddRange(Tour.Say_(q)); to.AddRange(Sounds.Read(low)); to.AddRange(Cards.Say(low)); to.AddRange(Timetable.Say(low)); to.AddRange(SleepTimer.Say(low)); to.AddRange(ReadAloud.Say(low)); to.AddRange(Sketch.Say(low)); to.AddRange(VoiceNote.Say(low)); if (Outputs.Meant(low)) to.AddRange(Outputs.Read(low));
        double min; if (Minutes(low, out min)) { string who = Regex.Match(low, @"^([a-z][a-z ]*?)\s+\d").Groups[1].Value; if (Regex.IsMatch(who, "^(timer( for)?|in)$")) who = ""; bool other = FocusTimer.Active || Timers.All.Count > 0; add("\uE916", (other ? "Start another timer" : "Start a timer") + (other && who.Length > 0 ? ", " + who + "," : "") + " for " + Long(min), "Timer", () => { if (other) Timers.Add(who, min); else FocusTimer.StartTimer(min); }); }
        double r; if (Sum(low, out r)) { string s = r.ToString("0.##########", CultureInfo.InvariantCulture); add("\uE8EF", q + " = " + r.ToString("#,0.##########", CultureInfo.InvariantCulture), "Enter copies it", () => Copy(s)); }
        bool rates; string to_ = Units.Answer(q, out rates); if (!string.IsNullOrEmpty(to_)) add("\uE8AB", q + " = " + to_, "Enter copies it", () => Copy(to_));
        if (rates && again != null) Fetch(again);

        var m = Regex.Match(low, @"^(volume|vol|sound|brightness|bright)\s+(\d{1,3})\s*%?$"); int n;
        if (m.Success && int.TryParse(m.Groups[2].Value, out n) && n <= 100)
        {
            if (m.Groups[1].Value[0] == 'b') add("\uE706", "Set the brightness to " + n + "%", "Display", () => System.Threading.Tasks.Task.Run(() => Brightness.Set(n)));
            else add("\uE767", "Set the volume to " + n + "%", "Sound", () => Audio.Volume = n / 100.0);
        }
        m = Regex.Match(q, @"^(?:task|todo|remind me to|remind)\s+(.+)$", RegexOptions.IgnoreCase); if (m.Success) { string what = m.Groups[1].Value; var t = Today.Parse(what, DateTime.Now); add("\uE73E", "Add the task \u201C" + t.Text + "\u201D" + (t.At.HasValue ? " for " + t.At.Value.ToString("H:mm") : ""), "Tasks", () => { Today.Add(what); Osd.Show("\uE73E", "Task added", -1); }); }
        m = Regex.Match(q, @"^note\s+(.+)$", RegexOptions.IgnoreCase); if (m.Success) { string what = m.Groups[1].Value; add("\uE70B", "Write \u201C" + what + "\u201D in your notes", "Notes", () => { bool ok = Notes.Add(what); Osd.Show(ok ? "\uE70B" : "\uE783", ok ? "Noted" : "Could not save the note", -1); }); }

        if (low.Length >= 3) foreach (var s in Switches().Where(s => s.Kind.Split('|').Any(w => w.StartsWith(low))).Take(3)) add(s.Glyph, s.Text, "Switch", s.Act);
        if (low.Length >= 2) foreach (var w in Workspaces.All().Where(w => w.IndexOf(low, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(3)) { string name = w; add("\uE7C4", "Open the workspace " + name, "Workspace", () => Workspaces.Open(name)); }
        return to;
    }

    // Kind: what you might type for it
    static IEnumerable<Order> Switches()
    {
        Func<string, string, string, Action, Order> o = (g, t, words, a) => new Order { Glyph = g, Text = t, Kind = words, Act = a };
        yield return o("\uE708", "Dark mode", "dark mode|night mode", () => DarkMode.On = true); yield return o("\uE706", "Light mode", "light mode|day mode", () => DarkMode.On = false);
        yield return Audio.Muted ? o("\uE767", "Sound on", "unmute|sound on", () => Audio.Muted = false) : o("\uE74F", "Mute", "mute|silent|sound off", () => Audio.Muted = true);
        yield return o("\uE720", Mic.Muted ? "Microphone on" : "Microphone off", "microphone|mic", Mic.Toggle);
        yield return o("\uEC32", Awake.On ? "Let the screen sleep again" : "Keep the screen awake for an hour", "awake|keep awake|stay awake", () => Awake.Set(Awake.On ? -1 : 60));
        yield return o("\uE916", "Start a focus timer", "focus|pomodoro", FocusTimer.StartPomodoro); yield return o("\uE916", "Start the stopwatch", "stopwatch", FocusTimer.StartStopwatch); if (FocusTimer.Mode == FocusTimer.Kind.Stopwatch && FocusTimer.Running) yield return o("\uE7C1", "Take a lap", "lap", FocusTimer.Lap); if (FocusTimer.Active) yield return o("\uE711", "Stop the timer", "stop timer|cancel timer", FocusTimer.Reset);
        yield return o("\uE768", "Play or pause", "play|pause", Media.PlayPause); yield return o("\uE893", "Next song", "next song|skip", Media.Next);
        yield return Private.On ? o("\uE7B3", "Show G-Notch in screen shares", "show in sharing|private notch", () => Private.On = false) : o("\uED1A", "Hide G-Notch from screen shares", "hide from sharing|private notch", () => Private.On = true);
        yield return o("\uECC6", "Ruler", "ruler|measure", () => Lens.Open(true)); yield return o("\uE8A3", "Magnifier", "magnifier|magnify|loupe|zoom in", () => Lens.Open(false)); yield return o("\uE765", "Clean the keyboard", "clean keyboard|lock keyboard|keyboard lock", KeyClean.Toggle); yield return o("\uE95E", "Breathe", "breathe|breathing|relax", () => App.Open(new BreathPanel())); yield return o("\uE720", "Type by voice", "dictate|voice typing|type by voice", () => Native.PressKeys(0x5B, 0x48)); yield return o("\uE706", Evening.Mode > 0 ? "Evening light, " + Evening.State.ToLower() : "Evening light", "evening light|night light|warm light|blue light|dim", () => App.Open(new EveningPanel())); yield return o("\uE765", "Shortcuts worth knowing", "shortcuts|keys|hotkeys|cheat sheet", () => App.Open(new KeyGuide())); yield return o("\uE9C8", "Let it snow", "snow|let it snow|christmas", () => Party.Show_(true, null)); yield return o("\uE735", "Fireworks", "fireworks|celebrate|party", () => Party.Show_(false, null)); yield return o("\uEC0A", "Your focus garden", "garden|forest|trees", () => App.Open(new GardenPanel())); yield return o("\uE787", "A year of focus", "focus year|my year|year of focus", () => App.Open(new FocusYear())); yield return o("\uE8B0", "Find the cursor", "cursor|find cursor|where is my mouse", FindCursor.Show_); yield return o("\uE924", "Take a screenshot", "screenshot|snip|pin a screenshot", () => AppId.Launch("ms-screenclip:")); yield return o("\uE82F", "Discover what G-Notch can do", "discover|help|features|what can you do|tips", () => App.Open(new DiscoverPanel())); yield return o("\uE8B7", "Tidy Downloads", "tidy|tidy downloads|clean downloads|organize downloads", () => App.Open(new TidyPanel(Native.Downloads))); yield return o("\uE8C8", "Find duplicate files", "duplicates|duplicate files|find duplicates", () => App.Open(new TwinsPanel())); yield return o("\uE7B3", "Your sites", "sites|site watch|uptime of sites|servers", () => App.Open(new SitesPanel())); yield return o("\uE9A1", "Ring of apps and tools", "ring|launcher|favourites", () => { var rt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) }; rt.Tick += (s, e) => { rt.Stop(); Ring.Toggle(); }; rt.Start(); }); yield return o("\uE9D5", "Attendance", "attendance|classes missed", () => App.Open(new AttendancePanel())); yield return o("\uE7FC", "Germu runs", "game|games|play germu|germu runs|run", () => App.Open(new RunPanel())); yield return o("\uE897", "Trivia", "trivia|quiz me|questions", () => App.Open(new TriviaPanel())); yield return o("\uE8FF", "Glance at a file", "glance|quick look|quicklook|preview a file|peek", () => Osd.Show("\uE8FF", "Pick a file in Explorer, then press Space", -1)); yield return o("\uE909", "Day and night map", "day and night|daylight|day map|world map|map", () => App.Open(new DayMapPanel())); yield return o("\uE80A", "Sudoku", "sudoku|puzzle", () => App.Open(new SudokuPanel())); yield return o("\uE8D2", "Five letters, the word of today", "five letters|wordle|word game|guess the word", () => App.Open(new FiveWordPanel())); yield return o("\uF0E2", "2048", "2048|game 2048", () => App.Open(new MeltPanel())); yield return o("\uE92E", "Typing test", "typing test|typing speed|wpm", () => App.Open(new TypingPanel())); yield return o("\uEC4F", "Metronome", "metronome|bpm|tempo", () => App.Open(new MetronomePanel())); yield return o("\uEDA2", "What takes the space", "disk space|storage|what takes space", () => App.Open(new SpacePanel())); yield return o("\uE83F", "Battery", "battery|battery health", () => App.Open(new BatteryPanel())); yield return o("\uEC4A", "Speed test", "speed test|internet speed", () => App.Open(new SpeedPanel(true))); yield return o("\uE72E", "Lock the PC", "lock", SessionCmd.Lock); yield return o("\uE7F4", "Show desktop", "desktop|show desktop", WinTools.Desktop); yield return o("\uE9D9", "Task Manager", "task manager|processes", WinTools.TaskManager);
        yield return o("\uEB42", "One glass of water", "water|glass", () => { Today.Water++; Osd.Show("\uEB42", Today.Water + (Today.Water == 1 ? " glass" : " glasses") + " today", -1); });
        yield return o("\uE7C3", "News", "news|headlines|on this day", () => App.Open(new NewsPanel())); yield return o("\uE706", "Your morning", "morning|good morning|briefing", () => App.Open(new MorningPanel())); yield return o("\uE708", "Your day so far", "recap|my day|today", () => App.Open(new RecapPanel())); yield return o("\uE9D2", "Your week", "week|my week", () => App.Open(new WeekPanel())); yield return o("\uE8B9", "Song card", "song card|share song", SongCard.Open); yield return o("\uE8D6", "Your month in music", "my music|month in music|top songs", () => App.Open(new MusicPanel())); yield return o("\uE8B8", "Mirror", "mirror|camera", () => App.Open(new MirrorPanel())); yield return o("\uE7C4", "Workspaces", "workspaces|save windows", () => App.Open(new WorkspacePanel()));
    }

    static void Copy(string s) { try { Clipboard.SetText(s); Osd.Show("\uE8C8", "Copied " + s, -1); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy, try again", -1); } }
    static bool fetching;
    static async void Fetch(Action again) { if (fetching) return; fetching = true; try { await Units.Fetch(); again(); } catch (Exception e) { App.Log("rates: " + e.Message); } finally { fetching = false; } }

    // "tea 5 min", "timer 10", "90 sec", "1.5 h timer"
    internal static bool Minutes(string s, out double min)
    {
        min = 0; var m = Regex.Match(s, @"^(?:([a-z][a-z ]*?)\s+)?(\d+(?:\.\d+)?)\s*(s|sec|secs|seconds?|m|min|mins|minutes?|h|hr|hrs|hours?)?(\s+timer)?$"); if (!m.Success) return false;
        string word = m.Groups[1].Value, u = m.Groups[3].Value; bool said = word == "timer" || word.EndsWith(" timer") || word == "timer for" || word == "in" || m.Groups[4].Success;
        if (!said && (u.Length < 2 || word.Contains("volume") || word.Contains("bright") || word.Contains("music"))) return false;   // "5 m" is metres, and "volume 5" no timer at all
        double v = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); min = u.StartsWith("s") ? v / 60 : u.StartsWith("h") ? v * 60 : v; return min > 0 && min <= 24 * 60;
    }
    internal static string Long(double min) { var t = TimeSpan.FromMinutes(min); var p = new List<string>(); int h = (int)t.TotalHours; if (h > 0) p.Add(h + " h"); if (t.Minutes > 0) p.Add(t.Minutes + " min"); if (t.Seconds > 0) p.Add(t.Seconds + " s"); return string.Join(" ", p); }

    // + - * / ^ ( ) and percentages the way a pocket calculator takes them: 850 + 20% is 1020, 20% of 850 is 170
    internal static bool Sum(string s, out double r)
    {
        r = 0; s = Regex.Replace(s.TrimEnd('=', ' '), @"%\s*of\s+", "%*").Replace("\u00D7", "*").Replace("\u00F7", "/").Replace("\u2212", "-"); s = Regex.Replace(s, @"(?<=[\d)%\s])x(?=[\d(\s])", "*"); s = Regex.Replace(s, @"(?<=\d),(?=\d{3})", ""); s = Regex.Replace(s, @"\s+", " ").Trim();
        if (s.Length == 0 || s.Length > 200 || !Regex.IsMatch(s, @"^[\d.+\-*/^()% ]+$") || Regex.IsMatch(s, @"[\d.] [\d.]") || !Regex.IsMatch(s, @"[\d)%] ?[+\-*/^]")) return false;
        try { s = s.Replace(" ", ""); int i = 0; bool pc; r = Add_(s, ref i, out pc); return i == s.Length && !double.IsNaN(r) && !double.IsInfinity(r); } catch (FormatException) { return false; }
    }
    static double Add_(string s, ref int i, out bool pc)
    {
        double a = Times(s, ref i, out pc);
        while (i < s.Length && (s[i] == '+' || s[i] == '-')) { bool minus = s[i++] == '-', p; double b = Times(s, ref i, out p); if (p) b *= a; a = minus ? a - b : a + b; pc = false; }
        return a;
    }
    static double Times(string s, ref int i, out bool pc)
    {
        double a = Power(s, ref i, out pc);
        while (i < s.Length && (s[i] == '*' || s[i] == '/')) { bool by = s[i++] == '/', p; double b = Power(s, ref i, out p); a = by ? a / b : a * b; pc = false; }
        return a;
    }
    static double Power(string s, ref int i, out bool pc)
    {
        pc = false; if (i < s.Length && (s[i] == '-' || s[i] == '+')) { bool minus = s[i++] == '-'; double v = Power(s, ref i, out pc); return minus ? -v : v; }
        double a; if (i < s.Length && s[i] == '(') { i++; bool p; a = Add_(s, ref i, out p); if (i >= s.Length || s[i++] != ')') throw new FormatException(); }
        else { int from = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; a = double.Parse(s.Substring(from, i - from), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture); }
        if (i < s.Length && s[i] == '^') { i++; bool p; a = Math.Pow(a, Power(s, ref i, out p)); }
        if (i < s.Length && s[i] == '%') { i++; a /= 100; pc = true; }
        return a;
    }
}

// Your day on one card. The songs of today are counted here; everything else is counted elsewhere already. All of it stays on this PC.
static class Recap
{
    const int Hour = 21; static readonly string File_ = Path.Combine(Settings.DataDir, "songs.txt"); static readonly Dictionary<string, int> songs = new Dictionary<string, int>(); static string day = "", now = ""; static DateTime since;
    static readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
    public static void Start()
    {
        day = ScreenTime.Key(DateTime.Today);
        if (File.Exists(File_)) { var l = File.ReadAllLines(File_); if (l.Length > 0 && l[0] == day) foreach (var x in l.Skip(1)) { var p = x.Split('\t'); int n; if (p.Length == 2 && int.TryParse(p[1], out n)) songs[p[0]] = n; } }
        t.Tick += (s, e) => Look(DateTime.Now); t.Start();
    }
    // a song counts once it has played for half a minute
    internal static void Look(DateTime at)
    {
        MyMusic.Heard(); MorningPanel.Look(at); BigDays.Look(at); Planner.Look(at); Air.Look(at); string today = ScreenTime.Key(at); if (today != day) { day = today; songs.Clear(); }
        string is_ = Media.HasSession && Media.Playing && Media.Artist.Length > 0 ? (Media.Title + " \u2013 " + Media.Artist).Replace("\t", " ") : ""; if (is_ != now) { now = is_; since = at; }
        else if (now.Length > 0 && since != DateTime.MaxValue && (at - since).TotalSeconds >= 30) { since = DateTime.MaxValue; int n; songs.TryGetValue(now, out n); songs[now] = n + 1; try { Settings.Write(File_, new[] { day }.Concat(songs.Select(x => x.Key + "\t" + x.Value))); } catch (IOException e) { App.Log("songs: " + e.Message); } }
        if (at.Hour < Hour || !Settings.Enabled || !Settings.Bool("recap.on", true) || Settings.Get("recap.last", "") == today || Native.IdleSeconds() > 60 || Native.ForegroundIsFullscreen()) return;
        Settings.Set("recap.last", today); if (Week.Card(at)) return; string says = Says(); if (says.Length > 0) Notify.Own("germu.recap", "Your " + at.ToString("dddd"), says, Tuple.Create<string, Action>("Open", () => App.Open(new RecapPanel())));
    }
    static string Says()
    {
        var p = new List<string>(); int s = ScreenTime.Day(DateTime.Today).Values.Sum(), done, all; Tasks(out done, out all); Diary.Day today; string focus = Diary.All.TryGetValue(ScreenTime.Key(DateTime.Today), out today) ? Subjects.Says(today) : ""; if (focus.Length > 0) p.Add(focus);
        if (s >= 60) p.Add(ScreenTime.Says(s) + " on screen"); if (Songs > 0) p.Add(Songs + (Songs == 1 ? " song" : " songs")); if (done > 0) p.Add(done + (done == 1 ? " task done" : " tasks done")); if (Today.Water > 0) p.Add(Today.Water + (Today.Water == 1 ? " glass of water" : " glasses of water"));
        return string.Join(", ", p.Take(3));
    }
    public static int Songs { get { return songs.Values.Sum(); } }
    public static KeyValuePair<string, int> Most { get { return songs.OrderByDescending(x => x.Value).FirstOrDefault(); } }
    public static void Tasks(out int done, out int all) { var r = Routines.All.Where(i => i.Every == 0 && i.Today(DateTime.Now)).ToList(); var l = Planner.Now.ToList(); done = l.Count(x => x.Done) + r.Count(i => i.Ticked); all = l.Count + r.Count; }
}

class RecapPanel : DropPanel
{
    public RecapPanel() : base(400)
    {
        Body.Children.Add(Kit.Title("Your day")); Body.Children.Add(UI.Text(DateTime.Now.ToString("dddd"), 30, UI.White, FontWeights.Light)); var d = UI.Text(DateTime.Now.ToString("d MMMM"), 12.5, UI.Grey, FontWeights.Normal); d.Margin = new Thickness(0, 0, 0, 14); Body.Children.Add(d);
        var apps = ScreenTime.Day(DateTime.Today); int done, all; Recap.Tasks(out done, out all); int glasses = Today.Water;
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -8, 4) };
        g.Children.Add(Cell("\uE7F4", ScreenTime.On ? ScreenTime.Says(apps.Values.Sum()) : "Off", "on screen")); g.Children.Add(Cell("\uE8D6", Recap.Songs.ToString(), Recap.Songs == 1 ? "song played" : "songs played"));
        g.Children.Add(Cell("\uE73E", all == 0 ? "None" : done + " of " + all, all == 0 ? "no tasks today" : "tasks done")); g.Children.Add(Cell("\uEB42", glasses.ToString(), glasses == 1 ? "glass of water" : "glasses of water")); Body.Children.Add(g); var treats = Bond.Row(); if (treats != null) Body.Children.Add(treats);
        var top = apps.OrderByDescending(a => a.Value).Where(a => a.Value >= 60).Take(3).ToList();
        foreach (var a in top)
        {
            var line = new DockPanel { Margin = new Thickness(2, 6, 2, 4) }; var v = UI.Text(ScreenTime.Says(a.Value), 12, UI.Grey, FontWeights.Normal); DockPanel.SetDock(v, Dock.Right); line.Children.Add(v); line.Children.Add(UI.Text(a.Key, 13, UI.White, FontWeights.SemiBold)); Body.Children.Add(line);
            Body.Children.Add(new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 0, 0, 4), Width = Math.Max(5, 346.0 * a.Value / top[0].Value) });
        }
        Diary.Day day; string focus = Diary.All.TryGetValue(ScreenTime.Key(DateTime.Today), out day) ? Subjects.Says(day) : ""; if (focus.Length > 0) { var f = UI.Text("Most of your focus: " + focus, 12.5, UI.White, FontWeights.Normal); f.Margin = new Thickness(2, 8, 2, 0); Body.Children.Add(f); }
        if (Recap.Songs > 0) { var m = Recap.Most; var s = UI.Text((m.Value > 1 ? "Most played, " + m.Value + " times: " : "You heard ") + m.Key, 12.5, UI.Grey, FontWeights.Normal); s.TextWrapping = TextWrapping.Wrap; s.Margin = new Thickness(2, 8, 2, 0); Body.Children.Add(s); }
        var foot = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; foot.Children.Add(Kit.Pill("Your week", () => App.Open(new WeekPanel()))); foot.Children.Add(Kit.Pill("How was it?", () => App.Open(new MoodPanel()))); foot.Children.Add(Kit.Pill("Your music", () => App.Open(new MusicPanel()))); Body.Children.Add(foot);
        if (!ScreenTime.On) { var on = Kit.Pill("Count screen time", () => { Settings.Set("screentime.on", true); Close(); }); on.ToolTip = "Which app is in front, kept on this PC for two weeks"; foot.Children.Add(on); }
    }
    internal static UIElement Cell(string glyph, string big, string small)
    {
        var g = UI.Glyph(glyph, 16, UI.Accent); g.HorizontalAlignment = HorizontalAlignment.Left; var b = UI.Text(big, 20, UI.White, FontWeights.SemiBold); b.Margin = new Thickness(0, 8, 0, 0);
        return new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 8, 8), Child = new StackPanel { Children = { g, b, UI.Text(small, 11.5, UI.Grey, FontWeights.Normal) } } };
    }
}
