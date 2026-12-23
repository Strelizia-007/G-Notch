using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// The typing language on a key: the letters turn over on a drum, the new ones click in and press the key down.
class LanguageKey : OsdAct
{
    const double W = 46, H = 25, R = 13; readonly ScaleTransform os = new ScaleTransform(), ns = new ScaleTransform(), all = new ScaleTransform(); readonly TranslateTransform ot = new TranslateTransform(), nt = new TranslateTransform(), sink = new TranslateTransform(), wt = new TranslateTransform(), sweep = new TranslateTransform(); readonly TextBlock was, now, name; readonly SpringRun run; readonly Border shadow; double t = 9, a = 1, va, down, vd, wx, wv, open = 1, vo; bool leaving, clicked;
    public LanguageKey(string before, string code, string says)
    {
        run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); IsHitTestVisible = false; var key = new Grid { Width = W, Height = H + 5, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5), RenderTransform = all }; var c = UI.Accent.Color; var ink = UI.OnAccent; var side = Mat.Mix(c, Colors.Black, .45); side.A = 255;
        shadow = new Border { Margin = new Thickness(-1, 5, -1, -2), CornerRadius = new CornerRadius(8), Background = UI.B(0x55000000) }; key.Children.Add(shadow); key.Children.Add(new Border { Margin = new Thickness(0, 2, 0, 0), CornerRadius = new CornerRadius(7.5), Background = Mat.Down(Mat.Mix(side, Colors.White, .1), Mat.Mix(side, Colors.Black, .25)) });
        var face = new Grid { Height = H, VerticalAlignment = VerticalAlignment.Top, RenderTransform = sink, Clip = Mat.F(new RectangleGeometry(new Rect(0, 0, W, H), 7, 7)) }; face.Children.Add(new Border { Background = Mat.Down(Mat.Mix(c, Colors.White, .2), Mat.Mix(c, Colors.Black, .1)) });
        Func<string, ScaleTransform, TranslateTransform, TextBlock> letters = (s, k, m) => { var x = UI.Text(s, 12.5, ink, FontWeights.Bold); x.TextTrimming = TextTrimming.None; x.HorizontalAlignment = HorizontalAlignment.Center; x.RenderTransformOrigin = new Point(.5, .5); x.RenderTransform = new TransformGroup { Children = { k, m } }; face.Children.Add(x); return x; }; was = letters(before ?? "", os, ot); now = letters(code, ns, nt);
        // the drum is round: dark towards its edges, a light line across it
        face.Children.Add(new Border { Background = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x5C, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), .3), new GradientStop(Color.FromArgb(0, 0, 0, 0), .72), new GradientStop(Color.FromArgb(0x58, 0, 0, 0), 1) }, 90)) });
        face.Children.Add(new Border { Width = 22, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TransformGroup { Children = { new SkewTransform(-18, 0), sweep } }, Background = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x96, 255, 255, 255), .5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, 0)) });
        face.Children.Add(new Border { CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1), BorderBrush = Mat.Down(Color.FromArgb(0xB4, 255, 255, 255), Color.FromArgb(0x20, 255, 255, 255)) }); key.Children.Add(face);
        name = UI.Text(says, 13, UI.White, FontWeights.SemiBold); name.MaxWidth = 340; name.Margin = new Thickness(11, 0, 0, 1); name.RenderTransform = wt; Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { key, name } }); if (string.IsNullOrEmpty(before)) was.Visibility = Visibility.Hidden; Pose();
    }
    public override double Wide { get { name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return W + name.DesiredSize.Width + 30; } }
    public override double Tall { get { return 40; } }
    void Begin() { t = a = va = vd = wv = 0; down = 0; wx = 9; clicked = false; Pose(); }
    public override void Go() { if (!Motions.Full) return; Begin(); run.Go(); }
    public override void Gather() { if (leaving) return; leaving = true; run.Go(); }
    internal bool Step(double time)
    {
        for (; time > 0; time -= .004)
        {
            double dt = Math.Min(.004, time); t += dt; if (t > .1) Notch.Step(ref a, ref va, 1, dt, 300, 21); if (!clicked && a > .86) { clicked = true; vd += 30; } Notch.Step(ref down, ref vd, 0, dt, 700, 21); Notch.Step(ref wx, ref wv, 0, dt, 260, 21); Notch.Step(ref open, ref vo, leaving ? 0 : 1, dt, 360, 38);
        }
        bool more = t < .95 || leaving && open > .01; if (!more && !leaving) { a = 1; down = wx = 0; } Pose(); return more;
    }
    void Pose()
    {
        double o = Mat.In(open); Action<double, ScaleTransform, TranslateTransform, TextBlock> turn = (q, s, m, x) => { double r = q * Math.PI / 2; s.ScaleY = Math.Max(.02, Math.Cos(r)); m.Y = R * Math.Sin(r) - .5; x.Opacity = Math.Abs(q) >= 1 ? 0 : Math.Min(1, Math.Cos(r) * 1.6); }; turn(-a, os, ot, was); turn(1 - a, ns, nt, now);
        sink.Y = Math.Max(-.5, down * 2.6); shadow.Opacity = 1 - .35 * Mat.In(down); all.ScaleX = all.ScaleY = .6 + .4 * o; wt.X = wx - 10 * (1 - o); name.Opacity = o * Mat.In(.4 + t / .1); sweep.X = -34 + 116 * Mat.Ease(.32, .82, t); Opacity = Math.Min(1, o * 1.4);
    }
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (double at in new[] { .04, .15, .19, .24, .3, .45, .9, 1.06 }) { var d = new LanguageKey("ENG", "MAL", "Malayalam (India)"); d.Begin(); d.run.Stop(); for (double x = 0; x < at; x += .004) { if (x >= 1) d.leaving = true; d.Step(.004); } g.Children.Add(Polished.Pill(d, d.Wide, d.Tall)); } return new Window { Content = g };
    }
}

