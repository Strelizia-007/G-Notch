using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using D = System.Drawing;

// While the recorder runs, and only if it was asked for: shortcuts as keycaps at the bottom of the recorded area, and a soft ring at every click. Both are windows
// on the screen, so they are in the video. What is typed never shows: only keys with Ctrl, Alt or Win, and Enter, Tab, Esc, arrows and F-keys, which write nothing.
static class RecordShow
{
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint msg; public IntPtr w, l; public uint time; public int x, y; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint remove);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder to, int n, uint flags, IntPtr layout);

    public static bool KeysOn { get { return Settings.Bool("record.keys", false); } }
    public static bool ClicksOn { get { return Settings.Bool("record.clicks", false); } }

    static uint thread; static ManualResetEvent ready; static Proc proc; static Window caps; static KeyShow show; static Window[] rings; static int next; static D.Rectangle area; static Window bar; static volatile bool clicks, hooked;
    static double Dip { get { return 1 / Scr.K; } }

    public static void Start(D.Rectangle r, Window stopBar)
    {
        Stop(); area = r; bar = stopBar;
        try { if (KeysOn) { Caps(r); Listen(); } if (ClicksOn) { rings = Enumerable.Range(0, 3).Select(i => RingWindow()).ToArray(); clicks = true; } } catch (Exception e) { App.Log("recorded keys: " + e.Message); Stop(); }
    }
    public static void Stop()
    {
        clicks = false; if (ready != null) { if (ready.WaitOne(1000)) PostThreadMessage(thread, 0x12, IntPtr.Zero, IntPtr.Zero); ready = null; }   // WM_QUIT: the thread takes its hook off and ends
        if (caps != null) { caps.Close(); caps = null; show = null; } if (rings != null) { foreach (var w in rings) w.Close(); rings = null; } bar = null;
    }
    // ours that must be seen in the recording, also while everything else of G-Notch is hidden from captures
    public static bool Seen(IntPtr w) { return seen.Contains(w); }
    static readonly HashSet<IntPtr> seen = new HashSet<IntPtr>();
    static Window Clear(double w, double h)
    {
        var o = new Window { Width = w, Height = h, Left = -4000, Top = 0, IsHitTestVisible = false, Focusable = false, Title = "Recorded keys" }; UI.Overlay(o, true); IntPtr me = IntPtr.Zero;
        o.SourceInitialized += (s, e) => { me = new WindowInteropHelper(o).Handle; seen.Add(me); Native.MakeClickThrough(me); }; o.Closed += (s, e) => seen.Remove(me); return o;
    }

    // ---- keys ----
    static void Caps(D.Rectangle r)
    {
        double k = Dip, wide = r.Width * k, high = Math.Max(20, Math.Min(50, r.Height * k * .065)); int bottom = r == Scr.Px ? Math.Min(r.Bottom, App.Free.Bottom) : r.Bottom;
        show = new KeyShow(high, Math.Min(wide, 760)); caps = Clear(show.Width, show.Height); caps.Content = show; caps.Left = r.X * k + (wide - show.Width) / 2; caps.Top = Math.Max(r.Y * k, bottom * k - show.Height - Math.Min(16, r.Height * k * .02)); caps.Show();
        var w = caps; w.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (bar == null || w != caps) return; if (new Rect(bar.Left, bar.Top, bar.ActualWidth, bar.ActualHeight).IntersectsWith(new Rect(w.Left, w.Top, w.Width, w.Height))) bar.Top = Math.Max(Scr.T, w.Top - bar.ActualHeight - 8); }));   // the bar with Stop is not in the video, but you need to see both
    }
    static void Listen()
    {
        var set = ready = new ManualResetEvent(false);
        new Thread(() =>
        {
            MSG m; PeekMessage(out m, IntPtr.Zero, 0, 0, 0); thread = GetCurrentThreadId(); var told = new KeyFilter { Down = k => (GetAsyncKeyState(k) & 0x8000) != 0, Types = Types }; int held = 0; IntPtr hook = IntPtr.Zero;
            proc = (code, w, l) =>
            {
                if (code >= 0)
                {
                    int vk = Marshal.ReadInt32(l), scan = Marshal.ReadInt32(l, 4), flags = Marshal.ReadInt32(l, 8); bool down = (flags & 0x80) == 0; int mods = told.Feed(vk, scan, (flags & 1) != 0, down);
                    if (mods >= 0) { held = vk; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (show != null) show.Press(MyKeys.Names(mods, vk)); })); }
                    else if (!down && vk == held) { held = 0; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (show != null) show.Up(); })); }
                }
                return CallNextHookEx(IntPtr.Zero, code, w, l);
            };
            hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0); if (hook == IntPtr.Zero) App.Log("recorded keys: no keyboard hook"); hooked = hook != IntPtr.Zero; set.Set();
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { } if (hook != IntPtr.Zero && UnhookWindowsHookEx(hook)) hooked = false; if (App.Tracing) App.Log("recorded keys: hook off");
        }) { IsBackground = true, Name = "recorded-keys" }.Start();
    }
    // does Ctrl+Alt with this key write a character here? On many keyboards it is the same as AltGr. (4: asking leaves the keyboard's own state alone)
    static bool Types(int vk, int scan, bool shift)
    {
        uint pid; var s = new byte[256]; s[0x11] = s[0xA2] = s[0x12] = s[0xA5] = 0x80; if (shift) s[0x10] = s[0xA0] = 0x80; var to = new StringBuilder(8);
        int n = ToUnicodeEx((uint)vk, (uint)scan, s, to, 8, 4, GetKeyboardLayout(Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid))); return n < 0 || n > 0 && to.Length > 0 && !char.IsControl(to[0]);
    }

    // ---- clicks: heard from the mouse hook that is there anyway ----
    public static void Mouse(int msg, int x, int y)
    {
        if (!clicks || msg != 0x201 && msg != 0x204 && msg != 0x207 || !area.Contains(x, y)) return; bool left = msg == 0x201; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => Ring(x, y, left)));
    }
    static Window RingWindow() { var w = Clear(ClickRing.Room, ClickRing.Room); w.Content = new ClickRing(ClickRing.Room); w.Show(); return w; }
    static void Ring(int x, int y, bool left)
    {
        if (rings == null || bar != null && bar.IsMouseOver) return; var w = rings[next = (next + 1) % rings.Length]; double k = Dip;   // not for the click on Stop
        w.Left = x * k - ClickRing.Room / 2; w.Top = y * k - ClickRing.Room / 2; ((ClickRing)w.Content).Play(left);
    }

    // ---- the two switches in the recorder's start panel ----
    public static FrameworkElement Choices(bool sound = true)
    {
        var keys = new KeyCaps(24, true, true) { Width = 92 }; var ring = new ClickRing(40) { Width = 40, Height = 40 }; Action<bool> tapKeys = on => { Settings.Set("record.keys", on); if (on) keys.Play(new[] { "Ctrl", "C" }); keys.Opacity = on ? 1 : .45; }, tapRing = on => { Settings.Set("record.clicks", on); if (on) ring.Play(true); ring.Opacity = on ? 1 : .45; };
        keys.Rest(new[] { "Ctrl", "C" }); keys.Opacity = KeysOn ? 1 : .45; ring.Rest(); ring.Opacity = ClicksOn ? 1 : .45;
        Func<FrameworkElement, string, string, bool, Action<bool>, FrameworkElement> row = (pic, name, says, on, set) =>
        {
            var d = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = true }; pic.VerticalAlignment = VerticalAlignment.Center; var left = new Grid { Width = 100, Height = 40, Children = { pic } }; pic.HorizontalAlignment = HorizontalAlignment.Center;
            var knob = Set.Switch(on, set); var sw = new Grid { Children = { new Border { Background = UI.B(0x38FFFFFF), CornerRadius = new CornerRadius(13) }, knob } }; sw.VerticalAlignment = VerticalAlignment.Center; sw.Margin = new Thickness(14, 0, 2, 0); System.Windows.Automation.AutomationProperties.SetName(knob, name); DockPanel.SetDock(left, System.Windows.Controls.Dock.Left); DockPanel.SetDock(sw, System.Windows.Controls.Dock.Right);
            var t = UI.Text(name, 13, UI.White, FontWeights.SemiBold); var m = UI.Text(says, 11.5, UI.Grey, FontWeights.Normal); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Children = { t, m } }; d.Children.Add(left); d.Children.Add(sw); d.Children.Add(words); return d;
        };
        var all = new StackPanel { Width = 390, Cursor = Cursors.Arrow, Background = Brushes.Transparent, Margin = new Thickness(0, 10, 0, 0) }; all.Children.Add(new Border { Height = 1, Background = UI.B(0x22FFFFFF), Margin = new Thickness(0, 2, 0, 2) });
        all.Children.Add(row(keys, "Show shortcuts", "Ctrl, Alt and Win keys. Never what you type.", KeysOn, tapKeys)); all.Children.Add(row(ring, "Show clicks", "A soft ring where you click", ClicksOn, tapRing)); if (sound) foreach (var x in new[] { new[] { "record.sound", "\uE767", "Record the PC's sound", "Music, videos, calls: all that plays" }, new[] { "record.voice", "\uE720", "Record your voice", "From your microphone" } }) { string key = x[0]; var g = UI.Glyph(x[1], 22, UI.White); bool is_ = Settings.Bool(key, false); g.Opacity = is_ ? 1 : .45; all.Children.Add(row(g, x[2], x[3], is_, on => { Settings.Set(key, on); g.Opacity = on ? 1 : .45; })); }
        if (sound) { var reel = Kit.Pill("Phone shape, for reels", () => { var w = Window.GetWindow(all); if (w != null) w.Close(); var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) }; wait.Tick += (a, b) => { wait.Stop(); Recorder.Reel(); }; wait.Start(); }); reel.ToolTip = "The strip around the notch, as a 1080 \u00D7 1920 video"; reel.HorizontalAlignment = HorizontalAlignment.Center; reel.Margin = new Thickness(0, 14, 0, 0); all.Children.Add(reel); }
        all.MouseLeftButtonDown += (s, e) => e.Handled = true; all.MouseLeftButtonUp += (s, e) => e.Handled = true; return all;   // a click here is not the start of an area
    }

    // for tests: "ctrl+shift+s x3" the way the hook would say it, on a made-up area
    static DispatcherTimer trying;
    public static void Try(string what)
    {
        if (what == "off") { Stop(); return; } if (caps == null) { var all = Scr.Px; area = all; Caps(all); rings = new[] { RingWindow() }; }
        var said = new Queue<string>(what.Split(' ')); if (trying != null) trying.Stop(); var t = trying = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
        t.Tick += (s, e) => { if (said.Count == 0 || show == null) { t.Stop(); return; } string one = said.Dequeue(); if (one == "click") { if (rings == null) return; var a = area; next = 0; rings[0].Left = (a.X + a.Width / 2) * Dip; rings[0].Top = (a.Y + a.Height / 2) * Dip; ((ClickRing)rings[0].Content).Play(true); return; } show.Press(one.Split('+').ToList()); show.Up(); }; t.Start();
    }

    internal static void Test(Action<string, bool> check)
    {
        var down = new HashSet<int>(); var f = new KeyFilter { Down = down.Contains, Types = (vk, scan, shift) => vk == 0x51 };   // this keyboard writes @ with Ctrl+Alt+Q
        Func<int, int, bool, int> hit = (vk, scan, ext) => { int r = f.Feed(vk, scan, ext, true); down.Add(vk); f.Feed(vk, scan, ext, false); down.Remove(vk); return r; }; Func<int[], int, int> with = (mods, vk) => { foreach (int m in mods) { f.Feed(m, m == 0xA2 ? 0x1D : 0, false, true); down.Add(m); } int r = hit(vk, 0, false); foreach (int m in mods) { down.Remove(m); f.Feed(m, 0, false, false); } return r; };
        check("recorded keys: what is typed never shows", Enumerable.Range(0x30, 43).Concat(Enumerable.Range(0x60, 16)).Concat(Enumerable.Range(0xBA, 40)).Concat(new[] { 0x08, 0x20, 0x2E, 0xE5, 0xE7, 0xE8 }).All(k => hit(k, 0, false) < 0 && with(new[] { 0xA0 }, k) < 0));
        check("recorded keys: shortcuts and keys that write nothing do", with(new[] { 0xA2 }, 0x43) == MyKeys.Ctrl && with(new[] { 0xA2, 0xA0 }, 0x53) == (MyKeys.Ctrl | MyKeys.Shift) && with(new[] { 0x5B }, 0x45) == MyKeys.Win && with(new[] { 0xA4 }, 0x09) == MyKeys.Alt && with(new[] { 0xA2, 0xA4 }, 0x54) == (MyKeys.Ctrl | MyKeys.Alt) && new[] { 0x0D, 0x09, 0x1B, 0x25, 0x70, 0x7B }.All(k => hit(k, 0, true) == 0));
        f.Feed(0xA2, 0x21D, false, true); down.Add(0xA2); f.Feed(0xA5, 0x38, true, true); down.Add(0xA5); int euro = hit(0x45, 0, false), enter = hit(0x0D, 0, false); down.Clear(); f.Feed(0xA2, 0x21D, false, false); f.Feed(0xA5, 0x38, true, false);
        check("recorded keys: AltGr is not Ctrl+Alt, nor is Ctrl+Alt that writes a character", euro < 0 && enter == 0 && with(new[] { 0xA2, 0xA4 }, 0x51) < 0 && with(new[] { 0xA5 }, 0x46) == MyKeys.Alt);
        f.Feed(0xA2, 0x1D, false, true); down.Add(0xA2); f.Feed(0x43, 0, false, true); down.Add(0x43); int again = f.Feed(0x43, 0, false, true); down.Clear();
        check("recorded keys: holding a key is one press, a Ctrl let go unseen doesn't stick, Alt codes stay out", again < 0 && hit(0x50, 0, false) < 0 && with(new[] { 0xA4 }, 0x61) < 0 && with(new[] { 0xA4 }, 0x25) < 0);
        Listen(); ready.WaitOne(2000); bool heard = hooked; Stop(); for (int i = 0; hooked && i < 100; i++) Thread.Sleep(10); var w = Clear(8, 8); bool stays; try { Private.Turn(true); w.Show(); System.Windows.Forms.Application.DoEvents(); stays = !Private.Hidden(new WindowInteropHelper(w).Handle); } finally { Private.Turn(false); w.Close(); }
        check("recorded keys: the keyboard hook goes when the recording ends, and the keycaps stay in the picture", heard && !hooked && stays && seen.Count == 0);
    }
}

