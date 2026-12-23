using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Three glass dials for the desktop: processor, memory and the system drive. The needles of light move on springs, once a second and only as far as they must.
class Gauges : FrameworkElement
{
    class One { public string Name; public double To, At, V; public string Says = ""; }
    readonly One[] all = { new One { Name = "Processor" }, new One { Name = "Memory" }, new One { Name = "Drive" } }; readonly SpringRun run; const double D = 104, G = 14; PerformanceCounter cpu; DateTime drive;
    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint Length, Load; public ulong Total, Free, a, b, c, d, e; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    public Gauges() { Width = 3 * D + 2 * G; Height = D + 20; run = new SpringRun(dt => { bool more = false; foreach (var o in all) { o.V += ((o.To - o.At) * 70 - o.V * Motions.Brake(70, 11)) * dt; o.At += o.V * dt; if (Math.Abs(o.To - o.At) + Math.Abs(o.V) > .004) more = true; else o.At = o.To; } InvalidateVisual(); return more; }); Unloaded += (s, e) => run.Stop(); try { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpu.NextValue(); } catch (Exception) { } }
    public void Look()
    {
        if (cpu != null) try { double c = cpu.NextValue() / 100; Put(0, c, Math.Round(c * 100) + "%"); } catch (Exception) { cpu = null; } var m = new MEM { Length = 64 }; if (GlobalMemoryStatusEx(ref m)) Put(1, m.Load / 100.0, ((m.Total - m.Free) / 1073741824.0).ToString("0.0") + " GB");
        if (DateTime.Now - drive > TimeSpan.FromMinutes(1)) { drive = DateTime.Now; try { var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); Put(2, 1 - (double)d.TotalFreeSpace / d.TotalSize, Space.Says(d.TotalFreeSpace) + " free"); } catch (IOException) { } } if (all.Any(o => Math.Abs(o.To - o.At) > .006)) { if (Motions.Any) run.Go(); else { foreach (var o in all) o.At = o.To; InvalidateVisual(); } }
    }
    void Put(int i, double to, string says) { all[i].To = Math.Max(0, Math.Min(1, to)); if (all[i].Says != says) { all[i].Says = says; InvalidateVisual(); } }
    static Geometry Arc(Point c, double r, double a, double b) { Func<double, Point> on = t => { double x = (-220 + 260 * t) * Math.PI / 180; return new Point(c.X + Math.Cos(x) * r, c.Y + Math.Sin(x) * r); }; var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(on(a), false, false); x.ArcTo(on(b), new Size(r, r), 0, (b - a) * 260 > 180, SweepDirection.Clockwise, true, false); } g.Freeze(); return g; }
    protected override void OnRender(DrawingContext d)
    {
        for (int i = 0; i < 3; i++)
        {
            var o = all[i]; double x = i * (D + G), r = D / 2 - 8, v = Math.Max(0, Math.Min(1, o.At)); var c = new Point(x + D / 2, D / 2); Func<Brush, double, Pen> pen = (b, w) => new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; var hot = v > .88 ? UI.B(0xFFFF6B62) : v > .72 ? UI.B(0xFFFFC24B) : (Brush)UI.Accent; d.DrawEllipse(Mat.Down(Color.FromArgb(0x26, 255, 255, 255), Color.FromArgb(0x08, 255, 255, 255)), null, c, r - 9, r - 9);
            d.DrawGeometry(null, pen(UI.B(0x22FFFFFF), 8), Arc(c, r, 0, 1)); if (v > .005) { d.PushOpacity(.25); d.DrawGeometry(null, pen(hot, 14), Arc(c, r, 0, v)); d.Pop(); d.DrawGeometry(null, pen(hot, 8), Arc(c, r, 0, v)); } for (int k = 0; k <= 10; k++) { double a = (-220 + 26 * k) * Math.PI / 180; d.DrawLine(new Pen(UI.B(k % 5 == 0 ? 0x90FFFFFF : 0x40FFFFFF), 1), new Point(c.X + Math.Cos(a) * (r - 11), c.Y + Math.Sin(a) * (r - 11)), new Point(c.X + Math.Cos(a) * (r - (k % 5 == 0 ? 17 : 14)), c.Y + Math.Sin(a) * (r - (k % 5 == 0 ? 17 : 14)))); }
            Action<string, double, Brush, double, bool> say = (s, size, b, y, bold) => { var f = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, 1.25); d.DrawText(f, new Point(c.X - f.Width / 2, y)); }; say(Math.Round(v * 100) + "%", 19, UI.White, D / 2 - 14, true); if (i > 0) say(o.Says, 10, UI.Grey, D / 2 + 10, false); say(o.Name, 12, UI.White, D + 2, true);
        }
    }
}

