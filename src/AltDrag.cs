using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// Hold Alt and drag anywhere in a window to move it, or with the right button to resize it from the nearest corner. Off by default.
// The mouse hook (ClockDrag) only asks one flag while this is off, and only notes the cursor's place while a window is held:
// a thread that lives for that one drag moves the window, at the speed the app itself can follow.
static class AltDrag
{
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MONITOR { public int size; public Native.RECT all, work; public int flags; }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITOR i);
    [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t, int what, out int v, int size, out int need);
    internal static readonly IntPtr RealPixels = (IntPtr)(-4);   // on screens of different scale Windows would otherwise convert every number
    static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

    public static volatile bool On; static volatile Drag now; static int eaten;   // eaten: buttons whose press the app never saw, so it doesn't get their release either
    public static void Start() { Sync(); Settings.Changed += Sync; }
    static void Sync() { On = Settings.Enabled && Settings.Bool("altdrag.on", false); if (!On && now != null) now.End(); }
    static bool Down(int k) { return (GetAsyncKeyState(k) & 0x8000) != 0; }

    // on the hook's thread. True: the app under the cursor doesn't get this one
    public static bool Mouse(int msg, int x, int y)
    {
        var d = now; if (d != null && d.Ended) d = null;
        if (msg == 0x200) { if (d != null) { if (Down(0x12)) d.To(x, y); else d.End(); } return false; }   // Alt let go ends it too, so a release that got lost (lock screen) can't leave a window on the cursor
        int bit = msg == 0x201 || msg == 0x202 ? 1 : msg == 0x204 || msg == 0x205 ? 2 : 0; if (bit == 0) return false;
        if (msg == 0x202 || msg == 0x205) { if ((eaten & bit) == 0) return false; eaten &= ~bit; if (d != null && d.Button == bit) { d.To(x, y); d.End(); } return true; }
        eaten &= ~bit; if (d != null) { eaten |= bit; return true; }
        if (!Down(0x12) || Down(0x11) || Down(0x10) || Down(0x5B) || Down(0x5C)) return false;
        string why; var h = Target(x, y, bit == 2, out why); if (h == IntPtr.Zero) return false; eaten |= bit; now = new Drag(h, x, y, bit, true); return true;
    }

    // the window that would be moved, or none and why. Only questions that never wait for the app
    internal static IntPtr Target(int x, int y, bool size, out string why)
    {
        var before = SetThreadDpiAwarenessContext(RealPixels);
        try
        {
            var h = GetAncestor(WindowFromPoint(new POINT { X = x, Y = y }), 2); why = "nothing there"; if (h == IntPtr.Zero) return h;
            uint pid; Native.GetWindowThreadProcessId(h, out pid); why = "our own window"; if (pid == me) return IntPtr.Zero;
            var c = new StringBuilder(64); Native.GetClassName(h, c, 64); string n = c.ToString(); int style = Native.GetWindowLong(h, -16);
            why = "not an app's window: " + n; if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Shell_SecondaryTrayWnd" || n == "Ghost" || (style & 0xC40000) == 0) return IntPtr.Zero;   // no title bar and no edge: menus, the Start menu, borderless games
            why = "maximized"; bool big = Native.IsZoomed(h); if (big && size) return IntPtr.Zero; why = "has a fixed size"; if (size && (style & 0x40000) == 0) return IntPtr.Zero;
            Native.RECT r; var m = new MONITOR { size = 40 }; why = "full screen"; if (!Native.GetWindowRect(h, out r)) return IntPtr.Zero; if (!big && GetMonitorInfo(MonitorFromWindow(h, 2), ref m) && Covers(r, m.all)) return IntPtr.Zero;
            why = "a game"; if (Game.IsGame(Native.ProcessPath(pid))) return IntPtr.Zero; why = "runs as administrator"; if (Above(pid)) return IntPtr.Zero; why = null; return h;
        }
        finally { SetThreadDpiAwarenessContext(before); }
    }
    internal static bool Covers(Native.RECT r, Native.RECT m) { return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom; }

    // Windows lets nobody but an administrator move an administrator's window or type into it
    static bool? high;
    internal static bool Above(uint pid) { if (high == null) high = Admin(me); return !high.Value && Admin(pid); }
    static bool Admin(uint pid)
    {
        IntPtr p = Native.OpenProcess(0x1000, false, pid), t; if (p == IntPtr.Zero) return true;
        try { if (!OpenProcessToken(p, 8, out t)) return true; try { int v, n; return !GetTokenInformation(t, 20, out v, 4, out n) || v != 0; } finally { Native.CloseHandle(t); } } finally { Native.CloseHandle(p); }
    }

    // ---- the numbers ----
    // the corner nearest to the cursor follows it, the opposite one stays, and the window never gets smaller than it may be
    internal static Native.RECT Size(Native.RECT r, bool left, bool top, int dx, int dy, int minW, int minH)
    {
        int w = Math.Max(minW, r.Right - r.Left + (left ? -dx : dx)), h = Math.Max(minH, r.Bottom - r.Top + (top ? -dy : dy));
        if (left) r.Left = r.Right - w; else r.Right = r.Left + w; if (top) r.Top = r.Bottom - h; else r.Bottom = r.Top + h; return r;
    }
    // a maximized window comes off the screen's edges with the cursor over the same part of it
    internal static Native.RECT Loose(Native.RECT big, int w, int h, int x, int y)
    {
        int l = x - (int)((long)w * (x - big.Left) / Math.Max(1, big.Right - big.Left)), t = y - (int)((long)h * (y - big.Top) / Math.Max(1, big.Bottom - big.Top)); return new Native.RECT { Left = l, Top = t, Right = l + w, Bottom = t + h };
    }

    internal class Drag
    {
        const uint Quiet = 0x4 | 0x10 | 0x200;   // same depth, no activation
        readonly IntPtr h; readonly int x0, y0; public readonly int Button; readonly bool real; long at; public volatile bool Ended; readonly AutoResetEvent moved = new AutoResetEvent(false); Grip grip; bool left, top;
        public Drag(IntPtr h, int x, int y, int button, bool real) { this.h = h; x0 = x; y0 = y; Button = button; this.real = real; at = Pack(x, y); new Thread(Run) { IsBackground = true, Name = "alt-drag" }.Start(); }
        static long Pack(int x, int y) { return (long)x << 32 | (uint)y; }
        public void To(int x, int y) { Interlocked.Exchange(ref at, Pack(x, y)); moved.Set(); }
        public void End() { Ended = true; moved.Set(); }

        void Run()
        {
            try
            {
                SetThreadDpiAwarenessContext(RealPixels); if (real) { Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero); Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero); }   // the key without a meaning: else Alt let go would open the app's menu bar
                Native.RECT from = new Native.RECT(); bool started = false;
                while (true)
                {
                    moved.WaitOne(); bool end = Ended; long p = Interlocked.Read(ref at); int x = (int)(p >> 32), y = (int)p, dx = x - x0, dy = y - y0;
                    if (!started)
                    {
                        if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5) { if (end) return; continue; }   // a click is not a drag
                        started = true; Native.GetWindowRect(h, out from);
                        if (Button == 1 && Native.IsZoomed(h)) { var big = from; Native.Restore(h); for (int i = 0; i < 40 && Native.IsZoomed(h); i++) Thread.Sleep(10); if (Native.IsZoomed(h)) return; Native.GetWindowRect(h, out from); from = Loose(big, from.Right - from.Left, from.Bottom - from.Top, x0, y0); }
                        left = x0 < (from.Left + from.Right) / 2; top = y0 < (from.Top + from.Bottom) / 2; App.UI.BeginInvoke(new Action(() => { grip = new Grip(Button == 2, left, top); if (SystemParameters.ClientAreaAnimation) grip.Take(Spot); }));
                    }
                    if (Button == 1) { if (!SetWindowPos(h, IntPtr.Zero, from.Left + dx, from.Top + dy, 0, 0, Quiet | 1)) return; }
                    else
                    {
                        var r = Size(from, left, top, dx, dy, 120, 40); if (!SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, Quiet)) return;
                        Native.RECT got; if (Native.GetWindowRect(h, out got) && (got.Right - got.Left > r.Right - r.Left || got.Bottom - got.Top > r.Bottom - r.Top))   // the app's own smallest size: put back against its far corner, or the window would creep away
                        { r = Size(from, left, top, dx, dy, got.Right - got.Left, got.Bottom - got.Top); SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, Quiet); }
                        corner = Pack(left ? r.Left : r.Right, top ? r.Top : r.Bottom);
                    }
                    if (Interlocked.Exchange(ref asked, 1) == 0) App.UI.BeginInvoke(new Action(() => { asked = 0; if (grip != null) grip.Wake(); })); if (end) return;
                }
            }
            catch (Exception e) { App.Log("alt drag: " + e.Message); }
            finally { Ended = true; App.UI.BeginInvoke(new Action(() => { if (grip != null) grip.Release(); })); }
        }
        int asked; long corner;
        Point Spot() { long p = Interlocked.Read(ref at); if (Button == 2) { long q = Interlocked.Read(ref corner); if (q != 0) p = q; } return new Point((int)(p >> 32), (int)p); }
    }

    // --trace: "alt x y dx dy", as if dragged there from that point
    internal static void Try(string[] a, bool size)
    {
        int x = int.Parse(a[1]), y = int.Parse(a[2]), dx = int.Parse(a[3]), dy = int.Parse(a[4]); string why; var h = Target(x, y, size, out why); if (h == IntPtr.Zero) { App.Log("alt drag: no, " + why); return; }
        System.Threading.Tasks.Task.Run(() =>
        {
            var d = new Drag(h, x, y, size ? 2 : 1, false); for (int i = 1; i <= 40; i++) { Thread.Sleep(12); double t = i / 40.0; t = t * t * (3 - 2 * t); d.To(x + (int)(dx * t), y + (int)(dy * t)); }
            Thread.Sleep(80); d.End(); Thread.Sleep(80); Native.RECT r; Native.GetWindowRect(h, out r); App.Log("alt drag: done, now " + r.Left + " " + r.Top + " " + r.Right + " " + r.Bottom);
        });
    }
}