// Which keys may be shown. Whether a modifier is down is asked of Windows every time, never remembered: one let go behind the lock screen would make plain letters look like shortcuts.
class KeyFilter
{
    public Func<int, bool> Down; public Func<int, int, bool, bool> Types; bool altGr;
    // the modifiers of a new press that may be shown, or -1
    public int Feed(int vk, int scan, bool extended, bool down)
    {
        if (vk == 0xA2 && (scan & 0x200) != 0) { if (down) altGr = true; return -1; }   // Windows puts this Ctrl before every AltGr; no real key has that code
        if (vk == 0xA5 && !down) altGr = false; if (!down || MyKeys.ModOf(vk) != 0 || Down(vk)) return -1; if (altGr && !Down(0xA5)) altGr = false;
        int mods = (Down(0xA3) || Down(0xA2) && !altGr ? MyKeys.Ctrl : 0) | (Down(0xA4) || Down(0xA5) && !altGr ? MyKeys.Alt : 0) | (Down(0xA0) || Down(0xA1) ? MyKeys.Shift : 0) | (Down(0x5B) || Down(0x5C) ? MyKeys.Win : 0);
        bool ctrl = (mods & MyKeys.Ctrl) != 0, alt = (mods & MyKeys.Alt) != 0, win = (mods & MyKeys.Win) != 0;
        if (alt && !ctrl && !win && (vk >= 0x60 && vk <= 0x6F || !extended && (vk >= 0x21 && vk <= 0x28 || vk == 0x2D || vk == 0x2E || vk == 0x0C))) return -1;   // Alt and the number pad write characters
        if (vk == 0x0D || vk == 0x09 || vk == 0x1B || vk >= 0x25 && vk <= 0x28 || vk >= 0x70 && vk <= 0x87) return mods;
        if (altGr || !ctrl && !alt && !win || vk < 8 || vk == 0x14 || vk == 0x90 || vk == 0x91 || vk >= 0xA6 && vk <= 0xB7 || vk >= 0xE5 || vk == 0x15 || vk == 0x19) return -1;
        return ctrl && alt && !win && Types(vk, scan, (mods & MyKeys.Shift) != 0) ? -1 : mods;
    }
}

