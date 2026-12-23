using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Germu as a line of light: two ears, two eyes and a nose. One shape with moving parts, so one mood flows into the next. Drawn from numbers (Pose), sharp at any size.
// Love .. Stargaze are the acts Germu plays by herself (see DayActs / NightActs).
enum Mood { Idle, Blink, Happy, Sleep, Charge, Love, Surprised, Tilt, Treat, Yawn, Stargaze }

static partial class Mascot
{
    // by day and at night (19:00-6:00) she goes through these
    public static readonly Mood[] DayActs = { Mood.Idle, Mood.Idle, Mood.Tilt, Mood.Happy, Mood.Idle, Mood.Love, Mood.Surprised, Mood.Idle, Mood.Treat }, NightActs = { Mood.Idle, Mood.Stargaze, Mood.Tilt, Mood.Yawn, Mood.Idle, Mood.Love, Mood.Stargaze };
    public static bool Night(DateTime t) { return t.Hour >= 19 || t.Hour < 6; }
    // on: what she stands on. On a pale surface light can't glow, so the line is dark there.
    public enum On { Any, Pale, Black }

    // everything that can move. Drop: how far each ear hangs; Flop: how far each is folded over; Lids 1 open; Smile: closed eyes curve up; Cut: a bite out of the eyes, so they look aside
    public class Pose
    {
        public double DropL, DropR, FlopL, FlopR, Lids = 1, Big = 1, Smile, Cut, X, Y, Tilt, Jaw; public Color Line, Glow;
        double[] All { get { return new[] { DropL, DropR, FlopL, FlopR, Lids, Big, Smile, Cut, X, Y, Tilt, Jaw, Line.R, Line.G, Line.B, Glow.R, Glow.G, Glow.B }; } }
        static byte Part(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
        public static Pose From(double[] v) { return new Pose { DropL = v[0], DropR = v[1], FlopL = v[2], FlopR = v[3], Lids = v[4], Big = v[5], Smile = v[6], Cut = v[7], X = v[8], Y = v[9], Tilt = v[10], Jaw = v[11], Line = Color.FromRgb(Part(v[12]), Part(v[13]), Part(v[14])), Glow = Color.FromRgb(Part(v[15]), Part(v[16]), Part(v[17])) }; }
        public double[] Numbers() { return All; }
    }
    static Color C(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    public static Pose Of(Mood m, int look)
    {
        var p = new Pose { X = look * 1.5, Line = C(0xC9F0FA), Glow = C(0x4FC3F0) };
        switch (m)
        {
            case Mood.Blink: p.Lids = 0; break;
            case Mood.Happy: p.Lids = 0; p.Smile = 1; p.Jaw = .8; p.X = 0; p.Line = C(0xF9E3AE); p.Glow = C(0xF2B531); break;
            case Mood.Treat: p.Big = 1.15; p.Jaw = 1; p.Y = -.8; p.Line = C(0xF9E3AE); p.Glow = C(0xF2B531); break;
            case Mood.Love: p.Lids = 0; p.Smile = 1; p.X = 0; p.Line = C(0xFBCFDB); p.Glow = C(0xFF4F86); break;
            case Mood.Sleep: p.Lids = 0; p.X = 0; p.DropL = p.DropR = 1; p.Glow = C(0x3E9BFF); break;
            case Mood.Yawn: p.Lids = 0; p.X = 0; p.DropL = p.DropR = .55; p.Jaw = 1.7; p.Glow = C(0x3E9BFF); break;
            case Mood.Charge: p.Line = C(0x86F7A2); p.Glow = C(0x22D65A); break;
            case Mood.Surprised: p.Big = 1.5; p.Line = C(0xDDF7FF); break;
            case Mood.Tilt: p.FlopR = 1; p.Tilt = 8; p.Cut = 1; p.X = look == 0 ? 1.5 : look * 1.5; break;
            case Mood.Stargaze: p.Big = 1.12; p.Y = -2.4; p.Cut = .8; p.X = 1.6; p.Line = C(0xDCD6FF); p.Glow = C(0x8A6CFF); break;
        }
        return p;
    }
    // how she takes a message, once its card is gone; a message from another app makes her look up
    internal static Mood Feels(string id) { if (id == null || !id.StartsWith("germu.") && id != "bills" && id != "limits") return Mood.Surprised; switch (id) { case "germu.download": case "germu.phone": case "germu.usb": case "germu.cards": return Mood.Treat; case "germu.phone.on": case "germu.task": case "germu.habit": case "germu.morning": case "germu.buds": return Mood.Happy; case "germu.recap": return Mood.Love; case "germu.battery": case "limits": return Mood.Yawn; default: return Mood.Surprised; } }
    // seconds one round of the hearts, the Zs or the sparks takes; 0: this mood has nothing that floats
    internal static double Round_(Mood m) { return m == Mood.Love ? 2.4 : m == Mood.Sleep ? 3.2 : m == Mood.Charge ? 1.4 : m == Mood.Surprised ? .9 : m == Mood.Stargaze ? 2.6 : 0; }

    static readonly Dictionary<string, DrawingImage> cache = new Dictionary<string, DrawingImage>(); public static void ClearCache() { cache.Clear(); }
    public static DrawingImage Get(Mood mood, int look, On ground = On.Any)
    {
        string key = (int)mood + "." + look + Bond.Wear + (int)ground; DrawingImage img; if (cache.TryGetValue(key, out img)) return img;
        var all = new DrawingGroup(); using (var g = all.Open()) Draw(g, Of(mood, look), mood, .55, ground); all.Freeze(); img = new DrawingImage(all); img.Freeze(); cache[key] = img; return img;
    }

    static readonly double[][] up = { new[] { 14.5, 43.0 }, new[] { 9, 36.0 }, new[] { 10.6, 22.0 }, new[] { 12, 10.4 }, new[] { 17, 10.5 }, new[] { 22, 11.0 }, new[] { 31.2, 28.9 } }, hang = { new[] { 15.5, 43.0 }, new[] { 9, 41.0 }, new[] { 3, 37.4 }, new[] { .4, 35.2 }, new[] { 5.6, 32.2 }, new[] { 18, 23.4 }, new[] { 31.2, 28.4 } }, fold = { new[] { 14.5, 43.0 }, new[] { 10.8, 36.4 }, new[] { 4.2, 38.6 }, new[] { 2.2, 22.4 }, new[] { 16.6, 20.6 }, new[] { 24.6, 21.6 }, new[] { 31.2, 28.9 } };
    static readonly double[][] upIn = { new[] { 19, 18.6 }, new[] { 24.4, 23.4 }, new[] { 26, 30.4 }, new[] { 21.0, 32 }, new[] { 18.2, 36.6 } }, hangIn = { new[] { 16.2, 39.2 }, new[] { 18.0, 36 }, new[] { 20, 34.6 }, new[] { 21.4, 33.4 }, new[] { 23.4, 33.0 } }, foldIn = { new[] { 17.6, 37.6 }, new[] { 20.0, 35 }, new[] { 22.2, 32.2 }, new[] { 20.0, 28.6 }, new[] { 16.8, 26.0 } };
    static Point At(double[][] a, double[][] b, double[][] c, int i, double drop, double flop, bool right) { double x = a[i][0] + (b[i][0] - a[i][0]) * drop + (c[i][0] - a[i][0]) * flop, y = a[i][1] + (b[i][1] - a[i][1]) * drop + (c[i][1] - a[i][1]) * flop; return new Point(right ? 80 - x : x, y); }
    static Geometry Freeze(StreamGeometry g) { g.Freeze(); return g; }
    // the whole outline in one stroke: up the left side, round the ear, over the forehead, and down again
    static Geometry Outline(Pose p) { Func<int, bool, Point> e = (i, r) => At(up, hang, fold, i, r ? p.DropR : p.DropL, r ? p.FlopR : p.FlopL, r); var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(11.4, 56), false, false); c.QuadraticBezierTo(new Point(11.9, 48), e(0, false), true, true); for (int i = 1; i < 6; i += 2) c.QuadraticBezierTo(e(i, false), e(i + 1, false), true, true); c.QuadraticBezierTo(new Point(40, 25), e(6, true), true, true); for (int i = 5; i > 0; i -= 2) c.QuadraticBezierTo(e(i, true), e(i - 1, true), true, true); c.QuadraticBezierTo(new Point(68.1, 48), new Point(68.6, 56), true, true); } return Freeze(s); }
    static Geometry Inner(Pose p, bool r) { Func<int, Point> e = i => At(upIn, hangIn, foldIn, i, r ? p.DropR : p.DropL, r ? p.FlopR : p.FlopL, r); var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(e(0), false, false); c.QuadraticBezierTo(e(1), e(2), true, true); c.QuadraticBezierTo(e(3), e(4), true, true); } return Freeze(s); }
    static Pen Line_(Color c, double w, byte a = 255) { var p = new Pen(Mat.S(Color.FromArgb(a, c.R, c.G, c.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static Geometry Lid(double x, double y, double bend) { var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(x - 5.2, y - bend * .32), false, false); c.QuadraticBezierTo(new Point(x, y + bend), new Point(x + 5.2, y - bend * .32), true, true); } return Freeze(s); }

    // t: seconds into the round of what floats around her
    public static void Draw(DrawingContext g, Pose p, Mood m, double t, On ground)
    {
        bool pale = ground == On.Pale; var ink = pale ? Dark(p.Glow) : p.Line; var glow = p.Glow; Action<Geometry, double, byte> stroke = (s, w, a) => { if (!pale) { g.DrawGeometry(null, Line_(glow, w + 6.5, (byte)(a * .11)), s); g.DrawGeometry(null, Line_(glow, w + 3, (byte)(a * .24)), s); } g.DrawGeometry(null, Line_(ink, w, a), s); }; Action<Geometry, byte> fill = (s, a) => { if (!pale) { g.DrawGeometry(null, Line_(glow, 5.5, (byte)(a * .14)), s); g.DrawGeometry(null, Line_(glow, 2.4, (byte)(a * .28)), s); } g.DrawGeometry(Mat.S(Color.FromArgb(a, ink.R, ink.G, ink.B)), null, s); };
        var frame = new Rect(0, 0, 80, 66); g.DrawRectangle(Brushes.Transparent, null, frame); g.PushClip(new RectangleGeometry(frame)); g.PushTransform(new TranslateTransform(-2.6 * (p.FlopR - p.FlopL), 0)); g.PushTransform(new RotateTransform(p.Tilt, 40, 52));
        var shape = Outline(p); if (!pale) g.DrawGeometry(Mat.S(Color.FromArgb(22, glow.R, glow.G, glow.B)), null, shape); stroke(shape, 2.7, 255); foreach (bool r in new[] { false, true }) g.DrawGeometry(null, Line_(pale ? ink : Between(p.Line, p.Glow, .4), 2, 200), Inner(p, r));
        double ey = 48 + p.Y, open = Math.Max(0, Math.Min(1.2, p.Lids)); foreach (double x0 in new[] { 27.3, 52.7 })
        {
            double x = x0 + p.X; if (open < .22) { stroke(Lid(x, ey, 3.7 - 10.2 * p.Smile), 2.4, 255); continue; } double rx = 4.1 * p.Big, ry = 4.6 * p.Big * Math.Min(1.1, open); Geometry eye = new EllipseGeometry(new Point(x, ey), rx, ry); if (p.Cut > .05) { eye = Geometry.Combine(new EllipseGeometry(new Point(x, ey), rx * 1.12, ry * 1.12), new EllipseGeometry(new Point(x + Math.Sign(p.X) * rx * .55, ey + (p.Y < -1 ? -.9 : 0)), rx * .74 * p.Cut, ry * .74 * p.Cut), GeometryCombineMode.Exclude, null); } eye.Freeze(); fill(eye, 255);
        }
        var nose = new StreamGeometry(); using (var c = nose.Open()) { double nx = 40 + p.X * .35, ny = 55.4 + p.Y * .3; c.BeginFigure(new Point(nx - 4.2, ny - .7), true, true); c.QuadraticBezierTo(new Point(nx - 4, ny - 2.3), new Point(nx, ny - 2.3), true, true); c.QuadraticBezierTo(new Point(nx + 4, ny - 2.3), new Point(nx + 4.2, ny - .7), true, true); c.QuadraticBezierTo(new Point(nx + 3.2, ny + 2.8), new Point(nx, ny + 2.9), true, true); c.QuadraticBezierTo(new Point(nx - 3.2, ny + 2.8), new Point(nx - 4.2, ny - .7), true, true); } nose.Freeze(); fill(nose, 255);
        if (p.Jaw > .08) { double w = 2.6 + p.Jaw, h = 3.2 * p.Jaw; g.DrawGeometry(Mat.S(Color.FromArgb(235, 0xFF, 0x7C, 0x98)), Line_(ink, 1.1), new EllipseGeometry(new Point(40 + p.X * .35, 59.6 + h * .5), w, h * .62)); }
        string wear = Bond.Wear; if (wear.Length > 0) { var d = new DrawingGroup(); Dress(d, wear); g.DrawDrawing(d); }
        g.Pop(); g.Pop(); Floats(g, m, t, pale); g.Pop();
    }
    static Color Between(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    static Color Dark(Color glow) { return Between(glow, Color.FromRgb(18, 24, 40), .62); }
    static double Fade(double u) { return Math.Max(0, Math.Min(1, Math.Min(u / .18, (1 - u) / .3))); }

    // hearts, Zs, a bolt, sparks, stars: what is in the air around her
    static void Floats(DrawingContext g, Mood m, double t, bool pale)
    {
        double all = Round_(m); if (m == Mood.Treat) { g.DrawGeometry(Mat.S(C(pale ? 0x9A7B4Fu : 0xF5EBDC)), null, Geometry.Parse("M37.2 13.6 A2.6 2.6 0 1 1 40.2 10.1 L48.2 14.6 A2.6 2.6 0 1 1 50.2 18.6 A2.6 2.6 0 1 1 46.2 20.6 L38.2 16.1 A2.6 2.6 0 1 1 37.2 13.6 Z")); return; } if (all == 0) return; t = t % all / all;
        Action<Geometry, Color, double> lit = (s, c, a) => { if (a <= 0) return; g.PushOpacity(Math.Min(1, a)); if (!pale) { g.DrawGeometry(null, Line_(c, 5, 40), s); g.DrawGeometry(null, Line_(c, 2.2, 80), s); } g.DrawGeometry(Mat.S(pale ? Between(c, Colors.Black, .3) : c), null, s); g.Pop(); };
        if (m == Mood.Love) for (int i = 0; i < 2; i++) { double u = (t + i * .5) % 1, k = .75 + .75 * u; lit(Geometry.Parse(Heart(35.5 + i * 9 + 2.2 * Math.Sin(u * 5 + i * 2), 23 - 15 * u, k * .95)), i == 0 ? C(0xFF4F78) : C(0xFF8FAE), Fade(u)); }
        else if (m == Mood.Sleep) for (int i = 0; i < 2; i++) { double u = (t + i * .5) % 1, k = 1.8 + 2.8 * u, x = 48 + 23 * u + 1.2 * Math.Sin(u * 6), y = 24 - 19 * u; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(x - k * .7, y - k), false, false); c.LineTo(new Point(x + k * .7, y - k), true, true); c.LineTo(new Point(x - k * .7, y + k), true, true); c.LineTo(new Point(x + k * .7, y + k), true, true); } s.Freeze(); g.PushOpacity(Fade(u)); if (!pale) g.DrawGeometry(null, Line_(C(0x2E8BFF), 4.4, 70), s); g.DrawGeometry(null, Line_(C(pale ? 0x2459A8u : 0x7DBBFF), 1.5), s); g.Pop(); }
        else if (m == Mood.Surprised) { double a = t < .08 || t > .16 && t < .24 ? .35 : 1; g.PushTransform(new ScaleTransform(1 + .1 * Math.Sin(t * 12), 1 + .1 * Math.Sin(t * 12), 40, 15)); lit(Geometry.Parse("M42.6 5 L35.6 15.4 H39.6 L37.6 24 L45 12.6 H40.8 Z"), C(0xFFD84A), a); g.Pop(); }
        else if (m == Mood.Charge) { double[][] at = { new[] { 40, 14, -60.0 }, new[] { 5.5, 40, 50.0 }, new[] { 74.5, 33, -45.0 }, new[] { 52, 6, -75.0 }, new[] { 4, 20, 20.0 } }; for (int i = 0; i < at.Length; i++) { double u = (t + i * .37) % 1, w = at[i][2] * Math.PI / 180, r = 1.6 + 2.2 * u; g.PushOpacity(Fade(u)); g.DrawLine(Line_(C(pale ? 0x1A7F3Cu : 0x5BF08A), 1.5), new Point(at[i][0] - Math.Cos(w) * r, at[i][1] - Math.Sin(w) * r - 3 * u), new Point(at[i][0] + Math.Cos(w) * r, at[i][1] + Math.Sin(w) * r - 3 * u)); g.Pop(); } }
        else if (m == Mood.Stargaze) { double[][] at = { new[] { 40, 14, 1.0 }, new[] { 52, 7, .6 }, new[] { 30, 8, .5 } }; for (int i = 0; i < at.Length; i++) lit(Geometry.Parse(Star(at[i][0], at[i][1], at[i][2] * (.75 + .35 * Math.Sin((t + i * .33) * 6.283)))), C(0xFFE9A8), .55 + .45 * Math.Sin((t + i * .33) * 6.283)); }
    }
    static string F(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    static string Heart(double x, double y, double k) { return "M" + F(x) + " " + F(y + 3 * k) + " C" + F(x - 6 * k) + " " + F(y - 2 * k) + " " + F(x - 2 * k) + " " + F(y - 6 * k) + " " + F(x) + " " + F(y - 2.5 * k) + " C" + F(x + 2 * k) + " " + F(y - 6 * k) + " " + F(x + 6 * k) + " " + F(y - 2 * k) + " " + F(x) + " " + F(y + 3 * k) + " Z"; }
    static string Star(double x, double y, double k) { return "M" + F(x) + " " + F(y - 4 * k) + " Q" + F(x) + " " + F(y) + " " + F(x + 4 * k) + " " + F(y) + " Q" + F(x) + " " + F(y) + " " + F(x) + " " + F(y + 4 * k) + " Q" + F(x) + " " + F(y) + " " + F(x - 4 * k) + " " + F(y) + " Q" + F(x) + " " + F(y) + " " + F(x) + " " + F(y - 4 * k) + " Z"; }

    // for what she wears, and the living head in the breaks
    static Brush B(uint c) { return UI.B(c); }
    static void P(DrawingGroup g, string data, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, Geometry.Parse(data))); }
    static void S(DrawingGroup g, string data, uint stroke, double w) { var p = new Pen(B(stroke), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); g.Children.Add(new GeometryDrawing(null, p, Geometry.Parse(data))); }
    static void E(DrawingGroup g, double cx, double cy, double rx, double ry, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, new EllipseGeometry(new Point(cx, cy), rx, ry))); }
}

