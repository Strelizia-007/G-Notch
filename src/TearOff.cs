using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

// A tear-off calendar block with the days still to go. Its sheets bend up from the bottom edge, come off the binding and fall away, until the right number lies on top.
class TearOff : Grid
{
    class Sheet { public MeshGeometry3D Front = new MeshGeometry3D(), Back = new MeshGeometry3D(); public Brush[] Inks; public GeometryModel3D[] Models; public double Start; public readonly TranslateTransform3D At = new TranslateTransform3D(); public readonly AxisAngleRotation3D Turn = new AxisAngleRotation3D(new Vector3D(.25, 0, 1), 0); }
    const int Bends = 9; const double Takes = .5; readonly double w, top, tall; readonly int days; readonly List<Sheet> sheets = new List<Sheet>(); Viewport3D view; readonly SpringRun run; double t, sink, vs; readonly TranslateTransform press = new TranslateTransform(); readonly double room;
    readonly FrameworkElement last;   // the sheet that stays
    public double Wide { get { return w; } } public double Tall_ { get { return top + tall; } }

    // days: still to go, below 0: gone by
    public TearOff(double w, int days)
    {
        this.w = w; this.days = days; top = Math.Round(w * .19); tall = Math.Round(w * .86); room = w * .62; Width = w; Height = top + tall + 3; HorizontalAlignment = HorizontalAlignment.Left; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); RenderTransform = press;
        double r = w * .1; var sh = Mat.Shadow(w, top + tall, r, w * .08, .42); sh.RenderTransform = new TranslateTransform(0, w * .045); Children.Add(sh); sh.HorizontalAlignment = HorizontalAlignment.Left; sh.VerticalAlignment = VerticalAlignment.Top;
        // the sheets still to come, seen at their lower edge
        for (int i = 2; i >= 1; i--) Children.Add(new Border { Height = tall, Margin = new Thickness(i * .9, top + i * 1.5, i * .9, 0), VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(0, 0, r * .8, r * .8), Background = Mat.S(Mat.Mix(Mat.Dim, Colors.Black, .1 + .1 * i)) });
        last = Leaf(days, days < 0 ? .12 : 0); last.Width = w; last.Height = tall; last.Margin = new Thickness(0, top, 0, 0); last.VerticalAlignment = VerticalAlignment.Top; Children.Add(last); Children.Add(Binding());
    }
    // the bound edge: coloured linen with two metal eyes
    FrameworkElement Binding()
    {
        var c = days < 0 ? Color.FromRgb(0x72, 0x72, 0x79) : Mat.Hue; double r = w * .1; var g = new Grid { Height = top, VerticalAlignment = VerticalAlignment.Top };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(r, r, 0, 0), Background = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Mat.Mix(c, Colors.White, .26), 0), new GradientStop(c, .45), new GradientStop(Mat.Mix(c, Colors.Black, .24), 1) }, 90)) }); g.Children.Add(new Border { CornerRadius = new CornerRadius(r, r, 0, 0), Background = Mat.Grain }); g.Children.Add(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Background = Mat.S(Color.FromArgb(0x50, 0, 0, 0)) });
        g.Children.Add(new Border { CornerRadius = new CornerRadius(r, r, 0, 0), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Mat.S(Color.FromArgb(0x80, 255, 255, 255)) }); double e = w * .085;
        foreach (double x in new[] { .25, .75 }) g.Children.Add(new Ellipse { Width = e, Height = e, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(w * x - e / 2, 0, 0, 0), Fill = Mat.S(Color.FromArgb(0xB4, 0x14, 0x12, 0x14)), Stroke = Mat.Down(Color.FromRgb(0x9A, 0x9A, 0xA2), Color.FromRgb(0xF4, 0xF4, 0xF6)), StrokeThickness = Math.Max(.8, w * .016) }); return g;
    }
    Border Leaf(int n, double shade)
    {
        double r = w * .1, size = w * (Math.Abs(n) < 100 ? .47 : Math.Abs(n) < 1000 ? .36 : .27); var ink = n < 0 ? Mat.InkSoft : Mat.Ink; UIElement on;
        if (n == 0) on = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Star(w * .4), Small("today") } };
        else { var big = Mat.Words(Math.Abs(n).ToString(CultureInfo.InvariantCulture), size, ink, FontWeights.SemiBold); big.TextWrapping = TextWrapping.NoWrap; big.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; big.LineHeight = size * 1.02; big.Margin = new Thickness(0, -w * .02, 0, 0); on = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { big, Small(n < 0 ? w > 60 ? n == -1 ? "day ago" : "days ago" : "ago" : n == 1 ? "day" : "days") } }; }
        var g = new Grid { Children = { new Border { CornerRadius = new CornerRadius(0, 0, r, r), Background = Mat.Down(Mat.Mix(Mat.Light, Colors.Black, shade), Mat.Mix(Mat.Dim, Colors.Black, shade)) }, new Border { CornerRadius = new CornerRadius(0, 0, r, r), Background = Mat.Grain }, new Border { Height = w * .07, VerticalAlignment = VerticalAlignment.Top, Background = Mat.Down(Color.FromArgb(0x30, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)) }, on } }; return new Border { Child = g };
    }
    TextBlock Small(string s) { var t = Mat.Words(s, Math.Max(8.5, w * .135), Mat.InkSoft, FontWeights.SemiBold); t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.LineHeight = Math.Max(9.5, w * .15); return t; }
    internal static FrameworkElement Star(double size)
    {
        var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < 10; i++) { double a = i * Math.PI / 5 - Math.PI / 2, r = i % 2 == 0 ? 1 : .52; var p = new Point(Math.Cos(a) * r, Math.Sin(a) * r); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true); } g.Freeze();
        var col = Color.FromRgb(0xF7, 0xB7, 0x2E); return new Path { Data = g, Width = size, Height = size, Stretch = Stretch.Uniform, Fill = Mat.Down(Mat.Mix(col, Colors.White, .4), Mat.Mix(col, Colors.Black, .08)), Stroke = Mat.S(Mat.Mix(col, Colors.Black, .1)), StrokeThickness = size * .1, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, size * .06) };
    }

    // ---- tearing ----
    // so many sheets lie on top at first and come off one after another, the last ones slower
    public void Play(int many, double wait)
    {
        if (!Motions.Full || many < 1) return; Clear(); view = new Viewport3D { Width = w + 2 * room, Height = top + tall + 2 * room, Margin = new Thickness(-room), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Camera = new PerspectiveCamera(new Point3D(0, 0, 9 * w), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 2 * Math.Atan((w / 2 + room) / (9 * w)) * 180 / Math.PI) };
        var all = new Model3DGroup(); all.Children.Add(new AmbientLight(Color.FromRgb(0x8C, 0x8C, 0x90))); all.Children.Add(new DirectionalLight(Color.FromRgb(0x73, 0x73, 0x6F), new Vector3D(0, -.35, -1))); double k = Math.Max(1.25, Scr.K) * 1.5, at = wait;
        var blank = Mat.S(Color.FromRgb(0xEE, 0xEA, 0xE0));
        for (int i = 0; i < many; i++)   // the first to go lies on top
        {
            var s = new Sheet { Start = at }; at += .115 + .03 * i; var pic = new ImageBrush(Mat.Picture(Leaf(days + many - i, 0), w, tall, k)); s.Inks = new Brush[] { pic, blank.Clone() }; s.Models = new[] { new GeometryModel3D(s.Front, new DiffuseMaterial(s.Inks[0])), new GeometryModel3D(s.Back, new DiffuseMaterial(s.Inks[1])) };
            foreach (var m in new[] { s.Front, s.Back }) { for (int y = 0; y <= Bends; y++) for (int x = 0; x < 2; x++) m.TextureCoordinates.Add(new Point(x, (double)y / Bends)); for (int y = 0; y < Bends; y++) { int a = y * 2; foreach (int q in m == s.Front ? new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 } : new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }) m.TriangleIndices.Add(q); } }
            sheets.Add(s);
        }
        foreach (var s in Enumerable.Reverse(sheets)) { var g = new Model3DGroup { Transform = new Transform3DGroup { Children = { new RotateTransform3D(s.Turn, new Point3D(0, tall / 2, 0)), s.At } } }; g.Children.Add(s.Models[1]); g.Children.Add(s.Models[0]); all.Children.Add(g); }
        view.Children.Add(new ModelVisual3D { Content = all }); Children.Insert(Children.Count - 1, view); t = 0; Pose(); run.Go();
    }
    void Clear() { if (view != null) Children.Remove(view); view = null; sheets.Clear(); }
    internal bool Step(double time)
    {
        for (; time > 0; time -= .005) { double dt = Math.Min(.005, time), was = t; t += dt; foreach (var s in sheets) if (was < s.Start + Takes * .5 && t >= s.Start + Takes * .5) vs -= w * .42; Notch.Step(ref sink, ref vs, 0, dt, 620, 17); }   // the block jerks as a sheet comes off
        bool more = sheets.Count > 0 && t < sheets[sheets.Count - 1].Start + Takes || Math.Abs(sink) > .03 || Math.Abs(vs) > 1; if (!more) { sink = vs = 0; Clear(); } Pose(); return more;
    }
    void Pose()
    {
        press.Y = sink; if (view == null) return; double y0 = (tall - top) / 2;   // the hinge, from the middle of the picture, y up: the binding is above it
        for (int i = 0; i < sheets.Count; i++)
        {
            var s = sheets[i]; double p = Mat.In((t - s.Start) / Takes), pull = Mat.Ease(0, .52, p), off = Mat.In((p - .5) / .5); Bend(s, y0, pull, (sheets.Count - i) * .22);
            double side = i % 2 == 0 ? 1 : -.6; s.Turn.Angle = -side * (4 * pull + 58 * off * off + 14 * off); s.At.OffsetX = side * w * (.05 * pull + .5 * off); s.At.OffsetY = w * (.1 * pull + .3 * off - 1.15 * off * off); s.At.OffsetZ = w * .5 * off;
            double o = 1 - Mat.Ease(.72, 1, p); if (s.Inks[0].Opacity != o) foreach (var b in s.Inks) b.Opacity = o;
        }
    }
    // the sheet hangs from its upper edge and rolls up towards you, more the further down
    void Bend(Sheet s, double y0, double pull, double z0)
    {
        var p = new Point3DCollection(); var n = new Vector3DCollection(); var back = new Vector3DCollection(); double y = y0 - 0, z = z0 + 1, ds = tall / Bends;
        for (int i = 0; i <= Bends; i++)
        {
            double k = (double)i / Bends, a = pull * (.32 + 2.1 * k * k + .25 * k); var up = new Vector3D(0, Math.Sin(a), Math.Cos(a)); foreach (double x in new[] { -w / 2, w / 2 }) { p.Add(new Point3D(x, y, z)); n.Add(up); back.Add(-up); }
            y -= Math.Cos(a) * ds; z += Math.Sin(a) * ds;
        }
        s.Front.Positions = p; s.Front.Normals = n; s.Back.Positions = p.Clone(); s.Back.Normals = back;
    }
    internal void Run(double seconds) { run.Stop(); for (double x = 0; x < seconds; x += .005) Step(.005); }

    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 8 };
        foreach (double at in new[] { .1, .24, .32, .42, .55, .75, .9, 1.4 }) { var b = new TearOff(84, 12) { HorizontalAlignment = HorizontalAlignment.Center }; b.Play(4, .08); b.Run(at); all.Children.Add(new Border { Background = UI.B(0xFF303136), CornerRadius = new CornerRadius(18), Margin = new Thickness(3), Padding = new Thickness(0, 34, 0, 34), Child = b }); }
        return new Window { Content = all };
    }
}