// Keycaps on a plate of dark glass that swells to fit them. The same shortcut again presses them once more and counts: x2, x3, each with a bump. It sinks away when nothing more comes.
class KeyShow : Canvas
{
    class Plate : FrameworkElement
    {
        readonly DrawingVisual v = new DrawingVisual(); readonly double high; static readonly Pen edge = MakeEdge(); static readonly Brush glow = Fade(0x2EFFFFFF, 0x00FFFFFF), ground = Fade(0xD0202027, 0xE60C0C11);
        public Plate(double high) { this.high = high; AddVisualChild(v); }
        static Brush Fade(uint a, uint b) { var g = new LinearGradientBrush(UI.B(a).Color, UI.B(b).Color, 90); g.Freeze(); return g; }
        static Pen MakeEdge() { var p = new Pen(Fade(0x70FFFFFF, 0x16FFFFFF), 1); p.Freeze(); return p; }
        protected override int VisualChildrenCount { get { return 1; } }
        protected override Visual GetVisualChild(int i) { return v; }
        public void Draw(double w)
        {
            double r = high * .36; using (var d = v.RenderOpen())
            {
                for (int i = 4; i >= 1; i--) d.DrawRoundedRectangle(UI.B(0x12000000), null, new Rect(-w / 2 - i * 1.5, 1 + i * .4, w + i * 3, high + i * 1.6), r + i * 1.5, r + i * 1.5);
                var all = new Rect(-w / 2, 0, w, high); d.DrawRoundedRectangle(ground, null, all, r, r); d.DrawRoundedRectangle(tint, null, all, r, r); d.DrawRoundedRectangle(glow, null, new Rect(-w / 2 + 2, 1.5, Math.Max(0, w - 4), high * .42), r - 2, r - 2); d.DrawRoundedRectangle(null, edge, Rect.Inflate(all, -.5, -.5), r - .5, r - .5);
            }
        }
        readonly Brush tint = UI.B(0x1E000000u | (uint)(Theme.Accent.R << 16 | Theme.Accent.G << 8 | Theme.Accent.B));
    }
    readonly double high, room; readonly KeyCaps caps; readonly Plate plate; readonly TextBlock count; readonly SpringRun run; readonly Canvas all = new Canvas(); readonly DispatcherTimer rest = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
    readonly ScaleTransform size = new ScaleTransform(), hit = new ScaleTransform(); readonly TranslateTransform at = new TranslateTransform(), side = new TranslateTransform(), mark = new TranslateTransform();
    KeyCaps.Spring wide = new KeyCaps.Spring(60, 420, 28), big = new KeyCaps.Spring(.8, 440, 23), y = new KeyCaps.Spring(16, 420, 25), bump = new KeyCaps.Spring(1, 620, 15), shift = new KeyCaps.Spring(0, 420, 28), num = new KeyCaps.Spring(0, 420, 28);
    int times; string said = ""; bool on; double seen, numSeen, since, join = -1; double Pad { get { return high * .3; } }

