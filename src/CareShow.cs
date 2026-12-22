using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// What Germu can wear once the bond has grown: drawn in the 80x66 units of her portraits, over any look, and on the living head below.
static partial class Mascot
{
    public static readonly string[] Wears = { "bow", "glasses", "scarf", "cap" };
    const uint Gold = 0xFFFFD166, Bow = 0xFFFF5C7A, BowDark = 0xFFC93A5B, Knit = 0xFFE4574C, KnitLight = 0xFFFFF1E0, Board = 0xFF4A69B0, Under = 0xFF334C86;
    // left out where a look has something in that place already, or no neck to hold it
    static void Dress(DrawingGroup g, string style, string what)
    {
        double dy = style == "L" ? 14 : 0;
        if (what == "bow") { var b = new DrawingGroup { Transform = new TranslateTransform(style == "D" ? 2 : 0, dy) }; BowOf(b); g.Children.Add(b); }
        else if (what == "cap") { var c = new DrawingGroup { Transform = new TranslateTransform(0, dy + (style == "E" ? 2 : 0)) }; CapOf(c); g.Children.Add(c); }
        else if (what == "scarf" && !"CEHL".Contains(style)) ScarfOf(g);
        else if (what == "glasses" && style != "G" && style != "E")
        {
            double lx = "BHI".Contains(style) ? 30 : 29, y = style == "A" || style == "K" ? 36 : style == "B" || style == "H" ? 34 : style == "I" ? 33 : style == "C" || style == "F" ? 32 : style == "L" ? 49 : 35;
            GlassesOf(g, lx, y, 0);
        }
    }
    internal static void BowOf(DrawingGroup g)
    {
        P(g, "M22 19 C17 11 8 9 7 13 C6 18 8 24 11 25 C15 26 19 22 22 19 Z", Bow); P(g, "M22 19 C27 11 36 10 37 14 C38 19 35 25 32 25 C28 26 25 22 22 19 Z", Bow);
        S(g, "M20 18 Q14 15 11 16", BowDark, 1.2); S(g, "M24 18 Q30 15 33 16.5", BowDark, 1.2); E(g, 22, 19, 3.4, 3.8, BowDark); E(g, 21.2, 17.8, 1.1, 1.2, 0x66FFFFFF);
    }
    // part 1: the left glass, 2: the right one, 0: both with the bridge
    internal static void GlassesOf(DrawingGroup g, double lx, double y, int part)
    {
        double rx = 80 - lx; var pen = new Pen(B(Gold), 2); pen.Freeze();
        for (int i = 1; i <= 2; i++) if (part == 0 || part == i) { double x = i == 1 ? lx : rx; g.Children.Add(new GeometryDrawing(B(0x1FFFFFFF), pen, new EllipseGeometry(new Point(x, y), 8.6, 8.6))); S(g, N("M{0} {1} Q{2} {3} {4} {5}", x - 5.6, y - 2.6, x - 4.6, y - 5, x - 2, y - 6), 0x99FFFFFF, 1.1); }
        if (part == 0) Bridge(g, lx, y);
    }
    internal static void Bridge(DrawingGroup g, double lx, double y) { S(g, N("M{0} {1} Q40 {2} {3} {1}", lx + 8.6, y - 1, y - 4.5, 80 - lx - 8.6), Gold, 2); }
    internal static void ScarfOf(DrawingGroup g)
    {
        P(g, "M52 56 C57 57 60 61 60 72 L51 73 C51 66 50 61 48 58 Z", 0xFFC4433B); P(g, "M16 50 C22 59 32 61.5 40 61.5 C48 61.5 58 59 64 50 C67 53 66 58 62 61 C55 67 47 69 40 69 C33 69 25 67 18 61 C14 58 13 53 16 50 Z", Knit);
        S(g, "M24 58.5 L21.5 63", KnitLight, 2.6); S(g, "M35 61.5 L34 67.5", KnitLight, 2.6); S(g, "M46 61.2 L47 67.4", KnitLight, 2.6); S(g, "M56.5 58 L59.5 62.5", KnitLight, 2.6);
    }
    internal static void CapOf(DrawingGroup g)
    {
        P(g, "M27 11 L27 18 C31 22 49 22 53 18 L53 11 Z", Under); P(g, "M40 0.5 L63 8.5 Q64 9 63 9.5 L40 17.5 L17 9.5 Q16 9 17 8.5 Z", Board); S(g, "M40 1.4 L18.5 9", 0x55FFFFFF, 1);
        S(g, "M40 9 C48 9.5 55 11 57 13 L57 19", Gold, 1.5); E(g, 40, 9, 2, 1.2, Gold); P(g, "M57 17 C59.5 19 59.5 23 59 25 L55 25 C54.5 23 54.5 19 57 17 Z", Gold);
    }
    static string N(string f, params object[] a) { return string.Format(CultureInfo.InvariantCulture, f, a); }

