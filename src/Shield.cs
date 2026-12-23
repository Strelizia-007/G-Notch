using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using D = System.Drawing;

// While a focus round runs, an app you picked gets a calm veil when you open it. The veil is a window of ours just above it: the app itself is never touched, and the veil ends with G-Notch.
static class Shield
{
    public const string Key = "shield.apps";   // key, name, key, name... with tabs between
    internal delegate void WinEventProc(IntPtr hook, uint ev, IntPtr w, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint what);
    static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    static readonly WinEventProc proc = (h, ev, w, obj, child, th, t) => Look();   // kept: Windows calls it later
    static readonly Dictionary<IntPtr, Tuple<uint, bool>> known = new Dictionary<IntPtr, Tuple<uint, bool>>(); static string knownFor;
    static IntPtr hook, before; static Veil veil; static bool busy; static DateTime free; static int second;

    public static List<Tuple<string, string>> Picks { get { var p = Settings.Get(Key, "").Split('\t'); return Enumerable.Range(0, p.Length / 2).Select(i => Tuple.Create(p[i * 2], p[i * 2 + 1])).ToList(); } }
    static string pretend; static string Apps { get { return pretend ?? Settings.Get(Key, ""); } }
    static void Keep(IEnumerable<Tuple<string, string>> l) { Settings.Set(Key, string.Join("\t", l.Select(x => x.Item1 + "\t" + x.Item2))); }

