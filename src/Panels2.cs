using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Which tiles you open most: only how often, by name, in the settings file.
static class Often
{
    public static void Count(string name) { Settings.Set("tools.used", After(Settings.Get("tools.used", ""), name)); }
    // old habits fade: at a hundred opens every number is halved
    internal static string After(string kept, string name) { var d = Limits.Read(kept); int n; d.TryGetValue(name, out n); d[name] = n + 1; if (d.Values.Sum() >= 100) d = d.Where(p => p.Value > 1).ToDictionary(p => p.Key, p => p.Value / 2, StringComparer.OrdinalIgnoreCase); return Limits.Write(d); }
    internal static List<string> Top(string kept, int most, Func<string, bool> there) { var l = Limits.Read(kept).Where(p => p.Value >= 3 && there(p.Key)).OrderByDescending(p => p.Value).Take(most).Select(p => p.Key).ToList(); return l.Count < most ? new List<string>() : l; }   // a full row, or none
}

static class Kit
{
    public static TextBlock Title(string s) { var t = UI.Text(s, 13, UI.Accent, FontWeights.SemiBold); t.Margin = new Thickness(2, 0, 0, 10); return t; }

    public static Border Pill(string text, Action click)
    {
        var t = UI.Text(text, 12, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(12, 6, 12, 6);
        var b = UI.Clickable(t, 14, click, null); b.Background = UI.Tile; b.Margin = new Thickness(0, 0, 6, 6);
        return b;
    }

    public static TextBox Input(string hint)
    {
        var box = new TextBox { Background = UI.Tile, Foreground = UI.White, CaretBrush = UI.White, BorderThickness = new Thickness(0), Padding = new Thickness(10, 7, 10, 7), FontFamily = UI.Font, FontSize = 13, ToolTip = hint }; System.Windows.Automation.AutomationProperties.SetName(box, hint);
        // the hint lies in the empty field, as a picture of itself behind the text
        Brush mine = box.Background; Action paint = () =>
        {
            if (box.Background != mine) return;   // whoever made it wanted another look, like the notes
            if (box.Text.Length > 0 || box.ActualWidth < 1) { mine = box.Background = UI.Tile; return; } var t = UI.Text(hint, 13, UI.Grey, FontWeights.Normal); t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(12, box.AcceptsReturn ? 7 : 0, 8, 0); t.VerticalAlignment = box.AcceptsReturn ? VerticalAlignment.Top : VerticalAlignment.Center;
            mine = box.Background = new VisualBrush(new Border { Width = box.ActualWidth, Height = box.ActualHeight, Background = UI.Tile, Child = t }) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        };
        box.TextChanged += (s, e) => paint(); box.SizeChanged += (s, e) => paint();
        return box;
    }

    // Small round tile with an icon, label and live state, for Control Center rows.
    public static Border Action(string glyph, string label, Func<string> state, Action click)
    {
        var circle = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = UI.Tile, Child = UI.Glyph(glyph, 15, UI.White) };
        var st = UI.Text(state(), 11, UI.Grey, FontWeights.Normal);
        var names = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(UI.Text(label, 13, UI.White, FontWeights.SemiBold)); names.Children.Add(st);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) }; row.Children.Add(circle); row.Children.Add(names);
        var tile = UI.Clickable(row, 18, () => { Often.Count(label); click(); st.Text = state(); }, null);
        tile.Background = UI.Tile; tile.Margin = new Thickness(0, 0, 8, 8); tile.Tag = label;
        return tile;
    }
}

class ShelfPanel : DropPanel
{
    readonly WrapPanel grid = new WrapPanel();
    public ShelfPanel() : base(400)
    {
        var head = new DockPanel();
        var clear = Kit.Pill("Clear", () => { Shelf.Clear(); Fill(); }); DockPanel.SetDock(clear, Dock.Right); head.Children.Add(clear);
        if (Shelf.Items.Count > 1) { var all = Kit.Pill("All together", () => { double x = Left + Width - 130, y = Top + 58; Close(); FileTools.Menu(x, y); }); DockPanel.SetDock(all, Dock.Right); head.Children.Add(all); }
        head.Children.Add(Kit.Title("Shelf"));
        Body.Children.Add(head);
        Body.Children.Add(grid);
        AllowDrop = true;
        Drop += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { Shelf.Add((string[])e.Data.GetData(DataFormats.FileDrop)); Fill(); } };
        Fill();
    }

    void Fill()
    {
        grid.Children.Clear();
        if (Shelf.Items.Count == 0) { grid.Children.Add(UI.Text("Drop files on the notch (or here). Drag them out into any app. Files stay where they are.", 12, UI.Grey, FontWeights.Normal)); return; }
        foreach (var p in Shelf.Items)
        {
            grid.Children.Add(Cell(p, 44, 84, UI.White, Fill));
        }
    }
    // one file: drag it out, double-click to open it, right-click for its menu (Nook's tray uses it too)
    internal static FrameworkElement Cell(string path, double size, double width, Brush ink, Action gone)
    {
        var cell = new StackPanel { Width = width, Margin = size < 40 ? new Thickness(0, 2, 0, 2) : new Thickness(0, 0, 6, 8), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = path + "\nDrag out · double-click to open · right-click for zip, convert and more" };
        cell.Children.Add(new Image { Source = ShellIcon.Get(path), Width = size, Height = size });
        var n = UI.Text(System.IO.Path.GetFileName(path), size < 40 ? 9.5 : 11, ink, FontWeights.Normal); n.HorizontalAlignment = HorizontalAlignment.Center; n.MaxWidth = width - 4;
        cell.Children.Add(n);
        Point start = new Point();
        cell.MouseLeftButtonDown += (s, e) => { start = e.GetPosition(cell); if (e.ClickCount == 2) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); };
        cell.MouseMove += (s, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(cell) - start).Length < 6) return;
            DragDrop.DoDragDrop(cell, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy | DragDropEffects.Move);
        };
        cell.MouseRightButtonUp += (s, e) => { e.Handled = true; ShelfWork.Menu(path, gone); };
        return cell;
    }
}

