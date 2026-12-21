using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

// More arrival effects: Aurora, Meteor, Wave and Plane, and three with Germu in them. Same rules as in PhoneFx.cs:
// everything is drawn from p (0..1 through the move) and t (milliseconds), so any moment can be drawn on its own.
partial class PhoneFx
{
    // The groups the settings window shows.
    public static readonly Tuple<string, string[]>[] Groups = {
        Tuple.Create("Light", new[] { "Rainbow", "Aurora" }), Tuple.Create("Space", new[] { "Portal", "Meteor" }), Tuple.Create("Nature", new[] { "Volcano", "Wave" }),
        Tuple.Create("Play", new[] { "Goal", "Plane" }), Tuple.Create("Germu", new[] { "Fetch", "Dig", "Balloons" }) };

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

    // ---- Germu ----
    // From the side: s is her height, (x, y) the ground under her middle, way -1 looks left and 1 right. go 0..1: how hard she runs.
    static void Dog(DrawingContext c, double x, double y, double s, double t, int way, double go, Mood mood)
    {
        c.PushTransform(new TranslateTransform(x, y - Math.Abs(Math.Sin(t / 85)) * s * .1 * go)); c.PushTransform(new ScaleTransform(-way, 1));   // drawn looking left
        double wag = Math.Sin(t / 70) * s * .1; var tail = new StreamGeometry(); using (var g = tail.Open()) { g.BeginFigure(new Point(s * .5, -s * .5), false, false); g.QuadraticBezierTo(new Point(s * .82, -s * .55), new Point(s * .86, -s * .95 + wag), true, true); } tail.Freeze();
        c.DrawGeometry(null, Round(0x2B1D14, s * .11), tail);
        for (int i = 0; i < 4; i++) { double a = Math.Sin(t / 62 + (i % 2) * 2.6 + (i / 2) * .9) * .62 * go, lx = (i < 2 ? -.3 : .38) * s + i % 2 * s * .1; c.DrawLine(Round(i % 2 == 0 ? 0xD9954Fu : 0xB97B3Du, s * .12), new Point(lx, -s * .34), new Point(lx + Math.Sin(a) * s * .3, -s * .05 - (1 - Math.Cos(a)) * s * .3)); }
        c.DrawEllipse(B(0xD9954F), null, new Point(s * .05, -s * .44), s * .53, s * .235); c.DrawEllipse(B(0x2B1D14), null, new Point(s * .14, -s * .54), s * .4, s * .13);
        c.PushTransform(new ScaleTransform(-way, 1, -s * .42, 0)); c.DrawImage(Mascot.Get("A", mood, 0), new Rect(-s * .92, -s * 1.12, s, s * .825)); c.Pop();
        c.Pop(); c.Pop();
    }
    static void Heart(DrawingContext c, double x, double y, double s, double a)
    {
        c.PushTransform(new TranslateTransform(x, y)); c.PushTransform(new ScaleTransform(s, s)); c.DrawGeometry(B(0xFF5C7A, a), null, Geometry.Parse("M0,.9 C-1.4,-.2 -.8,-1.1 0,-.4 C.8,-1.1 1.4,-.2 0,.9 Z")); c.Pop(); c.Pop();
    }