    public KeyShow(double high, double wideAtMost)
    {
        this.high = high; Width = room = wideAtMost; Height = high * 1.6 + 30; IsHitTestVisible = false; caps = new KeyCaps(high, true, true) { Width = 2000 }; SetLeft(caps, -1000); SetTop(caps, Pad - 4); caps.RenderTransform = side; plate = new Plate(high + 2 * Pad - 2);
        count = UI.Text("", high * .5, UI.White, FontWeights.Bold); count.RenderTransformOrigin = new Point(.5, .5); count.RenderTransform = new TransformGroup { Children = { hit, mark } }; count.Opacity = 0; System.Windows.Documents.Typography.SetNumeralAlignment(count, FontNumeralAlignment.Tabular);
        count.Width = high * 1.6; count.TextAlignment = TextAlignment.Center; SetLeft(count, -high * .8); SetTop(count, Pad + high * .13); all.Children.Add(plate); all.Children.Add(caps); all.Children.Add(count); size.CenterY = high * .8; all.RenderTransform = new TransformGroup { Children = { size, at } }; all.Opacity = 0; Children.Add(all);
        run = new SpringRun(Step); rest.Tick += (s, e) => Rest(); Unloaded += (s, e) => { run.Stop(); rest.Stop(); };
    }
    public void Press(List<string> keys)
    {
        string now = string.Join("+", keys); since = 0; rest.Stop(); rest.Start(); if (on && now == said) { times++; count.Text = "\u00D7" + times; if (times == 2) bump.Is = .3; bump.V = times == 2 ? 6 : 9; y.V += 90; caps.Tap(); }
        else { bool fresh = !on; times = 1; said = now; join = -1; on = true; caps.Hold(keys, keys[keys.Count - 1]); if (fresh) { wide.Is = caps.Wide * .92; wide.V = 0; } }
        Aim(); if (times == 2) num.Is = num.To + high * .28; run.Go();
    }
    public void Up() { if (!on) return; join = Math.Max(.01, .2 - since); rest.Stop(); rest.Start(); run.Go(); }
    internal void Rest() { rest.Stop(); on = false; said = ""; join = -1; caps.Clear(); Aim(); run.Go(); }
    void Aim()
    {
        double c = Math.Max(high, caps.Wide), n = times > 1 ? high * .5 + count.Text.Length * high * .2 : 0; if (on) { wide.To = c + n + 2 * Pad; shift.To = -n / 2; num.To = c / 2 + high * .1; }
        big.To = (on ? 1 : .86) * Math.Min(1, (room - 14) / Math.Max(1, wide.To)); y.To = on ? 0 : 10;
    }
    internal bool Step(double time)
    {
        since += time; if (join > 0 && (join -= time) <= 0) { join = -1; caps.Join(); Aim(); }
        for (double left = time; left > 0; left -= .004) { double dt = Math.Min(.004, left); wide.Step(dt); big.Step(dt); y.Step(dt); bump.Step(dt); shift.Step(dt); num.Step(dt); }
        seen = Math.Max(0, Math.Min(1, seen + (on ? time / .1 : -time / .17))); numSeen = Math.Max(0, Math.Min(1, numSeen + (on && times > 1 ? time / .09 : -time / .1)));
        bool moves = join > 0 || seen != (on ? 1 : 0) || numSeen != (on && times > 1 ? 1 : 0) || !(wide.Rests && big.Rests && y.Rests && bump.Rests && shift.Rests && num.Rests); if (!moves) { wide.Land(); big.Land(); y.Land(); bump.Land(); shift.Land(); num.Land(); }
        Pose(); return moves;
    }
    void Pose()
    {
        plate.Draw(Math.Max(high, wide.Is)); size.ScaleX = size.ScaleY = Math.Max(.2, big.Is); at.X = room / 2; at.Y = 12 + y.Is; side.X = shift.Is; mark.X = num.Is; hit.ScaleX = hit.ScaleY = Math.Max(.1, bump.Is); all.Opacity = seen; count.Opacity = numSeen;
    }

