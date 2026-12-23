using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// The quiz as index cards on a small stack. The top one really turns over; one you knew flies up to the done pile, one you missed goes back under the stack,
// and at the end the cards of the round open like a hand behind the result. Everything is drawn once and then only moved.
class CardDeck : Grid
{
    const double W = 300, Room = 384, R = 14, Thick = 5; double H = 176;
    readonly Canvas stage = new Canvas { Width = Room }; readonly Grid top = new Grid { Width = W }; readonly ContentControl face = new ContentControl { Focusable = false }; readonly ScaleTransform ts = new ScaleTransform(), hs = new ScaleTransform(); readonly RotateTransform tr = new RotateTransform(); readonly TranslateTransform tt = new TranslateTransform(), ht = new TranslateTransform();
    Image shadow; CardSolid solid; readonly SpringRun run; Cards.Card now; bool open, ended; string says, more;
    double flip, vf, flipTo, next = 1, vn, wait, sinceEnd = 9;   // next: the card that comes up from the stack
    class Under { public FrameworkElement View; public readonly ScaleTransform S = new ScaleTransform(); public readonly RotateTransform R_ = new RotateTransform(); public readonly TranslateTransform T = new TranslateTransform(); }
    class Flyer { public FrameworkElement View; public bool Knew, Below; public double T; public readonly ScaleTransform S = new ScaleTransform(); public readonly RotateTransform R_ = new RotateTransform(); public readonly TranslateTransform T_ = new TranslateTransform(); }
    class Leaf { public FrameworkElement View; public bool Knew; public double A, V, To, Wait; public readonly RotateTransform R_ = new RotateTransform(); public readonly TranslateTransform T = new TranslateTransform(); }
    readonly List<Under> under = new List<Under>(); readonly List<Flyer> flying = new List<Flyer>(); readonly List<Leaf> hand = new List<Leaf>(); int left; readonly List<bool> results = new List<bool>();
    public Action Landed;   // one arrived on the done pile
    public Point Pile = new Point(Room - 12, -26);   // where that is

    public CardDeck(IEnumerable<Cards.Card> round)
    {
        foreach (var c in round) foreach (bool b in new[] { false, true }) { var f = Side(c, b); f.Measure(new Size(W, double.PositiveInfinity)); H = Math.Max(H, Math.Min(320, f.DesiredSize.Height)); }
        if (!round.Any()) H = 118;   // only the result
        Children.Add(stage); stage.Height = H + 40; HorizontalAlignment = HorizontalAlignment.Center; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop();
        for (int i = 2; i >= 0; i--) { var u = new Under { View = new Grid { Width = W, Height = H, Children = { Mat.Shadow(W, H, R, 9, .34), Mat.Paper(R, null, .05 + .05 * i) } } }; Fly(u.View, u.S, u.R_, u.T); under.Insert(0, u); stage.Children.Add(u.View); }
        shadow = Mat.Shadow(W, H, R, 13, .42); shadow.RenderTransformOrigin = new Point(.5, .5); shadow.RenderTransform = new TransformGroup { Children = { hs, ht } }; top.Height = H; top.Children.Add(shadow); top.Children.Add(face); Fly(top, ts, tr, tt); stage.Children.Add(top); Pose();
    }
    void Fly(FrameworkElement e, params Transform[] t) { Canvas.SetLeft(e, (Room - W) / 2); Canvas.SetTop(e, 6); e.RenderTransformOrigin = new Point(.5, .5); var g = new TransformGroup(); foreach (var x in t) g.Children.Add(x); e.RenderTransform = g; }

