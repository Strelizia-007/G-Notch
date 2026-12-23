using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using WF = System.Windows.Forms;

// Shake files from side to side while you drag them and the shelf springs out under the cursor. Off by default; the mouse hook that is there anyway (ClockDrag) sees the shake.
// Only a drag shows Windows' own window with the picture of what is dragged (SysDragImage), so moving a window or drawing never counts; what is dragged, Windows says once the shelf lies under it.
static class Shake
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    static volatile bool on, held; public static bool On { get { return on; } } static readonly Hand hand = new Hand(); static ShakeTray tray;

    public static void Start() { Sync(); Settings.Changed += Sync; }
    static void Sync() { on = Settings.Bool("shelf.shake", false); }

    // on the hook's thread, for every move and click: numbers only
    public static void Mouse(int msg, int x, int y, uint time)
    {
        if (!on) return;
        if (msg == 0x200) { if (held && hand.Move(x, y, (int)time)) Tell(x, y, hand.Way); }
        else if (msg == 0x201) { hand.Rest(); held = true; }
        else if (msg == 0x202) { held = false; App.UI.BeginInvoke(new Action(() => { if (tray != null) tray.LetGo(); })); }
    }
    static void Tell(int x, int y, double way) { App.UI.BeginInvoke(new Action(() => Shaken(x, y, way))); }   // apart from Mouse, so a plain move makes no garbage
    static bool Dragging() { for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "SysDragImage", null)) != IntPtr.Zero;) if (IsWindowVisible(h)) return true; return false; }
    static void Shaken(int x, int y, double way) { if (tray != null || !held || !Dragging()) return; Open(x, y, way, false); if (App.Tracing) App.Log("shake: a drag"); }
    static void Open(int x, int y, double way, bool sure) { try { var t = new ShakeTray(way, sure); tray = t; t.Closed += (s, e) => tray = null; t.Put(x, y); t.Show(); } catch (Exception e) { tray = null; App.Log("shake: " + e.Message); } }
    internal static void Try() { if (tray != null) { tray.Leave(); return; } var p = WF.Control.MousePosition; Open(p.X, p.Y, 1, true); Task.Delay(9000).ContinueWith(x => App.UI.BeginInvoke(new Action(() => { if (tray != null) tray.Leave(); }))); }

    // Four quick strokes from side to side: three turns within 0.7 s, each stroke at least 50 pixels and mostly level (circles and scribbles are not)
    internal class Hand
    {
        const int Far = 50, Quick = 700; int dir, from, edge, edgeAt, low, high, turns; readonly int[] at = new int[3]; bool begun;
        public int Way { get { return dir; } }
        public void Rest() { begun = false; dir = turns = 0; }
        public bool Move(int x, int y, int t)
        {
            if (!begun) { begun = true; from = edge = x; edgeAt = t; low = high = y; return false; }
            low = Math.Min(low, y); high = Math.Max(high, y);
            if (dir == 0) { if (Math.Abs(x - from) >= Far) { dir = Math.Sign(x - from); edge = x; edgeAt = t; } return false; }
            if ((x - edge) * dir > 0) { edge = x; edgeAt = t; return false; }
            if ((edge - x) * dir < Far) return false;
            if (high - low > Math.Abs(edge - from) / 2) turns = 0; at[0] = at[1]; at[1] = at[2]; at[2] = edgeAt; turns++;
            from = edge; edge = x; edgeAt = t; dir = -dir; low = high = y;
            if (turns < 3 || t - at[0] > Quick) return false; turns = 0; return true;
        }
    }
}

// A glass pocket. It bursts out of the shake and swings on with it, leans to the cursor, and gives under the weight of every file that drops in.
class ShakeTray : Window
{
    const double W = 380, H = 260, Wide = 236, Tall = 108, Mouth = 26, Lip = 70, Mx = W / 2, My = 116;   // Mx, My: where the cursor is when it opens
    readonly Canvas body = new Canvas { Width = Wide, Height = Tall }, fall = new Canvas { Width = Wide, Height = Tall }, kept = new Canvas { Width = Wide, Height = Tall };
    readonly ScaleTransform bs = new ScaleTransform(); readonly RotateTransform br = new RotateTransform(); readonly TranslateTransform bt = new TranslateTransform(), light = new TranslateTransform(), jump = new TranslateTransform();
    readonly Border lit; readonly Ellipse glow; readonly TextBlock head = UI.Text("Drop to keep on the shelf", 13, UI.White, FontWeights.SemiBold), note = UI.Text("", 11, UI.Grey, FontWeights.Normal);
    readonly SpringRun run; readonly List<Thing> things = new List<Thing>();
    double x, vx, size = .2, vs, q, vq, tilt, vt, near, lamp, want, wait, gone = -1; bool sure, took, shut;
    sealed class Thing { public Image Face; public double X, Y, Vy, Turn, Wait; public bool In; }
    static T Cold<T>(T b) where T : Freezable { b.Freeze(); return b; }

