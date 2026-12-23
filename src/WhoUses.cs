using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Which programs have a file open, asked of Windows' own Restart Manager. It only looks: nothing is ever closed from here.
static class WhoUses
{
    [StructLayout(LayoutKind.Sequential)] struct UNIQUE { public int pid; public System.Runtime.InteropServices.ComTypes.FILETIME start; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public UNIQUE process; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string service; public int type; public uint status, session; [MarshalAs(UnmanagedType.Bool)] public bool restarts; }
    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint h, int flags, StringBuilder key);
    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint h, uint files, string[] names, uint apps, IntPtr a, uint services, IntPtr s);
    [DllImport("rstrtmgr.dll")] static extern int RmGetList(uint h, out uint needed, ref uint count, [In, Out] INFO[] list, ref uint reasons);
    [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint h);

    public class Holder { public string Key, Name, Path; public List<int> Pids = new List<int>(); }

    // Not on the UI thread: it can take a moment. One entry for a program, however many processes it has.
    public static List<Holder> Ask(string file)
    {
        uint h; int r = RmStartSession(out h, 0, new StringBuilder(33)); if (r != 0) throw new InvalidOperationException("no session, " + r);
        try
        {
            r = RmRegisterResources(h, 1, new[] { file }, 0, IntPtr.Zero, 0, IntPtr.Zero); if (r != 0) throw new InvalidOperationException("file refused, " + r);
            uint need = 0, n = 8, why = 0; INFO[] list; int tries = 0; do { n = Math.Max(n, need + 2); list = new INFO[n]; r = RmGetList(h, out need, ref n, list, ref why); } while (r == 234 && ++tries < 5);   // more came while it looked
            if (r != 0) throw new InvalidOperationException("no list, " + r);
            var all = new List<Holder>();
            for (int i = 0; i < n; i++)
            {
                int pid = list[i].process.pid; string path = Native.ProcessPath((uint)pid), key = list[i].type == 3 ? list[i].service : path ?? list[i].name; var one = all.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                if (one == null) all.Add(one = new Holder { Key = key, Path = path, Name = list[i].type == 3 || path == null ? list[i].name : DockBar.NameOf(path) }); one.Pids.Add(pid);
            }
            return all;
        }
        finally { RmEndSession(h); }
    }
    // its window, best the one with the file's name in the title. On the UI thread: the list of windows is the dock's
    public static IntPtr Window(Holder o, string file, out string app)
    {
        app = null; IntPtr best = IntPtr.Zero; string name = Path.GetFileNameWithoutExtension(file);
        foreach (var w in DockBar.OpenWindows())
        {
            uint pid; Native.GetWindowThreadProcessId(w.Key, out pid); if (!o.Pids.Contains((int)pid) && !(o.Path != null && string.Equals(w.Value, o.Path, StringComparison.OrdinalIgnoreCase))) continue;
            var t = new StringBuilder(300); Native.GetWindowText(w.Key, t, 300); bool says = t.ToString().IndexOf(name, StringComparison.CurrentCultureIgnoreCase) >= 0; if (best == IntPtr.Zero || says) { best = w.Key; app = w.Value; } if (says) break;
        }
        return best;
    }
    internal static string Says(List<string> names, int shown) { return names.Count == 0 ? "Nothing has it open. It's free." : names.Count == 1 ? names[0] + " has it open" : names.Count <= shown ? names.Count + " programs have it open" : "Also open in " + string.Join(", ", names.Skip(shown).Take(3)) + (names.Count > shown + 3 ? " and " + (names.Count - shown - 3) + " more" : ""); }

    internal static void Test(Action<string, bool> check, string dir)
    {
        string f = Path.Combine(dir, "held.txt"); bool held, free; int me = Process.GetCurrentProcess().Id; using (File.Create(f)) held = Task.Run(() => Ask(f)).Result.Any(h => h.Pids.Contains(me)); free = Task.Run(() => Ask(f)).Result.Count == 0;
        check("who uses it: an open file names its program, a closed one is free", held && free); check("who uses it: what the line says", Says(new List<string>(), 4).StartsWith("Nothing") && Says(new List<string> { "Word" }, 4) == "Word has it open" && Says("abcdefghi".Select(c => c.ToString()).ToList(), 4) == "Also open in e, f, g and 2 more");
    }
}

