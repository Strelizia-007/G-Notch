using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

// A picked colour: its codes, five shades, how well text reads on it, and the last ones you took. From the screen or the camera.
class ColourPanel : DropPanel
{
    static readonly string[] Codes = { "HEX", "RGB", "HSL", "CMYK" };
    readonly StackPanel page = new StackPanel(); readonly Border screen, camera; Eye eye;

    public ColourPanel(Color? c) : base(330)
    {
        var tabs = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -8, 10) };
        screen = Tab("\uEF3C", "Screen", () => Show(Recent().FirstOrDefault())); camera = Tab("\uE722", "Camera", Look); tabs.Children.Add(screen); tabs.Children.Add(camera);
        Body.Children.Add(tabs); Body.Children.Add(page); Closed += (s, e) => Stop();
        if (c.HasValue) Keep(c.Value); Show(c.HasValue ? c.Value : Recent().FirstOrDefault());
    }
    static Border Tab(string glyph, string text, Action click)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 7) }; var g = UI.Glyph(glyph, 13, UI.White); g.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(g); row.Children.Add(UI.Text(text, 13, UI.White, FontWeights.SemiBold)); var b = UI.Clickable(row, 15, click, null); b.Margin = new Thickness(0, 0, 8, 0); return b;
    }
    void Mark(bool cam) { screen.Background = cam ? Brushes.Transparent : UI.Tile; camera.Background = cam ? UI.Tile : Brushes.Transparent; }
    void Stop() { if (eye != null) eye.Dispose(); eye = null; }

    // ---- the last eight ----
    internal static Color[] Recent() { return Settings.Get("colour.recent", "").Split(' ').Where(x => x.Length == 7).Select(x => { try { return (Color)ColorConverter.ConvertFromString(x); } catch (FormatException) { return Colors.Black; } }).ToArray(); }
    internal static void Keep(Color c) { Settings.Set("colour.recent", string.Join(" ", new[] { c }.Concat(Recent()).Select(Hex).Distinct().Take(8))); }

    // ---- the codes ----
    internal static string Hex(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }
    internal static string Code(Color c, int kind)
    {
        if (kind == 0) return Hex(c); if (kind == 1) return "rgb(" + c.R + ", " + c.G + ", " + c.B + ")";
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), d = hi - lo;
        if (kind == 3) return hi == 0 ? "cmyk(0%, 0%, 0%, 100%)" : string.Format("cmyk({0}%, {1}%, {2}%, {3}%)", new[] { (hi - r) / hi, (hi - g) / hi, (hi - b) / hi, 1 - hi }.Select(x => (object)Math.Round(x * 100)).ToArray());
        double l = (hi + lo) / 2, s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1)), h = d == 0 ? 0 : hi == r ? ((g - b) / d + 6) % 6 : hi == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return string.Format("hsl({0}, {1}%, {2}%)", Math.Round(h * 60), Math.Round(s * 100), Math.Round(l * 100));
    }
    static double Light(Color c) { return new[] { c.R, c.G, c.B }.Select(x => x / 255.0).Select(x => x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4)).Zip(new[] { .2126, .7152, .0722 }, (x, k) => x * k).Sum(); }
    internal static double Contrast(Color a, Color b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
    static Color Mix(Color c, Color to, double t) { return Color.FromRgb((byte)(c.R + (to.R - c.R) * t), (byte)(c.G + (to.G - c.G) * t), (byte)(c.B + (to.B - c.B) * t)); }
    internal static void Copy(string s) { ClipHistory.Ignore = true; try { Clipboard.SetText(s); Osd.Show("\uE8C8", s + " copied", -1); } catch (Exception) { } finally { ClipHistory.Ignore = false; } }

    void Show(Color c)
    {
        Stop(); Mark(false); page.Children.Clear(); if (c.A == 0) c = Theme.Accent;
        var ink = Contrast(c, Colors.White) > 4 ? Brushes.White : Brushes.Black;
        var card = new Grid { Height = 92 }; var t = UI.Text(Hex(c), 28, ink, FontWeights.Bold); t.Margin = new Thickness(16, 0, 0, 12); t.VerticalAlignment = VerticalAlignment.Bottom; card.Children.Add(t);
        var drop = UI.Glyph("\uEF3C", 15, ink); drop.Margin = new Thickness(9); var again = UI.Clickable(drop, 12, () => { Close(); ColorPicker.Pick(); }, "Pick from the screen"); again.HorizontalAlignment = HorizontalAlignment.Right; again.VerticalAlignment = VerticalAlignment.Top; again.Margin = new Thickness(0, 8, 8, 0); card.Children.Add(again);
        page.Children.Add(new Border { Background = new SolidColorBrush(c), CornerRadius = new CornerRadius(18), Child = card });
        var shades = new UniformGrid { Columns = 5, Margin = new Thickness(-3, 8, -3, 8) };
        foreach (var x in new[] { Mix(c, Colors.White, .65), Mix(c, Colors.White, .32), c, Mix(c, Colors.Black, .32), Mix(c, Colors.Black, .62) }) { var k = x; var b = UI.Clickable(new Border { Height = 28 }, 9, () => Show(k), Hex(k)); b.Background = new SolidColorBrush(k); b.Margin = new Thickness(3); Fixed(b, k); shades.Children.Add(b); }
        page.Children.Add(shades);
        for (int i = 0; i < Codes.Length; i++)
        {
            string code = Code(c, i); var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 8, 12, 8) }; var n = UI.Text(Codes[i], 11, UI.Grey, FontWeights.SemiBold); n.Width = 52; n.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(n); row.Children.Add(UI.Text(code, 13, UI.White, FontWeights.Normal)); var line = UI.Clickable(row, 11, () => Copy(code), "Copy"); line.Margin = new Thickness(0, 0, 0, 5); page.Children.Add(line);
        }
        var read = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 4, -3, 10) };
        foreach (var on in new[] { Colors.White, Colors.Black })
        {
            double v = Contrast(c, on); var b = new SolidColorBrush(on); var d = new DockPanel { Margin = new Thickness(12, 7, 12, 7) }; var grade = UI.Text(v >= 7 ? "AAA" : v >= 4.5 ? "AA" : v >= 3 ? "Large text" : "Hard to read", 11.5, b, FontWeights.SemiBold); DockPanel.SetDock(grade, Dock.Right); d.Children.Add(grade);
            d.Children.Add(UI.Text("Aa  " + v.ToString("0.0"), 13, b, FontWeights.Bold)); read.Children.Add(new Border { Background = new SolidColorBrush(c), CornerRadius = new CornerRadius(11), Margin = new Thickness(3, 0, 3, 0), Child = d });
        }
        page.Children.Add(read);
        var last = new WrapPanel(); foreach (var x in Recent()) { var k = x; var b = UI.Clickable(new Border { Width = 26, Height = 26 }, 13, () => Show(k), Hex(k)); b.Background = new SolidColorBrush(k); b.Margin = new Thickness(0, 0, 9, 0); b.BorderBrush = UI.B(k == c ? 0xFFFFFFFF : 0x33FFFFFF); b.BorderThickness = new Thickness(k == c ? 2 : 1); Fixed(b, k); last.Children.Add(b); }
        if (last.Children.Count > 0) page.Children.Add(last);
    }
    static void Fixed(Border b, Color c) { var f = new SolidColorBrush(c); b.MouseEnter += (s, e) => b.Background = f; b.MouseLeave += (s, e) => b.Background = f; }   // a swatch keeps its colour under the cursor

    // ---- the camera ----
    async void Look()
    {
        Stop(); Mark(true); page.Children.Clear();
        var img = new Image { Height = 200, Stretch = Stretch.UniformToFill }; var dot = new System.Windows.Shapes.Ellipse { Width = 34, Height = 34, Stroke = Brushes.White, StrokeThickness = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var box = new Border { Height = 200, Background = Brushes.Black, Child = new Grid { Children = { img, dot } } }; box.SizeChanged += (s, e) => box.Clip = new RectangleGeometry(new Rect(0, 0, box.ActualWidth, box.ActualHeight), 18, 18); page.Children.Add(box);
        var says = UI.Text("Starting the camera\u2026", 13, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(4, 10, 0, 8); says.TextWrapping = TextWrapping.Wrap; page.Children.Add(says);
        Color now = Colors.Black; var take = Kit.Pill("Take this colour", () => { if (eye == null || !eye.Seen) return; Keep(now); Copy(Hex(now)); Show(now); }); page.Children.Add(take);
        var mine = eye = new Eye((bmp, c) => { img.Source = bmp; now = c; dot.Fill = new SolidColorBrush(c); says.Text = Hex(c) + "   Point the circle at something. Nothing is saved."; });
        try { await mine.Open(); }
        catch (Exception e) { if (eye != mine) return; App.Log("camera: " + e.Message); says.Text = e is UnauthorizedAccessException ? "Windows doesn't let apps use the camera. Turn it on in Settings > Privacy > Camera." : e is InvalidOperationException ? e.Message : "The camera didn't start. Another app may be using it."; }
    }
}

// The camera's picture a few times a second and the average colour of its middle. The camera is on only while this is open.
class Eye : IDisposable
{
    readonly Action<BitmapSource, Color> show; readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
    MediaCapture cap; MediaFrameReader reader; bool closed; public bool Seen;
    public Eye(Action<BitmapSource, Color> show, int every = 70) { this.show = show; t.Interval = TimeSpan.FromMilliseconds(every); t.Tick += (s, e) => Read(); }

    public async Task Open()
    {
        var groups = await WinRt.Run(MediaFrameSourceGroup.FindAllAsync()); MediaFrameSourceGroup g = null; string id = null;
        foreach (var x in groups) foreach (var i in x.SourceInfos) if (id == null && i.SourceKind == MediaFrameSourceKind.Color) { g = x; id = i.Id; }
        if (id == null) throw new InvalidOperationException("No camera found.");
        var c = new MediaCapture(); cap = c;
        await WinRt.Run(c.InitializeAsync(new MediaCaptureInitializationSettings { SourceGroup = g, SharingMode = MediaCaptureSharingMode.SharedReadOnly, StreamingCaptureMode = StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu }));
        if (closed) { c.Dispose(); return; }
        var r = await WinRt.Run(c.CreateFrameReaderAsync(c.FrameSources[id], "Bgra8")); await WinRt.Run(r.StartAsync());
        if (closed) { r.Dispose(); c.Dispose(); return; }
        reader = r; t.Start();
    }
    void Read()
    {
        try
        {
            using (var f = reader.TryAcquireLatestFrame())
            {
                var raw = f == null || f.VideoMediaFrame == null ? null : f.VideoMediaFrame.SoftwareBitmap; if (raw == null) return;
                using (raw) using (var b = SoftwareBitmap.Convert(raw, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore))
                {
                    int w = b.PixelWidth, h = b.PixelHeight; var buf = new Windows.Storage.Streams.Buffer((uint)(w * h * 4)); b.CopyToBuffer(buf); var px = new byte[w * h * 4]; WinRt.Read(buf, px);
                    var pic = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4); pic.Freeze(); Seen = true; show(pic, Middle(px, w, h));
                }
            }
        }
        catch (Exception e) { t.Stop(); App.Log("camera: " + e.Message); }
    }
    internal static Color Middle(byte[] px, int w, int h)
    {
        long r = 0, g = 0, b = 0, n = 0; int k = Math.Max(1, h / 24);
        for (int y = h / 2 - k; y < h / 2 + k; y++) for (int x = w / 2 - k; x < w / 2 + k; x++) { int i = (y * w + x) * 4; b += px[i]; g += px[i + 1]; r += px[i + 2]; n++; }
        return Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }
    public void Dispose() { closed = true; t.Stop(); if (reader != null) { reader.Dispose(); if (cap != null) cap.Dispose(); } reader = null; }
}
