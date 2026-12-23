using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Germu runs, you jump. Space, the arrow up or a click; held longer she jumps higher. Bones count five.
class RunPanel : DropPanel
{
    readonly Run game = new Run(); readonly TextBlock says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal);
    public RunPanel() : base(636)
    {
        Title = "Germu runs"; Body.Children.Add(Kit.Title("Germu runs")); Body.Children.Add(game); says.Margin = new Thickness(4, 10, 0, 0); Body.Children.Add(says); Focusable = true; Loaded += (s, e) => Focus(); Action tell = () => { int b = (int)Settings.Num("run.best", 0); says.Text = "Space or a click to jump, longer for higher. Bones count 5." + (b > 0 ? " Your best is " + b + "." : ""); }; game.Over = n => { if (n > Settings.Num("run.best", 0)) { Settings.Set("run.best", n); says.Text = "A new best: " + n + "!"; } else tell(); }; tell();
        PreviewKeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Up) { e.Handled = true; if (!e.IsRepeat) game.Down(); } }; PreviewKeyUp += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Up) game.Up(); }; game.MouseLeftButtonDown += (s, e) => game.Down(); game.MouseLeftButtonUp += (s, e) => game.Up();
    }
    internal void Try(double seconds) { game.Try(seconds); }

    // All of the game without a picture, so it can be tested: units are pixels, y goes up from the ground.
    internal class World
    {
        public class Thing { public double X, Y, W, H; public int Kind; public bool Had; }   // Kind: 0 rock, 1 hydrant, 2 bush, 3 bone
        public const double Wide = 588, DogX = 84; public double Y, V, Gone, T; public bool Holding, Dead, Going; public int Bones; public readonly List<Thing> Things = new List<Thing>(); double next = 420; readonly Random r;
        public World(int seed) { r = new Random(seed); }
        public double Speed { get { return Math.Min(620, 270 + Gone * .022); } } public int Score { get { return (int)(Gone / 40) + Bones * 5; } }
        public void Jump() { if (Y <= .5) { V = 640; Holding = true; Going = true; } }
        public void Step(double dt)
        {
            if (Dead || !Going) return; T += dt; double go = Speed * dt; Gone += go; foreach (var t in Things) t.X -= go; Things.RemoveAll(t => t.X < -80); V -= (V > 0 && Holding ? 1500 : 2700) * dt; Y += V * dt; if (Y <= 0) { Y = 0; V = 0; } next -= go;
            if (next <= 0) { int k = r.Next(3); double w = k == 0 ? 34 : k == 1 ? 24 : 52, h = k == 0 ? 24 : k == 1 ? 42 : 34; Things.Add(new Thing { X = Wide + 40, W = w, H = h, Kind = k }); double gap = Speed * (.95 + r.NextDouble() * .95); if (r.Next(3) == 0) Things.Add(new Thing { X = Wide + 40 + (r.Next(2) == 0 ? w / 2 - 14 : gap * .5), Y = 78 + r.Next(36), W = 28, H = 14, Kind = 3 }); next = gap; }
            foreach (var t in Things) { bool hit = t.X < DogX + 46 && t.X + t.W > DogX - 4 && t.Y < Y + 46 && t.Y + t.H > Y + 4; if (!hit) continue; if (t.Kind == 3) { if (!t.Had) { t.Had = true; Bones++; } } else if (t.X + t.W * .2 < DogX + 42 && t.X + t.W * .8 > DogX && t.H * .85 > Y) Dead = true; }
        }
    }

    class Run : FrameworkElement
    {
        World w = new World(Quick.Any(100000)); readonly SpringRun run; public Action<int> Over; readonly DrawingImage[] heads = new[] { Mood.Happy, Mood.Surprised, Mood.Love }.Select(m => Mascot.Get(m, 0)).ToArray(); double pop, squash = 1, vs; readonly List<double[]> dust = new List<double[]>(); readonly double hour = DateTime.Now.TimeOfDay.TotalHours; const double H = 236, Ground = 190;
        static readonly Brush fur = UI.B(0xFFD9954F), dark = UI.B(0xFF2B1D14), light = UI.B(0xFFF3D6B4);
        public Run() { Width = World.Wide; Height = H; Cursor = Cursors.Hand; run = new SpringRun(Step); Loaded += (s, e) => run.Go(); Unloaded += (s, e) => run.Stop(); }
        public void Down() { if (w.Dead) { if (pop > .5) { w = new World(Quick.Any(100000)); w.Going = true; pop = 0; } return; } bool ground = w.Y <= .5; w.Jump(); if (ground) { squash = 1.22; for (int i = 0; i < 5; i++) dust.Add(new[] { World.DogX + i * 7, Ground - 2, -30 - i * 12, 30 + i * 9, 1.0 }); } } public void Up() { w.Holding = false; }
        public void Try(double s) { w = new World(2); w.Going = true; for (double t = 0; t < s && !w.Dead; t += .01) { if (w.Things.Any(x => x.Kind < 3 && x.X > World.DogX && x.X - World.DogX < w.Speed * .24 + 30)) w.Jump(); w.Step(.01); } }
        bool Step(double dt)
        {
            bool air = w.Y > 0, was = w.Dead; for (double left = dt; left > 0; left -= .008) w.Step(Math.Min(.008, left)); if (air && w.Y <= 0) { squash = .74; for (int i = 0; i < 4; i++) dust.Add(new[] { World.DogX + 10 + i * 9, Ground - 2, (i - 2) * 30.0, 26, 1.0 }); } vs += ((1 - squash) * 420 - vs * 17) * dt; squash += vs * dt; if (w.Dead) { if (!was && Over != null) Over(w.Score); pop += dt; } foreach (var p in dust) { p[0] += p[2] * dt - w.Speed * dt * .4; p[1] -= p[3] * dt; p[4] -= dt * 2.4; } dust.RemoveAll(p => p[4] <= 0); InvalidateVisual(); return true;
        }
        void Hill(DrawingContext d, double off, double y, double amp, double len, Brush b) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(0, Ground), true, true); for (double x = 0; x <= World.Wide + 12; x += 12) c.LineTo(new Point(x, y - Math.Sin((x + off) / len) * amp - Math.Sin((x + off) / len * 2.3) * amp * .35), true, true); c.LineTo(new Point(World.Wide, Ground), true, true); } g.Freeze(); d.DrawGeometry(b, null, g); }
        protected override void OnRender(DrawingContext d)
        {
            double W = World.Wide; bool night = hour < 6 || hour > 19; d.PushClip(new RectangleGeometry(new Rect(0, 0, W, H), 20, 20)); d.DrawRectangle(new LinearGradientBrush(Dial.Sky(hour, true), Dial.Sky(hour, false), 90), null, new Rect(0, 0, W, H)); if (night) { var r = new Random(4); for (int i = 0; i < 40; i++) d.DrawEllipse(UI.B(0xB0FFFFFF), null, new Point(r.NextDouble() * W, r.NextDouble() * 120), .8, .8); }
            var sun = night ? Color.FromRgb(0xDD, 0xE4, 0xFF) : Color.FromRgb(0xFF, 0xE2, 0x9A); var c = new Point(W * .8, 46); d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x90, sun.R, sun.G, sun.B), Color.FromArgb(0, sun.R, sun.G, sun.B)), null, c, 60, 60); d.DrawEllipse(new SolidColorBrush(sun), null, c, 17, 17);
            for (int i = 0; i < 4; i++) { double x = ((i * 190 - w.Gone * .08 - (Motions.Full ? w.T * 6 : 0)) % (W + 120) + W + 120) % (W + 120) - 60, y = 34 + i * 17 % 40; foreach (var o in new[] { -16, 0, 17 }) d.DrawEllipse(UI.B(night ? 0x22FFFFFFu : 0x66FFFFFFu), null, new Point(x + o, y - (o == 0 ? 6 : 0)), 17, 11); }
            Hill(d, w.Gone * .15, 146, 20, 92, UI.B(night ? 0x90182040u : 0x9060A070u)); Hill(d, w.Gone * .35, 172, 13, 61, UI.B(night ? 0xC0121830u : 0xB0488858u)); d.DrawRectangle(Mat.Down(night ? Color.FromRgb(0x22, 0x30, 0x3A) : Color.FromRgb(0x6B, 0xA8, 0x55), night ? Color.FromRgb(0x14, 0x1C, 0x24) : Color.FromRgb(0x3E, 0x70, 0x38)), null, new Rect(0, Ground, W, H - Ground));
            for (int i = 0; i < 16; i++) { double x = ((i * 43 - w.Gone) % (W + 40) + W + 40) % (W + 40) - 20; d.DrawLine(new Pen(UI.B(0x40FFFFFF), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(x, Ground + 12 + i % 3 * 10), new Point(x + 9, Ground + 12 + i % 3 * 10)); }
            foreach (var t in w.Things)
            {
                double x = t.X, y = Ground - t.Y; if (t.Kind != 3) d.DrawEllipse(UI.B(0x40000000), null, new Point(x + t.W / 2, Ground + 2), t.W * .6, 4);
                if (t.Kind == 0) { d.DrawGeometry(Mat.Down(Color.FromRgb(0xB4, 0xB9, 0xC4), Color.FromRgb(0x6A, 0x70, 0x7E)), null, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} Q{0} {2} {3} {4} Q{5} {6} {7} {8} L{7} {1} Z", x, y, y - 16, x + 13, y - 24, x + 28, y - 25, x + 34, y - 10))); d.DrawEllipse(UI.B(0x50FFFFFF), null, new Point(x + 13, y - 17), 6, 3); }
                else if (t.Kind == 1) { var red = Mat.Down(Color.FromRgb(0xF2, 0x5C, 0x54), Color.FromRgb(0xA8, 0x2A, 0x2A), 0); d.DrawRoundedRectangle(red, null, new Rect(x + 3, y - 32, 18, 32), 3, 3); d.DrawRoundedRectangle(red, null, new Rect(x, y - 34, 24, 6), 3, 3); d.DrawEllipse(red, null, new Point(x + 12, y - 35), 9, 7); d.DrawEllipse(UI.B(0xFFFFD166), null, new Point(x + 12, y - 19), 4.5, 4.5); d.DrawRoundedRectangle(red, null, new Rect(x - 1, y - 5, 26, 5), 2, 2); }
                else if (t.Kind == 2) { var leaf = Mat.Down(Color.FromRgb(0x5F, 0xBE, 0x63), Color.FromRgb(0x2A, 0x70, 0x3A)); d.DrawEllipse(leaf, null, new Point(x + 13, y - 12), 14, 13); d.DrawEllipse(leaf, null, new Point(x + 39, y - 12), 14, 13); d.DrawEllipse(leaf, null, new Point(x + 26, y - 19), 17, 16); foreach (var q in new[] { 12, 27, 38 }) d.DrawEllipse(UI.B(0xFFFF7A8A), null, new Point(x + q, y - 14 - q % 5 * 2), 2.4, 2.4); }
                else if (!t.Had) { double by = y - 7 + Math.Sin(w.T * 5 + x * .01) * 3; var ivory = UI.B(0xFFFFF6E0); d.DrawEllipse(UI.B(0x40FFFFFF), null, new Point(x + 14, by), 22, 16); d.DrawRoundedRectangle(ivory, null, new Rect(x + 5, by - 3, 18, 6), 3, 3); foreach (var q in new[] { new Point(x + 5, by - 4), new Point(x + 5, by + 4), new Point(x + 23, by - 4), new Point(x + 23, by + 4) }) d.DrawEllipse(ivory, null, q, 4.4, 4.4); }
            }
            foreach (var p in dust) d.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(130 * p[4]), 255, 255, 255)), null, new Point(p[0], p[1]), 5 * (1.4 - p[4]) + 1, 4 * (1.4 - p[4]) + 1);
            Dog(d); var f = new FormattedText(w.Score.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 26, Brushes.White, 1.25); d.DrawText(f, new Point(18, 12)); if (!w.Going || w.Dead) { var m = new FormattedText(w.Dead ? "Ouch! " + w.Score + ". Space for another run" : "Space to start", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 18, Brushes.White, 1.25); double k = w.Dead ? Math.Min(1, pop * 5) : 1; d.PushOpacity(k); d.DrawRoundedRectangle(UI.B(0x8C101218), new Pen(UI.B(0x40FFFFFF), 1), new Rect(W / 2 - m.Width / 2 - 20, 86, m.Width + 40, 42), 21, 21); d.DrawText(m, new Point(W / 2 - m.Width / 2, 95)); d.Pop(); } d.Pop();
        }
        void Dog(DrawingContext d)
        {
            double x = World.DogX, y = Ground - w.Y, t = w.Going && !w.Dead ? w.Gone / 15 : 0; bool air = w.Y > 0; d.DrawEllipse(UI.B(0x48000000), null, new Point(x + 22, Ground + 3), 26 * Math.Max(.4, 1 - w.Y / 260), 5); double sy = Math.Max(.6, Math.Min(1.35, squash)); d.PushTransform(new ScaleTransform(2 - sy, sy, x + 22, y)); d.PushTransform(new RotateTransform(air ? -w.V * .018 : Math.Sin(t) * 1.6, x + 20, y - 22));
            Action<double, double, Brush> leg = (lx, phase, b) => { double a = air ? (lx < 20 ? 38 : -40) : Math.Sin(t + phase) * 34; d.PushTransform(new RotateTransform(a, x + lx, y - 17)); d.DrawRoundedRectangle(b, null, new Rect(x + lx - 4, y - 19, 8, 19), 4, 4); d.DrawEllipse(light, null, new Point(x + lx + 1, y - 1.5), 5, 3.4); d.Pop(); }; var far = UI.B(0xFFB0763A); leg(8, 2.6, far); leg(37, .5, far);
            double wag = Math.Sin(w.T * 16) * 12 + (air ? 22 : 0); d.PushTransform(new RotateTransform(wag, x + 1, y - 27)); d.DrawGeometry(dark, null, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} C{2} {3} {4} {5} {6} {7} C{8} {9} {10} {11} {12} {13} Z", x + 4, y - 31, x - 8, y - 38, x - 20, y - 42, x - 25, y - 36, x - 20, y - 29, x - 8, y - 24, x + 3, y - 22))); d.Pop();
            d.DrawEllipse(fur, null, new Point(x + 21, y - 24), 25, 13.5); d.DrawGeometry(dark, null, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0} {1} Q{2} {3} {4} {5} Q{6} {7} {8} {1} Q{6} {9} {0} {1} Z", x - 2, y - 27, x + 6, y - 40, x + 22, y - 38.5, x + 36, y - 38, x + 43, y - 23))); leg(3, 0, fur); leg(33, 3.1, fur); d.DrawImage(heads[w.Dead ? 1 : w.Things.Any(b => b.Had && b.X > World.DogX - 70) ? 2 : 0], new Rect(x + 16, y - 72 + (air ? 0 : Math.Sin(t * 2) * 1.2), 56, 47)); d.Pop(); d.Pop();
        }
    }
}

