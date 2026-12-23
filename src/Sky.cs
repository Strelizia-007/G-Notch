using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// The weather outside, moving softly behind the closed notch: sun, stars, clouds, fog, rain, snow or lightning.
// It only runs while there is someone to see it: not on battery, in games, over full-screen apps, or when nobody has touched the PC for a minute.
class Sky : FrameworkElement
{
    public enum Kind { Sun, Stars, Clouds, Fog, Rain, Snow, Storm }
    readonly DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Background); readonly Func<bool> wanted; readonly Random rnd = new Random(7); double[][] bits; Kind kind = (Kind)(-1); double time, flash; DateTime last, look; bool pale;
    internal static bool Bench; internal static int Try = -1;   // a weather code to show instead, for tests

    public Sky(Func<bool> wanted)
    {
        this.wanted = wanted; IsHitTestVisible = false; Visibility = Visibility.Collapsed; t.Interval = TimeSpan.FromSeconds(1); t.Tick += (s, e) => Tick(); t.Start();
        SizeChanged += (s, e) => { double r = Math.Max(0, ActualHeight / 2 - 1); Clip = new RectangleGeometry(new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2)), r, r); };
    }
    internal static Kind Of(int code, bool night) { return code >= 95 ? Kind.Storm : code >= 71 && code <= 77 || code == 85 || code == 86 ? Kind.Snow : code >= 51 ? Kind.Rain : code >= 45 ? Kind.Fog : code >= 2 ? Kind.Clouds : night ? Kind.Stars : Kind.Sun; }

    void Tick()
    {
        var now = DateTime.UtcNow; if ((now - look).TotalSeconds >= 1) { look = now; Look(); } if (Visibility != Visibility.Visible) return;
        if (!Bench && !wanted()) { Visibility = Visibility.Collapsed; return; }
        double dt = Math.Min(.4, (now - last).TotalSeconds); last = now; time += dt; Move(dt); InvalidateVisual();
    }
    void Look()
    {
        bool on = Settings.Bool("sky.on", true) && (Try >= 0 || !double.IsNaN(Weather.Temp)) && SystemParameters.ClientAreaAnimation && (Bench || wanted()) && (Try >= 0 || System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline) && (Bench || Native.IdleSeconds() < 60);
        if (on != (Visibility == Visibility.Visible)) { Visibility = on ? Visibility.Visible : Visibility.Collapsed; last = DateTime.UtcNow; }
        int h = DateTime.Now.Hour; var k = Of(Try >= 0 ? Try % 1000 : Weather.Code, Try >= 1000 || Try < 0 && (h < 6 || h >= 19)); if (k != kind) { kind = k; Fill(); } pale = Notch.SurfaceLight[Notch.Surface()];
        t.Interval = TimeSpan.FromMilliseconds(!on ? 1000 : kind == Kind.Rain || kind == Kind.Storm ? 50 : kind == Kind.Snow ? 66 : kind == Kind.Clouds || kind == Kind.Fog ? 200 : 100);   // drops need more pictures a second than clouds, which are soft and move one pixel in 200 ms
    }
    // each bit: across (0-1), down (0-1), size, speed
    void Fill() { int n = kind == Kind.Rain ? 26 : kind == Kind.Storm ? 30 : kind == Kind.Snow ? 22 : kind == Kind.Stars ? 16 : kind == Kind.Sun ? 9 : kind == Kind.Fog ? 4 : 5; bits = Enumerable.Range(0, n).Select(i => new[] { (i + rnd.NextDouble()) / n, rnd.NextDouble(), .5 + rnd.NextDouble() * .5, .6 + rnd.NextDouble() * .8 }).ToArray(); }
    void Move(double dt)
    {
        double w = Math.Max(60, ActualWidth); flash = Math.Max(0, flash - dt * 3.2); if (kind == Kind.Storm && rnd.NextDouble() < dt / 5) flash = 1;
        foreach (var b in bits)
        {
            if (kind == Kind.Rain || kind == Kind.Storm) { b[1] += b[3] * 2.6 * dt; b[0] -= b[3] * 14 / w * dt; } else if (kind == Kind.Snow) { b[1] += b[3] * .34 * dt; b[0] += Math.Sin(time * 1.3 + b[2] * 20) * 5 / w * dt; }
            else if (kind == Kind.Clouds || kind == Kind.Fog) b[0] += b[3] * 5 / w * dt; else if (kind == Kind.Sun) { b[1] -= b[3] * .1 * dt; b[0] += b[3] * 2 / w * dt; }
            if (b[1] > 1.15) { b[1] = -.15; b[0] = rnd.NextDouble() * 1.05; } if (b[1] < -.15) { b[1] = 1.15; b[0] = rnd.NextDouble(); } if (b[0] > 1.25) b[0] = -.25; if (b[0] < -.25) b[0] = 1.05;
        }
    }
    // the most any point of a 170 x 34 notch changes from one picture to the next, of 255
    internal static int Jump(Kind what, double seconds)
    {
        var s = new Sky(() => false) { kind = what }; s.t.Stop(); s.Visibility = Visibility.Visible; s.Fill(); s.Measure(new Size(170, 34)); s.Arrange(new Rect(0, 0, 170, 34)); byte[] was = null; int most = 0;
        for (int i = 0; i < 12; i++)
        {
            s.InvalidateVisual(); s.UpdateLayout(); var r = new System.Windows.Media.Imaging.RenderTargetBitmap(212, 42, 120, 120, PixelFormats.Pbgra32); r.Render(s); var px = new byte[212 * 42 * 4]; r.CopyPixels(px, 212 * 4, 0);
            if (was != null) for (int k = 0; k < px.Length; k++) most = Math.Max(most, Math.Abs(px[k] - was[k])); was = px; s.time += seconds; s.Move(seconds);
        }
        return most;
    }
    static SolidColorBrush B(Color c, double a) { var b = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B)); b.Freeze(); return b; }
    static readonly System.Collections.Generic.Dictionary<Color, Brush> soft = new System.Collections.Generic.Dictionary<Color, Brush>();   // five colours at most
    static Brush Soft(Color c, double a) { c.A = (byte)(255 * a); Brush b; if (!soft.TryGetValue(c, out b)) { b = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)); b.Freeze(); soft[c] = b; } return b; }
    static readonly Color Water = Color.FromRgb(0x8F, 0xC7, 0xFF), Gold = Color.FromRgb(0xFF, 0xC8, 0x57), Mist = Color.FromRgb(0xC9, 0xD6, 0xE8);

    protected override void OnRender(DrawingContext c)
    {
        double w = ActualWidth, h = ActualHeight; if (bits == null || w < 20 || h < 12) return; Color white = pale ? Color.FromRgb(0x50, 0x5A, 0x70) : Colors.White, water = pale ? Color.FromRgb(0x2F, 0x6F, 0xB8) : Water, mist = pale ? Color.FromRgb(0x6E, 0x7C, 0x92) : Mist;
        if (kind == Kind.Sun)
        {
            double breathe = 1 + Math.Sin(time * .7) * .06; c.DrawEllipse(Soft(Gold, .42), null, new Point(w * .5, h * 1.25), w * .42 * breathe, h * 1.25 * breathe);
            foreach (var b in bits) c.DrawEllipse(B(Gold, .55 * b[2] * Math.Sin(Math.PI * Math.Max(0, Math.Min(1, b[1])))), null, new Point(b[0] * w, b[1] * h), 1.1 * b[2], 1.1 * b[2]);
        }
        else if (kind == Kind.Stars)
        {
            foreach (var b in bits) { double a = .25 + .6 * Math.Pow(.5 + .5 * Math.Sin(time * b[3] * 1.8 + b[2] * 30), 2); c.DrawEllipse(B(white, a), null, new Point(b[0] * w, 3 + b[1] * (h - 6)), 1.15 * b[2], 1.15 * b[2]); }
            double s = time % 11; if (s < .7) { double p = s / .7, x = w * (.2 + .6 * p), y = h * (.12 + .5 * p); var tail = new LinearGradientBrush(Color.FromArgb(0, white.R, white.G, white.B), Color.FromArgb((byte)(200 * Math.Sin(Math.PI * p)), white.R, white.G, white.B), 0); c.DrawLine(new Pen(tail, 1.3), new Point(x - 22, y - 22 * h * .5 / (w * .6)), new Point(x, y + .01)); }   // now and then one falls
        }
        else if (kind == Kind.Clouds || kind == Kind.Fog)
        {
            bool fog = kind == Kind.Fog; foreach (var b in bits) { double x = b[0] * w, y = h * (fog ? .3 + .6 * b[1] : .55 + .5 * b[1]), z = b[2]; var m = Soft(mist, fog ? .34 : .40); if (fog) { c.DrawEllipse(m, null, new Point(x, y), w * .34 * z, h * .34); continue; } c.DrawEllipse(m, null, new Point(x, y), 34 * z, h * .5 * z); c.DrawEllipse(m, null, new Point(x + 20 * z, y + 4), 30 * z, h * .42 * z); c.DrawEllipse(m, null, new Point(x - 22 * z, y + 5), 26 * z, h * .36 * z); }
        }
        else if (kind == Kind.Snow) foreach (var b in bits) c.DrawEllipse(B(white, .75 * b[2]), null, new Point(b[0] * w, b[1] * h), 1.5 * b[2], 1.5 * b[2]);
        else
        {
            var pens = new[] { .32, .5, .68 }.Select(a => { var p = new Pen(B(water, a), 1.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }).ToArray(); int i = 0;
            foreach (var b in bits) { double x = b[0] * w, y = b[1] * h, l = 5 + 4 * b[2]; c.DrawLine(pens[i++ % 3], new Point(x, y), new Point(x - l * .22, y + l)); if (b[1] > .93) c.DrawEllipse(null, pens[0], new Point(x, h - 2.5), 2.6 * (b[1] - .9) * 6, 1); }
            if (flash > 0) c.DrawRectangle(B(white, .5 * flash * flash), null, new Rect(0, 0, w, h));
        }
    }
}