    // Shared with the living head
    internal static void Path(DrawingGroup g, string d, uint c) { P(g, d, c); }
    internal static void Stroke(DrawingGroup g, string d, uint c, double w) { S(g, d, c, w); }
    internal static void Oval(DrawingGroup g, double x, double y, double rx, double ry, uint c) { E(g, x, y, rx, ry, c); }
}

// Germu alive in a round glass: she turns her head, blinks, yawns, stretches and walks, with far hills behind her and a ring that breathes and fills.
// Everything is drawn once; after that only transforms and opacities move, and the ring's arc a few times a second. Where she is at a moment is worked out
// from the time alone (Pose), so the film strip --render makes shows exactly what plays.
class GermuShow : FrameworkElement
{
    public const double Rest = 20, Close = 21.1;   // seconds the ring takes for a break, and when the glass has closed
    readonly string kind, wear; readonly double fill;
    readonly DrawingGroup root = new DrawingGroup();
    readonly ScaleTransform open = new ScaleTransform(), lid = new ScaleTransform(), breathe = new ScaleTransform(), halo = new ScaleTransform(), stretch = new ScaleTransform { CenterX = 40, CenterY = 84 }, eyeL = new ScaleTransform { CenterX = 29, CenterY = 37 }, eyeR = new ScaleTransform { CenterX = 51, CenterY = 37 }, jaw = new ScaleTransform { CenterX = 40, CenterY = 50 }, wave = new ScaleTransform(), earWL = new ScaleTransform { CenterX = 26, CenterY = 24 }, earWR = new ScaleTransform { CenterX = 54, CenterY = 24 };
    readonly TranslateTransform far = new TranslateTransform(), near = new TranslateTransform(), sun = new TranslateTransform(), up = new TranslateTransform(), body = new TranslateTransform(), mask = new TranslateTransform(), cheeks = new TranslateTransform(), eyes = new TranslateTransform(), pupils = new TranslateTransform(), nose = new TranslateTransform(), hat = new TranslateTransform(), ears = new TranslateTransform();
    readonly RotateTransform roll = new RotateTransform { CenterX = 40, CenterY = 62 }, bead = new RotateTransform(), earL = new RotateTransform { CenterX = 25, CenterY = 25 }, earR = new RotateTransform { CenterX = 55, CenterY = 25 };
    readonly DrawingGroup glow = new DrawingGroup(), openEyes = new DrawingGroup(), happyEyes = new DrawingGroup(), shine = new DrawingGroup(), mouth = new DrawingGroup(), yawn = new DrawingGroup(), worn = new DrawingGroup(), wornEyes = new DrawingGroup(), ripple = new DrawingGroup(), beadDot = new DrawingGroup(), dog = new DrawingGroup();
    readonly GeometryDrawing arc; readonly List<Tuple<DrawingGroup, TranslateTransform, RotateTransform, double, double>> bits = new List<Tuple<DrawingGroup, TranslateTransform, RotateTransform, double, double>>();
    double ringAt = -1;

