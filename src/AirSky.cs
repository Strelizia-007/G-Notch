using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// The air as you would see it from a window: bad air swallows the far town first, then the hills; the stronger the UV, the higher and fiercer the sun.
class AirSky : Grid
{
    readonly double w, h, uv, bad; readonly bool night; readonly SpringRun run; double t = 9, y = 1, v, c = 1, vc; bool played;
    readonly TranslateTransform sun = new TranslateTransform(); readonly ScaleTransform corona = new ScaleTransform(); readonly RotateTransform rays = new RotateTransform(); readonly List<Tuple<FrameworkElement, TranslateTransform, double, double>> haze = new List<Tuple<FrameworkElement, TranslateTransform, double, double>>(); readonly double sunX, sunY; readonly FrameworkElement ball, shineAll; public Action<double> Along;   // Along: the scales beside it move with it

    // aqi, uv: NaN when nobody said
    public AirSky(double w, double h, double radius, double aqi, double uv, DateTime now)
    {
        this.w = w; this.h = h; this.uv = double.IsNaN(uv) ? 2 : uv; bad = double.IsNaN(aqi) ? .06 : Mat.In((aqi - 20) / 230); night = this.uv < .5 && (now.Hour < 7 || now.Hour >= 18); Width = w; Height = h; IsHitTestVisible = false; run = new SpringRun(Step); double q = Math.Pow(bad, .8), k = h / 64;
        var smog = night ? Color.FromRgb(0x5A, 0x50, 0x48) : Color.FromRgb(0xC9, 0xAE, 0x82); var up = night ? Color.FromRgb(0x0E, 0x16, 0x30) : Mat.Mix(Color.FromRgb(0x2F, 0x78, 0xC8), Color.FromRgb(0x93, 0x7E, 0x62), q); var low = night ? Mat.Mix(Color.FromRgb(0x34, 0x47, 0x72), smog, q * .8) : Mat.Mix(Color.FromRgb(0xC4, 0xE4, 0xF7), Color.FromRgb(0xDD, 0xC2, 0x94), q);
        var pic = new Canvas { Width = w, Height = h, Clip = Mat.F(new RectangleGeometry(new Rect(0, 0, w, h), radius, radius)) }; Children.Add(pic); pic.Children.Add(new Rectangle { Width = w, Height = h, Fill = Mat.Down(up, low) });
        if (night) { var r = new Random(3); for (int i = 0; i < 16; i++) { var s = new Ellipse { Width = .8 + r.NextDouble(), Fill = Brushes.White, Opacity = (.35 + .6 * r.NextDouble()) * (1 - q) }; s.Height = s.Width; Canvas.SetLeft(s, r.NextDouble() * w); Canvas.SetTop(s, r.NextDouble() * h * .5); pic.Children.Add(s); } }
        // the sun: white-hot in the middle, a warmer ring and longer rays the more UV there is
        double strong = Mat.In(this.uv / 11); sunX = w > 90 ? w * .7 : w * .5; sunY = night ? h * .3 : h * (.58 - .34 * Mat.In(this.uv / 8)); var warm = this.uv < 3 ? Color.FromRgb(0xFF, 0xE9, 0xA8) : this.uv < 6 ? Color.FromRgb(0xFF, 0xD2, 0x5E) : this.uv < 8 ? Color.FromRgb(0xFF, 0xA8, 0x3C) : this.uv < 11 ? Color.FromRgb(0xFF, 0x74, 0x32) : Color.FromRgb(0xE8, 0x5A, 0xC8); if (night) warm = Color.FromRgb(0xDC, 0xE4, 0xF4);
        double R = (night ? 6 : 7 + 1.6 * strong) * k, far = (night ? 15 : 15 + 21 * strong) * k; var all = new Canvas { RenderTransform = sun }; shineAll = all; var light = new Canvas { RenderTransform = corona, Opacity = 1 - .5 * q }; all.Children.Add(light);
        light.Children.Add(At(new Ellipse { Width = 2 * far, Height = 2 * far, Fill = Mat.F(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Mat.A(warm, .85), .18), new GradientStop(Mat.A(warm, .34), .5), new GradientStop(Mat.A(warm, 0), 1) })) }, -far, -far));
        if (!night && this.uv >= 2.5)
        {
            var g = new StreamGeometry(); int n = 14; using (var s = g.Open()) for (int i = 0; i < n; i++) { double a = i * 2 * Math.PI / n, len = R + (3.4 + 9 * strong) * k * (i % 2 == 0 ? 1 : .66), half = .1; s.BeginFigure(new Point(Math.Cos(a - half) * R * 1.12, Math.Sin(a - half) * R * 1.12), true, true); s.LineTo(new Point(Math.Cos(a) * len, Math.Sin(a) * len), false, false); s.LineTo(new Point(Math.Cos(a + half) * R * 1.12, Math.Sin(a + half) * R * 1.12), false, false); } g.Freeze();
            light.Children.Add(new Path { Data = g, Fill = Mat.F(new RadialGradientBrush(Mat.A(Mat.Mix(warm, Colors.White, .5), .95), Mat.A(warm, .1)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(), GradientOrigin = new Point(), RadiusX = far, RadiusY = far }), RenderTransform = rays });
        }
        ball = new Ellipse { Width = 2 * R, Height = 2 * R, Fill = Mat.F(new RadialGradientBrush(new GradientStopCollection { new GradientStop(night ? Color.FromRgb(0xF6, 0xF8, 0xFF) : Colors.White, 0), new GradientStop(Mat.Mix(warm, Colors.White, .72), .6), new GradientStop(Mat.Mix(warm, Colors.White, .22), 1) })) }; all.Children.Add(At(ball, -R, -R)); Canvas.SetLeft(all, sunX); pic.Children.Add(all);
        // back to front: the town, hills, the slope with trees, and smog between them
        var ink = night ? Color.FromRgb(0x0C, 0x14, 0x22) : Color.FromRgb(0x2C, 0x5A, 0x4C); Func<double, double, Color> tone = (away, thick) => Mat.Mix(Mat.Mix(ink, low, away), smog, q * thick);
        Smog(pic, q * .55, h * .3, h * .5, smog, -34, 0); if (w > 90) pic.Children.Add(new Path { Data = Town(w, h, k), Fill = Mat.Down(tone(.62, .5), tone(.76, .6)), Opacity = 1 - .8 * q }); Smog(pic, q * .95, h * .36, h * .52, smog, 46, 1);
        pic.Children.Add(new Path { Data = Hill(w, h, h * .72, h * .09, 1.4, .4), Fill = Mat.Down(tone(.38, .6), tone(.5, .7)), Opacity = 1 - .35 * q }); Smog(pic, q * .75, h * .54, h * .46, smog, -58, 2);
        pic.Children.Add(new Path { Data = Hill(w, h, h * .86, h * .08, 1.05, 2.6), Fill = Mat.Down(tone(.1, .38), tone(0, .25)) }); pic.Children.Add(new Path { Data = Trees(w, h, k), Fill = Mat.S(tone(.02, .32)) }); Smog(pic, q * .4, h * .7, h * .42, smog, 40, 3);
        // the pane
        pic.Children.Add(new Rectangle { Width = w, Height = h * .42, Fill = Mat.Down(Color.FromArgb(0x32, 255, 255, 255), Color.FromArgb(0x04, 255, 255, 255)) }); Children.Add(new Border { CornerRadius = new CornerRadius(radius), BorderThickness = new Thickness(1), BorderBrush = Mat.Down(Color.FromArgb(0x96, 255, 255, 255), Color.FromArgb(0x20, 255, 255, 255)) });
        Loaded += (s, e) => { if (!played && Motions.Full) { played = true; Begin(); run.Go(); } }; Unloaded += (s, e) => run.Stop(); Pose();
    }
    static FrameworkElement At(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); return e; }
    void Smog(Canvas on, double much, double top, double tall, Color c, double from, int i)
    {
        if (much < .03) return; var at = new TranslateTransform(); var g = new Canvas { RenderTransform = at }; g.Children.Add(At(new Rectangle { Width = w * 2, Height = tall, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Mat.A(c, 0), 0), new GradientStop(Mat.A(c, .8), .5), new GradientStop(Mat.A(c, .55), 1) }, 90)) }, -w * .5, top));
        var pale = Mat.Mix(c, Colors.White, .22); for (int n = 0; n < 4; n++) g.Children.Add(At(new Ellipse { Width = w * (.5 + .13 * (n + i & 1)), Height = tall * .55, Fill = Mat.F(new RadialGradientBrush(Mat.A(pale, .55), Mat.A(pale, 0))) }, -w * .35 + n * w * .38, top + tall * (.06 + .13 * ((n + i) % 3)))); on.Children.Add(g); haze.Add(Tuple.Create((FrameworkElement)g, at, from, much));
    }
    static Geometry Town(double w, double h, double k)
    {
        var g = new GeometryGroup { FillRule = FillRule.Nonzero }; var r = new Random(8); for (double x = -2; x < w;) { double b = (4 + r.Next(6)) * k, tall = (6 + r.NextDouble() * 9 + (Math.Abs(x - w * .3) < w * .14 ? 9 : 0)) * k; g.Children.Add(new RectangleGeometry(new Rect(x, h * .68 - tall, b, tall + h * .2))); if (tall > 19 * k) g.Children.Add(new RectangleGeometry(new Rect(x + b / 2 - .4 * k, h * .68 - tall - 5 * k, .8 * k, 6 * k))); x += b + r.Next(3) * k; } g.Freeze(); return g;
    }
    static Geometry Hill(double w, double h, double y, double high, double waves, double shift) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(0, h), true, true); for (double x = 0; x <= w; x += 3) c.LineTo(new Point(x, Y(x, w, y, high, waves, shift)), false, true); c.LineTo(new Point(w, Y(w, w, y, high, waves, shift)), false, true); c.LineTo(new Point(w, h), false, false); } g.Freeze(); return g; }
    static double Y(double x, double w, double y, double high, double waves, double shift) { double a = x / w * waves * 2 * Math.PI + shift; return y - high * (.7 * Math.Sin(a) + .3 * Math.Sin(a * 2.3 + 1)); }
    static Geometry Trees(double w, double h, double k)
    {
        var g = new StreamGeometry(); var r = new Random(6); using (var c = g.Open()) for (int i = 0; i < Math.Max(5, w / 13); i++) { double x = r.NextDouble() * w, b = Y(x, w, h * .86, h * .08, 1.05, 2.6) + 2 * k, s = (.75 + r.NextDouble() * .6) * k; for (int n = 0; n < 2; n++) { c.BeginFigure(new Point(x - (3 - n * .7) * s, b - n * 3.4 * s), true, true); c.LineTo(new Point(x, b - (7 + n * 3.4) * s), false, false); c.LineTo(new Point(x + (3 - n * .7) * s, b - n * 3.4 * s), false, false); } } g.FillRule = FillRule.Nonzero; g.Freeze(); return g;
    }

    // ---- it opens: the sun comes up over the town and its light spreads, then the smog rolls in as thick as it is ----
    void Begin() { t = 0; y = c = v = vc = 0; Pose(); }
    internal bool Step(double time)
    {
        for (; time > 0; time -= .005) { double dt = Math.Min(.005, time); t += dt; if (t > .12) Notch.Step(ref y, ref v, 1, dt, 74, 12); if (t > .34) Notch.Step(ref c, ref vc, 1, dt, 90, 10.5); }
        bool more = t < 1.7; if (!more) { y = c = 1; v = vc = 0; } Pose(); return more;
    }
    void Pose()
    {
        sun.Y = sunY + (h * .95 - sunY) * (1 - y); corona.ScaleX = corona.ScaleY = Math.Max(.2, .35 + .65 * c); rays.Angle = -50 * Math.Exp(-3 * t); double s = 1 - Math.Exp(-3.1 * Math.Max(0, t - .25)); foreach (var f in haze) { f.Item2.X = f.Item3 * (1 - s) * w / 120; f.Item1.Opacity = f.Item4 * (t > 1.6 ? 1 : Mat.In(s * 1.03)); } if (Along != null) Along(Math.Max(0, y));
    }
    internal void Run(double at) { played = true; Begin(); for (double x = 0; x < at; x += .005) Step(.005); }

    // ---- for the forecast: the picture, and both values on their own scale below it ----
    static readonly uint[] AqiTones = { 0xFF4FC47F, 0xFFF1CD4B, 0xFFF39A42, 0xFFE85D50, 0xFFA565C2, 0xFF9A4860 }, UvTones = { 0xFF4FC47F, 0xFFF1CD4B, 0xFFF39A42, 0xFFE85D50, 0xFFB267D6 };
    internal static double Part(double v, params double[] stops) { for (int i = 1; i < stops.Length; i++) if (v <= stops[i]) return Mat.In((i - 1 + (v - stops[i - 1]) / (stops[i] - stops[i - 1])) / (stops.Length - 1)); return 1; }   // every step of the scale is as wide as the others
    static FrameworkElement Scale(string name, double value, string word, double part, uint[] tones, double wide, ref Action<double> move)
    {
        var p = new StackPanel { Width = wide }; p.Children.Add(UI.Text(name, 11, UI.Grey, FontWeights.Normal)); var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) }; line.Children.Add(UI.Text(value.ToString("0"), 20, UI.White, FontWeights.SemiBold)); var says = UI.Text(word, 11, UI.White, FontWeights.Normal); says.VerticalAlignment = VerticalAlignment.Bottom; says.Margin = new Thickness(6, 0, 0, 3); says.MaxWidth = wide - 7 - 11.6 * value.ToString("0").Length; line.Children.Add(says); p.Children.Add(line);
        var stops = new GradientStopCollection(); for (int i = 0; i < tones.Length; i++) stops.Add(new GradientStop(((SolidColorBrush)UI.B(tones[i])).Color, (i + .5) / tones.Length)); var tone = ((SolidColorBrush)UI.B(tones[Math.Min(tones.Length - 1, (int)(part * tones.Length))])).Color; const double D = 11; var at = new TranslateTransform();
        var bead = new Grid { Width = D, Height = D, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = at, Children = { new Ellipse { Margin = new Thickness(-1, 0, -1, -2), Fill = UI.B(0x46000000) }, new Ellipse { Fill = Mat.F(new RadialGradientBrush(Colors.White, Color.FromRgb(0xD8, 0xDA, 0xE0)) { GradientOrigin = new Point(.36, .25) }) }, new Ellipse { Margin = new Thickness(2.8), Fill = Mat.S(tone) } } };
        p.Children.Add(new Grid { Height = D + 2, Children = { new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = Mat.F(new LinearGradientBrush(stops, 0)) }, new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = Mat.Down(Color.FromArgb(0x50, 255, 255, 255), Color.FromArgb(0x38, 0, 0, 0)) }, bead } }); move += y => at.X = (wide - D) * Math.Min(1, part * y); return p;
    }
    public static FrameworkElement Card(double wide, double aqi, double uv, DateTime now) { AirSky sky; return Card(wide, aqi, uv, now, out sky); }
    internal static FrameworkElement Card(double wide, double aqi, double uv, DateTime now, out AirSky sky)
    {
        sky = new AirSky(wide, 58, 13, aqi, uv, now) { HorizontalAlignment = HorizontalAlignment.Left }; var p = new StackPanel { Children = { sky } }; var row = new DockPanel { LastChildFill = false, Width = wide, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 9, 0, 0) }; p.Children.Add(row); Action<double> move = null; bool both = !double.IsNaN(aqi) && !double.IsNaN(uv); double air = both ? wide * .57 : wide, light = both ? wide * .38 : wide;   // "Very unhealthy" is the longest word
        if (!double.IsNaN(aqi)) row.Children.Add(Scale("Air quality", Air.Whole(aqi), Air.AqiSays(aqi), Part(aqi, 0, 50, 100, 150, 200, 300, 500), AqiTones, air, ref move)); if (!double.IsNaN(uv)) { var u = Scale("UV now", Air.Whole(uv), Air.UvSays(uv), Part(uv, 0, 2.5, 5.5, 7.5, 10.5, 14), UvTones, light, ref move); DockPanel.SetDock(u, System.Windows.Controls.Dock.Right); row.Children.Add(u); } sky.Along = move; if (move != null) move(1); return p;
    }
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5 }; var noon = DateTime.Today.AddHours(12); AirSky sky; Action<double, double, DateTime, double> add = (a, u, when, at) => { var card = Card(200, a, u, when, out sky); if (at < 5) sky.Run(at); g.Children.Add(new Border { Background = UI.B(0xFF45464B), CornerRadius = new CornerRadius(18), Padding = new Thickness(14), Margin = new Thickness(3), Child = card }); };
        foreach (double at in new[] { .1, .28, .45, .7, 1.7 }) add(168, 8.6, noon, at); foreach (var x in new[] { new[] { 18.0, 1 }, new[] { 42.0, 5 }, new[] { 95.0, 7 }, new[] { 290.0, 12 } }) add(x[0], x[1], noon, 9); add(60, 0, DateTime.Today.AddHours(22), 9); return new Window { Content = g };
    }
    internal static Window Cards_()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; Action<double, double, double> add = (a, u, at) => { var s = Air.Bad(a, u); var sky = new AirSky(46, 42, 11, a, u, DateTime.Today.AddHours(9)); if (at < 5) sky.Run(at); g.Children.Add(Polished.Pill(sky, s[0], s[1])); }; add(168, 2, .3); add(40, 9.2, .3); add(168, 2, .6); add(40, 9.2, .6); add(168, 2, 9); add(40, 9.2, 9); add(230, 9, 9); add(310, 11.4, 9); return new Window { Content = g };
    }
}