class FocusPanel : DropPanel
{
    readonly FocusRing ring = new FocusRing { Margin = new Thickness(0, 10, 0, 6) }; internal readonly WrapPanel Chips; readonly TextBlock sub = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    readonly Border playPause, lap; readonly StackPanel laps = new StackPanel(); int lapsShown;

    public FocusPanel() : base(360)
    {
        Body.Children.Add(Kit.Title("Focus"));
        var modes = new WrapPanel();
        modes.Children.Add(Kit.Pill("Pomodoro " + Settings.PomodoroWork + "/" + Settings.PomodoroBreak, FocusTimer.StartPomodoro));
        modes.Children.Add(Kit.Pill("Stopwatch", FocusTimer.StartStopwatch));
        foreach (var m in new[] { 1, 5, 10, 15, 30, 60 }) { int min = m; modes.Children.Add(Kit.Pill(min + " min", () => FocusTimer.StartTimer(min))); }
        Body.Children.Add(modes);
        Chips = (WrapPanel)Subjects.Row(ring); Body.Children.Add(Chips); sub.HorizontalAlignment = HorizontalAlignment.Center;
        Body.Children.Add(ring); Body.Children.Add(sub);
        var ctl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        playPause = UI.IconButton("\uE769", 16, () => { if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); }, "Pause / resume");
        ctl.Children.Add(playPause);
        ctl.Children.Add(UI.IconButton("\uE72C", 16, FocusTimer.Reset, "Reset")); lap = UI.IconButton("\uE7C1", 16, FocusTimer.Lap, "Lap"); ctl.Children.Add(lap);
        Body.Children.Add(ctl); var others = Timers.Rows(this); others.Margin = new Thickness(0, 8, 0, 0); Body.Children.Add(others); Body.Children.Add(new ScrollViewer { Content = laps, MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); Body.Children.Add(Sounds.Row(this));
        FocusTimer.Changed += Paint; Closed += (s, e) => FocusTimer.Changed -= Paint;
        Paint();
    }

    void Paint()
    {
        ring.Big.Text = FocusTimer.Active ? FocusTimer.Label() : "0:00"; ring.At(FocusTimer.Active ? FocusTimer.Fraction : 0);
        sub.Text = !FocusTimer.Active ? "Pick a mode above" : FocusTimer.Mode == FocusTimer.Kind.Pomodoro ? (FocusTimer.OnBreak ? "Break" : "Focus") + " · " + FocusTimer.Rounds + " rounds done" : FocusTimer.Mode.ToString();
        ((TextBlock)((Grid)playPause.Child).Children[0]).Text = FocusTimer.Running ? "\uE769" : "\uE768";
        lap.Visibility = FocusTimer.Mode == FocusTimer.Kind.Stopwatch && FocusTimer.Running ? Visibility.Visible : Visibility.Collapsed; var l = FocusTimer.Laps; if (l.Count == lapsShown) return; if (l.Count < lapsShown) { laps.Children.Clear(); lapsShown = 0; }
        for (; lapsShown < l.Count; lapsShown++)
        {
            int n = lapsShown; var took = l[n] - (n > 0 ? l[n - 1] : TimeSpan.Zero); var d = new DockPanel { Margin = new Thickness(12, 7, 12, 7) }; var all = UI.Text(FocusTimer.Exact(l[n]), 12.5, UI.Grey, FontWeights.Normal); DockPanel.SetDock(all, Dock.Right); d.Children.Add(all); var no = UI.Text("Lap " + (n + 1), 12.5, UI.Grey, FontWeights.Normal); no.Width = 62; d.Children.Add(no); d.Children.Add(UI.Text(FocusTimer.Exact(took), 13.5, UI.White, FontWeights.SemiBold));
            var row = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 0, 5), Child = d }; laps.Children.Insert(0, row); if (Motions.Any) Mat.Pop(row, 0);
        }
    }
}