    public ShakeTray(double way, bool sure)
    {
        UI.Overlay(this, true); Width = W; Height = H; AllowDrop = true; Background = UI.B(0x01000000);   // not quite clear: Windows only drops on what can be hit
        run = new SpringRun(Step); this.sure = sure; vx = way * 1500; double r = 28; var a = Theme.Accent; Color top = Theme.Shade(a, -.62, 0xF6), low = Theme.Shade(a, -.86, 0xF6), warm = Theme.Shade(a, .45, 0x9C);
        Action<UIElement, double, double> put = (e, l, t) => { Canvas.SetLeft(e, l); Canvas.SetTop(e, t); body.Children.Add(e); };
        put(new Ellipse { Width = Wide + 50, Height = 54, Fill = Cold(new RadialGradientBrush(Color.FromArgb(0x96, 0, 0, 0), Color.FromArgb(0, 0, 0, 0))) }, -25, Tall - 25);
        put(new Border { Width = Wide, Height = Tall, CornerRadius = new CornerRadius(r), Background = Cold(new LinearGradientBrush(Theme.Shade(a, -.7, 0xF2), Theme.Shade(a, -.9, 0xF6), 90)), BorderBrush = UI.B(0x40FFFFFF), BorderThickness = new Thickness(1) }, 0, 0);
        put(new Border { Width = Wide - 20, Height = Tall - 20, CornerRadius = new CornerRadius(r - 9), Background = Cold(new LinearGradientBrush(Color.FromArgb(0xD8, 0, 0, 0), Color.FromArgb(0x70, 0, 0, 0), 90)) }, 10, 10);
        kept.RenderTransform = jump; put(kept, 0, 0); put(fall, 0, 0);
        glow = new Ellipse { Width = 190, Height = 120, Fill = Cold(new RadialGradientBrush(warm, Color.FromArgb(0, warm.R, warm.G, warm.B))), RenderTransform = light };
        var clip = new Canvas { Width = Wide, Height = Lip, Clip = Cold(new RectangleGeometry(new Rect(0, 0, Wide, Lip), r, r)) }; Canvas.SetLeft(glow, Wide / 2 - 95); Canvas.SetTop(glow, -62);
        clip.Children.Add(new Border { Width = Wide, Height = Lip, Background = Cold(new LinearGradientBrush(top, low, 90)) }); clip.Children.Add(glow);
        clip.Children.Add(new Border { Width = Wide, Height = Lip * .5, Background = Cold(new LinearGradientBrush(Color.FromArgb(0x30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90)) }); put(clip, 0, Tall - Lip);
        put(new Border { Width = Wide, Height = Lip, CornerRadius = new CornerRadius(r), BorderBrush = Cold(new LinearGradientBrush(Color.FromArgb(0x9C, 255, 255, 255), Color.FromArgb(0x1C, 255, 255, 255), 90)), BorderThickness = new Thickness(1) }, 0, Tall - Lip);
        var g = UI.Glyph("\uE7B8", 17, UI.Accent); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Children = { head, note } };
        put(new Border { Width = Wide, Height = Lip, Child = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { g, words } } }, 0, Tall - Lip);
        lit = new Border { Width = Wide + 4, Height = Tall + 4, CornerRadius = new CornerRadius(r + 2), BorderBrush = UI.Accent, BorderThickness = new Thickness(2), Opacity = 0 }; put(lit, -2, -2);
        body.RenderTransformOrigin = new Point(.5, 1); body.RenderTransform = new TransformGroup { Children = { bs, br, bt } }; Canvas.SetLeft(body, (W - Wide) / 2); Canvas.SetTop(body, My - Mouth);
        Content = new Canvas { Width = W, Height = H, Children = { body } }; Keep(); Pose(); body.Opacity = 0;