    // moments side by side: a shortcut arrives, is pressed, joins, comes twice more, another takes its place, and it leaves
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (double t in new[] { .05, .11, .2, .42, .72, .98, 1.3, 1.92 })
        {
            var k = new KeyShow(46, 300); var had = new KeyCaps[] { k.caps }; Action<double, double, Action> when = (a, b, act) => { if (a < b && a + .005 >= b) act(); };
            k.Measure(new Size(300, 200)); k.Arrange(new Rect(0, 0, 300, k.Height));
            for (double x = 0; x < t; x += .005) { double now = x; when(now, .005, () => { k.Press(new List<string> { "Ctrl", "Z" }); k.Up(); }); when(now, .66, () => { k.Press(new List<string> { "Ctrl", "Z" }); k.Up(); }); when(now, .9, () => { k.Press(new List<string> { "Ctrl", "Z" }); k.Up(); }); when(now, 1.2, () => { k.Press(new List<string> { "Ctrl", "Shift", "S" }); k.Up(); }); when(now, 1.84, k.Rest); k.run.Stop(); k.rest.Stop(); k.Step(.005); k.caps.Step(.005); k.UpdateLayout(); }
            g.Children.Add(new Border { Background = App.Dusk_, Margin = new Thickness(3), Child = k, ClipToBounds = true });
        }
        return new Window { Content = g };
    }
}