class TodayPanel : DropPanel
{
    readonly StackPanel tasks = new StackPanel();
    readonly TextBlock waterText = UI.Text("", 13, UI.White, FontWeights.SemiBold);
    readonly Border waterFill = new Border { Background = UI.Accent, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Height = 8 };

    internal readonly NotesView NotesPart = new NotesView();

    public TodayPanel() : base(420)
    {
        Body.Children.Add(Kit.Title("Tasks and reminders"));
        var add = Kit.Input("A task, optionally with a time: \"Call mom 18:30\". Enter to add.");
        add.KeyDown += (s, e) => { if (e.Key == Key.Enter && add.Text.Trim().Length > 0) { Today.Add(add.Text); add.Text = ""; FillTasks(); } };
        var hint = UI.Text("Type a task and press Enter. Add a time (18:30) for a reminder.", 11.5, UI.Grey, FontWeights.Normal); hint.Margin = new Thickness(2, 0, 0, 6);
        Body.Children.Add(hint);
        Body.Children.Add(add);
        if (BigDays.Line.Length > 0) { var big = UI.Text(BigDays.Line, 12.5, UI.Accent, FontWeights.SemiBold); big.Margin = new Thickness(2, 10, 0, 0); Body.Children.Add(big); }
        tasks.Margin = new Thickness(0, 8, 0, 10);
        Body.Children.Add(new ScrollViewer { Content = tasks, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        FillTasks();

        Body.Children.Add(NotesPart);

        var w = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(UI.IconButton("\uE738", 11, () => { Today.Water--; PaintWater(); }, "One less"));
        btns.Children.Add(UI.IconButton("\uE710", 11, () => { Today.Water++; PaintWater(); }, "One more glass"));
        DockPanel.SetDock(btns, Dock.Right); w.Children.Add(btns);
        var wl = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        wl.Children.Add(waterText);
        var track = new Grid { Margin = new Thickness(0, 6, 10, 0) }; track.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(4), Height = 8 }); track.Children.Add(waterFill);
        track.SizeChanged += (s, e) => PaintWater();
        wl.Children.Add(track); w.Children.Add(wl);
        Body.Children.Add(w);
        PaintWater();
    }

    void PaintWater()
    {
        int n = Today.Water; double goal = Settings.WaterGoal;
        waterText.Text = "Water · " + n + " of " + goal + " glasses";
        var track = waterFill.Parent as Grid;
        if (track != null) waterFill.Width = Math.Min(1, n / goal) * track.ActualWidth;
    }

    internal static DockPanel TaskRow(string text, bool done, Action tick, Action delete)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (delete != null) { var del = UI.IconButton("\uE711", 9, delete, "Delete"); DockPanel.SetDock(del, Dock.Right); row.Children.Add(del); }
        var box = new Tap { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderBrush = UI.Grey, BorderThickness = new Thickness(1.5), Background = done ? (Brush)UI.Accent : Brushes.Transparent, Margin = new Thickness(2, 0, 10, 0), Cursor = Cursors.Hand };
        box.MouseLeftButtonUp += (s, e) => tick(); box.Hands.Press = tick; box.Hands.On = () => done; box.Hands.Give(box, 9, UI.Accent); System.Windows.Automation.AutomationProperties.SetName(box, text);
        DockPanel.SetDock(box, Dock.Left); row.Children.Add(box);
        var txt = UI.Text(text, 13, done ? UI.Grey : UI.White, FontWeights.Normal); if (done) txt.TextDecorations = TextDecorations.Strikethrough;
        row.Children.Add(txt); return row;
    }

    void FillTasks()
    {
        tasks.Children.Clear();
        foreach (var r in Routines.All.Where(r => r.Every == 0 && r.Today(DateTime.Now)).OrderBy(r => r.Ticked).ThenBy(r => r.At))   // your daily tasks, fresh every day
        {
            var daily = r; tasks.Children.Add(TaskRow(r.Text + "   " + Routines.Time(r.At), r.Ticked, () => { Routines.Tick(daily, !daily.Ticked); FillTasks(); }, null));
        }
        foreach (var t in Planner.Now.OrderBy(t => t.Done).ThenBy(t => t.At ?? DateTime.MaxValue).ToList())
        {
            var task = t;
            var row = TaskRow(t.Text + (t.For != null ? "   " + Planner.Name(t) : t.At.HasValue ? "   " + (t.At.Value.Date == DateTime.Today ? "" : t.At.Value.ToString("ddd ")) + t.At.Value.ToString("HH:mm") : ""), t.Done,
                () => { task.Done = !task.Done; Today.Save(); FillTasks(); }, () => { Today.Tasks.Remove(task); Today.Save(); FillTasks(); });
            tasks.Children.Add(row);
        }
        if (tasks.Children.Count == 0) tasks.Children.Add(UI.Text("Nothing yet", 12, UI.Grey, FontWeights.Normal));
    }
}

