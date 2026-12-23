using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

// A picture of the song that plays, to send or post. Everything is drawn here, on a thread of its own: the grounds pixel by pixel, what lies on them with WPF.
static partial class SongCard
{
    public class Song { public string Title = "", Artist = ""; public double At, Length; public BitmapSource Cover; }   // Cover: square and frozen, or null
    internal static readonly string[] Looks = { "Vinyl", "Cassette", "Glass" };
    internal static Size Room(bool tall) { return new Size(1080, tall ? 1920 : 1080); }

    // ---- the song ----
    internal static Song Now() { return !Media.HasSession || Media.Title.Length == 0 ? null : new Song { Title = Media.Title.Trim(), Artist = Media.Artist.Trim(), At = Media.LivePosition().TotalSeconds, Length = Media.Duration.TotalSeconds }; }
    internal static BitmapSource Square(byte[] art)
    {
        if (art == null || art.Length == 0) return null;
        try { var b = BitmapFrame.Create(new MemoryStream(art), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); int n = Math.Min(b.PixelWidth, b.PixelHeight); var c = new CroppedBitmap(b, new Int32Rect((b.PixelWidth - n) / 2, (b.PixelHeight - n) / 2, n, n)); return Shot(720, 720, 1, d => d.DrawImage(c, new Rect(0, 0, 720, 720))); }
        catch (Exception e) { App.Log("song card cover: " + e.GetType().Name); return null; }
    }
    internal static string FileName(Song s) { return Phone.CleanName((s.Artist.Length > 0 ? s.Artist + " - " : "") + s.Title + ".png") ?? "Song.png"; }
    internal static Task<T> Aside<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(); var t = new Thread(() => { try { done.SetResult(work()); } catch (Exception e) { done.SetException(e); } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "song card" };
        t.SetApartmentState(ApartmentState.STA); t.Start(); return done.Task;
    }

