using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Your favourite apps and panels in a ring of glass around the cursor. Point at one and click, or press its number.
static class Ring
{
    public const int Most = 10; const string First = "panel:search|panel:clipboard|panel:tools|panel:calendar|panel:emoji|panel:shelf";
    public static List<string> Items { get { return Settings.Get("ring.items", First).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Where(Known).Take(Most).ToList(); } set { Settings.Set("ring.items", string.Join("|", value.Distinct())); } }
    static MyKeys.Panel Panel_(string i) { return MyKeys.Panels.FirstOrDefault(p => "panel:" + p.Id == i); }
    static bool Known(string i) { return i.StartsWith("panel:") ? i != "panel:ring" && Panel_(i) != null : i.StartsWith("app:") && AppId.Exists(i.Substring(4)); }
    public static string Name(string i) { var p = Panel_(i); return p != null ? p.Name : DockBar.NameOf(i.Substring(4)); }
    public static UIElement Look(string i, double size) { var p = Panel_(i); if (p != null) { var g = UI.Glyph(p.Glyph, size * .72, UI.White); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; return g; } var img = new Image { Width = size, Height = size, Source = ShellIcon.Get(i.Substring(4), (int)(size * 1.6 * Scr.K)) }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); return img; }
    public static void Go(string i) { var p = Panel_(i); if (p != null) p.Open(); else DockBar.Go(i.Substring(4)); }
    static RingWindow open; public static void Toggle() { if (open != null) { open.Leave(); return; } open = new RingWindow(); var me = open; me.Closed += (s, e) => { if (open == me) open = null; }; me.Show(); }

    // the piece of the ring at a direction: 0 is up, clockwise; -1 in the middle
    internal static int At(double x, double y, int n, double hole) { if (n == 0 || x * x + y * y < hole * hole) return -1; double a = Math.Atan2(x, -y) / (2 * Math.PI) * n; return ((int)Math.Round(a) % n + n) % n; }
}