    // kind: eyes, stand, bond (a new level, she puts on what it brings) or glad (a short hello, then she rests); fill: how full the ring gets in the last two
    public GermuShow(string kind, double size, string wear, double fill)
    {
        this.kind = kind; this.wear = wear ?? ""; this.fill = fill; Width = Height = size; IsHitTestVisible = false;
        var a = Theme.Accent; bool night = Dark ?? Mascot.Night(DateTime.Now); var air = Blend(a, night ? Color.FromRgb(0x2A, 0x3F, 0x8C) : Color.FromRgb(0x5C, 0xB4, 0xF0), night ? .72 : .6); var land = Blend(a, night ? Color.FromRgb(0x23, 0x55, 0x6B) : Color.FromRgb(0x58, 0xA8, 0x6A), .7);
        // light behind the glass
        var lightBrush = new RadialGradientBrush { GradientStops = { new GradientStop(Tint(a, 0, 0xB0), .55), new GradientStop(Tint(a, 0, 0), 1) } }; lightBrush.Freeze();
        glow.Children.Add(new GeometryDrawing(lightBrush, null, new EllipseGeometry(new Point(), 44, 44))); glow.Transform = halo; root.Children.Add(glow);
        // the view: sky, sun or moon, two rows of hills with trees
        var sky = new LinearGradientBrush(Tint(air, night ? -.72 : 0, 255), Tint(air, night ? .12 : .68, 255), 90); sky.Freeze(); var view = new DrawingGroup { ClipGeometry = new EllipseGeometry(new Point(), 30, 30) { Transform = lid } };
        view.Children.Add(new GeometryDrawing(sky, null, new RectangleGeometry(new Rect(-31, -31, 62, 62)))); var ball = new DrawingGroup { Transform = sun };
        if (night) foreach (var p in new[] { new Point(-20, -14), new Point(-9, -23), new Point(4, -17), new Point(24, -8), new Point(-26, -3) }) Mascot.Oval(ball, p.X, p.Y, .7, .7, 0xCCFFFFFF);
        Mascot.Oval(ball, 18, -17, 7.5, 7.5, night ? 0x22FFF2CCu : 0x44FFF6D8u); Mascot.Oval(ball, 18, -17, 4.6, 4.6, night ? 0xFFFFF2CC : 0xFFFFF6D8); view.Children.Add(ball);
        view.Children.Add(Hills(far, 4, 7, Tint(land, night ? -.3 : .38, 255), false)); view.Children.Add(Hills(near, 14, 5, Tint(land, night ? -.62 : -.08, 255), true));
        Draw(); dog.Transform = Both(new ScaleTransform(.64, .64), new TranslateTransform(-25.6, -20.5)); view.Children.Add(dog);
        // the glass over it: darker towards the edge, a soft light from above, a thin bright rim
        var edge = new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb(0, 0, 0, 0), .74), new GradientStop(Color.FromArgb(0x66, 0, 0, 0), 1) } }; edge.Freeze(); view.Children.Add(new GeometryDrawing(edge, null, new EllipseGeometry(new Point(), 30, 30)));
        var top = new LinearGradientBrush(Color.FromArgb(0x38, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90); top.Freeze(); view.Children.Add(new GeometryDrawing(top, null, Geometry.Parse("M-25 -10 C-22 -34 22 -34 25 -10 C14 -19 -14 -19 -25 -10 Z")));
        root.Children.Add(view); var rimBrush = new LinearGradientBrush(Color.FromArgb(0xC8, 255, 255, 255), Color.FromArgb(0x28, 255, 255, 255), 90); rimBrush.Freeze(); var rim = new Pen(rimBrush, 1); rim.Freeze();
        root.Children.Add(new DrawingGroup { Transform = lid, Children = { new GeometryDrawing(null, rim, new EllipseGeometry(new Point(), 30, 30)) } });
        // the ring round it
        var track = new Pen(UI.B(0x26FFFFFF), 3); track.Freeze(); var line = new Pen(Solid(Bright(a)), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; line.Freeze(); arc = new GeometryDrawing(null, line, Geometry.Empty);
        Mascot.Oval(beadDot, 0, -35, 3.4, 3.4, 0x55FFFFFF); Mascot.Oval(beadDot, 0, -35, 1.5, 1.5, 0xFFFFFFFF); beadDot.Transform = bead;
        root.Children.Add(new DrawingGroup { Transform = breathe, Children = { new GeometryDrawing(null, track, new EllipseGeometry(new Point(), 35, 35)), arc, beadDot } });
        if (kind == "bond")
        {
            var wavePen = new Pen(Solid(Bright(a)), 2); wavePen.Freeze(); ripple.Children.Add(new GeometryDrawing(null, wavePen, new EllipseGeometry(new Point(), 35, 35))); ripple.Transform = wave; root.Children.Add(ripple); uint[] paint = { 0xFFFFD166, 0xFFFFFFFF, 0xFFFF7E96 };
            for (int i = 0; i < 12; i++)
            {
                double way = (i * 30 + 14) * Math.PI / 180; var move = new TranslateTransform(); var turn = new RotateTransform(); var g = new DrawingGroup { Transform = Both(turn, move), Opacity = 0 };
                Mascot.Path(g, i % 3 == 2 ? "M0 3 C-5 -1 -2 -5 0 -2 C2 -5 5 -1 0 3 Z" : "M0 -4 L1.1 -1.1 L4 0 L1.1 1.1 L0 4 L-1.1 1.1 L-4 0 L-1.1 -1.1 Z", paint[i % 3]); root.Children.Add(g);
                bits.Add(Tuple.Create(g, move, turn, Math.Cos(way), Math.Sin(way)));
            }
        }
        if (!Settings.MascotOn) dog.Opacity = 0;   // the view alone
        root.Transform = open; At(kind == "glad" ? 9 : 0);
    }
    internal static bool? Dark;   // only for the pictures --render makes: the view by night or by day
    static Color Blend(Color a, Color b, double part) { Func<byte, byte, byte> m = (x, y) => (byte)(x + (y - x) * part); return Color.FromRgb(m(a.R, b.R), m(a.G, b.G), m(a.B, b.B)); }
    static Color Tint(Color c, double f, byte alpha) { return Theme.Shade(c, f, alpha); }
    static Color Bright(Color c) { int l = (int)Skin.Light(c); return l > 120 ? c : Theme.Shade(c, .35, 255); }   // on the black notch a dark accent would not show
    static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static TransformGroup Both(params Transform[] t) { var g = new TransformGroup(); foreach (var x in t) g.Children.Add(x); return g; }
    static DrawingGroup In(Transform t, params Drawing[] d) { var g = new DrawingGroup { Transform = t }; foreach (var x in d) g.Children.Add(x); return g; }

    // a row of hills, the same again every 60 units, so it can roll by for ever
    static DrawingGroup Hills(Transform t, double y, double h, Color c, bool trees)
    {
        var s = new StringBuilder("M-120 60 L-120 " + (int)y); for (int x = -120; x < 180; x += 60) s.AppendFormat(CultureInfo.InvariantCulture, " C{0} {1} {2} {1} {3} {4} C{5} {6} {7} {6} {8} {4}", x + 10, y - h, x + 20, x + 30, y, x + 40, y + h * .8, x + 50, x + 60);
        var g = new DrawingGroup { Transform = t }; g.Children.Add(new GeometryDrawing(Solid(c), null, Geometry.Parse(s + " L180 60 Z")));
        if (trees) for (int x = -120; x < 180; x += 60) foreach (var p in new[] { new Point(x + 9, y - 2.2), new Point(x + 15, y - 3.6), new Point(x + 52, y + 3) }) g.Children.Add(new GeometryDrawing(Solid(Theme.Shade(c, -.28, 255)), null, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} L{2} {3} L{4} {1} Z", p.X - 2.4, p.Y + 1.5, p.X, p.Y - 7, p.X + 2.4))));
        return g;
    }

    // her head in layers, each a little further from you than the next, so a turn looks round
    void Draw()
    {
        const uint fur = 0xFFD9954F, dark = 0xFF2B1D14, light = 0xFFF6DCC0, ink = 0xFF111111; Action<DrawingGroup, string, uint> p = Mascot.Path;
        var back = new DrawingGroup { Transform = body }; p(back, "M6 104 C6 74 18 60 40 60 C62 60 74 74 74 104 Z", dark); p(back, "M17 104 C17 76 25 63 40 63 C55 63 63 76 63 104 Z", fur); p(back, "M29 104 C27 82 32 68 40 66 C48 68 53 82 51 104 Z", light); 
        var l = new DrawingGroup { Transform = Both(earWL, earL) }; p(l, "M12.5 32 C12 21 14.5 9 17.5 4.5 C18.3 3.5 19.4 3.6 20.3 4.4 C26 9 31 15 34 22 Z", dark); p(l, "M17 27 C16.8 20 18 14 19.6 11 C23 13.5 26.5 17.5 28.6 21.5 Z", 0xFFE7A98A);
        var r = new DrawingGroup { Transform = Both(earWR, earR) }; p(r, "M67.5 32 C68 21 65.5 9 62.5 4.5 C61.7 3.5 60.6 3.6 59.7 4.4 C54 9 49 15 46 22 Z", dark); p(r, "M63 27 C63.2 20 62 14 60.4 11 C57 13.5 53.5 17.5 51.4 21.5 Z", 0xFFE7A98A);
        if (wear == "bow") { var b = new DrawingGroup(); Mascot.BowOf(b); worn.Children.Add(b); }
        var face = new DrawingGroup { ClipGeometry = new EllipseGeometry(new Point(40, 37), 27, 22) }; Mascot.Oval(face, 40, 37, 27, 22, fur);
        var cap = new DrawingGroup { Transform = mask }; p(cap, "M40 8 C20 8 10 20 13 34 C24 29 33 31 40 38 C47 31 56 29 67 34 C70 20 60 8 40 8 Z", dark); face.Children.Add(cap);
        var blush = new DrawingGroup { Transform = cheeks }; Mascot.Oval(blush, 21.5, 46, 4, 2.4, 0xAAFF8FA3); Mascot.Oval(blush, 58.5, 46, 4, 2.4, 0xAAFF8FA3); face.Children.Add(blush);
        var snout = new DrawingGroup { Transform = nose }; Mascot.Oval(snout, 40, 49, 13, 9, light); Mascot.Stroke(mouth, "M34 50 Q37 53.2 40 50 Q43 53.2 46 50", ink, 1.4); snout.Children.Add(mouth);
        Mascot.Oval(yawn, 40, 53.2, 5, 5.6, 0xFF5A1A24); Mascot.Oval(yawn, 40, 56.2, 3.3, 2.4, 0xFFFF6F8A); yawn.Transform = jaw; snout.Children.Add(yawn); Mascot.Oval(snout, 40, 44, 4.2, 3.1, ink); Mascot.Oval(snout, 38.8, 43, 1.2, .7, 0x77FFFFFF);
        foreach (var e in new[] { eyeL, eyeR }) { double x = e.CenterX; var one = new DrawingGroup { Transform = e }; Mascot.Oval(one, x, 36.5, 5.6, 5.8, ink); openEyes.Children.Add(one); var spark = new DrawingGroup { Transform = e }; Mascot.Oval(spark, x + 1.6, 34.4, 2, 2, 0xFFFFFFFF); Mascot.Oval(spark, x - 1.8, 38.6, .9, .9, 0xAAFFFFFF); shine.Children.Add(spark); Mascot.Stroke(happyEyes, string.Format(CultureInfo.InvariantCulture, "M{0} 38 Q{1} 31 {2} 38", x - 5, x, x + 5), ink, 2.4); }
        openEyes.Children.Add(In(null, shine)); var look = new DrawingGroup { Transform = eyes }; look.Children.Add(In(pupils, openEyes)); look.Children.Add(happyEyes);
        if (wear == "glasses") { Mascot.GlassesOf(wornEyes, 29, 36.5, 0); look.Children.Add(wornEyes); }
        if (wear == "cap") Mascot.CapOf(worn); if (wear == "scarf") { var s = new DrawingGroup { Transform = Both(new ScaleTransform(.86, 1, 40, 60), new TranslateTransform(0, -3)) }; Mascot.ScarfOf(s); worn.Children.Add(s); }
        var head = new DrawingGroup { Transform = roll }; head.Children.Add(In(ears, l, r)); head.Children.Add(face); head.Children.Add(snout); head.Children.Add(look); if (wear != "scarf") head.Children.Add(In(hat, worn));
        var all = new DrawingGroup { Transform = Both(stretch, up) }; all.Children.Add(back); all.Children.Add(head); if (wear == "scarf") all.Children.Insert(1, In(hat, worn)); dog.Children.Add(all);
    }

    // ---- the moves ----
    internal class Pose { public double Turn, Gaze, Nod, Roll, SX = 1, SY = 1, Y, Lid, Happy, Yawn, EarL, EarR, Ring, Open = 1, Lids = 1, Hills, Breath, Hat, HatShown = 1, Burst = -1; }
    // a spring let go at 0: ends at 1, going a little past it on the way
    internal static double Sp(double t, double speed, double damp) { if (t <= 0) return 0; double w = speed * Math.Sqrt(Math.Max(.0001, 1 - damp * damp)), d = speed * damp; return 1 - Math.Exp(-d * t) * (Math.Cos(w * t) + d / w * Math.Sin(w * t)); }
    static double Ease(double a, double b, double t) { t = Math.Max(0, Math.Min(1, (t - a) / (b - a))); return t * t * (3 - 2 * t); }
    static double Bump(double from, double len, double t) { return Ease(from, from + len * .4, t) - Ease(from + len * .55, from + len, t); }   // up and down again, a little rest at the top
    static double Track(double t, double speed, double damp, params double[] keys) { double v = keys[0]; for (int i = 1; i + 1 < keys.Length; i += 2) v += (keys[i + 1] - (i == 1 ? keys[0] : keys[i - 1])) * Sp(t - keys[i], speed, damp); return v; }

    internal static Pose Find(string kind, double t, double fill)
    {
        var p = new Pose { Breath = .5 - .5 * Math.Cos(t * 2 * Math.PI / 5) };
        if (kind == "glad" || kind == "bond" || kind == "wear")
        {
            bool bond = kind != "glad"; p.Open = .5 + .5 * Sp(t, 13, .55); p.Lids = Math.Max(0, Sp(t - .05, 12, .72)); p.Y = 40 * (1 - Sp(t - .12, 11, .6)); double hit = 1.2;
            p.Ring = kind == "wear" ? fill : fill * (bond ? Ease(.3, 1.2, t) : Sp(t - .35, 6, .8)); p.EarL = -7 * Bump(.5, .5, t); p.EarR = -p.EarL; p.SX = 1; p.SY = 1;
            if (!bond) { p.Happy = Bump(.75, 1.5, t); p.Roll = 7 * Bump(.8, 1.4, t); p.Lid = Bump(3.2, .28, t); if (t > 4) p.Breath = 0; return p; }
            // she looks up, it lands on her, she dips and springs back, then two happy hops
            p.Nod = -3.4 * (Ease(.55, .85, t) - Ease(1.1, 1.3, t)); double fall = Math.Max(0, Math.Min(1, (t - .75) / .45)); p.Hat = -70 * (1 - fall * fall); p.HatShown = Ease(.7, .85, t); if (t > hit) p.Hat = 0;
            double dip = t < hit ? 0 : Math.Exp(-7 * (t - hit)) * Math.Cos(17 * (t - hit)) * Ease(hit, hit + .06, t); p.SY = 1 - .16 * dip; p.SX = 1 + .1 * dip; p.Lid = Bump(hit - .06, .4, t); p.Happy = Ease(1.55, 1.68, t) - Ease(4.3, 4.45, t); p.Burst = t - hit;
            foreach (double at in new[] { 1.9, 2.5 }) { double k = (t - at) / .5; if (k <= 0 || k >= 1) continue; p.Y -= 26 * k * (1 - k) * 4 * .5; double land = Math.Sin(k * Math.PI * 2); p.SY += .07 * Math.Sin(k * Math.PI) - .03 * Math.Abs(land); p.SX -= .04 * Math.Sin(k * Math.PI); p.EarL += -9 * land; p.EarR += 9 * land; }
            p.Roll = 6 * Math.Sin((t - 3.1) * 5) * Bump(3.1, 1.4, t); p.Open += .05 * Bump(hit, .5, t); if (t > 5.2 && kind == "bond") p.Lids *= 1 - Ease(5.2, 5.5, t); return p;
        }
        p.Open = .6 + .4 * Sp(t, 13, .55); p.Ring = Math.Max(0, Math.Min(1, (t - .4) / (Rest - .4))); double shut = Ease(Close - .42, Close - .02, t); p.Lids = Math.Max(0, Sp(t - .08, 10, .72)) * (1 - shut); p.Open += .05 * Bump(Rest - .02, .5, t);
        p.Happy = Ease(18.9, 19.05, t);
        if (kind == "eyes")
        {
            // up into the window, a look at you, then far away to one side, a rest with closed eyes, the other side, and back
            p.Y = 40 * (1 - Sp(t - .15, 9, .62)) - 6 * Bump(19.1, .5, t); p.Turn = Track(t, 4.2, .82, 0, 1.5, .95, 9.6, -.95, 18.3, 0); p.Gaze = Track(t + .16, 8, .9, 0, 1.5, 1, 9.6, -1, 18.3, 0); p.Nod = Track(t, 4, .9, 0, 1.6, -1.6, 18.3, 0);
            double after = Track(t - .09, 5, .5, 0, 1.5, .95, 9.6, -.95, 18.3, 0); p.EarL = (p.Turn - after) * 26; p.EarR = p.EarL; p.EarR += 13 * Math.Sin((t - 13.2) * 24) * Math.Exp(-6 * Math.Max(0, t - 13.2)) * (t > 13.2 ? 1 : 0);
            p.Lid = Math.Max(Math.Max(Bump(.95, .26, t), Bump(4, .3, t)), Math.Max(Math.Max(Bump(1.55, .3, t), Bump(9.6, .32, t)), Math.Max(Ease(6, 6.7, t) - Ease(8.5, 9, t), Math.Max(Bump(12.4, .26, t), Math.Max(Bump(15.2, .24, t), Bump(15.55, .26, t)))))); p.Roll = p.Turn * 3.4;
            p.SY = 1 + .018 * p.Breath; p.SX = 1 - .008 * p.Breath; p.Hills = -p.Turn * 9; return p;
        }
        // stand: only her eyes over the edge at first; she gathers herself, stands up, stretches with a yawn, shakes it off and goes for a walk
        double low = Sp(t - .15, 8, .7), rise = Sp(t - 2.3, 8.5, .5); p.Y = 60 - 26 * low - 34 * rise + 5 * Bump(1.95, .5, t); double pull = Ease(3.4, 4.6, t) - Ease(5.9, 6.12, t);
        p.SY = 1 - .07 * Bump(1.95, .45, t) + .05 * Bump(2.3, .5, t) + .15 * pull + .006 * Math.Sin(t * 34) * Bump(4.5, 1.4, t); p.SX = 1 / Math.Sqrt(p.SY); double rec = t < 6.1 ? 0 : Math.Exp(-6 * (t - 6.1)) * Math.Sin(15 * (t - 6.1)); p.SY -= .1 * rec; p.SX += .06 * rec;
        p.Yawn = Ease(3.9, 4.6, t) - Ease(5.5, 5.95, t); p.Nod = -3 * pull; p.EarL = -17 * pull; p.EarR = 17 * pull;
        double shake = t < 7 || t > 8.4 ? 0 : Math.Sin((t - 7) * 23) * Math.Sin((t - 7) / 1.4 * Math.PI), late = t < 7.05 || t > 8.45 ? 0 : Math.Sin((t - 7.05) * 23) * Math.Sin((t - 7.05) / 1.4 * Math.PI); p.Turn = .55 * shake; p.Roll = 9 * shake; p.EarL += 20 * late; p.EarR += 20 * late;
        double walk = Ease(9.2, 10, t) - Ease(17.6, 18.4, t), step = t * 2 * Math.PI * .95; p.Y -= 3.6 * walk * Math.Abs(Math.Sin(step)); p.Roll += 3 * walk * Math.Sin(step); p.SY += .02 * walk * Math.Cos(step * 2 + 2.6); double flap = 6 * walk * Math.Abs(Math.Sin(step - .5)); p.EarL += flap; p.EarR -= flap;
        p.Turn += Track(t, 4, .85, 0, 9, .72, 18.2, 0); p.Gaze = Track(t + .16, 7, .9, 0, 9, .8, 18.2, 0) + .55 * shake; p.Hills = -p.Turn * 6 - 15 * (Walked(t) - Walked(9.2));
        p.Lid = Math.Max(Math.Max(Bump(1.05, .28, t), Ease(3.3, 3.8, t) - Ease(6, 6.3, t)), Math.Max(Bump(7, 1.4, t), Math.Max(Bump(8.95, .26, t), Math.Max(Bump(12, .26, t), Bump(15.4, .26, t))))); return p;
    }
    static double Walked(double t) { double a = Math.Max(0, Math.Min(t, 18.4) - 9.2); return a < .8 ? a * a / 1.6 : t < 17.6 ? a - .4 : 8 + (t >= 18.4 ? .4 : (t - 17.6) - (t - 17.6) * (t - 17.6) / 1.6); }

    public void At(double t)
    {
        var p = Find(kind, t, fill); double th = p.Turn; open.ScaleX = open.ScaleY = p.Open; lid.ScaleY = Math.Max(.001, p.Lids); lid.ScaleX = p.Lids < .02 ? 0 : 1; breathe.ScaleX = breathe.ScaleY = 1 + .03 * p.Breath; halo.ScaleX = halo.ScaleY = .97 + .08 * p.Breath; glow.Opacity = (.3 + .4 * p.Breath) * Math.Min(1, p.Lids);
        far.X = p.Hills * .4 % 60; near.X = p.Hills % 60; sun.X = p.Hills > -12 ? p.Hills * .12 : -1.4; stretch.ScaleX = p.SX; stretch.ScaleY = p.SY; up.Y = p.Y; roll.Angle = p.Roll; body.X = th * 1.2;
        mask.X = th * 3.2; mask.Y = p.Nod * .6; cheeks.X = th * 6; cheeks.Y = p.Nod; eyes.X = th * 6.2; eyes.Y = p.Nod * 1.1; pupils.X = p.Gaze * 1.5; nose.X = th * 8; nose.Y = p.Nod * 1.25; hat.X = th * (wear == "scarf" ? 1.6 : -1); hat.Y = (wear == "scarf" ? 0 : p.Nod * .5) + p.Hat; ears.X = -th * 1.6;
        double lids = 1 - .85 * p.Lid; eyeL.ScaleY = eyeR.ScaleY = lids; eyeL.ScaleX = 1 - .24 * Math.Max(0, -th); eyeR.ScaleX = 1 - .24 * Math.Max(0, th); earWL.ScaleX = 1 - .22 * Math.Max(0, -th); earWR.ScaleX = 1 - .22 * Math.Max(0, th); shine.Opacity = Math.Max(0, 1 - p.Lid * 2.4); openEyes.Opacity = 1 - p.Happy; happyEyes.Opacity = p.Happy;
        earL.Angle = p.EarL; earR.Angle = p.EarR; jaw.ScaleX = .4 + .6 * p.Yawn; jaw.ScaleY = Math.Max(.001, p.Yawn); yawn.Opacity = p.Yawn > .02 ? 1 : 0; mouth.Opacity = 1 - Math.Min(1, p.Yawn * 3); worn.Opacity = wornEyes.Opacity = p.HatShown; if (wear == "glasses") { wornEyes.Transform = new TranslateTransform(0, p.Hat); }
        if (Math.Abs(p.Ring - ringAt) > .0025 || ringAt < 0) { ringAt = p.Ring; arc.Geometry = Arc(p.Ring); bead.Angle = p.Ring * 360; beadDot.Opacity = p.Ring > .004 && (p.Ring < .996 || kind == "eyes" || kind == "stand") ? 1 : 0; }
        if (kind != "bond") return; double b = p.Burst; wave.ScaleX = wave.ScaleY = 1 + .55 * Ease(0, .7, b); ripple.Opacity = b < 0 ? 0 : .8 * (1 - Ease(.05, .7, b));
        foreach (var x in bits) { double s = Math.Max(0, b), slow = (1 - Math.Exp(-3.2 * s)) / 2.6, out_ = 31 + 54 * slow; x.Item2.X = x.Item4 * out_ * 1.12; x.Item2.Y = x.Item5 * out_ + 9 * s * s; x.Item3.Angle = s * x.Item4 * 190; x.Item1.Opacity = Ease(0, .1, b) * (1 - Ease(.75, 1.4, b)); }
    }
    static Geometry Arc(double f)
    {
        if (f <= .001) return Geometry.Empty; if (f > .999) { var all = new EllipseGeometry(new Point(), 35, 35); all.Freeze(); return all; }
        double a = f * 2 * Math.PI; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(0, -35), false, false); c.ArcTo(new Point(35 * Math.Sin(a), -35 * Math.Cos(a)), new Size(35, 35), 0, f > .5, SweepDirection.Clockwise, true, false); } g.Freeze(); return g;
    }
    protected override void OnRender(DrawingContext dc) { double k = Width / 92; dc.PushTransform(new TranslateTransform(Width / 2, Height / 2)); dc.PushTransform(new ScaleTransform(k, k)); dc.DrawDrawing(root); dc.Pop(); dc.Pop(); }

    // ---- playing: every frame while something arrives, 30 a second for the calm part, and nothing at all afterwards ----
    DateTime began; bool quick; readonly DispatcherTimer calm = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    double Length { get { return kind == "glad" ? 5 : kind == "wear" ? 4.8 : kind == "bond" ? 5.6 : Close; } }
    public void Play(double from = 0)
    {
        Stop(); began = DateTime.UtcNow.AddSeconds(-from); if (!SystemParameters.ClientAreaAnimation && kind != "eyes" && kind != "stand") { At(kind == "glad" ? 9 : 4.8); return; }
        calm.Tick -= Frame; calm.Tick += Frame; Unloaded -= Gone; Unloaded += Gone;
        if (!SystemParameters.ClientAreaAnimation) { calm.Interval = TimeSpan.FromSeconds(1); Frame(null, null); calm.Start(); return; }
        At(from); quick = true; CompositionTarget.Rendering += Frame;
    }
    void Frame(object s, EventArgs e)
    {
        double t = (DateTime.UtcNow - began).TotalSeconds; if (t >= Length) { At(kind == "glad" ? 9 : Length); Stop(); return; }
        if (!SystemParameters.ClientAreaAnimation) { var p = Find(kind, t, fill); At(5.2); ringAt = p.Ring; arc.Geometry = Arc(p.Ring); bead.Angle = p.Ring * 360; return; }   // she just looks away; only the ring tells the time
        At(t); if (quick && t > (kind == "bond" || kind == "wear" ? 3.6 : 1.4)) { quick = false; CompositionTarget.Rendering -= Frame; calm.Start(); }
    }
    void Gone(object s, RoutedEventArgs e) { Stop(); }
    public void Stop() { if (quick) { quick = false; CompositionTarget.Rendering -= Frame; } calm.Stop(); }

    // moments side by side, for --render
    internal static UIElement Strip(string kind, string wear, params double[] at)
    {
        var row = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Background = UI.Black };
        foreach (double t in at) { var g = new GermuShow(kind, 190, wear, 1); g.At(t); var says = UI.Text(t.ToString("0.0#", CultureInfo.InvariantCulture) + " s", 11, UI.Grey, FontWeights.Normal); says.HorizontalAlignment = HorizontalAlignment.Center; row.Children.Add(new System.Windows.Controls.StackPanel { Children = { g, says }, Margin = new Thickness(2, 6, 2, 8) }); } return row;
    }
}
