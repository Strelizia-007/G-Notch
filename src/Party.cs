using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Snow and fireworks over the whole screen for some seconds. Clicks go through; it draws nothing and holds nothing once it is over.
class Party : Window
{
    static Party open; static DispatcherTimer eve;
    readonly Sky sky; readonly SpringRun run; double drawn;
    Party(bool snow, string says)
    {
        UI.Overlay(this, true); Title = snow ? "Snow" : "Fireworks"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; IsHitTestVisible = false; Content = sky = new Sky(Scr.W, Scr.H, snow, says); SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        run = new SpringRun(dt => { var p = System.Windows.Forms.Control.MousePosition; sky.Step(dt, new Point(p.X / Scr.K - Left, p.Y / Scr.K - Top)); drawn += dt; if (drawn >= 1 / 46.0) { drawn = 0; sky.InvalidateVisual(); } if (!sky.Over) return true; Close(); return false; }); Loaded += (s, e) => run.Go(); Closed += (s, e) => run.Stop();
    }
    // asked for again while it runs: it ends
    public static void Show_(bool snow, string says) { if (open != null) { open.sky.End(); return; } if (!Motions.Any) { Osd.Show(snow ? "\uE9C8" : "\uE735", says ?? (snow ? "Let it snow" : "Fireworks"), -1); return; } open = new Party(snow, says); open.Closed += (s, e) => open = null; open.Show(); }
    // how long until the next look: the exact midnight when it is near, an hour at most, so sleep and a changed clock do no harm
    internal static TimeSpan Wait(DateTime now) { var left = new DateTime(now.Year + 1, 1, 1) - now; return left < TimeSpan.FromHours(1) ? left + TimeSpan.FromMilliseconds(150) : TimeSpan.FromHours(1); }
    internal static bool Midnight(DateTime now) { return now.DayOfYear == 1 && now.TimeOfDay < TimeSpan.FromMinutes(2); }
    public static void Start()
    {
        eve = new DispatcherTimer { Interval = Wait(DateTime.Now) }; eve.Tick += (s, e) => { var now = DateTime.Now; eve.Interval = Wait(now); if (Midnight(now) && Settings.Enabled && Settings.Bool("party.newyear", true) && !Native.ForegroundIsFullscreen()) Show_(false, "Happy " + now.Year); }; eve.Start();
    }