// What holds the window: a small glass knob that lands under the cursor, trails and stretches with the movement, and lets go with one ripple.
// While resizing it is a bracket around the corner that moves. Its own little window, so the big one is never drawn again for it.
class Grip : Window
{
    const double Box = 132; readonly GripMark mark; Func<Point> where; KeyCaps.Spring x = new KeyCaps.Spring(0, 1100, 52), y = new KeyCaps.Spring(0, 1100, 52); TimeSpan last; bool moving; IntPtr me; int px;
    public Grip(bool size, bool left, bool top)
    {
        UI.Overlay(this, true); Width = Height = Box; Content = mark = new GripMark(size, left, top) { Width = Box, Height = Box }; Title = "G-Notch grip"; Left = Top = -4000;
        SourceInitialized += (s, e) => { me = new WindowInteropHelper(this).Handle; Native.MakeClickThrough(me); }; Closed += (s, e) => Stop();
    }
    public void Take(Func<Point> at) { where = at; var p = at(); x.Is = x.To = p.X; y.Is = y.To = p.Y; Show(); Place(); mark.Step(0, 0, 0); Wake(); }
    public void Release() { if (where == null || me == IntPtr.Zero) { Close(); return; } mark.Gone = true; Wake(); }
    public void Wake() { if (moving || me == IntPtr.Zero) return; moving = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }
    void Stop() { if (moving) { moving = false; CompositionTarget.Rendering -= Frame; } }
    void Frame(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == TimeSpan.Zero ? .008 : Math.Min(.05, (now - last).TotalSeconds); last = now;
        var p = where(); x.To = p.X; y.To = p.Y; for (double t = dt; t > 0; t -= .004) { x.Step(Math.Min(.004, t)); y.Step(Math.Min(.004, t)); } Place(); bool more = mark.Step(dt, x.V, y.V);
        if (mark.Gone && !more) { Close(); return; } if (!more && Math.Abs(x.To - x.Is) < .5 && Math.Abs(y.To - y.Is) < .5) Stop();
    }
    void Place()
    {
        var before = AltDrag.SetThreadDpiAwarenessContext(AltDrag.RealPixels);
        try { Native.RECT r; if (Native.GetWindowRect(me, out r) && r.Right > r.Left) px = r.Right - r.Left; AltDrag.SetWindowPos(me, IntPtr.Zero, (int)Math.Round(x.Is) - px / 2, (int)Math.Round(y.Is) - px / 2, 0, 0, 0x1 | 0x4 | 0x10); } finally { AltDrag.SetThreadDpiAwarenessContext(before); }
    }
}