class RingWindow : Window
{
    const double S = 440, R = 142, Hole = 46; readonly List<string> items = Ring.Items; readonly List<Border> disks = new List<Border>(); readonly List<ScaleTransform> sizes = new List<ScaleTransform>(); readonly List<TranslateTransform> spots = new List<TranslateTransform>(); readonly double[] out_, vo, grow, vg; readonly TextBlock name = UI.Text("", 13, UI.White, FontWeights.SemiBold); readonly System.Windows.Shapes.Path beam = new System.Windows.Shapes.Path { Fill = UI.B(0x30FFFFFF), IsHitTestVisible = false }; readonly SpringRun run; int over = -1; bool leaving; double t, turn; readonly Grid stage = new Grid { Width = S, Height = S }; readonly Border plate, hub;
    public RingWindow()
    {
        UI.Overlay(this, false); Title = "Ring"; Width = Height = S; var c = System.Windows.Forms.Control.MousePosition; double k = Scr.K; Left = Math.Max(Scr.L - 60, Math.Min(Scr.R - S + 60, c.X / k - S / 2)); Top = Math.Max(Scr.T - 60, Math.Min(Scr.B - S + 60, c.Y / k - S / 2)); int n = items.Count; out_ = new double[n]; vo = new double[n]; grow = Enumerable.Repeat(1.0, n).ToArray(); vg = new double[n];
        double wide = 2 * R + 92; plate = new Border { Width = wide, Height = wide, CornerRadius = new CornerRadius(wide / 2), Background = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xE8, 0x2C, 0x2C, 0x32), 0), new GradientStop(Color.FromArgb(0xD8, 0x24, 0x24, 0x2A), .8), new GradientStop(Color.FromArgb(0xE8, 0x34, 0x34, 0x3C), 1) }), BorderBrush = Mat.Down(Color.FromArgb(0x80, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255)), BorderThickness = new Thickness(1.2), RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(.3, .3) }; stage.Children.Add(plate); stage.Children.Add(beam);
        for (int i = 0; i < n; i++) { var size = new ScaleTransform(0, 0); var at = new TranslateTransform(); var d = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(29), Background = Mat.Down(Color.FromArgb(0x55, 255, 255, 255), Color.FromArgb(0x1E, 255, 255, 255)), BorderBrush = UI.B(0x50FFFFFF), BorderThickness = new Thickness(1), Child = Ring.Look(items[i], 30), RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { size, at } }, IsHitTestVisible = false }; System.Windows.Automation.AutomationProperties.SetName(d, Ring.Name(items[i])); sizes.Add(size); spots.Add(at); disks.Add(d); stage.Children.Add(d); }
        name.TextWrapping = TextWrapping.Wrap; name.TextAlignment = TextAlignment.Center; name.HorizontalAlignment = HorizontalAlignment.Center; name.VerticalAlignment = VerticalAlignment.Center; name.MaxWidth = 84; hub = new Border { Width = 96, Height = 96, CornerRadius = new CornerRadius(48), Background = UI.B(0x40000000), Child = name, Cursor = Cursors.Hand, ToolTip = "Choose what is in the ring" }; stage.Children.Add(hub); stage.Background = Brushes.Transparent; Content = stage; Say();
        MouseMove += (s, e) => { var p = e.GetPosition(stage); double x = p.X - S / 2, y = p.Y - S / 2; Over(Math.Sqrt(x * x + y * y) > R + 60 ? -1 : Ring.At(x, y, n, Hole)); }; MouseLeftButtonUp += (s, e) => { var p = e.GetPosition(stage); double x = p.X - S / 2, y = p.Y - S / 2; if (Math.Sqrt(x * x + y * y) < Hole) { Leave(); App.Open(new RingEdit()); } else if (over >= 0) Pick(over); else Leave(); }; MouseRightButtonUp += (s, e) => Leave();
        KeyDown += (s, e) => { if (e.Key == Key.Escape) Leave(); int q = e.Key >= Key.D1 && e.Key <= Key.D9 ? e.Key - Key.D1 : e.Key == Key.D0 ? 9 : e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9 ? e.Key - Key.NumPad1 : -1; if (q >= 0 && q < n) Pick(q); if (n > 0 && (e.Key == Key.Right || e.Key == Key.Down)) Over((over + 1) % n); if (n > 0 && (e.Key == Key.Left || e.Key == Key.Up)) Over((over + n - (over < 0 ? 0 : 1)) % n); if ((e.Key == Key.Enter || e.Key == Key.Space) && over >= 0) Pick(over); }; Deactivated += (s, e) => Leave();
        run = new SpringRun(Step); Loaded += (s, e) => { if (!App.Shooting) { Activate(); Focus(); } run.Go(); }; Closed += (s, e) => run.Stop(); if (!Motions.Any) { t = 9; for (int i = 0; i < n; i++) out_[i] = 1; Pose(1); }
    }
    void Say() { name.Text = over < 0 ? items.Count == 0 ? "Click to fill the ring" : "" : Ring.Name(items[over]); if (over < 0 && items.Count > 0) { hub.Child = UI.Glyph("\uE713", 17, UI.Grey); ((FrameworkElement)hub.Child).HorizontalAlignment = HorizontalAlignment.Center; ((FrameworkElement)hub.Child).VerticalAlignment = VerticalAlignment.Center; } else hub.Child = name; }
    void Over(int i) { if (i == over || leaving) return; over = i; Say(); Cursor = i >= 0 ? Cursors.Hand : null; run.Go(); }
    void Pick(int i) { if (leaving) return; string what = items[i]; Leave(); Dispatcher.BeginInvoke(new Action(() => Ring.Go(what)), DispatcherPriority.Background); }
    public void Leave() { if (leaving) return; leaving = true; if (!Motions.Any) { Dispatcher.BeginInvoke(new Action(Close)); return; } t = 0; IsHitTestVisible = false; run.Go(); }
    void Pose(double p) { var z = (ScaleTransform)plate.RenderTransform; z.ScaleX = z.ScaleY = .3 + .7 * p; plate.Opacity = Math.Min(1, p * 1.4); hub.Opacity = p; int n = disks.Count; for (int i = 0; i < n; i++) { double a = (double)i / n * 2 * Math.PI + (1 - out_[i]) * (Motions.Full ? -1.5 : 0), far = R * out_[i]; spots[i].X = Math.Sin(a) * far; spots[i].Y = -Math.Cos(a) * far; sizes[i].ScaleX = sizes[i].ScaleY = Math.Max(0, out_[i]) * grow[i]; disks[i].Opacity = Math.Max(0, Math.Min(1, out_[i] * 1.5)); } }
    double plate_, vp;
    bool Step(double dt)
    {
        t += dt; double to = leaving ? 0 : 1; bool more = false; vp += ((to - plate_) * 260 - vp * Motions.Brake(260, leaving ? 32 : 19)) * dt; plate_ += vp * dt; if (Math.Abs(to - plate_) + Math.Abs(vp) > .004) more = true;
        for (int i = 0; i < out_.Length; i++) { double wait = leaving ? 0 : .02 + i * .022, goal = t > wait ? to : 1 - to; vo[i] += ((goal - out_[i]) * 230 - vo[i] * Motions.Brake(230, leaving ? 30 : 17)) * dt; out_[i] += vo[i] * dt; double g = i == over && !leaving ? 1.32 : 1; vg[i] += ((g - grow[i]) * 420 - vg[i] * Motions.Brake(420, 22)) * dt; grow[i] += vg[i] * dt; if (Math.Abs(goal - out_[i]) + Math.Abs(vo[i]) + Math.Abs(g - grow[i]) + Math.Abs(vg[i]) > .006 || t < wait) more = true; }
        Pose(Math.Max(0, plate_)); if (over >= 0 && !leaving) { double want = 360.0 * over / disks.Count, diff = ((want - turn) % 360 + 540) % 360 - 180; turn += diff * Math.Min(1, dt * 18); if (Math.Abs(diff) > .3) more = true; beam.Data = Wedge(turn, 360.0 / disks.Count); beam.Opacity = Math.Min(1, beam.Opacity + dt * 8); } else beam.Opacity = Math.Max(0, beam.Opacity - dt * 9);
        if (leaving && (plate_ < .06 || t > .5)) { Dispatcher.BeginInvoke(new Action(() => { try { Close(); } catch (InvalidOperationException) { } })); return false; } return more || beam.Opacity > 0 && over < 0;
    }
    static Geometry Wedge(double mid, double wide) { double h = Math.Min(wide / 2, 60), m = S / 2; Func<double, double, Point> on = (a, r) => new Point(m + Math.Sin(a * Math.PI / 180) * r, m - Math.Cos(a * Math.PI / 180) * r); double a1 = mid - h, a2 = mid + h, r1 = Hole + 6, r2 = R + 40; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(on(a1, r1), true, true); c.LineTo(on(a1, r2), true, true); c.ArcTo(on(a2, r2), new Size(r2, r2), 0, h > 90, SweepDirection.Clockwise, true, true); c.LineTo(on(a2, r1), true, true); c.ArcTo(on(a1, r1), new Size(r1, r1), 0, h > 90, SweepDirection.Counterclockwise, true, true); } g.Freeze(); return g; }
    internal void Try(int i) { Over(i); }
}

