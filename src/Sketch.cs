using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Input.StylusPlugIns;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// Drawing on the screen, and a spotlight. The window exists only while somebody draws.
static class Sketch
{
    static SketchLayer open; public static IntPtr Layer;   // its window: always seen in screen shares, also when the rest of G-Notch is hidden from them
    public static void Toggle() { if (open != null) open.End(); else Start(); }
    public static void End() { if (open != null) open.End(); }
    static SketchLayer Start()
    {
        SketchLayer l = null; try { l = new SketchLayer(); var me = l; l.Closed += (s, e) => { if (open == me) open = null; }; open = l; l.Show(); return l; }
        catch (Exception e) { App.Log("draw: " + e); open = null; if (l != null) l.Close(); return null; }
    }
    public static IEnumerable<Orders.Order> Say(string low)
    {
        if (low.Length >= 3 && ("draw on the screen".StartsWith(low) || "spotlight".StartsWith(low) && low.Length > 3)) { bool spot = low[0] == 's'; yield return new Orders.Order { Glyph = spot ? "\uE706" : "\uE70F", Text = spot ? "Spotlight around the cursor" : "Draw on the screen", Kind = "Draw", Act = () => { if (open == null) Start(); if (spot && open != null) open.Pick(SketchLayer.Spot); } }; }
    }
    internal static void Try(string what)   // draw test | draw spot: sample strokes, or the spotlight. Both go by themselves after 6 seconds
    {
        if (open != null) return; var l = Start(); if (l == null) return; Action<int, Action> after = (ms, a) => { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); };
        after(6000, l.End); if (what == "spot") l.Pick(SketchLayer.Spot); else { after(500, () => l.Samples(Scr.W / 2 - 330, Scr.H / 2 - 180, 660, 360)); after(4400, l.Clear); }
    }

    // ---- the numbers ----
    // one line: along the shaft, out to one side of the head, back and out to the other. open: 0 no head, 1 a whole one
    internal static StylusPointCollection Arrow(Point a, Point b, double wide, double open)
    {
        var d = b - a; double len = d.Length; if (len < .01) return new StylusPointCollection(new[] { a }); d /= len; double side = Math.Min(len * .5, 16 + wide * 3.4) * open;
        Func<double, Point> barb = deg => { double r = deg * Math.PI / 180; return new Point(b.X - side * (d.X * Math.Cos(r) - d.Y * Math.Sin(r)), b.Y - side * (d.X * Math.Sin(r) + d.Y * Math.Cos(r))); };
        return new StylusPointCollection(new[] { a, b, barb(32), b, barb(-32) });
    }
    internal static StylusPointCollection Box(Point a, Point b) { return new StylusPointCollection(new[] { a, new Point(b.X, a.Y), b, new Point(a.X, b.Y), a }); }

    // hears every change of the strokes, by pen, eraser or clear, and takes them back one by one
    internal class Steps
    {
        readonly StrokeCollection on; readonly Stack<KeyValuePair<StrokeCollection, StrokeCollection>> all = new Stack<KeyValuePair<StrokeCollection, StrokeCollection>>(); public bool Quiet; public Action Changed = () => { };
        public Steps(StrokeCollection on) { this.on = on; on.StrokesChanged += (s, e) => { if (!Quiet) Add(e.Added, e.Removed); }; }
        public int Count { get { return all.Count; } }
        public void Add(StrokeCollection added, StrokeCollection removed) { all.Push(new KeyValuePair<StrokeCollection, StrokeCollection>(added, removed)); Changed(); }
        public void Back() { if (all.Count == 0) return; var x = all.Pop(); Quiet = true; try { on.Remove(x.Key); on.Add(x.Value); } finally { Quiet = false; } Changed(); }
    }

    internal static void Test(Action<string, bool> check)
    {
        var p = Arrow(new Point(0, 0), new Point(200, 0), 5, 1); check("draw: the arrow's head opens evenly behind its tip, small on a short one", p.Count == 5 && p[1].X == 200 && p[2].X < 200 && p[2].X > 150 && Math.Abs(p[2].X - p[4].X) < .001 && Math.Abs(p[2].Y + p[4].Y) < .001 && Math.Abs(p[2].Y) > 10
            && Arrow(new Point(0, 0), new Point(10, 0), 5, 1)[2].X > 5 && Arrow(new Point(3, 3), new Point(3, 3), 5, 1).Count == 1);
        Func<double, Stroke> line = x => new Stroke(new StylusPointCollection(new[] { new Point(x, 0), new Point(x, 9) })); Stroke a = line(1), b = line(2), c = line(3); var on = new StrokeCollection(); var st = new Steps(on);
        on.Add(a); on.Add(b); on.Remove(a); on.Add(c); on.Clear(); bool ok = st.Count == 5 && on.Count == 0; st.Back(); ok &= on.Count == 2 && on.Contains(b) && on.Contains(c); st.Back(); ok &= on.Count == 1; st.Back(); ok &= on.Contains(a) && on.Contains(b); st.Back(); ok &= on.Count == 1 && on[0] == a; st.Back(); st.Back();
        check("draw: undo goes back through clear, eraser and pen in order", ok && on.Count == 0 && st.Count == 0);
        // the real window, off every screen: it draws, takes a still, and an error or its end leaves nothing
        Action<double> pump = sec => { var till = DateTime.Now.AddSeconds(sec); while (DateTime.Now < till && open != null) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(5); } };
        Func<SketchLayer> away = () => { var l = new SketchLayer { Left = -9000 }; open = l; l.Closed += (s, e) => open = null; l.Show(); return l; };
        try
        {
            var l = away(); l.Samples(0, 0, 600, 300); int n = l.Strokes; var still = l.Below(); for (int i = 0; i < 300 && !still.IsCompleted; i++) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(5); }
            bool took = still.Status == TaskStatus.RanToCompletion && still.Result.PixelWidth == Scr.Px.Width && l.Picture(still.Result).PixelWidth == Scr.Px.Width && !Private.Hidden(Layer); l.Clear(); l.Undo(); bool back = n == 4 && l.Strokes == 4; l.End(); pump(3); bool gone = open == null && Layer == IntPtr.Zero;
            l = away(); l.Dispatcher.BeginInvoke(new Action(() => { throw new InvalidOperationException("draw self-test"); })); try { pump(3); } catch (InvalidOperationException) { }
            check("draw: takes a still, undoes a clear, and is gone afterwards " + took + back + gone, took && back && gone); check("draw: gone after an error", open == null);
        }
        finally { if (open != null) open.Close(); open = null; }
    }

    // ---- pictures ----
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (double at in new[] { .01, .07, .14, .5, -.12, -.25, -.4, -.55 })
        {
            var on = new StrokeCollection(); var fx = new InkFx(); var ink = new InkPresenter { Strokes = on }; SketchLayer.Sample(on, fx, 24, 16, 270, 160); if (at < 0) { for (int i = 0; i < 300; i++) fx.Step(.01); fx.Vanish(on.Clone()); on.Clear(); }
            for (double t = 0; t < Math.Abs(at); t += .01) fx.Step(.01); g.Children.Add(new Border { Background = App.Dusk_, Margin = new Thickness(3), Width = 320, Height = 200, ClipToBounds = true, Child = new Grid { Children = { ink, fx } } });
        }
        snap(new Window { Content = g }, 4 * 326, System.IO.Path.Combine(dir, "film-draw.png")); snap(new Window { Content = new SketchLayer().Posed(false) }, 900, System.IO.Path.Combine(dir, "draw.png")); snap(new Window { Content = new SketchLayer().Posed(true) }, 900, System.IO.Path.Combine(dir, "draw-spot.png"));
    }
}

