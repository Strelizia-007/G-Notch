using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// A key combination as real keycaps. Each cap falls in, sinks while its key is held and springs back; a finished combination
// slides together and catches the light once; a refused one shakes. The caps are drawn once, after that only transforms move.
class KeyCaps : FrameworkElement
{
    const double Together = 5; double Apart { get { return glass ? 9 : 15; } } double Travel { get { return high * .08; } }
    class Cap
    {
        public string Key; public bool Main, Held, Gone; public double W, Wait, Hold = -1;   // Hold: lets go by itself after this long
        public Spring X, Y = new Spring(-20, 520, 27), S = new Spring(.62, 480, 22), Down = new Spring(0, 1000, 27), Shake = new Spring(0, 1500, 15); public double O;
        public readonly ContainerVisual All = new ContainerVisual(); public readonly DrawingVisual Shadow = new DrawingVisual(), Body = new DrawingVisual(), Face = new DrawingVisual(), Shine = new DrawingVisual(); public readonly ContainerVisual Top = new ContainerVisual(), Window_ = new ContainerVisual();
        public readonly ScaleTransform Size = new ScaleTransform(); public readonly TranslateTransform At = new TranslateTransform(), Sink = new TranslateTransform(), Sweep = new TranslateTransform();
    }
    internal struct Spring
    {
        public double Is, V, To; double k, c; public Spring(double at, double stiff, double damp) { Is = To = at; V = 0; k = stiff; c = damp; }
        public void Step(double dt) { V += (k * (To - Is) - Motions.Brake(k, c) * V) * dt; Is += V * dt; }
        public bool Rests { get { return Math.Abs(To - Is) < .004 && Math.Abs(V) < .05; } }
        public void Land() { Is = To; V = 0; }
    }

    readonly List<Cap> caps = new List<Cap>(); readonly VisualCollection kids; readonly double high; readonly bool glass, middle; double gap = 15, shine = 9; bool moving; TimeSpan last;
    public bool Empty { get { return caps.All(c => c.Gone); } }
    // glass: on the dark notch. middle: centred in the room there is, otherwise as wide as the caps
    public KeyCaps(double high, bool glass, bool middle)
    {
        this.high = high; this.glass = glass; this.middle = middle; kids = new VisualCollection(this); IsHitTestVisible = false; Height = high + 6;
        Action paint = () => { foreach (var c in caps) Draw(c); }; Loaded += (s, e) => { if (!glass) { Skin.Changed -= paint; Skin.Changed += paint; paint(); } if (caps.Any(c => c.Wait > 0 || !Quiet(c))) Go(); }; Unloaded += (s, e) => { Skin.Changed -= paint; Stop(); };
        SizeChanged += (s, e) => { if (middle) { Aim(); if (!moving) foreach (var c in caps) c.X.Land(); Pose(); } };
    }
    static bool Still { get { return !SystemParameters.ClientAreaAnimation; } }

    // simply there, for a list
    public KeyCaps Rest(IEnumerable<string> keys) { gap = Together; Fill(keys); Settle(); return this; }
    // the whole moment by itself: they fall in one after another, are pressed, spring back and join
    public KeyCaps Play(IEnumerable<string> keys)
    {
        gap = Apart; shine = 9; Fill(keys); int i = 0, n = caps.Count; foreach (var c in caps) { c.X.Is = c.X.To; c.Wait = i++ * .045; c.Held = true; c.Hold = .15 + (n - 1) * .045 + .1; }
        if (Still) { gap = Together; Settle(); } else { join = .15 + n * .045 + .12; Pose(); Go(); } return this;
    }
    double join = -1;

    // while recording: these keys are down now. Known caps stay, new ones fall in, the others leave
    public void Hold(IEnumerable<string> keys, string main)
    {
        var want = keys.ToList(); if (caps.Count > 0 && caps.All(c => !c.Held || c.Gone) && gap == Together) foreach (var c in caps) c.Gone = true;
        gap = Apart; shine = 9; foreach (var c in caps) if (!want.Contains(c.Key)) c.Gone = true;
        foreach (var k in want) { var c = caps.FirstOrDefault(x => x.Key == k && !x.Gone); if (c == null) { c = Make(k, k == main); caps.Add(c); kids.Add(c.All); fresh.Add(c); } c.Held = true; }
        var order = caps.Where(c => c.Gone).Concat(want.Select(k => caps.First(x => x.Key == k && !x.Gone))).ToList(); caps.Clear(); caps.AddRange(order);
        Aim(); foreach (var c in fresh) c.X.Is = c.X.To; fresh.Clear(); if (Still) Settle(); else { Pose(); Go(); }
    }
    readonly List<Cap> fresh = new List<Cap>();
    public double Wide { get { return Total(gap); } }
    // the same keys once more, while they are still there: down and up again
    public void Tap() { foreach (var c in caps) if (!c.Gone) { c.Held = true; c.Hold = .1; } if (!Still) Go(); }
    public void LetGo(string key) { foreach (var c in caps) if (c.Key == key || key == null) c.Held = false; Go(); }
    public void Join() { gap = Together; shine = -.25; foreach (var c in caps) c.Held = false; Aim(); if (Still) Settle(); else Go(); }
    public void Refuse() { int i = 0; foreach (var c in caps.Where(c => !c.Gone)) { c.Held = false; if (!Still) c.Shake.V = 420 + 60 * i++; } Go(); }
    public void Clear() { foreach (var c in caps) c.Gone = true; if (Still) Settle(); else Go(); }

