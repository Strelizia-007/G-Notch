using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

// What you see while something arrives from your phone. Rainbow and Aurora are drawn here, each 2.6 seconds (Aurora is in PhoneFxMore.cs),
// full-screen and in the settings window. The other fifteen are played by PhoneShow; the settings window shows them from thumbs\fx-*.jpg.
partial class PhoneFx : FrameworkElement
{
    public static readonly string[] Names = { "Rainbow", "Portal", "Volcano", "Goal", "Aurora", "Meteor", "Wave", "Plane", "Fireworks", "Genie", "Balloons", "Saucer", "Polaroid", "Blind", "Bungee", "Trapdoor", "Bubble" }, Says = { "A band of light", "By rocket through the stars", "Into the fire", "Into the net", "Northern lights", "Out of the sky", "Riding the water", "Folded and flown", "A burst of colour", "Out of the lamp", "Up and away", "By flying saucer", "Printed and shaken", "Down on a roller blind", "On a striped cord", "Through the floor", "Blown in soap" };
    // Fetch and Dig were taken out in v1.11: whoever had one gets its replacement
    public static string Chosen { get { string n = Settings.Get("phone.fx", "Rainbow"); return n == "Fetch" ? "Fireworks" : n == "Dig" ? "Genie" : n; } }
    const double Long = 2.6;
    public string Name_ = "Rainbow"; public ImageSource Photo; public double P, T;
    protected override void OnRender(DrawingContext c) { if (ActualWidth > 4) { c.PushClip(new RectangleGeometry(new Rect(RenderSize))); Draw(Name_, c, ActualWidth, ActualHeight, P, T, Photo); c.Pop(); } }

