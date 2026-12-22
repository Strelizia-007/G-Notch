using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

// Germu, the German Shepherd who lives in the notch. Twelve looks (A-L), drawn as vectors on an 80x66 canvas,
// each in a few moods. Faces are built once per look and mood and cached; the notch only swaps the picture.
// Love .. Stargaze are the acts Germu plays by herself (see Mascot.DayActs / NightActs).
enum Mood { Idle, Blink, Happy, Sleep, Charge, Love, Surprised, Tilt, Treat, Yawn, Stargaze }

static partial class Mascot
{
    public static readonly string[] Styles = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L" };
    public static readonly string[] Names = { "Chibi puppy", "Derpy", "Shadow", "Winky", "Pixel pup", "Sticker", "Cool shades", "Bandana", "Neon line", "Sparkle eyes", "Sleepy", "Peekaboo" };

    // One puppy, many acts: by day she cycles through these looks and moods, at night (19:00-6:00) through the dark looks.
    public static readonly Tuple<string, Mood>[] DayActs =
    {
        Tuple.Create("A", Mood.Idle), Tuple.Create("A", Mood.Love), Tuple.Create("A", Mood.Tilt), Tuple.Create("B", Mood.Idle), Tuple.Create("B", Mood.Surprised),
        Tuple.Create("D", Mood.Idle), Tuple.Create("D", Mood.Tilt), Tuple.Create("E", Mood.Idle), Tuple.Create("F", Mood.Idle), Tuple.Create("G", Mood.Idle),
        Tuple.Create("G", Mood.Tilt), Tuple.Create("H", Mood.Idle), Tuple.Create("H", Mood.Treat), Tuple.Create("J", Mood.Idle), Tuple.Create("J", Mood.Love),
        Tuple.Create("L", Mood.Idle), Tuple.Create("L", Mood.Surprised), Tuple.Create("A", Mood.Treat),
    };
    public static readonly Tuple<string, Mood>[] NightActs =
    {
        Tuple.Create("C", Mood.Idle), Tuple.Create("C", Mood.Stargaze), Tuple.Create("C", Mood.Tilt), Tuple.Create("C", Mood.Yawn),
        Tuple.Create("I", Mood.Idle), Tuple.Create("I", Mood.Stargaze), Tuple.Create("I", Mood.Love), Tuple.Create("I", Mood.Surprised),
        Tuple.Create("K", Mood.Idle), Tuple.Create("K", Mood.Yawn),
    };
    public static bool Night(DateTime t) { return t.Hour >= 19 || t.Hour < 6; }

    static readonly Dictionary<string, DrawingImage> cache = new Dictionary<string, DrawingImage>();
    public static void ClearCache() { cache.Clear(); }   // accent changed: Bandana's colour follows the wallpaper

    const uint Fur = 0xFFD9954F, Fur2 = 0xFFC98A4B, Mask = 0xFF2B1D14, Muzzle = 0xFFF3D6B4, Ink = 0xFF111111, Pink = 0xFFFF6F8A, Glow = 0xFFBFE3FF, Line = 0xFFE8F4FF, Green = 0xFF5DCA7A;

    // look: -1 (cursor far left) .. 1 (far right), rounded to a few steps by the caller so the cache stays small.
    public static DrawingImage Get(string style, Mood mood, int look)
    {
        string wear = Bond.Wear, key = style + (int)mood + look + wear;
        DrawingImage img;
        if (cache.TryGetValue(key, out img)) return img;
        var g = new DrawingGroup();
        Draw(g, style, mood, look);
        // fixed 80x66 frame, so every mood lines up; clipped, so a tilted head keeps its size
        var frame = new RectangleGeometry(new Rect(0, 0, 80, 66));
        var outer = new DrawingGroup { ClipGeometry = frame };
        outer.Children.Add(new GeometryDrawing(Brushes.Transparent, null, frame)); outer.Children.Add(g);
        outer.Freeze();
        img = new DrawingImage(outer); img.Freeze();
        cache[key] = img;
        return img;
    }

