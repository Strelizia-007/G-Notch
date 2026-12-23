using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// Light around the notch when something happens: it runs along the edge, and for a message a wave of it goes down the screen. One see-through window that exists only for those two seconds; clicks go through it.
class Halo : Window
{
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr Long(IntPtr h, int i); [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr Long(IntPtr h, int i, IntPtr v);
    public static readonly string[] Styles = { "Off", "Ripple", "Neon", "Rainbow", "Comet" }; public static string Style { get { return Settings.Get("halo.style", "Ripple"); } }
    const double Wide = 900, Tall = 430, Long_ = 1.9; static Halo open;
    public static void Start() { Notify.Arrived += i => On(true); Osd.Shown += (g, label, level) => { if (level < 0) On(false); }; }
    static void On(bool wave) { App.UI.BeginInvoke(new Action(() => { if (Style != "Off" && Settings.Enabled && Motions.Any && !Native.ForegroundIsFullscreen()) Flash(wave); })); }
    public static void Flash(bool wave) { Rect r; double c; bool f; if (!Notch.Shape(out r, out c, out f)) return; if (open == null) { open = new Halo(); open.Closed += (s, e) => open = null; open.Show(); } open.light.Go(wave); }

    // plugged in: green energy runs round the notch once
    public static void Charge() { if (Style == "Off" || !Settings.Enabled || !Motions.Any || Native.ForegroundIsFullscreen()) return; Flash(false); if (open != null) open.light.Power(); }
    readonly Light light;
    Halo()
    {
        UI.Overlay(this, true); Title = "Notch light"; Width = Wide; Height = Tall; Left = Scr.Mid - Wide / 2; Top = Scr.T; IsHitTestVisible = false; Content = light = new Light { Done = Close, Off = Wide / 2 - Scr.Mid };
        SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; Long(h, -20, new IntPtr(Long(h, -20).ToInt64() | 0x20)); };
    }

    // the edge of the notch, made larger by "more"; one that hangs from the top of the screen goes on along it for "wing" to both sides
    internal static Geometry Edge(Rect r, double round, bool floats, double more, double wing)
    {
        r.Inflate(more, more); round = Math.Min(round + more, Math.Min(r.Width, r.Height) / 2); if (floats) return new RectangleGeometry(r, round, round); double turn = 8 + more * .4; var s = new StreamGeometry();
        using (var g = s.Open()) { g.BeginFigure(new Point(r.Left - turn - wing, more), false, false); g.LineTo(new Point(r.Left - turn, more), true, true); g.QuadraticBezierTo(new Point(r.Left, more), new Point(r.Left, more + turn), true, true); g.LineTo(new Point(r.Left, r.Bottom - round), true, true); g.ArcTo(new Point(r.Left + round, r.Bottom), new Size(round, round), 0, false, SweepDirection.Counterclockwise, true, true); g.LineTo(new Point(r.Right - round, r.Bottom), true, true); g.ArcTo(new Point(r.Right, r.Bottom - round), new Size(round, round), 0, false, SweepDirection.Counterclockwise, true, true); g.LineTo(new Point(r.Right, more + turn), true, true); g.QuadraticBezierTo(new Point(r.Right, more), new Point(r.Right + turn, more), true, true); g.LineTo(new Point(r.Right + turn + wing, more), true, true); } s.Freeze(); return s;
    }
    // how bright at time t: up in a moment, held, and gone at the end
    internal static double Bright(double t) { return t <= 0 || t >= Long_ ? 0 : Math.Min(1, t / .16) * Math.Min(1, (Long_ - t) / .7); }

