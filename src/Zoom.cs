using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// Minimize / restore from the dock. Windows always animates a window toward its own taskbar button (the taskbar is hidden
// at the bottom), so for dock clicks Germu switches Windows' animation off for that window and draws its own instead:
// a live picture of the window (a DWM thumbnail, the same thing Alt+Tab shows) shrinking into the dock icon or growing
// out of it, from whichever side the dock is on.
static partial class Zoom
{
    const int Ms = 260;
    static Window overlay;
    internal static IntPtr ov; static IntPtr thumb;
    static bool busy;
    static Action drop;   // takes the still away early (see Hold)
    static bool Busy { get { if (drop != null) drop(); return busy; } }

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int L, R, T, B; }
    [StructLayout(LayoutKind.Sequential)] struct THUMBPROPS { public uint dwFlags; public RECT rcDestination, rcSource; public byte opacity; public bool fVisible, fSourceClientAreaOnly; }
    [StructLayout(LayoutKind.Sequential)] struct PLACEMENT { public int length, flags, showCmd; public int px, py, qx, qy; public RECT rcNormal; }
    [StructLayout(LayoutKind.Sequential)] struct MONINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref THUMBPROPS p);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int size);
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONINFO i);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    // Windows' own minimize/restore animation for a window: off while Germu draws its own (DWMWA_TRANSITIONS_FORCEDISABLED)
    static void Transitions(IntPtr w, bool on) { int v = on ? 0 : 1; DwmSetWindowAttribute(w, 3, ref v, 4); }

    // A click-through, see-through, full-screen window the thumbnail is drawn in. Not a layered window: DWM thumbnails
    // don't show in those, so it is a borderless window with the glass frame extended over all of it.
    static void Ensure()
    {
        if (overlay != null) return;
        overlay = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = false, Background = Brushes.Transparent,
            ShowInTaskbar = false, Topmost = true, ShowActivated = false, Width = 1, Height = 1, Left = -10, Top = -10, Title = "G-Notch zoom" };
        overlay.SourceInitialized += (s, e) =>
        {
            ov = new WindowInteropHelper(overlay).Handle;
            HwndSource.FromHwnd(ov).CompositionTarget.BackgroundColor = Colors.Transparent;
            var m = new MARGINS { L = -1, R = -1, T = -1, B = -1 }; DwmExtendFrameIntoClientArea(ov, ref m);
            SetWindowLong(ov, -20, GetWindowLong(ov, -20) | 0x20 | 0x80 | 0x08000000);   // click-through, no Alt+Tab, never takes focus
            int round = 1, border = unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(ov, 33, ref round, 4); DwmSetWindowAttribute(ov, 34, ref border, 4);   // no Windows 11 corners or edge
        };
        overlay.Show(); HideOverlay();
    }

    // Hidden behind WPF's back: a window WPF itself hides is no longer drawn, and the still in Hold would stay blank
    static void HideOverlay() { SetWindowPos(ov, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x4 | 0x10 | 0x80); }

    // What the overlay covers, in pixels: G-Notch's screen, and the window's own if that is another. The thumbnail's coordinates count from its corner
    static System.Drawing.Rectangle Screen;

    static RECT Bounds(IntPtr w)
    {
        RECT r; if (DwmGetWindowAttribute(w, 9, out r, Marshal.SizeOf(typeof(RECT))) == 0) { var o = Scr.Ours(new Native.RECT { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom }); return new RECT { Left = o.Left, Top = o.Top, Right = o.Right, Bottom = o.Bottom }; }   // the visible frame, without the invisible resize border
        return new RECT();
    }

    // Where a minimized window comes back: its normal place, or the whole work area if it was maximized
    static RECT RestoredBounds(IntPtr w)
    {
        var p = new PLACEMENT { length = Marshal.SizeOf(typeof(PLACEMENT)) };
        var mi = new MONINFO { cbSize = Marshal.SizeOf(typeof(MONINFO)) };
        GetWindowPlacement(w, ref p); GetMonitorInfo(MonitorFromWindow(w, 2), ref mi);
        if ((p.flags & 2) != 0) return mi.rcWork;
        int dx = mi.rcWork.Left - mi.rcMonitor.Left, dy = mi.rcWork.Top - mi.rcMonitor.Top;   // the normal position is in work-area coordinates
        var r = p.rcNormal; r.Left += dx; r.Right += dx; r.Top += dy; r.Bottom += dy;
        return r;
    }

    internal static RECT Lerp(RECT a, RECT b, double t)
    {
        Func<int, int, int> l = (x, y) => (int)Math.Round(x + (y - x) * t);
        return new RECT { Left = l(a.Left, b.Left), Top = l(a.Top, b.Top), Right = l(a.Right, b.Right), Bottom = l(a.Bottom, b.Bottom) };
    }

    // ---- Every minimize (title bar, Win+Down, the dock) goes into the app's dock icon ----
    // Windows' own minimize/maximize animation is turned off while the dock runs (only for this sign-in: it is not saved,
    // so a crash or sign-out brings it back; Germu also turns it back on when the dock stops, and undo.ps1 does).
    // A minimize then happens at once, and Germu draws the window shrinking into its dock icon from where it was.
    // shortcut: restores from Alt+Tab or the notch are instant (no animation); only dock clicks grow a window back out of its icon
    [StructLayout(LayoutKind.Sequential)] struct ANIMINFO { public int cbSize, iMinAnimate; }
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, ref ANIMINFO v, uint f);
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr w, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    static WinEventProc proc;   // kept alive while hooked
    static IntPtr hook;
    static int animWas = -1;

    public static void Takeover(bool on, Func<IntPtr, RECT?> iconFor)
    {
        var ai = new ANIMINFO { cbSize = 8 };
        if (on && hook == IntPtr.Zero)
        {
            animWas = (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop\WindowMetrics", "MinAnimate", "1") as string) == "0" ? 0 : 1;   // your saved choice: after a crash Windows would only tell what G-Notch set
            ai.iMinAnimate = 0; SystemParametersInfo(0x49, 8, ref ai, 2);        // SPI_SETANIMATION, this session only
            proc = (h, ev, w, obj, child, th, t) =>
            {
                if (obj != 0 || Busy) return;   // the window itself; a dock-click minimize is already animating
                var icon = iconFor(w);
                if (icon != null) Shrink(w, RestoredBounds(w), icon.Value);
            };
            hook = SetWinEventHook(0x16, 0x16, IntPtr.Zero, proc, 0, 0, 0x2);   // EVENT_SYSTEM_MINIMIZESTART, other processes, out of context
        }
        else if (!on && hook != IntPtr.Zero)
        {
            UnhookWinEvent(hook); hook = IntPtr.Zero;
            ai.iMinAnimate = animWas < 0 ? 1 : animWas; SystemParametersInfo(0x49, 8, ref ai, 2);
        }
    }

    // already minimized: the picture (DWM keeps the last frame) shrinks from where the window was
    static void Shrink(IntPtr w, RECT from, RECT icon)
    {
        if (from.Right <= from.Left || !Start(w, from, 255)) return;
        Run(from, icon, 255, 70, true, () => End(w, null));
    }

    // icon: the dock icon's rectangle on screen, in pixels
    public static void Minimize(IntPtr w, RECT icon)
    {
        RECT from = Bounds(w);
        if (Busy || from.Right <= from.Left) { Native.Minimize(w); return; }
        Transitions(w, false);
        if (!Start(w, from, 255)) { Native.Minimize(w); Transitions(w, true); return; }
        Native.Minimize(w);   // gone at once; the picture shrinks in its place
        if (!System.Threading.SpinWait.SpinUntil(() => Native.IsIconic(w), 120)) { End(w, null); return; }   // a window that can't be minimized: no picture either
        Run(from, icon, 255, 70, true, () => End(w, null));
    }

    public static void Restore(IntPtr w, RECT icon, Action bring)
    {
        RECT to = RestoredBounds(w);
        if (Busy || to.Right <= to.Left) { bring(); return; }
        Transitions(w, false);
        if (!Start(w, icon, 70)) { bring(); Transitions(w, true); return; }
        Run(icon, to, 70, 255, false, () => Hold(w, to, bring));
    }

    // Our own window opens out of the dock and closes back into it. It is cloaked meanwhile: there for the picture, but not on screen.
    static void Cloak(IntPtr w, bool on) { int v = on ? 1 : 0; DwmSetWindowAttribute(w, 13, ref v, 4); }
    public static void Open(Window win, RECT? icon)
    {
        IntPtr w = new WindowInteropHelper(win).EnsureHandle(); Action front = () => { Cloak(w, false); win.Activate(); Native.SetForegroundWindow(w); };
        if (icon == null || Busy || !Motions.Full) { win.Show(); front(); return; }
        Transitions(w, false); Cloak(w, true); EventHandler drawn = null;
        drawn = (s, e) => { win.ContentRendered -= drawn; RECT to = Bounds(w); if (busy || !Start(w, icon.Value, 0)) { front(); Transitions(w, true); return; } Run(icon.Value, to, 40, 255, false, () => End(w, front)); };
        win.ContentRendered += drawn; win.ShowActivated = false; win.Show();   // it gets the keyboard once it is there to see
    }
    public static bool Close(Window win, RECT? icon, Action done)
    {
        IntPtr w = new WindowInteropHelper(win).Handle; if (icon == null || Busy || win.WindowState == WindowState.Minimized || !Motions.Full) return false;
        RECT from = Bounds(w); Transitions(w, false); if (!Start(w, from, 255)) { Transitions(w, true); return false; }
        Cloak(w, true); Run(from, icon.Value, 255, 40, true, () => { End(w, null); done(); }); return true;
    }

    static bool Start(IntPtr w, RECT at, byte opacity)
    {
        Ensure(); var s = Screen = System.Drawing.Rectangle.Union(Scr.Px, Scr.Around(w));
        SetWindowPos(ov, new IntPtr(-1), s.Left, s.Top, s.Width, s.Height, 0x10 | 0x40);   // topmost, no activate, show
        if (DwmRegisterThumbnail(ov, w, out thumb) != 0) { HideOverlay(); return false; }
        busy = true;
        Set(at, opacity);
        return true;
    }

    static void Set(RECT r, byte opacity)
    {
        var s = Screen;
        r.Left -= s.Left; r.Right -= s.Left; r.Top -= s.Top; r.Bottom -= s.Top;
        var p = new THUMBPROPS { dwFlags = 0x1 | 0x4 | 0x8 | 0x10, rcDestination = r, opacity = opacity, fVisible = true, fSourceClientAreaOnly = false };   // destination, opacity, visible, whole window
        DwmUpdateThumbnailProperties(thumb, ref p);
    }

    static void Run(RECT a, RECT b, byte oa, byte ob, bool easeIn, Action done)
    {
        var clock = Stopwatch.StartNew();
        EventHandler tick = null;
        tick = (s, e) =>
        {
            double t = Math.Min(1, clock.ElapsedMilliseconds / (double)Ms);
            double k = easeIn ? t * t * t : 1 - Math.Pow(1 - t, 3);   // minimize speeds up into the icon, restore slows into place
            Set(Lerp(a, b, k), (byte)Math.Round(oa + (ob - oa) * k));
            if (t >= 1) { CompositionTarget.Rendering -= tick; done(); }
        };
        CompositionTarget.Rendering += tick;
    }

    // Many apps (Chrome, Task Manager) are blank or black for a moment when they come back. A still of the picture stays over them until they have drawn themselves.
    static void Hold(IntPtr w, RECT at, Action bring)
    {
        var s = Screen; var r = System.Drawing.Rectangle.Intersect(s, System.Drawing.Rectangle.FromLTRB(at.Left, at.Top, at.Right, at.Bottom)); if (r.Width < 1 || r.Height < 1 || Private.Hidden(w)) { End(w, bring); return; }
        double k = Scr.K; System.Windows.Controls.Image still;
        try
        {
            using (var b = new System.Drawing.Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size);
                var d = b.LockBits(new System.Drawing.Rectangle(0, 0, r.Width, r.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat);
                var src = System.Windows.Media.Imaging.BitmapSource.Create(r.Width, r.Height, 96 * k, 96 * k, PixelFormats.Bgr32, null, d.Scan0, d.Stride * r.Height, d.Stride); b.UnlockBits(d); src.Freeze();
                still = new System.Windows.Controls.Image { Source = src, Width = r.Width / k, Height = r.Height / k, SnapsToDevicePixels = true };
            }
        }
        catch (Exception e) { App.Log("still: " + e.Message); End(w, bring); return; }
        RenderOptions.SetBitmapScalingMode(still, BitmapScalingMode.NearestNeighbor); System.Windows.Controls.Canvas.SetLeft(still, (r.Left - s.Left) / k); System.Windows.Controls.Canvas.SetTop(still, (r.Top - s.Top) / k);
        overlay.Content = new System.Windows.Controls.Canvas { Children = { still } }; int frame = 0; EventHandler tick = null;
        tick = (o, e) =>
        {
            if (++frame < 3) return; CompositionTarget.Rendering -= tick;   // the still is on screen: the live picture can go, and the app can come
            DwmUnregisterThumbnail(thumb); thumb = IntPtr.Zero; bring();
            var fade = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(120)) { BeginTime = TimeSpan.FromMilliseconds(380) };
            Action mine = null; mine = drop = () => { drop = null; busy = false; overlay.Content = null; HideOverlay(); Transitions(w, true); };
            fade.Completed += (a, b) => { if (drop == mine) mine(); }; still.BeginAnimation(UIElement.OpacityProperty, fade);
        };
        CompositionTarget.Rendering += tick;
    }

    static void End(IntPtr w, Action bring)
    {
        if (bring != null) bring();   // the real window appears where the picture ended
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(bring != null ? 200 : 0) /* restore: the picture covers the app while it repaints */ };
        t.Tick += (s, e) =>
        {
            t.Stop();
            if (thumb != IntPtr.Zero) DwmUnregisterThumbnail(thumb); thumb = IntPtr.Zero;
            HideOverlay();
            busy = false;
            var back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            back.Tick += (s2, e2) => { back.Stop(); Transitions(w, true); };   // Windows' own animation back for the title-bar buttons
            back.Start();
        };
        t.Start();
    }
}
