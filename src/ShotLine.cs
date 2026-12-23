using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// Screenshots you did nothing with yet hang on a cord at the right edge, like photos drying. They swing, tuck themselves away, and come out when you point at them. The last five, until G-Notch closes.
class ShotLine : Window
{
    const double Wide = 190, First = 34, Step = 112, W = 128, H = 86; internal const int Most = 5;
    class Shot { public byte[] Png; public string File; public Grid Face; public double Y, To, Vy, A, Va, Fall = -1, Tilt; public TranslateTransform At = new TranslateTransform(); public RotateTransform Turn = new RotateTransform(); }
    internal static bool Middle; static ShotLine line; public static bool On { get { return Settings.Bool("shot.line", true); } }
    readonly List<Shot> shots = new List<Shot>(); readonly Canvas room = new Canvas(); readonly Polyline cord = new Polyline { StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round }, shade = new Polyline { StrokeThickness = 4.5, Stroke = UI.B(0x40000000) }; readonly Border tab = new Border { Width = 9, Height = 52, CornerRadius = new CornerRadius(5, 0, 0, 5), Background = UI.Panel, BorderBrush = UI.B(0x60FFFFFF), BorderThickness = new Thickness(1, 1, 0, 1), Opacity = 0, Child = new Border { Width = 2.5, Height = 24, CornerRadius = new CornerRadius(1), Background = UI.Accent } };   // all you see while it is tucked away, so it is not in the way of scroll bars
    readonly TranslateTransform slide = new TranslateTransform(Wide, 0); readonly SpringRun run; readonly DispatcherTimer tuck = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }, look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    double x = Wide, vx, clock, stir, lastX; bool hidden, busy;

    // where number i hangs, and one step of a card that hangs from its peg: pulled straight down, swinging less and less
    internal static double Place(int i) { return First + i * Step; }
    internal static void Swing(ref double a, ref double v, double dt) { v += (-a * 62 - v * 2.1) * dt; a += v * dt; }

    public static void Hang(BitmapSource pic, string file)
    {
        if (!On && !Middle || pic == null) return; var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(pic)); var m = new MemoryStream(); e.Save(m); if (line == null) { line = new ShotLine(); line.Closed += (s, x) => line = null; line.Show(); } line.Add(new Shot { Png = m.ToArray(), File = file });
    }
    static BitmapSource Open(byte[] png, int wide) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; if (wide > 0) b.DecodePixelWidth = wide; b.StreamSource = new MemoryStream(png); b.EndInit(); b.Freeze(); return b; }

    ShotLine()
    {
        UI.Overlay(this, true); Title = "Screenshots on a line"; Width = Wide; Height = Math.Min(Scr.H - 150, First + Most * Step + 40); Left = Middle ? Scr.Mid - Wide + 84 : Scr.R - Wide; Top = Scr.T + 84; ClipToBounds = false; room.RenderTransform = slide; Content = new Canvas { Children = { tab, room } }; Canvas.SetLeft(tab, Wide - 9); Canvas.SetTop(tab, First + 8); var nail = new Ellipse { Width = 9, Height = 9, Fill = Mat.Down(Color.FromRgb(240, 242, 248), Color.FromRgb(120, 126, 140)) }; Canvas.SetLeft(nail, Wide - 88); Canvas.SetTop(nail, 0); cord.Stroke = UI.B(0xFFF0E6D2); room.Children.Add(shade); room.Children.Add(cord); room.Children.Add(nail);
        run = new SpringRun(Move); tuck.Tick += (s, e) => { tuck.Stop(); if (!busy && !room.IsMouseOver && !tab.IsMouseOver) { hidden = true; run.Go(); } }; room.MouseEnter += (s, e) => { hidden = false; tuck.Stop(); run.Go(); }; tab.MouseEnter += (s, e) => { hidden = false; tuck.Stop(); tuck.Start(); run.Go(); }; room.MouseLeave += (s, e) => { tuck.Stop(); tuck.Start(); }; room.MouseMove += (s, e) => { double at = e.GetPosition(this).X; stir = at - lastX; lastX = at; };
        look.Tick += (s, e) => { var v = Native.ForegroundIsFullscreen() ? Visibility.Hidden : Visibility.Visible; if (Visibility != v) Visibility = v; }; look.Start(); Closed += (s, e) => { tuck.Stop(); look.Stop(); };
    }
    void Add(Shot s)
    {
        var pic = Open(s.Png, (int)(W * 2 * Scr.K)); double k = Math.Min(W / pic.Width, H / pic.Height), w = Math.Max(46, pic.Width * k), h = Math.Max(30, pic.Height * k); var img = new Image { Source = pic, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        var paper = new Border { Width = w + 10, Height = h + 14, Background = Mat.Down(Colors.White, Color.FromRgb(232, 230, 226)), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 5, 5, 9), Child = img, BorderBrush = UI.B(0x30000000), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top };
        var peg = new Border { Width = 11, Height = 25, CornerRadius = new CornerRadius(3), Background = Mat.Down(Color.FromRgb(236, 190, 128), Color.FromRgb(176, 122, 66)), BorderBrush = UI.B(0x70402000), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -13, 0, 0), Child = new Border { Height = 2.5, Background = UI.B(0xFF8D99A8), VerticalAlignment = VerticalAlignment.Center } };
        s.Face = new Grid { Children = { new Border { Margin = new Thickness(3, 4, -3, -4), Background = UI.B(0x38000000), CornerRadius = new CornerRadius(5) }, paper, peg }, Cursor = Cursors.Hand, ToolTip = "Click to pin it on the screen, drag it into an app, right-click for more", RenderTransformOrigin = new Point(.5, 0), RenderTransform = new TransformGroup { Children = { s.Turn, s.At } } }; Canvas.SetLeft(s.Face, Wide - 84 - (w + 10) / 2);
        s.Tilt = (shots.Count % 2 == 0 ? 1 : -1) * 2.2; s.Y = -H - 30; s.A = 24; foreach (var o in shots) o.Va += 60 + 40 * (o.Y / 500); shots.Insert(0, s); room.Children.Add(s.Face); Mouse_(s); while (shots.Count(o => o.Fall < 0) > Most) Drop(shots.Last(o => o.Fall < 0)); Order(); hidden = false; tuck.Stop(); tuck.Start(); if (!Motions.Any) { foreach (var o in shots) { o.Y = o.To; o.A = 0; } x = 0; } run.Go();
    }
    void Order() { int n = 0; foreach (var s in shots.Where(o => o.Fall < 0)) s.To = Place(n++); if (n == 0) { hidden = true; tuck.Stop(); } }
    void Drop(Shot s) { if (s.Fall >= 0) return; s.Fall = 0; s.Vy = -60; s.Va = 140 * (s.Tilt > 0 ? 1 : -1); s.Face.IsHitTestVisible = false; Order(); run.Go(); if (!Motions.Any) Gone(s); }
    void Gone(Shot s) { shots.Remove(s); room.Children.Remove(s.Face); if (shots.Count == 0) Close(); }

    void Mouse_(Shot s)
    {
        Point from = new Point(); bool armed = false; s.Face.MouseEnter += (o, e) => { s.Va += Math.Max(-190, Math.Min(190, -stir * 26)) - 25; run.Go(); }; s.Face.MouseLeftButtonDown += (o, e) => { from = e.GetPosition(this); armed = true; }; s.Face.MouseLeftButtonUp += (o, e) => { if (armed) Pin(s); armed = false; };
        s.Face.MouseMove += (o, e) => { if (!armed || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - from).Length < 7) return; armed = false; busy = true; Shots.Try(() => { var got = DragDrop.DoDragDrop(s.Face, new DataObject(DataFormats.FileDrop, new[] { Path_(s) }), DragDropEffects.Copy); if (got != DragDropEffects.None) Drop(s); }); busy = false; tuck.Stop(); tuck.Start(); };
        s.Face.MouseDown += (o, e) => { if (e.ChangedButton == MouseButton.Middle) Drop(s); };
        s.Face.MouseRightButtonUp += (o, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true }.Header("Screenshot").Item("\uE718", "Pin it on the screen", () => Pin(s)).Item("\uE8C8", "Copy", () => Shots.Try(() => { ClipHistory.Ignore = true; Clipboard.SetImage(Open(s.Png, 0)); ClipHistory.Ignore = false; Osd.Show("\uE8C8", "Copied", -1); })).Item("\uE74E", "Save in Pictures", () => Shots.Try(() => { Path_(s); Osd.Show("\uE73E", "Saved in Pictures, G-Notch", -1); Drop(s); })).Item("\uE8D2", "Copy or translate its text", () => Shots.Read(Open(s.Png, 0))).Item("\uE790", "Put it on a nice ground", () => { App.Open(new FramerPanel(Open(s.Png, 0))); Drop(s); }).Line().Item("\uE711", "Take it off", () => Drop(s)).Item("\uE74D", "Take all off", () => { foreach (var a in shots.ToList()) Drop(a); }).Show(); };
    }
    static string Path_(Shot s) { return s.File ?? (s.File = Shots.Save(Open(s.Png, 0))); }
    void Pin(Shot s) { Shots.Try(() => new PinnedShot(Open(s.Png, 0), Left - 420, Top + s.Y + 260).Show()); Drop(s); }

    bool Move(double dt)
    {
        dt = Math.Min(.04, dt); clock += dt; bool more = false; double goal = hidden ? Wide : 0; for (int n = 0; n < 4; n++) { double d = dt / 4; vx += ((goal - x) * 130 - vx * Motions.Brake(130, 16)) * d; x += vx * d; foreach (var s in shots) { if (s.Fall >= 0) { s.Vy += 2100 * d; s.Y += s.Vy * d; s.A += s.Va * d; s.Fall += d; } else { s.Vy += ((s.To - s.Y) * 95 - s.Vy * Motions.Brake(95, 11)) * d; s.Y += s.Vy * d; Swing(ref s.A, ref s.Va, d); } } }
        if (Math.Abs(goal - x) > .3 || Math.Abs(vx) > 1) more = true; else { x = goal; vx = 0; } slide.X = Math.Max(-8, x); tab.Opacity = shots.Any(s => s.Fall < 0) ? Math.Max(0, Math.Min(1, (x - Wide * .7) / (Wide * .25))) : 0;
        foreach (var s in shots.ToList()) { if (s.Fall >= 0) { if (s.Y > ActualHeight + 120 || s.Fall > 1.2) { Gone(s); continue; } s.Face.Opacity = Math.Max(0, 1 - s.Fall * 1.4); more = true; } else if (Math.Abs(s.To - s.Y) > .3 || Math.Abs(s.Vy) > 1 || Math.Abs(s.A) > .12 || Math.Abs(s.Va) > .6) more = true; else { s.Y = s.To; s.A = s.Va = s.Vy = 0; } s.At.Y = s.Y; s.At.X = Bend(s.Y); s.Turn.Angle = s.Tilt + Math.Max(-70, Math.Min(70, s.A)); }
        double low = shots.Where(s => s.Fall < 0).Select(s => s.Y).DefaultIfEmpty(-40).Max() + 26; var p = new PointCollection(); for (double y = 4; y < low; y += 9) p.Add(new Point(Wide - 84 + Bend(y), y)); p.Add(new Point(Wide - 84 + Bend(low), low)); cord.Points = p; shade.Points = new PointCollection(p.Select(q => new Point(q.X + 2, q.Y + 2))); return more;
    }
    // the cord gives a little where the cards pull at it
    double Bend(double y) { double b = 0; foreach (var s in shots) if (s.Fall < 0) b += -s.A * .22 * Math.Exp(-Math.Abs(y - s.Y) / 90); return b + 3 * Math.Sin(y / 95); }
    internal static void Clear() { if (line != null) line.Close(); }
}