// 2048 in glass: arrow keys push everything over, equal tiles melt into one.
class MeltPanel : DropPanel
{
    const int N = 4; const double S = 82, G = 9; int[,] now = new int[N, N]; int score; readonly Canvas board = new Canvas { Width = N * S + (N + 1) * G, Height = N * S + (N + 1) * G }; readonly Dictionary<int, Border> tiles = new Dictionary<int, Border>(); readonly TextBlock points = UI.Text("0", 24, UI.White, FontWeights.Light), says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); int[,] ids = new int[N, N]; int id; int[,] was; int wasScore;
    public MeltPanel() : base(N * S + (N + 1) * G + 48)
    {
        Title = "2048"; var head = new DockPanel { Margin = new Thickness(2, 0, 2, 10) }; var again = Kit.Pill("New game", New); again.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(again, Dock.Right); head.Children.Add(again); var back = Kit.Pill("Undo", Undo); back.Margin = new Thickness(0); DockPanel.SetDock(back, Dock.Right); head.Children.Add(back); head.Children.Add(points); Body.Children.Add(head);
        for (int i = 0; i < N * N; i++) { var b = new Border { Width = S, Height = S, CornerRadius = new CornerRadius(17), Background = UI.B(0x16FFFFFF) }; Canvas.SetLeft(b, G + i % N * (S + G)); Canvas.SetTop(b, G + i / N * (S + G)); board.Children.Add(b); } Body.Children.Add(new Border { CornerRadius = new CornerRadius(24), Background = UI.B(0x30000000), Child = board, HorizontalAlignment = HorizontalAlignment.Center }); says.Margin = new Thickness(4, 10, 0, 0); Body.Children.Add(says);
        Focusable = true; Loaded += (s, e) => Focus(); PreviewKeyDown += (s, e) => { int d = e.Key == Key.Left ? 0 : e.Key == Key.Up ? 1 : e.Key == Key.Right ? 2 : e.Key == Key.Down ? 3 : -1; if (d < 0) return; e.Handled = true; Push(d); }; Point p = new Point(); board.Background = Brushes.Transparent; board.MouseLeftButtonDown += (s, e) => { p = e.GetPosition(board); board.CaptureMouse(); }; board.MouseLeftButtonUp += (s, e) => { board.ReleaseMouseCapture(); var v = e.GetPosition(board) - p; if (v.Length > 24) Push(Math.Abs(v.X) > Math.Abs(v.Y) ? v.X < 0 ? 0 : 2 : v.Y < 0 ? 1 : 3); };
        if (!Load(Settings.Get("melt.now", ""))) New(); else { Draw(null); Tell(); } Closed += (s, e) => Keep();
    }
    void Keep() { Settings.Set("melt.now", score + "," + string.Join(",", now.Cast<int>())); }
    bool Load(string s) { int n = 0; var p = s.Split(',').Select(x => int.TryParse(x, out n) ? n : -1).ToArray(); if (p.Length != N * N + 1 || p.Any(x => x < 0) || p.Skip(1).Any(x => x > 17)) return false; score = p[0]; for (int i = 0; i < N * N; i++) { now[i / N, i % N] = p[i + 1]; if (p[i + 1] > 0) ids[i / N, i % N] = ++id; } return now.Cast<int>().Any(x => x > 0); }
    void New() { now = new int[N, N]; ids = new int[N, N]; score = 0; was = null; Drop_(); Drop_(); Draw(null); Tell(); Focus(); }
    void Undo() { if (was == null) return; now = was; score = wasScore; was = null; ids = new int[N, N]; for (int i = 0; i < N * N; i++) if (now[i / N, i % N] > 0) ids[i / N, i % N] = ++id; Draw(null); Tell(); Focus(); }
    int Drop_() { var free = Enumerable.Range(0, N * N).Where(i => now[i / N, i % N] == 0).ToList(); if (free.Count == 0) return 0; int at = free[Quick.Any(free.Count)]; now[at / N, at % N] = Quick.Any(10) == 0 ? 2 : 1; return ids[at / N, at % N] = ++id; }
    // One row, pushed to its start. Numbers are powers of two. from: where each kept tile was; melt: the place a second tile melted from, or -1
    internal static int[] Row(int[] r, out int[] from, out int[] melt, out int won) { var o = new int[r.Length]; from = Enumerable.Repeat(-1, r.Length).ToArray(); melt = Enumerable.Repeat(-1, r.Length).ToArray(); won = 0; int n = 0; bool open = false; for (int i = 0; i < r.Length; i++) { if (r[i] == 0) continue; if (open && o[n - 1] == r[i]) { o[n - 1]++; melt[n - 1] = i; won += 1 << o[n - 1]; open = false; } else { o[n] = r[i]; from[n] = i; n++; open = true; } } return o; }
    static void Cell(int d, int line, int k, out int y, out int x) { x = d == 0 ? k : d == 2 ? N - 1 - k : line; y = d == 1 ? k : d == 3 ? N - 1 - k : line; }
    void Push(int d)
    {
        var next = new int[N, N]; var nid = new int[N, N]; var gone = new List<int[]>(); var grown = new HashSet<int>(); int won = 0; for (int l = 0; l < N; l++) { var r = new int[N]; int y, x; for (int k = 0; k < N; k++) { Cell(d, l, k, out y, out x); r[k] = now[y, x]; } int[] from, melt; int w; var o = Row(r, out from, out melt, out w); won += w; for (int k = 0; k < N; k++) { if (o[k] == 0) continue; int fy, fx; Cell(d, l, k, out y, out x); Cell(d, l, from[k], out fy, out fx); next[y, x] = o[k]; nid[y, x] = ids[fy, fx]; if (melt[k] >= 0) { Cell(d, l, melt[k], out fy, out fx); gone.Add(new[] { ids[fy, fx], y, x }); grown.Add(nid[y, x]); } } }
        if (next.Cast<int>().SequenceEqual(now.Cast<int>())) return; was = now; wasScore = score; now = next; ids = nid; score += won; int came = Drop_(); foreach (var g in gone) { Border b; if (!tiles.TryGetValue(g[0], out b)) continue; tiles.Remove(g[0]); Panel.SetZIndex(b, 0); Fly(b, g[1], g[2], () => board.Children.Remove(b)); } Draw(grown); if (score > Settings.Num("melt.best", 0)) Settings.Set("melt.best", score); Tell();
    }
    void Tell() { points.Text = score.ToString("#,0"); int best = (int)Settings.Num("melt.best", 0); says.Text = !Can() ? "No way to move. Undo, or a new game?" : now.Cast<int>().Max() >= 11 && (was == null || was.Cast<int>().Max() < 11) ? "2048! And on it goes." : "Arrow keys, or pull with the mouse." + (best > 0 ? " Your best is " + best.ToString("#,0") + "." : ""); }
    bool Can() { for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (now[y, x] == 0 || x + 1 < N && now[y, x] == now[y, x + 1] || y + 1 < N && now[y, x] == now[y + 1, x]) return true; return false; }
    static void Fly(Border b, int y, int x, Action then) { double tx = G + x * (S + G), ty = G + y * (S + G); if (!Motions.Any) { Canvas.SetLeft(b, tx); Canvas.SetTop(b, ty); if (then != null) then(); return; } var ease = new CubicEase { EasingMode = EasingMode.EaseOut }; var ax = new DoubleAnimation(tx, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease }; if (then != null) ax.Completed += (s, e) => then(); b.BeginAnimation(Canvas.LeftProperty, ax); b.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(ty, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease }); }
    static Color Tone(int v) { var c = new[] { 0xEEE8DA, 0xEADFC4, 0xF4B277, 0xF6945F, 0xF57B5F, 0xF55D3B, 0xEDCE6F, 0xEDCB5E, 0x7FC8A9, 0x4FB6C9, 0x5B8DEF, 0x9A6BE8 }[Math.Min(v, 12) - 1]; return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    void Draw(HashSet<int> grown)
    {
        var here = new HashSet<int>(ids.Cast<int>().Where((n, i) => now[i / N, i % N] > 0)); foreach (var k in tiles.Keys.Where(k => !here.Contains(k)).ToList()) { board.Children.Remove(tiles[k]); tiles.Remove(k); }
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            if (now[y, x] == 0) continue; int me = ids[y, x], v = now[y, x]; Border b; bool fresh = !tiles.TryGetValue(me, out b); if (fresh) { b = new Border { Width = S, Height = S, CornerRadius = new CornerRadius(17), BorderBrush = UI.B(0x60FFFFFF), BorderThickness = new Thickness(1), RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1) }; Panel.SetZIndex(b, 1); Canvas.SetLeft(b, G + x * (S + G)); Canvas.SetTop(b, G + y * (S + G)); board.Children.Add(b); tiles[me] = b; } else Fly(b, y, x, null);
            var c = Tone(v); b.Background = Mat.Down(Color.FromArgb(0xF2, c.R, c.G, c.B), Color.FromArgb(0xE0, (byte)(c.R * .8), (byte)(c.G * .8), (byte)(c.B * .8))); string s = (1 << v).ToString(); var t = UI.Text(s, s.Length < 3 ? 31 : s.Length == 3 ? 26 : 21, v < 3 ? UI.B(0xFF5A5046) : Brushes.White, FontWeights.Bold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; b.Child = new Grid { Children = { new Border { Height = 26, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3), CornerRadius = new CornerRadius(14), Background = Mat.Down(Color.FromArgb(0x70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) }, t } };
            if (!Motions.Any || !fresh && (grown == null || !grown.Contains(me))) continue; var z = (ScaleTransform)b.RenderTransform; var a = new DoubleAnimation(fresh ? 0 : .8, 1, TimeSpan.FromMilliseconds(fresh ? 260 : 300)) { BeginTime = TimeSpan.FromMilliseconds(fresh ? 90 : 100), EasingFunction = Motions.Ease(new BackEase { Amplitude = fresh ? .5 : 1.4, EasingMode = EasingMode.EaseOut }) }; if (fresh) z.ScaleX = z.ScaleY = 0; a.FillBehavior = FillBehavior.HoldEnd; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
    }
    internal void Try(int n) { for (int i = 0; i < n; i++) Push(i % 4 == 3 ? 1 : i % 3); }
}