    public static void Start() { FocusTimer.Changed += Beat; }
    // four times a second while the timer runs, and never otherwise
    static void Beat()
    {
        bool want = FocusTimer.InRound && Settings.Enabled && Apps.Length > 0;
        if (want && hook == IntPtr.Zero) { free = DateTime.MinValue; before = IntPtr.Zero; hook = SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0); if (hook == IntPtr.Zero) App.Log("shield: no window events"); Look(); }
        else if (!want && hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; known.Clear(); Drop(true); }
        if (hook == IntPtr.Zero) return; if (veil != null) veil.View.Say(Line(FocusTimer.Left));
        if (DateTime.Now.Second != second) { second = DateTime.Now.Second; Look(); }   // a call began or ended, the five minutes are over
    }
    internal static string Line(TimeSpan left) { return "Back to it? " + Math.Max(1, Math.Ceiling(left.TotalMinutes)) + " min left"; }
    internal static bool May(bool round, bool picked, bool own, bool admin, bool call, DateTime now, DateTime until) { return round && picked && !own && !admin && !call && now >= until; }
    // the same app? By its app id, or by what the Start menu says its program is, or by its name (Discord starts through its updater)
    internal static bool Same(string key, string name, string path, string windowId, string startId, string called)
    {
        string id = AppId.IsKey(key) ? key.Substring(AppId.Key("").Length) : key; Func<string, string, bool> eq = (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        if (eq(key, path) || eq(id, windowId)) return true; if (windowId != null && windowId.IndexOf("_crx_", StringComparison.OrdinalIgnoreCase) >= 0) return false;   // a website installed as an app is not its browser
        return eq(id, startId) || eq(name, called);
    }

    static void Look()
    {
        if (hook == IntPtr.Zero) return; var w = GetAncestor(Native.GetForegroundWindow(), 3); if (w == IntPtr.Zero) { Drop(false); return; }   // 3: the window a dialog belongs to
        uint pid; Native.GetWindowThreadProcessId(w, out pid); if (knownFor != Apps) { known.Clear(); knownFor = Apps; }
        Tuple<uint, bool> k; if (pid == me) { Drop(false); return; } if (!known.TryGetValue(w, out k) || k.Item1 != pid) { if (veil != null && veil.Target != w) Drop(false); Learn(w, pid); return; }
        if (!k.Item2) before = w; else Privacy.Refresh();
        if (!May(true, k.Item2, false, k.Item2 && Admin(pid), Privacy.Camera || Privacy.Mic, DateTime.Now, free)) { Drop(false); return; }
        if (veil != null && veil.Target == w) { veil.Place(); return; }
        Drop(false); if (busy || Native.IsIconic(w)) return; var r = Seen(w); if (r.Width < 270 * Scr.K || r.Height < 180 * Scr.K) return;   // a splash screen
        busy = true; Task.Run(() => Frost(r)).ContinueWith(t => App.UI.BeginInvoke(new Action(() =>
        {
            busy = false; if (hook == IntPtr.Zero || veil != null || DateTime.Now < free || GetAncestor(Native.GetForegroundWindow(), 3) != w) return;
            veil = new Veil(w, t.Result, Back, () => { free = DateTime.Now.AddMinutes(5); Drop(true); }, () => Drop(false)); veil.View.Say(Line(FocusTimer.Left));
        })));
    }
    static bool Admin(uint pid) { var p = Native.OpenProcess(0x400, false, pid); if (p == IntPtr.Zero) return true; Native.CloseHandle(p); return false; }   // Windows gives this right only over programs that are not above us
    static void Learn(IntPtr w, uint pid)
    {
        string path; if (busy || !DockBar.OpenWindows().TryGetValue(w, out path)) return; busy = true; var picks = Picks;   // not an app window, or it has no title yet: asked again in a second
        JumpList.Sta("shield", () =>
        {
            bool hit = false; try { JumpList.ReadStart(); string id = AppId.OfWindow(w), start = JumpList.StartId(path), called = DockBar.NameOf(path); hit = picks.Any(p => Same(p.Item1, p.Item2, path, id, start, called)); } catch (Exception e) { App.Log("shield: " + e.Message); }
            App.UI.BeginInvoke(new Action(() => { busy = false; known[w] = Tuple.Create(pid, hit); Look(); }));
        });
    }
    static void Back()
    {
        var w = veil.Target; Drop(false); Native.Minimize(w); if (before == IntPtr.Zero || !Native.IsWindowVisible(before)) return;
        if (Native.IsIconic(before)) Native.Restore(before); Native.Front(before);
    }
    static void Drop(bool open) { if (veil == null) return; var v = veil; veil = null; v.Leave(open); }

    internal static D.Rectangle Seen(IntPtr w) { Native.RECT r; if (DwmGetWindowAttribute(w, 9, out r, 16) == 0) r = Scr.Ours(r); else Native.GetWindowRect(w, out r); return D.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom); }
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT v, int size);
    // what is there now as through frosted glass: a few big soft dots, nothing in it can be read. Only in memory
    static BitmapSource Frost(D.Rectangle r)
    {
        try { using (var all = new D.Bitmap(r.Width, r.Height, D.Imaging.PixelFormat.Format32bppRgb)) { using (var g = D.Graphics.FromImage(all)) g.CopyFromScreen(r.Location, D.Point.Empty, r.Size); return Frost(all); } }
        catch (Exception e) { App.Log("shield: " + e.Message); return null; }
    }
    internal static BitmapSource Frost(D.Bitmap from)
    {
        int w = Math.Max(4, from.Width / 28), h = Math.Max(4, from.Height / 28), s = w * 4; var px = new byte[s * h];
        using (var small = new D.Bitmap(w, h, D.Imaging.PixelFormat.Format32bppRgb))
        {
            using (var g = D.Graphics.FromImage(small)) { g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(from, 0, 0, w, h); }
            var b = small.LockBits(new D.Rectangle(0, 0, w, h), D.Imaging.ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppRgb); Marshal.Copy(b.Scan0, px, 0, px.Length); small.UnlockBits(b);
        }
        for (int pass = 0; pass < 6; pass++)   // each dot with its neighbours: across, then down
        {
            var to = new byte[px.Length]; int step = pass % 2 == 0 ? 4 : s;
            for (int i = 0; i < px.Length; i++) { bool lo = step == 4 ? i % s < 4 : i < s, hi = step == 4 ? i % s >= s - 4 : i >= px.Length - s; to[i] = (byte)((px[lo ? i : i - step] + 2 * px[i] + px[hi ? i : i + step] + 2) / 4); } px = to;
        }
        return Mat.F(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, s));
    }

    // ---- settings ----
    static readonly string[] Webs = { "chrome", "edge", "firefox", "brave", "opera", "vivaldi", "browser" };
    internal static bool Web(string name) { return name.ToLowerInvariant().Split(' ').Any(w => Webs.Contains(w)); }
    public static void Card(StackPanel page, Action again)
    {
        page.Children.Add(Set.Head("Focus shield")); var c = Set.Card(page); var picks = Picks;
        Set.Row(c, "Apps that distract me", "Open one during a focus round and Germu asks you back. You can always take 5 minutes, and nothing is closed." + (picks.Any(p => Web(p.Item2)) ? " With a browser, every website gets the veil: single sites can't be picked." : ""), null);
        var form = new StackPanel { Margin = new Thickness(16, 0, 16, 14) }; var chosen = new WrapPanel(); form.Children.Add(chosen); c.Children.Add(form);
        foreach (var p in picks) { var one = p; var b = Set.Button(p.Item2 + "  \u00D7", () => { Keep(Picks.Where(x => x.Item1 != one.Item1)); again(); }); b.ToolTip = "Take it off the list"; System.Windows.Automation.AutomationProperties.SetName(b, "Remove " + p.Item2); b.Margin = new Thickness(0, 0, 6, 8); chosen.Children.Add(b); }
        var input = Set.Input("Type an app's name", "", 0); var box = Set.Box(input); var hits = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; form.Children.Add(input); form.Children.Add(hits); List<AppCatalog.Entry> apps = null; bool asked = false;
        Action find = () =>
        {
            hits.Children.Clear(); string q = box.Text.Trim(); if (apps == null || q.Length == 0) return; int n = 0;
            foreach (var a in SearchPanel.Apps(apps, q).Where(a => picks.All(p => p.Item1 != a.Key)).Take(5)) { var hit = a; var b = Set.Button(a.Name, () => { Keep(Picks.Concat(new[] { Tuple.Create(hit.Key, hit.Name) })); again(); }, true); b.Margin = new Thickness(0, 0, 6, 0); hits.Children.Add(b); MyKeys.Arrive(b, 35 * n++); }
        };
        box.TextChanged += (s, e) => { find(); if (asked) return; asked = true; JumpList.Sta("apps", () => { var got = AppCatalog.All(); App.UI.BeginInvoke(new Action(() => { apps = got; find(); })); }); };
    }

    internal static void Try(string what)   // shield <words of a window title>: that window counts as picked and a round runs, nothing is kept. shield off
    {
        if (what == "off") { pretend = null; FocusTimer.Reset(); return; }
        pretend = knownFor = "?\t?"; FocusTimer.StartPomodoro();
        foreach (var w in DockBar.OpenWindows().Keys) { var t = new System.Text.StringBuilder(200); Native.GetWindowText(w, t, 200); if (t.ToString().IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) continue; uint pid; Native.GetWindowThreadProcessId(w, out pid); known[w] = Tuple.Create(pid, true); App.Log("shield: waits for that window"); }
    }
    internal static void Test(Action<string, bool> check)
    {
        var now = DateTime.Now; check("shield: only over a picked app in a round, never over calls, admin windows, our own or in the five minutes", May(true, true, false, false, false, now, now) && !May(false, true, false, false, false, now, now) && !May(true, false, false, false, false, now, now) && !May(true, true, true, false, false, now, now) && !May(true, true, false, true, false, now, now) && !May(true, true, false, false, true, now, now) && !May(true, true, false, false, false, now, now.AddSeconds(1)));
        string k = AppId.Key("Chrome"), exe = @"C:\x\chrome.exe"; check("shield: knows the app by id, program or name, and a website app is not its browser", Same(k, "Google Chrome", exe, null, "Chrome", "?") && Same(k, "Google Chrome", exe, "chrome", null, "?") && !Same(k, "Google Chrome", exe, "Chrome._crx_abc", "Chrome", "Google Chrome") && Same(AppId.Key("com.squirrel.Discord"), "Discord", @"C:\d\Discord.exe", null, null, "Discord") && !Same(k, "Google Chrome", @"C:\y.exe", null, null, "Y"));
        check("shield: minutes and browsers", Line(TimeSpan.FromSeconds(701)) == "Back to it? 12 min left" && Line(TimeSpan.FromSeconds(3)) == "Back to it? 1 min left" && Web("Google Chrome") && Web("Microsoft Edge") && !Web("Knowledge Base"));
    }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        using (var b = new D.Bitmap(700, 460)) using (var g = D.Graphics.FromImage(b))   // a made-up app to lie under it
        {
            g.Clear(D.Color.White); g.FillRectangle(D.Brushes.SteelBlue, 0, 0, 700, 60); g.FillRectangle(D.Brushes.WhiteSmoke, 0, 60, 170, 400); g.FillRectangle(D.Brushes.IndianRed, 200, 90, 230, 170); g.FillRectangle(D.Brushes.Goldenrod, 450, 90, 230, 170); g.FillRectangle(D.Brushes.SeaGreen, 200, 280, 480, 150);
            var frost = Frost(b); var m = new System.IO.MemoryStream(); b.Save(m, D.Imaging.ImageFormat.Png); var app = BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); var film = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
            foreach (double at in new[] { .04, .1, .16, .22, .3, .42, 1.5, -.12 })
            {
                var v = new VeilView(frost, () => { }, () => { }) { Width = 350, Height = 230 }; v.Say(Line(TimeSpan.FromMinutes(11.5))); v.Run(Math.Abs(at) < 1 && at > 0 ? at : 1.5); if (at < 0) { v.Open = true; v.Run(-at); }
                film.Children.Add(new Grid { Width = 350, Height = 230, Margin = new Thickness(5), Children = { new Image { Source = app, Stretch = Stretch.Fill }, v } });
            }
            snap(new Window { Content = film }, 4 * 360, System.IO.Path.Combine(dir, "film-shield.png")); var big = new VeilView(frost, () => { }, () => { }) { Height = 460 }; big.Say(Line(TimeSpan.FromMinutes(11.5))); big.Run(2); snap(new Window { Content = big }, 700, System.IO.Path.Combine(dir, "shield.png"));
        }
    }
}