class GripMark : FrameworkElement
{
    const double C = 66, R = 21; readonly VisualCollection kids; readonly DrawingVisual body = new DrawingVisual(), ring = new DrawingVisual(); readonly ContainerVisual all = new ContainerVisual(); readonly DrawingVisual[] arrows = new DrawingVisual[4]; readonly TranslateTransform[] push = new TranslateTransform[4];
    readonly ScaleTransform size = new ScaleTransform(1, 1, C, C), wave = new ScaleTransform(1, 1, C, C); readonly MatrixTransform lean = new MatrixTransform(); readonly bool corner; readonly int sx, sy;
    KeyCaps.Spring s = new KeyCaps.Spring(.25, 560, 24), open = new KeyCaps.Spring(-7, 420, 17), lx = new KeyCaps.Spring(0, 520, 25), ly = new KeyCaps.Spring(0, 520, 25); double o, leave; public bool Gone;
    static T Ice<T>(T f) where T : Freezable { f.Freeze(); return f; }
    static Color A(byte a, Color c) { return Color.FromArgb(a, c.R, c.G, c.B); }

    public GripMark(bool size_, bool left, bool top)
    {
        corner = size_; sx = left ? 1 : -1; sy = top ? 1 : -1; IsHitTestVisible = false; kids = new VisualCollection(this); all.Transform = new TransformGroup { Children = { size, lean } }; ring.Transform = wave; kids.Add(ring); kids.Add(all);
        var a = Theme.Accent; var light = Theme.Shade(a, .45, 255); Point c = new Point(C, C);
        using (var d = ring.RenderOpen())
        {
            var p = Ice(new Pen(Ice(new SolidColorBrush(A(220, light))), 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }); if (corner) d.DrawGeometry(null, p, Bend(6, 26, 15)); else d.DrawEllipse(null, p, c, R, R);
        }
        if (corner)
        {
            using (var d = body.RenderOpen())
            {
                var g = Bend(6, 30, 15); Func<Color, double, Pen> pen = (col, w) => Ice(new Pen(Ice(new SolidColorBrush(col)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round });
                d.DrawGeometry(null, pen(Color.FromArgb(26, 0, 0, 0), 15), g); d.DrawGeometry(null, pen(Color.FromArgb(46, 0, 0, 0), 11.5), g); d.DrawGeometry(null, pen(A(255, Theme.Shade(a, -.35, 255)), 9), g); d.DrawGeometry(null, pen(a, 7.4), g);
                d.PushTransform(new TranslateTransform(-.4, -1.1)); d.DrawGeometry(null, pen(Color.FromArgb(150, 255, 255, 255), 1.5), g); d.Pop();
            }
            all.Children.Add(body); return;
        }
        using (var d = body.RenderOpen())
        {
            for (int i = 4; i >= 1; i--) d.DrawEllipse(UI.B(0x17000000), null, new Point(C, C + 1.5 + i * .5), R + i * 1.5, R + i * 1.5);   // its shadow, softly, drawn once
            d.DrawEllipse(Ice(new RadialGradientBrush(new GradientStopCollection { new GradientStop(A(150, light), 0), new GradientStop(A(165, a), .72), new GradientStop(A(235, Theme.Shade(a, -.3, 255)), 1) }) { GradientOrigin = new Point(.5, .9), Center = new Point(.5, .62), RadiusX = .62, RadiusY = .62 }), null, c, R, R);
            d.DrawEllipse(Ice(new LinearGradientBrush(Color.FromArgb(170, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90)), null, new Point(C, C - R * .42), R * .74, R * .46);   // light from above lies on the glass
            d.DrawEllipse(null, Ice(new Pen(Ice(new LinearGradientBrush(Color.FromArgb(235, 255, 255, 255), Color.FromArgb(70, 255, 255, 255), 90)), 1.2)), c, R - .6, R - .6);
            foreach (int i in new[] { -1, 0, 1 }) d.DrawRoundedRectangle(UI.B(0xE6FFFFFF), null, new Rect(C - 6, C + i * 4.6 - .9, 12, 1.8), .9, .9);   // ribs, to hold on to
        }
        all.Children.Add(body);
        for (int i = 0; i < 4; i++)
        {
            var g = new StreamGeometry(); using (var p = g.Open()) { p.BeginFigure(new Point(C - 5, C - R - 6), false, false); p.LineTo(new Point(C, C - R - 11), true, true); p.LineTo(new Point(C + 5, C - R - 6), true, true); } g.Freeze();
            var v = arrows[i] = new DrawingVisual(); using (var d = v.RenderOpen()) foreach (var pen in new[] { new Pen(UI.B(0x66000000), 5), new Pen(Brushes.White, 2.6) }) { pen.StartLineCap = pen.EndLineCap = PenLineCap.Round; pen.LineJoin = PenLineJoin.Round; pen.Freeze(); d.DrawGeometry(null, pen, g); }
            push[i] = new TranslateTransform(); v.Transform = new TransformGroup { Children = { push[i], new RotateTransform(i * 90, C, C) } }; all.Children.Add(v);
        }
    }
    // an L with a round knee whose outside lies just around the window's corner
    Geometry Bend(double off, double arm, double r)
    {
        double x = C - sx * off, y = C - sy * off; var g = new StreamGeometry(); using (var p = g.Open()) { p.BeginFigure(new Point(x, y + sy * (arm + r)), false, false); p.LineTo(new Point(x, y + sy * r), true, true); p.QuadraticBezierTo(new Point(x, y), new Point(x + sx * r, y), true, true); p.LineTo(new Point(x + sx * (arm + r), y), true, true); } g.Freeze(); return g;
    }
    protected override int VisualChildrenCount { get { return kids == null ? 0 : kids.Count; } }
    protected override Visual GetVisualChild(int i) { return kids[i]; }

    // on by this much, with the speed it is pulled at (pixels a second). False: at rest, or gone
    internal bool Step(double time, double vx, double vy)
    {
        double v = Math.Sqrt(vx * vx + vy * vy), k = Math.Min(.34, v / 5200); lx.To = v < 1 ? 0 : k * vx / v; ly.To = v < 1 ? 0 : k * vy / v; if (Gone) { s.To = .3; open.To = -9; leave += time / .3; } else { s.To = 1; open.To = 0; }
        for (double t = time; t > 0; t -= .004) { double dt = Math.Min(.004, t); s.Step(dt); open.Step(dt); lx.Step(dt); ly.Step(dt); }
        o = Gone ? Math.Max(0, 1 - Math.Max(0, leave - .15) / .4) : Math.Min(1, o + time / .07); all.Opacity = o; size.ScaleX = size.ScaleY = Math.Max(.05, s.Is);
        double e = Math.Min(.5, Math.Sqrt(lx.Is * lx.Is + ly.Is * ly.Is)), a = Math.Atan2(ly.Is, lx.Is) * 180 / Math.PI; var m = Matrix.Identity; if (e > .001 && !corner) { m.RotateAt(-a, C, C); m.ScaleAt(1 + e, 1 - e * .55, C, C); m.RotateAt(a, C, C); } if (corner) m.Translate(lx.Is * 22, ly.Is * 22); lean.Matrix = m;
        if (!corner) for (int i = 0; i < 4; i++) { double along = i == 0 ? -ly.Is : i == 1 ? lx.Is : i == 2 ? ly.Is : -lx.Is; push[i].Y = -open.Is - Math.Max(0, along) * 20; }   // the arrow on the way it goes runs ahead
        double w = Math.Min(1, leave), q = 1 - Math.Pow(1 - w, 3); wave.ScaleX = wave.ScaleY = 1 + q * (corner ? .55 : 1.05); ring.Opacity = Gone ? (1 - w) * .9 : 0;
        return Gone ? leave < 1 : o < 1 || !s.Rests || !open.Rests || !lx.Rests || !ly.Rests;
    }
}