class ToolsPanel : DropPanel
{
    readonly NetSpeed net = new NetSpeed(); readonly TextBlock down = UI.Text("", 22, UI.White, FontWeights.Light), sent = UI.Text("", 22, UI.White, FontWeights.Light);
    readonly TextBlock cpu = UI.Text("", 22, UI.White, FontWeights.Light), ram = UI.Text("", 22, UI.White, FontWeights.Light);
    readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    static PerformanceCounter cpuCounter; static bool counting;   // Windows takes a second to start this counter, so that happens beside the panel, once

    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint dwLength, dwMemoryLoad; public ulong a, b, c, d, e, f, g; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);

    readonly TextBox find; readonly List<Border> tiles; readonly StackPanel sorted = new StackPanel();
    internal static readonly string[][] Groups = { new[] { "Your day", "Alarms", "Calendar", "Habits", "Big days", "Morning", "Your day", "Spending", "Bills", "Mood diary", "Reading list", "News", "Page of the day", "Day and night", "The moon" }, new[] { "Study", "Board", "Timetable", "Attendance", "Quiz cards", "Garden", "Graphs", "Periodic table", "Symbols", "Speed reader", "References", "Typing test" }, new[] { "Screen", "Wallpapers", "Screenshot", "Frame a picture", "Record video", "Record GIF", "Trim a video", "Stop recording", "Draw", "Read text", "Color picker", "What colour is it?", "Letters mirror", "Ruler", "Magnifier", "Mirror", "Teleprompter", "Haze", "Standby" }, new[] { "Text and sound", "Search", "Emoji", "Text expander", "Convert", "Voice note", "Stop the note", "Read aloud", "Radio", "Podcasts", "App volume", "Metronome" }, new[] { "A short break", "Germu runs", "Typing sounds", "Piano", "Sudoku", "Five letters", "2048", "Trivia", "Breathe" } };   // a name, then its tools; the rest goes under This PC
    bool Fits(Border t) { return ((string)t.Tag).IndexOf(find.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0; }
    void Sort()
    {
        foreach (var old in sorted.Children.OfType<UniformGrid>()) old.Children.Clear(); sorted.Children.Clear(); bool all = find.Text.Trim().Length == 0; var left = tiles.Where(t => all || Fits(t)).ToList();
        Action<string, List<Border>> put = (name, l) => { if (l.Count == 0) return; if (all) { var h = UI.Text(name, 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(6, 6, 0, 7); sorted.Children.Add(h); } var grid = new UniformGrid { Columns = 3 }; foreach (var t in l) grid.Children.Add(t); sorted.Children.Add(grid); };
        if (!all) { put("", left); if (left.Count == 0) { var none = UI.Text("No tool with this name", 13, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(6, 6, 0, 12); sorted.Children.Add(none); } return; }
        var top = Often.Top(Settings.Get("tools.used", ""), 3, n => left.Any(t => (string)t.Tag == n)); put("You use these most", left.Where(t => top.Contains((string)t.Tag)).OrderBy(t => top.IndexOf((string)t.Tag)).ToList()); left.RemoveAll(t => top.Contains((string)t.Tag)); foreach (var g in Groups) { var mine = left.Where(t => g.Skip(1).Contains((string)t.Tag)).OrderBy(t => Array.IndexOf(g, (string)t.Tag, 1)).ToList(); put(g[0], mine); left = left.Except(mine).ToList(); } put("This PC", left);
    }

    public ToolsPanel() : base(570)
    {
        ConfigWindow.ThinBars(this); var top_ = new DockPanel(); var all_ = Kit.Pill("Discover", () => App.Open(new DiscoverPanel())); all_.Margin = new Thickness(0, -3, 8, 8); all_.ToolTip = "Everything G-Notch can do"; DockPanel.SetDock(all_, Dock.Right); top_.Children.Add(all_); top_.Children.Add(Kit.Title("Tools")); Body.Children.Add(top_); find = Kit.Input("Find a tool"); find.Margin = new Thickness(0, 0, 8, 10); Body.Children.Add(find);
        var g = new UniformGrid { Columns = 3 };
        g.Children.Add(Kit.Action("\uEF3C", "Color picker", () => "Screen or camera", () => { Close(); App.Open(new ColourPanel(null)); }));
        g.Children.Add(Kit.Action("\uE722", "Letters mirror", () => "Your camera in ASCII", () => { Close(); LetterCam.Start(); }));
        g.Children.Add(Kit.Action("\uE790", "What colour is it?", () => "Hold it to the camera", () => { Close(); HoldUp.Start(); }));
        g.Children.Add(Kit.Action("\uE721", "Search", () => "Ctrl+Alt+F", () => { Close(); App.Open(new SearchPanel()); }));
        g.Children.Add(Kit.Action("\uE924", "Screenshot", () => "Snip an area", () => { Close(); Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); }));
        g.Children.Add(Kit.Action("\uE714", Recorder.On ? "Stop recording" : "Record video", () => "MP4, your screen", () => { Close(); Recorder.Begin(false); }));
        g.Children.Add(Kit.Action("\uE8B9", Recorder.On ? "Stop recording" : "Record GIF", () => "Up to a minute", () => { Close(); Recorder.Begin(true); }));
        g.Children.Add(Kit.Action("\uE720", VoiceNote.On ? "Stop the note" : "Voice note", () => VoiceNote.On ? VoiceNote.Clock(VoiceNote.Length) : "From the microphone", () => { Close(); VoiceNote.Toggle(); }));
        g.Children.Add(Kit.Action("\uE8D2", "Read text", () => "Copy or translate it", () => { Close(); ReadText.Pick(); }));
        g.Children.Add(Kit.Action("\uE767", "Read aloud", () => ReadAloud.On ? "Reading, stop it" : "What you copied", () => { Close(); ReadAloud.Toggle(); }));
        g.Children.Add(Kit.Action("\uE70F", "Draw", () => "On the screen", () => { Close(); Sketch.Toggle(); }));
        g.Children.Add(Kit.Action("\uECC6", "Ruler", () => "Measure the screen", () => { Close(); Lens.Open(true); }));
        g.Children.Add(Kit.Action("\uE8A3", "Magnifier", () => "Look closely", () => { Close(); Lens.Open(false); }));
        g.Children.Add(Kit.Action("\uE765", "Clean keyboard", () => "Keys do nothing", () => { Close(); KeyClean.Toggle(); }));
        g.Children.Add(Kit.Action("\uE95E", "Breathe", () => "A calm minute", () => { Close(); App.Open(new BreathPanel()); }));
        g.Children.Add(Kit.Action("\uE7FC", "Germu runs", () => { double rb = Settings.Num("run.best", 0); return rb > 0 ? "Best " + rb : "A little game"; }, () => { Close(); App.Open(new RunPanel()); }));
        g.Children.Add(Kit.Action("\uE897", "Trivia", () => { double qb = Settings.Num("trivia.best", 0); return qb > 0 ? "Best " + qb.ToString("#,0") : "Ten questions"; }, () => { Close(); App.Open(new TriviaPanel()); }));
        g.Children.Add(Kit.Action("\uEC05", "Radio", () => NetRadio.State, () => { Close(); App.Open(new RadioPanel(null)); }));
        g.Children.Add(Kit.Action("\uEC44", "Podcasts", () => Podcasts.State, () => { Close(); App.Open(new PodcastPanel(null)); }));
        g.Children.Add(Kit.Action("\uE8A1", "Page of the day", () => "A picture, an article", () => { Close(); App.Open(new MagazinePanel()); }));
        g.Children.Add(Kit.Action("\uE9D2", "Your numbers", () => Pulse.State, () => { Close(); App.Open(new PulsePanel()); }));
        g.Children.Add(Kit.Action("\uE91B", "Frame a picture", () => "For sharing", () => { Close(); App.Open(new FramerPanel(Framer.Copied())); }));
        g.Children.Add(Kit.Action("\uE8D2", "Text expander", () => Expander.State, () => { Close(); App.Open(new ExpanderPanel()); }));
        g.Children.Add(Kit.Action("\uE7BC", "Speed reader", () => "Word by word", () => { Close(); App.Open(new ReaderPanel(Reader.Copied())); }));
        g.Children.Add(Kit.Action("\uE8C6", "Trim a video", () => "Keep the best part", () => { Close(); App.Open(new TrimPanel(Trim.Newest())); }));
        g.Children.Add(Kit.Action("\uE9B2", "References", () => Cite.Kept.Count > 0 ? Cite.Kept.Count + " kept" : "APA, MLA and more", () => { Close(); App.Open(new CitePanel("")); }));
        g.Children.Add(Kit.Action("\uE765", "Change keys", () => Remap.State, () => { Close(); App.Open(new RemapPanel()); }));
        g.Children.Add(Kit.Action("\uE8B9", "Wallpapers", () => "Anime, space, movies", () => { Close(); App.Open(new WallsPanel(false, "")); }));
        g.Children.Add(Kit.Action("\uE8D6", "Piano", () => "Play with your keys", () => { Close(); App.Open(new PianoPanel()); }));
        g.Children.Add(Kit.Action("\uE80A", "Sudoku", () => Sudoku.State, () => { Close(); App.Open(new SudokuPanel()); }));
        g.Children.Add(Kit.Action("\uE8D2", "Five letters", () => FiveWord.State, () => { Close(); App.Open(new FiveWordPanel()); }));
        g.Children.Add(Kit.Action("\uF0E2", "2048", () => { double mb = Settings.Num("melt.best", 0); return mb > 0 ? "Best " + mb.ToString("#,0") : "In glass"; }, () => { Close(); App.Open(new MeltPanel()); }));
        g.Children.Add(Kit.Action("\uE9A1", "Ring", () => "Around your cursor", () => { Close(); App.Open(new RingEdit()); }));
        g.Children.Add(Kit.Action("\uE76E", "Emoji", () => "Find and paste", () => { Close(); App.Open(new EmojiPanel()); }));
        g.Children.Add(Kit.Action("\uE8EF", "Convert", () => "Units and money", () => { Close(); App.Open(new ConvertPanel()); }));
        g.Children.Add(Kit.Action("\uE7F4", "Standby", () => "Full-screen clock", () => { Close(); new Standby().Show(); }));
        g.Children.Add(Kit.Action("\uE713", "Settings", () => App.Name, () => { Close(); App.ShowConfig(); }));
        g.Children.Add(Kit.Action("\uE767", "App volume", () => "Each app on its own", () => { Close(); App.Open(new MixerPanel()); }));
        g.Children.Add(Kit.Action("\uE916", "Screen time", () => ScreenTime.On ? ScreenTime.Says(ScreenTime.Day(DateTime.Today).Values.Sum()) + " today" : "Off", () => { Close(); App.Open(new ScreenTimePanel()); }));
        g.Children.Add(Kit.Action("\uE7C4", "Workspaces", () => Workspaces.All().Count == 0 ? "Windows, together" : Workspaces.All().Count + " saved", () => { Close(); App.Open(new WorkspacePanel()); }));
        g.Children.Add(Kit.Action("\uE765", "Typing sounds", () => TypeSound.State, () => { Close(); App.Open(new TypeSoundPanel()); }));
        g.Children.Add(Kit.Action("\uF0E2", "Board", () => Kanban.State, () => { Close(); App.Open(new KanbanPanel()); }));
        g.Children.Add(Kit.Action("\uE909", "Day and night", () => DayMap.State, () => { Close(); App.Open(new DayMapPanel()); }));
        g.Children.Add(Kit.Action("\uE708", "The moon", () => Math.Round(Moon.Now(DateTime.UtcNow).Lit * 100) + "% lit", () => { Close(); App.Open(new MoonPanel()); }));
        g.Children.Add(Kit.Action("\uE8C7", "Bills", () => Bills.State, () => { Close(); App.Open(new BillsPanel()); }));
        g.Children.Add(Kit.Action("\uE9F5", "Periodic table", () => "118 elements", () => { Close(); App.Open(new ElementsPanel(null)); }));
        g.Children.Add(Kit.Action("\uED59", "Symbols", () => "\u2192 \u20B9 \u03C0 \u00BD", () => { Close(); App.Open(new SymbolsPanel()); }));
        g.Children.Add(Kit.Action("\uE9D9", "Graphs", () => "Draw a formula", () => { Close(); App.Open(new PlotPanel(null)); }));
        g.Children.Add(Kit.Action("\uEC0A", "Garden", () => Garden.State, () => { Close(); App.Open(new GardenPanel()); }));
        g.Children.Add(Kit.Action("\uE8A4", "Reading list", () => Later.State, () => { Close(); App.Open(new LaterPanel()); }));
        g.Children.Add(Kit.Action("\uE7C3", "News", () => "Your headlines", () => { Close(); App.Open(new NewsPanel()); }));
        g.Children.Add(Kit.Action("\uE706", "Morning", () => "Today at a glance", () => { Close(); App.Open(new MorningPanel()); }));
        g.Children.Add(Kit.Action("\uE708", "Your day", () => "Apps, songs, tasks", () => { Close(); App.Open(new RecapPanel()); }));
        g.Children.Add(Kit.Action("\uE8B8", "Mirror", () => "Check yourself", () => { Close(); App.Open(new MirrorPanel()); }));
        g.Children.Add(Kit.Action("\uE8C1", "Teleprompter", () => "For calls and videos", () => { Close(); App.Open(new PrompterPanel()); }));
        g.Children.Add(Kit.Action("\uEDA2", "Disk space", () => "What fills it", () => { Close(); App.Open(new SpacePanel()); }));
        g.Children.Add(Kit.Action("\uE83F", "Battery", () => "Health and history", () => { Close(); App.Open(new BatteryPanel()); }));
        g.Children.Add(Kit.Action("\uE765", "Shortcuts", () => "Keys worth knowing", () => { Close(); App.Open(new KeyGuide()); }));
        g.Children.Add(Kit.Action("\uE706", "Evening light", () => Evening.State, () => { Close(); App.Open(new EveningPanel()); }));
        g.Children.Add(Kit.Action("\uE8B7", "Tidy Downloads", () => { int td = Tidy.Loose(Native.Downloads, DateTime.Now).Count; return td == 0 ? "All tidy" : td + (td == 1 ? " loose file" : " loose files"); }, () => { Close(); App.Open(new TidyPanel(Native.Downloads)); }));
        g.Children.Add(Kit.Action("\uE8C8", "Duplicates", () => "Same file twice?", () => { Close(); App.Open(new TwinsPanel()); }));
        g.Children.Add(Kit.Action("\uE7B3", "Your sites", () => Sites.State, () => { Close(); App.Open(new SitesPanel()); }));
        g.Children.Add(Kit.Action("\uEC4A", "Speed test", () => { var sp = Settings.Get("speed.last", "").Split('|'); return sp.Length == 4 ? sp[1] + " Mbit/s" : "Your internet"; }, () => { Close(); App.Open(new SpeedPanel(true)); }));
        g.Children.Add(Kit.Action("\uE727", "Haze", () => Haze.On ? "On" : "Darken the rest", () => { Close(); Haze.On = !Haze.On; }));
        g.Children.Add(Kit.Action("\uEC32", "Keep awake", () => Awake.On ? "On, " + Awake.Left : "Off", () => { Close(); Awake.Menu(); }));
        g.Children.Add(Kit.Action("\uEA8F", "Alarms", () => Alarms.State, () => { Close(); App.Open(new AlarmPanel()); }));
        g.Children.Add(Kit.Action("\uE787", "Calendar", () => { int n = Agenda.Of(DateTime.Today).Count; return n == 0 ? "Nothing today" : n + " today"; }, () => { Close(); App.Open(new CalendarPanel()); }));
        g.Children.Add(Kit.Action("\uE73E", "Habits", () => Habits.State, () => { Close(); App.Open(new HabitPanel()); }));
        g.Children.Add(Kit.Action("\uE787", "Big days", () => BigDays.Next.Length > 0 ? "Next " + BigDays.Next : "Count down", () => { Close(); App.Open(new DaysPanel("")); }));
        g.Children.Add(Kit.Action("\uE9D5", "Attendance", () => Attendance.State, () => { Close(); App.Open(new AttendancePanel()); }));
        g.Children.Add(Kit.Action("\uE8C7", "Spending", () => Money.Says(Money.Month(DateTime.Today)) + " this month", () => { Close(); App.Open(new MoneyPanel()); }));
        g.Children.Add(Kit.Action("\uE76E", "Mood diary", () => { Moods.Day md; return Moods.All.TryGetValue(DateTime.Today, out md) ? "Today: " + Moods.Names[md.How - 1].ToLower() : "How was your day?"; }, () => { Close(); App.Open(new MoodPanel()); }));
        g.Children.Add(Kit.Action("\uE92E", "Typing test", () => { double tb = Math.Max(Settings.Num("typing.best30", 0), Settings.Num("typing.best60", 0)); return tb > 0 ? "Best " + tb + " a minute" : "How fast are you?"; }, () => { Close(); App.Open(new TypingPanel()); }));
        g.Children.Add(Kit.Action("\uEC4F", "Metronome", () => "Keeps the beat", () => { Close(); App.Open(new MetronomePanel()); }));
        g.Children.Add(Kit.Action("\uE7BE", "Quiz cards", () => Cards.Waiting > 0 ? Cards.Waiting + " due" : "Learn your own", () => { Close(); App.Open(new CardsPanel()); }));
        g.Children.Add(Kit.Action("\uE823", "Timetable", () => Timetable.State, () => { Close(); App.Open(new TimetablePanel()); }));
        if (ClaudeCode.On) g.Children.Add(Kit.Action("\uE756", "Claude Code", () => ClaudeCode.Says.Length > 0 ? ClaudeCode.Waits ? "Needs your answer" : "Working" : "Quiet", () => { Close(); App.Open(new ClaudePanel()); }));
        tiles = g.Children.Cast<Border>().ToList(); g.Children.Clear(); Sort(); find.TextChanged += (s, e) => Sort(); find.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var hit = tiles.OfType<Tap>().FirstOrDefault(Fits); if (hit != null && find.Text.Trim().Length > 0) hit.Hands.Press(); }; Loaded += (s, e) => find.Focus();
        Body.Children.Add(new ScrollViewer { Content = sorted, MaxHeight = Math.Max(300, Scr.H - 380), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, -8, 0) });   // small screens: the tiles scroll, the numbers stay

        var mon = new UniformGrid { Columns = 4, Margin = new Thickness(0, 4, 0, 0) };
        mon.Children.Add(Stat("CPU", cpu)); mon.Children.Add(Stat("Memory", ram)); mon.Children.Add(Stat("Download", down)); mon.Children.Add(Stat("Upload", sent));
        Body.Children.Add(mon);
        t.Tick += (s, e) => Sample(); t.Start(); Closed += (s, e) => t.Stop();
        Sample();
    }

    static UIElement Stat(string label, TextBlock v)
    {
        var p = new StackPanel(); p.Children.Add(UI.Text(label, 12, UI.Grey, FontWeights.SemiBold)); p.Children.Add(v);
        return new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 8, 8), Child = p };
    }

    void Sample()
    {
        net.Look(); down.Text = net.Down; sent.Text = net.Up;
        if (!counting) { counting = true; System.Threading.Tasks.Task.Run(() => { try { var c = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total"); c.NextValue(); cpuCounter = c; } catch (Exception e) { App.Log("processor counter: " + e.Message); } }); }
        try { cpu.Text = cpuCounter == null ? "\u2013" : Math.Min(100, Math.Round(cpuCounter.NextValue())) + "%"; }
        catch (Exception) { cpu.Text = "–"; }
        var m = new MEM { dwLength = (uint)Marshal.SizeOf(typeof(MEM)) };
        ram.Text = GlobalMemoryStatusEx(ref m) ? m.dwMemoryLoad + "%" : "–";
    }
}

// Full-screen clock, weather and music. Click or Esc to leave.
class Standby : Window
{
    readonly TextBlock time = UI.Text("", 180, UI.White, FontWeights.Thin), date = UI.Text("", 28, UI.Grey, FontWeights.Normal), info = UI.Text("", 22, UI.Grey, FontWeights.Normal);
    readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

    public Standby() : this(false) { }
    public Standby(bool byItself)   // came by itself: moving the mouse is enough to leave
    {
        Point? first = null; if (byItself) MouseMove += (s, e) => { var m = e.GetPosition(this); if (first == null) first = m; else if ((m - first.Value).Length > 12) Close(); };
        WindowStyle = WindowStyle.None; Left = Scr.L + 40; Top = Scr.T + 40; WindowState = WindowState.Maximized; Topmost = true; ShowInTaskbar = false; Background = UI.B(0xFF050507); Cursor = Cursors.None;
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var x in new[] { time, date, info }) { x.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(x); }
        info.Margin = new Thickness(0, 30, 0, 0); info.Foreground = UI.Accent; if (Settings.MascotOn) { pup = new Pup { Width = 270, Height = 223, Margin = new Thickness(0, 0, 0, -6) }; p.Children.Insert(0, pup); }
        Card.For(this); p.RenderTransform = drift; Content = p; if (Motions.Any) { p.Opacity = 0; UI.Animate(p, OpacityProperty, 1, 700); }
        t.Tick += (s, e) => Paint(); t.Start(); Paint();
        MouseLeftButtonUp += (s, e) => Close();
        KeyDown += (s, e) => Close();
        Closed += (s, e) => t.Stop();
    }

    // Germu keeps you company; it all wanders a little, so nothing burns into the screen
    Pup pup; int beat; readonly TranslateTransform drift = new TranslateTransform();
    internal static Mood Does(DateTime now, bool music, int turn) { if (now.Hour >= 23 || now.Hour < 6) return Mood.Sleep; var l = music ? new[] { Mood.Happy, Mood.Love, Mood.Idle, Mood.Happy } : Mascot.Night(now) ? Mascot.NightActs : Mascot.DayActs; return l[turn % l.Length]; }
    void Paint()
    {
        var now = DateTime.Now; double way = now.TimeOfDay.TotalMinutes; drift.X = 22 * Math.Sin(way * .7); drift.Y = 14 * Math.Sin(way * .43);
        if (pup != null) { var m = Does(now, Media.Playing, beat / 11); if (m == Mood.Idle && beat % 4 == 3) { pup.Show(Mood.Blink, 0, Mascot.On.Black); System.Threading.Tasks.Task.Delay(170).ContinueWith(x => Dispatcher.BeginInvoke(new Action(() => pup.Show(Mood.Idle, 0, Mascot.On.Black)))); } else pup.Show(m, 0, Mascot.On.Black); beat++; }
        time.Text = now.ToString("h:mm"); date.Text = now.ToString("dddd, d MMMM");
        string music = Media.HasSession ? (Media.Playing ? "\u266B  " : "") + Media.Title + (Media.Artist.Length > 0 ? " · " + Media.Artist : "") : "";
        string w = Weather.Summary();
        info.Text = music.Length > 0 && w.Length > 0 ? music + "      " + w : music + w;
    }
}

// Click anywhere to copy that pixel's colour as #RRGGBB (Esc cancels).
static class ColorPicker
{
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);

    public static void Pick()
    {
        // near-invisible full-screen window just to catch one click (alpha 1/255 so it still receives the mouse)
        var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = UI.B(0x01000000), Topmost = true, ShowInTaskbar = false, Cursor = Cursors.Cross,
                             Left = SystemParameters.VirtualScreenLeft, Top = SystemParameters.VirtualScreenTop, Width = SystemParameters.VirtualScreenWidth, Height = SystemParameters.VirtualScreenHeight };
        w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); };
        w.MouseLeftButtonUp += (s, e) =>
        {
            var p = System.Windows.Forms.Control.MousePosition;
            w.Close();
            App.UI.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                IntPtr dc = GetDC(IntPtr.Zero); uint c = GetPixel(dc, p.X, p.Y); ReleaseDC(IntPtr.Zero, dc);
                string hex = string.Format("#{0:X2}{1:X2}{2:X2}", c & 0xFF, (c >> 8) & 0xFF, (c >> 16) & 0xFF);
                ClipHistory.Ignore = true; try { Clipboard.SetText(hex); } catch (Exception) { } finally { ClipHistory.Ignore = false; }
                App.Open(new ColourPanel(Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16))));
            }));
        };
        w.Show(); w.Activate();
    }
}
