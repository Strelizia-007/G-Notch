using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// Something with a life of its own in the small notch, instead of a sign and a line.
abstract class OsdAct : Grid { public abstract double Wide { get; } public virtual double Tall { get { return 54; } } public abstract void Go(); public abstract void Gather(); }   // Gather: its time is over

partial class Notch
{
    OsdAct live;
    void HearActs() { Osd.Acted += ShowAct; Closed += (s, e) => Osd.Acted -= ShowAct; }
    void ShowAct(OsdAct a, int ms) { if (expanded || !Settings.Enabled) return; NoKeys(); NoAct(); deskOn = ballsOn = false; live = a; a.HorizontalAlignment = HorizontalAlignment.Center; osd.Children.Add(a); osdUntil = DateTime.Now.AddMilliseconds(ms); a.Go(); Recolor(a, fg, fg2, fgA, tileB); Layout(); }
    void NoAct() { if (live != null) osd.Children.Remove(live); live = null; }
}

// A glass tube with light in it. Each new value pushes the light forward: it swings a little past its place, and a brighter wave runs through what is full. Then it lies still.
class GlassTube : Grid
{
    readonly double w, h; readonly TranslateTransform fill = new TranslateTransform(), wave = new TranslateTransform(); readonly SpringRun run; readonly Grid light; readonly Rectangle glint; double x, v, goal, p = 1; bool known = true, right;
    public double Shown { get { return x; } }
    // colour: the notch's own accent brush, so the tube follows its surface
    public GlassTube(double w, double h, Brush colour)
    {
        this.w = w; this.h = h; Width = w; Height = h; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; double r = h / 2; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop();
        Children.Add(new Rectangle { RadiusX = r, RadiusY = r, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x66, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0x38, 0x80, 0x80, 0x88), .45), new GradientStop(Color.FromArgb(0x5C, 0xC8, 0xC8, 0xD0), 1) }, 90)) });
        const double In = 1.2; double ih = h - 2 * In, iw = w - 2 * In; light = new Grid { Width = iw, Height = ih, RenderTransform = fill }; light.Children.Add(new Rectangle { RadiusX = ih / 2, RadiusY = ih / 2, Fill = colour, OpacityMask = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x48, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0x96, 0, 0, 0), .6), new GradientStop(Colors.Black, 1) }, 0)) });   // like a comet: faint behind, full at the front
        // round like a rod: brighter along the upper third, darker below; and a hot front end
        light.Children.Add(new Rectangle { RadiusX = ih / 2, RadiusY = ih / 2, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x3C, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0x5A, 255, 255, 255), .34), new GradientStop(Color.FromArgb(0, 0, 0, 0), .58), new GradientStop(Color.FromArgb(0x96, 0, 0, 0), 1) }, 90)) });
        light.Children.Add(new Rectangle { Width = Math.Min(iw, h * 1.7), HorizontalAlignment = HorizontalAlignment.Right, RadiusX = ih / 2, RadiusY = ih / 2, Fill = Mat.F(new RadialGradientBrush(Color.FromArgb(0xF0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) { Center = new Point(.74, .5), GradientOrigin = new Point(.8, .45), RadiusX = .7, RadiusY = .8 }) });
        // its shine in the empty glass ahead
        light.Children.Add(new Rectangle { Width = h * 1.6, Margin = new Thickness(0, 0, -h * 1.5, 0), HorizontalAlignment = HorizontalAlignment.Right, Fill = colour, Opacity = .34, OpacityMask = Mat.F(new LinearGradientBrush(Colors.Black, Color.FromArgb(0, 0, 0, 0), 0)) });
        double dw = Math.Max(ih * 1.6, iw * .4); drop = new Rectangle { Width = dw, Height = ih, HorizontalAlignment = HorizontalAlignment.Left, Fill = colour, RenderTransform = swing, OpacityMask = Mat.F(new RadialGradientBrush(Colors.Black, Color.FromArgb(0, 0, 0, 0))) };
        double band = Math.Max(12, w * .4); glint = new Rectangle { Width = band, Height = ih, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = wave, Opacity = 0, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0xE6, 255, 255, 255), .6), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, 0)) };
        this.band = band; var inside = new Grid { Width = iw, Height = ih, Margin = new Thickness(In), Clip = Mat.F(new RectangleGeometry(new Rect(0, 0, iw, ih), ih / 2, ih / 2)) }; inside.Children.Add(light); inside.Children.Add(drop); var lit = new Grid { Width = iw, Height = ih, Children = { glint } }; light.Children.Add(lit); lit.Clip = Mat.F(new RectangleGeometry(new Rect(0, 0, iw, ih), ih / 2, ih / 2)); Children.Add(inside);
        Children.Add(new Rectangle { Height = Math.Max(1, h * .13), Margin = new Thickness(r * .8, h * .16, r * .8, 0), VerticalAlignment = VerticalAlignment.Top, RadiusX = 1, RadiusY = 1, Fill = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x30, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0xC0, 255, 255, 255), .25), new GradientStop(Color.FromArgb(0x50, 255, 255, 255), 1) }, 0)) });
        Children.Add(new Rectangle { RadiusX = r, RadiusY = r, StrokeThickness = .9, Stroke = Mat.Down(Color.FromArgb(0x80, 255, 255, 255), Color.FromArgb(0x48, 0xA0, 0xA0, 0xA8)) }); Pose();
    }
    readonly double band; readonly Rectangle drop; readonly TranslateTransform swing = new TranslateTransform();
    // 0..1; below 0: under way, but nobody knows how far
    public void To(double value, bool jump = false)
    {
        known = value >= 0; if (known) goal = Math.Min(1, value); else { right = !right; goal = right ? 1 : 0; } if (jump || !Motions.Any) { x = goal; v = 0; Pose(); return; } p = 0; run.Go();
    }
    internal void Run(double s) { run.Stop(); for (double t = 0; t < s; t += .005) Step(.005); }
    internal bool Step(double time)
    {
        for (; time > 0; time -= .005) { double dt = Math.Min(.005, time); Notch.Step(ref x, ref v, goal, dt, known ? 95 : 26, known ? 12.5 : 10.4); if (p < 1) p = Math.Min(1, p + dt / .95); }
        bool more = p < 1 || Math.Abs(goal - x) > .002 || Math.Abs(v) > .01; if (!more) { x = goal; v = 0; } Pose(); return more;
    }
    void Pose()
    {
        double iw = w - 2.4, ih = h - 2.4; drop.Opacity = known ? 0 : 1; if (!known) { swing.X = (iw - drop.Width) * x; light.Opacity = glint.Opacity = 0; return; }   // a drop of light that swings to the other end
        double full = x <= .001 ? 0 : ih + (iw - ih) * Math.Max(0, Math.Min(1.02, x)); fill.X = full - iw; light.Opacity = full > 0 ? 1 : 0; double e = p * p * (3 - 2 * p); wave.X = iw - full - band + e * (full + band); glint.Opacity = p >= 1 ? 0 : Math.Sin(Math.PI * p);
    }
}