// On the day itself: the last sheet comes off, a star lies under it, and paper bits fly over the notch once.
class DayParty : Canvas
{
    class Bit { public FrameworkElement View; public double X, Y, VX, VY, A, VA, F, VF; public readonly ScaleTransform S = new ScaleTransform(); public readonly RotateTransform R = new RotateTransform(); public readonly TranslateTransform T = new TranslateTransform(); }
    readonly TearOff block; readonly List<Bit> bits = new List<Bit>(); readonly SpringRun run; double t; const double Bang = .62, Life = 2.3;
    public DayParty(double size)
    {
        block = new TearOff(size, 0); Width = size; Height = block.Height; run = new SpringRun(Step); var r = new Random(11); var hue = Mat.Hue; var paint = new[] { hue, Color.FromRgb(0xF7, 0xB7, 0x2E), Color.FromRgb(0xF6, 0xF2, 0xE8), Mat.Mix(hue, Colors.White, .45), Color.FromRgb(0x5B, 0xB8, 0xC9) };
        for (int i = 0; i < 28; i++)
        {
            var b = new Bit { X = size * .5, Y = size * .5, VX = 130 + 560 * r.NextDouble() * (i % 6 == 0 ? -.3 : 1), VY = 25 - 95 * r.NextDouble(), A = r.Next(360), VA = (r.NextDouble() - .5) * 700, F = r.NextDouble() * 6, VF = 9 + 9 * r.NextDouble() }; var c = paint[i % 5]; b.View = i % 7 == 3 ? (FrameworkElement)new Path { Data = Geometry.Parse("M0 0 C4 1 1 5 5 5 C9 5 6 9 10 9"), Stroke = Mat.S(c), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } : new Border { Width = i % 3 == 0 ? 4 : 6.5, Height = i % 3 == 0 ? 4 : 3.6, CornerRadius = new CornerRadius(i % 3 == 0 ? 2 : .7), Background = Mat.Down(Mat.Mix(c, Colors.White, .18), Mat.Mix(c, Colors.Black, .14)) };
            b.View.Opacity = 0; b.View.RenderTransformOrigin = new Point(.5, .5); b.View.RenderTransform = new TransformGroup { Children = { b.S, b.R, b.T } }; b.View.IsHitTestVisible = false; bits.Add(b); Children.Add(b.View);
        }
        Children.Add(block); Loaded += (s, e) => Play(); Unloaded += (s, e) => run.Stop();
    }
    bool played;
    void Play() { if (played || !Motions.Full) return; played = true; block.Play(1, .32); t = 0; run.Go(); }
    internal bool Step(double time)
    {
        for (; time > 0; time -= .008) { double dt = Math.Min(.008, time); t += dt; if (t < Bang) continue; foreach (var b in bits) { double drag = Math.Exp(-1.9 * dt); b.VX *= drag; b.VY = b.VY * drag + 74 * dt; b.X += (b.VX + 14 * Math.Sin(b.F)) * dt; b.Y += b.VY * dt; b.A += b.VA * dt * .6; b.F += b.VF * dt; } }
        double o = Mat.In((t - Bang) / .05) * (1 - Mat.Ease(Life - .6, Life, t)); foreach (var b in bits) { b.T.X = b.X; b.T.Y = b.Y; b.R.Angle = b.A; b.S.ScaleY = .25 + .75 * Math.Abs(Math.Cos(b.F)); b.View.Opacity = o; } return t < Life;
    }
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (double at in new[] { .1, .48, .6, .74, .92, 1.2, 1.8, 2.5 })
        {
            var d = new DayParty(38); d.block.Play(1, .32); d.block.Run(at); d.run.Stop(); for (double x = 0; x < at; x += .008) d.Step(.008); d.played = true;
            all.Children.Add(Polished.Pill(d, "Today: Mia's birthday", "Wednesday, 23 December"));
        }
        return new Window { Content = all };
    }
}