    // ---- what is on a card ----
    static FrameworkElement Side(Cards.Card c, bool back)
    {
        var g = new Grid { Width = W }; var lines = new DrawingGroup(); var rule = Mat.F(new Pen(Mat.S(Color.FromArgb(0x1E, 0x3C, 0x5C, 0x96)), 1)); for (int y = 0; y < 12; y++) lines.Children.Add(new GeometryDrawing(null, rule, new LineGeometry(new Point(0, 60 + y * 23), new Point(W, 60 + y * 23)))); lines.Freeze();
        g.Children.Add(new Border { Height = 0, VerticalAlignment = VerticalAlignment.Top, Child = new Canvas { Children = { new Lines(lines) } } });
        g.Children.Add(new Border { Height = 1.4, Background = Mat.S(Mat.A(Mat.Hue, .6)), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 37, 1, 0) });
        var head = Mat.Words(back ? c.Front : "", 12.5, Mat.InkSoft, FontWeights.SemiBold); head.TextWrapping = TextWrapping.NoWrap; head.TextTrimming = TextTrimming.CharacterEllipsis; head.VerticalAlignment = VerticalAlignment.Top; head.Margin = new Thickness(18, 11, 18, 0); g.Children.Add(head);
        string s = back ? c.Back : c.Front; var t = Mat.Words(s, s.Length < 26 ? 25 : s.Length < 90 ? 19 : 15, Mat.Ink, FontWeights.SemiBold); t.Margin = new Thickness(22, 8, 22, 8);
        g.Children.Add(new ScrollViewer { Content = t, Margin = new Thickness(0, 40, 0, 8), MaxHeight = 272, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalAlignment = VerticalAlignment.Center, Focusable = false }); return g;
    }
    class Lines : FrameworkElement { readonly Drawing d; public Lines(Drawing d) { this.d = d; } protected override void OnRender(DrawingContext c) { c.DrawDrawing(d); } }
    FrameworkElement Sheet(Cards.Card c, bool back) { var clip = Mat.F(new RectangleGeometry(new Rect(0, 0, W, H), R, R)); var s = Side(c, back); s.Height = H; s.Clip = clip; var p = Mat.Paper(R, s); p.Width = W; p.Height = H; return p; }

    // ---- what happens ----
    // the card on top, and how many wait below it
    public void Lay(Cards.Card c, bool shown, int rest)
    {
        bool first = now == null; now = c; open = shown; left = rest; face.Content = Sheet(c, shown); Flat(); flip = flipTo = shown ? 1 : 0; vf = 0; next = first ? 1 : 0; vn = 0; wait = 0; if (first || !Motions.Full) { next = 1; if (!first) Motions.FadeIn(face); } Pose(); if (!first) run.Go();
    }
    void Flat() { if (solid != null) { top.Children.Remove(solid); solid = null; } face.Opacity = 1; }
    public void Turn()
    {
        if (open) return; open = true; flipTo = 1; if (!Motions.Full) { face.Content = Sheet(now, true); flip = 1; Motions.FadeIn(face, 220); return; }
        double k = Math.Max(1.25, Scr.K) * 1.2; solid = new CardSolid(W, H, R, Thick, Mat.Picture(Sheet(now, false), W, H, k), Mat.Picture(Sheet(now, true), W, H, k)); top.Children.Add(solid); face.Content = Sheet(now, true); face.Opacity = 0; Pose(); run.Go();
    }
    // the answered card leaves; Lay or End brings what comes next
    public void Away(bool knew, bool counts)
    {
        if (counts) results.Add(knew); if (!Motions.Full) { if (knew && Landed != null) Landed(); return; }
        var f = new Flyer { Knew = knew }; f.View = new Grid { Width = W, Height = H, IsHitTestVisible = false, Children = { Mat.Shadow(W, H, R, 13, .42), new Image { Source = Mat.Picture(Sheet(now, true), W, H, Math.Max(1.25, Scr.K)), Width = W, Height = H } } }; Fly(f.View, f.S, f.R_, f.T_); stage.Children.Add(f.View); flying.Add(f); run.Go();
    }
    // the result, with the hand of cards behind it
    public void End(string title, string small)
    {
        ended = true; bool first = now == null; now = null; Flat(); left = 0; says = title; more = small; const double h = 118; bool all = results.Count > 0 && results.All(x => x);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 18, 2), Children = { Mat.Words(says, 23, Mat.Ink, FontWeights.SemiBold) } }; if (more.Length > 0) { var m = Mat.Words(more, 13, Mat.InkSoft, FontWeights.Normal); m.Margin = new Thickness(0, 5, 0, 0); words.Children.Add(m); }
        var p = Mat.Paper(R, words); p.Height = h; p.VerticalAlignment = VerticalAlignment.Bottom; face.Content = p; top.Children.Remove(shadow); shadow = Mat.Shadow(W, h, R, 13, .42); shadow.VerticalAlignment = VerticalAlignment.Bottom; top.Children.Insert(0, shadow); shadow.RenderTransformOrigin = new Point(.5, .5); shadow.RenderTransform = new TransformGroup { Children = { hs, ht } };
        int n = results.Count; double wide = Math.Min(70, 13 * (n - 1)); var hue = Mat.Hue; double low = H - h;
        for (int i = 0; i < n; i++)
        {
            var mark = results[i] ? (FrameworkElement)new System.Windows.Shapes.Path { Data = Geometry.Parse("M0 5 L4.5 9.5 L13 0"), Stroke = Mat.S(hue), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round } : new Border { Width = 11, Height = 2.6, CornerRadius = new CornerRadius(1.3), Background = Mat.S(Mat.InkSoft) }; mark.HorizontalAlignment = HorizontalAlignment.Left; mark.VerticalAlignment = VerticalAlignment.Top; mark.Margin = new Thickness(7, results[i] ? 11 : 15, 0, 0);
            var l = new Leaf { Knew = results[i], To = n == 1 ? 0 : -wide / 2 + wide * i / (n - 1), Wait = .16 + .035 * i, View = new Grid { Width = 62, Height = 92, IsHitTestVisible = false, Children = { Mat.Shadow(62, 92, 8, 5, .3), Mat.Paper(8, mark, results[i] ? 0 : .1) } } };
            Canvas.SetLeft(l.View, Room / 2 - 31); Canvas.SetTop(l.View, 6 + low - 66); l.View.RenderTransformOrigin = new Point(.5, 1.75); l.View.RenderTransform = new TransformGroup { Children = { l.T, l.R_ } }; hand.Add(l); stage.Children.Insert(stage.Children.IndexOf(top), l.View);
        }
        sinceEnd = 0; next = first || !Motions.Full ? 1 : 0; vn = 0; if (!Motions.Full) { foreach (var l in hand) { l.A = l.To; l.Wait = 0; } sinceEnd = 9; Motions.FadeIn(this); } Pose(); if (!first && Motions.Full) run.Go(); else { foreach (var l in hand) l.A = l.To; Pose(); }
    }

    internal bool Step(double time)
    {
        for (; time > 0; time -= .005)
        {
            double dt = Math.Min(.005, time); Notch.Step(ref flip, ref vf, flipTo, dt, 112, 15.8); if (wait > 0) wait -= dt; else Notch.Step(ref next, ref vn, 1, dt, 210, 21); sinceEnd += dt;
            foreach (var l in hand) if (l.Wait > 0) l.Wait -= dt; else Notch.Step(ref l.A, ref l.V, l.To, dt, 170, 15);
            foreach (var f in flying) f.T += dt / (f.Knew ? .46 : .52);
        }
        foreach (var f in flying.Where(f => f.T >= 1).ToList()) { stage.Children.Remove(f.View); flying.Remove(f); if (f.Knew && Landed != null) Landed(); }
        foreach (var f in flying) if (!f.Knew && !f.Below && f.T > .46) { f.Below = true; stage.Children.Remove(f.View); stage.Children.Insert(0, f.View); }
        if (solid != null && Math.Abs(flipTo - flip) < .004 && Math.Abs(vf) < .06) { flip = flipTo; Flat(); }
        bool moving = flying.Count > 0 || solid != null || Math.Abs(1 - next) > .002 || Math.Abs(vn) > .02 || ended && sinceEnd < 1.7 || hand.Any(l => l.Wait > 0 || Math.Abs(l.To - l.A) > .05 || Math.Abs(l.V) > .4); if (!moving) { next = 1; vn = 0; foreach (var l in hand) { l.A = l.To; l.V = 0; } }
        Pose(); return moving;
    }
    static readonly double[] lean = { 0, -1.7, 1.4, -.9, 0 };
    // place number p in the stack, 0 is the top; anything between two places as well
    static void At(double p, out double s, out double y, out double a) { p = Math.Max(0, Math.Min(4, p)); int i = Math.Min(3, (int)p); double k = p - i; s = 1 - .034 * p; y = 8.4 * p; a = lean[i] + (lean[i + 1] - lean[i]) * k; }
    void Pose()
    {
        double up = Math.Sin(Math.PI * Mat.In(flip)), s, y, a; At(ended ? 0 : 1 - next, out s, out y, out a); double rise = Math.Sin(Math.PI * Mat.In(next)) * (ended ? 0 : 1);
        if (ended) { s = .9 + .1 * next; y = (1 - next) * 26; top.Opacity = Mat.In(next * 3); }
        ts.ScaleX = ts.ScaleY = s + .015 * rise; tt.Y = y - 5 * rise; tr.Angle = a; hs.ScaleX = (1 - .72 * up) * (1 + .03 * rise); hs.ScaleY = 1 + .05 * up; ht.Y = 5 + 17 * up + 5 * rise; shadow.Opacity = .42 - .12 * up;
        if (solid != null) solid.Pose(flip);
        // the cards below: each moves one place up while the next one comes to the top. Only as many as really wait
        for (int i = 0; i < 3; i++) { var u = under[i]; double p = i + 1 + (1 - next); At(p, out s, out y, out a); u.S.ScaleX = u.S.ScaleY = s; u.T.Y = y; u.R_.Angle = a; u.View.Opacity = i >= left || ended ? 0 : i == 2 ? Mat.In(next * 2) : 1; }
        foreach (var f in flying)
        {
            double t = Mat.In(f.T);
            if (f.Knew)
            {
                // gathers itself for a moment, then up to the pile in a curve
                double pull = Math.Sin(Math.PI * Mat.In(t / .22)) * 7, e = Mat.Ease(.12, 1, t); e = e * (.45 + .55 * e); double gx = Pile.X - Room / 2, gy = Pile.Y - (6 + H / 2); f.T_.X = gx * (e * e * .75 + e * .25); f.T_.Y = gy * (1 - (1 - e) * (1 - e)) + pull; f.S.ScaleX = f.S.ScaleY = 1 - .915 * Math.Pow(e, .8); f.R_.Angle = 24 * Math.Sin(Math.PI * e) - 3 * Math.Sin(Math.PI * Mat.In(t / .25)); f.View.Opacity = 1 - Mat.Ease(.9, 1, t);
            }
            else
            {
                // out to the side, and in again below the others
                double go = Math.Sin(Math.PI * Mat.Ease(0, 1, t)), end = Mat.Ease(.42, 1, t); At(Math.Min(3, Math.Max(1, left)), out s, out y, out a); f.T_.X = 62 * go; f.T_.Y = -8 * Math.Sin(Math.PI * Mat.In(t * 2)) + (y + 0) * end; f.S.ScaleX = f.S.ScaleY = 1 - .07 * go + (s - 1) * end; f.R_.Angle = 11 * go + a * end; f.View.Opacity = 1;
            }
        }
        bool won = results.Count > 0 && results.All(x => x); int n = 0;
        foreach (var l in hand) { double hop = won ? Math.Sin(Math.PI * Mat.In((sinceEnd - .85 - n * .05) / .34)) : 0; l.R_.Angle = l.A; double o = l.Wait > 0 ? 0 : Mat.In(sinceEnd * 9 - 1.4); l.View.Opacity = o; l.T.Y = (l.Knew ? 0 : 13) - 9 * hop + (1 - Mat.In((sinceEnd - .16) / .22)) * 34; n++; }
    }

    // ---- moments side by side, for --render ----
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; Func<List<Cards.Card>> round = () => new[] { "serendipity|a happy find by chance", "chat|cat", "2^10|1024", "Wien|Vienna" }.Select(x => new Cards.Card { Front = x.Split('|')[0], Back = x.Split('|')[1] }).ToList();
        Action<string, Action<CardDeck, List<Cards.Card>>> add = (says, play) =>
        {
            var c = round(); var d = new CardDeck(c); d.Lay(c[0], false, 3); play(d, c); d.run.Stop(); var label = UI.Text(says, 10.5, UI.Grey, FontWeights.Normal); label.HorizontalAlignment = HorizontalAlignment.Left; label.VerticalAlignment = VerticalAlignment.Top; label.Margin = new Thickness(14, 8, 0, 0);
            all.Children.Add(new Border { Background = UI.B(0xFF303136), CornerRadius = new CornerRadius(22), Margin = new Thickness(3), Child = new Grid { Children = { new Border { Child = d, Margin = new Thickness(0, 36, 0, 2) }, label } } });
        };
        Action<CardDeck, double> go = (d, t) => { d.run.Stop(); for (double x = 0; x < t; x += .005) d.Step(.005); };
        foreach (double t in new[] { .06, .11, .16, .21, .27, .36 }) { double at = t; add("turn, " + (int)(t * 1000) + " ms", (d, c) => { d.Turn(); go(d, at); }); }
        foreach (double t in new[] { .16, .3 }) { double at = t; add("knew it, " + (int)(t * 1000) + " ms", (d, c) => { d.Turn(); go(d, 1); d.Away(true, true); d.Lay(c[1], false, 2); go(d, at); }); }
        foreach (double t in new[] { .14, .26, .4 }) { double at = t; add("missed, " + (int)(t * 1000) + " ms", (d, c) => { d.Turn(); go(d, 1); d.Away(false, true); d.Lay(c[1], false, 3); go(d, at); }); }
        add("next", (d, c) => { d.Turn(); go(d, 1); d.Away(false, true); d.Lay(c[1], false, 3); go(d, 1); });
        foreach (double t in new[] { .2, .3, .45, 1.5 }) { double at = t; add("end, " + (int)(t * 1000) + " ms", (d, c) => { d.Turn(); go(d, 1); foreach (bool b in new[] { true, true, false, true, true, true, false }) d.results.Add(b); d.End("You knew 5 of 7", "The others come back tomorrow"); go(d, at); }); }
        return new Window { Content = all };
    }
}