    void Fill(IEnumerable<string> keys) { caps.Clear(); kids.Clear(); var all = keys.ToList(); for (int i = 0; i < all.Count; i++) { var c = Make(all[i], i == all.Count - 1); caps.Add(c); kids.Add(c.All); } Aim(); InvalidateMeasure(); }
    void Settle() { foreach (var c in caps.Where(c => c.Gone).ToList()) { caps.Remove(c); kids.Remove(c.All); } Aim(); foreach (var c in caps) { c.Wait = 0; c.X.Land(); c.Y = new Spring(0, 520, 27); c.S.To = 1; c.S.Land(); c.Down.To = c.Held ? 1 : 0; c.Down.Land(); c.O = 1; } shine = 9; Pose(); }
    double Total(double g) { var live = caps.Where(c => !c.Gone).ToList(); return live.Sum(c => c.W) + g * Math.Max(0, live.Count - 1); }
    protected override Size MeasureOverride(Size s) { return new Size(middle && !double.IsInfinity(s.Width) ? s.Width : Total(glass ? Apart : Together) + 2, high + 6); }
    protected override int VisualChildrenCount { get { return kids == null ? 0 : kids.Count; } }
    protected override Visual GetVisualChild(int i) { return kids[i]; }
    void Aim() { double x = middle ? (ActualWidth - Total(gap)) / 2 : 1; foreach (var c in caps) { if (c.Gone) continue; c.X.To = x; x += c.W + gap; } }

    static bool Quiet(Cap c) { return !c.Gone && c.X.Rests && c.Y.Rests && c.S.Rests && c.Down.Rests && c.Shake.Rests && c.O >= 1; }
    void Go() { if (moving || !IsLoaded) return; moving = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }
    void Stop() { if (!moving) return; moving = false; CompositionTarget.Rendering -= Frame; }
    void Frame(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == TimeSpan.Zero ? .008 : Math.Min(.05, (now - last).TotalSeconds); last = now; if (!Step(dt)) Stop();
    }
    // moves everything on by this much; false: all at rest
    internal bool Step(double time)
    {
        if (join > 0 && (join -= time) <= 0) { join = -1; Join(); }
        for (; time > 0; time -= .004)
        {
            double dt = Math.Min(.004, time);
            foreach (var c in caps)
            {
                if (c.Wait > 0) { c.Wait -= dt; continue; } if (c.Hold > 0 && (c.Hold -= dt) <= 0) c.Held = false;
                c.Y.To = c.Gone ? 12 : 0; c.S.To = c.Gone ? .7 : 1; c.Down.To = c.Held && !c.Gone && c.Y.Is > -4 ? 1 : 0; c.O = Math.Max(0, Math.Min(1, c.O + (c.Gone ? -dt / .15 : dt / .09)));
                c.X.Step(dt); c.Y.Step(dt); c.S.Step(dt); c.Down.Step(dt); c.Shake.Step(dt);
            }
            if (shine < 1.4) shine += dt / .42;
        }
        foreach (var c in caps.Where(c => c.Gone && c.O <= 0).ToList()) { caps.Remove(c); kids.Remove(c.All); }
        Pose(); if (join > 0 || shine < 1.4 || caps.Any(c => c.Wait > 0 || !Quiet(c))) return true; foreach (var c in caps) { c.X.Land(); c.Y.Land(); c.S.Land(); c.Down.Land(); c.Shake.Land(); } Pose(); return false;
    }
    void Pose()
    {
        double wide = Math.Max(1, Total(gap)), from = caps.Count == 0 ? 0 : caps.Min(c => c.X.Is);
        foreach (var c in caps)
        {
            double d = Math.Max(-.25, c.Down.Is); c.All.Opacity = c.Wait > 0 ? 0 : c.O; c.At.X = c.X.Is + c.Shake.Is; c.At.Y = c.Y.Is + 3; c.Size.ScaleX = c.S.Is * (1 + .025 * d); c.Size.ScaleY = c.S.Is * (1 - .03 * d); c.Sink.Y = Travel * d;
            c.Shadow.Opacity = Math.Max(0, Math.Min(1, 1 + c.Y.Is / 26)) * (1 - .45 * Math.Max(0, Math.Min(1, d)));   // higher or pressed in: less shadow under it
            double at = (shine * (wide + 60) - 30 - (c.X.Is - from)); c.Shine.Opacity = shine < 1.4 && at > -40 && at < c.W + 40 ? 1 : 0; c.Sweep.X = at;
        }
    }