    class Light : FrameworkElement
    {
        public Action Done; public double Off; double t = 99; bool wave; readonly SpringRun run; Rect box; double round; bool floats;
        public Light() { run = new SpringRun(dt => { t += dt; Rect r; double c; bool f; if (Notch.Shape(out r, out c, out f)) { r.Offset(Off, -Scr.T); box = r; round = c; floats = f; } InvalidateVisual(); if (t < Long_) return true; Done(); return false; }); }
        bool power; public void Power() { power = true; } public void Go(bool w) { if (t >= Long_) power = false; wave = t < Long_ ? wave || w : w; t = t < .5 ? t : 0; run.Go(); }
        static Color A(Color c, double a) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); }
        static Color Mix(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
        static Pen P(Brush b, double w) { return new Pen(b, w) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; }
        // brighter where the light is just passing
        Brush Run(Color c, double a, double at) { var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(box.Left - 130, 0), EndPoint = new Point(box.Right + 130, 0) }; foreach (var s in new[] { new[] { 0, 0.0 }, new[] { .12, .35 }, new[] { .5, .5 }, new[] { .88, .35 }, new[] { 1, 0.0 } }) b.GradientStops.Add(new GradientStop(A(c, a * s[1]), s[0])); b.GradientStops.Add(new GradientStop(A(c, 0), 0)); double m = at; b.GradientStops.Add(new GradientStop(A(c, a * .4), Math.Max(0, Math.Min(1, m - .14)))); b.GradientStops.Add(new GradientStop(A(Mix(c, Colors.White, .55), a), Math.Max(0, Math.Min(1, m)))); b.GradientStops.Add(new GradientStop(A(c, a * .4), Math.Max(0, Math.Min(1, m + .14)))); return b; }
        protected override void OnRender(DrawingContext g)
        {
            double k = Bright(t); if (k <= 0 || box.Width < 10) return; string style = power ? "Comet" : Halo.Style; var c = power ? Color.FromRgb(0x30, 0xE0, 0x6C) : Theme.Accent; if (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) < 34) c = Color.FromRgb(0x6C, 0xA8, 0xFF);   // white or grey would look like nothing
            if (Math.Max(c.R, Math.Max(c.G, c.B)) < 90) c = Mix(c, Colors.White, .5); double go = 1 - Math.Pow(1 - Math.Min(1, t / 1.1), 2);
            if (style == "Rainbow")
            {
                var bands = new[] { 0xFF453A, 0xFF9F0A, 0xFFD60A, 0x30D158, 0x40C8E0, 0x5E5CE6 }; double open = Motions.Full ? 1 - Math.Exp(-5 * t) * Math.Cos(9 * t) : Math.Min(1, t * 4); open *= Math.Min(1, (Long_ - t) / .45); for (int i = bands.Length - 1; i >= 0; i--) g.DrawGeometry(null, P(Mat.S(A(App.Color_(bands[i]), k)), 3.6), Edge(box, round, floats, .5 + (i + .5) * 3.4 * open, 120 * k));
                var dash = P(Mat.S(A(Colors.White, .85 * k)), 1.8); dash.DashStyle = new DashStyle(new[] { 5.0, 4 }, t * 14); dash.DashCap = PenLineCap.Flat; g.DrawGeometry(null, dash, Edge(box, round, floats, 7 + 21 * open, 120 * k));
            }
            else if (style == "Neon")
            {
                double on = t < .32 ? (int)(t * 34) % 3 == 0 ? .25 : 1 : .88 + .12 * Math.Sin(t * 9); var b = new LinearGradientBrush(A(c, k * on), A(Turned(c), k * on), 0); foreach (var w in new[] { new[] { 17, .10 }, new[] { 10, .20 }, new[] { 5, .45 } }) { g.PushOpacity(w[1]); g.DrawGeometry(null, P(b, w[0]), Edge(box, round, floats, 2, 150)); g.Pop(); } g.DrawGeometry(null, P(b, 2.6), Edge(box, round, floats, 2, 150)); g.DrawGeometry(null, P(Mat.S(A(Colors.White, .85 * k * on)), 1), Edge(box, round, floats, 2, 150));
            }
            else if (style == "Comet")
            {
                var e = Edge(box, round, floats, 2, 110); double len = 2 * box.Height + box.Width + 220, w = 3.2; for (int i = 10; i >= 0; i--) { double tail = 7 + i * 13, head = go * (len + 170) - i * 1.5; var p = P(Mat.S(A(i < 2 ? Mix(c, Colors.White, .8) : c, i < 2 ? k : k * .20)), w + (i < 2 ? 0 : 3.2 * (1 - i / 11.0))); p.DashStyle = new DashStyle(new[] { tail / p.Thickness, 4000 }, -(head - tail) / p.Thickness); p.DashCap = PenLineCap.Round; if (head > 0) g.DrawGeometry(null, p, e); } g.DrawGeometry(null, P(Mat.S(A(c, .28 * k)), 1.4), e);
            }
            else { double at = go * 1.25 - .12; foreach (var w in new[] { new[] { 20, .13 }, new[] { 11, .24 }, new[] { 5, .55 }, new[] { 2, 1.0 } }) g.DrawGeometry(null, P(Run(c, k * w[1], at), w[0]), Edge(box, round, floats, 2, 120)); }
            if (wave) for (int n = 0; n < 2; n++) Ripple(g, n == 0 ? c : Turned(c), t - .10 - n * .24, n == 0 ? 1 : .7);
        }
        // the wave: the edge itself, growing away from the notch
        void Ripple(DrawingContext g, Color c, double u, double much) { double p = u / 1.25; if (p <= 0 || p >= 1) return; double e = 1 - Math.Pow(1 - p, 2.2), more = e * 330, a = Math.Pow(1 - p, 1.6) * much; var r = box; r.Inflate(more * 1.05, 0); r.Height += more * .82; double q = Math.Min(r.Width, r.Height) * .5; var rr = Math.Min(q, round + more * .8); var s = Edge(new Rect(r.X, floats ? r.Y : 0, r.Width, r.Height), rr, false, 0, 40); foreach (var w in new[] { new[] { 46, .05 }, new[] { 26, .09 }, new[] { 12, .18 }, new[] { 3.5, .50 } }) g.DrawGeometry(null, P(Mat.S(A(w[0] < 5 ? Mix(c, Colors.White, .5) : c, a * w[1])), w[0]), s); }
        static Color Turned(Color c) { return c.R >= c.G && c.R >= c.B ? Color.FromRgb(0x5E, 0x9C, 0xFF) : Color.FromRgb(0xFF, 0x5C, 0xB4); }
    }
}