// The small pile of cards you knew, in the corner of the quiz. Each one that lands presses it down a little.
class DonePile : Grid
{
    int n; double y, v; readonly Canvas pile = new Canvas { Width = 30, Height = 24 }; readonly TranslateTransform at = new TranslateTransform(); readonly SpringRun run;
    public DonePile() { Children.Add(pile); pile.RenderTransform = at; Children.Insert(0, new Border { Width = 25, Height = 15, CornerRadius = new CornerRadius(3), BorderBrush = UI.B(0x30FFFFFF), BorderThickness = new Thickness(1), Margin = new Thickness(0, 9, 3, 0), VerticalAlignment = VerticalAlignment.Top }); Width = 30; Height = 24; run = new SpringRun(dt => { for (; dt > 0; dt -= .004) Notch.Step(ref y, ref v, 0, Math.Min(.004, dt), 520, 15); bool more = Math.Abs(y) > .03 || Math.Abs(v) > 1; if (!more) y = v = 0; at.Y = y; return more; }); }
    public void Add()
    {
        var c = Mat.Paper(3, null); c.Width = 25; c.Height = 15; c.RenderTransformOrigin = new Point(.5, .5); c.RenderTransform = new RotateTransform(new[] { -4, 5, -1, 7, -6, 2 }[n % 6]); var g = new Grid { Children = { new Border { CornerRadius = new CornerRadius(3), Background = UI.B(0x50000000), Margin = new Thickness(-1, 1, -1, -2), RenderTransformOrigin = new Point(.5, .5), RenderTransform = c.RenderTransform }, c } }; Canvas.SetLeft(g, 2); Canvas.SetTop(g, 9 - 1.1 * Math.Min(n, 7)); pile.Children.Add(g); if (pile.Children.Count > 8) pile.Children.RemoveAt(0); n++; if (!Motions.Full) return; v += 110; run.Go();
    }
}