class RingEdit : DropPanel
{
    readonly WrapPanel now = new WrapPanel(), more = new WrapPanel();
    public RingEdit() : base(500)
    {
        Title = "The ring"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("The ring")); var says = UI.Text("In it now, clockwise from the top. Click one to take it out.", 12, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(2, 0, 0, 8); Body.Children.Add(says); Body.Children.Add(now); var add = UI.Text("Click to add. Up to " + Ring.Most + ".", 12, UI.Grey, FontWeights.Normal); add.Margin = new Thickness(2, 12, 0, 8); Body.Children.Add(add); Body.Children.Add(new ScrollViewer { Content = more, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var foot = UI.Text("Open it with ring in the search bar, or give it a shortcut of your own in Settings > Shortcuts.", 12, UI.Grey, FontWeights.Normal); foot.TextWrapping = TextWrapping.Wrap; foot.Margin = new Thickness(2, 10, 0, 0); Body.Children.Add(foot); Fill();
    }
    static Border Chip(string i, Action a) { var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 6, 12, 6) }; row.Children.Add(new Border { Width = 20, Height = 20, Child = Ring.Look(i, 20) }); var t = UI.Text(Ring.Name(i), 12.5, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(8, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; t.MaxWidth = 130; t.TextTrimming = TextTrimming.CharacterEllipsis; row.Children.Add(t); var b = UI.Clickable(row, 15, a, null); b.Background = UI.Tile; b.Margin = new Thickness(0, 0, 6, 6); return b; }
    void Fill()
    {
        now.Children.Clear(); more.Children.Clear(); var l = Ring.Items; foreach (var x in l) { string i = x; now.Children.Add(Chip(i, () => { Ring.Items = l.Where(y => y != i).ToList(); Fill(); })); }
        foreach (var x in DockBar.Pins().Select(a => "app:" + a).Concat(MyKeys.Panels.Where(p => p.Id != "ring").Select(p => "panel:" + p.Id)).Where(y => !l.Contains(y))) { string i = x; more.Children.Add(Chip(i, () => { if (l.Count >= Ring.Most) { Osd.Show("\uE783", "Up to " + Ring.Most, -1); return; } Ring.Items = l.Concat(new[] { i }).ToList(); Fill(); })); }
    }
}

// Ctrl twice, with nothing between: the light goes down and rings run together where the cursor is.
class FindCursor : Window
{
    static FindCursor open; static int taps; static long at; static bool down;
    // from the keyboard hook, for every key: quick, and only counts. Two short presses of the same Ctrl within half a second
    internal static bool Tap(int vk, bool press, long ms) { bool ctrl = vk == 0xA2 || vk == 0xA3 || vk == 0x11; if (!ctrl) { taps = 0; down = false; return false; } if (press) { if (down) return false; down = true; if (ms - at > 480) taps = 0; at = ms; return false; } bool held = !down || ms - at > 260; down = false; if (held) { taps = 0; return false; } if (++taps < 2) return false; taps = 0; return true; }
    public static void Key(int vk, bool press) { if (Tap(vk, press, Environment.TickCount) && Settings.Bool("cursor.find", true) && Settings.Enabled) App.UI.BeginInvoke(new Action(() => { if (!Native.ForegroundIsFullscreen()) Show_(); })); }
    internal static void Show_() { if (open != null) return; open = new FindCursor(); open.Closed += (s, e) => open = null; open.Show(); }
    readonly SpringRun run; double t; readonly Light light = new Light();
    FindCursor() { UI.Overlay(this, true); Title = "Cursor"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; Content = light; IsHitTestVisible = false; SourceInitialized += (s, e) => Native.MakeClickThrough(new System.Windows.Interop.WindowInteropHelper(this).Handle); run = new SpringRun(dt => { t += dt; var p = System.Windows.Forms.Control.MousePosition; light.At = new Point(p.X / Scr.K - Left, p.Y / Scr.K - Top); light.T = t; light.InvalidateVisual(); if (t < 1.35) return true; Dispatcher.BeginInvoke(new Action(Close)); return false; }); Loaded += (s, e) => run.Go(); Closed += (s, e) => run.Stop(); }
    class Light : FrameworkElement
    {
        public Point At; public double T;
        protected override void OnRender(DrawingContext d)
        {
            double k = Math.Min(1, T * 6) * Math.Min(1, Math.Max(0, (1.35 - T) * 4)), e = 1 - Math.Pow(1 - Math.Min(1, T / .75), 3), r = 90 + 700 * (1 - e); var g = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), .62), new GradientStop(Color.FromArgb((byte)(150 * k), 0, 0, 0), 1) }) { MappingMode = BrushMappingMode.Absolute, Center = At, GradientOrigin = At, RadiusX = r, RadiusY = r }; d.DrawRectangle(g, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (!Motions.Any) return;
            for (int i = 0; i < 3; i++) { double p = Math.Max(0, Math.Min(1, (T - i * .13) / .62)); if (p <= 0 || p >= 1) continue; double q = Math.Pow(1 - p, 2.2); d.DrawEllipse(null, new Pen(new SolidColorBrush(i == 1 ? UI.Accent.Color : Colors.White) { Opacity = Math.Min(1, p * 2.4) * .85 }, 2 + q * 5), At, 26 + q * 330, 26 + q * 330); } double hit = Math.Max(0, 1 - Math.Abs(T - .86) * 5); if (hit > 0) d.DrawEllipse(null, new Pen(new SolidColorBrush(Colors.White) { Opacity = hit }, 3), At, 30 + (1 - hit) * 16, 30 + (1 - hit) * 16);
        }
    }
}
