using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// What an icon of the dock says about its app: how many notifications wait, that its window stays on top, that it doesn't answer.
partial class DockBar
{
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    // the small signs stand upright on the icon's corners, also in a dock on the side, and grow with the icon
    static Grid Corners(Item it)
    {
        if (it.Marks == null) ((Grid)it.View.Children[0]).Children.Add(it.Marks = new Grid { Width = IconSize, Height = IconSize, IsHitTestVisible = false, LayoutTransform = new RotateTransform(-Angle(Settings.DockSide)) }); return it.Marks;
    }

    // with every look at the open windows, and when a notification comes or goes
    void States(Dictionary<IntPtr, string> open)
    {
        if (hung.Count > 0) hung.Clear(); foreach (var p in open) if (IsHungAppWindow(p.Key) && MayEnd(p.Value)) hung.Add(p.Value);
        onTop.RemoveWhere(h => !IsOnTop(h));   // closed, or put back by the app itself
        Unread(open); if (onTop.Contains(Native.GetForegroundWindow())) App.AboveAll();   // a big window kept on top would cover the dock, and with it the way back
        foreach (var it in items)
        {
            bool dead = it.Exe != null && hung.Contains(it.Exe); double o = dead ? .4 : 1; if (it.Img.Opacity != o) { it.Img.Opacity = o; var tip = it.View.ToolTip as ToolTip; if (tip != null) tip.Content = dead ? it.Name + " is not responding" : it.Name; }
            PinMark(it, onTop.Count > 0 && onTop.Any(h => { string exe; return open.TryGetValue(h, out exe) && Has(it, exe); }));
        }
    }