// The pen's own fast line, with a wet gleam along it.
class WetPen : DynamicRenderer
{
    Point? last;
    protected override void OnStylusDown(RawStylusInput e) { last = null; base.OnStylusDown(e); }
    protected override void OnDraw(DrawingContext dc, StylusPointCollection pts, Geometry shape, Brush fill)
    {
        base.OnDraw(dc, pts, shape, fill); var da = DrawingAttributes; if (da.IsHighlighter) return; var pen = InkFx.Gleam(da); var off = InkFx.Off(da);
        foreach (var q in pts) { var p = q.ToPoint() + off; if (last != null) dc.DrawLine(pen, last.Value, p); last = p; }
    }
}
class InkPad : InkCanvas { public InkPad() { DynamicRenderer = new WetPen(); } }

// What ink does for a moment: it dries after the pen is lifted, an arrow's head springs open, and wiped strokes go up as vapour. At rest it is empty.
class InkFx : FrameworkElement
{
    class Bit { public DrawingVisual V; public double Age, Wait, Life, Lean; public bool Wet; public TranslateTransform At; public ScaleTransform Size; public Stroke Arrow; public Point From, To; public KeyCaps.Spring Head; }
    readonly List<Bit> bits = new List<Bit>(); readonly VisualCollection kids; readonly SpringRun run;
    public InkFx() { kids = new VisualCollection(this); run = new SpringRun(Step); IsHitTestVisible = false; Unloaded += (s, e) => run.Stop(); }
    protected override int VisualChildrenCount { get { return kids.Count; } }
    protected override Visual GetVisualChild(int i) { return kids[i]; }
    static bool Pale(DrawingAttributes a) { return Skin.Light(a.Color) > 190; }   // on pale ink no light shows: there it is the shade along the other side
    internal static Pen Gleam(DrawingAttributes a) { var p = new Pen(UI.B(Pale(a) ? 0x50000000 : 0x9CFFFFFF), Math.Max(1, a.Width * .24)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    internal static Vector Off(DrawingAttributes a) { double w = Pale(a) ? -a.Width : a.Width; return new Vector(-w * .15, -w * .18); }
    static StylusPointCollection Line(Stroke s) { return s.DrawingAttributes.FitToCurve ? s.GetBezierStylusPoints() : s.StylusPoints; }
    // with points all along it: an arrow or a box has them only at its corners
    static StylusPointCollection Dense(Stroke s)
    {
        var l = Line(s); var to = new StylusPointCollection { l[0] }; for (int i = 1; i < l.Count; i++) { Point a = l[i - 1].ToPoint(), b = l[i].ToPoint(); int n = Math.Max(1, (int)((b - a).Length / 9)); for (int k = 1; k <= n; k++) { var p = a + (b - a) * k / n; to.Add(new StylusPoint(p.X, p.Y, l[i].PressureFactor)); } } return to;
    }

    public void Wet(IEnumerable<Stroke> strokes)
    {
        foreach (var s in strokes.Take(40))
        {
            var da = s.DrawingAttributes.Clone(); double w = da.Width; da.Width = da.Height = w * (da.IsHighlighter ? 1.15 : 1.7); var v = new DrawingVisual(); var c = da.Color; var soft = new SolidColorBrush(Color.FromArgb(0x48, c.R, c.G, c.B)); soft.Freeze();
            using (var dc = v.RenderOpen()) { dc.DrawGeometry(soft, null, s.GetGeometry(da)); if (!da.IsHighlighter) { var g = new StreamGeometry(); var pts = Line(s).Select(p => p.ToPoint() + Off(s.DrawingAttributes)).ToList(); using (var x = g.Open()) { x.BeginFigure(pts[0], false, false); x.PolyLineTo(pts, true, true); } g.Freeze(); dc.DrawGeometry(null, Gleam(s.DrawingAttributes), g); } }
            kids.Add(v); bits.Add(new Bit { V = v, Wet = true, Life = .65 });
        }
        run.Go();
    }
    public void Open(Stroke arrow, Point from, Point to) { bits.Add(new Bit { Arrow = arrow, From = from, To = to, Head = new KeyCaps.Spring(SketchLayer.Shut, 620, 15) { To = 1 } }); run.Go(); }
    // each stroke lets go piece by piece, the way it was drawn
    public void Vanish(StrokeCollection gone)
    {
        var lines = gone.Select(s => Tuple.Create(s, Dense(s))).ToList(); int all = lines.Sum(l => l.Item2.Count), size = Motions.Full ? Math.Max(2, all / 120) : int.MaxValue / 2; int n = 0;
        foreach (var l in lines)
        {
            double start = Motions.Full ? Math.Min(.18, n++ * .03) : 0; int cut = l.Item1.DrawingAttributes.IsHighlighter ? int.MaxValue / 2 : size;   // see-through pieces would show where they overlap
            for (int i = 0; i == 0 || i < l.Item2.Count - 1; i += cut)
            {
                var da = l.Item1.DrawingAttributes.Clone(); da.FitToCurve = false; var part = new Stroke(new StylusPointCollection(l.Item2.Skip(i).Take(cut + 1)), da); var box = part.GetBounds(); double k = (double)i / l.Item2.Count;
                var b = new Bit { V = new DrawingVisual(), Life = Motions.Full ? .34 : .15, Wait = start + k * .16, Lean = Math.Sin(k * 7 + n) * 12, At = new TranslateTransform(), Size = new ScaleTransform(1, 1, box.X + box.Width / 2, box.Y + box.Height / 2) }; b.V.Transform = new TransformGroup { Children = { b.Size, b.At } };
                using (var dc = b.V.RenderOpen()) new StrokeCollection { part }.Draw(dc); kids.Add(b.V); bits.Add(b);
            }
        }
        run.Go();
    }
    internal bool Step(double dt)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i]; b.Age += dt; bool done;
            if (b.Arrow != null) { for (double left = dt; left > 0; left -= .004) b.Head.Step(Math.Min(.004, left)); done = b.Head.Rests; if (done) b.Head.Land(); b.Arrow.StylusPoints = Sketch.Arrow(b.From, b.To, b.Arrow.DrawingAttributes.Width, Math.Max(0, b.Head.Is)); }
            else
            {
                double e = Math.Max(0, Math.Min(1, (b.Age - b.Wait) / b.Life)); done = e >= 1; b.V.Opacity = b.Wet ? (1 - e) * (1 - e) : 1 - e * e;
                if (!b.Wet && Motions.Full) { b.At.Y = -46 * e * e; b.At.X = b.Lean * e; b.Size.ScaleX = 1 - .45 * e; b.Size.ScaleY = 1 + .25 * e - .6 * e * e; }
            }
            if (!done) continue; bits.RemoveAt(i); if (b.V != null) kids.Remove(b.V);
        }
        return bits.Count > 0;
    }
}

