using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The wallpaper show: the pictures over the whole screen, in eleven arrangements that turn into each other.
static class Lay
{
    public class Pose { public double X, Y, W, H, A, Skew, O = 1, Z, Dark; public Point[] P; }   // middle, size of the picture, turn, slant, visible, order, shade, outline around the middle
    public static readonly string[] Names = { "Fan", "Cover flow", "Strip", "Ring", "Honeycomb", "Diamonds", "Mosaic", "Turntable", "Reel", "Hand of cards", "Orbit" }; public static bool Upright(int style) { return style == 0 || style == 8; }
    const int N = 48; static double Rad(double d) { return d * Math.PI / 180; } static double Mix(double a, double b, double t) { return a + (b - a) * t; }
    // an outline with soft corners. Always the same number of points, so any outline can turn into any other
    internal static Point[] Round(double r, params Point[] c)
    {
        var o = new Point[N]; int m = c.Length, per = N / m; for (int i = 0; i < m; i++) { Vector a = c[(i + m - 1) % m] - c[i], b = c[(i + 1) % m] - c[i]; double q = Math.Min(r, Math.Min(a.Length, b.Length) * .48); a.Normalize(); b.Normalize(); Point f = c[i] + a * q, t = c[i] + b * q; for (int k = 0; k < per; k++) { double u = (double)k / (per - 1); o[i * per + k] = new Point((1 - u) * (1 - u) * f.X + 2 * u * (1 - u) * c[i].X + u * u * t.X, (1 - u) * (1 - u) * f.Y + 2 * u * (1 - u) * c[i].Y + u * u * t.Y); } } return o;
    }
    static Point[] Box(double w, double h, double r, double lean = 0) { return Round(r, new Point(-w / 2 + lean, -h / 2), new Point(w / 2 + lean, -h / 2), new Point(w / 2 - lean, h / 2), new Point(-w / 2 - lean, h / 2)); }
    static Point[] Disc(double w, double h) { return Enumerable.Range(0, N).Select(i => { double a = Rad(-135 + 360.0 * i / N); return new Point(Math.Cos(a) * w / 2, Math.Sin(a) * h / 2); }).ToArray(); }
    public static Pose Full(double w, double h) { return new Pose { X = w / 2, Y = h / 2, W = w, H = h, Z = 999, P = Box(w, h, .1) }; }
    // where a grid puts number i, and the camera between the two numbers it is at
    static double Cam(Func<int, double> x, double pos) { int a = (int)Math.Floor(pos); return Mix(x(a), x(a + 1), pos - a); }
    static int Mod(int i, int m) { return ((i % m) + m) % m; } static int Div(int i, int m) { return (i - Mod(i, m)) / m; }