    // ---- small tools ----
    static BitmapSource Shot(int w, int h, double k, Action<DrawingContext> draw) { var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var c = v.RenderOpen()) draw(c); v.Transform = new ScaleTransform(k, k); return Render(v, (int)(w * k), (int)(h * k)); }
    static BitmapSource Render(Visual v, int w, int h) { var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r; }
    static int[] Pixels(BitmapSource b) { var c = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0); var p = new int[c.PixelWidth * c.PixelHeight]; c.CopyPixels(p, c.PixelWidth * 4, 0); return p; }
    static BitmapSource Picture(int[] p, int w, int h, bool clear) { var b = BitmapSource.Create(w, h, 96, 96, clear ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, p, w * 4); b.Freeze(); return b; }
    static Brush Fade(uint a, uint b, double angle) { var g = new LinearGradientBrush(((SolidColorBrush)UI.B(a)).Color, UI.B(b).Color, angle); g.Freeze(); return g; }
    static Pen Line(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
    static Color Mix(Color a, Color b, double t) { Func<byte, byte, byte> m = (x, y) => (byte)(x + (y - x) * t); return Color.FromRgb(m(a.R, b.R), m(a.G, b.G), m(a.B, b.B)); }
    static double Step(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
    static double Hash(int x, int y) { unchecked { uint h = (uint)x * 374761393u + (uint)y * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) / 4294967295.0; } }
    static double Noise(double x, double y) { int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); double a = Hash(i, j), b = Hash(i + 1, j), c = Hash(i, j + 1), d = Hash(i + 1, j + 1); return a + (b - a) * u + (c - a + (a - b - c + d) * u) * v; }
    static readonly double[] lin = Enumerable.Range(0, 256).Select(i => i / 255.0).Select(x => x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4)).ToArray();
    static int Byte(double v) { return v <= 0 ? 0 : v >= 255 ? 255 : (int)v; }
    static double Lum(double r, double g, double b) { return .2126 * lin[Byte(r)] + .7152 * lin[Byte(g)] + .0722 * lin[Byte(b)]; }

    // ---- what the cover says ----
    class Dye
    {
        public Color Main, Second; public bool Light; public double[] R = new double[N * N], G = new double[N * N], B = new double[N * N]; public const int N = 14;
        public Color Ink { get { return Light ? Color.FromRgb(0x14, 0x13, 0x18) : Colors.White; } }
        // The cover melted into soft colours: smooth in every direction, however large it gets. u, v: 0..1
        public void At(double u, double v, out double r, out double g, out double b)
        {
            double x = Math.Max(0, Math.Min(1, u)) * (N - 1), y = Math.Max(0, Math.Min(1, v)) * (N - 1); int i = (int)x, j = (int)y; x -= i; y -= j; r = g = b = 0;
            for (int n = -1; n < 3; n++) { double wy = W(n, y); int row = Math.Max(0, Math.Min(N - 1, j + n)) * N; for (int m = -1; m < 3; m++) { double w = wy * W(m, x); int k = row + Math.Max(0, Math.Min(N - 1, i + m)); r += R[k] * w; g += G[k] * w; b += B[k] * w; } }
        }
        static double W(int n, double t) { double q = 1 - t; return (n == -1 ? q * q * q : n == 0 ? 3 * t * t * t - 6 * t * t + 4 : n == 1 ? 3 * q * q * q - 6 * q * q + 4 : t * t * t) / 6; }
    }
    static Dye Read(BitmapSource cover)
    {
        var d = new Dye(); int n = 48; var p = Pixels(Shot(n, n, 1, c => c.DrawImage(cover, new Rect(0, 0, n, n)))); double l = 0, ar = 0, ag = 0, ab = 0;
        using (var b = new System.Drawing.Bitmap(n, n))
        {
            for (int i = 0; i < p.Length; i++) { var c = System.Drawing.Color.FromArgb(255, System.Drawing.Color.FromArgb(p[i])); b.SetPixel(i % n, i / n, c); l += Lum(c.R, c.G, c.B); ar += c.R; ag += c.G; ab += c.B; }
            var m = Theme.Dominant(b); d.Main = Color.FromRgb(m.R, m.G, m.B); d.Light = l / p.Length > .5; if (d.Main == Color.FromRgb(0x4A, 0x9F, 0xE8)) d.Main = Color.FromRgb((byte)(ar / p.Length), (byte)(ag / p.Length), (byte)(ab / p.Length));   // its answer for grey pictures: then the grey itself
        }
        var s = Pixels(Shot(Dye.N, Dye.N, 1, c => c.DrawImage(cover, new Rect(0, 0, Dye.N, Dye.N)))); for (int i = 0; i < s.Length; i++) { d.R[i] = s[i] >> 16 & 255; d.G[i] = s[i] >> 8 & 255; d.B[i] = s[i] & 255; }
        return d;
    }
    // No cover: a sun over quiet hills, in colours that belong to the title
    static BitmapSource Made(Song s)
    {
        int h = 7; foreach (char c in s.Title + s.Artist) h = unchecked(h * 31 + c); h &= 0xFFFFFF; double hue = h % 360; Func<double, double, double, Brush> ink = (a, sat, v) => { var c = Theme.FromHsv(((hue + a) % 360), sat, v); var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)); b.Freeze(); return b; };
        return Shot(720, 720, 1, c =>
        {
            var all = new Rect(0, 0, 720, 720); c.PushClip(new RectangleGeometry(all)); c.DrawRectangle(ink(0, .62, .5), null, all); c.DrawRectangle(Fade(0x50FFFFFF, 0x00FFFFFF, 90), null, all); double x = 250 + h % 220;
            c.DrawEllipse(UI.B(0x18FFFFFF), null, new Point(x, 300), 240, 240); c.DrawEllipse(UI.B(0x20FFFFFF), null, new Point(x, 300), 190, 190); c.DrawEllipse(ink(38, .42, .98), null, new Point(x, 300), 140, 140);
            for (int i = 0; i < 4; i++) { var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(new Point(0, 720), true, true); for (int k = 0; k <= 720; k += 8) o.LineTo(new Point(k, 400 + i * 78 + 58 * Math.Sin(k * .0085 + i * 1.9 + h % 7) + 18 * Math.Sin(k * .021 + i)), false, true); o.LineTo(new Point(720, 720), false, false); } c.DrawGeometry(ink(8 + i * 9, .66 + i * .06, .5 - i * .11), null, g); c.DrawGeometry(Fade(0x1CFFFFFF, 0x00FFFFFF, 90), null, g); }
            c.Pop();
        });
    }

    // ---- the grounds ----
    // Every ground is kept so dark (or, for a light cover, so light) where words stand that they can always be read.
    static void Tame(ref double r, ref double g, ref double b, bool light, double limit)
    {
        r = Math.Min(255, r); g = Math.Min(255, g); b = Math.Min(255, b); double l = Lum(r, g, b);
        if (!light) { double knee = limit * .55; if (l <= knee) return; double k = Math.Pow((knee + (limit - knee) * (1 - Math.Exp(-(l - knee) / (limit - knee)))) / l, 1 / 2.3); r *= k; g *= k; b *= k; }
        else if (l < limit) { double k = Math.Min(1, (Math.Pow(limit, 1 / 2.2) - Math.Pow(l, 1 / 2.2)) / (1 - Math.Pow(l, 1 / 2.2)) * 1.04); r += (255 - r) * k; g += (255 - g) * k; b += (255 - b) * k; }
    }
    delegate void Tone(double x, double y, out double r, out double g, out double b);
    static BitmapSource Ground(double w, double h, double k, Tone tone)
    {
        int W = (int)(w * k), H = (int)(h * k); var p = new int[W * H]; double r, g, b;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { tone((x + .5) / k, (y + .5) / k, out r, out g, out b); double n = (Hash(x, y) - .5) * 2.4; p[y * W + x] = Byte(r + n) << 16 | Byte(g + n) << 8 | Byte(b + n); }
        return Picture(p, W, H, false);
    }
    // Morning light through a window on a plastered table
    static Tone Table(Dye d, double words, double h)
    {
        var c = d.Light ? Mix(d.Main, Color.FromRgb(0xF6, 0xF1, 0xE9), .74) : Mix(Mix(d.Main, Color.FromRgb(0x50, 0x4C, 0x4A), .38), Colors.Black, .1); double k = h / 1920;
        return (double x, double y, out double r, out double g, out double b) =>
        {
            double q = x / 1080, v = y / h, far = Math.Sqrt((q - .1) * (q - .1) + v * v * .8), l = .34 + .5 * Math.Exp(-far * 1.7), u = x * .94 + y * .34, t = y * .94 - x * .34 + 420 * k, soft = 16 + 34 * v; double pane = 0;
            for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { double a = 130 + i * 430, e = (180 + j * 420) * k; pane += Step(a - soft, a + soft, u) * Step(a + 385 + soft, a + 385 - soft, u) * Step(e - soft, e + soft, t) * Step(e + 375 * k + soft, e + 375 * k - soft, t); }
            double leaf = Noise(u * .011 + 4, t * .016) * Noise(u * .023, t * .009 + 7); pane *= 1 - .3 * Step(.08, .5, leaf); l += .62 * pane * (1 - .45 * v);
            double rough = (Noise(x * .012, y * .012) - .5) * .05 + (Noise(x * .11, y * .11) - .5) * .035 + (Noise(x * .5, y * .5) - .5) * .05; l *= 1 + rough; if (d.Light) l = .62 + l * .42;
            r = c.R * l * (1 + .1 * pane) + 8 * pane; g = c.G * l * (1 + .05 * pane) + 5 * pane; b = c.B * l * (1 - .04 * pane); Tame(ref r, ref g, ref b, d.Light, d.Light ? .36 : .34 - .225 * Step(words - 190, words - 20, y));
        };
    }
    // Boards of a desk, with grain, seams and a lamp above
    static Tone Desk(Dye d, double words, double h)
    {
        var dark = Mix(d.Light ? Color.FromRgb(0xBE, 0x9C, 0x74) : Color.FromRgb(0x24, 0x15, 0x0D), d.Main, d.Light ? .06 : .07); var pale = Mix(d.Light ? Color.FromRgb(0xEE, 0xDC, 0xC0) : Color.FromRgb(0x86, 0x58, 0x38), d.Main, d.Light ? .08 : .1);
        return (double x, double y, out double r, out double g, out double b) =>
        {
            double bx = (x + 95) / 268; int board = (int)Math.Floor(bx); double inb = (bx - board) * 268, id = Hash(board, 5), Y = y + id * 3000, X = inb + 14 * (Noise(Y * .0035, board * 9) - .5) * 4;
            double rings = Math.Sin((X + 60 * Noise(X * .008 + board * 7, Y * .0016)) * .16 + id * 40), fine = Noise(X * .55 + board * 31, Y * .012), pore = Noise(X * 1.1 + board * 13, Y * .035), v = .42 + .17 * rings * Noise(X * .02, Y * .002 + board) + .34 * (fine - .5) + (id - .5) * .22; if (pore > .8) v -= .5 * (pore - .8);
            double seam = Math.Min(inb, 268 - inb), l = (.4 + .95 * Math.Exp(-((x - 430) * (x - 430) / 520000 + (y - .3 * h) * (y - .3 * h) / (h * h * .16)))) * (.3 + .7 * Step(.4, 3.4, seam)) * (1 + .1 * Step(7, 3, seam) * Step(2, 4, seam)); if (d.Light) l = .72 + .3 * l;
            r = (dark.R + (pale.R - dark.R) * v) * l; g = (dark.G + (pale.G - dark.G) * v) * l; b = (dark.B + (pale.B - dark.B) * v) * l; Tame(ref r, ref g, ref b, d.Light, d.Light ? .36 : .3 - .19 * Step(words - 200, words - 20, y));
        };
    }
    // The cover's own colours, melted, and a thick pane of glass that bends them at its rim
    static Tone Pane(Dye d, double h, Rect pane, double round, double k)
    {
        double cx = pane.X + pane.Width / 2, cy = pane.Y + pane.Height / 2, hw = pane.Width / 2 - round, hh = pane.Height / 2 - round, rim = 58;
        Tone melt = (double x, double y, out double r, out double g, out double b) =>
        {
            double u = .5 + (x - 540) / h, v = y / h, wave = 11 * Math.Sin(x * .0052 + y * .0031) + 7 * Math.Sin(y * .0083 - x * .0021); d.At(u + wave * .0035, v + wave * .0028, out r, out g, out b);
            double grey = .3 * r + .59 * g + .11 * b, sat = 1.28; r = grey + (r - grey) * sat; g = grey + (g - grey) * sat; b = grey + (b - grey) * sat; double l = 1.06 - .34 * v + .13 * Step(-1, 1, Math.Sin((x * .8 + y * .6) * .0074 + wave * .12)); r *= l; g *= l; b *= l;
        };
        return (double x, double y, out double r, out double g, out double b) =>
        {
            double px = Math.Abs(x - cx) - hw, py = Math.Abs(y - cy) - hh, ox = Math.Max(px, 0), oy = Math.Max(py, 0), len = Math.Sqrt(ox * ox + oy * oy), sd = len + Math.Min(Math.Max(px, py), 0) - round;
            double ro = 0, go = 0, bo = 0, out_ = Math.Max(0, Math.Min(1, sd * k + .5)); if (out_ > 0) { melt(x, y, out r, out g, out b); double sh = 1 - (d.Light ? .16 : .42) * Math.Exp(-sd / 52) * (.55 + .45 * Step(-1, 1, (y - cy) / pane.Height * 2)); r *= sh; g *= sh; b *= sh; Tame(ref r, ref g, ref b, d.Light, d.Light ? .4 : .3 - .18 * Step(pane.Bottom - 20, pane.Bottom + 60, y)); if (out_ == 1) return; ro = r; go = g; bo = b; sd = Math.Min(sd, 0); }
            double nx = len > 0 ? ox / len : px > py ? 1 : 0, ny = len > 0 ? oy / len : px > py ? 0 : 1; if (x < cx) nx = -nx; if (y < cy) ny = -ny; double e = Math.Max(0, 1 + sd / rim), bend = e * e * 150;   // sd: 0 at the rim, falling inwards
            melt(x - nx * bend, y - ny * bend, out r, out g, out b); double veil = d.Light ? .42 : .07 + .07 * (1 - (y - pane.Y) / pane.Height); r += (255 - r) * veil; g += (255 - g) * veil; b += (255 - b) * veil; Tame(ref r, ref g, ref b, d.Light, d.Light ? .5 : .104);
            double lit = -(nx * .55 + ny * .83), edge = Math.Exp(sd / 2.6), glow = Math.Exp(sd / 15), up = edge * (.2 + .75 * Math.Pow(Math.Abs(lit), 1.6)) + glow * (lit > 0 ? .22 * lit : .1 * -lit); r += (255 - r) * up; g += (255 - g) * up; b += (255 - b) * up; r += (ro - r) * out_; g += (go - g) * out_; b += (bo - b) * out_;
        };
    }
    // A black record: rings of grooves that catch the light in two narrow fans
    static BitmapSource Disc(double rad, double k, Color label)
    {
        int n = (int)Math.Ceiling(rad * 2 * k); var p = new int[n * n]; double c = n / 2.0, R = c - 1; var gaps = new[] { .47, .585, .68, .79, .9 };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            double dx = x + .5 - c, dy = y + .5 - c, r = Math.Sqrt(dx * dx + dy * dy), q = r / R; if (r > R + .5) continue; double a = Math.Atan2(dy, dx), cover = Math.Min(1, R + .5 - r), v, tint = 0; double at = q * rad;
            double f1 = Math.Pow(Math.Abs(Math.Cos(a + 2.3)), 26), f2 = Math.Pow(Math.Abs(Math.Cos(a + .95)), 90), fan = f1 * .4 + f2 * .16 + .05 * Math.Pow(Math.Abs(Math.Cos(a + 2.0)), 5);
            if (q > .355) { double ring = .5 * Hash((int)(at * 1.3), 1) + .5 * Noise(at * .21, 3); bool plain = q > .965 || q < .4 || gaps.Any(z => Math.Abs(q - z) < .0042); v = plain ? .035 + fan * .55 : .05 + .035 * ring + fan * (.35 + 1.1 * ring); if (q > .985) v += .16 * Math.Pow(Math.Max(0, Math.Cos(a + 2.3)), 2); tint = fan * .35; }
            else
            {
                double paper = .92 + .06 * Noise(dx * .5 / k, dy * .5 / k) + .1 * f1 - .1 * q; if (q > .34) paper *= .55; if (Math.Abs(q - .315) < .0035) paper *= 1.25; if (Math.Abs(q - .135) < .004) paper *= .8; if (q < .026) paper = .12; double al = Math.Min(1, paper) * Math.Max(.08, Math.Min(1, .355 * R - r));
                p[y * n + x] = unchecked((int)0xFF000000) | Byte(label.R * al) << 16 | Byte(label.G * al) << 8 | Byte(label.B * al); continue;
            }
            double cr = 255 * v * (1 - tint) + label.R * v * tint * 1.5, cg = 255 * v * (1 - tint) + label.G * v * tint * 1.5, cb = 255 * v * 1.04 * (1 - tint) + label.B * v * tint * 1.5; p[y * n + x] = Byte(255 * cover) << 24 | Byte(cr * cover) << 16 | Byte(cg * cover) << 8 | Byte(cb * cover);
        }
        return Picture(p, n, n, true);
    }

    // ---- words ----
    static readonly FontFamily Face = new FontFamily("Segoe UI Variable Display, Segoe UI, Nirmala UI, Leelawadee UI, Microsoft YaHei UI, Yu Gothic UI, Malgun Gothic");
    internal static bool Leftward(string s) { foreach (char c in s) { if (c >= 0x590 && c <= 0x8FF || c >= 0xFB1D && c <= 0xFEFC) return true; if (char.IsLetter(c)) return false; } return false; }
    static FormattedText Fit(string s, Rect box, double big, double small, FontWeight weight, Brush ink, TextAlignment side)
    {
        for (double size = big; ; size -= 2)
        {
            var f = new FormattedText(s, CultureInfo.CurrentUICulture, Leftward(s) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, new Typeface(Face, FontStyles.Normal, weight, FontStretches.Normal), size, ink, null, TextFormattingMode.Ideal, 1) { MaxTextWidth = box.Width, TextAlignment = side, Trimming = TextTrimming.WordEllipsis };
            bool words = s.Split(' ').All(w => w.Length < 8 || new FormattedText(w, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Face, FontStyles.Normal, weight, FontStretches.Normal), size, ink, null, TextFormattingMode.Ideal, 1).Width <= box.Width);
            if (f.Height <= box.Height && words) return f; if (size <= small) { f.MaxTextHeight = Math.Max(size * 1.5, box.Height); return f; }
        }
    }
    static void Write(DrawingContext c, FormattedText f, Rect box, double y) { c.DrawText(f, new Point(box.X, y)); }
    internal static string Clock(double s) { int n = (int)Math.Max(0, s); return n >= 3600 ? n / 3600 + ":" + (n / 60 % 60).ToString("00") + ":" + (n % 60).ToString("00") : n / 60 + ":" + (n % 60).ToString("00"); }
    // title and artist from the top of the box, the line of time at its foot
    static void Words(DrawingContext c, Song s, Dye d, Rect box, double big, TextAlignment side)
    {
        var ink = new SolidColorBrush(d.Ink); var soft = new SolidColorBrush(d.Ink) { Opacity = .8 }; double time = s.Length > 0 ? 74 : 0, by = s.Artist.Length > 0 ? big * .72 : 0;
        var t = Fit(s.Title, new Rect(0, 0, box.Width, box.Height - time - by - 14), big, 34, FontWeights.SemiBold, ink, side); FormattedText a = by > 0 ? Fit(s.Artist, new Rect(0, 0, box.Width, big * .72), big * .5, 26, FontWeights.Normal, soft, side) : null; double top = box.Y + Math.Max(0, box.Height - time - t.Height - (a == null ? 0 : a.Height + 8)) * .45; Write(c, t, box, top);
        if (a != null) Write(c, a, box, top + t.Height + 12);
        if (time == 0) return; double k = Math.Max(0, Math.Min(1, s.At / s.Length)), y = box.Bottom - 44; c.DrawLine(Line(new SolidColorBrush(d.Ink) { Opacity = .26 }, 4), new Point(box.X + 2, y), new Point(box.Right - 2, y)); c.DrawLine(Line(ink, 4), new Point(box.X + 2, y), new Point(box.X + 2 + (box.Width - 4) * k, y)); c.DrawEllipse(ink, null, new Point(box.X + 2 + (box.Width - 4) * k, y), 9, 9);
        Func<string, FormattedText> small = x => new FormattedText(x, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Face, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 25, soft, null, TextFormattingMode.Ideal, 1); var end = small(Clock(s.Length)); c.DrawText(small(Clock(s.At)), new Point(box.X, y + 15)); c.DrawText(end, new Point(box.Right - end.Width, y + 15));
    }

    // ---- the card ----
    static Rect WordBox(int look, bool tall) { return look == 0 ? tall ? new Rect(96, 1150, 888, 430) : new Rect(96, 668, 888, 300) : look == 1 ? tall ? new Rect(96, 1222, 888, 368) : new Rect(96, 690, 888, 282) : tall ? new Rect(180, 1130, 720, 380) : new Rect(580, 324, 348, 432); }
    static readonly Rect[] Glasses = { new Rect(76, 262, 928, 556), new Rect(108, 280, 864, 1290) };
    // k: 1 for the real size; bare: without the words, to measure what they stand on
    internal static BitmapSource Draw(Song s, int look, bool tall, bool mark, double k, bool bare = false)
    {
        var size = Room(tall); double w = size.Width, h = size.Height; var cover = s.Cover ?? Made(s); var d = Read(cover); var box = WordBox(look, tall); var all = new ContainerVisual { Transform = new ScaleTransform(k, k) };
        Func<double, Transform, Action<DrawingContext>, DrawingVisual> layer = (blur, turn, draw) => { var v = new DrawingVisual { Transform = turn }; RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); if (blur > 0) v.Effect = new BlurEffect { Radius = blur, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality }; using (var c = v.RenderOpen()) draw(c); all.Children.Add(v); return v; };
        var tone = look == 0 ? Table(d, box.Y, h) : look == 1 ? Desk(d, box.Y, h) : Pane(d, h, Glasses[tall ? 1 : 0], 88, k); var ground = Ground(w, h, k, tone); layer(0, null, c => c.DrawImage(ground, new Rect(size)));
        if (look == 0) Sleeve(layer, cover, d, tall ? new Rect(82, 322, 640, 640) : new Rect(176, 82, 480, 480), k); else if (look == 1) Tape(layer, s, cover, d, tall, k);
        else
        {
            var at = tall ? new Rect(180, 352, 720, 720) : new Rect(138, 324, 396, 396); double round = tall ? 46 : 34; if (!tall) at.Y += 18; var g = new RectangleGeometry(at, round, round);
            layer(60, null, c => c.DrawRoundedRectangle(UI.B(d.Light ? 0x40000000u : 0x70000000u), null, new Rect(at.X + 14, at.Y + 34, at.Width - 28, at.Height - 14), round, round));
            layer(0, null, c => { c.PushClip(g); c.DrawImage(cover, at); c.Pop(); c.DrawRoundedRectangle(null, Line(Fade(0x80FFFFFF, 0x10FFFFFF, 70), 2), new Rect(at.X + 1, at.Y + 1, at.Width - 2, at.Height - 2), round, round); });
        }
        if (!bare) layer(0, null, c =>
        {
            Words(c, s, d, box, look == 2 ? tall ? 66 : 50 : tall ? 86 : 64, look == 2 && tall ? TextAlignment.Center : TextAlignment.Left); if (!mark) return;
            var ink = new SolidColorBrush(d.Ink) { Opacity = .74 }; var f = new FormattedText("G-Notch", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Face, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 22, ink, null, TextFormattingMode.Ideal, 1);
            double y = tall ? 1690 : 1012, x = (w - f.Width - 40) / 2; c.PushTransform(new TranslateTransform(x, y + 9)); c.DrawGeometry(ink, null, Geometry.Parse("M0,0 H30 C26,0 26,3 26,5 C26,10 23,12 19,12 H11 C7,12 4,10 4,5 C4,3 4,0 0,0 Z")); c.Pop(); c.DrawText(f, new Point(x + 40, y));
        });
        var flat = new FormatConvertedBitmap(Render(all, (int)(w * k), (int)(h * k)), PixelFormats.Bgr24, null, 0); var b2 = new CachedBitmap(flat, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); b2.Freeze(); return b2;
    }
    static void Sleeve(Func<double, Transform, Action<DrawingContext>, DrawingVisual> layer, BitmapSource cover, Dye d, Rect at, double k)
    {
        double n = at.Width, rad = n * .478; var o = new Point(at.Right + n * .02, at.Y + n / 2); var turn = new RotateTransform(-5, at.X + n * .74, o.Y); var paper = Mix(d.Main, Color.FromRgb(0xF4, 0xEC, 0xDC), .22); var disc = Disc(rad, k, paper); uint dim = d.Light ? 0x58000000u : 0x90000000u; double z = n / 640;
        layer(46 * z, turn, c => c.DrawEllipse(UI.B(dim), null, new Point(o.X + 20 * z, o.Y + 30 * z), rad, rad)); layer(10 * z, turn, c => c.DrawEllipse(UI.B(dim), null, new Point(o.X + 4 * z, o.Y + 7 * z), rad, rad));
        layer(0, turn, c => c.DrawImage(disc, new Rect(o.X - rad, o.Y - rad, rad * 2, rad * 2)));
        layer(60 * z, turn, c => c.DrawRectangle(UI.B(dim), null, new Rect(at.X + 14 * z, at.Y + 34 * z, n - 4 * z, n))); layer(14 * z, turn, c => c.DrawRectangle(UI.B(0xA0000000), null, new Rect(at.X + 4 * z, at.Y + 7 * z, n + 4 * z, n)));
        layer(0, turn, c =>
        {
            c.DrawImage(cover, at); c.DrawRectangle(Fade(0x30FFF6E6, 0x38000000, 52), null, at); c.DrawEllipse(null, Line(UI.B(0x0FFFFFFF), 5 * z), new Point(at.X + n * .5, at.Y + n * .5), rad * .985, rad * .985); c.DrawEllipse(null, Line(UI.B(0x12000000), 3 * z), new Point(at.X + n * .5, at.Y + n * .5), rad * .965, rad * .965);   // the record inside has left its ring on the card
            c.DrawRectangle(Fade(0x00000000, 0x50000000, 0), null, new Rect(at.Right - 16 * z, at.Y, 16 * z, n)); c.DrawRectangle(UI.B(0x70FFFFFF), null, new Rect(at.X, at.Y, n, 1.6 * z)); c.DrawRectangle(UI.B(0x46FFFFFF), null, new Rect(at.X, at.Y, 1.6 * z, n)); c.DrawRectangle(UI.B(0x60000000), null, new Rect(at.X, at.Bottom - 2 * z, n, 2 * z));
        });
    }
    static void Tape(Func<double, Transform, Action<DrawingContext>, DrawingVisual> layer, Song s, BitmapSource cover, Dye d, bool tall, double k)
    {
        // its case with the cover as the paper inside, and the tape lying half on it
        double cw = tall ? 500 : 346, ch = cw * 1.52, z = cw / 500; var at = tall ? new Rect(470, 190, cw, ch) : new Rect(640, 62, cw, ch); var turn = new RotateTransform(6, at.X + cw / 2, at.Y + ch / 2); uint dim = d.Light ? 0x60000000u : 0x98000000u; var card = d.Light ? Mix(d.Main, Colors.White, .25) : Mix(d.Main, Colors.Black, .42); var inner = new Rect(at.X + 26 * z, at.Y + 12 * z, cw - 38 * z, ch - 24 * z);
        layer(56 * z, turn, c => c.DrawRectangle(UI.B(dim), null, new Rect(at.X + 16 * z, at.Y + 30 * z, cw, ch))); layer(12 * z, turn, c => c.DrawRectangle(UI.B(dim), null, new Rect(at.X + 3 * z, at.Y + 7 * z, cw, ch)));
        layer(0, turn, c =>
        {
            c.DrawRoundedRectangle(Fade(0xFF5A5B60, 0xFF1C1C20, 60), null, at, 7 * z, 7 * z); c.DrawRectangle(UI.B(0x66000000), null, new Rect(at.X + 8 * z, at.Y + 6 * z, 12 * z, ch - 12 * z)); c.DrawRectangle(new SolidColorBrush(card), null, inner); c.DrawImage(cover, new Rect(inner.X, inner.Y, inner.Width, inner.Width));
            var foot = new Rect(inner.X + 24 * z, inner.Y + inner.Width + 26 * z, inner.Width - 48 * z, inner.Height - inner.Width - 50 * z); bool ink = ColourPanel.Contrast(card, Colors.White) > 3.6; var pen = new SolidColorBrush(ink ? Colors.White : Color.FromRgb(20, 19, 24));
            c.DrawRectangle(UI.B(0x30000000), null, new Rect(inner.X, inner.Y + inner.Width, inner.Width, 3 * z)); var head = Fit(s.Title, new Rect(0, 0, foot.Width, 84 * z), 34 * z, 17 * z, FontWeights.Bold, pen, TextAlignment.Left); Write(c, head, foot, foot.Y); if (s.Artist.Length > 0) Write(c, Fit(s.Artist, new Rect(0, 0, foot.Width, 34 * z), 23 * z, 15 * z, FontWeights.Normal, pen, TextAlignment.Left), foot, foot.Y + head.Height + 4 * z);
            // clear plastic over it: a bright edge, two slanting reflections
            c.PushClip(new RectangleGeometry(at, 7 * z, 7 * z)); foreach (var q in new[] { new[] { .5, .3, 0x26 }, new[] { .9, .07, 0x1C } }) { var g = new StreamGeometry(); using (var p = g.Open()) { p.BeginFigure(new Point(at.X + cw * q[0], at.Y), true, true); p.LineTo(new Point(at.X + cw * (q[0] + q[1]), at.Y), false, false); p.LineTo(new Point(at.X + cw * (q[0] + q[1] - .62), at.Bottom), false, false); p.LineTo(new Point(at.X + cw * (q[0] - .62), at.Bottom), false, false); } c.DrawGeometry(Fade((uint)q[2] << 24 | 0xFFFFFF, 0x04FFFFFF, 90), null, g); } c.Pop();
            c.DrawRoundedRectangle(null, Line(Fade(0xD8FFFFFF, 0x38FFFFFF, 62), 2.4 * z), new Rect(at.X + 1.5 * z, at.Y + 1.5 * z, cw - 3 * z, ch - 3 * z), 6 * z, 6 * z); c.DrawLine(Line(UI.B(0x60FFFFFF), 1.4 * z), new Point(at.X + 23 * z, at.Y + 5 * z), new Point(at.X + 23 * z, at.Bottom - 5 * z));
        });
        double tw = tall ? 690 : 540, th = tw * 65.5 / 100.4, m = tw / 690; var t = tall ? new Rect(82, 658, tw, th) : new Rect(84, 212, tw, th); var lean = new RotateTransform(-8, t.X + tw / 2, t.Y + th / 2);
        var tape = new Mixtape(s.Title, s.Artist, d.Main) { Width = tw * k, Height = th * k }; tape.Measure(new Size(tw * k, th * k)); tape.Arrange(new Rect(0, 0, tw * k, th * k)); tape.UpdateLayout(); double run = s.Length > 0 ? Math.Max(0, Math.Min(1, s.At / s.Length)) : .4; tape.At(9, (run - .12) / .62); var pic = Render(tape, (int)(tw * k), (int)(th * k));
        layer(50 * m, lean, c => c.DrawRoundedRectangle(UI.B(dim), null, new Rect(t.X + 14 * m, t.Y + 34 * m, tw, th * .97), 24 * m, 24 * m)); layer(12 * m, lean, c => c.DrawRoundedRectangle(UI.B(0xA8000000), null, new Rect(t.X + 4 * m, t.Y + 9 * m, tw, th * .97), 24 * m, 24 * m));
        layer(0, lean, c => { c.DrawImage(pic, t); var body = new Rect(t.X + 3 * m, t.Y + 3 * m, tw - 6 * m, th * .966); c.PushClip(new RectangleGeometry(body, 24 * m, 24 * m)); var g = new StreamGeometry(); using (var p = g.Open()) { p.BeginFigure(t.TopLeft, true, true); p.LineTo(new Point(t.X + tw * .62, t.Y), false, false); p.LineTo(new Point(t.X + tw * .2, t.Bottom), false, false); p.LineTo(t.BottomLeft, false, false); } c.DrawGeometry(Fade(0x26FFFFFF, 0x05FFFFFF, 60), null, g); c.DrawRectangle(Fade(0x00000000, 0x30000000, 60), null, body); c.Pop(); });
    }

    // ---- tests ----
    internal static Song Sample(int n)
    {
        var s = new[] { new Song { Title = "Harbour Lights", Artist = "Paper Coast", At = 96, Length = 214 }, new Song { Title = "The Long Way Home Through Every Little Town We Never Stopped In, Part Two (Late Summer Version)", Artist = "The Quiet Ferns with the Marigold Street Orchestra", At = 201, Length = 367 }, new Song { Title = "\u0D2E\u0D34\u0D2F\u0D41\u0D1F\u0D46 \u0D2A\u0D3E\u0D1F\u0D4D\u0D1F\u0D4D", Artist = "\u0D28\u0D40\u0D32\u0D3E\u0D2E\u0D4D\u0D2A\u0D32\u0D4D\u200D", At = 40, Length = 251 }, new Song { Title = "\u0623\u0636\u0648\u0627\u0621 \u0627\u0644\u0645\u064A\u0646\u0627\u0621", Artist = "\u0644\u064A\u0646\u0627 \u0645\u0627\u0631\u0634", At = 150, Length = 190 } }[n % 4];
        if (n == 0) { var c = Made(new Song { Title = "Slow Trains North" }); s.Cover = c; } if (n == 1) s.Cover = Flat(0xFFF1EEE8, 0xFFD8603C); if (n == 3) s.Cover = Flat(0xFF16324F, 0xFFE0A93B); return s;
    }
    static BitmapSource Flat(uint a, uint b) { return Shot(720, 720, 1, c => { c.DrawRectangle(UI.B(a), null, new Rect(0, 0, 720, 720)); c.DrawEllipse(UI.B(b), null, new Point(420, 330), 190, 190); c.DrawRectangle(UI.B(b), null, new Rect(90, 560, 540, 26)); }); }
    // the worst contrast of the quieter words (80 %) against what is really drawn below them
    static double Worst(Song s, int look, bool tall)
    {
        double k = .15; var b = Draw(s, look, tall, false, k, true); var p = Pixels(b); var ink = Read(s.Cover ?? Made(s)).Ink; var r = WordBox(look, tall); double worst = 99;
        for (int y = (int)(r.Y * k); y < (int)(r.Bottom * k); y++) for (int x = (int)(r.X * k); x < (int)(r.Right * k); x++) { int v = p[y * b.PixelWidth + x]; var c = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); worst = Math.Min(worst, ColourPanel.Contrast(Mix(c, ink, .8), c)); }
        return worst;
    }
    internal static void Test(Action<string, bool> check, Action<string> say)
    {
        check("song card: a story and a square", new[] { true, false }.All(t => { var b = Draw(Sample(0), 2, t, true, 1); return b.PixelWidth == 1080 && b.PixelHeight == (t ? 1920 : 1080) && b.IsFrozen; }));
        check("song card: file names Windows accepts", FileName(new Song { Title = "What? \"Now\" 1/2: a*b", Artist = "AC\\DC" }) == "AC_DC - What_ _Now_ 1_2_ a_b.png" && FileName(new Song { Title = "..." }).EndsWith(".png") && FileName(new Song { Title = new string('x', 400) }).Length < 110 && !FileName(new Song { Title = "con" }).StartsWith("con"));
        check("song card: times and the way words run", Clock(61) == "1:01" && Clock(3725) == "1:02:05" && Leftward(Sample(3).Title) && !Leftward(Sample(2).Title) && !Leftward("12 Songs"));
        var covers = new uint[] { 0xFFFFFFFF, 0xFF000000, 0xFFFF0000, 0xFF00FF00, 0xFF0000FF, 0xFFFFFF00, 0xFFFF00FF, 0xFF00FFFF, 0xFF808080, 0xFFB8A48C }; double low = 99; string at = "";
        for (int i = 0; i < covers.Length; i++) for (int look = 0; look < 3; look++) foreach (bool tall in new[] { true, false }) { double c = Worst(new Song { Title = "x", Cover = Flat(covers[i], i % 2 == 0 ? 0xFF101010 : covers[(i + 3) % 10]) }, look, tall); if (c < low) { low = c; at = Looks[look] + " " + tall + " " + covers[i].ToString("x"); } }
        say("song card, lowest contrast " + low.ToString("0.0", CultureInfo.InvariantCulture) + " " + at); check("song card: words can be read on ten covers in every look", low >= 4.5);
    }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        UI.Accent.ToString();   // its brushes belong to the thread that asks first; in the app that is always the notch
        Action<BitmapSource, string> put = (b, f) => { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var o = File.Create(Path.Combine(dir, f))) e.Save(o); }; var w = System.Diagnostics.Stopwatch.StartNew(); var big = Aside(() => Draw(Sample(0), 0, true, true, 1)).Result; long one = w.ElapsedMilliseconds; put(big, "songcard-full.png");
        for (int n = 0; n < 4; n++) { int m = n; put(Shot(3 * 440 + 3 * 440, 782, 1, c => { double x = 0; for (int look = 0; look < 3; look++) foreach (bool tall in new[] { true, false }) { var b = Draw(Sample(m), look, tall, true, 432 / 1080.0); c.DrawImage(b, new Rect(x, 0, b.PixelWidth, b.PixelHeight)); x += 440; } }), "songcard-" + n + ".png"); }
        var small = Shot(594, 1056, 1, c => c.DrawImage(big, new Rect(0, 0, 594, 1056))); snap(CardPanel.Film(small), 8 * 180, Path.Combine(dir, "songcard-film.png")); var p = new CardPanel(Sample(0), null, true); p.Set_(small); snap(p, 392, Path.Combine(dir, "songcard-panel.png")); File.WriteAllText(Path.Combine(dir, "songcard-time.txt"), one + " ms");
    }
}
