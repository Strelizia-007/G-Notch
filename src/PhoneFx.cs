using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

// What you see while something arrives from your phone: drawn effects, each 2.6 seconds (seven more are in PhoneFxMore.cs). The same drawing is the
// full-screen show and the little cards in the settings window.
partial class PhoneFx : FrameworkElement
{
    public static readonly string[] Names = { "Rainbow", "Portal", "Volcano", "Goal", "Aurora", "Meteor", "Wave", "Plane", "Fireworks", "Genie", "Balloons" }, Says = { "A band of light", "Through the stars", "Into the fire", "Through the posts", "Northern lights", "Out of the sky", "Surfing in", "A loop and in", "A burst of colour", "Out of the lamp", "Up, up and in" };
    // Fetch and Dig were taken out in v1.11: whoever had one gets its replacement
    public static string Chosen { get { string n = Settings.Get("phone.fx", "Rainbow"); return n == "Fetch" ? "Fireworks" : n == "Dig" ? "Genie" : n; } }
    const double Long = 2.6;
    public string Name_ = "Rainbow"; public ImageSource Photo; public double P, T;
    protected override void OnRender(DrawingContext c) { if (ActualWidth > 4) { c.PushClip(new RectangleGeometry(new Rect(RenderSize))); Draw(Name_, c, ActualWidth, ActualHeight, P, T, Photo); c.Pop(); } }