    internal class Sky : FrameworkElement
    {
        class Bit { public double X, Y, U, V, Age, Life, Size, Phase; public int Hue; public bool Rocket; }
        static readonly int[] tones = { 0xFFD36B, 0xFF6F91, 0x7FD8FF, 0xA6F08A, 0xC9A2FF, 0xFFFFFF, 0xFF9A5A }; const int Steps = 8;
        static readonly Pen[][] pens = tones.Select(c => Enumerable.Range(1, Steps).Select(i => { var p = new Pen(Mat.S(Color.FromArgb((byte)(255 * i / Steps), (byte)(c >> 16), (byte)(c >> 8), (byte)c)), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }).ToArray()).ToArray();
        static readonly Brush flake = Mat.S(Color.FromArgb(0xE6, 255, 255, 255)), edge = Mat.S(Color.FromArgb(0x38, 0x30, 0x50, 0x80)), soft = Mat.S(Color.FromArgb(0x60, 255, 255, 255));
        readonly double w, h; readonly bool snow; readonly string says; readonly List<Bit> all = new List<Bit>(); readonly Random r = new Random(); double t, next, end; Point cursor = new Point(-999, 0); readonly Geometry words; readonly Rect box;
        public Sky(double w, double h, bool snow, string says)
        {
            this.w = w; this.h = h; this.snow = snow; this.says = says; end = snow ? 30 : 14;
            if (says != null) { var f = new FormattedText(says, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 104, Brushes.White); words = f.BuildGeometry(new Point(-f.Width / 2, -f.Height / 2)); words.Freeze(); box = words.Bounds; }
        }
        public int Count { get { return all.Count; } } public bool Over { get { return t > end && all.Count == 0; } }
        public void End() { end = Math.Min(end, t); }
        public void Step(double dt, Point at)
        {
            t += dt; cursor = at; next -= dt;
            if (t < end && next <= 0) { if (snow) { next = .045; if (all.Count < 340) all.Add(new Bit { X = r.NextDouble() * (w + 120) - 60, Y = -12, V = 45 + r.NextDouble() * 70, Size = 1.6 + r.NextDouble() * 3.4, Phase = r.NextDouble() * 6, Life = 99 }); } else { next = .12 + r.NextDouble() * .4; double up = h * (.5 + r.NextDouble() * .32); all.Add(new Bit { Rocket = true, X = w * (.1 + r.NextDouble() * .8), Y = h, U = (r.NextDouble() - .5) * 90, V = -Math.Sqrt(2 * 420 * up), Life = 9, Hue = r.Next(tones.Length) }); } }
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var b = all[i]; b.Age += dt;
                if (snow) { double dx = b.X - at.X, dy = b.Y - at.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 110 && d > 1) { double push = (1 - d / 110) * 900 * dt; b.U += dx / d * push; } b.U *= Math.Pow(.12, dt); b.X += (b.U + Math.Sin(b.Age * 1.1 + b.Phase) * 22) * dt; b.Y += b.V * dt * (t > end ? 3.2 : 1); if (b.Y > h + 12) all.RemoveAt(i); continue; }
                b.V += (b.Rocket ? 420 : 170) * dt; if (!b.Rocket) { double drag = Math.Pow(.22, dt); b.U *= drag; b.V *= drag; } b.X += b.U * dt; b.Y += b.V * dt;
                if (b.Rocket && b.V > -40) { all.RemoveAt(i); Burst(b); } else if (b.Age > b.Life) all.RemoveAt(i);
            }
        }
        void Burst(Bit b) { int n = 54 + r.Next(26), two = r.Next(tones.Length); double far = 260 + r.NextDouble() * 200; bool ring = r.Next(4) == 0; for (int i = 0; i < n && all.Count < 900; i++) { double a = i * 6.2832 / n, f = far * (ring ? 1 : Math.Sqrt(.08 + .92 * r.NextDouble())); all.Add(new Bit { X = b.X, Y = b.Y, U = Math.Cos(a) * f, V = Math.Sin(a) * f, Life = 1.1 + r.NextDouble() * .9, Hue = i % 3 == 0 ? two : b.Hue }); } }
        protected override void OnRender(DrawingContext d)
        {
            if (snow) foreach (var b in all) { d.DrawEllipse(edge, null, new Point(b.X, b.Y + .8), b.Size + .8, b.Size + .8); d.DrawEllipse(b.Size > 3 ? flake : soft, null, new Point(b.X, b.Y), b.Size, b.Size); }
            else foreach (var b in all) { double left = b.Rocket ? .8 : 1 - b.Age / b.Life; if (!b.Rocket && left < .35 && r.Next(3) == 0) continue; int k = Math.Max(0, Math.Min(Steps - 1, (int)(left * Steps))); d.DrawLine(pens[b.Hue][k], new Point(b.X, b.Y), new Point(b.X - b.U * .045, b.Y - b.V * .045)); }
            if (words == null) return; double p = Math.Max(0, t - .7), inn = p <= 0 ? 0 : 1 - Math.Exp(-5 * p) * Math.Cos(9 * p), outt = Math.Max(0, Math.Min(1, (t - end) / .5)), z = Math.Max(0, inn * (1 - outt * outt)); if (z <= .01) return;
            d.PushTransform(new TranslateTransform(w / 2, h * .42 + Math.Sin(t * 1.2) * 5)); d.PushTransform(new ScaleTransform(z, z)); d.PushOpacity(Math.Min(1, z)); d.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb(0x50, 0, 0, 0)), 14) { LineJoin = PenLineJoin.Round }, words); var glass = new LinearGradientBrush(Color.FromRgb(0xFF, 0xF6, 0xD8), Color.FromRgb(0xFF, 0xC2, 0x5C), 90); d.DrawGeometry(glass, new Pen(Mat.S(Color.FromArgb(0xB0, 255, 255, 255)), 1.4), words);
            double s = (t * .45 % 1.7 - .35) * box.Width + box.X; d.PushClip(words); d.DrawRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0xE0, 255, 255, 255), .5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, 20), null, new Rect(s, box.Y, 130, box.Height)); d.Pop(); d.Pop(); d.Pop(); d.Pop();
        }
    }
}