    public static Pose At(int style, int i, double pos, double w, double h)
    {
        double d = i - pos, n = Math.Abs(d), side = d < 0 ? -1 : 1, f = Math.Max(0, 1 - n); f = f * f * (3 - 2 * f); var p = new Pose { X = w / 2, Y = h * .5, Z = -n, Dark = .42 * (1 - f) }; Func<double, double> past = x => Math.Max(0, 1 - Math.Max(0, n - x));   // fades out beyond x
        switch (style)
        {
            case 0: { double a = side * (n < 1 ? n * 19 : 19 + (n - 1) * 11.6), half = Mix(5.4, 12.6, f), near = h * .2, far = Mix(h * .98, h * 1.24, f), t = Math.Tan(Rad(half)); p.W = far - near; p.H = 2 * far * t; double mid = (far + near) / 2, hx = w + h * .06; p.X = hx - Math.Cos(Rad(a)) * mid; p.Y = h * .5 + Math.Sin(Rad(a)) * mid; p.A = -a; p.O = past(6.5); p.P = Round(20, new Point(-p.W / 2, -far * t), new Point(p.W / 2, -near * t), new Point(p.W / 2, near * t), new Point(-p.W / 2, far * t)); break; }
            case 1: { double go = Math.Min(1, n); p.H = Mix(h * .4, h * .54, f); p.W = p.H * 16 / 9 * Mix(1, .36, go); p.X += side * (go * w * .315 + Math.Max(0, n - 1) * w * .078); p.Skew = -side * 13 * go; p.O = past(5); p.P = Box(p.W, p.H, 18); break; }
            case 2: { double thin = w * .062, wide = h * .6 * 16 / 9 * .82, gap = 12; p.W = Mix(thin, wide, f); p.H = Mix(h * .56, h * .62, f); p.X += side * (n < 1 ? n * ((wide + thin) / 2 + gap) : (wide + thin) / 2 + gap + (n - 1) * (thin + gap)); p.O = past(9); p.P = Box(p.W, p.H, 16, 26); p.W += 52; break; }
            case 3: { double a = Rad(Math.Min(88, n * 25)), c = Math.Cos(a); p.X += side * Math.Sin(a) * w * .47; p.H = h * .52 * Mix(.62, 1, c); p.W = p.H * 16 / 9 * Math.Max(.05, c) * .92; p.Skew = side * 9 * Math.Sin(a); p.O = past(2.6); p.P = Box(p.W, p.H, 20); break; }
            case 4: { double s = h * .265; Func<int, double> x = k => (Div(k, 3) + Mod(k, 3) % 2 * .5) * s; p.X += x(i) - Cam(x, pos); p.Y += (Mod(i, 3) - 1) * s * .866 - h * .025; double z = Mix(.95, 1.24, f), q = s * z / Math.Sqrt(3); p.W = p.H = q * 2; p.P = Round(13, Enumerable.Range(0, 6).Select(k => new Point(Math.Cos(Rad(-150 + 60 * k)) * q, Math.Sin(Rad(-150 + 60 * k)) * q)).ToArray()); p.Z = f; p.O = past(14); break; }
            case 5: { double s = h * .4; Func<int, double> x = k => (Div(k, 3) + Mod(k, 3) % 2 * .5) * s; p.X += x(i) - Cam(x, pos); p.Y += (Mod(i, 3) - 1) * s * .5 - h * .025; double q = s * Mix(.95, 1.22, f) / 2; p.W = p.H = q * 2; p.P = Round(30, new Point(-q, 0), new Point(0, -q), new Point(q, 0), new Point(0, q)); p.Z = f; p.O = past(12); break; }
            case 6: { double u = w * .185, v = h * .34, gap = 12; int k = Mod(i, 4); Func<int, double> mid = j => (Div(j, 4) * 4 + new[] { 1, 2.5, 3, 3.5 }[Mod(j, 4)]) * u; double cw = new[] { 2, 1, 2, 1 }[k], ch = k == 0 ? 2 : 1, z = Mix(1, k == 0 ? 1.06 : 1.2, f); p.X += mid(i) - Cam(mid, pos); p.Y += k == 0 ? 0 : k == 2 ? v / 2 : -v / 2; p.W = (cw * u - gap) * z; p.H = (ch * v - gap) * z; p.Z = f; p.O = past(11); p.P = Box(p.W, p.H, 20); break; }
            case 7: { double a = Rad(side * Math.Min(180, n * 30)), c = (Math.Cos(a) + 1) / 2; p.X += Math.Sin(a) * w * .37; p.Y = h * .27 + c * h * .24; p.H = h * Mix(.17, .5, c * c); p.W = p.H * 1.5 * Mix(.72, 1, Math.Abs(Math.Cos(a))); p.Skew = 5 * Math.Sin(a); p.Z = c; p.Dark = .6 * (1 - c); p.O = past(5.2); p.P = Box(p.W, p.H, 18); break; }
            case 8: { double a = Rad(Math.Min(88, n * 29)), c = Math.Cos(a); p.Y += side * Math.Sin(a) * h * .42; p.W = h * .52 * 16 / 9 * Mix(.7, 1, c); p.H = h * .52 * Math.Max(.05, c) * .94; p.O = past(2.2); p.P = Box(p.W, p.H, 20); break; }
            case 9: { double a = side * (n < 1 ? n * 10 : 10 + (n - 1) * 6.6), R = h * 1.25; p.H = h * Mix(.5, .57, f); p.W = p.H * .68; p.X += Math.Sin(Rad(a)) * R; p.Y = h * .56 + (1 - Math.Cos(Rad(a))) * R - f * h * .065; p.A = a; p.Z = f > .5 ? 99 : -n; p.Dark = .3 * (1 - f); p.O = past(6); p.P = Box(p.W, p.H, 22); break; }
            default: { double go = Math.Min(1, n), a = Rad(-90 + side * (go * 50 + Math.Max(0, n - 1) * 39)), far = go * (1 + .045 * Math.Max(0, n - 1)); p.X += Math.Cos(a) * w * .285 * far; p.Y += Math.Sin(a) * h * .31 * far; p.W = p.H = h * (n < 1 ? Mix(.2, .5, f) : .2 * Math.Pow(.92, n - 1)); p.O = past(3.5); p.P = Disc(p.W, p.H); break; }
        }
        return p;
    }
    public static Pose Between(Pose a, Pose b, double t) { var p = new Pose { X = Mix(a.X, b.X, t), Y = Mix(a.Y, b.Y, t), W = Mix(a.W, b.W, t), H = Mix(a.H, b.H, t), A = Mix(a.A, b.A, t), Skew = Mix(a.Skew, b.Skew, t), O = Math.Max(0, Math.Min(1, Mix(a.O, b.O, t))), Z = t < .5 ? a.Z : b.Z, Dark = Math.Max(0, Mix(a.Dark, b.Dark, t)), P = new Point[N] }; for (int i = 0; i < N; i++) p.P[i] = new Point(Mix(a.P[i].X, b.P[i].X, t), Mix(a.P[i].Y, b.P[i].Y, t)); return p; }
    public static Geometry Line(Point[] p) { var s = new StreamGeometry(); using (var g = s.Open()) { g.BeginFigure(p[0], true, true); g.PolyLineTo(p.Skip(1).ToList(), true, true); } s.Freeze(); return s; }
    public static Matrix Turn(Pose p) { var m = Matrix.Identity; m.Skew(0, p.Skew); m.Rotate(p.A); m.Translate(p.X, p.Y); return m; }
    public static bool Hits(Pose p, Point at) { var m = Turn(p); if (!m.HasInverse) return false; m.Invert(); at = m.Transform(at); bool inside = false; for (int i = 0, j = N - 1; i < N; j = i++) if (p.P[i].Y > at.Y != p.P[j].Y > at.Y && at.X < (p.P[j].X - p.P[i].X) * (at.Y - p.P[i].Y) / (p.P[j].Y - p.P[i].Y) + p.P[i].X) inside = !inside; return inside; }
}

