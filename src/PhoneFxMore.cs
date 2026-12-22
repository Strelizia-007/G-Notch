using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

// More arrival effects: Aurora, Meteor, Wave, Plane, Fireworks, Genie and Balloons. Same rules as in PhoneFx.cs:
// everything is drawn from p (0..1 through the move) and t (milliseconds), so any moment can be drawn on its own.
partial class PhoneFx
{
    // The groups the settings window shows.
    public static readonly Tuple<string, string[]>[] Groups = {
        Tuple.Create("Light", new[] { "Rainbow", "Aurora", "Fireworks" }), Tuple.Create("Space", new[] { "Portal", "Meteor" }), Tuple.Create("Nature", new[] { "Volcano", "Wave" }),
        Tuple.Create("Play", new[] { "Goal", "Plane" }), Tuple.Create("Magic", new[] { "Genie", "Balloons" }) };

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

    static void Meteor(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double env = Math.Sin(Math.PI * Clamp(p)), q = Clamp((p - .08) / .46), e = q * q, hx = W * .44, hy = H * .6, x = Mix(W * 1.1, hx, e), y = Mix(-H * .2, hy, e);
        Night(c, W, H, .5 * env); Stars(c, W, H, t, env, .8);
        if (q > 0 && q < 1)
        {
            for (int i = 16; i > 0; i--) { double z = Clamp((p - .08) / .46 - i * .018), zz = z * z, r = H * .085 * (1 - i / 18.0); c.DrawEllipse(B(i < 5 ? 0xFFF0B0u : i < 10 ? 0xFF9A2Eu : 0xE0342Bu, .5 * (1 - i / 17.0)), null, new Point(Mix(W * 1.1, hx, zz) + Math.Sin(t / 40 + i) * r * .15, Mix(-H * .2, hy, zz)), r, r); }
            Card(c, pic, x, y, H * .14, 1, t / 260); return;
        }
        if (q < 1) return;
        double f = Clamp((p - .54) / .4), ring = Out(f) * H * .62;
        c.DrawEllipse(B(0xFFF6D8, .8 * (1 - Clamp(f * 5))), null, new Point(hx, hy), W, H);
        c.DrawEllipse(null, new Pen(B(0xFFB02E, 1 - f), H * .02 * (1 - f) + 1), new Point(hx, hy), ring, ring * .42);
        for (int i = 0; i < 34; i++) { double a = -Math.PI * (i + .5) / 34, d = H * (.3 + i * 29 % 34 / 60.0) * Out(f), s = H * .014 * (1 - f) * (1 + i % 3); c.DrawRectangle(B(i % 3 == 0 ? 0xFFD76Au : i % 3 == 1 ? 0xFF7A2Bu : 0x8A7F78u, 1 - f), null, new Rect(hx + Math.Cos(a) * d * 1.3, hy + Math.Sin(a) * d + f * f * H * .3, s, s)); }
        double up = Out(f * 1.6); Card(c, pic, hx, hy - up * H * .14, H * (.1 + .12 * up), 1, (1 - up) * 1.2);
    }

    static void Wave(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double rise = Out(p / .3) * (1 - Ease((p - .8) / .2)); uint[] sea = { 0x0B3C74, 0x1466A8, 0x23A0D8 };
        double q = Ease((p - .1) / .74), px = W * (1.08 - q * .72);
        Func<double, int, double> top = (x, k) => H * (1.02 - rise * (.30 + .06 * k)) + Math.Sin(x / W * 9 + t / (300 + 60 * k) + k * 1.4) * H * .035 - Math.Exp(-Math.Pow((x - px - W * .04) / (W * .13), 2)) * H * .17 * rise;
        for (int k = 2; k >= 0; k--)
        {
            var pts = new List<Point> { new Point(0, H) }; for (int i = 0; i <= 40; i++) { double x = W * i / 40; pts.Add(new Point(x, top(x, k))); } pts.Add(new Point(W, H));
            c.DrawGeometry(B(sea[2 - k], .82), null, Shape(pts));
            if (k == 0) for (int i = 0; i < 40; i++) c.DrawLine(Round(0xFFFFFF, H * .007, .75 * rise), pts[i + 1], pts[Math.Min(41, i + 2)]);
        }
        double y = top(px, 0), lean = Math.Atan2(top(px + W * .03, 0) - top(px - W * .03, 0), W * .06); Card(c, pic, px, y - H * .1, H * .19, (p - .08) * 8, lean);
        for (int i = 0; i < 18; i++) { double f = (t / 900 + i / 18.0) % 1; c.DrawEllipse(B(0xE8F8FF, (1 - f) * .8 * rise), null, new Point(px + W * .04 + i * 7 % 18 / 18.0 * W * .1 + f * W * .04, y - Math.Sin(f * 3) * H * .14), H * .006 * (1 + i % 3), H * .006 * (1 + i % 3)); }
    }