    // ---- how one looks ----
    Cap Make(string key, bool main)
    {
        var c = new Cap { Key = key, Main = main }; c.W = Math.Max(high, Math.Ceiling(Label(key, Brushes.White, main).WidthIncludingTrailingWhitespace) + high * .58); c.X = new Spring(0, 430, 27); c.Y = new Spring(-high * .5, 520, 27);
        c.Size.CenterX = c.W / 2; c.Size.CenterY = high * .7; c.All.Transform = new TransformGroup { Children = { c.Size, c.At } }; c.Top.Transform = c.Sink; c.Shine.Transform = c.Sweep;
        c.Window_.Children.Add(c.Shine); c.Top.Children.Add(c.Face); c.Top.Children.Add(c.Window_); c.All.Children.Add(c.Shadow); c.All.Children.Add(c.Body); c.All.Children.Add(c.Top); Draw(c); return c;
    }
    FormattedText Label(string s, Brush b, bool main) { return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), high * (s.Length == 1 ? .43 : .365), b, 1.25); }
    static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
    static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    void Draw(Cap c)
    {
        bool dark = glass || Skin.Dark; var tint = Theme.Accent; double h = high, r = h * .27; Color face = c.Main ? (glass ? tint : Skin.Pick.Color) : dark ? Mix(Color.FromRgb(58, 58, 66), tint, .10) : Mix(Colors.White, tint, .03), ink = c.Main ? (Skin.Light(face) > 140 ? Color.FromRgb(17, 17, 17) : Colors.White) : dark ? Colors.White : Color.FromRgb(23, 23, 27);
        var side = Mix(face, Colors.Black, c.Main ? .42 : dark ? .55 : .24);
        using (var d = c.Shadow.RenderOpen()) for (int i = 3; i >= 1; i--) d.DrawRoundedRectangle(UI.B(dark ? 0x26000000u : 0x12000000u), null, new Rect(-i + 1, 3 + i * .6, c.W + 2 * i - 2, h - 2 + i * .6), r + i, r + i);
        using (var d = c.Body.RenderOpen()) d.DrawRoundedRectangle(Frozen(new LinearGradientBrush(Mix(side, Colors.White, .10), Mix(side, Colors.Black, .18), 90)), null, new Rect(0, 1, c.W, h - 1), r, r);
        var top = new Rect(1, 0, c.W - 2, h - Travel - 1.6);
        using (var d = c.Face.RenderOpen())
        {
            d.DrawRoundedRectangle(Frozen(new LinearGradientBrush(Mix(face, Colors.White, dark || c.Main ? .20 : 1), Mix(face, Colors.Black, dark || c.Main ? .10 : .045), 90)), null, top, r - 1, r - 1);
            var dish = Rect.Inflate(top, -3.2, -2.6); d.DrawRoundedRectangle(Frozen(new LinearGradientBrush(dark || c.Main ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(15, 20, 20, 40), dark || c.Main ? Color.FromArgb(22, 255, 255, 255) : Color.FromArgb(2, 20, 20, 40), 90)), null, dish, r - 3, r - 3);   // the finger's hollow
            d.DrawRoundedRectangle(null, Frozen(new Pen(Frozen(new LinearGradientBrush(Color.FromArgb((byte)(dark || c.Main ? 120 : 255), 255, 255, 255), Color.FromArgb((byte)(dark ? 18 : 26), (byte)(dark ? 255 : 0), (byte)(dark ? 255 : 0), (byte)(dark ? 255 : 0)), 90)), 1)), Rect.Inflate(top, -.5, -.5), r - 1.5, r - 1.5);
            var t = Label(c.Key, UI.B(0xFF000000u | (uint)(ink.R << 16 | ink.G << 8 | ink.B)), c.Main); d.DrawText(t, new Point((c.W - t.WidthIncludingTrailingWhitespace) / 2, top.Height / 2 - t.Height / 2 - .3));
        }
        c.Window_.Clip = Frozen(new RectangleGeometry(top, r - 1, r - 1));
        using (var d = c.Shine.RenderOpen())
        {
            var g = new StreamGeometry(); using (var p = g.Open()) { p.BeginFigure(new Point(-6, 0), true, true); p.LineTo(new Point(24, 0), false, false); p.LineTo(new Point(8, h), false, false); p.LineTo(new Point(-22, h), false, false); } g.Freeze();
            byte a = (byte)(dark || c.Main ? 120 : 150); Color w = dark || c.Main ? Colors.White : tint, no = Color.FromArgb(0, w.R, w.G, w.B); if (!dark && !c.Main) a = 80;
            d.DrawGeometry(Frozen(new LinearGradientBrush(new GradientStopCollection { new GradientStop(no, 0), new GradientStop(Color.FromArgb(a, w.R, w.G, w.B), .5), new GradientStop(no, 1) }, 0)), null, g);
        }
    }
}
