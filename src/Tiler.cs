using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

// Drag a window up to the notch and it opens into layouts. Let go on a place and the window glides there.
static class Tiler
{
    // every layout as parts of the screen, 0 to 1
    internal static readonly Rect[][] Layouts =
    {
        new[] { new Rect(0, 0, .5, 1), new Rect(.5, 0, .5, 1) },
        new[] { new Rect(0, 0, 2 / 3.0, 1), new Rect(2 / 3.0, 0, 1 / 3.0, 1) },
        new[] { new Rect(0, 0, 1 / 3.0, 1), new Rect(1 / 3.0, 0, 1 / 3.0, 1), new Rect(2 / 3.0, 0, 1 / 3.0, 1) },
        new[] { new Rect(0, 0, .5, 1), new Rect(.5, 0, .5, .5), new Rect(.5, .5, .5, .5) },
        new[] { new Rect(0, 0, .5, .5), new Rect(.5, 0, .5, .5), new Rect(0, .5, .5, .5), new Rect(.5, .5, .5, .5) }
    };
    const int Gap = 6;   // pixels around and between windows
    internal static System.Drawing.Rectangle Place(Rect part, System.Drawing.Rectangle area)
    {
        Func<double, int, int, int> at = (v, from, size) => from + (int)Math.Round(v * size); int l = at(part.Left, area.Left, area.Width), t = at(part.Top, area.Top, area.Height), r = at(part.Right, area.Left, area.Width), b = at(part.Bottom, area.Top, area.Height);
        return System.Drawing.Rectangle.FromLTRB(l + (part.Left < .001 ? Gap : Gap / 2), t + (part.Top < .001 ? Gap : Gap / 2), r - (part.Right > .999 ? Gap : Gap / 2), b - (part.Bottom > .999 ? Gap : Gap / 2));
    }

    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr w, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT v, int size);
    static WinEventProc proc; static IntPtr hook, dragged; static LayoutPick pick; static Native.RECT last, first; static int resized;
    static readonly DispatcherTimer follow = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(12) };

    public static bool On { get { return Settings.Bool("arrange.on", true) && Settings.Enabled; } }
    public static void Start() { follow.Tick += (s, e) => Follow(); Sync(); Settings.Changed += Sync; }
    public static void Stop() { Settings.Changed -= Sync; Off(); }   // G-Notch closes
    static void Off() { if (hook == IntPtr.Zero) return; UnhookWinEvent(hook); hook = IntPtr.Zero; Bar(true); }
    static void Sync()
    {
        if (On == (hook != IntPtr.Zero)) return; if (!On) { Off(); return; }
        proc = (h, ev, w, obj, child, th, t) => { if (obj != 0) return; if (ev == 10) Begin(w); else End(); };
        hook = SetWinEventHook(10, 11, IntPtr.Zero, proc, 0, 0, 2); Bar(false);   // a move or resize starts, ends; not our own windows
    }
    // Windows shows a bar of its own in the same spot: off while this is on, and back as it was afterwards
    const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    static void Bar(bool back)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Advanced))
                if (!back) { if (Settings.Get("arrange.bar", "").Length == 0) Settings.Set("arrange.bar", Convert.ToString(k.GetValue("EnableSnapBar") ?? "none")); k.SetValue("EnableSnapBar", 0, RegistryValueKind.DWord); }
                else if (Settings.Get("arrange.bar", "").Length > 0) { int was; if (int.TryParse(Settings.Get("arrange.bar", ""), out was)) k.SetValue("EnableSnapBar", was, RegistryValueKind.DWord); else k.DeleteValue("EnableSnapBar", false); Settings.Set("arrange.bar", ""); }
        }
        catch (Exception e) { App.Log("arrange: " + e.Message); }
    }

    static double K { get { return Scr.K; } }
    static bool full;   // the window was maximized when the drag began
    static void Begin(IntPtr w) { dragged = w; full = Native.IsZoomed(w); resized = 0; Native.GetWindowRect(w, out last); first = last; follow.Start(); }
    static void Follow()
    {
        Native.RECT r; if (!Native.GetWindowRect(dragged, out r)) { Cancel(); return; }
        if (r.Right - r.Left != last.Right - last.Left || r.Bottom - r.Top != last.Bottom - last.Top) resized++; last = r; if (resized > 3) { Cancel(); return; }   // pulled by an edge, not moved (one change is normal: a maximized window comes off the top)
        var c = System.Windows.Forms.Control.MousePosition; double k = K, x = c.X / k, y = c.Y / k, mid = Scr.Mid, down = y - Scr.T;
        if (pick == null) { if (down >= 0 && down < 90 && Math.Abs(x - mid) < 190) { pick = new LayoutPick(); pick.Open(); } else return; }
        pick.At(x, y); if (pick.Away) { pick.Leave(); pick = null; }
    }
    static void Cancel() { follow.Stop(); if (pick != null) pick.Leave(); pick = null; }
    static void End()
    {
        var chosen = pick == null ? null : pick.Chosen; var w = dragged; Cancel(); if (chosen == null) return; if (chosen.Value.IsEmpty) { var home = first; bool max = full; var drop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; drop.Tick += (s, e) => { drop.Stop(); Park.In(w, home, max); }; drop.Start(); return; }
        var to = Place(chosen.Value, App.Free); var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; wait.Tick += (s, e) => { wait.Stop(); Fly(w, to); }; wait.Start();   // once the app has finished its own drop
    }
    // the window's visible frame is smaller than what Windows moves: it has an invisible edge to grab
    internal static Native.RECT Outer(Native.RECT whole, Native.RECT seen, System.Drawing.Rectangle to) { return new Native.RECT { Left = to.Left - (seen.Left - whole.Left), Top = to.Top - (seen.Top - whole.Top), Right = to.Right + whole.Right - seen.Right, Bottom = to.Bottom + whole.Bottom - seen.Bottom }; }
    public static void Fly(IntPtr w, System.Drawing.Rectangle to)
    {
        Native.RECT a, seen; if (Native.IsZoomed(w)) Native.Restore(w); if (!Native.GetWindowRect(w, out a)) return; if (DwmGetWindowAttribute(w, 9, out seen, 16) != 0) seen = a; else seen = Scr.Ours(seen); var b = Outer(a, seen, to);
        if ((Native.GetWindowLong(w, -16) & 0x40000) == 0) { int ww = a.Right - a.Left, hh = a.Bottom - a.Top; b.Left = to.Left + (to.Width - ww) / 2; b.Top = to.Top + (to.Height - hh) / 2; b.Right = b.Left + ww; b.Bottom = b.Top + hh; }   // can't be resized: into the middle of its place
        if (!SetWindowPos(w, IntPtr.Zero, a.Left, a.Top, a.Right - a.Left, a.Bottom - a.Top, 0x14)) { Osd.Show("\uE7BA", "Windows doesn't let me move this window", -1); return; }   // runs as administrator
        var clock = System.Diagnostics.Stopwatch.StartNew(); EventHandler tick = null; double ms = SystemParameters.ClientAreaAnimation ? 280 : 1;
        tick = (s, e) =>
        {
            double t = Math.Min(1, clock.ElapsedMilliseconds / ms), q = 1 - Math.Pow(1 - t, 4); Func<int, int, int> m = (f, g) => (int)Math.Round(f + (g - f) * q); int l = m(a.Left, b.Left), u = m(a.Top, b.Top);
            SetWindowPos(w, IntPtr.Zero, l, u, m(a.Right, b.Right) - l, m(a.Bottom, b.Bottom) - u, 0x14 | (t < 1 ? 0x4000u : 0));   // no z-order, no focus; the app may take its time in between
            if (t >= 1) CompositionTarget.Rendering -= tick;
        };
        CompositionTarget.Rendering += tick;
    }
}

