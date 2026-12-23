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
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using D = System.Drawing;

// A still picture of the screen under glass, to measure on or to look at closely. Ruler: the lines run out from the cursor until the colour changes; drag for a box of your own.
// Glass: a round magnifier, the wheel sets how strong. Click copies the size, or the colour; Esc or a right click ends it.
class Lens : Window
{
    static Lens open; readonly bool ruler; readonly Sheet sheet;
    public static void Open(bool ruler)
    {
        if (open != null) { open.Close(); return; }
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) }; t.Tick += (s, e) => { t.Stop(); try { open = new Lens(ruler); open.Closed += (a, b) => open = null; open.Show(); } catch (Exception x) { App.Log("lens: " + x.Message); open = null; } }; t.Start();   // after the panel it came from is gone
    }
    Lens(bool ruler)
    {
        this.ruler = ruler; UI.Overlay(this, false); Title = ruler ? "Ruler" : "Magnifier"; var px = Scr.Px; double k = Scr.K; Left = Scr.L; Top = Scr.T; Width = px.Width / k; Height = px.Height / k; Cursor = ruler ? Cursors.Cross : Cursors.None; Background = Brushes.Black;
        D.Bitmap b = new D.Bitmap(px.Width, px.Height, D.Imaging.PixelFormat.Format32bppRgb); using (b) { using (var g = D.Graphics.FromImage(b)) g.CopyFromScreen(px.Left, px.Top, 0, 0, b.Size); var d = b.LockBits(new D.Rectangle(0, 0, b.Width, b.Height), D.Imaging.ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppRgb); var data = new int[b.Width * b.Height]; Marshal.Copy(d.Scan0, data, 0, data.Length); b.UnlockBits(d); var pic = BitmapSource.Create(px.Width, px.Height, 96, 96, PixelFormats.Bgr32, null, data, px.Width * 4); pic.Freeze(); sheet = new Sheet(ruler, data, px.Width, px.Height, pic, k); }
        Content = sheet; MouseMove += (s, e) => sheet.At(e.GetPosition(this)); MouseLeftButtonDown += (s, e) => { CaptureMouse(); sheet.Press(e.GetPosition(this)); }; MouseLeftButtonUp += (s, e) => { ReleaseMouseCapture(); string got = sheet.Release(); if (got != null) { Close(); Quick.Copy(got, false); } };
        MouseRightButtonUp += (s, e) => Close(); MouseWheel += (s, e) => sheet.Wheel(e.Delta > 0); KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); }; Loaded += (s, e) => { Activate(); Focus(); sheet.At(Mouse.GetPosition(this)); }; Deactivated += (s, e) => { if (IsLoaded) Dispatcher.BeginInvoke(new Action(() => { try { Close(); } catch (InvalidOperationException) { } })); };
    }

    // how far the colour under x, y goes to each side: left, top, right, bottom (the last pixel that still has it)
    internal static int[] Reach(int[] px, int w, int h, int x, int y)
    {
        int c = px[y * w + x]; Func<int, bool> same = p => Math.Abs((p >> 16 & 255) - (c >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (c >> 8 & 255)) + Math.Abs((p & 255) - (c & 255)) <= 24; int l = x, t = y, r = x, b = y;
        while (l > 0 && same(px[y * w + l - 1])) l--; while (r < w - 1 && same(px[y * w + r + 1])) r++; while (t > 0 && same(px[(t - 1) * w + x])) t--; while (b < h - 1 && same(px[(b + 1) * w + x])) b++; return new[] { l, t, r, b };
    }

    class Sheet : FrameworkElement
    {
        readonly bool ruler; readonly int[] px; readonly int w, h; readonly BitmapSource pic; readonly double k; Point p, from; bool down, box; double zoom = 5, shown = 1, v; readonly SpringRun run; static readonly Brush dim = UI.B(0x30000000), label = UI.B(0xF01C1C22);
        public Sheet(bool ruler, int[] px, int w, int h, BitmapSource pic, double k) { this.ruler = ruler; this.px = px; this.w = w; this.h = h; this.pic = pic; this.k = k; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); run = new SpringRun(dt => { v += ((zoom - shown) * 200 - v * Motions.Brake(200, 20)) * dt; shown += v * dt; bool more = Math.Abs(zoom - shown) + Math.Abs(v) > .01; if (!more) { shown = zoom; v = 0; } InvalidateVisual(); return more; }); Loaded += (s, e) => { if (Motions.Any) run.Go(); else shown = zoom; }; Unloaded += (s, e) => run.Stop(); }
        int X { get { return Math.Max(0, Math.Min(w - 1, (int)(p.X * k))); } } int Y { get { return Math.Max(0, Math.Min(h - 1, (int)(p.Y * k))); } }
        public void At(Point q) { p = q; if (down && (p - from).Length > 4) box = true; InvalidateVisual(); }
        public void Press(Point q) { from = p = q; down = true; box = false; }
        public void Wheel(bool up) { zoom = Math.Max(2, Math.Min(24, zoom * (up ? 1.25 : .8))); if (Motions.Any) run.Go(); else { shown = zoom; InvalidateVisual(); } }
        public string Release() { if (!down) return null; down = false; if (!ruler) return "#" + (px[Y * w + X] & 0xFFFFFF).ToString("X6"); var s = Size_(); return s.Width + " x " + s.Height; }
        Int32Rect Size_() { if (box) { int x1 = (int)Math.Round(Math.Min(from.X, p.X) * k), y1 = (int)Math.Round(Math.Min(from.Y, p.Y) * k); return new Int32Rect(x1, y1, (int)Math.Round(Math.Abs(from.X - p.X) * k), (int)Math.Round(Math.Abs(from.Y - p.Y) * k)); } var r = Reach(px, w, h, X, Y); return new Int32Rect(r[0], r[1], r[2] - r[0] + 1, r[3] - r[1] + 1); }
        void Tag(DrawingContext d, string s, string small, Point at)
        {
            Func<string, double, Brush, FormattedText> f = (t, size, b) => new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, b, 1.25); var a = f(s, 16, Brushes.White); var c = f(small, 11.5, UI.B(0xFFB4B4BC)); double tw = Math.Max(a.Width, c.Width) + 26, th = 48, x = at.X + 20, y = at.Y + 20; if (x + tw > ActualWidth - 6) x = at.X - 20 - tw; if (y + th > ActualHeight - 6) y = at.Y - 20 - th;
            d.DrawRoundedRectangle(label, new Pen(UI.B(0x50FFFFFF), 1), new Rect(x, y, tw, th), 14, 14); d.DrawText(a, new Point(x + 13, y + 6)); d.DrawText(c, new Point(x + 13, y + 27));
        }
        protected override void OnRender(DrawingContext d)
        {
            var all = new Rect(0, 0, w / k, h / k); d.DrawImage(pic, all); if (ruler)
            {
                var line = new Pen(UI.B(0xFFFF3B5C), 1.4); var s = Size_(); double l = s.X / k, t = s.Y / k, r = (s.X + s.Width) / k, b = (s.Y + s.Height) / k; if (box) { d.DrawGeometry(dim, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(new Rect(l, t, r - l, b - t)))); d.DrawRectangle(null, line, new Rect(l, t, r - l, b - t)); }
                else { d.DrawLine(line, new Point(l, p.Y), new Point(r, p.Y)); d.DrawLine(line, new Point(p.X, t), new Point(p.X, b)); foreach (var e in new[] { l, r }) d.DrawLine(line, new Point(e, p.Y - 6), new Point(e, p.Y + 6)); foreach (var e in new[] { t, b }) d.DrawLine(line, new Point(p.X - 6, e), new Point(p.X + 6, e)); }
                Tag(d, s.Width + " \u00D7 " + s.Height, box ? "Let go to copy it" : "Click copies, drag draws a box", p); return;
            }
            const double R = 120; double side = 2 * R / shown; var g = new EllipseGeometry(p, R, R); d.DrawEllipse(null, new Pen(UI.B(0x38000000), 16), new Point(p.X, p.Y + 4), R + 5, R + 5); d.PushClip(g); d.DrawRectangle(Brushes.Black, null, new Rect(p.X - R, p.Y - R, 2 * R, 2 * R)); d.DrawImage(pic, new Rect(p.X - p.X * shown, p.Y - p.Y * shown, all.Width * shown, all.Height * shown)); 
            var shine = new LinearGradientBrush(Color.FromArgb(0x48, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90); d.DrawEllipse(shine, null, new Point(p.X, p.Y - R * .62), R * .8, R * .36); d.Pop(); d.DrawEllipse(null, new Pen(UI.B(0xE6FFFFFF), 4), p, R, R); d.DrawEllipse(null, new Pen(UI.B(0x40000000), 1), p, R - 2.5, R - 2.5); double cell = shown / k; if (cell > 5) d.DrawRectangle(null, new Pen(Brushes.White, 1.2), new Rect(p.X - cell / 2, p.Y - cell / 2, cell, cell)); int c = px[Y * w + X] & 0xFFFFFF;
            Tag(d, "#" + c.ToString("X6"), Math.Round(shown, 1).ToString(CultureInfo.InvariantCulture) + "\u00D7, click copies the colour", new Point(p.X + R * .62, p.Y + R * .62));
        }
    }
}