    // ---- the full-screen show ----
    public static DateTime Landed = DateTime.MinValue;   // when the last file came: Germu is pleased for a while
    static Window win; static PhoneFx fx; static DateTime began; static int landed; static string lastName;
    static bool showing, given;   // PhoneShow is playing; it has a photo
    static bool Off { get { return !Settings.Bool("phone.fxon", true) || !SystemParameters.ClientAreaAnimation; } }
    public static bool Busy { get { return win != null || showing; } }
    // A phone is there: the effect gets ready, so the first photo finds it open.
    public static void Watch() { Phone.Changed += () => { if (Phone.Connected && !Off && PhoneShow.Names.Contains(Chosen)) PhoneShow.Warm(Chosen); }; }
    public static void Play(ImageSource photo, string name = null)
    {
        if (Off || Busy) return;   // one at a time: more photos join the show that is running
        name = name ?? Chosen;
        if (PhoneShow.Names.Contains(name))
        {
            showing = true; given = photo != null;
            PhoneShow.Play(name, photo, ok => App.UI.BeginInvoke(new Action(() => { showing = false; if (!ok) Play(photo, "Rainbow"); })));   // no web engine or no graphics card: the drawn one
            return;
        }
        fx = new PhoneFx { Name_ = name, Photo = photo };
        win = new Window { Left = Scr.L, Top = Scr.T, Width = Scr.W, Height = Scr.H, Content = fx };
        UI.Overlay(win, true); win.SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(win).Handle);
        began = DateTime.Now; win.Show();
        var last = DateTime.MinValue; EventHandler tick = null;
        tick = (s, e) =>
        {
            var now = DateTime.Now; if ((now - last).TotalMilliseconds < 21) return; last = now;   // about 45 a second: a full-screen see-through window is the most costly thing Windows can redraw
            fx.T = (now - began).TotalMilliseconds; fx.P = fx.T / 1000 / Long;
            if (fx.P >= 1) { CompositionTarget.Rendering -= tick; win.Close(); win = null; fx = null; return; }
            fx.InvalidateVisual();
        };
        CompositionTarget.Rendering += tick;
    }

    // A file is on the PC (checked): it joins the show, and when it was the last one the notch says so.
    public static void Land(ImageSource photo, string name, int left)
    {
        landed++; lastName = name; Landed = DateTime.Now;
        if (!Busy) Play(photo); else if (showing) { if (!given && photo != null) { given = true; PhoneShow.Photo(photo); } } else if (fx.Photo == null) fx.Photo = photo;
        if (left > 0) return;
        int n = landed; landed = 0;
        Notify.Own("germu.phone", n == 1 ? lastName : n + " files from your phone", n == 1 ? "From your phone" : "In Downloads, From phone");
    }

    // ---- drawing ----
    static double Clamp(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
    static double Out(double x) { return 1 - Math.Pow(1 - Clamp(x), 3); }
    static Color C(uint rgb, double a) { return Color.FromArgb((byte)(255 * Clamp(a)), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
    static Brush B(uint rgb, double a = 1) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }
    static Brush Line(double x0, double y0, double x1, double y1, params GradientStop[] s) { var b = new LinearGradientBrush(new GradientStopCollection(s), new Point(x0, y0), new Point(x1, y1)) { MappingMode = BrushMappingMode.Absolute }; b.Freeze(); return b; }
    static GradientStop S(uint rgb, double a, double at) { return new GradientStop(C(rgb, a), at); }
    static Geometry Shape(IList<Point> p) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p[0], true, true); c.PolyLineTo(p, true, true); } g.Freeze(); return g; }

    static readonly Brush Sky = Line(0, 0, 0, 1, S(0xFF8A4C, 1, 0), S(0xEF2F7A, 1, .6), S(0x5A1684, 1, 1));
    static void Card(DrawingContext c, ImageSource pic, double x, double y, double s, double a, double rot)
    {
        if (a <= 0 || s <= 1) return;
        c.PushOpacity(Clamp(a)); c.PushTransform(new TranslateTransform(x, y)); c.PushTransform(new RotateTransform(rot * 180 / Math.PI));
        double w = s, h = s; if (pic != null) { double k = pic.Width / Math.Max(1, pic.Height); if (k > 1) h = s / Math.Min(k, 1.8); else w = s * Math.Max(k, .55); }
        for (int i = 1; i <= 4; i++) c.DrawRoundedRectangle(B(0, .09), null, new Rect(-w / 2 - i * s * .025, -h / 2 - i * s * .015, w + i * s * .05, h + i * s * .05), s * .16, s * .16);
        var r = new Rect(-w / 2, -h / 2, w, h); var pen = new Pen(Brushes.White, Math.Max(1.5, s * .035));
        if (pic != null) { var ib = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }; c.DrawRoundedRectangle(ib, pen, r, s * .1, s * .1); }
        else
        {
            var g = new LinearGradientBrush(new GradientStopCollection { S(0xFF8A4C, 1, 0), S(0xEF2F7A, 1, .6), S(0x5A1684, 1, 1) }, 90);
            c.DrawRoundedRectangle(g, pen, r, s * .14, s * .14); c.DrawEllipse(B(0xFFD76A), null, new Point(0, -s * .04), s * .19, s * .19);
        }
        c.Pop(); c.Pop(); c.Pop();
    }

    // p: 0..1 through the whole move; t: milliseconds, for things that keep moving
    public static void Draw(string name, DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        if (p < 0 || p >= 1) return;
        double end = 1 - Clamp((p - .92) / .08); c.PushOpacity(end);
        if (name == "Aurora") Aurora(c, W, H, p, t, pic); else Rainbow(c, W, H, p, t, pic);
        c.Pop();
    }

    static void Rainbow(DrawingContext c, double W, double H, double p, double t, ImageSource pic)
    {
        double env = Math.Sin(Math.PI * Clamp(p)), front = W * (1.08 - Out(p) * .95), w = W * .30;
        for (int k = 0; k < 3; k++)
        {
            double x = front + k * W * .13, a = env * (.62 - k * .17);
            var g = Line(x - w / 2, 0, x + w / 2, 0, S(0xFF5A78, 0, 0), S(0xFF6E82, a, .18), S(0xFFCD6E, a, .34), S(0x96FFB4, a, .5), S(0x6EC8FF, a, .66), S(0xBE82FF, a, .82), S(0xBE82FF, 0, 1));
            var pts = new List<Point> { new Point(x - w, 0) };
            for (int i = 0; i <= 14; i++) { double y = H * i / 14; pts.Add(new Point(x - w / 2 + Math.Sin(y / H * 3.2 + t / 420 + k) * W * .03, y)); }
            pts.Add(new Point(x + w, H)); pts.Add(new Point(x + w, 0)); c.DrawGeometry(g, null, Shape(pts));
        }
        c.DrawRectangle(Line(W, 0, W * .8, 0, S(0xFFFFFF, .9 * env, 0), S(0xFFFFFF, 0, 1)), null, new Rect(W * .8, 0, W * .2, H));
        double q = Out((p - .12) / .7); Card(c, pic, W * (1.1 - q * .22), H * (.5 - q * .3), H * (.26 - q * .1), (p - .1) * 8, (1 - q) * -.25);
    }
}