    // The photo is thrown in, she runs, leaps, catches it and takes it to the notch.
    static void Fetch(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double ground = H * .86, s = H * .24, run = Clamp(p / .36), catchX = W * .54, show = Out(p / .15) * (1 - Clamp((p - .9) / .1));
        c.DrawRectangle(Line(0, H, 0, H * .72, S(0x2E9B57, .8 * show, 0), S(0x2E9B57, 0, 1)), null, new Rect(0, H * .72, W, H * .28));
        double leap = Clamp((p - .36) / .16), up = Ease((p - .54) / .36), dx = Mix(-W * .12, catchX - W * .05, run), dy = ground - Math.Sin(leap * Math.PI / 2) * H * .22, size = s * (1 - .72 * up);
        if (up > 0) { dx = Mix(dx, W * .5, up); dy = Mix(dy, H * .02 + size, up) - Math.Sin(up * Math.PI) * H * .05; }
        c.DrawEllipse(B(0, .22 * show * (1 - up)), null, new Point(Mix(-W * .12, catchX - W * .05, run), ground + H * .01), s * .6 * (1 - leap * .3), H * .012);
        for (int i = 0; i < 6; i++) { double f = (t / 420 + i / 6.0) % 1; if (run < 1) c.DrawEllipse(B(0xE9DDBE, (1 - f) * .5), null, new Point(dx - s * (.5 + f * .8), ground - f * s * .22), s * .07 * (1 + f), s * .05 * (1 + f)); }
        Dog(c, dx, dy, size, t, 1, up > 0 ? .5 : leap > 0 ? .3 : 1, leap >= 1 ? Mood.Love : Mood.Happy);
        double fly = Clamp((p - .06) / .42), mx = dx + size * 1.0, my = dy - size * .5;
        if (fly < 1) Card(c, pic, Mix(W * 1.08, catchX + s * .72, fly), Mix(H * .3, ground - H * .22 - s * .62, fly) - Math.Sin(fly * Math.PI) * H * .2, H * .15, 1, fly * -5);
        else Card(c, pic, mx, my, H * .12 * (1 - .6 * up), 1, .12);
        if (leap >= 1) for (int i = 0; i < 5; i++) { double f = Clamp((p - .5) / .4 - i * .06); if (f > 0) Heart(c, catchX + Math.Sin(i * 2.2 + f * 3) * W * .06, H * (.5 - f * .35), H * .02, 1 - f); }
    }

    // She digs, earth flies, and the photo pops out of the hole.
    static void Dig(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double show = Out(p / .16) * (1 - Clamp((p - .9) / .1)), ground = H * (1.12 - .24 * show), s = H * .27, dig = p < .5 ? 1 : 0, hx = W * .43;
        var hill = new List<Point> { new Point(0, H * 1.02) }; for (int i = 0; i <= 30; i++) { double x = W * i / 30; hill.Add(new Point(x, ground + Math.Sin(i * .7) * H * .008 - Math.Exp(-Math.Pow((x - hx + W * .07) / (W * .045), 2)) * H * .07 * Clamp(p / .4))); } hill.Add(new Point(W, H * 1.02));
        double pop = Out((p - .46) / .2), away = Ease((p - .72) / .2), px = Mix(hx, W * .5, away), py = Mix(ground - pop * H * .42, H * .02, away);
        if (pop > 0) Card(c, pic, px, py, H * (.2 - .14 * away), 1, Math.Sin(pop * 6) * .14);
        c.DrawGeometry(Line(0, ground, 0, H, S(0x5E9E3A, 1, 0), S(0x6B4526, 1, .16), S(0x3E2614, 1, 1)), null, Shape(hill)); c.DrawEllipse(B(0x2A180C), null, new Point(hx, ground + H * .018), W * .035, H * .02);
        c.PushTransform(new RotateTransform(dig * -9, W * .52, ground)); Dog(c, W * .515, ground + H * .012, s, t, -1, dig * .8, dig > 0 ? Mood.Treat : Mood.Love); c.Pop();
        if (p < .6) for (int i = 0; i < 30; i++) { double f = (t / 520 + i / 30.0) % 1, a = -.5 - i * 13 % 30 / 30.0 * 1.1, d = H * .42 * f; c.DrawRectangle(B(i % 3 == 0 ? 0x8A5A30u : 0x5C3A1Eu, (1 - f) * show * dig), null, new Rect(hx + Math.Cos(a) * d * 1.5, ground + Math.Sin(a) * d + f * f * H * .28, H * .02 * (1 + i % 2), H * .02)); }
        if (pop > 0 && away < 1) for (int i = 0; i < 12; i++) { double a = i * .5236, d = H * (.13 + .1 * pop); c.DrawLine(Round(0xFFE08A, H * .005, (1 - away) * pop * .8), new Point(px + Math.Cos(a) * d, py + Math.Sin(a) * d), new Point(px + Math.Cos(a) * d * 1.2, py + Math.Sin(a) * d * 1.2)); }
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