// Every key does nothing while you wipe the keyboard. The mouse ends it, and so do two minutes; Ctrl+Alt+Del always works, that is Windows' own.
class KeyClean : Window
{
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l); [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int kind, Proc p, IntPtr mod, uint thread); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    static KeyClean open; public static bool On { get { return open != null; } } internal static int Caught; IntPtr hook; readonly Proc proc; readonly TextBlock left = UI.Text("", 13, UI.Grey, FontWeights.SemiBold); int seconds = 120; readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; readonly List<Border> keys = new List<Border>(); readonly TranslateTransform wipe = new TranslateTransform();
    public static void Toggle() { if (open != null) { open.Close(); return; } open = new KeyClean(); open.Closed += (s, e) => open = null; open.Show(); }
    KeyClean()
    {
        UI.Overlay(this, true); Title = "Clean the keyboard"; Width = 460; SizeToContent = SizeToContent.Height; Left = Scr.Mid - 230; Top = Scr.T + 60; proc = (code, w, l) => { if (code < 0) return CallNextHookEx(hook, code, w, l); Caught++; int msg = (int)w; if (msg == 0x100 || msg == 0x104) { int vk = Marshal.ReadInt32(l); Dispatcher.BeginInvoke(new Action(() => Light(vk))); } return (IntPtr)1; };
        var board = new Canvas { Width = 396, Height = 116, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Center }; foreach (var r in new[] { 0, 1, 2, 3 }) for (int i = 0; i < (r == 3 ? 7 : 14); i++) { double w = r == 3 ? i == 3 ? 142 : 38.5 : 25; var key = new Border { Width = w, Height = 25, CornerRadius = new CornerRadius(6), Background = Mat.Down(Color.FromArgb(0x46, 255, 255, 255), Color.FromArgb(0x20, 255, 255, 255)), BorderBrush = UI.B(0x30FFFFFF), BorderThickness = new Thickness(1) }; Canvas.SetLeft(key, r == 3 ? i < 4 ? i * 41.8 : 3 * 41.8 + 145.6 + (i - 4) * 41.8 : i * 28.4); Canvas.SetTop(key, r * 29); board.Children.Add(key); keys.Add(key); }
        var clear = Color.FromArgb(0, 255, 255, 255); var cloth = new System.Windows.Shapes.Rectangle { Width = 90, Height = 150, RenderTransform = new TransformGroup { Children = { new SkewTransform(-18, 0), wipe } }, Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(clear, 0), new GradientStop(Color.FromArgb(0xA0, 255, 255, 255), .5), new GradientStop(clear, 1) }, 0), IsHitTestVisible = false }; board.Children.Add(cloth); wipe.X = -140; if (Motions.Any) wipe.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-140, 460, TimeSpan.FromSeconds(2.4)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        var title = UI.Text("The keyboard is asleep", 19, UI.White, FontWeights.SemiBold); title.HorizontalAlignment = HorizontalAlignment.Center; title.Margin = new Thickness(0, 16, 0, 2); left.HorizontalAlignment = HorizontalAlignment.Center; var done = UI.Text("Done", 14, UI.OnAccent, FontWeights.SemiBold); done.Margin = new Thickness(36, 10, 36, 10); var b = UI.Clickable(done, 20, Close, null); b.Background = UI.Accent; b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 14, 0, 0);
        var card = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(30), BorderBrush = Mat.Down(Color.FromArgb(0x66, 255, 255, 255), Color.FromArgb(0x14, 255, 255, 255)), BorderThickness = new Thickness(1), Padding = new Thickness(24, 24, 24, 20), Margin = new Thickness(6), Child = new StackPanel { Children = { board, title, left, b } } }; Content = card; Loaded += (s, e) => { if (Motions.Any) Mat.Pop(card, 0); };
        t.Tick += (s, e) => { if (--seconds <= 0) Close(); else Say(); }; Say(); SourceInitialized += (s, e) => { hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0); if (hook == IntPtr.Zero) { App.Log("keyboard lock: " + Marshal.GetLastWin32Error()); title.Text = "Windows did not allow it"; } t.Start(); }; Closed += (s, e) => { t.Stop(); if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; wipe.BeginAnimation(TranslateTransform.XProperty, null); };
    }
    void Say() { left.Text = "Wipe away. It wakes in " + seconds / 60 + ":" + (seconds % 60).ToString("00") + ", or with a click on Done."; }
    void Light(int vk) { var k = keys[(vk * 7) % keys.Count]; k.BeginAnimation(OpacityProperty, new DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(420))); }   // some key, not the one you hit: it only shows that the press was swallowed
}

