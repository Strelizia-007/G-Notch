using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

// A small window onto the sound: rain runs down the glass, brown noise rolls by as a slow swell, a fan turns up and runs out.
// It lives only while its sound plays (30 pictures a second, transforms only) and stands still otherwise.
class SoundTile : Grid
{
    const double W = 100, H = 66; readonly string id; readonly Canvas scene = new Canvas { Width = W, Height = H, IsHitTestVisible = false }; readonly Border shade, rim; readonly Border hover; bool on; double level, t; DateTime last;
    readonly DispatcherTimer clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) }; readonly List<Action<double>> moves = new List<Action<double>>();

    public SoundTile(string id, string name, Action click)
    {
        this.id = id; Width = W; Height = H; Cursor = Cursors.Hand; Background = Brushes.Transparent; HorizontalAlignment = HorizontalAlignment.Left; const double r = 15; var clip = Mat.F(new RectangleGeometry(new Rect(0, 0, W, H), r, r));
        var glass = new Grid { Clip = clip, Children = { scene }, IsHitTestVisible = false }; if (id == "rain") Rain(); else if (id == "fan") Fan(); else if (id == "waves") Shore(); else if (id == "fire") Fire(); else if (id == "night") Night(); else Swell();
        shade = new Border { Background = Mat.S(Color.FromArgb(0x78, 0x26, 0x27, 0x2C)) }; glass.Children.Add(shade); glass.Children.Add(new Border { Height = 30, VerticalAlignment = VerticalAlignment.Bottom, Background = Mat.Down(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0x96, 0, 0, 0)) });
        glass.Children.Add(new Border { Height = H * .5, VerticalAlignment = VerticalAlignment.Top, Background = Mat.Down(Color.FromArgb(0x24, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) }); Children.Add(glass);
        var label = UI.Text(name, 12, UI.White, FontWeights.SemiBold); label.VerticalAlignment = VerticalAlignment.Bottom; label.HorizontalAlignment = HorizontalAlignment.Left; label.Margin = new Thickness(11, 0, 8, 7); label.IsHitTestVisible = false; Children.Add(label);
        Children.Add(new Border { CornerRadius = new CornerRadius(r), BorderThickness = new Thickness(1), BorderBrush = Mat.Down(Color.FromArgb(0x5C, 255, 255, 255), Color.FromArgb(0x16, 255, 255, 255)), IsHitTestVisible = false }); hover = new Border { CornerRadius = new CornerRadius(r), Background = UI.B(0x16FFFFFF), Opacity = 0, IsHitTestVisible = false }; Children.Add(hover);
        rim = new Border { CornerRadius = new CornerRadius(r), BorderThickness = new Thickness(2), BorderBrush = UI.Accent, Opacity = 0, IsHitTestVisible = false }; Children.Add(rim);
        MouseEnter += (s, e) => UI.Animate(hover, OpacityProperty, 1, 140); MouseLeave += (s, e) => UI.Animate(hover, OpacityProperty, 0, 200); MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); }; hands.Press = click; hands.On = () => on; hands.Give(this, r, UI.Accent);
        clock.Tick += (s, e) => { var now = DateTime.UtcNow; double dt = Math.Min(.08, (now - last).TotalSeconds); last = now; if (!Step(dt)) clock.Stop(); }; Unloaded += (s, e) => clock.Stop(); Loaded += (s, e) => { if (on) Run(); }; t = 3; Pose();
    }
    readonly Hands hands = new Hands();
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new HandsPeer(this, hands); }
    public bool On { get { return on; } set { if (on == value) return; on = value; if (!Motions.Full || !IsLoaded) { level = on ? 1 : 0; Pose(); } Run(); } }
    void Run() { if (!Motions.Full || !IsLoaded || clock.IsEnabled) return; last = DateTime.UtcNow; clock.Start(); }

    // level: how much of the sound there is. It comes quicker than it goes, and a fan has weight
    internal bool Step(double dt)
    {
        double goal = on ? 1 : 0, speed = id == "fan" ? (on ? 1.5 : 1.15) : on ? 3 : 2.2; level += (goal - level) * (1 - Math.Exp(-speed * dt)); if (Math.Abs(goal - level) < .012) level = goal; t += dt; foreach (var m in moves) m(dt); Pose(); return on || level > 0;
    }
    void Pose() { double l = level; shade.Opacity = 1 - l; rim.Opacity = on ? Math.Min(1, l * 3) : l * .6; foreach (var m in moves) m(0); }

    static Ellipse Dot(double x, double y, double w, double h, Brush b) { var e = new Ellipse { Width = w, Height = h, Fill = b }; Canvas.SetLeft(e, x - w / 2); Canvas.SetTop(e, y - h / 2); return e; }
    static Brush Glow(uint c) { var k = ((SolidColorBrush)UI.B(c)).Color; return Mat.F(new RadialGradientBrush(new GradientStopCollection { new GradientStop(k, 0), new GradientStop(Mat.A(k, k.A / 255.0 * .75), .62), new GradientStop(Mat.A(k, 0), 1) })); }
    void Back(Color a, Color b, double angle) { scene.Children.Add(new Rectangle { Width = W, Height = H, Fill = Mat.Down(a, b, angle) }); }

    // ---- rain: lights of a street far off, small drops that stay, and a few that run down in fits and starts ----
    // a drop is a lens: light from below in it, a spark near its top
    static Drawing Drop(double r)
    {
        var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Mat.Down(Color.FromArgb(0x55, 0x05, 0x0A, 0x14), Color.FromArgb(0xB8, 0xD8, 0xE8, 0xFF)), null, new EllipseGeometry(new Point(), r * .86, r))); g.Children.Add(new GeometryDrawing(null, Mat.F(new Pen(Mat.S(Color.FromArgb(0x38, 0xEA, 0xF4, 0xFF)), .35)), new EllipseGeometry(new Point(), r * .8, r * .94)));
        g.Children.Add(new GeometryDrawing(Mat.S(Color.FromArgb(0xE6, 255, 255, 255)), null, new EllipseGeometry(new Point(-r * .28, -r * .4), r * .2, r * .17))); g.Freeze(); return g;
    }
    class Drawn : FrameworkElement { static readonly CacheMode once = Mat.F(new BitmapCache(Math.Max(1.25, Scr.K) * 1.5)); readonly Drawing d; public Drawn(Drawing d) { this.d = d; CacheMode = once; } protected override void OnRender(DrawingContext c) { c.DrawDrawing(d); } }
    void Rain()
    {
        Back(Color.FromRgb(0x2C, 0x3C, 0x56), Color.FromRgb(0x10, 0x16, 0x22), 80); foreach (var p in new[] { new[] { 80.0, 22, 30, 0x9CFFC27A }, new[] { 58.0, 36, 22, 0x80FF9A6B }, new[] { 22.0, 28, 26, 0x7078B8FF }, new[] { 96.0, 48, 22, 0x70FF7A7A }, new[] { 40.0, 14, 16, 0x5CFFE2B0 } }) scene.Children.Add(Dot(p[0], p[1], p[2], p[2], Glow((uint)p[3])));
        // far rain in the light
        for (int i = 0; i < 9; i++)
        {
            var line = new Rectangle { Width = .9, Height = 11 + i % 3 * 4, Fill = Mat.Down(Color.FromArgb(0, 210, 226, 255), Color.FromArgb(0x70, 210, 226, 255)) }; var at = new TranslateTransform(); line.RenderTransform = new TransformGroup { Children = { new RotateTransform(7), at } }; scene.Children.Add(line); int n = i; double y = i * 37 % 80, speed = 210 + i % 4 * 45; moves.Add(dt => { y += speed * dt; if (y > H + 6) y -= H + 30; at.X = (n * 41 % 104) + 4 - y * .12; at.Y = y - 14; line.Opacity = level; });
        }
        var r = new Random(4); var rest = new DrawingGroup(); for (int i = 0; i < 46; i++) { double s = i < 9 ? 1.5 + r.NextDouble() : .5 + r.NextDouble() * .8; rest.Children.Add(new DrawingGroup { Transform = new TranslateTransform(3 + r.NextDouble() * (W - 6), 2 + r.NextDouble() * (H - 4)), Children = { Drop(s) } }); } rest.Freeze(); scene.Children.Add(new Drawn(rest));
        for (int i = 0; i < 8; i++)
        {
            double size = 2 + r.NextDouble() * 1.5, x = 7 + i * 12.4 + r.NextDouble() * 5, y = r.NextDouble() * H, v = 0, wait = r.NextDouble() * 1.4, long_ = 8; var at = new TranslateTransform(x, y); var stretch = new ScaleTransform();
            var trail = new Rectangle { Width = size * 1.05, Height = 26, RadiusX = size * .5, RadiusY = size * .5, Fill = Mat.Down(Color.FromArgb(0, 0xDC, 0xEA, 0xFF), Color.FromArgb(0x5E, 0xDC, 0xEA, 0xFF)), RenderTransformOrigin = new Point(.5, 1) }; var ts = new ScaleTransform(1, .3); trail.RenderTransform = new TransformGroup { Children = { ts, at } }; Canvas.SetLeft(trail, -size * .52); Canvas.SetTop(trail, -26); scene.Children.Add(trail);
            var d = new Drawn(Drop(size)) { RenderTransform = new TransformGroup { Children = { stretch, at } } }; scene.Children.Add(d); var rnd = new Random(i * 7 + 1); double goal = 0;
            moves.Add(dt =>
            {
                if (dt > 0) { wait -= dt; if (wait <= 0) { goal = goal > 0 ? 0 : 34 + rnd.NextDouble() * 95; wait = goal > 0 ? .25 + rnd.NextDouble() * .6 : .15 + rnd.NextDouble() * 1.1; } v += (goal * level - v) * Math.Min(1, dt * 7); y += v * dt; x += v * dt * .05 * Math.Sin(y * .21 + size); long_ += (Math.Min(26, 5 + v * .3) - long_) * Math.Min(1, dt * 4); if (y > H + 26) { y = -4; x = 4 + rnd.NextDouble() * (W - 8); v = 0; wait = 0; goal = 0; long_ = 3; } }
                at.X = x; at.Y = y; stretch.ScaleY = 1 + Math.Min(.45, v / 170); stretch.ScaleX = 1 - Math.Min(.16, v / 500); ts.ScaleY = long_ / 26; trail.Opacity = .35 + .65 * level;
            });
        }
    }

    // ---- brown noise: a heavy sea in the evening, four rows of it ----
    void Swell()
    {
        Back(Color.FromRgb(0x4A, 0x31, 0x26), Color.FromRgb(0xC9, 0x86, 0x4E), 90); scene.Children.Add(Dot(68, 27, 46, 46, Glow(0x8CFFDDA0))); scene.Children.Add(Dot(68, 27, 13, 13, Mat.S(Color.FromRgb(0xFF, 0xEB, 0xC4))));
        var tone = new[] { 0xFF9A6440u, 0xFF774A31u, 0xFF543325u, 0xFF36221Bu };
        for (int i = 0; i < 4; i++)
        {
            double wide = 84 + i * 26, base_ = 27 + i * 8.5; var g = new StreamGeometry(); var top = new StreamGeometry();
            using (var c = g.Open()) using (var e = top.Open()) { for (double x = 0; x <= wide * 4; x += 3) { double a = x / wide * 2 * Math.PI, y = -Math.Sin(a) - .28 * Math.Sin(2 * a + .8); if (x == 0) { c.BeginFigure(new Point(0, 90), true, true); e.BeginFigure(new Point(x, y * 5), false, false); } c.LineTo(new Point(x, y * 5), false, true); if (x > 0) e.LineTo(new Point(x, y * 5), true, true); } c.LineTo(new Point(wide * 4, 90), false, false); } g.Freeze(); top.Freeze();
            var col = ((SolidColorBrush)UI.B(tone[i])).Color; var both = new DrawingGroup(); both.Children.Add(new GeometryDrawing(Mat.F(new LinearGradientBrush(Mat.Mix(col, Color.FromRgb(0xFF, 0xD2, 0x9A), .3), Mat.Mix(col, Colors.Black, .3), 90) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, -6), EndPoint = new Point(0, 26) }), null, g)); both.Children.Add(new GeometryDrawing(null, Mat.F(new Pen(Mat.S(Mat.A(Color.FromRgb(0xFF, 0xE2, 0xB6), .5 - .09 * i)), .9)), top)); both.Freeze();
            var at = new TranslateTransform(); var tall = new ScaleTransform(); scene.Children.Add(new Drawn(both) { RenderTransform = new TransformGroup { Children = { tall, at } } }); double go = i * 31, speed = 5 + 4.5 * i; int n = i;
            moves.Add(dt => { go += speed * dt * level * (n % 2 == 0 ? 1 : -.55); double k = go % wide; at.X = (k < 0 ? k : k - wide); double heave = Math.Sin(t * .8 - n * .85); at.Y = base_ + 3 * (1 - level) - heave * 2.4 * level; tall.ScaleY = .22 + level * (.72 + .33 * heave); });
        }
    }

    // ---- fan: three blades behind a wire guard; when it turns fast they melt into a disc ----
    void Fan()
    {
        Back(Color.FromRgb(0x4C, 0x5A, 0x63), Color.FromRgb(0x1D, 0x24, 0x2A), 75); const double cx = 66, cy = 31, R = 27; scene.Children.Add(Dot(cx + 1, cy + 3, 2 * R + 9, 2 * R + 9, Glow(0x70000000))); scene.Children.Add(Dot(cx, cy, 2 * R + 2, 2 * R + 2, Mat.S(Color.FromRgb(0x17, 0x1C, 0x21))));
        var turn = new RotateTransform(); Func<double, Color, Drawing> blades = (soft, c) => { var g = new DrawingGroup(); for (int i = 0; i < 3; i++) g.Children.Add(new DrawingGroup { Transform = new RotateTransform(i * 120 + soft), Children = { new GeometryDrawing(Mat.F(new LinearGradientBrush(Mat.Mix(c, Colors.White, .35), Mat.Mix(c, Colors.Black, .38), 20)), null, Geometry.Parse("M1 -4 C5 -13 10 -22 5 -25.5 C-4 -27.5 -14 -23 -17.5 -16 C-15 -12 -7 -7 -3 -2 Z")) } }); g.Freeze(); return g; };
        var metal = Color.FromRgb(0xA9, 0xBC, 0xC6); var wheel = new Canvas { RenderTransform = turn }; Canvas.SetLeft(wheel, cx); Canvas.SetTop(wheel, cy); var sharp = new Drawn(blades(0, metal)); var ghosts = new List<Drawn>(); for (int i = 1; i < 6; i++) { var gh = new Drawn(blades(-i * 13, metal)); ghosts.Add(gh); wheel.Children.Add(gh); } wheel.Children.Add(sharp); scene.Children.Add(wheel);
        // light that stays where it is on the turning blades
        var sheen = new Path { Data = Geometry.Parse("M0 0 L-19 -19 A27 27 0 0 1 -5 -26.5 Z M0 0 L19 19 A27 27 0 0 1 5 26.5 Z"), Fill = Mat.F(new RadialGradientBrush(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0x6E, 255, 255, 255)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(), GradientOrigin = new Point(), RadiusX = 27, RadiusY = 27 }) }; Canvas.SetLeft(sheen, cx); Canvas.SetTop(sheen, cy); scene.Children.Add(sheen);
        var guard = new DrawingGroup(); var wire = Mat.F(new Pen(Mat.S(Color.FromArgb(0x78, 0xE8, 0xF0, 0xF4)), .6)); foreach (double q in new[] { 10.0, 15, 20, 24 }) guard.Children.Add(new GeometryDrawing(null, wire, new EllipseGeometry(new Point(), q, q))); for (int i = 0; i < 24; i++) { double a = i * Math.PI / 12; guard.Children.Add(new GeometryDrawing(null, wire, new LineGeometry(new Point(6 * Math.Cos(a), 6 * Math.Sin(a)), new Point(R * Math.Cos(a + .16), R * Math.Sin(a + .16))))); }
        guard.Children.Add(new GeometryDrawing(null, Mat.F(new Pen(Mat.Down(Color.FromRgb(0xF2, 0xF6, 0xF8), Color.FromRgb(0x6C, 0x79, 0x82)), 2.2)), new EllipseGeometry(new Point(), R, R))); guard.Children.Add(new GeometryDrawing(Mat.F(new RadialGradientBrush(Color.FromRgb(0xFA, 0xFC, 0xFD), Color.FromRgb(0x82, 0x90, 0x9A)) { GradientOrigin = new Point(.35, .25) }), null, new EllipseGeometry(new Point(), 5.6, 5.6))); guard.Freeze();
        var front = new Drawn(guard); Canvas.SetLeft(front, cx); Canvas.SetTop(front, cy); scene.Children.Add(front); double angle = 14;
        moves.Add(dt => { angle += 560 * level * level * dt; turn.Angle = angle % 360; sharp.Opacity = 1 - .62 * level; for (int i = 0; i < ghosts.Count; i++) ghosts[i].Opacity = Mat.In(level * 1.25) * (.5 - .07 * i); sheen.Opacity = level; });
    }

    // ---- waves: a beach from above, foam that runs up the sand and back, and the sand it leaves wet ----
    void Shore()
    {
        Back(Color.FromRgb(0xE9, 0xCF, 0xA0), Color.FromRgb(0xC9, 0xA5, 0x6E), 90); Func<double, double, Geometry> edge = (phase, deep) => { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(-10, -70), true, true); for (double x = -10; x <= W + 10; x += 5) c.LineTo(new Point(x, Math.Sin(x * .07 + phase) * 4 + Math.Sin(x * .17 + phase * 2) * 1.8), true, true); c.LineTo(new Point(W + 10, -70), true, true); } g.Freeze(); return g; };
        var wet = new Path { Data = edge(.4, 0), Fill = Mat.S(Color.FromArgb(0x66, 0x7E, 0x5E, 0x3A)) }; var wt = new TranslateTransform(); wet.RenderTransform = wt; scene.Children.Add(wet); double far = 24; var rows = new[] { Tuple.Create(.4, Mat.Down(Color.FromRgb(0x2E, 0x9C, 0xB8), Color.FromRgb(0x7F, 0xDB, 0xD6)), 0.0, 6.5), Tuple.Create(2.1, Mat.Down(Color.FromRgb(0x1C, 0x78, 0xA0), Color.FromRgb(0x46, 0xB4, 0xC4)), 1.1, 4.0) };
        foreach (var x in rows) { var q = x; var at = new TranslateTransform(); var g = edge(q.Item1, 0); scene.Children.Add(new Path { Data = g, Fill = q.Item2, Stroke = Mat.S(Color.FromArgb(0xE8, 255, 255, 255)), StrokeThickness = q.Item4 * .5, StrokeLineJoin = PenLineJoin.Round, RenderTransform = at }); bool first = q.Item3 == 0; moves.Add(dt => { double p = (t * .125 + q.Item3 * .12) % 1, run = p < .4 ? Math.Sin(p / .4 * Math.PI / 2) : Math.Pow(1 - (p - .4) / .6, 1.5); at.Y = (first ? 26 : 13) + run * (first ? 26 : 13) * level + (1 - level) * 5; at.X = Math.Sin(t * .5 + q.Item3) * 3 * level; if (first) { far = Math.Max(at.Y, far - dt * 3.2); wt.Y = far + 3; } }); }
    }

    // ---- fire: tongues that lick up and thin out, sparks, and embers that breathe ----
    void Fire()
    {
        Back(Color.FromRgb(0x2A, 0x12, 0x10), Color.FromRgb(0x12, 0x08, 0x08), 90); var glow = Dot(50, 56, 120, 86, Glow(0xB0FF7A2A)); scene.Children.Add(glow); foreach (var p in new[] { new[] { 27.0, 57, 50, 9, -7 }, new[] { 30.0, 58, 46, 9, 8 } }) { var log = new Rectangle { Width = p[2], Height = p[3], RadiusX = 4.5, RadiusY = 4.5, Fill = Mat.Down(Color.FromRgb(0x6A, 0x3C, 0x22), Color.FromRgb(0x2A, 0x16, 0x0E)), RenderTransform = new RotateTransform(p[4], p[2] / 2, 4) }; Canvas.SetLeft(log, p[0]); Canvas.SetTop(log, p[1]); scene.Children.Add(log); }
        var tone = new[] { 0xE0E8481Cu, 0xE0FF7A1Eu, 0xF0FFB02Eu, 0xF5FFE27Au }; var r = new Random(6); for (int i = 0; i < 11; i++) { int k = i < 4 ? 0 : i < 7 ? 1 : i < 10 ? 2 : 3; double big = 1 - k * .2, x = 50 + (i % 4 - 1.5) * (k == 0 ? 10 : k == 1 ? 8 : 6) + r.NextDouble() * 3, ph = r.NextDouble() * 6; var z = new ScaleTransform(1, 1); var sk = new SkewTransform(); var f = new Path { Data = Geometry.Parse("M0 0 C-9 -4 -9 -16 -3 -24 C-2 -30 1 -34 1 -42 C6 -33 10 -24 8 -13 C8 -6 5 -1 0 0 Z"), Fill = Mat.S(((SolidColorBrush)UI.B(tone[k])).Color), RenderTransform = new TransformGroup { Children = { z, sk, new TranslateTransform(x, 60) } } }; scene.Children.Add(f); moves.Add(dt => { double q = Math.Sin(t * 5.3 + ph) * .5 + Math.Sin(t * 8.7 + ph * 2) * .3 + Math.Sin(t * 13 + ph) * .2; z.ScaleY = big * (.35 + level * (.72 + .3 * q)); z.ScaleX = big * (.8 + .16 * Math.Sin(t * 6.1 + ph)); sk.AngleX = 7 * level * Math.Sin(t * 3.1 + ph); f.Opacity = .25 + .75 * level; }); }
        moves.Add(dt => glow.Opacity = .35 + level * (.5 + .12 * Math.Sin(t * 7) + .08 * Math.Sin(t * 11.3))); for (int i = 0; i < 6; i++) { double ph = i / 6.0, x0 = 38 + i * 5; var at = new TranslateTransform(); var s = new Ellipse { Width = 1.7, Height = 1.7, Fill = Mat.S(Color.FromRgb(0xFF, 0xD0, 0x7A)), RenderTransform = at }; scene.Children.Add(s); moves.Add(dt => { double p = (t * .42 + ph) % 1; at.X = x0 + Math.Sin(p * 9 + ph * 20) * 5; at.Y = 46 - p * 48; s.Opacity = level * (1 - p); }); }
    }

    // ---- summer night: moon, stars, dark grass and fireflies that come and go ----
    void Night()
    {
        Back(Color.FromRgb(0x14, 0x1E, 0x46), Color.FromRgb(0x2E, 0x3F, 0x6E), 90); var r = new Random(9); for (int i = 0; i < 26; i++) { double s = .5 + r.NextDouble() * .9, ph = r.NextDouble() * 6; var d = Dot(r.NextDouble() * W, r.NextDouble() * 38, s, s, Mat.S(Color.FromArgb(0xD0, 255, 255, 255))); scene.Children.Add(d); if (i % 3 == 0) moves.Add(dt => d.Opacity = .55 + .45 * Math.Sin(t * 1.7 + ph) * level); }
        scene.Children.Add(Dot(76, 17, 40, 40, Glow(0x60DDE6FF))); scene.Children.Add(Dot(76, 17, 13, 13, Mat.S(Color.FromRgb(0xF2, 0xF4, 0xFF)))); scene.Children.Add(Dot(80, 14.5, 11, 11, Mat.S(Color.FromRgb(0x1A, 0x25, 0x4E))));
        var hill = Geometry.Parse("M0 66 L0 50 Q26 40 52 49 T100 46 L100 66 Z"); scene.Children.Add(new Path { Data = hill, Fill = Mat.S(Color.FromRgb(0x0E, 0x18, 0x2E)) }); for (int i = 0; i < 22; i++) { double x = i * 4.7 + r.NextDouble() * 3, h = 9 + r.NextDouble() * 11, ph = r.NextDouble() * 6; var lean = new SkewTransform(); var b = new Path { Data = Geometry.Parse("M-1 0 Q-.4 -.6 0 -1 Q.6 -.5 1 0 Z"), Fill = Mat.S(Color.FromRgb(0x08, 0x10, 0x20)), RenderTransform = new TransformGroup { Children = { new ScaleTransform(1.1, h), lean, new TranslateTransform(x, 67) } } }; scene.Children.Add(b); moves.Add(dt => lean.AngleX = level * 9 * Math.Sin(t * 1.1 + x * .08 + ph * .2)); }
        for (int i = 0; i < 7; i++) { double ph = r.NextDouble() * 9, x0 = 10 + i * 13, y0 = 36 + r.NextDouble() * 18; var at = new TranslateTransform(); var f = new Canvas { RenderTransform = at }; f.Children.Add(Dot(0, 0, 12, 12, Glow(0x90D8FF6A))); f.Children.Add(Dot(0, 0, 2.2, 2.2, Mat.S(Color.FromRgb(0xF4, 0xFF, 0xB8)))); scene.Children.Add(f); moves.Add(dt => { at.X = x0 + Math.Sin(t * .6 + ph) * 9; at.Y = y0 + Math.Sin(t * .9 + ph * 1.7) * 6; f.Opacity = (.12 + .88 * level) * Math.Pow(Math.Max(0, Math.Sin(t * 1.3 + ph)), 2); }); }
    }

    // the moments of the first three, for --render
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6 };
        for (int i = 0; i < 3; i++) foreach (double at in new[] { 0, .3, .8, 2, 3.2, 3.6 })
        {
            var s = new SoundTile(Sounds.Ids[i], Sounds.Names[i], () => { }); s.on = at > 0; for (double x = 0; x < at; x += .02) { if (x >= 3) s.on = false; s.Step(.02); }
            all.Children.Add(new Border { Background = UI.B(0xFF303136), CornerRadius = new CornerRadius(20), Margin = new Thickness(3), Padding = new Thickness(14), Child = new StackPanel { Children = { UI.Text(at == 0 ? "quiet" : at > 3 ? "off for " + (at - 3).ToString("0.0", CultureInfo.InvariantCulture) + " s" : at.ToString("0.0", CultureInfo.InvariantCulture) + " s", 10.5, UI.Grey, FontWeights.Normal), new Border { Height = 8 }, s } } });
        }
        return new Window { Content = all };
    }
}
