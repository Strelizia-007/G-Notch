using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Hold a thing in front of the camera: the screen lights it, goes dark to see how much of that is the room's own light, and what is left is the thing's own colour. The whole screen then takes it on.
class HoldUp : Big
{
    // ---- the sums ----
    static readonly double[] Lin = Enumerable.Range(0, 256).Select(i => i / 255.0 <= .04045 ? i / 255.0 / 12.92 : Math.Pow((i / 255.0 + .055) / 1.055, 2.4)).ToArray();
    static byte Back(double x) { x = Math.Max(0, Math.Min(1, x)); return (byte)Math.Round(255 * (x <= .0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - .055)); }
    static double Y(byte[] p, int i) { return .0722 * Lin[p[i]] + .7152 * Lin[p[i + 1]] + .2126 * Lin[p[i + 2]]; }
    // both pictures as blue, green, red, nothing. What is near takes most of the screen's light, so the pixels that changed most are the thing
    internal static Color Real(byte[] lit, byte[] dark)
    {
        int n = Math.Min(lit.Length, dark.Length) / 4; var all = Enumerable.Range(0, n).Select(i => i * 4).ToList();
        var ratio = all.Where(i => Y(lit, i) > .004).Select(i => Y(dark, i) / Y(lit, i)).OrderBy(x => x).ToList(); double k = ratio.Count == 0 ? 1 : Math.Max(1, ratio[(int)(ratio.Count * .9)]);   // the camera opened up in the dark: what only the room lights tells by how much
        var near = all.OrderByDescending(i => Y(lit, i) - Y(dark, i) / k).Take(Math.Max(1, n / 5)).ToList(); var a = new double[3]; var l = new double[3]; foreach (int i in near) for (int c = 0; c < 3; c++) { l[c] += Lin[lit[i + c]]; a[c] += Math.Max(0, Lin[lit[i + c]] - Lin[dark[i + c]] / k); }
        if (a.Sum() < l.Sum() * .12) a = l; double s = a.Max() <= 0 ? 0 : l.Max() / a.Max() / near.Count; return Color.FromRgb(Back(a[2] * s), Back(a[1] * s), Back(a[0] * s));
    }
    static readonly KeyValuePair<string, Color>[] Known = typeof(Colors).GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.Name != "Transparent").Select(p => new KeyValuePair<string, Color>(p.Name, (Color)p.GetValue(null, null))).ToArray();
    internal static string Called(Color c)
    {
        string s = Known.OrderBy(x => { double r = (x.Value.R + c.R) / 2.0, dr = x.Value.R - c.R, dg = x.Value.G - c.G, db = x.Value.B - c.B; return (2 + r / 256) * dr * dr + 4 * dg * dg + (2 + (255 - r) / 256) * db * db; }).First().Key; s = Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " "); return s[0] + s.Substring(1).ToLower();
    }

    // ---- the window ----
    readonly SolidColorBrush light = new SolidColorBrush(Colors.White), ink = new SolidColorBrush(Color.FromRgb(20, 20, 22)); readonly Wave wave = new Wave(); readonly TextBlock says, more; readonly Border bar, line; readonly StackPanel middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; readonly Grid found = new Grid { Visibility = Visibility.Collapsed };
    Eye eye; BitmapSource last; byte[] first; byte[] before; int still, run; bool busy, done, broke; DateTime opened = DateTime.UtcNow; Color got;
    public static void Start() { App.Open(new HoldUp(null)); }
    public HoldUp(Color? demo) : base("Hold it up")
    {
        Room.Background = light; Room.Children.Add(wave); says = new TextBlock { FontSize = 34, FontWeight = FontWeights.SemiBold, Foreground = ink, TextAlignment = TextAlignment.Center }; more = new TextBlock { FontSize = 15, Foreground = ink, Opacity = .55, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 10, 0, 0), LineHeight = 23 };
        line = new Border { Height = 2.5, CornerRadius = new CornerRadius(1.5), Background = ink, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; bar = new Border { Width = 260, Height = 2.5, Margin = new Thickness(0, 22, 0, 0), Child = line, Opacity = 0 }; middle.Children.Add(says); middle.Children.Add(more); middle.Children.Add(bar); Room.Children.Add(middle); Room.Children.Add(found);
        Ready(); MouseLeftButtonUp += (s, e) => { if (!e.Handled) Go(); }; KeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Enter) Go(); else if (done && e.Key == Key.C) ColourPanel.Copy(ColourPanel.Hex(got)); else if (done && e.Key == Key.W) Wall(); else if (done && e.Key == Key.A) Tint(); else if (done && e.Key == Key.S) More(); };
        Loaded += async (s, e) => { if (demo.HasValue) { await Task.Delay(500); Show(demo.Value); return; } eye = new Eye((b, c) => { last = b; Watch(); }, 90); var mine = eye; try { await mine.Open(); } catch (Exception x) { App.Log("camera: " + x.Message); broke = true; says.Text = "No picture from the camera"; more.Text = x is UnauthorizedAccessException ? "Windows doesn't let apps use the camera. Turn it on in Settings > Privacy > Camera." : x is InvalidOperationException ? x.Message : "Another app may be using it."; } };
    }
    protected override void Leaving() { run++; if (eye != null) eye.Dispose(); }
    protected override void OnClosed(EventArgs e) { Leaving(); base.OnClosed(e); }
    void Ready() { says.Text = "Hold something up to the camera"; more.Text = "Close to it, at the top of the screen. The screen lights it, then shows its colour.\nIt starts by itself, or press Space. Nothing is saved."; bar.Opacity = 0; first = null; still = 0; opened = DateTime.UtcNow; }

    // the middle of the last picture, made small
    byte[] Small() { var b = last; if (b == null) return null; int w = b.PixelWidth, h = b.PixelHeight; double k = Math.Min(1, 96.0 / (w * .6)); var t = new TransformedBitmap(new CroppedBitmap(b, new Int32Rect(w / 5, h / 5, w * 3 / 5, h * 3 / 5)), new ScaleTransform(k, k)); var p = new byte[t.PixelWidth * t.PixelHeight * 4]; t.CopyPixels(p, t.PixelWidth * 4, 0); return p; }
    internal static double Apart(byte[] a, byte[] b) { if (a == null || b == null || a.Length != b.Length || a.Length == 0) return 0; long s = 0; for (int i = 0; i < a.Length; i++) if (i % 4 != 3) s += Math.Abs(a[i] - b[i]); return s / (a.Length * .75); }
    // starts by itself once something new is in front of the camera and held still
    void Watch() { if (busy || done || Going || (DateTime.UtcNow - opened).TotalSeconds < 1.6) return; var p = Small(); if (first == null) { first = before = p; return; } still = Apart(p, first) > 34 && Apart(p, before) < 9 ? still + 1 : 0; before = p; if (still >= 4) Go(); }

    void Turn(Color back, Color text, int ms) { var d = TimeSpan.FromMilliseconds(Motions.Any ? ms : 0); light.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(back, d)); ink.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(text, d)); }
    void Step(string s, double to, int ms) { says.Text = s; more.Text = ""; bar.Opacity = 1; line.BeginAnimation(WidthProperty, new DoubleAnimation(260 * to, TimeSpan.FromMilliseconds(ms))); }
    static readonly Color Night = Color.FromRgb(20, 20, 22);
    async void Go()
    {
        if (busy || Going || broke || eye == null && !done) return; busy = true; int mine = ++run;
        try
        {
            if (done) { done = false; UI.Animate(found, OpacityProperty, 0, 160); wave.Turn(got, false); await Task.Delay(Motions.Any ? 620 : 10); found.Visibility = Visibility.Collapsed; middle.BeginAnimation(OpacityProperty, null); middle.Opacity = 1; Ready(); if (mine != run) return; busy = false; return; }
            for (int i = 0; i < 20 && last == null; i++) await Task.Delay(100); if (mine != run) return; if (last == null) { Ready(); return; }
            line.BeginAnimation(WidthProperty, null); line.Width = 0; Step("Lighting it", .4, 900); Turn(Colors.White, Night, 80); await Task.Delay(950); if (mine != run) return; var lit = Small();
            Step("Reading the room", .75, 480); Turn(Colors.Black, Colors.White, 60); await Task.Delay(480); if (mine != run) return; var dark = Small();
            Step("Reading its colour", 1, 420); Turn(Colors.White, Night, 160); var c = await Task.Run(() => Real(lit, dark)); await Task.Delay(480); if (mine != run) return; says.Text = "Got it"; await Task.Delay(260); if (mine != run) return; Show(c);
        }
        finally { if (mine == run) busy = false; }
    }

    // ---- the colour ----
    void Show(Color c)
    {
        got = c; done = true; if (eye != null) { ColourPanel.Keep(c); if (App.Tracing) App.Log("holdup: " + ColourPanel.Hex(c)); } var on = ColourPanel.Contrast(c, Colors.White) > 2.6 ? Colors.White : Night; var b = new SolidColorBrush(on); UI.Animate(middle, OpacityProperty, 0, 200); wave.Turn(c, true); found.Children.Clear(); found.BeginAnimation(OpacityProperty, null); found.Opacity = 1; found.Visibility = Visibility.Visible;
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(64, 0, 0, 58) }; string hex = ColourPanel.Hex(c); var code = new StackPanel { Orientation = Orientation.Horizontal }; int at = 0;
        foreach (char ch in hex) { var t = new TextBlock { Text = ch.ToString(), FontSize = 92, FontWeight = FontWeights.Bold, Foreground = b }; code.Children.Add(t); Rise(t, 420 + 45 * at++, 60); }
        var name = new TextBlock { Text = Called(c) + "   \u00B7   " + ColourPanel.Code(c, 1) + "   \u00B7   " + DateTime.Now.ToString("d MMM") + ", " + DateTime.Now.ToString("t"), FontSize = 17, Foreground = b, Opacity = .85, Margin = new Thickness(5, 0, 0, 0) }; left.Children.Add(code); left.Children.Add(name); Rise(name, 760, 26, .85); found.Children.Add(left);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 56, 66) }; int k = 0;
        Action<string, string, Action> add = (g, s, act) => { var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 11, 18, 11) }; var i = UI.Glyph(g, 15, b); i.Margin = new Thickness(0, 0, 9, 0); p.Children.Add(i); p.Children.Add(UI.Text(s, 14, b, FontWeights.SemiBold)); var tile = UI.Clickable(p, 21, act, null); var glass = new SolidColorBrush(Color.FromArgb(38, on.R, on.G, on.B)); var lit = new SolidColorBrush(Color.FromArgb(76, on.R, on.G, on.B)); tile.Background = glass; tile.MouseEnter += (x, e) => tile.Background = lit; tile.MouseLeave += (x, e) => tile.Background = glass; tile.BorderBrush = new SolidColorBrush(Color.FromArgb(60, on.R, on.G, on.B)); tile.BorderThickness = new Thickness(1); var hold = new Border { Child = tile, Margin = new Thickness(8, 0, 0, 0) }; hold.MouseLeftButtonUp += (x, e) => e.Handled = true; row.Children.Add(hold); Rise(hold, 820 + 70 * k++, 40); };
        add("\uE8C8", "Copy", () => ColourPanel.Copy(hex)); add("\uE91B", "Wallpaper", Wall); add("\uE790", "Accent", Tint); add("\uEF3C", "Shades", More); add("\uE72C", "Again", Go); found.Children.Add(row);
        if (eye != null) try { ClipHistory.Ignore = true; Clipboard.SetText(hex); } catch (Exception) { } finally { ClipHistory.Ignore = false; }
        var pill = new Border { Background = new SolidColorBrush(Color.FromArgb(46, on.R, on.G, on.B)), CornerRadius = new CornerRadius(16), Padding = new Thickness(16, 7, 16, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "\u2713  Copied " + hex, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = b } }; found.Children.Add(pill); Rise(pill, 900, 20);
    }
    static void Rise(FrameworkElement e, int wait, double from, double full = 1)
    {
        if (!Motions.Any) { e.Opacity = full; return; } var m = new TranslateTransform(0, from); e.RenderTransform = m; e.Opacity = 0; var w = TimeSpan.FromMilliseconds(wait);
        m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Motions.Full ? from : from / 4, 0, TimeSpan.FromMilliseconds(620)) { BeginTime = w, EasingFunction = Motions.Full ? (IEasingFunction)new BackEase { Amplitude = .55, EasingMode = EasingMode.EaseOut } : new CubicEase() }); e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, full, TimeSpan.FromMilliseconds(260)) { BeginTime = w });
    }
    void Tint() { Theme.Keep(ColourPanel.Hex(got)); Osd.Show("\uE790", "Accent is " + ColourPanel.Hex(got), -1); }
    void More() { var c = got; Leave(); App.Open(new ColourPanel(c)); }
    async void Wall()
    {
        string at = Path.Combine(Path.GetTempPath(), "germu-colour-" + Guid.NewGuid().ToString("N") + ".png"); var pic = Paint(got, 1920, 1080); Leave(); Osd.Show("\uE91B", "Painting your wallpaper\u2026", -1);
        try { using (var f = File.Create(at)) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(pic)); p.Save(f); } string wrong = await Walls.Own(at); Osd.Show("\uE91B", wrong ?? Called(got) + " is on your desktop", -1); }
        catch (Exception e) { App.Log("colour wallpaper: " + e.Message); Osd.Show("\uE91B", "That didn't work", -1); }
        try { File.Delete(at); } catch (IOException) { }
    }
    static Color Mix(Color c, Color to, double t) { return Color.FromRgb((byte)(c.R + (to.R - c.R) * t), (byte)(c.G + (to.G - c.G) * t), (byte)(c.B + (to.B - c.B) * t)); }
    // soft light from the top and two glows; a little grain, or a plain colour shows steps
    internal static BitmapSource Paint(Color c, int w, int h)
    {
        var d = new DrawingVisual(); using (var g = d.RenderOpen())
        {
            var all = new Rect(0, 0, w, h); g.DrawRectangle(new LinearGradientBrush(Mix(c, Colors.White, .22), Mix(c, Colors.Black, .38), 72), null, all);
            Action<double, double, double, Color, byte> glow = (x, y, r, k, a) => g.DrawRectangle(new RadialGradientBrush(Color.FromArgb(a, k.R, k.G, k.B), Color.FromArgb(0, k.R, k.G, k.B)) { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = r, RadiusY = r * w / h }, null, all);
            glow(.2, .12, .6, Mix(c, Colors.White, .6), 120); glow(.86, .9, .62, Mix(c, Colors.Black, .6), 130); glow(.72, .3, .34, Mix(c, Colors.White, .4), 70);
        }
        var t = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); t.Render(d); var p = new byte[w * h * 4]; t.CopyPixels(p, w * 4, 0); var r2 = new Random(7); for (int i = 0; i < p.Length; i += 4) { int n = r2.Next(-3, 4); for (int k = 0; k < 3; k++) p[i + k] = (byte)Math.Max(0, Math.Min(255, p[i + k] + n)); } var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, w * 4); b.Freeze(); return b;
    }

    // the colour runs out from the camera like a drop in water, and back into it
    class Wave : FrameworkElement
    {
        Color c; bool open; double p, clock; readonly SpringRun go; public Wave() { IsHitTestVisible = false; go = new SpringRun(dt => { clock += dt; double to = open ? 1 : 0; p = open ? Math.Min(1, p + dt / 1.15) : Math.Max(0, p - dt / .6); InvalidateVisual(); return p != to; }); }
        public void Turn(Color x, bool on) { c = x; open = on; if (!Motions.Full) p = on ? 1 : 0; InvalidateVisual(); go.Go(); }
        protected override void OnRender(DrawingContext g)
        {
            if (p <= 0) return; double w = ActualWidth, h = ActualHeight, e = 1 - Math.Pow(1 - p, 2.6), far = Math.Sqrt(w * w / 4 + h * h) * 1.12, r = e * far; var b = new LinearGradientBrush { StartPoint = new Point(.5, 0), EndPoint = new Point(.5, 1) }; for (int i = 0; i <= 6; i++) b.GradientStops.Add(new GradientStop(Mix(c, Colors.White, .34 * Math.Pow(1 - i / 6.0, 2)), i * .11));
            if (p >= 1) { g.DrawRectangle(b, null, new Rect(0, 0, w, h)); return; }
            for (int ring = 2; ring >= 1; ring--) { double rr = r + ring * 90 * Math.Sin(Math.PI * p); g.DrawGeometry(new SolidColorBrush(Color.FromArgb((byte)(40 * (1 - p)), c.R, c.G, c.B)), null, Edge(w, rr, ring)); }
            var edge = Edge(w, r, 0); g.PushClip(edge); g.DrawRectangle(b, null, new Rect(0, 0, w, h)); g.Pop(); for (int i = 0; i < 4; i++) g.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)((26 + 30 * i) * (1 - p)), 255, 255, 255)), 64 - 19 * i), edge);
        }
        Geometry Edge(double w, double r, int k)
        {
            const int N = 72; Func<int, Point> at = i => { double a = Math.PI * 2 * i / N, x = r * (1 + (1 - p) * (.045 * Math.Sin(3 * a + clock * 5 + k) + .025 * Math.Sin(7 * a - clock * 7))); return new Point(w / 2 + Math.Cos(a) * x, Math.Sin(a) * x); };
            var s = new StreamGeometry(); using (var g = s.Open()) { g.BeginFigure(at(0), true, true); g.PolyLineTo(Enumerable.Range(1, N - 1).Select(at).ToList(), true, true); } s.Freeze(); return s;
        }
    }

    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(hold (it|something) up|what colou?r( is (this|it))?|colou?r of (this|a thing|an? object)|identify( a)? colou?r|colou?r sensor)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE790", Text = "What colour is it?", Kind = "Hold something up to the camera", Act = Start }; }
}
