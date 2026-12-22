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
        var box = new TextBox { Background = UI.Tile, Foreground = UI.White, CaretBrush = UI.White, BorderThickness = new Thickness(0), Padding = new Thickness(10, 7, 10, 7), FontFamily = UI.Font, FontSize = 13, ToolTip = hint };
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
        var tile = UI.Clickable(row, 18, () => { click(); st.Text = state(); }, null);
        tile.Background = UI.Tile; tile.Margin = new Thickness(0, 0, 8, 8);
        return tile;
    }
}

class ClipboardPanel : DropPanel
{
    public ClipboardPanel() : base(380)
    {
        var head = new DockPanel();
        var clear = Kit.Pill("Clear", () => { ClipHistory.Items.Clear(); Close(); }); DockPanel.SetDock(clear, Dock.Right); head.Children.Add(clear);
        head.Children.Add(Kit.Title("Clipboard"));
        Body.Children.Add(head);
        if (ClipHistory.Items.Count == 0) Body.Children.Add(UI.Text("Copy something and it shows up here. History stays in memory only.", 12, UI.Grey, FontWeights.Normal));
        var list = new StackPanel();
        foreach (var e in ClipHistory.Items.Take(12))
        {
            var entry = e;
            UIElement view = e.Image != null
                ? (UIElement)new Image { Source = e.Image, MaxHeight = 70, HorizontalAlignment = HorizontalAlignment.Left, Stretch = Stretch.Uniform }
                : new TextBlock { Text = e.Text.Trim().Replace("\r", "").Replace("\n", " ⏎ "), Foreground = UI.White, FontFamily = UI.Font, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 36, TextWrapping = TextWrapping.Wrap };
            var b = UI.Clickable(new Border { Child = view, Padding = new Thickness(12, 9, 12, 9) }, 12, () => { ClipHistory.Restore(entry); Osd.Show("\uE8C8", "Copied", -1); Close(); }, "Click to copy again");
            b.Background = UI.Tile; b.Margin = new Thickness(0, 0, 0, 6);
            list.Children.Add(b);
        }
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }
}

class ShelfPanel : DropPanel
{
    readonly WrapPanel grid = new WrapPanel();
    public ShelfPanel() : base(400)
    {
        var head = new DockPanel();
        var clear = Kit.Pill("Clear", () => { Shelf.Clear(); Fill(); }); DockPanel.SetDock(clear, Dock.Right); head.Children.Add(clear);
        if (Shelf.Items.Count > 1) { var zip = Kit.Pill("Zip all", () => { Close(); ShelfWork.Do("Zipping", () => ShelfWork.Zip(Shelf.Items.ToArray())); }); DockPanel.SetDock(zip, Dock.Right); head.Children.Add(zip); }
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
    readonly TextBlock big = UI.Text("", 46, UI.White, FontWeights.Light), sub = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    readonly Border playPause;

    public FocusPanel() : base(360)
    {
        Body.Children.Add(Kit.Title("Focus"));
        var modes = new WrapPanel();
        modes.Children.Add(Kit.Pill("Pomodoro " + Settings.PomodoroWork + "/" + Settings.PomodoroBreak, FocusTimer.StartPomodoro));
        modes.Children.Add(Kit.Pill("Stopwatch", FocusTimer.StartStopwatch));
        foreach (var m in new[] { 1, 5, 10, 15, 30, 60 }) { int min = m; modes.Children.Add(Kit.Pill(min + " min", () => FocusTimer.StartTimer(min))); }
        Body.Children.Add(modes);
        big.HorizontalAlignment = HorizontalAlignment.Center; big.Margin = new Thickness(0, 10, 0, 0); sub.HorizontalAlignment = HorizontalAlignment.Center;
        Body.Children.Add(big); Body.Children.Add(sub);
        var ctl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        playPause = UI.IconButton("\uE769", 16, () => { if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); }, "Pause / resume");
        ctl.Children.Add(playPause);
        ctl.Children.Add(UI.IconButton("\uE72C", 16, FocusTimer.Reset, "Reset"));
        Body.Children.Add(ctl); Body.Children.Add(Sounds.Row(this));
        FocusTimer.Changed += Paint; Closed += (s, e) => FocusTimer.Changed -= Paint;
        Paint();
    }

    void Paint()
    {
        big.Text = FocusTimer.Active ? FocusTimer.Label() : "0:00";
        sub.Text = !FocusTimer.Active ? "Pick a mode above" : FocusTimer.Mode == FocusTimer.Kind.Pomodoro ? (FocusTimer.OnBreak ? "Break" : "Focus") + " · " + FocusTimer.Rounds + " rounds done" : FocusTimer.Mode.ToString();
        ((TextBlock)((Grid)playPause.Child).Children[0]).Text = FocusTimer.Running ? "\uE769" : "\uE768";
    }
}

class TodayPanel : DropPanel
{
    readonly StackPanel tasks = new StackPanel();
    readonly TextBlock waterText = UI.Text("", 13, UI.White, FontWeights.SemiBold);
    readonly Border waterFill = new Border { Background = UI.Accent, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Height = 8 };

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

        Body.Children.Add(Kit.Title("Notes"));
        var notes = Kit.Input("Notes save as you type");
        notes.AcceptsReturn = true; notes.TextWrapping = TextWrapping.Wrap; notes.Height = 110; notes.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        notes.Text = Today.Notes;
        var save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        save.Tick += (s, e) => { save.Stop(); Today.Notes = notes.Text; };
        notes.TextChanged += (s, e) => { save.Stop(); save.Start(); };
        Closed += (s, e) => Today.Notes = notes.Text;
        Body.Children.Add(notes);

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