// the pictures themselves
class Stage_ : FrameworkElement
{
    public class Tile { public Walls.Item Item; public BitmapSource Small, Large; public bool Asked; internal ImageBrush Brush; internal Lay.Pose From, Now; internal double Wait, Seen; }
    public readonly List<Tile> Tiles = new List<Tile>(); public int Style; public double Pos, Goal, Speed; public Action<int> Rested; int rested = -1; double turn = 9, grow = -1, back = 1; bool gone; BitmapSource under, over; readonly SpringRun run; static readonly Brush Empty = Mat.S(Color.FromArgb(0x38, 255, 255, 255));
    public Stage_() { ClipToBounds = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear); run = new SpringRun(Step); SizeChanged += (s, e) => Go(); }
    // a moving wallpaper plays behind everything once its film is here, and in its own tile
    MediaPlayer film; int filmOf = -1; double filmIn; VideoDrawing screen; DrawingBrush filmBrush;
    public void Film(string file, int of)
    {
        Still(); var p = new MediaPlayer { Volume = 0, IsMuted = true }; film = p; filmOf = of; filmIn = 0; p.MediaOpened += (s, e) => { if (film != p) return; screen = new VideoDrawing { Player = p, Rect = new Rect(0, 0, Math.Max(1, p.NaturalVideoWidth), Math.Max(1, p.NaturalVideoHeight)) }; filmBrush = new DrawingBrush(screen) { Stretch = Stretch.UniformToFill, ViewportUnits = BrushMappingMode.Absolute }; Go(); }; p.MediaEnded += (s, e) => { p.Position = TimeSpan.Zero; p.Play(); }; p.Open(new Uri(file)); p.Play();
    }
    public void Still() { if (film != null) film.Close(); film = null; screen = null; filmBrush = null; filmOf = -1; }
    public int Sel { get { return Tiles.Count == 0 ? -1 : Math.Max(0, Math.Min(Tiles.Count - 1, (int)Math.Round(Goal))); } }
    public void Go() { InvalidateVisual(); run.Go(); }
    public void Clear() { Tiles.Clear(); Pos = Goal = Speed = 0; rested = -1; Go(); }
    public void Add(IEnumerable<Walls.Item> l) { foreach (var i in l) Tiles.Add(new Tile { Item = i, Wait = Math.Min(.5, .035 * Math.Abs(Tiles.Count - Pos)) }); turn = 0; foreach (var t in Tiles) if (t.Now != null) { t.From = t.Now; } Go(); }
    public void To(int style) { if (style == Style) return; Style = style; turn = 0; for (int i = 0; i < Tiles.Count; i++) { Tiles[i].From = Tiles[i].Now; Tiles[i].Wait = Math.Min(.3, .03 * Math.Abs(i - Pos)); } Go(); }
    public void Fill() { grow = 0; foreach (var t in Tiles) t.From = t.Now; Go(); }   // the chosen one grows over the screen
    public void Gather() { gone = true; turn = 0; foreach (var t in Tiles) { t.From = t.Now; t.Wait = 0; } Go(); }
    public void Behind(BitmapSource b) { if (b == over) return; under = over; over = b; back = 0; Go(); }
    int frames; double span, worst; bool Step(double dt)
    {
        frames++; span += dt; worst = Math.Max(worst, dt); bool more = Step_(dt); if (!more) { if (App.Tracing && frames > 9) App.Log("wall show: " + Lay.Names[Style] + " " + frames + " frames, " + Math.Round(frames / span) + " a second, slowest " + Math.Round(worst * 1000) + " ms"); frames = 0; span = worst = 0; } return more;
    }
    bool Step_(double dt)
    {
        dt = Math.Min(.05, dt); double left = dt; bool full = Motions.Full; while (left > 0) { double s = Math.Min(.008, left); left -= s; Speed += ((Goal - Pos) * 150 - Speed * (full ? 19 : 25)) * s; Pos += Speed * s; } if (!Motions.Any) { Pos = Goal; Speed = 0; }
        if (turn < 9) turn += dt; if (turn > 1.6) { turn = 9; foreach (var t in Tiles) t.From = null; } if (grow >= 0) grow = Math.Min(1, grow + dt / .62); back = Math.Min(1, back + dt / .5); bool wake = false; if (screen != null && filmIn < 1) { filmIn = Math.Min(1, filmIn + dt / .5); wake = true; } if (filmOf >= 0 && filmOf != Sel) Still(); foreach (var t in Tiles) if (t.Small != null && t.Seen < 1) { t.Seen = Math.Min(1, t.Seen + dt / .3); wake = true; }
        bool still = Math.Abs(Goal - Pos) < .002 && Math.Abs(Speed) < .01; if (still) { Pos = Goal; Speed = 0; if (Sel >= 0 && rested != Sel) { rested = Sel; if (Rested != null) Rested(Sel); } } InvalidateVisual(); return !still || turn < 9 || grow >= 0 && grow < 1 || back < 1 || wake;
    }
    static double Ease(double t) { if (t <= 0) return 0; if (t >= 1) return 1; double c = Motions.Full ? 1.25 : 0, u = t - 1; return 1 + (c + 1) * u * u * u + c * u * u; }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 10 || h < 10) return; var all = new Rect(0, 0, w, h); g.DrawRectangle(Brushes.Black, null, all);
        Action<BitmapSource, double, double> pic = (b, o, z) => { if (b == null || o <= 0) return; double k = Math.Max(w / b.PixelWidth, h / b.PixelHeight) * z, iw = b.PixelWidth * k, ih = b.PixelHeight * k; g.PushOpacity(o); g.DrawImage(b, new Rect((w - iw) / 2, (h - ih) / 2, iw, ih)); g.Pop(); };
        double be = 1 - Math.Pow(1 - back, 3); if (back < 1) pic(under, 1, 1.02); pic(over, be, 1.02 + .05 * (1 - be)); if (filmBrush != null) { filmBrush.Viewport = all; filmBrush.Opacity = 1; g.PushOpacity(filmIn); g.DrawRectangle(filmBrush, null, all); g.Pop(); } g.DrawRectangle(Veil, null, all);
        for (int i = 0; i < Tiles.Count; i++)
        {
            var t = Tiles[i]; if (Math.Abs(i - Pos) > 18) { t.Now = null; continue; } var to = Lay.At(Style, i, Pos, w, h); if (gone) { to.X += (w / 2 - to.X) * .16; to.Y += h * .1; to.O = 0; }
            if (grow >= 0) { double e = 1 - Math.Pow(1 - grow, 3); if (i == Sel) { to = Lay.Between(t.From ?? to, Lay.Full(w, h), e); to.Z = 999; } else { to.O *= 1 - e; to.X += (to.X - w / 2) * e * .5; to.Y += (to.Y - h / 2) * e * .5; } }
            else if (turn < 9) { double e = Ease((turn - t.Wait) / .72); if (t.From != null) to = Lay.Between(t.From, to, e); else { double o = Math.Min(1, e * 1.4); to.O *= Math.Max(0, o); to.Y += h * .22 * (1 - e); to.X += (w / 2 - to.X) * .35 * (1 - e); } }
            t.Now = to;
        }
        foreach (var t in Tiles.Where(x => x.Now != null && x.Now.O > .01).OrderBy(x => x.Now.Z).ToList()) Draw(g, t, w, h, screen != null && filmOf >= 0 && filmOf < Tiles.Count && Tiles[filmOf] == t ? screen : null, filmIn);
    }
    static readonly Brush Veil = Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xB4, 6, 7, 10), 0), new GradientStop(Color.FromArgb(0x8C, 6, 7, 10), .5), new GradientStop(Color.FromArgb(0xD8, 6, 7, 10), 1) }, 90)); static Brush Freeze(Brush b) { b.Freeze(); return b; }
    static void Draw(DrawingContext g, Tile t, double w, double h, VideoDrawing play, double shown)
    {
        var p = t.Now; double wide = p.P.Max(x => Math.Abs(x.X)); if (p.X + wide < -60 && p.A == 0 || p.X - wide > w + 60 && p.A == 0) return; var line = Lay.Line(p.P); g.PushTransform(new MatrixTransform(Lay.Turn(p))); if (p.O < 1) g.PushOpacity(p.O); double lit = Math.Max(0, 1 - p.Dark / .3);
        if (p.Z < 999 && lit > .02) for (int k = 3; k >= 1; k--) g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb((byte)(28 * lit), 0, 0, 0)), k * 9) { LineJoin = PenLineJoin.Round }, line);
        var b = t.Large ?? t.Small; if (b == null || t.Seen < 1) g.DrawGeometry(Empty, null, line);
        if (b != null) { if (t.Brush == null || t.Brush.ImageSource != b) t.Brush = new ImageBrush(b) { Stretch = Stretch.UniformToFill, ViewportUnits = BrushMappingMode.Absolute }; t.Brush.Viewport = new Rect(-p.W / 2, -p.H / 2, Math.Max(1, p.W), Math.Max(1, p.H)); t.Brush.Opacity = t.Seen; g.DrawGeometry(t.Brush, null, line); }
        if (play != null) { var v = new DrawingBrush(play) { Stretch = Stretch.UniformToFill, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(-p.W / 2, -p.H / 2, Math.Max(1, p.W), Math.Max(1, p.H)), Opacity = shown }; g.DrawGeometry(v, null, line); }
        if (p.Dark > .01) g.DrawGeometry(Mat.S(Color.FromArgb((byte)(255 * Math.Min(1, p.Dark)), 5, 6, 9)), null, line); if (p.Z < 999) g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb((byte)(0x30 + 0xC0 * lit), 255, 255, 255)), 1 + 1.6 * lit), line);
        if (p.O < 1) g.Pop(); g.Pop();
    }
    public int Under(Point at) { return Tiles.Select((t, i) => new { t, i }).Where(x => x.t.Now != null && x.t.Now.O > .3 && Lay.Hits(x.t.Now, at)).OrderByDescending(x => x.t.Now.Z).Select(x => (int?)x.i).FirstOrDefault() ?? -1; }
}