    static Brush B(uint c) { return UI.B(c); }
    static void P(DrawingGroup g, string data, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, Geometry.Parse(data))); }
    static void S(DrawingGroup g, string data, uint stroke, double w) { var p = new Pen(B(stroke), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); g.Children.Add(new GeometryDrawing(null, p, Geometry.Parse(data))); }
    static void E(DrawingGroup g, double cx, double cy, double rx, double ry, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, new EllipseGeometry(new Point(cx, cy), rx, ry))); }
    static void R(DrawingGroup g, double x, double y, double w, double h, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, new RectangleGeometry(new Rect(x, y, w, h)))); }

    // Shared German Shepherd head: pointed ears, tan face, dark saddle mask, light muzzle, nose. dy shifts it (Peekaboo).
    static void Head(DrawingGroup g, uint face, uint muzzle, double dy, bool nose = true)
    {
        P(g, Shift("M13 30 L18 4 L33 21 Z", dy), Mask); P(g, Shift("M67 30 L62 4 L47 21 Z", dy), Mask);
        P(g, Shift("M17 26 L19.5 11 L28 21 Z", dy), 0xFFE7A98A); P(g, Shift("M63 26 L60.5 11 L52 21 Z", dy), 0xFFE7A98A);
        E(g, 40, 37 + dy, 27, 22, face);
        P(g, Shift("M40 15 C28 15 18 23 17 33 C25 29 33 31 40 37 C47 31 55 29 63 33 C62 23 52 15 40 15 Z", dy), Mask);
        E(g, 40, 49 + dy, 13, 9, muzzle);
        if (nose) E(g, 40, 44 + dy, 4, 3, Ink);
    }

    static string Shift(string path, double dy)
    {
        if (dy == 0) return path;
        // only absolute M/L/C/Q pairs are used in shifted paths: add dy to every second number
        var parts = path.Split(' ');
        int n = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i]; double v; string cmd = "";
            if (p.Length > 0 && char.IsLetter(p[0])) { cmd = p.Substring(0, 1); p = p.Substring(1); }
            if (p.Length == 0) { continue; }
            if (double.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
            {
                if (n % 2 == 1) v += dy;
                parts[i] = cmd + v.ToString(System.Globalization.CultureInfo.InvariantCulture); n++;
            }
        }
        return string.Join(" ", parts);
    }

    // Closed-eye shapes shared by all looks.
    static void HappyEyes(DrawingGroup g, double lx, double rx, double y, uint c) { S(g, "M" + (lx - 5) + " " + (y + 1) + " Q" + lx + " " + (y - 5) + " " + (lx + 5) + " " + (y + 1), c, 2.4); S(g, "M" + (rx - 5) + " " + (y + 1) + " Q" + rx + " " + (y - 5) + " " + (rx + 5) + " " + (y + 1), c, 2.4); }
    static void LineEyes(DrawingGroup g, double lx, double rx, double y, uint c) { S(g, "M" + (lx - 4.5) + " " + y + " H" + (lx + 4.5), c, 2.2); S(g, "M" + (rx - 4.5) + " " + y + " H" + (rx + 4.5), c, 2.2); }
    static void Zz(DrawingGroup g) { S(g, "M64 4 H70 L64 11 H70", 0xFFAAB4C0, 1.6); S(g, "M72 0 H75 L72 4 H75", 0xFFAAB4C0, 1.2); }
    static void Bolt(DrawingGroup g) { P(g, "M70 1 L63 11 H68 L65 19 L74 8 H69 Z", Green); }

    static void Draw(DrawingGroup g, string style, Mood mood, int look)
    {
        double lk = look * 1.6;   // pupils shift this far toward the cursor
        bool closed = mood == Mood.Blink || mood == Mood.Sleep || mood == Mood.Yawn;
        switch (style)
        {
            case "A": // chibi: big shiny eyes, blush, kitten mouth
                Head(g, Fur, 0xFFF6DCC0, 0);
                E(g, 22, 46, 4, 2.4, 0xAAFF8FA3); E(g, 58, 46, 4, 2.4, 0xAAFF8FA3);
                S(g, "M34 50 Q37 53 40 50 Q43 53 46 50", Ink, 1.4);
                Eyes(g, mood, 29, 51, 36, Ink, () => { E(g, 29 + lk, 36, 5.5, 5.5, Ink); E(g, 51 + lk, 36, 5.5, 5.5, Ink); E(g, 30.5 + lk, 34, 2, 2, 0xFFFFFFFF); E(g, 52.5 + lk, 34, 2, 2, 0xFFFFFFFF); });
                break;
            case "B": // derpy: mismatched googly eyes, tongue out
                Head(g, Fur2, 0xFFE9C9A0, 0);
                S(g, "M33 49 Q40 53 47 49", Ink, 1.4); P(g, "M41 50 H47 V56 A3 3 0 0 1 41 56 Z", Pink);
                Eyes(g, mood, 30, 50, 34, Ink, () => { E(g, 30, 34, 6, 6, 0xFFFFFFFF); E(g, 31 + lk * 1.3, 35, 3, 3, Ink); E(g, 50, 33, 4.5, 4.5, 0xFFFFFFFF); E(g, 49 + lk * 1.3, 34, 2.2, 2.2, Ink); });
                break;
            case "C": // shadow: black head melts into the notch, glowing eyes
                P(g, "M14 30 L18 2 L34 20 Z", 0xFF0B0B0E); P(g, "M66 30 L62 2 L46 20 Z", 0xFF0B0B0E);
                E(g, 40, 34, 28, 22, 0xFF0B0B0E);
                E(g, 40, 42, 3.2, 2.2, 0xFFD98A4B);
                S(g, "M35 46 Q37.5 49 40 46 Q42.5 49 45 46", Glow, 1.5);
                uint glow = mood == Mood.Charge ? Green : Glow;
                Eyes(g, mood, 29, 51, 32, glow, () => { E(g, 29 + lk, 32, 4.5, 6, glow); E(g, 51 + lk, 32, 4.5, 6, glow); });
                break;
            case "D": // winky: one ear flopped, winking, tongue out
                P(g, "M10 34 Q6 10 20 8 Q28 18 30 28 Z", Mask); P(g, "M70 26 Q78 30 74 44 Q62 40 52 30 Z", Mask);
                E(g, 40, 38, 25, 25, Fur);
                P(g, "M40 14 C28 14 18 22 17 33 C25 29 33 31 40 38 C47 31 55 29 63 33 C62 22 52 14 40 14 Z", Mask);
                E(g, 40, 50, 14, 10, 0xFFF3D6B4);
                E(g, 40, 45, 4, 3, Ink); S(g, "M33 51 Q40 56 47 51", Ink, 1.4); P(g, "M37 53 H43 V60 A3 3 0 0 1 37 60 Z", Pink);
                Eyes(g, mood, 29, 51, 35, Ink, () => { S(g, "M24 34 Q29 28 34 34", Ink, 2.4); E(g, 51 + lk, 35, 5, 5, Ink); E(g, 52.5 + lk, 33.5, 1.8, 1.8, 0xFFFFFFFF); });
                break;
            case "E": // pixel pup
                R(g, 14, 6, 6, 6, Mask); R(g, 14, 12, 12, 6, Mask); R(g, 60, 6, 6, 6, Mask); R(g, 54, 12, 12, 6, Mask);
                R(g, 14, 18, 52, 30, Fur2); R(g, 26, 18, 28, 12, Mask); R(g, 28, 36, 24, 12, 0xFFE9C9A0);
                R(g, 36, 36, 8, 4, Ink); R(g, 38, 44, 4, 6, Pink);
                if (mood == Mood.Happy) { R(g, 20, 28, 4, 4, Ink); R(g, 24, 26, 4, 4, Ink); R(g, 28, 28, 4, 4, Ink); R(g, 48, 28, 4, 4, Ink); R(g, 52, 26, 4, 4, Ink); R(g, 56, 28, 4, 4, Ink); }
                else if (closed) { R(g, 21, 30, 8, 2, Ink); R(g, 51, 30, 8, 2, Ink); }
                else { R(g, 22 + look * 2, 28, 6, 6, Ink); R(g, 52 + look * 2, 28, 6, 6, Ink); }
                break;
            case "F": // sticker, squeezed-shut laughing eyes
                var pen = new Pen(Brushes.White, 2.5) { LineJoin = PenLineJoin.Round }; pen.Freeze();
                g.Children.Add(new GeometryDrawing(B(Mask), pen, Geometry.Parse("M14 32 L20 4 L34 22 Z")));
                g.Children.Add(new GeometryDrawing(B(Mask), pen, Geometry.Parse("M66 32 L60 4 L46 22 Z")));
                g.Children.Add(new GeometryDrawing(B(0xFFD38A42), pen, new EllipseGeometry(new Point(40, 37), 27, 22)));
                P(g, "M40 16 C29 16 20 23 19 32 C26 29 33 31 40 37 C47 31 54 29 61 32 C60 23 51 16 40 16 Z", Mask);
                E(g, 40, 47, 12, 8.5, 0xFFF6DCC0);
                E(g, 40, 42, 3.8, 2.8, Ink); P(g, "M34 47 Q40 54 46 47 Z", 0xFF7A2030);
                if (closed) LineEyes(g, 29, 51, 32, Ink);
                else { S(g, "M26 35 L32 32 L26 29", Ink, 2.4); S(g, "M54 35 L48 32 L54 29", Ink, 2.4); }
                break;
            case "G": // cool shades
                Head(g, Fur, 0xFFF3D6B4, 0);
                S(g, "M36 50 Q42 53 46 48", Ink, 1.5);
                if (mood == Mood.Sleep) { LineEyes(g, 28, 52, 34, Ink); break; }
                P(g, "M19 33 A4 4 0 0 1 23 29 H33 A4 4 0 0 1 37 33 V35 A4 4 0 0 1 33 39 H23 A4 4 0 0 1 19 35 Z", Ink);
                P(g, "M43 33 A4 4 0 0 1 47 29 H57 A4 4 0 0 1 61 33 V35 A4 4 0 0 1 57 39 H47 A4 4 0 0 1 43 35 Z", Ink);
                R(g, 36, 31, 8, 2.5, Ink);
                S(g, "M" + (22 + look) + " 31.5 H" + (27 + look), 0xFF66AAFF, 1.5); S(g, "M" + (46 + look) + " 31.5 H" + (51 + look), 0xFF66AAFF, 1.5);
                break;
            case "H": // bandana in the wallpaper's accent colour
                Head(g, Fur, 0xFFF3D6B4, 0);
                S(g, "M36 49 Q40 52 44 49", Ink, 1.3);
                var c = Theme.Accent; uint acc = 0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
                P(g, "M18 52 Q40 62 62 52 L56 58 Q40 66 24 58 Z", acc); P(g, "M36 58 L40 66 L44 58 Z", acc);
                Eyes(g, mood, 30, 50, 34, Ink, () => { E(g, 30 + lk, 34, 4, 4, Ink); E(g, 50 + lk, 34, 4, 4, Ink); E(g, 31 + lk, 32.5, 1.4, 1.4, 0xFFFFFFFF); E(g, 51 + lk, 32.5, 1.4, 1.4, 0xFFFFFFFF); });
                break;
            case "I": // neon line
                uint ln = mood == Mood.Charge ? Green : Line;
                S(g, "M13 30 L18 4 L33 21 Z", ln, 2.2); S(g, "M67 30 L62 4 L47 21 Z", ln, 2.2);
                var lp = new Pen(B(ln), 2.2); lp.Freeze();
                g.Children.Add(new GeometryDrawing(B(0xFF0B0B0E), lp, new EllipseGeometry(new Point(40, 36), 26, 21)));
                S(g, "M28 46 Q40 40 52 46 Q52 56 40 57 Q28 56 28 46 Z", ln, 2);
                E(g, 40, 45, 3.2, 2.3, ln);
                Eyes(g, mood, 30, 50, 33, ln, () => { E(g, 30 + lk, 33, 3.2, 3.2, ln); E(g, 50 + lk, 33, 3.2, 3.2, ln); });
                break;
            case "J": // sparkle eyes, heart nose
                Head(g, Fur, 0xFFF6DCC0, 0, false);
                E(g, 21, 46, 4, 2.3, 0xAAFF8FA3); E(g, 59, 46, 4, 2.3, 0xAAFF8FA3);
                P(g, "M40 47 C36 43 33 45 36 48 L40 51 L44 48 C47 45 44 43 40 47 Z", Ink);
                Eyes(g, mood, 29, 51, 35, Ink, () =>
                {
                    E(g, 29 + lk, 35, 6.5, 6.5, Ink); E(g, 51 + lk, 35, 6.5, 6.5, Ink);
                    P(g, Star(29 + lk, 34), 0xFFFFFFFF); P(g, Star(51 + lk, 34), 0xFFFFFFFF);
                });
                break;
            case "K": // sleepy lazy, drool bubble
                Head(g, Fur2, 0xFFE9C9A0, 0);
                S(g, "M37 50 H43", Ink, 1.4);
                if (mood == Mood.Happy) HappyEyes(g, 29, 51, 36, Ink);
                else if (closed) LineEyes(g, 29, 51, 36, Ink);
                else { S(g, "M23 36 Q29 39 35 36", Ink, 2.2); S(g, "M45 36 Q51 39 57 36", Ink, 2.2); S(g, "M24 33 H34", 0xFF8A5A30, 1.5); S(g, "M46 33 H56", 0xFF8A5A30, 1.5); }
                if (mood != Mood.Happy) E(g, 49, 52, 2.5, 2.5, Glow);
                break;
            default: // "L" peekaboo: head lower, paws holding the edge
                Head(g, Fur, 0xFFF3D6B4, 14);
                E(g, 22, 64, 7, 5, 0xFFF3D6B4); E(g, 58, 64, 7, 5, 0xFFF3D6B4);
                Eyes(g, mood, 29, 51, 49, Ink, () => { E(g, 29 + lk, 49, 5, 5, Ink); E(g, 51 + lk, 49, 5, 5, Ink); E(g, 30.5 + lk, 47.5, 1.8, 1.8, 0xFFFFFFFF); E(g, 52.5 + lk, 47.5, 1.8, 1.8, 0xFFFFFFFF); });
                break;
        }
        string wear = Bond.Wear; if (wear.Length > 0) Dress(g, style, wear);
        if (mood == Mood.Sleep) Zz(g);
        if (mood == Mood.Charge && style != "C" && style != "I") Bolt(g);
        Act(g, style, mood);
    }

    // The extra acts, drawn over any look: hearts, a surprised "o" and "!", a head tilt, a bone, a yawn, the moon and stars.
    static void Act(DrawingGroup g, string style, Mood mood)
    {
        bool dark = style == "C" || style == "I";
        double my = style == "L" ? 66 : style == "E" ? 52 : 53;   // where the mouth sits on this look
        switch (mood)
        {
            case Mood.Love:
                P(g, Heart(67, 9, 1.0), 0xFFFF5C7A); P(g, Heart(75, 2, 0.6), 0xFFFF8FA3);
                break;
            case Mood.Surprised:
                E(g, 40, my, 2.6, 3.2, dark ? Glow : 0xFF5A1A24);
                R(g, 68, 1, 3.2, 10, 0xFFFFD54A); E(g, 69.6, 15, 1.8, 1.8, 0xFFFFD54A);
                break;
            case Mood.Tilt:
                g.Transform = new RotateTransform(-11, 40, 40);
                S(g, "M69 10 Q70 5 74 6 Q77 8 74 12 Q72 13 72 16", 0xFFFFFFFF, 1.6); E(g, 72, 19.5, 1.2, 1.2, 0xFFFFFFFF);   // "?"
                break;
            case Mood.Treat:
                P(g, "M63 8 A2.6 2.6 0 1 1 66 4.5 L74 9 A2.6 2.6 0 1 1 76 13 A2.6 2.6 0 1 1 72 15 L64 10.5 A2.6 2.6 0 1 1 63 8 Z", 0xFFF5EBDC);
                E(g, 47, my + 3, 1.6, 2.6, 0xAABFE3FF);   // a little drool
                break;
            case Mood.Yawn:
                E(g, 40, my + 1, 4.2, 5.2, dark ? 0xFF2A2F3A : 0xFF5A1A24); E(g, 40, my + 3.5, 2.4, 1.6, Pink);
                S(g, "M64 8 q3 -3 6 0 t6 0", 0xFFAAB4C0, 1.4);
                break;
            case Mood.Stargaze:
                P(g, "M70 2 A7 7 0 1 0 77 12 A5.5 5.5 0 1 1 70 2 Z", 0xFFFFE9A8);
                P(g, Star(60, 6), 0xFFFFFFFF); P(g, Star(76, 20), 0xCCFFFFFF);
                break;
        }
    }

    static string Heart(double x, double y, double k)
    {
        Func<double, string> f = v => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return "M" + f(x) + " " + f(y + 3 * k) + " C" + f(x - 6 * k) + " " + f(y - 2 * k) + " " + f(x - 2 * k) + " " + f(y - 6 * k) + " " + f(x) + " " + f(y - 2.5 * k) +
               " C" + f(x + 2 * k) + " " + f(y - 6 * k) + " " + f(x + 6 * k) + " " + f(y - 2 * k) + " " + f(x) + " " + f(y + 3 * k) + " Z";
    }

    // Open eyes come from the look; every look shares the same happy (^ ^) and closed (- -) eyes.
    static void Eyes(DrawingGroup g, Mood mood, double lx, double rx, double y, uint c, Action open)
    {
        if (mood == Mood.Happy || mood == Mood.Love) HappyEyes(g, lx, rx, y, c);
        else if (mood == Mood.Blink || mood == Mood.Sleep || mood == Mood.Yawn) LineEyes(g, lx, rx, y, c);
        else open();
    }

    static string Star(double x, double y)
    {
        Func<double, string> f = v => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return "M" + f(x) + " " + f(y - 4) + " L" + f(x + 1.2) + " " + f(y - 1.2) + " L" + f(x + 4) + " " + f(y) + " L" + f(x + 1.2) + " " + f(y + 1.2) +
               " L" + f(x) + " " + f(y + 4) + " L" + f(x - 1.2) + " " + f(y + 1.2) + " L" + f(x - 4) + " " + f(y) + " L" + f(x - 1.2) + " " + f(y - 1.2) + " Z";
    }
}