    // ---- the full-screen show ----
    public static DateTime Landed = DateTime.MinValue;   // when the last file came: Germu is pleased for a while
    static Window win; static PhoneFx fx; static DateTime began; static int landed; static string lastName;
    public static void Play(ImageSource photo)
    {
        if (!Settings.Bool("phone.fxon", true) || !SystemParameters.ClientAreaAnimation) return;
        if (win != null) return;   // one at a time: more photos join the show that is running
        fx = new PhoneFx { Name_ = Chosen, Photo = photo };
        win = new Window { Left = 0, Top = 0, Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight, Content = fx };
        UI.Overlay(win, true); win.SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(win).Handle);
        began = DateTime.Now; win.Show();
        var last = DateTime.MinValue; EventHandler tick = null;
        tick = (s, e) =>
        {
            var now = DateTime.Now; if ((now - last).TotalMilliseconds < 21) return; last = now;   // about 45 a second: a full-screen see-through window is the most costly thing Windows can redraw
            fx.T = (now - began).TotalMilliseconds; fx.P = fx.T / 1000 / Long;
            if (fx.P >= 1) { CompositionTarget.Rendering -= tick; win.Close(); win = null; fx = null; return; }
            fx.InvalidateVisual();
        };
        CompositionTarget.Rendering += tick;
    }

    // A file is on the PC (checked): it joins the show, and when it was the last one the notch says so.
    public static void Land(ImageSource photo, string name, int left)
    {
        landed++; lastName = name; Landed = DateTime.Now;
        if (win == null) Play(photo); else if (fx.Photo == null) fx.Photo = photo;
        if (left > 0) return;
        int n = landed; landed = 0;
        Notify.Own("germu.phone", n == 1 ? lastName : n + " files from your phone", n == 1 ? "From your phone" : "In Downloads, From phone");
    }

    // ---- drawing ----
    static double Clamp(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
    static double Out(double x) { return 1 - Math.Pow(1 - Clamp(x), 3); }
    static Color C(uint rgb, double a) { return Color.FromArgb((byte)(255 * Clamp(a)), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
    static Brush B(uint rgb, double a = 1) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }
    static Brush Line(double x0, double y0, double x1, double y1, params GradientStop[] s) { var b = new LinearGradientBrush(new GradientStopCollection(s), new Point(x0, y0), new Point(x1, y1)) { MappingMode = BrushMappingMode.Absolute }; b.Freeze(); return b; }
    static GradientStop S(uint rgb, double a, double at) { return new GradientStop(C(rgb, a), at); }
    static Geometry Shape(IList<Point> p) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p[0], true, true); c.PolyLineTo(p, true, true); } g.Freeze(); return g; }

    static readonly Brush Sky = Line(0, 0, 0, 1, S(0xFF8A4C, 1, 0), S(0xEF2F7A, 1, .6), S(0x5A1684, 1, 1));
    static void Card(DrawingContext c, ImageSource pic, double x, double y, double s, double a, double rot)
    {
        if (a <= 0 || s <= 1) return;
        c.PushOpacity(Clamp(a)); c.PushTransform(new TranslateTransform(x, y)); c.PushTransform(new RotateTransform(rot * 180 / Math.PI));
        double w = s, h = s; if (pic != null) { double k = pic.Width / Math.Max(1, pic.Height); if (k > 1) h = s / Math.Min(k, 1.8); else w = s * Math.Max(k, .55); }
        for (int i = 1; i <= 4; i++) c.DrawRoundedRectangle(B(0, .09), null, new Rect(-w / 2 - i * s * .025, -h / 2 - i * s * .015, w + i * s * .05, h + i * s * .05), s * .16, s * .16);
        var r = new Rect(-w / 2, -h / 2, w, h); var pen = new Pen(Brushes.White, Math.Max(1.5, s * .035));
        if (pic != null) { var ib = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }; c.DrawRoundedRectangle(ib, pen, r, s * .1, s * .1); }
        else
        {
            var g = new LinearGradientBrush(new GradientStopCollection { S(0xFF8A4C, 1, 0), S(0xEF2F7A, 1, .6), S(0x5A1684, 1, 1) }, 90);
            c.DrawRoundedRectangle(g, pen, r, s * .14, s * .14); c.DrawEllipse(B(0xFFD76A), null, new Point(0, -s * .04), s * .19, s * .19);
        }
        c.Pop(); c.Pop(); c.Pop();
    }

    // p: 0..1 through the whole move; t: milliseconds, for things that keep moving
    public static void Draw(string name, DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        if (p < 0 || p >= 1) return;
        double end = 1 - Clamp((p - .92) / .08); c.PushOpacity(end);
        if (name == "Portal") Portal(c, W, H, p, t, pic); else if (name == "Volcano") Volcano(c, W, H, p, t, pic); else if (name == "Goal") Goal(c, W, H, p, t, pic);
        else if (name == "Aurora") Aurora(c, W, H, p, t, pic); else if (name == "Meteor") Meteor(c, W, H, p, t, pic); else if (name == "Wave") Wave(c, W, H, p, t, pic); else if (name == "Plane") Plane(c, W, H, p, t, pic);
        else if (name == "Fireworks") Fireworks(c, W, H, p, t, pic); else if (name == "Genie") Genie(c, W, H, p, t, pic); else if (name == "Balloons") Balloons(c, W, H, p, t, pic); else Rainbow(c, W, H, p, t, pic);
        c.Pop();
    }

    static void Rainbow(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double env = Math.Sin(Math.PI * Clamp(p)), front = W * (1.08 - Out(p) * .95), w = W * .30;
        for (int k = 0; k < 3; k++)
        {
            double x = front + k * W * .13, a = env * (.62 - k * .17);
            var g = Line(x - w / 2, 0, x + w / 2, 0, S(0xFF5A78, 0, 0), S(0xFF6E82, a, .18), S(0xFFCD6E, a, .34), S(0x96FFB4, a, .5), S(0x6EC8FF, a, .66), S(0xBE82FF, a, .82), S(0xBE82FF, 0, 1));
            var pts = new List<Point> { new Point(x - w, 0) };
            for (int i = 0; i <= 14; i++) { double y = H * i / 14; pts.Add(new Point(x - w / 2 + Math.Sin(y / H * 3.2 + t / 420 + k) * W * .03, y)); }
            pts.Add(new Point(x + w, H)); pts.Add(new Point(x + w, 0)); c.DrawGeometry(g, null, Shape(pts));
        }
        c.DrawRectangle(Line(W, 0, W * .8, 0, S(0xFFFFFF, .9 * env, 0), S(0xFFFFFF, 0, 1)), null, new Rect(W * .8, 0, W * .2, H));
        double q = Out((p - .12) / .7); Card(c, pic, W * (1.1 - q * .22), H * (.5 - q * .3), H * (.26 - q * .1), (p - .1) * 8, (1 - q) * -.25);
    }

    static readonly uint[] Rings = { 0x3B0F8F, 0x7A1FD0, 0xE0218A, 0xFF5A2B, 0xFFB02E, 0xFFF3C4 };
    static void Portal(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double o = Out(p / .3) * (1 - Clamp((p - .84) / .16)), cx = W, cy = H * .5, r = H * .46 * o;
        for (int i = 0; i < 24; i++)
        {
            double a = i * 2.4, d = H * (.3 + i * 37 % 60 / 60.0 * .75) * o, x = cx + Math.Cos(a) * d * 1.3, y = cy + Math.Sin(a) * d, s = H * .009 * (1 + i % 3);
            c.DrawGeometry(B(i % 3 != 0 ? 0xFFFFFFu : 0xFFD76Au, o * (.4 + .6 * Math.Abs(Math.Sin(t / 300 + i)))), null, Shape(new[] { new Point(x, y - s * 2), new Point(x + s * .4, y - s * .4), new Point(x + s * 2, y), new Point(x + s * .4, y + s * .4), new Point(x, y + s * 2), new Point(x - s * .4, y + s * .4), new Point(x - s * 2, y), new Point(x - s * .4, y - s * .4) }));
        }
        for (int i = 0; i < Rings.Length; i++)
        {
            double rr = r * (1 - i * .13); var pts = new List<Point>();
            for (int j = 0; j < 40; j++) { double a = j / 40.0 * Math.PI * 2, w = rr * (1 + .03 * Math.Sin(a * 6 + t / 260 + i)); pts.Add(new Point(cx + Math.Cos(a) * w * .8, cy + Math.Sin(a) * w)); }
            c.DrawGeometry(B(Rings[i]), null, Shape(pts));
        }
        c.DrawEllipse(B(0x0A0626), null, new Point(cx, cy), r * .28, r * .34);
        double px = W * .66 + Math.Cos(t / 1500) * W * .02, py = H * .32, ps = H * .055 * o;
        c.DrawEllipse(B(0xFF7A45), null, new Point(px, py), ps, ps); c.PushTransform(new RotateTransform(-20, px, py)); c.DrawEllipse(null, new Pen(B(0xFFD76A), ps * .22), new Point(px, py), ps * 1.8, ps * .5); c.Pop();
        double q = Clamp((p - .36) / .56), e = q * q * (3 - 2 * q), sx = W * (1.02 - e * .6), sy = H * (.5 - Math.Sin(e * 2.6) * .16), u = H * .075;
        if (q > 0 && q < 1)
        {
            for (int i = 1; i < 14; i++) c.DrawEllipse(B(i < 4 ? 0xFFD76Au : 0xD9B8FFu, (1 - i / 14.0) * .6), null, new Point(sx + i * u * .42, sy + Math.Sin(t / 90 + i) * u * .12 + i * i * .3), u * (.32 - i * .012), u * (.32 - i * .012));
            c.PushTransform(new TranslateTransform(sx, sy)); c.PushTransform(new RotateTransform(-10)); c.PushTransform(new ScaleTransform(u, u));
            c.DrawGeometry(B(0xFF3D5A), null, Geometry.Parse("M.7,-.7 L1.15,-1.05 1,0 1.15,1.05 .7,.7 Z")); c.DrawGeometry(Brushes.White, null, Geometry.Parse("M-1.5,0 Q-.8,-.85 1,-.5 L1,.5 Q-.8,.85 -1.5,0 Z")); c.DrawGeometry(B(0xFF3D5A), null, Geometry.Parse("M-1.5,0 Q-1.15,-.42 -.75,-.55 L-.75,.55 Q-1.15,.42 -1.5,0 Z"));
            c.Pop(); c.Pop(); c.Pop(); Card(c, pic, sx + u * .1, sy, u * .95, 1, -.18);
        }
        if (q >= .97) Card(c, pic, W * .42, H * .42, H * .2 * Out((q - .97) * 34), 1, 0);
    }

    static void Volcano(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double up = Out(p / .28) * (1 - Clamp((p - .88) / .12)), u = H * .05, bx = W * .74, by = H, hot = Clamp((p - .3) / .1) * (1 - Clamp((p - .7) / .2));
        var g = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(bx, by - H * .5), GradientOrigin = new Point(bx, by - H * .5), RadiusX = H * .7, RadiusY = H * .7 };
        g.GradientStops.Add(S(0xFF7828, (.2 + .5 * hot) * up, 0)); g.GradientStops.Add(S(0xFF3C14, 0, 1)); c.DrawRectangle(g, null, new Rect(0, 0, W, H));
        uint[] rock = { 0x5D1230, 0x74173A, 0x8C1C3D, 0xA32342, 0x4D0F2A };
        for (int r = 0; r < 10; r++)
        {
            int n = 3 + (int)(r * 1.05); double y = by - (10 - r) * u * up;
            for (int i = -n; i <= n; i++)
            {
                bool lava = Math.Abs(i) < 1 + r * .22 && (((r + i + (int)(t / 160)) % 3) + 3) % 3 == 0 && up > .5;
                c.DrawRectangle(B(lava ? hot > .1 ? 0xFFB02Eu : 0xFF5A2Bu : rock[(r * 13 + i * 7 + 90) % 5]), null, new Rect(bx + i * u * .5 - u * .25, y, u * .52, u * 1.04));
            }
        }
        double e = Clamp((p - .34) / .5); uint[] fire = { 0xFFD76A, 0xFF8A2B, 0xFF4A2B };
        if (e > 0 && e < 1) for (int i = 0; i < 46; i++)
        {
            double f = (e * 1.7 + i / 46.0) % 1, a = -1.57 + (i * 53 % 46 / 46.0 - .5) * 1.5, d = H * (.75 + i % 5 * .09), s = u * (.55 - .3 * f);
            c.DrawRectangle(B(fire[i % 3], (1 - f) * hot), null, new Rect(bx + Math.Cos(a) * d * f, by - 10 * u * up + Math.Sin(a) * d * f + H * .75 * f * f, s, s));
        }
        double q = Clamp((p - .38) / .5), k = Out(q); if (q > 0) Card(c, pic, bx - k * W * .34, by - 10 * u - Math.Sin(q * 2.25) * H * .42 + k * H * .1, H * .2, 1, (1 - k) * 2.4);
    }

    static void Goal(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double up = Out(p / .24) * (1 - Clamp((p - .9) / .1)), gx = W * .3, gy = H * 1.02, hh = H * .62 * up;
        c.DrawRectangle(Line(0, H, 0, H * .7, S(0x289646, .95 * up, 0), S(0x289646, 0, 1)), null, new Rect(0, H * .7, W, H * .3));
        for (int i = 0; i < 9; i++) c.DrawRectangle(B(0xFFFFFF, .55 * up), null, new Rect(W * (.05 + i * .115), H * .93, W * .006, H * .07));
        var pole = new Pen(B(0xFFD23C), H * .022) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        c.DrawLine(pole, new Point(gx, gy), new Point(gx, gy - hh * .42)); c.DrawLine(pole, new Point(gx - H * .2, gy - hh), new Point(gx - H * .2, gy - hh * .42)); c.DrawLine(pole, new Point(gx - H * .2, gy - hh * .42), new Point(gx + H * .2, gy - hh * .42)); c.DrawLine(pole, new Point(gx + H * .2, gy - hh * .42), new Point(gx + H * .2, gy - hh));
        double q = Clamp((p - .28) / .46), y = H * (.86 - Math.Sin(q * 2.2) * .6), won = Clamp((p - .72) / .1);
        for (int i = 6; i >= 1; i--) { double z = q - i * .025; if (z > 0 && q < 1) Card(c, pic, W * (1.05 - z * .75), H * (.86 - Math.Sin(z * 2.2) * .6), H * .17, .14 * (1 - i / 7.0), z * 9); }
        if (q > 0) Card(c, pic, W * (1.05 - q * .75), y, H * .19 * (1 + .25 * Math.Sin(won * 3.14)), 1, q < 1 ? q * 9.42 : 9.42);
        if (won <= 0) return;
        double f = Clamp((p - .72) / .24); uint[] bits = { 0xFF3D5A, 0xFFD76A, 0x4CC9FF, 0x7BE39A, 0xFFFFFF };
        for (int i = 0; i < 40; i++) { double a = i * 2.39, d = H * .5 * Out(f) * (.4 + i % 7 / 9.0); c.DrawRectangle(B(bits[i % 5], 1 - f), null, new Rect(gx + Math.Cos(a) * d, y + Math.Sin(a) * d + f * f * H * .2, H * .018, H * .03)); }
        var text = new FormattedText("IT'S GOOD!", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.Black, FontStretches.Normal), H * .12, Brushes.White, 1.25);
        c.PushOpacity(Clamp(won * 2)); c.DrawText(text, new Point(W * .66 - text.Width / 2, H * .2)); c.Pop();
    }
}