// The window over the app: as large as it, just above it and nothing else, and it never takes the keyboard.
class Veil : Window
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    public readonly IntPtr Target; public readonly VeilView View; readonly Shield.WinEventProc proc; IntPtr hook; readonly Action gone; bool leaving;
    public Veil(IntPtr target, ImageSource frost, Action back, Action five, Action gone)
    {
        Target = target; this.gone = gone; UI.Overlay(this, true); Topmost = false; Title = "Focus shield"; Content = View = new VeilView(frost, back, five); var r = Shield.Seen(target); Left = r.X / Scr.K; Top = r.Y / Scr.K; Width = r.Width / Scr.K; Height = r.Height / Scr.K;
        proc = (h, ev, w, obj, child, th, t) => { if (w != Target || obj != 0) return; if (ev == 0x800B) Place(); else if (ev == 0x8001 || ev == 0x8003) gone(); };   // moved; closed or hidden
        uint pid, tid = Native.GetWindowThreadProcessId(target, out pid); hook = Shield.SetWinEventHook(0x8001, 0x800B, IntPtr.Zero, proc, pid, tid, 0);
        Closed += (s, e) => { if (hook != IntPtr.Zero) Shield.UnhookWinEvent(hook); hook = IntPtr.Zero; }; Show(); Place(); View.Go();
    }
    public void Place()
    {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; if (Native.IsIconic(Target) || !Native.IsWindowVisible(Target)) { if (!leaving) gone(); return; }
        var r = Shield.Seen(Target); bool top = (Native.GetWindowLong(Target, Native.GWL_EXSTYLE) & 8) != 0; var above = Native.GetWindow(Target, 3); View.Round = Native.IsZoomed(Target) ? 0 : 8;
        SetWindowPos(h, above == IntPtr.Zero && top ? (IntPtr)(-1) : above, r.X, r.Y, r.Width, r.Height, 0x10u | (above == h ? 4u : 0));   // never active; between the app and what is above it
    }
    public void Leave(bool open)
    {
        leaving = true; View.IsHitTestVisible = false; if (!Motions.Any) { Close(); return; } View.Open = open; if (open) View.Go();
        var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(open ? 120 : 150)) { BeginTime = TimeSpan.FromMilliseconds(open ? 130 : 0) }; a.Completed += (s, e) => Close(); View.BeginAnimation(OpacityProperty, a);
    }
}

