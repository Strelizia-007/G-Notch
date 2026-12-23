using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// A list whose rows have weight: new ones spring in one after another, the others glide to their new place, and what is taken out shrinks away.
// A glass puck can lie under the chosen row; it slides there and stretches on the way. Only transforms and opacity move, and at rest nothing runs.
class GlideRows : Canvas
{
    class Row { public object Key; public FrameworkElement View; public double Y, V, To, S = 1, VS, O = 1, Wait; public bool Gone; public readonly ScaleTransform Size = new ScaleTransform(); public readonly TranslateTransform At = new TranslateTransform(); }
    readonly List<Row> rows = new List<Row>(); readonly SpringRun run; readonly double gap; double high;
    readonly Border puck; readonly ScaleTransform ps = new ScaleTransform(); readonly TranslateTransform pt = new TranslateTransform(); object chosen; double py, pv; bool placed;

    public GlideRows(double wide, double gap, Border puck = null)
    {
        Width = wide; this.gap = gap; run = new SpringRun(Step); this.puck = puck; HorizontalAlignment = HorizontalAlignment.Left; VerticalAlignment = VerticalAlignment.Top; Unloaded += (s, e) => run.Stop();
        if (puck != null) { puck.Width = wide; puck.IsHitTestVisible = false; puck.Visibility = Visibility.Collapsed; puck.RenderTransformOrigin = new Point(.5, .5); puck.RenderTransform = new TransformGroup { Children = { ps, pt } }; Children.Add(puck); }
    }
    public void Fill(IEnumerable<object> keys, Func<object, FrameworkElement> make)
    {
        var want = keys.ToList(); foreach (var r in rows) if (!r.Gone && !want.Contains(r.Key)) { r.Gone = true; r.View.IsHitTestVisible = false; SetZIndex(r.View, -1); }
        double y = 0; int n = 0;
        foreach (var k in want)
        {
            var r = rows.FirstOrDefault(x => !x.Gone && Equals(x.Key, k));
            if (r == null)
            {
                r = new Row { Key = k, View = make(k), Y = y + 16, S = .9, O = 0, Wait = .032 * Math.Min(9, n++) }; r.View.Width = Width; r.View.RenderTransformOrigin = new Point(.5, .5); r.View.RenderTransform = new TransformGroup { Children = { r.Size, r.At } };
                rows.Add(r); Children.Add(r.View); r.View.Measure(new Size(Width, double.PositiveInfinity));
            }
            r.To = y; y += r.View.DesiredSize.Height + gap;
        }
        high = Math.Max(0, y - gap); if (double.IsNaN(Height) || Height < high) Height = high; Pose(); run.Go();
    }
    public void Choose(object key) { chosen = key; if (puck != null) run.Go(); }
    // on top of the others while it travels
    public void Lift(object key) { foreach (var r in rows) if (!r.Gone) SetZIndex(r.View, Equals(r.Key, key) ? 5 : 0); }
    // out at once, for a row that has its own way to leave
    public void Drop(object key) { var r = rows.FirstOrDefault(x => !x.Gone && Equals(x.Key, key)); if (r == null) return; rows.Remove(r); Children.Remove(r.View); }
    public double Top_(object key) { var r = rows.FirstOrDefault(x => !x.Gone && Equals(x.Key, key)); return r == null ? 0 : r.To; }
    internal void Settle() { run.Stop(); for (int i = 0; i < 600 && Step(.02); i++) { } }