// The layouts under the notch, while a window is being dragged. The mouse belongs to that window, so this only follows the cursor.
class LayoutPick : Window
{
    const double W = 104, H = 62, Space = 12, Pad = 14; readonly bool parks = Park.On; double Wide { get { return (Tiler.Layouts.Length + (parks ? 1 : 0)) * (W + Space) - Space + 2 * Pad; } } const double High = H + 2 * Pad;
    readonly List<Tuple<Rect, Rect, Border, ScaleTransform>> spots = new List<Tuple<Rect, Rect, Border, ScaleTransform>>(); int at = -1; bool left; readonly Ghost ghost = new Ghost();
    readonly ScaleTransform grow = new ScaleTransform(1, 1); readonly TranslateTransform drop = new TranslateTransform(); public bool Away;
    public Rect? Chosen { get { return at < 0 ? (Rect?)null : spots[at].Item1; } }

    void Ink(int n, Brush b) { var words = spots[n].Item3.Child as Panel; if (words != null) foreach (var t in words.Children.OfType<TextBlock>()) t.Foreground = b; }   // readable on your colour, whichever it is
    public LayoutPick()
    {
        UI.Overlay(this, true); Width = Wide + 24; Height = High + 40; Left = Scr.Mid - Width / 2; Top = Scr.T + 44; var all = new Canvas { Width = Wide, Height = High };
        for (int i = 0; i < Tiler.Layouts.Length; i++)
        {
            double x = Pad + i * (W + Space);
            foreach (var part in Tiler.Layouts[i])
            {
                var r = new Rect(x + part.X * W + 1.5, Pad + part.Y * H + 1.5, part.Width * W - 3, part.Height * H - 3); var s = new ScaleTransform(1, 1);
                var b = new Border { Width = r.Width, Height = r.Height, CornerRadius = new CornerRadius(6), Background = UI.B(0x2EFFFFFF), RenderTransformOrigin = new Point(.5, .5), RenderTransform = s }; Canvas.SetLeft(b, r.X); Canvas.SetTop(b, r.Y); all.Children.Add(b); spots.Add(Tuple.Create(part, r, b, s));
            }
        }
        if (parks)
        {
            double x = Pad + Tiler.Layouts.Length * (W + Space); var s = new ScaleTransform(1, 1); var g = UI.Glyph("\uE73F", 17, UI.White); g.HorizontalAlignment = HorizontalAlignment.Center; var t = UI.Text("Park", 11.5, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0);
            var b = new Border { Width = W, Height = H, CornerRadius = new CornerRadius(12), Background = UI.B(0x2EFFFFFF), BorderBrush = UI.B(0x38FFFFFF), BorderThickness = new Thickness(1), RenderTransformOrigin = new Point(.5, .5), RenderTransform = s, Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { g, t } } }; Canvas.SetLeft(b, x); Canvas.SetTop(b, Pad); all.Children.Add(b); spots.Add(Tuple.Create(Rect.Empty, new Rect(x, Pad, W, H), b, s));
        }
        Content = new Border { Width = Wide, Height = High, Margin = new Thickness(12, 6, 12, 0), VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(22), Background = UI.Panel, BorderBrush = UI.B(0x22FFFFFF), BorderThickness = new Thickness(1), Child = all, RenderTransformOrigin = new Point(.5, 0), RenderTransform = new TransformGroup { Children = { grow, drop } } };
        SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        Loaded += (s, e) => { Go(grow, ScaleTransform.ScaleXProperty, .3, 1, 360, .35); Go(grow, ScaleTransform.ScaleYProperty, .2, 1, 360, .35); Go(drop, TranslateTransform.YProperty, -22, 0, 300, 0); Opacity = 0; BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120))); };
    }
    static void Go(Animatable o, DependencyProperty p, double? from, double to, int ms, double back) { o.BeginAnimation(p, new DoubleAnimation { From = from, To = to, Duration = TimeSpan.FromMilliseconds(Motions.Full ? ms : 0), EasingFunction = back > 0 ? (IEasingFunction)new BackEase { Amplitude = back, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseOut } }); }

    // the nearest place under the cursor, in screen units
    public void At(double x, double y)
    {
        double px = x - Left - 13, py = y - Top - 7; Away = py > High + 50 || px < -90 || px > Wide + 90; int n = Pick(spots.Select(s => s.Item2).ToList(), px, py); if (n == at) return;
        if (at >= 0) { spots[at].Item3.Background = UI.B(0x2EFFFFFF); Go(spots[at].Item4, ScaleTransform.ScaleXProperty, null, 1, 180, 0); Go(spots[at].Item4, ScaleTransform.ScaleYProperty, null, 1, 180, 0); }
        if (at >= 0) Ink(at, UI.White); at = n; if (n < 0) { ghost.Off(); return; } spots[n].Item3.Background = UI.Accent; Ink(n, UI.OnAccent); Go(spots[n].Item4, ScaleTransform.ScaleXProperty, null, 1.07, 260, 1.2); Go(spots[n].Item4, ScaleTransform.ScaleYProperty, null, 1.07, 260, 1.2); if (spots[n].Item1.IsEmpty) ghost.Off(); else ghost.To(Tiler.Place(spots[n].Item1, App.Free));
    }
    internal static int Pick(List<Rect> spots, double x, double y) { return spots.FindIndex(r => { r.Inflate(3, 10); return r.Contains(x, y); }); }
    public void Open() { ghost.Show(); Show(); }   // the preview first, so the layouts lie on top of it
    public void Leave() { if (left) return; left = true; ghost.Gone(); Go(drop, TranslateTransform.YProperty, null, -18, 160, 0); var f = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150)); f.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, f); }

    // where the window will land: a soft pane that glides from place to place
    class Ghost : Window
    {
        readonly Border pane = new Border { CornerRadius = new CornerRadius(12), Background = UI.AccentSoft, BorderBrush = UI.Accent, BorderThickness = new Thickness(1.5), Opacity = 0 }; bool on;
        public Ghost()
        {
            UI.Overlay(this, true); var a = Scr.Area; double k = Scr.K; Left = a.Left / k; Top = a.Top / k; Width = a.Width / k; Height = a.Height / k;
            Content = new Canvas { Children = { pane } }; SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        }
        public void To(System.Drawing.Rectangle r)
        {
            double k = Scr.K; double[] v = { r.Left / k - Left, r.Top / k - Top, r.Width / k, r.Height / k }; var p = new[] { Canvas.LeftProperty, Canvas.TopProperty, WidthProperty, HeightProperty };
            for (int i = 0; i < 4; i++) { var d = new DoubleAnimation(v[i], TimeSpan.FromMilliseconds(on && SystemParameters.ClientAreaAnimation ? 220 : 0)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; if (!on) { pane.BeginAnimation(p[i], null); pane.SetValue(p[i], v[i]); } else pane.BeginAnimation(p[i], d); }
            on = true; pane.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
        }
        public void Off() { on = false; pane.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120))); }
        public void Gone() { if (!IsVisible) { Close(); return; } var f = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); f.Completed += (s, e) => Close(); pane.BeginAnimation(OpacityProperty, f); }
    }
}