        DragEventHandler over = (s, e) => { e.Handled = true; e.Effects = !e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.None : (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects & DragDropEffects.Link; };   // never a move: that would let the other app remove the file
        DragEnter += (s, e) => { over(s, e); if (e.Effects == DragDropEffects.None) { if (!this.sure) Dispatcher.BeginInvoke(new Action(Close)); return; } want = 1; Come(); };   // text or a link: gone before it was seen
        DragOver += (s, e) => { over(s, e); near = Math.Max(-1, Math.Min(1, (e.GetPosition(this).X - Mx) / (Wide / 2))); run.Go(); };
        DragLeave += (s, e) => { want = 0; near = 0; run.Go(); };
        Drop += (s, e) => { over(s, e); if (e.Effects == DragDropEffects.None || took) return; Take((string[])e.Data.GetData(DataFormats.FileDrop), e.GetPosition(body)); };
        Loaded += (s, e) => { if (sure) { this.sure = false; Come(); } }; Closed += (s, e) => { shut = true; run.Stop(); };
    }
    // the cursor over the pocket's mouth, the pocket on the screen
    public void Put(int px, int py)
    {
        double k = Scr.K; var s = WF.Screen.FromPoint(new System.Drawing.Point(px, py)).Bounds; double side = (W - Wide) / 2 - 4;
        Left = Math.Max(s.Left / k - side, Math.Min(s.Right / k - W + side, px / k - Mx)); Top = Math.Max(s.Top / k - My + Mouth + 4, Math.Min(s.Bottom / k - My - Tall + Mouth - 4, py / k - My));
    }
    void Come() { if (sure) { run.Go(); return; } sure = true; body.Opacity = 1; Motions.FadeIn(body); run.Go(); }
    static string Count { get { int n = Shelf.Items.Count; return n == 0 ? "Files stay where they are" : (n == 1 ? "1 file" : n + " files"); } }
    // what is on the shelf already looks out of the pocket
    void Keep()
    {
        note.Text = Count + (took || Shelf.Items.Count == 0 ? "" : " there already"); kept.Children.Clear(); var l = Shelf.Items.AsEnumerable().Reverse().Take(5).ToList(); for (int i = 0; i < l.Count; i++) { var f = Face(l[i], 34); f.RenderTransformOrigin = new Point(.5, 1); f.RenderTransform = new RotateTransform((i * 37 % 13) - 6); Canvas.SetLeft(f, Wide / 2 - 17 + (i - (l.Count - 1) / 2.0) * 38); Canvas.SetTop(f, 13 + i * 5 % 4); kept.Children.Add(f); }
    }
    static Image Face(string path, double size) { return new Image { Source = ShellIcon.Get(path), Width = size, Height = size }; }

    void Take(string[] files, Point at, bool keep = true)
    {
        if (files == null || files.Length == 0) return; took = true; want = 0; near = 0;
        int many = Math.Min(5, files.Length); for (int i = 0; i < many; i++) { var t = new Thing { Face = Face(files[i], 44), X = at.X + (i - (many - 1) / 2.0) * 26, Y = at.Y - 22, Vy = -250 - 30 * i, Turn = i % 2 == 0 ? -1 : 1, Wait = .045 * i }; t.Face.RenderTransformOrigin = new Point(.5, .5); fall.Children.Add(t.Face); things.Add(t); }
        if (keep) Shelf.Add(files); head.Text = "On the shelf"; note.Text = Count; if (keep) run.Go();   // the pictures step it by hand
    }
    public void LetGo() { if (!took) Task.Delay(500).ContinueWith(x => App.UI.BeginInvoke(new Action(() => { if (!took) Leave(); }))); }   // the drop itself arrives a moment after the button
    public void Leave() { if (shut || gone >= 0) return; if (!sure || body.Opacity == 0) { Close(); return; } gone = 0; run.Go(); }