// A nearly empty cell of glass: what is left in it sinks, sloshes and comes to rest, and glows twice.
class LowCell : Canvas
{
    const double W = 25, H = 38, Top = 4; readonly double left; readonly SpringRun run; readonly TranslateTransform a = new TranslateTransform(), b = new TranslateTransform(); readonly ScaleTransform sa = new ScaleTransform(), sb = new ScaleTransform(); readonly Rectangle glow; readonly RotateTransform tip = new RotateTransform(); double t = 9, y, v; bool played;
    public LowCell(int percent)
    {
        left = Math.Max(.05, Math.Min(1, percent / 100.0)); Width = W + 7; Height = H + 1; IsHitTestVisible = false; run = new SpringRun(Step); var c = percent <= 10 ? Color.FromRgb(0xFF, 0x4D, 0x42) : Color.FromRgb(0xFF, 0xA2, 0x2E); var all = new Canvas { RenderTransform = tip }; tip.CenterX = W / 2; tip.CenterY = H; SetLeft(all, 3); Children.Add(all);
        glow = new Rectangle { Width = W + 22, Height = H + 14, Fill = Mat.F(new RadialGradientBrush(Mat.A(c, .55), Mat.A(c, 0)) { GradientOrigin = new Point(.5, .72), Center = new Point(.5, .72) }) }; SetLeft(glow, -11); SetTop(glow, 0); all.Children.Add(glow);
        var cap = new Border { Width = 10, Height = 6, CornerRadius = new CornerRadius(2.5, 2.5, 0, 0), Background = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0x70, 0x72, 0x7A), 0), new GradientStop(Color.FromRgb(0xE4, 0xE6, 0xEA), .4), new GradientStop(Color.FromRgb(0x5A, 0x5C, 0x64), 1) }, 0)) }; SetLeft(cap, (W - 10) / 2); all.Children.Add(cap);
        double ih = H - Top; var body = new Canvas { Width = W, Height = ih, Clip = Mat.F(new RectangleGeometry(new Rect(1, 1, W - 2, ih - 2), 6, 6)) }; SetTop(body, Top); all.Children.Add(body); body.Children.Add(new Rectangle { Width = W, Height = ih, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0x1C, 0x1D, 0x22), 0), new GradientStop(Color.FromRgb(0x44, 0x46, 0x4F), .3), new GradientStop(Color.FromRgb(0x22, 0x23, 0x29), 1) }, 0)) });
        var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(0, 60), true, true); for (double k = 0; k <= 100; k += 2) x.LineTo(new Point(k, -Math.Sin(k / 25 * 2 * Math.PI) * 3), false, true); x.LineTo(new Point(100, 60), false, false); } g.Freeze();
        body.Children.Add(new Path { Data = g, Fill = Mat.S(Mat.Mix(c, Colors.Black, .38)), RenderTransform = new TransformGroup { Children = { sb, b } } }); body.Children.Add(new Path { Data = g, Fill = Mat.F(new LinearGradientBrush(Mat.Mix(c, Colors.White, .35), Mat.Mix(c, Colors.Black, .14), 90) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, -3), EndPoint = new Point(0, 12) }), RenderTransform = new TransformGroup { Children = { sa, a } } });
        var shine = new Rectangle { Width = 3.2, Height = ih - 9, RadiusX = 1.6, RadiusY = 1.6, Fill = Mat.Down(Color.FromArgb(0xB4, 255, 255, 255), Color.FromArgb(0x24, 255, 255, 255)) }; SetLeft(shine, 4.2); SetTop(shine, Top + 4.5); all.Children.Add(shine);
        var edge = new Rectangle { Width = W, Height = ih, RadiusX = 7, RadiusY = 7, StrokeThickness = 1.3, Stroke = Mat.Down(Color.FromArgb(0xE0, 255, 255, 255), Color.FromArgb(0x60, 255, 255, 255)) }; SetTop(edge, Top); all.Children.Add(edge);
        y = left; Loaded += (s, e) => { if (!played && Motions.Full) { played = true; Begin(); run.Go(); } }; Unloaded += (s, e) => run.Stop(); Pose();
    }
    void Begin() { t = 0; y = Math.Min(1, left + .5); v = 0; Pose(); }
    internal bool Step(double time) { for (; time > 0; time -= .005) { double dt = Math.Min(.005, time); t += dt; if (t > .22) Notch.Step(ref y, ref v, left, dt, 46, 7.6); } bool more = t < 2.6; if (!more) { y = left; v = 0; } Pose(); return more; }
    void Pose()
    {
        double ih = H - Top - 3, level = 1 + ih * (1 - Math.Max(.03, Math.Min(.96, y))), rough = t > 5 ? 0 : Math.Exp(-1.5 * Math.Max(0, t - .22)) * Mat.In(t / .3); a.Y = level + .6; b.Y = level - .5; sa.ScaleY = .16 + rough * .95; sb.ScaleY = .2 + rough * 1.1; double go = t > 5 ? 0 : 34 * (1 - Math.Exp(-1.1 * t)); a.X = -25 + go % 25; b.X = -12 - go * 1.3 % 25;
        glow.Opacity = .4 + (t > 5 ? 0 : .6 * Math.Max(0, Math.Sin((t - .9) * Math.PI / .55)) * (t > .9 && t < 2 ? 1 : 0)); tip.Angle = t > 5 ? 0 : 5 * Math.Sin(t * 13) * Math.Exp(-3.4 * t);
    }
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (double at in new[] { .05, .3, .45, .6, .8, 1.15, 1.5, 2.6 }) { var d = new LowCell(at > 1.4 ? 9 : 18) { played = true }; d.Begin(); for (double x = 0; x < at; x += .005) d.Step(.005); g.Children.Add(Polished.Pill(d, "MX Master 3 battery low", (at > 1.4 ? "9" : "18") + "% left")); } return new Window { Content = g };
    }
}