    // ---- unread notifications ----
    static bool BadgesOn { get { return Settings.NotifyOn && Settings.Enabled && Settings.Bool("dock.badges", true); } }
    bool counted, learning;
    internal static bool Sent(string noteId, string noteApp, IEnumerable<string> ids, params string[] names)
    {
        return !string.IsNullOrEmpty(noteId) && ids.Contains(noteId, StringComparer.OrdinalIgnoreCase) || !string.IsNullOrEmpty(noteApp) && names.Contains(noteApp, StringComparer.OrdinalIgnoreCase);
    }
    static bool From(Notify.Waiting n, string exe, string name) { var w = JumpList.Known(exe); return w == null ? Sent(n.AppId, n.App, new string[0], name) : Sent(n.AppId, n.App, w.Ids, name, w.Name); }
    internal static string Number(int n) { return n > 9 ? "9+" : n.ToString(); }
    void Unread(Dictionary<IntPtr, string> open)
    {
        if (Notify.Unread.Count == 0 || !BadgesOn) { if (counted) { counted = false; foreach (var it in items) Count(it, 0); } return; }
        LearnApps(open); string front; if (open.TryGetValue(Native.GetForegroundWindow(), out front)) { var mine = items.FirstOrDefault(i => string.Equals(i.Exe, front, StringComparison.OrdinalIgnoreCase)); Notify.Unread.RemoveAll(n => From(n, front, mine == null ? null : mine.Name)); }
        counted = true; foreach (var it in items) Count(it, it.Exe != null ? Notify.Unread.Count(n => From(n, it.Id, it.Name)) : it.Members != null ? Notify.Unread.Count(n => it.Members.Any(m => From(n, m, null))) : 0);
    }
    // under which ids the apps here send their notifications: asked once per app, away from the UI thread
    void LearnApps(Dictionary<IntPtr, string> open)
    {
        if (learning) return; var ask = new List<Tuple<string, string, IntPtr>>();
        foreach (var it in items) foreach (var exe in it.Members ?? (it.Exe == null ? new string[0] : new[] { it.Id })) { var w = JumpList.Known(exe); if (w != null && w.Seen) continue; var win = open.FirstOrDefault(p => string.Equals(p.Value, exe, StringComparison.OrdinalIgnoreCase)).Key; if (w == null || win != IntPtr.Zero) ask.Add(Tuple.Create(exe, it.Lnk, win)); }
        bool lost = ask.Count == 0 && !JumpList.StartRead && Notify.Unread.Any(n => !items.Any(i => i.Exe != null && From(n, i.Id, i.Name) || i.Members != null && i.Members.Any(m => From(n, m, null))));   // whose is it?
        if (ask.Count == 0 && !lost) return; learning = true;
        JumpList.Sta("apps", () => { try { if (lost) JumpList.ReadStart(); foreach (var a in ask) JumpList.Learn(a.Item1, a.Item2, a.Item3); } finally { Dispatcher.BeginInvoke(new Action(() => { learning = false; States(OpenWindows()); })); } });
    }
    static void Count(Item it, int n)
    {
        if (n == 0) { if (it.Count != null) it.Count.Visibility = Visibility.Collapsed; return; }
        if (it.Count == null) Corners(it).Children.Add(it.Count = new Border { Height = 16, MinWidth = 16, CornerRadius = new CornerRadius(8), Background = UI.Badge, BorderBrush = UI.BadgeEdge, BorderThickness = new Thickness(1), Padding = new Thickness(3, 0, 3, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -5, -6, 0), Child = new TextBlock { FontFamily = UI.Font, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = UI.Exact, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) } });
        ((TextBlock)it.Count.Child).Text = Number(n); it.Count.Visibility = Visibility.Visible;
    }
    static bool Counted(Item it) { return it.Count != null && it.Count.Visibility == Visibility.Visible; }

    // ---- keep on top ----
    static readonly HashSet<IntPtr> onTop = new HashSet<IntPtr>();   // only the ones put there from here
    static bool IsOnTop(IntPtr h) { return (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & 0x8) != 0; }   // WS_EX_TOPMOST
    static IntPtr FrontOf(List<IntPtr> wins) { var fg = Native.GetForegroundWindow(); return wins.Contains(fg) ? fg : wins.FirstOrDefault(onTop.Contains) != IntPtr.Zero ? wins.First(onTop.Contains) : wins[0]; }   // Windows lists them front to back
    const uint Still = 0x1 | 0x2 | 0x10;   // no size, no move, no focus
    void OnTop(IntPtr h, bool on)
    {
        Task.Run(() => SetWindowPos(h, new IntPtr(on ? -1 : -2), 0, 0, 0, 0, Still)).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!t.Result) { Osd.Show("\uE7BA", "Windows doesn't let me change this window", -1); return; }   // runs as administrator
            if (on) { onTop.Add(h); App.AboveAll(); } else onTop.Remove(h); States(OpenWindows());
        })));
    }
    internal static void Above(Window w) { var h = new System.Windows.Interop.WindowInteropHelper(w).Handle; if (h != IntPtr.Zero) SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, Still); }
    static void LetGo() { foreach (var h in onTop) if (IsOnTop(h)) SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, Still | 0x4000); onTop.Clear(); }   // 0x4000: without waiting for a program that doesn't answer
    static void PinMark(Item it, bool on)
    {
        if (it.Pin == null) { if (!on) return; var g = UI.Glyph("\uE840", 8, UI.White); Corners(it).Children.Add(it.Pin = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = UI.B(0xE6101014), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -5, -2), Child = g }); }
        it.Pin.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- not responding ----
    readonly HashSet<string> hung = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal static bool MayEnd(string exe) { return !exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase) && !string.Equals(exe, SelfExe, StringComparison.OrdinalIgnoreCase); }
    static uint Stuck(IntPtr h)   // the program behind a window that doesn't answer; 0 when it does, or when other apps live in the same program
    {
        uint pid; if (!IsHungAppWindow(h)) return 0; Native.GetWindowThreadProcessId(h, out pid); string path = pid == 0 ? null : Native.ProcessPath(pid);
        return path == null || !MayEnd(path) || path.EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ? 0 : pid;
    }
    void AskEnd(Item it, List<IntPtr> wins)
    {
        double cx, top; Anchor(it.View, out cx, out top); EndMenu(cx, top, it.Name, () =>
        {
            var pids = wins.Select(Stuck).Where(p => p != 0).Distinct().ToList(); if (pids.Count == 0) { Osd.Show("\uE73E", it.Name + " is answering again", -1); return; }
            Task.Run(() => { foreach (var id in pids) using (var p = Process.GetProcessById((int)id)) p.Kill(); }).ContinueWith(t => { if (t.Exception == null) return; App.Log("end task: " + t.Exception.InnerException.Message); Dispatcher.BeginInvoke(new Action(() => Osd.Show("\uE7BA", "Windows doesn't let me end " + it.Name, -1))); });
        }).Show();
    }
    static PopMenu EndMenu(double cx, double top, string name, Action end) { return new PopMenu(cx, top).Header("End " + name + "?").Note(name + " is not responding. Ending it closes it at once, and unsaved work in it is lost.").Item("\uE711", "End task", end).Item("\uE73E", "Keep waiting", () => { }); }

    // ---- menu and mouse ----
    readonly System.Windows.Threading.DispatcherTimer rested = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; Item over;
    void Ready(Item it) { if (it.Exe != null && !string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) JumpList.Prepare(it.Id, it.Lnk, () => WindowsOf(it).FirstOrDefault()); }
    void Mouse_(Item it)
    {
        rested.Tick -= Rested; rested.Tick += Rested;   // once, however many icons there are
        it.View.MouseEnter += (s, e) => { over = it; rested.Stop(); rested.Start(); }; it.View.MouseLeave += (s, e) => { if (over == it) rested.Stop(); };
        it.View.MouseRightButtonDown += (s, e) => Ready(it);
        it.View.MouseDown += (s, e) =>
        {
            if (e.ChangedButton != MouseButton.Middle || it.Members != null || it.Place != null) return; e.Handled = true; preview.Hide(); Bars b;
            if (it.Exe != null && SoundOn && bars.TryGetValue(it, out b) && b.View.Visibility == Visibility.Visible) ChangeSound(it, a => { a.Muted = !a.Muted; });
            else if (it.Exe != null && string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) ConfigWindow.ShowOrFocus(); else AppId.Launch(it.Lnk ?? it.Exe);
        };
    }
    void Rested(object s, EventArgs e) { rested.Stop(); if (over != null && over.View.IsMouseOver) Ready(over); }
    void Recents(PopMenu m, Item it) { var put = m.Room(); if (it.Exe != null && !string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) JumpList.Get(it.Id, docs => put(x => JumpList.Fill(x, it.Exe, it.Name, docs))); }
    void WindowItems(PopMenu m, Item it, List<IntPtr> wins)
    {
        if (wins.Count == 0 || string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) return; var h = FrontOf(wins); bool on = IsOnTop(h); m.Item(on ? "\uE73E" : "\uE739", "Keep on top", () => OnTop(h, !on));
        if (wins.Any(w => Stuck(w) != 0)) m.Item("\uE7BA", "End task\u2026", () => AskEnd(it, wins));
    }

    // for tests and pictures
    internal void Fake(string app) { Notify.Unread.Add(new Notify.Waiting { Id = 0, App = app, AppId = app }); States(OpenWindows()); }
    public static void MarkPictures(string dir, Action<Window, double, string> snap)
    {
        global::Notch.Force = "classic"; var d = new DockBar(); d.watch.Stop(); d.poll.Stop(); var c = (Grid)d.Content; c.LayoutTransform = null; int n = 0;
        foreach (var it in d.items) { n++; if (n == 1) Count(it, 3); if (n == 2) { Count(it, 12); d.Draw(it, .4, false); } if (n == 3) d.Draw(it, .4, false); if (n == 4) PinMark(it, true); if (n == 5) { Count(it, 1); PinMark(it, true); d.Draw(it, 0, true); } if (n == 6) it.Img.Opacity = .4; }
        c.Measure(new Size(860, 110)); c.Arrange(new Rect(0, 0, 860, 110)); c.UpdateLayout(); d.glass.Width = d.row.ActualWidth + 4; c.Height = 110; snap(d, 860, System.IO.Path.Combine(dir, "dock-marks.png")); global::Notch.Force = null;
        var m = new PopMenu(0, 0).Header("Word"); var put = m.Room(); m.Item("\uE8A7", "New window", null).Item("\uE838", "Open file location", null).Item("\uE73E", "Keep on top", null).Item("\uE7BA", "End task\u2026", null).Item("\uE711", "Close window", null).Line().Item("\uE738", "Remove from dock", null);
        put(x => JumpList.Fill(x, "", "", new List<JumpList.Doc> { new JumpList.Doc { Path = @"C:\a\Letter.docx" }, new JumpList.Doc { Path = @"C:\a\Plan for the summer holidays 2027 final.docx" }, new JumpList.Doc { Path = @"C:\a\Photos", Folder = true } }));
        snap(m, 250, System.IO.Path.Combine(dir, "dock-menu.png")); snap(EndMenu(0, 0, "Word", null), 250, System.IO.Path.Combine(dir, "dock-end.png"));
    }
}