    internal bool Step(double dt)
    {
        bool moving = false;
        foreach (var r in rows)
        {
            if (r.Wait > 0) { r.Wait -= dt; moving = true; continue; }
            Notch.Step(ref r.Y, ref r.V, r.To, dt, 300, 25); Notch.Step(ref r.S, ref r.VS, r.Gone ? .86 : 1, dt, 380, 24); r.O = Math.Max(0, Math.Min(1, r.O + (r.Gone ? -dt / .15 : dt / .12)));
            bool still = Math.Abs(r.To - r.Y) < .15 && Math.Abs(r.V) < 2 && Math.Abs(1 - r.S) < .002 && Math.Abs(r.VS) < .03 && r.O >= 1; if (still && !r.Gone) { r.Y = r.To; r.V = r.VS = 0; r.S = 1; } else moving = true;
        }
        foreach (var r in rows.Where(r => r.Gone && r.O <= 0).ToList()) { rows.Remove(r); Children.Remove(r.View); }
        if (puck != null)
        {
            var on = rows.FirstOrDefault(r => !r.Gone && Equals(r.Key, chosen)); puck.Visibility = on != null ? Visibility.Visible : Visibility.Collapsed;
            if (on != null)
            {
                puck.Height = on.View.DesiredSize.Height; if (!placed) { placed = true; py = on.To; pv = 0; }
                Notch.Step(ref py, ref pv, on.To, dt, 230, 21); if (Math.Abs(on.To - py) < .15 && Math.Abs(pv) < 2) { py = on.To; pv = 0; } else moving = true;
            }
        }
        if (!moving) Height = high; Pose(); return moving;
    }
    void Pose()
    {
        foreach (var r in rows) { r.At.Y = r.Y; r.Size.ScaleX = r.Size.ScaleY = r.S; r.View.Opacity = r.O; }
        if (puck == null) return; double run_ = Math.Min(.34, Math.Abs(pv) / 1500); pt.Y = py; ps.ScaleY = 1 + run_; ps.ScaleX = 1 - run_ * .16; puck.Opacity = rows.Count == 0 ? 0 : rows.Where(r => Equals(r.Key, chosen)).Select(r => r.O).DefaultIfEmpty(0).Max();
    }
}

// A row of glass: light from above, a thin bright edge, and a soft light in it that follows the cursor.
class GlassRow : Grid
{
    static readonly Brush body = Down(0x2EFFFFFF, 0x14FFFFFF), edge = Down(0x40FFFFFF, 0x0CFFFFFF), glow = Glow();
    readonly Border rim; readonly TranslateTransform at = new TranslateTransform(-400, 0);
    static Brush Down(uint a, uint b) { var g = new LinearGradientBrush(UI.B(a).Color, UI.B(b).Color, 90); g.Freeze(); return g; }
    static Brush Glow() { var g = new RadialGradientBrush(Color.FromArgb(0x30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)); g.Freeze(); return g; }
    public GlassRow(UIElement content, double radius, bool filled, Action click, string tip)
    {
        Cursor = Cursors.Hand; ToolTip = tip; Background = Brushes.Transparent; var r = new CornerRadius(radius);
        var light = new Ellipse { Width = 260, Height = 150, Fill = glow, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = at, Opacity = 0, Margin = new Thickness(0, 0, -400, -400) };
        var pane = new Grid { Children = { light }, IsHitTestVisible = false }; if (filled) Children.Add(new Border { CornerRadius = r, Background = body }); Children.Add(pane); Children.Add(content);
        rim = new Border { CornerRadius = r, BorderThickness = new Thickness(1), BorderBrush = filled ? edge : Brushes.Transparent, IsHitTestVisible = false }; Children.Add(rim);
        SizeChanged += (s, e) => { var c = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), radius, radius); c.Freeze(); pane.Clip = c; };
        MouseMove += (s, e) => { var p = e.GetPosition(this); at.X = p.X - 130; at.Y = p.Y - 75; }; MouseEnter += (s, e) => UI.Animate(light, OpacityProperty, 1, 160); MouseLeave += (s, e) => UI.Animate(light, OpacityProperty, 0, 220);
        if (click != null) MouseLeftButtonUp += (s, e) => { if (e.Handled) return; e.Handled = true; click(); }; if (click != null) { hands.Press = click; hands.Give(this, radius, UI.Accent); } filledEdge = filled ? edge : Brushes.Transparent;
    }
    readonly Brush filledEdge; readonly Hands hands = new Hands();
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new HandsPeer(this, hands); }
    public bool Marked { set { rim.BorderBrush = value ? UI.Accent : filledEdge; } }

    // a small thing that lands: from above, a little turned, with weight
    public static void Land(FrameworkElement e, double from, double turn)
    {
        if (!SystemParameters.ClientAreaAnimation) return; var t = new TranslateTransform(); var a = new RotateTransform(); var s = new ScaleTransform(); e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = new TransformGroup { Children = { s, a, t } }; var ms = TimeSpan.FromMilliseconds(380); var ease = new BackEase { Amplitude = .9, EasingMode = EasingMode.EaseOut };
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(from, 0, ms) { EasingFunction = ease }); a.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(turn, 0, ms) { EasingFunction = ease });
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) s.BeginAnimation(p, new DoubleAnimation(.6, 1, ms) { EasingFunction = ease });
    }
}