    bool Step(double dt)
    {
        if (!Motions.Full) { size = 1; x = q = tilt = 0; lamp = want; if (gone >= 0) { Dispatcher.BeginInvoke(new Action(() => Motions.FadeOut(body, Close))); return false; } if (took) { foreach (var t in things) t.Face.Visibility = Visibility.Hidden; LeaveSoon(); } Pose(); return false; }
        Notch.Step(ref x, ref vx, 0, dt, 300, 13); Notch.Step(ref size, ref vs, 1, dt, 330, 19); Notch.Step(ref q, ref vq, 0, dt, 520, 17); Notch.Step(ref tilt, ref vt, near * 5, dt, 160, 14); lamp = Glide.Near(lamp, want, dt, 12);
        foreach (var t in things)
        {
            if (t.In) continue; if (t.Wait > 0) { t.Wait -= dt; continue; } t.Vy += 3600 * dt; t.Y += t.Vy * dt; t.X = Glide.Near(t.X, Wide / 2 + t.Turn * 26, dt, 9); if (t.Y > Tall - Lip + 34 && t.Vy > 0) { t.In = true; vq += 3.1; vt -= t.Turn * 26; }   // it lands: the pocket gives
        }
        if (took && gone < 0 && things.All(t => t.In)) { if (wait == 0) Keep(); wait += dt; if (wait > .5) gone = 0; }   // they look out of the pocket with the others
        if (gone >= 0) { gone += dt / .2; if (gone >= 1) { Dispatcher.BeginInvoke(new Action(Close)); gone = 1; Pose(); return false; } }
        Pose(); return gone >= 0 || took || Math.Abs(x) > .2 || Math.Abs(vx) > 3 || Math.Abs(size - 1) > .002 || Math.Abs(vs) > .02 || Math.Abs(q) > .002 || Math.Abs(vq) > .02 || Math.Abs(tilt - near * 5) > .03 || Math.Abs(vt) > .3 || Math.Abs(lamp - want) > .01;
    }
    void LeaveSoon() { Task.Delay(900).ContinueWith(x => App.UI.BeginInvoke(new Action(() => { if (!shut) Motions.FadeOut(body, () => { if (!shut) Close(); }); }))); }
    void Pose()
    {
        double e = Math.Max(0, gone), ee = e * e, s = size * (1 - .55 * ee), fast = Math.Min(.12, Math.Abs(vx) / 9000); bs.ScaleX = Math.Max(.01, s * (1 + q * .5 + fast)); bs.ScaleY = Math.Max(.01, s * (1 - q - fast));
        br.Angle = tilt + Math.Max(-14, Math.Min(14, vx * .011)); jump.Y = -Math.Max(-.03, q) * 90; bt.X = x; bt.Y = took ? -64 * ee : 26 * ee; if (gone >= 0) body.Opacity = 1 - ee; light.X = near * 78; glow.Opacity = .5 + .5 * lamp + Math.Min(.4, Math.Abs(q) * 3); lit.Opacity = lamp;
        foreach (var t in things)
        {
            var f = t.Face; Canvas.SetLeft(f, t.X - 22); Canvas.SetTop(f, t.Y - 22); if (t.In && f.Visibility == Visibility.Visible) f.Visibility = Visibility.Hidden; double k = Math.Max(.62, Math.Min(1.1, 1.1 - (t.Y - 10) / 110)), pull = Math.Min(.22, Math.Abs(t.Vy) / 5200);
            f.RenderTransform = new MatrixTransform(Turned(k * (1 - pull), k * (1 + pull), t.Turn * Math.Min(24, Math.Abs(t.Vy) * .02)));
        }
    }
    static Matrix Turned(double sx, double sy, double angle) { var m = new Matrix(); m.Scale(sx, sy); m.Rotate(angle); return m; }

    // the shelf arriving, then two files going in and the exit, for --render
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5 }; string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); var files = new[] { System.IO.Path.Combine(win, "explorer.exe"), System.IO.Path.Combine(win, "win.ini"), System.IO.Path.Combine(Wallpaper.Root, "germu.ico") }; var had = Shelf.Items; const double drop = .8;
        foreach (double at in new[] { .02, .06, .11, .18, .3, .88, 1.02, 1.12, 1.28, 1.8 })
        {
            Shelf.Items = files.Take(2).ToList(); var w = new ShakeTray(1, true) { sure = true, want = 1 }; w.body.Opacity = 1; bool put = false;
            for (double t = 0; t < at; t += .01) { if (t >= drop && !put) { put = true; Shelf.Items = files.ToList(); w.Take(files, new Point(Wide / 2 + 20, 0), false); } w.Step(.01); }
            var c = (UIElement)w.Content; w.Content = null; all.Children.Add(c);
        }
        Shelf.Items = had; return new Window { Content = all };
    }
}