// Her in the notch: she moves from one mood to the next, and what floats around her moves for the first seconds of a mood. Then nothing runs until something changes.
class Pup : FrameworkElement
{
    const double Plays = 9; double[] now, speed, goal; Mood mood; Mascot.On ground; double t = .55, left; readonly SpringRun run; readonly DispatcherTimer slow = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(55) };
    public Pup() { IsHitTestVisible = false; run = new SpringRun(Move); slow.Tick += (s, e) => { t += .055; left -= .055; if (left <= 0 && Math.Abs(t % Mascot.Round_(mood) - .55) < .06 || left < -5 || !IsVisible) { slow.Stop(); t = .55; } InvalidateVisual(); }; IsVisibleChanged += (s, e) => { if (!IsVisible) slow.Stop(); }; Unloaded += (s, e) => slow.Stop(); }
    public void Show(Mood m, int look, Mascot.On on)
    {
        goal = Mascot.Of(m, look).Numbers(); ground = on; if (now == null || !Motions.Any) { now = (double[])goal.Clone(); speed = new double[goal.Length]; } if (m != mood || t == 0) { mood = m; t = 0; left = Plays; } slow.Stop(); if (Mascot.Round_(m) > 0 && left > 0 && Motions.Full) slow.Start(); else t = .55; InvalidateVisual(); run.Go();
    }
    // the lids are quick, colours don't swing, all the rest may go a little too far and come back
    internal static bool Step(double[] now, double[] speed, double[] goal, double dt) { bool more = false; for (int i = 0; i < now.Length; i++) { double hard = i == 4 ? 900 : i >= 12 ? 90 : 210, brake = i == 4 ? 60 : i >= 12 ? 19 : Motions.Brake(210, 14); for (int n = 0; n < 4; n++) { speed[i] += ((goal[i] - now[i]) * hard - speed[i] * brake) * dt / 4; now[i] += speed[i] * dt / 4; } double near = i >= 12 ? .8 : .004; if (Math.Abs(goal[i] - now[i]) > near || Math.Abs(speed[i]) > near * 12) more = true; else { now[i] = goal[i]; speed[i] = 0; } } return more; }
    bool Move(double dt) { bool more = Step(now, speed, goal, Math.Min(.034, dt)); InvalidateVisual(); return more && IsVisible; }
    protected override void OnRender(DrawingContext g) { if (now == null) return; double k = Math.Min(ActualWidth / 80, ActualHeight / 66); g.PushTransform(new MatrixTransform(k, 0, 0, k, (ActualWidth - 80 * k) / 2, (ActualHeight - 66 * k) / 2)); Mascot.Draw(g, Mascot.Pose.From(now), mood, t, ground); g.Pop(); }
}