class WhoPanel : DropPanel
{
    readonly string file; readonly ThreadScene scene; readonly TextBlock says = UI.Text("Looking\u2026", 13, UI.White, FontWeights.SemiBold); readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; bool busy, gone;
    public WhoPanel(string file) : base(380)
    {
        this.file = file; Tag = file; var t = Kit.Title("Who is using it?"); t.Margin = new Thickness(2, 0, 0, 2); Body.Children.Add(t); var name = UI.Text(Path.GetFileName(file), 12, UI.Grey, FontWeights.Normal); name.Margin = new Thickness(2, 0, 0, 0); name.ToolTip = file; Body.Children.Add(name);
        scene = new ThreadScene(ShellIcon.Get(file)); Body.Children.Add(scene); says.HorizontalAlignment = HorizontalAlignment.Center; says.TextAlignment = TextAlignment.Center; says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(4, 0, 4, 2); Body.Children.Add(says);
        Loaded += (s, e) => { Ask(); look.Start(); }; Closed += (s, e) => { gone = true; look.Stop(); }; look.Tick += (s, e) => Ask();   // Windows tells nobody when a file is let go, so it is asked again, only while this panel is open
    }
    async void Ask()
    {
        if (busy) return; busy = true;
        try { var all = await Task.Run(() => WhoUses.Ask(file)); if (!gone) Show(all); }
        catch (Exception e) { look.Stop(); App.Log("who uses it: " + e.Message); if (!gone) Tell("Windows can't say for this file."); }
        finally { busy = false; }
    }
    const int Most = 4;
    internal void Show(List<WhoUses.Holder> all)
    {
        var them = new List<ThreadScene.App_>();
        foreach (var o in all.Take(Most))
        {
            var known = scene.Find(o.Key); if (known != null) { them.Add(known); continue; } string app; IntPtr w = WhoUses.Window(o, file, out app); ImageSource pic = null; try { if ((app ?? o.Path) != null) pic = ShellIcon.Get(app ?? o.Path, 96); } catch (Exception) { }
            them.Add(scene.Make(o.Key, o.Name, pic, w == IntPtr.Zero ? (Action)null : () => { Close(); App.Bring(w); }));
        }
        scene.Set(them, all.Count == 0); Tell(WhoUses.Says(all.Select(o => o.Name).ToList(), Most));
    }
    internal void Rest() { while (scene.Step(.01)) { } scene.Hold(); says.BeginAnimation(OpacityProperty, null); says.Opacity = 1; }
    void Tell(string t)
    {
        if (says.Text == t) return; says.Text = t; says.BeginAnimation(OpacityProperty, null); says.Opacity = 0; UI.Animate(says, OpacityProperty, 1, 220);
    }

    // moments side by side: threads grow, take hold, one lets go, then the last
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); var apps = new[] { Tuple.Create("File Explorer", Path.Combine(win, "explorer.exe")), Tuple.Create("Notepad", Path.Combine(win, "notepad.exe")), Tuple.Create("Registry Editor", Path.Combine(win, "regedit.exe")) };
        foreach (double at in new[] { .1, .2, .32, .9, 1.08, 1.2, 1.9, 2.5 })
        {
            var s = new ThreadScene(ShellIcon.Get(Path.Combine(win, "win.ini"))); var them = apps.Select((a, i) => s.Make(a.Item1, a.Item1, ShellIcon.Get(a.Item2, 96), i == 2 ? (Action)null : () => { })).ToList(); s.Set(them, false); bool one = false, none = false;
            for (double t = 0; t < at; t += .005) { if (t >= 1 && !one) { one = true; s.Set(them.Where((a, i) => i != 1).ToList(), false); } if (t >= 1.75 && !none) { none = true; s.Set(new List<ThreadScene.App_>(), true); } s.Step(.005); } s.Hold();
            g.Children.Add(new Border { Background = UI.Panel, CornerRadius = new CornerRadius(20), Margin = new Thickness(4), Child = s });
        }
        return new Window { Content = g };
    }
}

// The file hangs above, a thread runs down to every program that holds it. A new one is caught with a tug; one that lets go drops away, its thread whips back up and the file,
// lighter now, hops. When the last is off, the file is free: a tick and one ring of light.
class ThreadScene : Canvas
{
    const double Wide = 344, High = 246, FileX = Wide / 2, FileY = 50, FileR = 36, AppY = 156, AppR = 25;
    public class App_ { public string Key; internal StackPanel View; internal DrawingVisual Thread = new DrawingVisual(); internal KeyCaps.Spring X, Y = new KeyCaps.Spring(-16, 330, 17), S = new KeyCaps.Spring(.4, 420, 20), Sway = new KeyCaps.Spring(0, 260, 9); internal double Wait, Long, O; internal bool Gone, Caught, Placed; internal readonly TranslateTransform At = new TranslateTransform(); internal readonly ScaleTransform Size = new ScaleTransform(); internal readonly RotateTransform Turn = new RotateTransform(); }
    class Lines : FrameworkElement { public readonly VisualCollection Kids; public Lines() { Kids = new VisualCollection(this); IsHitTestVisible = false; } protected override int VisualChildrenCount { get { return Kids == null ? 0 : Kids.Count; } } protected override Visual GetVisualChild(int i) { return Kids[i]; } }
    readonly List<App_> apps = new List<App_>(); readonly Lines lines = new Lines(); readonly Border tile, tick; readonly ClickRing ring = new ClickRing(190); readonly SpringRun run; readonly TranslateTransform fileAt = new TranslateTransform(); readonly ScaleTransform tickSize = new ScaleTransform(0, 0);
    KeyCaps.Spring y = new KeyCaps.Spring(0, 300, 13), t = new KeyCaps.Spring(0, 420, 17); bool free; readonly Pen under, line, shine; readonly Brush knot;