// The sound as a crown of light round the cover, bass at the top. Moves only while music plays and the widget can be seen.
class Crown : FrameworkElement
{
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p); [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f); [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    const double S = 250; readonly double[] bar = new double[Beat.Bands], low = Enumerable.Repeat(60.0, Beat.Bands).ToArray(), high = Enumerable.Repeat(61.0, Beat.Bands).ToArray(); double turn, thump; readonly DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) }; bool watching; DateTime last; readonly int[] now = new int[Beat.Bands];
    public Crown() { Width = Height = S; t.Tick += (s, e) => Step(); Unloaded += (s, e) => Rest(); }
    void Rest() { t.Stop(); if (watching) { watching = false; Beat.Watch(-1); } }
    // once a second from the widget: is there music, and is this place of the desktop in sight?
    public void Look() { bool go = Media.Playing && Media.HasSession && Seen(); if (go && !t.IsEnabled) { last = DateTime.UtcNow; if (!watching) { watching = true; Beat.Watch(1); } t.Start(); } else if (!go && watching) { watching = false; Beat.Watch(-1); } InvalidateVisual(); }
    bool Seen() { if (App.Shooting || !IsVisible) return App.Shooting; try { var p = PointToScreen(new Point(S / 2, S / 2)); var w = Window.GetWindow(this); return w != null && GetAncestor(WindowFromPoint(new POINT { X = (int)p.X, Y = (int)p.Y }), 2) == new System.Windows.Interop.WindowInteropHelper(w).Handle; } catch (InvalidOperationException) { return false; } }
    internal void Step()
    {
        var n = DateTime.UtcNow; double dt = Math.Min(.1, (n - last).TotalSeconds); last = n; bool any = watching && Beat.Hear(now); double sum = 0; for (int i = 0; i < bar.Length; i++) { double to = 0; if (any) { low[i] = Math.Min(now[i], low[i] + 5 * dt); high[i] = Math.Max(now[i], high[i] - 5 * dt); to = Math.Pow(Math.Max(0, Math.Min(1, (now[i] - low[i]) / Math.Max(14, high[i] - low[i]))), 1.6); } bar[i] = to > bar[i] ? bar[i] + (to - bar[i]) * Math.Min(1, dt * 26) : bar[i] + (to - bar[i]) * Math.Min(1, dt * 6.5); sum += bar[i]; }
        thump += ((bar[0] + bar[1] + bar[2]) / 3 - thump) * Math.Min(1, dt * 14); if (Motions.Full) turn += dt * 7; InvalidateVisual(); if (!watching && sum < .05) { Array.Clear(bar, 0, bar.Length); thump = 0; t.Stop(); }
    }
    internal void Try(int seed) { var r = new Random(seed); for (int i = 0; i < bar.Length; i++) bar[i] = Math.Max(.05, Math.Min(1, .75 - i * .028 + (r.NextDouble() - .5) * .5)); thump = .6; InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, S, S)); var c = new Point(S / 2, S / 2); double r = 62 + thump * 5; int n = bar.Length; var ink = UI.Accent.Color; if (Skin.Light(ink) > 235) ink = Color.FromRgb(0x9C, 0xC4, 0xFF); d.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb((byte)(30 + 110 * thump), ink.R, ink.G, ink.B), .45), new GradientStop(Color.FromArgb(0, ink.R, ink.G, ink.B), 1) }), null, c, S / 2, S / 2);
        d.PushTransform(new RotateTransform(turn, c.X, c.Y)); for (int i = 0; i < n * 2; i++) { int b = i < n ? i : 2 * n - 1 - i; double a = (i + .5) / (n * 2) * 360, h = 3 + bar[b] * 50; var col = Color.FromArgb(0xF0, (byte)(ink.R + (255 - ink.R) * bar[b] * .6), (byte)(ink.G + (255 - ink.G) * bar[b] * .6), (byte)(ink.B + (255 - ink.B) * bar[b] * .6)); d.PushTransform(new RotateTransform(a, c.X, c.Y)); d.DrawLine(new Pen(new SolidColorBrush(col), 4.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(c.X, c.Y - r - 7), new Point(c.X, c.Y - r - 7 - h)); d.Pop(); } d.Pop();
        var pic = Media.Art as ImageSource; d.PushTransform(new RotateTransform(turn * .8, c.X, c.Y)); if (pic != null) d.DrawEllipse(new ImageBrush(pic) { Stretch = Stretch.UniformToFill }, null, c, r, r); else d.DrawEllipse(Mat.Down(Color.FromRgb(0x3A, 0x40, 0x52), Color.FromRgb(0x1C, 0x1F, 0x2A)), null, c, r, r); d.Pop(); d.DrawEllipse(null, new Pen(UI.B(0x70FFFFFF), 1.5), c, r, r); d.DrawEllipse(UI.B(0xFF1A1B20), new Pen(UI.B(0x60FFFFFF), 1), c, 8, 8);
    }
}