// A soft ring where the mouse went down: a drop of light is pressed flat, a thin glass ring springs out of it and a second one follows, thinner.
class ClickRing : FrameworkElement
{
    public const double Room = 116; readonly DrawingVisual light = new DrawingVisual(), ring = new DrawingVisual(), late = new DrawingVisual(); readonly ScaleTransform a = new ScaleTransform(), b = new ScaleTransform(), c = new ScaleTransform(); readonly ContainerVisual all = new ContainerVisual(); readonly SpringRun run; readonly double room; double t; bool drawnLeft;
    KeyCaps.Spring out1 = new KeyCaps.Spring(.3, 230, 17), press = new KeyCaps.Spring(1, 700, 26);
    public ClickRing(double room)
    {
        this.room = room; IsHitTestVisible = false; AddVisualChild(all); all.Children.Add(light); all.Children.Add(late); all.Children.Add(ring); all.Transform = new TransformGroup { Children = { new ScaleTransform(room / Room, room / Room), new TranslateTransform(room / 2, room / 2) } }; light.Transform = a; ring.Transform = b; late.Transform = c;
        run = new SpringRun(Step); Draw(true); light.Opacity = ring.Opacity = late.Opacity = 0; Unloaded += (s, e) => run.Stop();
    }
    protected override int VisualChildrenCount { get { return 1; } }
    protected override Visual GetVisualChild(int i) { return all; }
    void Draw(bool left)
    {
        drawnLeft = left; var k = left ? Theme.Shade(Theme.Accent, .25, 0xFF) : Colors.White; Func<byte, Color> with = o => Color.FromArgb(o, k.R, k.G, k.B);
        var soft = new RadialGradientBrush(new GradientStopCollection { new GradientStop(with(150), 0), new GradientStop(with(96), .55), new GradientStop(with(0), 1) }); soft.Freeze(); using (var d = light.RenderOpen()) d.DrawEllipse(soft, null, new Point(), 26, 26);
        var rim = new LinearGradientBrush(Colors.White, k, 60); rim.Freeze(); var line = new Pen(rim, 3); line.Freeze(); var under = new Pen(UI.B(0x38000000), 5); under.Freeze(); using (var d = ring.RenderOpen()) { d.DrawEllipse(null, under, new Point(0, .8), 34, 34); d.DrawEllipse(null, line, new Point(), 34, 34); }   // a dark edge under it: seen on white pages too
        var thin = new Pen(new SolidColorBrush(with(190)), 1.6); thin.Freeze(); using (var d = late.RenderOpen()) d.DrawEllipse(null, thin, new Point(), 46, 46);
    }
    public void Play(bool left) { if (left != drawnLeft || left) Draw(left); t = 0; out1.Is = .3; out1.V = 0; out1.To = 1; press.Is = 1.35; press.V = 0; press.To = .8; if (Motions.Any) { run.Go(); return; } bool stays = resting; Rest(); resting = stays; if (!stays) BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { KeyFrames = { new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1, TimeSpan.Zero), new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0, TimeSpan.FromSeconds(.35)) } }); }
    public void Rest() { t = 0; light.Opacity = .7; ring.Opacity = .9; a.ScaleX = a.ScaleY = .8; b.ScaleX = b.ScaleY = 1; late.Opacity = 0; resting = true; }
    bool resting;   // in the start panel it stays to be seen
    internal bool Step(double time)
    {
        t += time; for (double left = time; left > 0; left -= .004) { double dt = Math.Min(.004, left); out1.Step(dt); press.Step(dt); }
        double p = Math.Min(1, t / .5); a.ScaleX = a.ScaleY = press.Is; b.ScaleX = b.ScaleY = Math.Max(.05, out1.Is); c.ScaleX = c.ScaleY = .35 + .75 * (1 - Math.Pow(1 - Math.Max(0, Math.Min(1, (t - .05) / .45)), 3));
        light.Opacity = Math.Min(1, t / .03) * Math.Max(0, 1 - t / .34); ring.Opacity = Math.Min(1, t / .04) * (1 - Math.Pow(p, 2.2)); late.Opacity = t < .05 ? 0 : .8 * Math.Max(0, 1 - (t - .05) / .45); if (p < 1) return true; if (resting) Rest(); return false;
    }
    internal static Window Film()
    {
        var g = new StackPanel { Orientation = Orientation.Horizontal, Background = App.Dusk_ }; foreach (bool left in new[] { true, false }) foreach (double at in new[] { .02, .06, .12, .2, .32 }) { var r = new ClickRing(Room) { Width = Room, Height = Room }; r.Play(left); r.run.Stop(); for (double x = 0; x < at; x += .005) r.Step(.005); g.Children.Add(r); } return new Window { Content = g };
    }
}