class WallShow : Big
{
    readonly Stage_ stage = new Stage_(); readonly StackPanel kinds = new StackPanel { Orientation = Orientation.Horizontal }, ways = new StackPanel { Orientation = Orientation.Horizontal }; readonly StackPanel styles = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; readonly TextBox find = Kit.Input("Search"); readonly TextBlock name = UI.Text("", 17, Brushes.White, FontWeights.SemiBold), size = UI.Text("", 12.5, Mat.S(Color.FromArgb(0xB0, 255, 255, 255)), FontWeights.Normal), note = UI.Text("", 20, Brushes.White, FontWeights.SemiBold); readonly Border use, fill; readonly TextBlock useText; readonly FrameworkElement[] chrome; bool film, more, loading, busy, local; int kind, page, turn; string words; double wheel;
    static bool pc { get { return Settings.Get("walls.kind", "Anime") == "This PC"; } }
    public static void Start() { App.Open(new WallShow(false, "")); }
    public WallShow(bool film, string words) : base("Wallpaper show")
    {
        this.film = film; this.words = words ?? ""; local = this.words.Length == 0 && !film && pc; kind = Math.Max(0, Array.FindIndex(Walls.Kinds, k => k[0] == Settings.Get("walls.kind", "Anime"))); stage.Style = Math.Max(0, Array.IndexOf(Lay.Names, Settings.Get("walls.style", Lay.Names[0]))); Room.Children.Add(stage);
        var top = new DockPanel { Margin = new Thickness(28, 26, 28, 0), VerticalAlignment = VerticalAlignment.Top, LastChildFill = false }; foreach (string s in new[] { "Photos", "Live" }) { bool f = s == "Live"; ways.Children.Add(Kit.Pill(s, () => { this.film = f; local = !f && local; Look(); })); } find.Width = 170; find.Text = this.words; var box = new Border { Child = find, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(box, Dock.Right); DockPanel.SetDock(ways, Dock.Right); ways.Margin = new Thickness(0, 0, 12, 0); top.Children.Add(Glass(box)); top.Children.Add(Glass(ways));
        kinds.Children.Add(Kit.Pill("This PC", () => { local = true; this.film = false; this.words = find.Text = ""; Settings.Set("walls.kind", "This PC"); Look(); })); for (int i = 0; i < Walls.Kinds.Length; i++) { int n = i; kinds.Children.Add(Kit.Pill(Walls.Kinds[i][0], () => { local = false; kind = n; this.words = find.Text = ""; Settings.Set("walls.kind", Walls.Kinds[n][0]); Look(); })); } top.Children.Add(Glass(kinds)); Room.Children.Add(top);
        for (int i = 0; i < Lay.Names.Length; i++) { int n = i; var b = UI.Clickable(new Icon_(i) { Margin = new Thickness(7, 6, 7, 6) }, 11, () => Style(n), Lay.Names[i]); b.Margin = new Thickness(1); System.Windows.Automation.AutomationProperties.SetName(b, Lay.Names[i]); styles.Children.Add(b); }
        useText = UI.Text("Use this", 14, UI.OnAccent, FontWeights.SemiBold); useText.HorizontalAlignment = HorizontalAlignment.Center; useText.Margin = new Thickness(22, 10, 22, 11); fill = new Border { Background = Mat.S(Color.FromArgb(0x50, 255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(20) }; use = UI.Clickable(new Grid { MinWidth = 118, Children = { fill, useText } }, 20, Take, null); Tint(); use.MouseEnter += (s, e) => Tint(); use.MouseLeave += (s, e) => Tint(); use.VerticalAlignment = VerticalAlignment.Center;
        var foot = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(34, 0, 34, 30) }; var said = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 380 }; name.TextTrimming = TextTrimming.CharacterEllipsis; said.Children.Add(name); said.Children.Add(size); foot.Children.Add(said); var pad = Glass(styles); pad.HorizontalAlignment = HorizontalAlignment.Center; foot.Children.Add(pad); use.HorizontalAlignment = HorizontalAlignment.Right; foot.Children.Add(use); Room.Children.Add(foot);
        note.HorizontalAlignment = HorizontalAlignment.Center; note.VerticalAlignment = VerticalAlignment.Center; note.TextAlignment = TextAlignment.Center; note.IsHitTestVisible = false; Room.Children.Add(note); chrome = new FrameworkElement[] { top, foot }; foreach (var c in chrome) Slide(c, true); foreach (var c in chrome) c.MouseLeftButtonDown += (s, e) => e.Handled = true;
        stage.Rested = Rest; PreviewMouseWheel += (s, e) => { wheel += e.Delta / 120.0; int n = (int)wheel; if (n != 0) { wheel -= n; Move(-n); } e.Handled = true; }; PreviewKeyDown += Key_; Drag();
        find.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; this.words = find.Text.Trim(); local = false; stage.Focus(); Focus(); Look(); }; stage.Focusable = true; stage.FocusVisualStyle = null; Loaded += (s, e) => { stage.Focus(); if (this.words != "demo:") Look(); else { stage.Add(Enumerable.Range(0, 24).Select(i => new Walls.Item { Title = "Picture " + (i + 1), File = "http" })); int j = 0; foreach (var t in stage.Tiles) { t.Small = HoldUp.Paint(Color.FromRgb((byte)(j * 53 % 256), (byte)(j * 91 % 256), (byte)(200 - j * 7)), 160, 90); t.Asked = true; j++; } Told(); } }; Mark();
    }
    static Border Glass(FrameworkElement e) { var b = new Border { Child = e, CornerRadius = new CornerRadius(18), Padding = new Thickness(7, 5, 7, 5), Background = Mat.S(Color.FromArgb(0x78, 18, 19, 24)), BorderBrush = Mat.S(Color.FromArgb(0x2E, 255, 255, 255)), BorderThickness = new Thickness(1) }; DockPanel.SetDock(b, DockPanel.GetDock(e)); b.Margin = DockPanel.GetDock(e) == Dock.Right ? new Thickness(10, 0, 0, 0) : new Thickness(0); if (e is StackPanel) e.Margin = new Thickness(0); return b; }
    static void Slide(FrameworkElement e, bool come) { if (!Motions.Any) { e.Opacity = come ? 1 : 0; return; } double off = e.VerticalAlignment == VerticalAlignment.Top ? -90 : 90; var m = e.RenderTransform as TranslateTransform; if (m == null || m.IsFrozen) e.RenderTransform = m = new TranslateTransform(0, come ? off : 0); m.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(come ? 0 : off, TimeSpan.FromMilliseconds(come ? 620 : 260)) { BeginTime = TimeSpan.FromMilliseconds(come ? 220 : 0), EasingFunction = come && Motions.Full ? new System.Windows.Media.Animation.BackEase { Amplitude = .45, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } : null }); }
    void Tint() { use.Background = UI.Accent; }
    protected override void OnClosed(EventArgs e) { stage.Still(); base.OnClosed(e); Walls.Unsee(); }
    protected override void Leaving() { turn++; if (!busy) stage.Gather(); foreach (var c in chrome) Slide(c, false); }
    static void Lit(Border b, bool on) { b.Background = on ? (Brush)UI.Accent : Brushes.Transparent; var t = b.Child as TextBlock; if (t != null) t.Foreground = on ? UI.OnAccent : Brushes.White; }
    void Mark() { Lit((Border)ways.Children[0], !film); Lit((Border)ways.Children[1], film); for (int i = 0; i < kinds.Children.Count; i++) Lit((Border)kinds.Children[i], words.Length == 0 && (i == 0 ? local : !local && i - 1 == kind)); for (int i = 0; i < styles.Children.Count; i++) { var b = (Border)styles.Children[i]; Lit(b, i == stage.Style); ((Icon_)b.Child).On = i == stage.Style; } }
    void Style(int n) { stage.To((n + Lay.Names.Length) % Lay.Names.Length); Settings.Set("walls.style", Lay.Names[stage.Style]); Mark(); }
    void Move(int by) { if (busy || stage.Tiles.Count == 0) return; stage.Goal = Math.Max(0, Math.Min(stage.Tiles.Count - 1, Math.Round(stage.Goal) + by)); Told(); stage.Go(); if (more && !loading && stage.Goal > stage.Tiles.Count - 9) Load_(false); }
    void Told() { int i = stage.Sel; if (i < 0) { name.Text = size.Text = ""; return; } var t = stage.Tiles[i].Item; name.Text = t.Title.Length > 0 ? t.Title : words.Length > 0 ? words : local ? "On this PC" : Walls.Kinds[kind][0]; size.Text = (i + 1) + " of " + stage.Tiles.Count + (more ? "+" : "") + (t.Size.Length > 0 ? "   \u00B7   " + t.Size : ""); }
    void Key_(object s, KeyEventArgs e)
    {
        if (find.IsKeyboardFocusWithin) { if (e.Key == Key.Escape) { e.Handled = true; stage.Focus(); } return; } var k = e.Key; e.Handled = true; bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        if (k == Key.Right || k == Key.Down) Move(1); else if (k == Key.Left || k == Key.Up) Move(-1); else if (k == Key.PageDown) Move(5); else if (k == Key.PageUp) Move(-5); else if (k == Key.Home) Move(-9999); else if (k == Key.End) Move(9999); else if (k == Key.Tab) Style(stage.Style + (shift ? -1 : 1)); else if (k >= Key.D1 && k <= Key.D9) Style(k - Key.D1); else if (k == Key.Enter || k == Key.Space) Take(); else e.Handled = false;
    }
    void Drag()
    {
        Point from = new Point(); double start = 0; bool down = false, moved = false;
        stage.MouseLeftButtonDown += (s, e) => { if (busy) return; stage.Focus(); from = e.GetPosition(stage); start = stage.Goal; down = stage.CaptureMouse(); moved = false; };
        stage.MouseMove += (s, e) => { if (!down) return; var v = e.GetPosition(stage) - from; double by = Lay.Upright(stage.Style) ? v.Y / (ActualHeight * .2) : v.X / (ActualWidth * .11); if (!moved && v.Length < 7) return; moved = true; stage.Goal = Math.Max(-.4, Math.Min(stage.Tiles.Count - .6, start - by)); stage.Go(); };
        stage.LostMouseCapture += (s, e) => { if (!down) return; down = false; if (moved) Move(0); };
        stage.MouseLeftButtonUp += (s, e) => { if (!down) return; bool was = moved; stage.ReleaseMouseCapture(); if (was) return; if (stage.Tiles.Count == 0 && !loading) { Look(); return; } int i = stage.Under(e.GetPosition(stage)); if (i < 0) return; if (i == stage.Sel) Take(); else Move(i - stage.Sel); };
    }

    void Look() { if (busy) return; stage.Still(); page = 0; more = false; stage.Clear(); Told(); Mark(); Load_(true); }
    async void Load_(bool first)
    {
        int my = first ? ++turn : turn; loading = true; if (first) note.Text = "Looking\u2026"; Walls.Found f;
        if (local) f = new Walls.Found { Items = await Task.Run(() => Mine()) }; else f = await Walls.Ask(film, words.Length > 0 ? -1 : kind, words, page + 1); if (my != turn || Going) return; loading = false; if (f == null) { more = false; if (first) note.Text = "No answer from the web. Click to try again"; return; }
        page++; more = f.More; note.Text = first && f.Items.Count == 0 ? local ? "No pictures here yet" : "The web has nothing for \u201C" + (words.Length > 0 ? words : Walls.Kinds[kind][0]) + "\u201D.\nYou can add your own in Tools > Wallpapers." : ""; int at = stage.Tiles.Count; stage.Add(f.Items); Told(); for (int n = at; n < stage.Tiles.Count; n += 1) Thumb(stage.Tiles[n], my);
    }
    static List<Walls.Item> Mine() { try { return new DirectoryInfo(Wallpaper.Pool).GetFiles("*.jpg").OrderByDescending(f => f.LastWriteTimeUtc).Take(60).Select(f => new Walls.Item { File = f.FullName }).ToList(); } catch (IOException) { return new List<Walls.Item>(); } }
    internal static BitmapSource Open(string file, int wide) { try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = wide; b.StreamSource = new MemoryStream(File.ReadAllBytes(file)); b.EndInit(); b.Freeze(); return b; } catch (Exception) { return null; } }
    readonly System.Threading.SemaphoreSlim few = new System.Threading.SemaphoreSlim(6);
    async void Thumb(Stage_.Tile t, int my) { await few.WaitAsync(); try { if (my != turn) return; bool here = Path.IsPathRooted(t.Item.File) && !t.Item.File.StartsWith("http"); string url = t.Item.Thumb.Replace("/i/c/364x205/", "/i/c/546x308/"); t.Small = here ? await Task.Run(() => Open(t.Item.File, 560)) : await Walls.Small(url, 560); if (my != turn) return; if (stage.Sel >= 0 && stage.Tiles[stage.Sel] == t) stage.Behind(t.Large ?? t.Small); stage.Go(); } finally { few.Release(); } }
    // the full picture, once you stay on one; at most three are kept
    readonly List<Stage_.Tile> large = new List<Stage_.Tile>();
    async void Rest(int i)
    {
        if (i >= stage.Tiles.Count) return; var t = stage.Tiles[i]; if (t.Large != null || t.Small != null) stage.Behind(t.Large ?? t.Small); if (t.Item.Film) { int then = turn; await Task.Delay(450); if (then != turn || stage.Sel != i || Going || busy) return; string f = await Walls.See(t.Item); if (f != null && then == turn && stage.Sel == i && !Going) stage.Film(f, i); return; } if (t.Asked) return; int my = turn; await Task.Delay(320); if (my != turn || stage.Sel != i || t.Asked) return; t.Asked = true;
        bool here = !t.Item.File.StartsWith("http"); var b = here ? await Task.Run(() => Open(t.Item.File, 1920)) : await Walls.Small(t.Item.File, 1920); if (my != turn) return; if (b == null) { t.Asked = false; return; } t.Large = b; large.Add(t); while (large.Count > 3) { large[0].Large = null; large[0].Asked = false; large.RemoveAt(0); } if (stage.Sel == i) stage.Behind(b); stage.Go();
    }
    async void Take()
    {
        int i = stage.Sel; if (busy || i < 0 || Going) return; busy = true; var t = stage.Tiles[i].Item; useText.Text = "Loading\u2026"; double wide = use.ActualWidth; string wrong = t.File.StartsWith("http") ? await Walls.Take(t, p => { fill.Width = wide * p; useText.Text = p >= 1 ? "Checking\u2026" : Math.Round(p * 100) + "%"; }) : await Walls.Own(t.File);
        fill.Width = 0; if (Going) return; if (wrong != null) { useText.Text = "Use this"; busy = false; string old = name.Text; name.Text = wrong; await Task.Delay(3200); if (name.Text == wrong) Told(); return; }
        useText.Text = "On your desktop"; foreach (var c in chrome) Slide(c, false); stage.Fill(); await Task.Delay(Motions.Any ? 900 : 100); Leave();
    }
    internal void Try(string s) { int n; if (s == "live") { film = true; local = false; Look(); } else if (s == "take") Take(); else if (s == "grow") { busy = true; foreach (var c in chrome) Slide(c, false); stage.Fill(); } else if (s == "leave") Leave(); else if (s.StartsWith("go ")) Move(int.Parse(s.Substring(3))); else if (int.TryParse(s, out n)) Style(n); }
    // for the stress run: pictures that are drawn here, no web
    internal static WallShow Demo(int style) { var w = new WallShow(false, "demo:"); w.local = true; w.stage.Style = style; w.Mark(); return w; }

    // a small picture of the arrangement, drawn by the arrangement itself
    class Icon_ : FrameworkElement
    {
        readonly int style; bool on; public bool On { set { on = value; InvalidateVisual(); } } public Icon_(int s) { style = s; Width = 40; Height = 24; ClipToBounds = true; }
        protected override void OnRender(DrawingContext g) { const double W = 1536, H = 864; double k = Width / W * 1.3; Func<Lay.Pose, bool> i6 = p => p.Dark < .01; var c = on ? UI.OnAccent.Color : Colors.White; g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); g.PushTransform(new MatrixTransform(k, 0, 0, k, Width / 2 - W / 2 * k, Height / 2 - H / 2 * k)); foreach (var p in Enumerable.Range(3, 7).Select(i => Lay.At(style, i, 6, W, H)).Where(p => p.O > .2).OrderBy(p => p.Z)) { g.PushTransform(new MatrixTransform(Lay.Turn(p))); g.DrawGeometry(Mat.S(Color.FromArgb((byte)(i6(p) ? 255 : 105), c.R, c.G, c.B)), null, Lay.Line(p.P)); g.Pop(); } g.Pop(); }
    }
}