// Your ring's apps and tools as a small glass shelf on the desktop.
static class Launcher
{
    public static Action Fill(Panel p)
    {
        string was = null; var row = new WrapPanel { MaxWidth = 340 }; p.Children.Add(row); return () =>
        {
            var l = Ring.Items; string key = string.Join("|", l); if (key == was) return; was = key; row.Children.Clear(); foreach (var x in l) { string i = x; var z = new ScaleTransform(1, 1); var y = new TranslateTransform(); var pic = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(14), Background = i.StartsWith("app:") ? (Brush)Brushes.Transparent : Mat.Down(Color.FromArgb(0x44, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255)), Child = Ring.Look(i, i.StartsWith("app:") ? 40 : 28), RenderTransformOrigin = new Point(.5, 1), RenderTransform = new TransformGroup { Children = { z, y } } }; var b = UI.Clickable(new Border { Padding = new Thickness(7), Child = pic }, 16, () => { if (Motions.Any) { var hop = new DoubleAnimationUsingKeyFrames(); foreach (var k in new[] { new[] { 0.0, 0 }, new[] { .16, -15 }, new[] { .34, 0 }, new[] { .45, -5 }, new[] { .56, 0 } }) hop.KeyFrames.Add(new EasingDoubleKeyFrame(k[1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(k[0])), new SineEase { EasingMode = k[1] < 0 ? EasingMode.EaseOut : EasingMode.EaseIn })); y.BeginAnimation(TranslateTransform.YProperty, hop); } Ring.Go(i); }, Ring.Name(i)); b.Cursor = Cursors.Hand; Action<double> go = to => { if (!Motions.Any) return; var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(240)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .9, EasingMode = EasingMode.EaseOut }) }; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a); }; b.MouseEnter += (s, e) => go(1.16); b.MouseLeave += (s, e) => go(1); row.Children.Add(b); }
            if (l.Count == 0) { var none = UI.Text("Choose what is here in Tools, Ring.", 13, UI.Grey, FontWeights.Normal); row.Children.Add(none); }
        };
    }
}