// Two panes of frosted glass slide shut like doors, touch softly, light runs along the seam, and Germu comes up between them. For the five minutes they slide open again.
class VeilView : Grid
{
    readonly TranslateTransform left = new TranslateTransform(), right = new TranslateTransform(), up = new TranslateTransform(); readonly ScaleTransform squash = new ScaleTransform(1, 1); readonly Rectangle seam; readonly Rectangle[] edges = new Rectangle[2]; readonly FrameworkElement dog, words; readonly TextBlock says; readonly SpringRun run;
    KeyCaps.Spring door = new KeyCaps.Spring(1, 190, 22) { To = 0 }, rise = new KeyCaps.Spring(1, 300, 17) { To = 1 }; double age, met = -1; double round = 8; public bool Open;
    public double Round { set { if (round == value) return; round = value; Cut(); } }
    public VeilView(ImageSource frost, Action back, Action five)
    {
        run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); SizeChanged += (s, e) => { Cut(); Pose(); }; var doors = new UniformGrid2(); Children.Add(doors);
        for (int i = 0; i < 2; i++)
        {
            var tint = Mat.F(new LinearGradientBrush(Theme.Shade(Theme.Accent, -.62, 0x96), Theme.Shade(Theme.Accent, -.84, 0xD0), 90)); var pane = new Grid { RenderTransform = i == 0 ? left : right };
            pane.Children.Add(new Rectangle { Fill = frost == null ? UI.B(0xFF1A1A1F) : (Brush)Mat.F(new ImageBrush(frost) { Viewbox = new Rect(i * .5, 0, .5, 1), Stretch = Stretch.Fill }) }); pane.Children.Add(new Rectangle { Fill = tint });
            pane.Children.Add(new Rectangle { Height = 120, VerticalAlignment = VerticalAlignment.Top, Fill = Mat.Down(Color.FromArgb(0x26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) });
            edges[i] = new Rectangle { Width = 1, HorizontalAlignment = i == 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left, Fill = UI.B(0x60FFFFFF) }; pane.Children.Add(edges[i]); doors.Children.Add(pane);
        }
        var c = UI.Accent.Color; seam = new Rectangle { Width = 90, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false, Opacity = 0, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Mat.A(c, 0), 0), new GradientStop(Mat.A(c, .35), .4), new GradientStop(Color.FromArgb(0xE0, 255, 255, 255), .5), new GradientStop(Mat.A(c, .35), .6), new GradientStop(Mat.A(c, 0), 1) }, 0)) }; Children.Add(seam);
        dog = new Image { Source = Mascot.Get(Mood.Tilt, 0), Width = 108, Height = 89, Margin = new Thickness(0, 0, 0, 10), RenderTransformOrigin = new Point(.5, 1), RenderTransform = new TransformGroup { Children = { squash, up } }, Visibility = Settings.MascotOn ? Visibility.Visible : Visibility.Collapsed };
        says = UI.Text("", 21, UI.White, FontWeights.SemiBold); says.HorizontalAlignment = HorizontalAlignment.Center; var b1 = Kit.Pill("Back", back); b1.Background = UI.Accent; ((TextBlock)b1.Child).Foreground = UI.OnAccent; var b2 = Kit.Pill("5 minutes", five); b2.Margin = new Thickness(2, 0, 0, 0);
        foreach (var b in new[] { b1, b2 }) ((FrameworkElement)b.Child).Margin = new Thickness(20, 9, 20, 9); b1.CornerRadius = b2.CornerRadius = new CornerRadius(17); b1.Margin = new Thickness(0, 0, 8, 0);
        words = new StackPanel { Children = { says, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0), Children = { b1, b2 } } } };
        Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(20), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = new StackPanel { Children = { dog, words } } }); Pose();
    }
    class UniformGrid2 : System.Windows.Controls.Primitives.UniformGrid { public UniformGrid2() { Columns = 2; } }
    void Cut() { Clip = Mat.F(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), round, round)); }
    public void Say(string s) { if (says.Text != s) says.Text = s; }
    public void Go() { run.Go(); }
    internal void Run(double s) { for (double t = 0; t < s; t += .004) Step(.004); }
    internal bool Step(double time)
    {
        door.To = Open ? 1.05 : 0;
        for (; time > 0; time -= .004)
        {
            double dt = Math.Min(.004, time); age += dt; door.Step(dt); if (!Open && door.Is < 0) { door.Is = 0; door.V *= -.22; if (met < 0) met = age; }   // the panes bounce off each other
            if (met < 0 && door.Is < .004) met = age; rise.To = met >= 0 && !Open ? 0 : 1; rise.Step(dt);
        }
        bool more = !door.Rests || !rise.Rests || met < 0 || age - met < .7; if (!more) { door.Land(); rise.Land(); } Pose(); return more;
    }
    void Pose()
    {
        double w = ActualWidth > 0 ? ActualWidth : double.IsNaN(Width) ? 700 : Width, half = w / 2; left.X = -half * door.Is; right.X = half * door.Is; double lit = met < 0 ? 0 : age - met; seam.Opacity = met < 0 || Open ? 0 : Math.Min(1, lit / .03) * Math.Exp(-lit * 6.5);
        up.Y = 46 * rise.Is; squash.ScaleY = 1 - .24 * rise.Is; squash.ScaleX = 1 + .12 * rise.Is; edges[0].Opacity = edges[1].Opacity = met < 0 || Open ? 1 : Mat.In(1 - lit / .6); double seen = Mat.In(1.5 - 1.5 * rise.Is); dog.Opacity = seen; words.Opacity = Mat.Ease(.35, 1, seen);
    }
}