// Breathe with a glass flower: it opens while you breathe in, rests, and closes while you breathe out.
class BreathPanel : DropPanel
{
    static readonly string[] Names = { "Calm", "Box", "Sleep" }; static readonly double[][] Beats = { new[] { 5.0, 0, 5, 0 }, new[] { 4.0, 4, 4, 4 }, new[] { 4.0, 7, 8, 0 } }; static readonly string[] Says = { "Breathe in", "Hold", "Breathe out", "Rest" };
    readonly Flower flower = new Flower(); readonly TextBlock word = UI.Text("", 20, UI.White, FontWeights.SemiBold), count = UI.Text("", 13, UI.Grey, FontWeights.Normal); readonly WrapPanel pills = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; int way; double t; readonly SpringRun run; int shown = -1;
    public BreathPanel() : base(360)
    {
        Title = "Breathe"; Body.Children.Add(Kit.Title("Breathe")); way = Math.Max(0, Math.Min(2, (int)Settings.Num("breath.way", 0))); flower.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(flower); word.HorizontalAlignment = count.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(word); count.Margin = new Thickness(0, 2, 0, 14); Body.Children.Add(count);
        for (int i = 0; i < 3; i++) { int n = i; pills.Children.Add(Kit.Pill(Names[i] + " " + string.Join("\u2013", Beats[i].Where(b => b > 0)), () => { way = n; Settings.Set("breath.way", n); t = 0; Paint(); })); } Body.Children.Add(pills); run = new SpringRun(Step); Loaded += (s, e) => run.Go(); Closed += (s, e) => run.Stop(); Paint();
    }
    void Paint() { for (int i = 0; i < 3; i++) { var b = (Border)pills.Children[i]; b.Background = i == way ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = i == way ? UI.OnAccent : UI.White; } }
    // which part of the round this second is in, and how open the flower is
    internal static int Part(double[] beat, double t, out double open, out double left)
    {
        t %= beat.Sum(); int i = 0; while (t >= beat[i]) t -= beat[i++]; double x = t / beat[i]; x = x * x * (3 - 2 * x); open = i == 0 ? x : i == 1 ? 1 : i == 2 ? 1 - x : 0; left = beat[i] - t; return i;
    }
    bool Step(double dt) { t += dt; double open, left; int p = Part(Beats[way], t, out open, out left); flower.Pose(open, t); int s = p * 100 + (int)Math.Ceiling(left); if (s == shown) return true; if (p != shown / 100 || shown < 0) { word.Text = Says[p]; if (Motions.Any) Mat.Pop(word, 0); } shown = s; int rounds = (int)(t / Beats[way].Sum()); count.Text = Math.Ceiling(left).ToString("0") + (rounds > 0 ? "   \u00B7   " + rounds + (rounds == 1 ? " round" : " rounds") : ""); return true; }

    class Flower : FrameworkElement
    {
        double open, t; const double S = 250; readonly Brush petal; readonly Pen rim = new Pen(UI.B(0x60FFFFFF), 1);
        public Flower() { Width = Height = S; var a = Theme.Accent; petal = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x70, 255, 255, 255), 0), new GradientStop(Theme.Shade(a, .25, 0x70), .55), new GradientStop(Theme.Shade(a, 0, 0x30), 1) }) { GradientOrigin = new Point(.4, .3) }; petal.Freeze(); rim.Freeze(); }
        public void Pose(double open, double t) { this.open = open; this.t = t; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { double far = 6 + 40 * open, r = 26 + 32 * open; var c = new Point(S / 2, S / 2); d.PushTransform(new RotateTransform((Motions.Full ? t * 5 : 0) + open * 60, c.X, c.Y)); for (int i = 0; i < 6; i++) { double a = i * Math.PI / 3; d.DrawEllipse(petal, rim, new Point(c.X + Math.Cos(a) * far, c.Y + Math.Sin(a) * far), r, r); } d.Pop(); d.DrawEllipse(UI.B(0x50FFFFFF), null, c, 10 + 8 * open, 10 + 8 * open); }
    }
}