// A script that is done: the tube runs full, draws itself together into a drop, and the drop springs open as a glass ball with a tick in it.
class TubeDone : OsdAct
{
    const double D = 32, Room = 66, TW = 56, TH = 13; readonly GlassTube tube; readonly ScaleTransform ts = new ScaleTransform(), bs = new ScaleTransform(), rs = new ScaleTransform(); readonly Grid ball; readonly Path tick; readonly Ellipse ring; readonly StackPanel words; readonly TranslateTransform wt = new TranslateTransform(); readonly SpringRun run;
    double t = -1, b, vb, open = 1, vo, wx = 12, wv; bool leaving; readonly double from;
    public TubeDone(double from, string name, string text)
    {
        this.from = Math.Max(0, from); run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); Height = 54; IsHitTestVisible = false; var stage = new Grid { Width = Room }; var mid = new Point(.5, .5);
        ring = new Ellipse { Width = D, Height = D, Stroke = UI.Accent, StrokeThickness = 1.5, Opacity = 0, RenderTransformOrigin = mid, RenderTransform = rs }; stage.Children.Add(ring); tube = new GlassTube(TW, TH, UI.Accent) { HorizontalAlignment = HorizontalAlignment.Center, RenderTransformOrigin = mid, RenderTransform = ts }; stage.Children.Add(tube);
        var body = new RadialGradientBrush(Theme.Shade(UI.Accent.Color, .22, 0xFF), Theme.Shade(UI.Accent.Color, -.32, 0xFF)) { GradientOrigin = new Point(.36, .24), Center = new Point(.5, .46), RadiusX = .62, RadiusY = .62 }; tick = new Path { Data = Geometry.Parse("M0 5.6 L4.8 10.4 L14 0"), Stroke = UI.OnAccent, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, StrokeDashArray = new DoubleCollection { 20, 20 } };
        ball = new Grid { Width = D, Height = D, RenderTransformOrigin = mid, RenderTransform = bs, Children = { new Ellipse { Fill = Mat.F(body) }, tick, new Ellipse { Fill = Mat.F(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x8C, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x20, 255, 255, 255), .55), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }) { Center = new Point(.4, .16), GradientOrigin = new Point(.38, .1), RadiusX = .5, RadiusY = .34 }), Stroke = Mat.Down(Color.FromArgb(0x9C, 255, 255, 255), Color.FromArgb(0x16, 255, 255, 255)), StrokeThickness = 1 } } }; stage.Children.Add(ball);
        var top = UI.Text(name, 13, UI.White, FontWeights.SemiBold); top.MaxWidth = 300; var low = UI.Text(string.IsNullOrEmpty(text) ? "Done" : text, 10.5, UI.Grey, FontWeights.Normal); low.MaxWidth = 300; words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, RenderTransform = wt, Margin = new Thickness(4, 0, 0, 2), Children = { top, low } }; Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { stage, words } }); Pose();
    }
    public override double Wide { get { words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Room + words.DesiredSize.Width + 30; } }
    public override void Go() { t = 0; tube.To(from, true); if (!Motions.Full) { t = 9; b = 1; wx = 0; Pose(); return; } tube.To(1); Pose(); run.Go(); }
    public override void Gather() { if (leaving) return; leaving = true; run.Go(); }
    const double Shrink = .4, Pop = .56;
    internal bool Step(double time)
    {
        for (; time > 0; time -= .005) { double dt = Math.Min(.005, time); t += dt; if (t > Pop) Notch.Step(ref b, ref vb, 1, dt, 420, 19); Notch.Step(ref wx, ref wv, 0, dt, 210, 19); Notch.Step(ref open, ref vo, leaving ? 0 : 1, dt, 330, 36); }
        Pose(); return t < 1.4 || leaving && open > .01;
    }
    void Pose()
    {
        double s = Mat.Ease(Shrink, Pop, t), o = Mat.In(open); s = s * s; ts.ScaleX = 1 - (1 - 10 / TW) * s; ts.ScaleY = 1 - .2 * s; tube.Opacity = t > Pop + .02 ? 0 : 1; bs.ScaleX = bs.ScaleY = (.32 + .68 * b) * (.55 + .45 * o); ball.Opacity = Mat.In((t - Pop + .07) / .05) * o;
        tick.StrokeDashOffset = 20 * (1 - Mat.Ease(Pop + .07, Pop + .3, t)); double r = Mat.In((t - Pop - .03) / .6), e = 1 - (1 - r) * (1 - r); rs.ScaleX = rs.ScaleY = .8 + e; ring.Opacity = r <= 0 || r >= 1 ? 0 : (1 - r) * .8; wt.X = wx - 14 * (1 - o); words.Opacity = Mat.In(t < 0 ? 0 : .35 + t / .12) * o;
    }
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (double at in new[] { .02, .16, .34, .47, .55, .6, .68, .8, .95, 1.5, 1.56, 1.6 }) { var d = new TubeDone(.62, "Backup", "70 files saved"); d.t = 0; d.tube.To(.62, true); d.tube.To(1); d.tube.Run(at); d.run.Stop(); for (double x = 0; x < at; x += .005) { if (x >= 1.5) d.leaving = true; d.Step(.005); } all.Children.Add(Polished.Pill(d, d.Wide)); }
        return new Window { Content = all };
    }
    // the tube on its way: from 20% to 65%, and one that doesn't know how far it is
    internal static Window Fill()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6 };
        foreach (double value in new[] { .65, -1 }) foreach (double at in new[] { 0, .08, .18, .35, .6, 1.2 }) { var g = new GlassTube(46, 11, UI.Accent); g.To(value < 0 ? -1 : .2, true); if (at > 0) g.To(value); g.Run(at); g.HorizontalAlignment = HorizontalAlignment.Center; all.Children.Add(new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(0, 0, 17, 17), Height = 34, Margin = new Thickness(6), Child = g }); }
        return new Window { Content = all };
    }
}
