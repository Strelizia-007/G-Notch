using System;
using System.Windows;
using System.Windows.Media;

// The dock's glass. At rest: a plain rounded bar. Under the cursor it behaves like thick liquid glass: the top edge swells
// into a dome that follows with a little inertia, stretches when you move fast, and wobbles as it settles; a light travels
// inside the glass and along its rim, and a click sends a ring outwards. It is only redrawn while something moves.
// That is Classic's dock; the other notch styles draw theirs in DockLooks.cs.
partial class DockGlass : FrameworkElement
{
    public const double Head = 30;   // empty room above the bar for the dome
    Brush fill; Color light; Pen edge; bool pale;
    double x, vx, up, vUp, speed, ring = 2, ringX;

    public void Surface(uint argb, bool lightSurface)
    {
        pale = lightSurface; fill = UI.B(argb); edge = new Pen(UI.B(pale ? 0x33000000u : 0x55FFFFFFu), 1); edge.Freeze(); InvalidateVisual();
    }
    public void Click(double at) { ringX = at; ring = 0; }

    // One step towards the cursor (NaN: it left). True while anything still moves.
    public bool Step(double mouse, double dt)
    {
        bool on = !double.IsNaN(mouse) && (Look != "classic" || Settings.Bool("dock.glass", true));
        if (on && up < .02) { x = mouse; vx = 0; }   // comes up under the cursor instead of rushing in from where it last was
        if (on) Spring(ref x, ref vx, mouse, 420, 30, dt); else vx *= Math.Exp(-dt * 8);
        Spring(ref up, ref vUp, on ? 1 : 0, on ? 260 : 190, on ? 19 : 15, dt);
        speed += (Math.Min(1, Math.Abs(vx) / 1500) - speed) * (1 - Math.Exp(-dt * 14)); if (ring < 1) ring = Math.Min(1, ring + dt / .55); if (sweep < 1) sweep = Math.Min(1, sweep + dt / 1.3);
        bool moving = Math.Abs(vx) > 2 || on && Math.Abs(mouse - x) > .3 || Math.Abs(vUp) > .01 || Math.Abs(up - (on ? 1 : 0)) > .003 || speed > .01 || ring < 1 || sweep < 1;
        if (!moving) { up = on ? 1 : 0; vUp = speed = 0; if (!on) vx = 0; }
        InvalidateVisual(); return moving;
    }
    static void Spring(ref double p, ref double v, double goal, double k, double c, double dt) { c = Motions.Brake(k, c); for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); v += (k * (goal - p) - c * v) * d; p += v * d; } }

    protected override void OnRender(DrawingContext c)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 40 || h < Head + 20 || fill == null) return;
        if (Look != "classic") { Draw(c, w, h); return; }
        double wide = 46 + 34 * speed, tall = up * (13 - 4 * speed), r = 17;
        // the top edge, drawn from left to right with the dome in it; the dome fades out towards the round corners
        Func<double, double> top = px => { double d = (px - x) / wide, soft = Math.Min(1, Math.Min(px - r, w - r - px) / 34); return Head - (soft <= 0 ? 0 : tall * soft * Math.Exp(-d * d)); };
        var g = new StreamGeometry();
        using (var s = g.Open())
        {
            s.BeginFigure(new Point(.5, Head + r), true, true); s.ArcTo(new Point(r, Head + .5), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            if (up > .003 || up < -.003) for (double px = r + 4; px < w - r; px += 4) s.LineTo(new Point(px, top(px) + .5), true, true);
            s.LineTo(new Point(w - r, Head + .5), true, false); s.ArcTo(new Point(w - .5, Head + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            s.LineTo(new Point(w - .5, h - r), true, false); s.ArcTo(new Point(w - r, h - .5), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            s.LineTo(new Point(r, h - .5), true, false); s.ArcTo(new Point(.5, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        }
        g.Freeze(); c.DrawGeometry(fill, edge, g);
        double a = Math.Max(0, Math.Min(1.1, up)); if (a < .01 && ring >= 1) return;

        light = Theme.Accent; c.PushClip(g);
        var warm = Color.FromRgb((byte)((light.R + 510) / 3), (byte)((light.G + 510) / 3), (byte)((light.B + 510) / 3));   // your colour, two parts white
        // the light inside: a wide glow in your colour, and a bright core near the top like a lamp behind the glass
        c.DrawRectangle(Glow(x, Head + 4, 150 + 70 * speed, h, Alpha(light, .42 * a), Alpha(light, 0)), null, new Rect(0, 0, w, h));
        c.DrawRectangle(Glow(x - vx * .012, Head - tall * .3, 62 + 30 * speed, 34, Alpha(warm, (pale ? .95 : .75) * a), Alpha(warm, 0)), null, new Rect(0, 0, w, h));
        // light gathered at the bottom of the glass, a little ahead of the cursor
        c.DrawRectangle(Glow(x + vx * .02, h + 2, 88, 16, Alpha(warm, .5 * a), Alpha(warm, 0)), null, new Rect(0, h - 20, w, 20));
        if (ring < 1) { double e = 1 - Math.Pow(1 - ring, 3), rr = 10 + e * 130; c.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(warm, .7 * (1 - ring))), 1 + 7 * (1 - ring)), new Point(ringX, (h + Head) / 2), rr, rr * .7); }
        c.Pop();
        // the rim catches the light, strongest at the cursor; red leaves the glass a hair to the left and blue to the right
        double shift = 5 + 10 * speed;
        c.DrawGeometry(null, new Pen(Glow(x - shift, Head, 120, h, Color.FromArgb((byte)(110 * Math.Min(1, a)), 255, 90, 110), Color.FromArgb(0, 255, 90, 110)), 1.6), g);
        c.DrawGeometry(null, new Pen(Glow(x + shift, Head, 120, h, Color.FromArgb((byte)(110 * Math.Min(1, a)), 90, 170, 255), Color.FromArgb(0, 90, 170, 255)), 1.6), g);
        c.DrawGeometry(null, new Pen(Glow(x, Head, 105, h, Alpha(Colors.White, .95 * a), Alpha(Colors.White, 0)), 1.2), g);
    }
    static Color Alpha(Color c, double a) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); }
    static Brush Glow(double cx, double cy, double rx, double ry, Color inner, Color outer)
    {
        var b = new RadialGradientBrush(inner, outer) { MappingMode = BrushMappingMode.Absolute, Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = rx, RadiusY = ry }; b.Freeze(); return b;
    }
}