    // a paper plane: over the screen, one loop, and up into the notch
    static Point Flight(double q, double W, double H)
    {
        double a = Clamp((q - .32) / .3) * Math.PI * 2, r = H * .17; double x = q < .32 ? Mix(W * 1.08, W * .52, q / .32) : q < .62 ? W * .52 : Mix(W * .52, W * .5, (q - .62) / .38), y = q < .32 ? H * .62 : q < .62 ? H * .62 : Mix(H * .62, -H * .05, Ease((q - .62) / .38));
        if (q >= .62) x -= Math.Sin((q - .62) / .38 * Math.PI) * W * .22;
        return new Point(x - (q >= .32 && q < .62 ? Math.Sin(a) * r * 1.4 : 0), y - (q >= .32 && q < .62 ? (1 - Math.Cos(a)) * r : 0));
    }
    static void Plane(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double q = Clamp((p - .04) / .88); for (int i = 1; i < 26; i++) { double z = q - i * .013; if (z > 0) c.DrawEllipse(B(0xFFFFFF, .75 * (1 - i / 26.0)), null, Flight(z, W, H), H * .0045, H * .0045); }
        var at = Flight(q, W, H); var next = Flight(Math.Min(1, q + .012), W, H); var was = q >= 1 ? Flight(.98, W, H) : at; double turn = Math.Atan2(next.Y - was.Y, next.X - was.X) * 180 / Math.PI, u = H * .13 * (1 - .55 * Clamp((q - .7) / .3));
        c.PushTransform(new TranslateTransform(at.X, at.Y)); c.PushTransform(new RotateTransform(turn)); c.PushTransform(new ScaleTransform(u, Math.Abs(turn) > 90 ? -u : u));
        c.DrawGeometry(B(0xC9D4E6), null, Geometry.Parse("M1.1,0 L-.9,-.12 -.55,.34 Z")); c.DrawGeometry(Brushes.White, null, Geometry.Parse("M1.1,0 L-1.05,-.75 -.72,-.12 Z")); c.DrawGeometry(B(0xE6ECF7), null, Geometry.Parse("M1.1,0 L-.72,-.12 -.9,.62 Z"));
        c.Pop(); c.Pop(); c.Pop(); Card(c, pic, at.X, at.Y - u * .55, u * 1.15, (p - .02) * 10, turn > 90 || turn < -90 ? (turn - 180) * Math.PI / 180 * .4 : turn * Math.PI / 180 * .4);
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
    static void Fireworks(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double env = Math.Sin(Math.PI * Clamp(p)), up = Clamp((p - .04) / .34), x = W * .5, y0 = H * .40; Night(c, W, H, .55 * env); Stars(c, W, H, t, env, .7);
        Func<double, Point> path = z => new Point(x + Math.Sin(z * 5) * W * .03 * (1 - z), Mix(H * 1.12, y0, Out(z)));
        if (up < 1)
        {
            for (int i = 1; i < 26; i++) { double z = up - i * .016; if (z <= 0) break; var s = path(z); c.DrawEllipse(B(i % 3 == 0 ? 0xFFFFFFu : i % 3 == 1 ? 0xFFD76Au : 0xFF8A2Bu, 1 - i / 26.0), null, new Point(s.X + Math.Sin(i * 9 + t / 60) * H * .012 * i / 8, s.Y), H * .009 * (1 - i / 30.0), H * .009 * (1 - i / 30.0)); }
            var at = path(up); Card(c, pic, at.X, at.Y, H * .11, 1, Math.Sin(t / 70) * .05); return;
        }
        double[,] sky = { { .20, .30, .46, .20 }, { .80, .26, .52, .22 }, { .33, .62, .60, .15 }, { .69, .60, .66, .17 }, { .12, .56, .70, .13 }, { .89, .55, .73, .14 } }; uint[] hue = { 0x4CC9FF, 0xFFFFFF, 0xFF5C9A, 0xFFD04A, 0x7BE39A, 0xE8FFB0, 0xB98CFF, 0xFFFFFF, 0xFFB02E, 0xFF5A2B, 0x64D2FF, 0xB98CFF };
        for (int i = 0; i < 6; i++) Burst(c, W * sky[i, 0], H * sky[i, 1], H * sky[i, 3], (p - sky[i, 2]) / .26, hue[i * 2], hue[i * 2 + 1]);
        double f = (p - .38) / .4; Burst(c, x, y0, H * .44, f, 0xFFD76A, 0xFF5C9A);
        double pop = Clamp((p - .38) / .16), big = 1 + .35 * Math.Sin(pop * Math.PI); Card(c, pic, x, y0 + Math.Sin(t / 500) * H * .008, H * Mix(.11, .24, Out(pop)) * (pop < 1 ? big : 1), 1, (1 - Out(pop)) * .5 + Math.Sin(t / 620) * .03);
    }

    // ---- a golden lamp: smoke swirls up, and the photo comes out of it ----
    static void Genie(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double show = Out(p / .16) * (1 - Clamp((p - .9) / .1)), u = H * .105, lx = W * .60, ly = H * (1.16 - .30 * show), rub = Math.Sin(t / 38) * .035 * Clamp(p / .08) * (1 - Clamp((p - .2) / .06)), rise = Ease((p - .2) / .42);
        Night(c, W, H, .42 * Math.Sin(Math.PI * Clamp(p))); double sx = lx - u * 1.95, sy = ly - u * .78, tx = W * .5, ty = H * .36;
        Func<double, Point> way = z => new Point(Mix(sx, tx, Ease(z)) + Math.Sin(z * 5.2 - t / 520) * W * .045 * Math.Sin(z * Math.PI), Mix(sy, ty, z));
        uint[] fog = { 0x5B2BD6, 0xB14CFF, 0x37C8FF }; double fade = 1 - Clamp((p - .82) / .14);
        if (rise > 0) for (int k = 0; k < 3; k++)
        {
            var l = new List<Point>(); var r = new List<Point>(); int n = 30;
            for (int i = 0; i <= n; i++) { double z = i / (double)n * rise; var a = way(z); double w = H * (.010 + .19 * z * z * (1 + .25 * Math.Sin(z * 9 - t / 210 + k * 2))) * (1 - k * .24), o = Math.Sin(z * 7 - t / 260 + k * 2.1) * H * .035 * z; l.Add(new Point(a.X - w + o, a.Y)); r.Add(new Point(a.X + w + o, a.Y)); }
            r.Reverse(); l.AddRange(r); c.DrawGeometry(Line(0, sy, 0, ty - H * .05, S(fog[k], .85 * fade, 0), S(fog[(k + 1) % 3], .55 * fade, .55), S(fog[(k + 2) % 3], 0, 1)), null, Shape(l));
        }
        for (int i = 0; i < 34 && rise > 0; i++) { double f = (t / 1500 + i / 34.0) % 1; if (f > rise) continue; var a = way(f); double tw = Math.Abs(Math.Sin(t / 170 + i * 2)), s = H * .0045 * (1 + i % 3); c.DrawEllipse(B(i % 3 == 0 ? 0xFFFFFFu : 0xFFE08Au, tw * fade), null, new Point(a.X + Math.Sin(i * 4.1) * H * .15 * f, a.Y + Math.Cos(i * 2.7) * H * .03), s, s); }
        double q = Out((p - .30) / .36); if (q > 0)
        {
            var a = way(Math.Min(rise, q)); double glow = H * .34 * q; var g = new RadialGradientBrush(C(0xFFE9B0, .55 * q * fade), C(0xB14CFF, 0)); g.Freeze(); c.DrawEllipse(g, null, a, glow, glow);
            Card(c, pic, a.X, a.Y, H * .24 * q, q * 4, (1 - q) * -2.2 + Math.Sin(t / 520) * .04);
        }
        c.PushTransform(new RotateTransform(rub * 180 / Math.PI, lx, ly)); c.PushTransform(new TranslateTransform(lx, ly)); c.PushTransform(new ScaleTransform(u, u));
        var gold = Line(0, -1.1, 0, .75, S(0xFFF0B0, 1, 0), S(0xFFC23A, 1, .4), S(0xB8690F, 1, 1));
        c.DrawEllipse(B(0, .35), null, new Point(0, .82), 1.5, .13); c.DrawGeometry(null, new Pen(gold, .17) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse("M1.05,-.25 C2.1,-.95 2.2,.45 .95,.22"));
        c.DrawGeometry(gold, null, Geometry.Parse("M-1.0,.12 C-1.45,.02 -1.55,-.5 -2.05,-.82 L-1.78,-.92 C-1.3,-.68 -1.2,-.42 -.8,-.36 C-.4,-.62 .5,-.62 .95,-.3 C1.35,.05 .95,.5 .3,.58 L.62,.82 L-.62,.82 L-.3,.58 C-.7,.52 -.95,.36 -1.0,.12 Z"));
        c.DrawGeometry(B(0xC8781A), null, Geometry.Parse("M-.55,-.5 Q0,-.98 .55,-.5 Z")); c.DrawEllipse(B(0xFFE08A), null, new Point(0, -.86), .13, .13); c.DrawGeometry(null, Round(0xFFFFFF, .07, .7), Geometry.Parse("M-.72,-.1 Q-.4,-.36 .1,-.38")); c.DrawEllipse(B(0xE0218A), null, new Point(.1, .08), .15, .15); c.DrawEllipse(B(0xFFFFFF, .7), null, new Point(.06, .03), .045, .045);
        c.Pop(); c.Pop(); c.Pop();
    }

    // Your photo, five balloons, and a passenger.
    static void Balloons(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double q = Ease(p / .95), k = 1 - .5 * Clamp((p - .72) / .25), x = W * .5 + Math.Sin(t / 620) * W * .035 * (1 - q * .6), y = Mix(H * 1.45, -H * .04, q), s = H * .24 * k, sway = Math.Sin(t / 620 + .6) * .07;
        for (int i = 0; i < 6; i++) { double cx = W * ((i * .19 + t / 26000) % 1.1 - .05), cy = H * (.2 + i * 31 % 60 / 100.0), a = .28 * Math.Sin(Math.PI * Clamp(p)); foreach (var o in new[] { -.03, 0, .03 }) c.DrawEllipse(B(0xFFFFFF, a), null, new Point(cx + W * o, cy - (o == 0 ? H * .015 : 0)), W * .032, H * .026); }
        uint[] hue = { 0xFF5C7A, 0xFFD04A, 0x4CC9FF, 0x7BE39A, 0xB98CFF }; double[] ox = { -.95, -.5, 0, .5, .95 }, oy = { -1.75, -2.2, -2.4, -2.2, -1.75 };
        for (int i = 0; i < 5; i++)
        {
            var at = new Point(x + s * (ox[i] + Math.Sin(t / 480 + i) * .05), y + s * oy[i]); c.DrawLine(Round(0xFFFFFF, Math.Max(1, s * .012), .8), at, new Point(x + s * (ox[i] < 0 ? -.4 : .4), y - s * .4));
            c.DrawEllipse(B(hue[i]), null, at, s * .33, s * .4); c.DrawEllipse(B(0xFFFFFF, .4), null, new Point(at.X - s * .11, at.Y - s * .15), s * .07, s * .11);
        }
        c.DrawImage(Mascot.Get("A", (int)(t / 900) % 2 == 0 ? Mood.Happy : Mood.Love, 0), new Rect(x - s * .5, y - s * 1.12, s, s * .825)); Card(c, pic, x, y, s, 1, sway);
        foreach (var o in new[] { -.24, .24 }) c.DrawEllipse(B(0xF3D6B4), null, new Point(x + s * o, y - s * .46), s * .1, s * .07);   // her paws on the edge
    }
}