    static DockPanel TaskRow(string text, bool done, Action tick, Action delete)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (delete != null) { var del = UI.IconButton("\uE711", 9, delete, "Delete"); DockPanel.SetDock(del, Dock.Right); row.Children.Add(del); }
        var box = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderBrush = UI.Grey, BorderThickness = new Thickness(1.5), Background = done ? (Brush)UI.Accent : Brushes.Transparent, Margin = new Thickness(2, 0, 10, 0), Cursor = Cursors.Hand };
        box.MouseLeftButtonUp += (s, e) => tick();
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
        foreach (var t in Today.Tasks.OrderBy(t => t.Done).ThenBy(t => t.At ?? DateTime.MaxValue).ToList())
        {
            var task = t;
            var row = TaskRow(t.Text + (t.At.HasValue ? "   " + (t.At.Value.Date == DateTime.Today ? "" : t.At.Value.ToString("ddd ")) + t.At.Value.ToString("HH:mm") : ""), t.Done,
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
    static PerformanceCounter cpuCounter;

    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint dwLength, dwMemoryLoad; public ulong a, b, c, d, e, f, g; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);

    public ToolsPanel() : base(570)
    {
        Body.Children.Add(Kit.Title("Tools"));
        var g = new UniformGrid { Columns = 3 };
        g.Children.Add(Kit.Action("\uEF3C", "Color picker", () => "Screen or camera", () => { Close(); App.Open(new ColourPanel(null)); }));
        g.Children.Add(Kit.Action("\uE721", "Search", () => "Ctrl+Alt+F", () => { Close(); App.Open(new SearchPanel()); }));
        g.Children.Add(Kit.Action("\uE924", "Screenshot", () => "Snip an area", () => { Close(); Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); }));
        g.Children.Add(Kit.Action("\uE714", Recorder.On ? "Stop recording" : "Record video", () => "MP4, your screen", () => { Close(); Recorder.Begin(false); }));
        g.Children.Add(Kit.Action("\uE8B9", Recorder.On ? "Stop recording" : "Record GIF", () => "Up to a minute", () => { Close(); Recorder.Begin(true); }));
        g.Children.Add(Kit.Action("\uE8D2", "Read text", () => "Copy or translate it", () => { Close(); ReadText.Pick(); }));
        g.Children.Add(Kit.Action("\uE8EF", "Convert", () => "Units and money", () => { Close(); App.Open(new ConvertPanel()); }));
        g.Children.Add(Kit.Action("\uE7F4", "Standby", () => "Full-screen clock", () => { Close(); new Standby().Show(); }));
        g.Children.Add(Kit.Action("\uE713", "Settings", () => App.Name, () => { Close(); App.ShowConfig(); }));
        g.Children.Add(Kit.Action("\uE767", "App volume", () => "Each app on its own", () => { Close(); App.Open(new MixerPanel()); }));
        g.Children.Add(Kit.Action("\uE916", "Screen time", () => ScreenTime.On ? ScreenTime.Says(ScreenTime.Day(DateTime.Today).Values.Sum()) + " today" : "Off", () => { Close(); App.Open(new ScreenTimePanel()); }));
        g.Children.Add(Kit.Action("\uE7C4", "Workspaces", () => Workspaces.All().Count == 0 ? "Windows, together" : Workspaces.All().Count + " saved", () => { Close(); App.Open(new WorkspacePanel()); }));
        g.Children.Add(Kit.Action("\uE708", "Your day", () => "Apps, songs, tasks", () => { Close(); App.Open(new RecapPanel()); }));
        g.Children.Add(Kit.Action("\uE8B8", "Mirror", () => "Check yourself", () => { Close(); App.Open(new MirrorPanel()); }));
        g.Children.Add(Kit.Action("\uE8C1", "Teleprompter", () => "For calls and videos", () => { Close(); App.Open(new PrompterPanel()); }));
        g.Children.Add(Kit.Action("\uEC32", "Keep awake", () => Awake.On ? "On, " + Awake.Left : "Off", () => { Close(); Awake.Menu(); }));
        g.Children.Add(Kit.Action("\uE787", "Big days", () => BigDays.Next.Length > 0 ? "Next " + BigDays.Next : "Count down", () => { Close(); App.Open(new DaysPanel("")); }));
        g.Children.Add(Kit.Action("\uE7BE", "Quiz cards", () => Cards.Waiting > 0 ? Cards.Waiting + " due" : "Learn your own", () => { Close(); App.Open(new CardsPanel()); }));
        if (ClaudeCode.On) g.Children.Add(Kit.Action("\uE756", "Claude Code", () => ClaudeCode.Says.Length > 0 ? ClaudeCode.Waits ? "Needs your answer" : "Working" : "Quiet", () => { Close(); App.Open(new ClaudePanel()); }));
        Body.Children.Add(new ScrollViewer { Content = g, MaxHeight = Math.Max(300, SystemParameters.PrimaryScreenHeight - 330), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });   // small screens: the tiles scroll, the numbers stay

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
        try { if (cpuCounter == null) { cpuCounter = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total"); cpuCounter.NextValue(); } cpu.Text = Math.Min(100, Math.Round(cpuCounter.NextValue())) + "%"; }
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
        WindowStyle = WindowStyle.None; WindowState = WindowState.Maximized; Topmost = true; ShowInTaskbar = false; Background = UI.B(0xFF050507); Cursor = Cursors.None;
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var x in new[] { time, date, info }) { x.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(x); }
        info.Margin = new Thickness(0, 30, 0, 0); info.Foreground = UI.Accent;
        Content = p;
        t.Tick += (s, e) => Paint(); t.Start(); Paint();
        MouseLeftButtonUp += (s, e) => Close();
        KeyDown += (s, e) => Close();
        Closed += (s, e) => t.Stop();
    }

    void Paint()
    {
        var now = DateTime.Now;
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
