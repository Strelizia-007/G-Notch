using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

// Aurora, and the groups of all effects. Same rules as in PhoneFx.cs:
// everything is drawn from p (0..1 through the move) and t (milliseconds), so any moment can be drawn on its own.
partial class PhoneFx
{
    // The groups the settings window shows.
    public static readonly Tuple<string, string[]>[] Groups = {
        Tuple.Create("Light", new[] { "Rainbow", "Aurora", "Fireworks" }), Tuple.Create("Space", new[] { "Saucer", "Portal", "Meteor" }), Tuple.Create("Nature", new[] { "Volcano", "Wave" }),
        Tuple.Create("Play", new[] { "Goal", "Plane", "Bungee", "Trapdoor" }), Tuple.Create("Magic", new[] { "Genie", "Balloons", "Bubble" }), Tuple.Create("Studio", new[] { "Polaroid", "Blind" }) };

    static double Ease(double x) { x = Clamp(x); return x * x * (3 - 2 * x); }
    static double Mix(double a, double b, double k) { return a + (b - a) * k; }
    static Pen Round(uint rgb, double w, double a = 1) { var p = new Pen(B(rgb, a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static void Night(DrawingContext c, double W, double H, double a) { c.DrawRectangle(B(0x05060F, a), null, new Rect(0, 0, W, H)); }
    static void Stars(DrawingContext c, double W, double H, double t, double a, double low)
    {
        for (int i = 0; i < 40; i++) c.DrawEllipse(B(0xFFFFFF, a * (.3 + .7 * Math.Abs(Math.Sin(t / 500 + i * 1.7)))), null, new Point(W * (i * 61 % 100 / 100.0), H * low * (i * 37 % 100 / 100.0)), H * .002 * (1 + i % 3), H * .002 * (1 + i % 3));
    }

    static void Aurora(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double env = Math.Sin(Math.PI * Clamp(p)); Night(c, W, H, .45 * env); Stars(c, W, H, t, env, .6);
        uint[] hue = { 0x3CF5A0, 0x2FD6E8, 0xA66BFF };
        for (int k = 0; k < 3; k++)
        {
            double open = Out((p - k * .06) / .4); var pts = new List<Point>(); int n = 24;
            for (int i = 0; i <= n; i++) { double f = i / (double)n; pts.Add(new Point(W * f, H * (.03 + k * .07) + Math.Sin(f * 6 + t / 700 + k * 2) * H * .05)); }
            for (int i = n; i >= 0; i--) { double f = i / (double)n; pts.Add(new Point(W * f, H * (.1 + k * .08) + H * open * (.42 + .13 * Math.Sin(f * 9 - t / 520 + k)))); }
            c.DrawGeometry(Line(0, 0, 0, H * .75, S(hue[k], 0, 0), S(hue[k], .55 * env, .28), S(hue[(k + 1) % 3], .22 * env, .6), S(hue[(k + 1) % 3], 0, 1)), null, Shape(pts));
        }
        double q = Ease((p - .1) / .75); Card(c, pic, W * (1.08 - q * .4) + Math.Sin(t / 420) * W * .008, H * (.62 - q * .26), H * .19, (p - .08) * 8, Math.Sin(t / 520) * .1);
    }

    // a paper plane: over the screen, one loop, and up into the notch
    static Point Flight(double q, double W, double H)
    {
        double a = Clamp((q - .32) / .3) * Math.PI * 2, r = H * .17; double x = q < .32 ? Mix(W * 1.08, W * .52, q / .32) : q < .62 ? W * .52 : Mix(W * .52, W * .5, (q - .62) / .38), y = q < .32 ? H * .62 : q < .62 ? H * .62 : Mix(H * .62, -H * .05, Ease((q - .62) / .38));
        if (q >= .62) x -= Math.Sin((q - .62) / .38 * Math.PI) * W * .22;
        return new Point(x - (q >= .32 && q < .62 ? Math.Sin(a) * r * 1.4 : 0), y - (q >= .32 && q < .62 ? (1 - Math.Cos(a)) * r : 0));
    }

    // ---- fireworks: the photo rides the first rocket and bursts open; the rest of the sky answers ----
    static void Burst(DrawingContext c, double x, double y, double r, double f, uint a, uint b)
    {
        if (f <= 0 || f >= 1) return; double go = Out(f), dim = 1 - f * f, H = r * .5 * f * f;
        if (f < .3) { var flash = new RadialGradientBrush(C(0xFFFFFF, 1 - f / .3), C(a, 0)); flash.Freeze(); c.DrawEllipse(flash, null, new Point(x, y), r * .8, r * .8); }
        for (int k = 0; k < 2; k++) for (int i = 0; i < 26; i++)
        {
            double an = i * Math.PI / 13 + k * .12, d = r * (k == 0 ? 1 : .6) * go * (.86 + i * 7 % 5 * .05), back = d * (1 - .42 * (1 - f)); double cos = Math.Cos(an), sin = Math.Sin(an);
            c.DrawLine(Round(k == 0 ? a : b, r * .022 * (1 - f * .6), dim), new Point(x + cos * back, y + sin * back + H * .8), new Point(x + cos * d, y + sin * d + H));
            c.DrawEllipse(B(0xFFFFFF, dim), null, new Point(x + cos * d, y + sin * d + H), r * .016, r * .016);
        }
    }

    // ---- a golden lamp: smoke swirls up, and the photo comes out of it ----

    // Your photo, five balloons, and a passenger.

}