// The clear layer over G-Notch's screen, with the strip that hangs from the notch. It never takes the keyboard from the app beneath: Esc and Ctrl+Z are borrowed from Windows while it is there.
class SketchLayer : Window
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    const int Pen_ = 0, Marker = 1, Arrow_ = 2, Box_ = 3, Eraser = 4, Cell = 38; public const int Spot = 5; internal const double Shut = .4;   // Shut: an arrow's head while it is still being pulled
    static Color[] Colours { get { return new[] { UI.Accent.Color, Color.FromRgb(0xFF, 0x3B, 0x30), Color.FromRgb(0xFF, 0xD6, 0x0A), Skin.Light(UI.Accent.Color) > 225 ? Color.FromRgb(0x0A, 0x84, 0xFF) : Colors.White, Color.FromRgb(0x14, 0x14, 0x18) }; } }

    readonly InkPad pad = new InkPad { Background = UI.B(0x01000000), Focusable = false, EraserShape = new EllipseStylusShape(16, 16) }; readonly InkFx fx = new InkFx(); readonly Image still = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false };
    readonly Grid root = new Grid(); readonly Border strip; readonly Sketch.Steps steps; IntPtr me; bool ending, busy; int tool; Color colour = UI.Accent.Color;
    readonly TranslateTransform hang = new TranslateTransform(0, -70), mark = new TranslateTransform(); readonly ScaleTransform swing = new ScaleTransform(1, 1); readonly List<Border> cells = new List<Border>(); readonly List<ScaleTransform> sizes = new List<ScaleTransform>(); KeyCaps.Spring[] pop; KeyCaps.Spring drop = new KeyCaps.Spring(-70, 330, 19) { To = 0 }, slide = new KeyCaps.Spring(0, 420, 27); double t; readonly SpringRun run;
    readonly Rectangle dim = new Rectangle { IsHitTestVisible = false, Visibility = Visibility.Collapsed }; readonly RadialGradientBrush hole = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute }; KeyCaps.Spring x, y, r; bool lit; readonly SpringRun light;
    Stroke live; Point from; bool pulling;

    public SketchLayer()
    {
        UI.Overlay(this, true); Title = "Drawing"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; Stylus.SetIsPressAndHoldEnabled(pad, false); Stylus.SetIsFlicksEnabled(pad, false);
        foreach (var s in new[] { new GradientStop(Color.FromArgb(0, 0, 0, 0), .78), new GradientStop(Color.FromArgb(0x50, 0, 0, 0), .9), new GradientStop(Color.FromArgb(0xB0, 0, 0, 0), 1) }) hole.GradientStops.Add(s); dim.Fill = hole;
        steps = new Sketch.Steps(pad.Strokes); steps.Changed = Marks; pad.Strokes.StrokesChanged += (s, e) => { if (e.Removed.Count > 0) fx.Vanish(e.Removed); if (e.Added.Count > 0 && live == null) fx.Wet(e.Added); };
        strip = Strip(); foreach (UIElement u in new UIElement[] { still, dim, pad, fx, strip }) root.Children.Add(u); Content = root; run = new SpringRun(Move_); light = new SpringRun(Shine); Pick(Pen_); Paint(0); Marks(); slide.Land();

        pad.PreviewMouseLeftButtonDown += (s, e) => { if (tool != Arrow_ && tool != Box_) return; from = e.GetPosition(pad); pulling = true; pad.CaptureMouse(); e.Handled = true; };
        pad.PreviewMouseMove += (s, e) => { if (pulling) Pull(e.GetPosition(pad)); }; pad.PreviewMouseLeftButtonUp += (s, e) => { if (pulling) Let(); }; pad.LostMouseCapture += (s, e) => { if (pulling) Let(); };
        PreviewMouseMove += (s, e) => { if (!lit) return; var p = e.GetPosition(root); x.To = p.X; y.To = p.Y; light.Go(); };
        PreviewMouseWheel += (s, e) => { if (!lit) return; r.To = Math.Max(60, Math.Min(Height * .7, r.To * Math.Pow(1.14, e.Delta / 120.0))); light.Go(); };
        MouseRightButtonUp += (s, e) => { e.Handled = true; End(); };
        SourceInitialized += (s, e) =>
        {
            Sketch.Layer = me = new WindowInteropHelper(this).Handle; HwndSource.FromHwnd(me).AddHook(Keys_); if (Soak.On) return; if (!RegisterHotKey(me, 1, 0x4000, 0x1B)) App.Log("draw: Esc is taken, right-click ends it"); RegisterHotKey(me, 2, 2, 0x5A);
        };
        Loaded += (s, e) => { run.Go(); foreach (var w in Application.Current == null ? new List<Window>() : Application.Current.Windows.OfType<Window>().Where(w => w.Title.StartsWith("Record")).ToList()) { w.Topmost = false; w.Topmost = true; } };   // the recorder's Stop stays above
        DispatcherUnhandledExceptionEventHandler wrong = (s, e) => Close(); Action<bool> moved = far => End(); Dispatcher.UnhandledException += wrong; Scr.Moved += moved;
        Closed += (s, e) => { ending = true; Dispatcher.UnhandledException -= wrong; Scr.Moved -= moved; run.Stop(); light.Stop(); Sketch.Layer = IntPtr.Zero; };
    }
    IntPtr Keys_(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) { if (msg == 0x312) { handled = true; if ((int)w == 1) End(); else Undo(); } return IntPtr.Zero; }
    // the screen is free at once, the picture fades after it
    public void End()
    {
        if (ending) return; ending = true;
        try { UnregisterHotKey(me, 1); UnregisterHotKey(me, 2); Native.SetClickThrough(me, true); Mouse.Capture(null); UI.Animate(root, OpacityProperty, 0, 170); drop.To = -70; run.Go(); var t_ = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(180) }; t_.Tick += (s, e) => { t_.Stop(); Close(); }; t_.Start(); }
        catch (Exception e) { App.Log("draw: " + e.Message); Close(); }
    }

    // ---- drawing ----
    internal int Strokes { get { return pad.Strokes.Count; } }
    public void Undo() { if (!pulling) steps.Back(); }
    public void Clear() { if (pad.Strokes.Count > 0) pad.Strokes.Clear(); }
    DrawingAttributes Look(int kind) { double w = kind == Marker ? 24 : 5; return new DrawingAttributes { Color = colour, Width = w, Height = w, FitToCurve = kind < Arrow_, IsHighlighter = kind == Marker, IgnorePressure = kind == Marker }; }
    void Pull(Point to)
    {
        if ((to - from).Length < 6) return; var pts = tool == Arrow_ ? Sketch.Arrow(from, to, 5, Shut) : Sketch.Box(from, to); if (live != null) { live.StylusPoints = pts; return; }
        live = new Stroke(pts, Look(tool)); steps.Quiet = true; try { pad.Strokes.Add(live); } finally { steps.Quiet = false; }
    }
    void Let()
    {
        pulling = false; pad.ReleaseMouseCapture(); if (live == null) return; var s = live; live = null; steps.Add(new StrokeCollection { s }, new StrokeCollection());
        if (tool == Arrow_) fx.Open(s, from, s.StylusPoints[1].ToPoint()); fx.Wet(new[] { s });
    }
    internal void Samples(double left, double top, double w, double h) { Sample(pad.Strokes, fx, left, top, w, h); }
    internal static void Sample(StrokeCollection on, InkFx fx, double left, double top, double w, double h)
    {
        Func<double, double, Point> at = (a, b) => new Point(left + a * w, top + b * h); var c = Colours; Func<Color, double, bool, DrawingAttributes> look = (k, wide, high) => new DrawingAttributes { Color = k, Width = wide, Height = wide, FitToCurve = true, IsHighlighter = high, IgnorePressure = high };
        var wave = new StylusPointCollection(); for (int i = 0; i <= 40; i++) { var p = at(.02 + i * .0115, .3 - .2 * Math.Sin(i * .42) * (1 - i / 60.0)); wave.Add(new StylusPoint(p.X, p.Y, (float)(.35 + .3 * Math.Sin(i * .2)))); }
        on.Add(new Stroke(wave, look(c[0], 6, false))); on.Add(new Stroke(new StylusPointCollection(new[] { at(.04, .84), at(.25, .82), at(.45, .85) }), look(c[2], 24, true)));
        var arrow = new Stroke(Sketch.Arrow(at(.54, .8), at(.72, .42), 5, Shut), look(c[1], 5, false)); arrow.DrawingAttributes.FitToCurve = false; on.Add(arrow); fx.Open(arrow, at(.54, .8), at(.72, .42));
        var box = new Stroke(Sketch.Box(at(.74, .08), at(.98, .5)), look(c[3], 5, false)); box.DrawingAttributes.FitToCurve = false; on.Add(box); if (on.Count == 4 && !(fx.Parent is Grid)) fx.Wet(on);
    }

    // ---- still and copy ----
    // the screen without this layer: Windows leaves it out of captures for that moment, and nothing changes for the eye
    internal async Task<BitmapSource> Below()
    {
        IntPtr h = me; if (!SetWindowDisplayAffinity(h, 0x11)) throw new InvalidOperationException("the layer can't be left out"); var px = Scr.Px;
        try { return await Task.Run(() => { DwmFlush(); DwmFlush(); DwmFlush(); using (var g = new ScreenGrab(px)) { var b = new byte[g.Size]; g.Take(b, false); var s = BitmapSource.Create(px.Width, px.Height, 96, 96, PixelFormats.Bgr32, null, b, px.Width * 4); s.Freeze(); return (BitmapSource)s; } }); }
        finally { SetWindowDisplayAffinity(h, 0); }
    }
    internal BitmapSource Picture(BitmapSource below)
    {
        var v = new DrawingVisual(); var all = new Rect(0, 0, Width, Height); using (var dc = v.RenderOpen()) { dc.DrawImage(below, all); if (lit) dc.DrawRectangle(hole, null, all); pad.Strokes.Draw(dc); }
        var to = new RenderTargetBitmap(below.PixelWidth, below.PixelHeight, 96 * Scr.K, 96 * Scr.K, PixelFormats.Pbgra32); to.Render(v); to.Freeze(); return to;
    }
    async void Freeze()
    {
        if (busy) return; if (still.Source != null) { still.Source = null; Marks(); return; }
        busy = true; try { var p = await Below(); if (!ending) { still.Source = p; Marks(); } } catch (Exception e) { App.Log("draw: " + e.Message); Osd.Show("\uE783", "Can't freeze the screen", -1); } busy = false;
    }
    async void Copy()
    {
        if (busy) return; busy = true; try { var p = still.Source as BitmapSource ?? await Below(); if (!ending) { Clipboard.SetImage(Picture(p)); Osd.Show("\uE8C8", "Copied", -1); } } catch (Exception e) { App.Log("draw: " + e.Message); Osd.Show("\uE783", "Can't copy it now", -1); } busy = false;
    }

    // ---- spotlight ----
    void Light(bool on)
    {
        if (on == lit) return; lit = on; if (on && dim.Visibility != Visibility.Visible) { var p = System.Windows.Forms.Control.MousePosition; x = new KeyCaps.Spring(p.X / Scr.K - Left, 900, 56); y = new KeyCaps.Spring(p.Y / Scr.K - Top, 900, 56); r = new KeyCaps.Spring(Width * 1.3, 210, 24); dim.Visibility = Visibility.Visible; }
        r.To = on ? 150 : Width * 1.5; light.Go();
    }
    bool Shine(double dt)
    {
        for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); x.Step(d); y.Step(d); r.Step(d); }
        bool rests = new[] { x, y, r }.All(s => Math.Abs(s.To - s.Is) < .3 && Math.Abs(s.V) < 6); if (rests) { x.Land(); y.Land(); r.Land(); } hole.Center = hole.GradientOrigin = new Point(x.Is, y.Is); hole.RadiusX = hole.RadiusY = Math.Max(20, r.Is); if (!lit && r.Is > Width * 1.25) { dim.Visibility = Visibility.Collapsed; return false; } return !rests;
    }

    // ---- the strip ----
    Border Strip()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }; Action<UIElement, string, Action> add = (what, tip, act) => { var s = new ScaleTransform(1, 1); what.RenderTransform = what.RenderTransform is RotateTransform ? (Transform)new TransformGroup { Children = { what.RenderTransform, s } } : s; what.RenderTransformOrigin = new Point(.5, .5); var b = UI.Clickable(what, 12, act, tip); b.Width = Cell; b.Height = Cell; cells.Add(b); sizes.Add(s); row.Children.Add(b); };
        Action line = () => row.Children.Add(new Border { Width = 1, Height = 20, Background = UI.B(0x30FFFFFF), Margin = new Thickness(7, 0, 7, 0) });
        var tools = new[] { "\uE70F|Pen", "\uE7E6|Marker", "\uE72A|Arrow", "\uE739|Box", "\uE75C|Eraser", "\uE706|Spotlight, the wheel changes its size" };
        for (int i = 0; i < tools.Length; i++) { int n = i; var g = UI.Glyph(tools[i].Substring(0, 1), 16, UI.White); if (i == Arrow_) g.RenderTransform = new RotateTransform(-45); add(g, tools[i].Substring(2), () => Pick(n)); }
        line(); var names = new[] { "Your colour", "Red", "Yellow", Colours[3] == Colors.White ? "White" : "Blue", "Black" }; for (int i = 0; i < 5; i++) { int n = i; add(new Ellipse { Width = 16, Height = 16, Fill = new SolidColorBrush(Colours[i]), Stroke = UI.B(0x90FFFFFF), StrokeThickness = 1 }, names[i], () => Paint(n)); }
        line(); foreach (var a in new[] { Tuple.Create("\uE7A7", "Undo", (Action)Undo), Tuple.Create("\uE74D", "Clear", (Action)Clear), Tuple.Create("\uE769", "Freeze the screen", (Action)Freeze), Tuple.Create("\uE8C8", "Copy as a picture", (Action)Copy), Tuple.Create("\uE711", "Close", (Action)End) }) add(UI.Glyph(a.Item1, 15, UI.White), a.Item2, a.Item3);
        pop = cells.Select(c => new KeyCaps.Spring(.4, 480, 20) { To = 1 }).ToArray(); foreach (var c in cells) c.Opacity = 0;
        var chosen = new Border { Width = Cell, Height = Cell, CornerRadius = new CornerRadius(12), Background = UI.AccentSoft, BorderBrush = UI.B(0x38FFFFFF), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = mark };
        var glass = new LinearGradientBrush(Theme.Shade(Theme.Accent, -.7, 0xF2), Theme.Shade(Theme.Accent, -.86, 0xF6), 90); glass.Freeze(); var edge = new LinearGradientBrush(Color.FromArgb(0x5A, 255, 255, 255), Color.FromArgb(0x12, 255, 255, 255), 90); edge.Freeze();
        return new Border { Background = glass, BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 46, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Arrow, Child = new Grid { Children = { chosen, row } }, RenderTransform = new TransformGroup { Children = { swing, hang } } };
    }
    public void Pick(int n)
    {
        if (pulling) return; tool = n; pad.EditingMode = n < Arrow_ ? InkCanvasEditingMode.Ink : n == Eraser ? InkCanvasEditingMode.EraseByStroke : InkCanvasEditingMode.None; if (n < Arrow_) pad.DefaultDrawingAttributes = Look(n);
        pad.Cursor = n == Spot ? Cursors.Arrow : Cursors.Cross; Light(n == Spot); slide.To = n * Cell; run.Go();
    }
    void Paint(int n) { colour = Colours[n]; for (int i = 0; i < 5; i++) pop[6 + i].To = i == n ? 1.4 : 1; if (tool < Arrow_) pad.DefaultDrawingAttributes = Look(tool); else if (tool >= Eraser) Pick(Pen_); run.Go(); }
    void Marks() { UI.Animate((FrameworkElement)cells[11].Child, OpacityProperty, steps.Count > 0 ? 1 : .35, 150); UI.Animate((FrameworkElement)cells[12].Child, OpacityProperty, pad.Strokes.Count > 0 ? 1 : .35, 150); cells[13].Background = still.Source != null ? UI.AccentSoft : Brushes.Transparent; }
    bool Move_(double dt)
    {
        t += dt; bool on = false; for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); drop.Step(d); slide.Step(d); for (int i = 0; i < pop.Length; i++) if (t > .05 + i * .02) pop[i].Step(d); }
        for (int i = 0; i < pop.Length; i++) { bool came = t > .05 + i * .02; if (came && pop[i].Rests) pop[i].Land(); else on = true; sizes[i].ScaleX = sizes[i].ScaleY = pop[i].Is; if (came) cells[i].Opacity = Math.Min(1, Math.Max(cells[i].Opacity, (pop[i].Is - .4) * 2.5)); }
        if (drop.Rests) drop.Land(); else on = true; if (slide.Rests) slide.Land(); else on = true; hang.Y = drop.Is; swing.ScaleY = 1 + drop.Is / 160; mark.X = slide.Is; strip.Opacity = Math.Min(1, 1 + drop.Is / 60); return on;
    }
    internal FrameworkElement Posed(bool spot)
    {
        run.Stop(); light.Stop(); Width = 900; Height = 420; for (int i = 0; i < 300; i++) Move_(.02); if (spot) { Pick(Spot); light.Stop(); x.Is = x.To = 380; y.Is = y.To = 260; r.Is = r.To = 120; Shine(0); for (int i = 0; i < 100; i++) Move_(.02); } run.Stop();
        Samples(90, 130, 700, 260); for (int i = 0; i < 100; i++) fx.Step(.02); Content = null; root.Width = 900; root.Height = 420; root.Background = App.Dusk_; return root;
    }
}