    public ThreadScene(ImageSource icon)
    {
        Width = Wide; Height = High; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); Color a = Theme.Shade(Theme.Accent, .35, 0xFF);
        under = Line(UI.B(0x50000000), 3.6); var fade = new LinearGradientBrush(Colors.White, a, 90); fade.Freeze(); line = Line(fade, 1.9); shine = Line(UI.B(0x80FFFFFF), .7); knot = new SolidColorBrush(a); knot.Freeze();
        tile = Glass(FileR, 20, icon, 46); tile.RenderTransform = fileAt; SetLeft(tile, FileX - FileR); SetTop(tile, FileY - FileR); SetLeft(ring, FileX - 95); SetTop(ring, FileY - 95); ring.RenderTransform = fileAt;
        tick = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = UI.Accent, BorderBrush = UI.B(0x66FFFFFF), BorderThickness = new Thickness(1), Child = UI.Glyph("\uE73E", 12, UI.OnAccent), RenderTransform = new TransformGroup { Children = { tickSize, fileAt } }, RenderTransformOrigin = new Point(.5, .5) }; SetLeft(tick, FileX + FileR - 18); SetTop(tick, FileY + FileR - 18);
        Children.Add(ring); Children.Add(lines); Children.Add(tile); Children.Add(tick);
    }
    static Pen Line(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
    static Border Glass(double half, double round, ImageSource icon, double size)
    {
        var back = new LinearGradientBrush(Color.FromArgb(0x40, 255, 255, 255), Color.FromArgb(0x14, 255, 255, 255), 90); back.Freeze(); var edge = new LinearGradientBrush(Color.FromArgb(0x70, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255), 90); edge.Freeze();
        var pic = new Image { Source = icon, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        return new Border { Width = half * 2, Height = half * 2, CornerRadius = new CornerRadius(round), Background = back, BorderBrush = edge, BorderThickness = new Thickness(1), Child = icon == null ? (UIElement)UI.Glyph("\uE756", size * .6, UI.White) : pic };
    }

    public App_ Find(string key) { return apps.FirstOrDefault(a => a.Key == key && !a.Gone); }
    public App_ Make(string key, string name, ImageSource icon, Action go)
    {
        var a = new App_ { Key = key, X = new KeyCaps.Spring(FileX, 300, 24) }; a.S.To = 1; var g = Glass(AppR, 15, icon, 32); g.HorizontalAlignment = HorizontalAlignment.Center; g.RenderTransform = new TransformGroup { Children = { a.Size, a.Turn } }; g.RenderTransformOrigin = new Point(.5, .5);
        var n = UI.Text(name, 11.5, UI.White, FontWeights.Normal); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(2, 5, 2, 4); n.ToolTip = name; a.View = new StackPanel { Width = 86, Children = { g, n }, RenderTransform = a.At, Opacity = 0, Background = Brushes.Transparent };
        if (go != null) { var b = UI.Clickable(new Border { Child = UI.Text("Go to app", 11, UI.White, FontWeights.SemiBold), Padding = new Thickness(9, 4, 9, 4) }, 11, go, null); b.Background = UI.Tile; b.HorizontalAlignment = HorizontalAlignment.Center; a.View.Children.Add(b); }
        else { var no = UI.Text("no window", 11, UI.Grey, FontWeights.Normal); no.HorizontalAlignment = HorizontalAlignment.Center; no.Margin = new Thickness(0, 3, 0, 0); a.View.Children.Add(no); }
        a.View.MouseEnter += (s, e) => { a.Sway.V += 190; a.S.To = 1.07; run.Go(); }; a.View.MouseLeave += (s, e) => { a.S.To = 1; run.Go(); }; SetTop(a.View, AppY - AppR); return a;   // the thread is plucked
    }
    public void Set(List<App_> them, bool nobody)
    {
        foreach (var a in apps) if (!a.Gone && !them.Contains(a)) { a.Gone = true; a.View.IsHitTestVisible = false; a.Sway.V += (a.X.Is < FileX ? -1 : 1) * 900; y.V -= 150; }
        int i = 0, fresh = 0; double each = Math.Min(100, Wide / Math.Max(1, them.Count));
        foreach (var a in them) { a.X.To = FileX + (i++ - (them.Count - 1) / 2.0) * each; if (a.Placed) continue; a.Placed = true; a.Wait = .06 + .08 * fresh++; a.X.Is = a.X.To; apps.Add(a); lines.Kids.Add(a.Thread); Children.Add(a.View); }
        if (nobody != free) { free = nobody; t.To = free ? 1 : 0; y.To = free ? 54 : 0; if (free) { ring.Play(true); y.V -= 160; } } run.Go();
    }
    internal void Hold() { run.Stop(); }
    internal bool Step(double time)
    {
        for (double left = time; left > 0; left -= .004)
        {
            double dt = Math.Min(.004, left); y.Step(dt); t.Step(dt);
            foreach (var a in apps)
            {
                if (a.Wait > 0) { a.Wait -= dt; continue; }
                a.Long = a.Gone ? Math.Max(0, a.Long - dt / .2) : Math.Min(1, a.Long + dt / .2); if (a.Long >= 1 && !a.Caught) { a.Caught = true; a.Sway.V += 520; y.V += 85; }   // it takes hold: a tug at the file
                a.X.Step(dt); a.Sway.Step(dt); if (!a.Caught) continue; a.Y.To = a.Gone ? 34 : 0; if (a.Gone) a.S.To = .8; a.Y.Step(dt); a.S.Step(dt); a.O = Math.Max(0, Math.Min(1, a.O + (a.Gone ? -dt / .22 : dt / .1)));
            }
        }
        foreach (var a in apps.Where(a => a.Gone && a.O <= 0 && a.Long <= 0).ToList()) { apps.Remove(a); lines.Kids.Remove(a.Thread); Children.Remove(a.View); }
        bool rests = y.Rests && t.Rests && apps.All(a => a.Wait <= 0 && !a.Gone && a.Caught && a.O >= 1 && a.X.Rests && a.Y.Rests && a.S.Rests && a.Sway.Rests); if (rests) { y.Land(); t.Land(); foreach (var a in apps) { a.X.Land(); a.Y.Land(); a.S.Land(); a.Sway.Land(); } }
        Pose(); return !rests;
    }
    void Pose()
    {
        fileAt.Y = y.Is; tickSize.ScaleX = tickSize.ScaleY = Math.Max(0, t.Is); tick.Opacity = Math.Max(0, Math.Min(1, t.Is * 2));
        foreach (var a in apps)
        {
            a.At.X = a.X.Is - 43; a.At.Y = a.Y.Is; a.Size.ScaleX = a.Size.ScaleY = Math.Max(.1, a.S.Is); a.Turn.Angle = a.Gone ? a.Y.Is * (a.X.Is < FileX ? -.5 : .5) : a.Sway.Is * .12; a.View.Opacity = a.O;
            using (var d = a.Thread.RenderOpen())
            {
                if (a.Wait > 0 || a.Long <= 0) continue; double l = 1 - (1 - a.Long) * (1 - a.Long), sw = a.Sway.Is;
                Point p0 = new Point(FileX + (a.X.Is - FileX) * .16, FileY + FileR + y.Is), p3 = new Point(a.X.Is, AppY - AppR * a.S.Is + (a.Gone ? 0 : a.Y.Is) + (a.Caught ? 0 : AppR * .6)), p1 = new Point(p0.X + sw, p0.Y + 30), p2 = new Point(p3.X - sw * 1.2, p3.Y - 30);
                Point q0 = Mid(p0, p1, l), q1 = Mid(p1, p2, l), q2 = Mid(p2, p3, l), r0 = Mid(q0, q1, l), r1 = Mid(q1, q2, l), end = Mid(r0, r1, l);   // the first part of the curve, as long as the thread is now
                var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p0, false, false); c.BezierTo(q0, r0, end, true, true); } g.Freeze();
                d.PushTransform(low); d.DrawGeometry(null, under, g); d.Pop(); d.DrawGeometry(null, line, g); d.PushTransform(left_); d.DrawGeometry(null, shine, g); d.Pop(); d.DrawEllipse(knot, null, p0, 2.6, 2.6); d.DrawEllipse(knot, null, end, 3.2, 3.2); d.DrawEllipse(Brushes.White, null, new Point(end.X - .8, end.Y - .9), 1, 1);
            }
        }
    }
    static readonly Transform low = Moved(0, 1.6), left_ = Moved(-.5, 0); static Transform Moved(double x, double y) { var t = new TranslateTransform(x, y); t.Freeze(); return t; }
    static Point Mid(Point a, Point b, double t) { return new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }
}
