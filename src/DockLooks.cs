using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// The dock of every notch style but Classic. It follows the notch's style:
//   Minimal  a short bar at rest; it springs open when the cursor comes to it
//   Horizon  one glass bar along the whole edge, with your song, headphones, weather, clock and notifications in it
//   Droplet  liquid: a drop swells under the cursor and lifts the icon; a click makes the icon jump
//   Nook     a lens: icons grow and the others make room
//   Pulse    a dark bar with light along its foot that follows the cursor and sweeps by when the song changes
partial class DockBar
{
    string look = "classic"; Border startTile;

    double Off { get { return look == "horizon" ? (glass.Width - row.ActualWidth) / 2 : 2; } }   // from the row of icons to the glass behind it

    // ---- one step of the icons; true while anything moves ----
    bool Motion(double dt)
    {
        bool moving = glass.Step(mouseX + Off, dt), over = !double.IsNaN(mouseX);
        if (look == "mini")
        {
            global::Notch.Step(ref open, ref openV, wantOpen ? 1 : 0, dt, wantOpen ? 260 : 210, wantOpen ? 19 : 30);
            if (Math.Abs(open - (wantOpen ? 1 : 0)) < .002 && Math.Abs(openV) < .02) { open = wantOpen ? 1 : 0; openV = 0; } else moving = true;
            ShowOpen();
        }
        double[] size = null; if (look == "nook") size = new double[items.Count];
        double k = 1 - Math.Exp(-dt / (over ? .04 : .08));
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i]; double d = over ? Math.Abs(mouseX - it.Center) : 1e9, goal = 1, rise = 0;
            if (look == "droplet") { double n = Bell(d / (Slot * 1.5)); goal = 1 + .24 * n; rise = -13 * n; }
            else if (look == "nook") { double n = Bell(d / Reach); goal = 1 + (MaxScale - 1) * n; }
            else if (look == "mini") { double n = Bell(d / (Slot * 1.6)); goal = 1 + .2 * n; rise = -4 * n; }
            else if (d < Slot / 2) { goal = look == "horizon" ? 1.16 : 1.1; rise = look == "pulse" ? -5 : 0; }
            double s = it.Zoom.ScaleX, y = it.Lift.Y;
            if (look == "droplet" || look == "mini")
            {
                global::Notch.Step(ref s, ref it.VS, goal, dt, 330, 17); global::Notch.Step(ref y, ref it.VY, rise, dt, 300, 13);
                if (Math.Abs(s - goal) < .002 && Math.Abs(it.VS) < .02 && Math.Abs(y - rise) < .06 && Math.Abs(it.VY) < 1) { s = goal; y = rise; it.VS = it.VY = 0; } else moving = true;
            }
            else
            {
                s = Math.Abs(goal - s) < .002 ? goal : s + (goal - s) * k; y = Math.Abs(rise - y) < .05 ? rise : y + (rise - y) * k; if (s != goal || y != rise) moving = true;
            }
            it.Zoom.ScaleX = it.Zoom.ScaleY = s; it.Lift.Y = y; if (size != null) size[i] = s;
        }
        if (size != null) Spread(size);
        return moving;
    }
    static double Bell(double x) { double t = Math.Max(0, 1 - x); return t * t * (3 - 2 * t); }

    // Nook: every icon pushes its neighbours aside by what it grew; the point under the cursor stays where it is, so what you aim at never runs away
    double lens = double.NaN;
    void Spread(double[] size)
    {
        if (!double.IsNaN(mouseX)) lens = mouseX;
        var at = items.Select(i => i.Center).ToArray(); double left, right; var x = Push(size, at, Slot, IconSize, double.IsNaN(lens) ? 0 : lens, out left, out right);
        for (int i = 0; i < items.Count; i++) { items[i].Lift.X = x[i]; items[i].Dot.RenderTransform = new TranslateTransform(x[i], 0); }
        if (startTile != null) startTile.RenderTransform = new TranslateTransform(-left, 0); divider.RenderTransform = new TranslateTransform(items.Count == 0 ? 0 : DividerShift(x, at), 0);
        glass.Grow(left, right);
    }
    double DividerShift(double[] x, double[] at) { double d = divider.TranslatePoint(new Point(0, 0), row).X - divider.RenderTransform.Value.OffsetX; for (int i = 0; i < at.Length; i++) if (at[i] > d) return i == 0 ? x[0] : (x[i - 1] + x[i]) / 2; return x[x.Length - 1]; }
    // size: how big each icon is (1 = normal), at: its centre. Gives the shift of every icon, and how far the two ends of the bar move out.
    internal static double[] Push(double[] size, double[] at, double slot, double icon, double mouse, out double left, out double right)
    {
        double sum = 0, under = 0; var x = new double[size.Length];
        for (int i = 0; i < size.Length; i++)
        {
            double e = (size[i] - 1) * icon, from = at[i] - slot / 2; x[i] = sum + e / 2;
            under += e * Math.Max(0, Math.Min(1, (mouse - from) / slot)); sum += e;
        }
        for (int i = 0; i < x.Length; i++) x[i] -= under;
        left = under; right = sum - under; return x;
    }
    // Droplet: the clicked icon jumps out of the liquid and falls back
    void Jump(double x) { if (look != "droplet") return; foreach (var it in items) if (Math.Abs(x - it.Center) < Slot / 2) { it.VY = -430; it.VS = 2.2; } }

    // ---- Minimal: closed to a short bar until the cursor comes near ----
    double open = 1, openV; bool wantOpen = true; DateTime nearAt = DateTime.Now; readonly ScaleTransform rowSize = new ScaleTransform(1, 1);
    void Near(bool inSpan, double fromEdge)
    {
        if (look != "mini") return; var now = DateTime.Now;
        if (inSpan && fromEdge <= (wantOpen ? Base + 6 + MaxIcon * .5 : 16) || PopMenu.IsOpen || preview.IsVisible) nearAt = now;
        bool want = now - nearAt < TimeSpan.FromMilliseconds(500); if (want == wantOpen) return;
        wantOpen = want; if (!SystemParameters.ClientAreaAnimation) { open = want ? 1 : 0; ShowOpen(); } else StartAnimating();
    }
    void ShowOpen()
    {
        double o = Math.Max(0, open); glass.Open = o; row.Opacity = Math.Max(0, Math.Min(1, o * 1.6 - .6)); rowSize.ScaleX = .55 + .45 * o; rowSize.ScaleY = .4 + .6 * o; row.IsHitTestVisible = wantOpen;
    }
    // back to a plain state when the style or size changes
    void Rest()
    {
        row.RenderTransformOrigin = new Point(.5, 1); row.RenderTransform = rowSize; if (look != "mini") { open = 1; wantOpen = true; } nearAt = DateTime.Now; ShowOpen(); lens = double.NaN; glass.Grow(0, 0);
        if (startTile != null) { startTile.RenderTransform = null; startTile.Margin = new Thickness(6, 0, 6, look == "horizon" ? (Base - 38) / 2 : 9); } divider.RenderTransform = new TranslateTransform(); divider.Margin = new Thickness(4, 0, 4, look == "horizon" ? (Base - 32) / 2 : 12);
        bool hz = look == "horizon"; barLeft.Visibility = barRight.Visibility = hz ? Visibility.Visible : Visibility.Collapsed; if (hz && cells.Count > 0) DressBar();   // first call: the parts are not there yet
    }

    // ---- Horizon: what else is in the bar ----
    readonly StackPanel barLeft = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
    readonly StackPanel barRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
    readonly Border bArt = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8) }; readonly TextBlock bTitle = UI.Text("", 12, UI.White, FontWeights.SemiBold), bArtist = UI.Text("", 10.5, UI.Grey, FontWeights.Normal), bBuds = UI.Text("", 11.5, UI.White, FontWeights.SemiBold), bTemp = UI.Text("", 12, UI.White, FontWeights.SemiBold), bSky = UI.Glyph("\uE706", 15, UI.Accent), bTime = UI.Text("", 13, UI.White, FontWeights.SemiBold), bDate = UI.Text("", 10.5, UI.Grey, FontWeights.Normal), bCount = UI.Text("", 10, UI.Accent, FontWeights.SemiBold);
    Border bSong, bHead, bWeather; readonly List<Border> cells = new List<Border>();
    void BuildBar(Grid host)
    {
        host.Children.Add(barLeft); host.Children.Add(barRight);
        var names = new StackPanel { Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; bTitle.MaxWidth = bArtist.MaxWidth = 150; names.Children.Add(bTitle); names.Children.Add(bArtist);
        bSong = Part(barLeft, Line(bArt, names), Media.PlayPause, "Play / pause"); bHead = Part(barLeft, Line(UI.Glyph("\uE7F6", 15, UI.White), bBuds), () => App.Open(new ControlCenter()), "Headphones");
        bWeather = Part(barRight, Line(bSky, bTemp), () => App.Open(new Widgets()), "Weather and widgets");
        Part(barRight, UI.Glyph("\uE70E", 13, UI.White), () => App.Open(new BgApps()), "Apps in the background");
        Part(barRight, Line(UI.Glyph("\uE701", 14, UI.White), UI.Glyph("\uE767", 14, UI.White)), () => App.Open(new ControlCenter()), "Wi-Fi, sound and more");
        var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; bTime.HorizontalAlignment = bDate.HorizontalAlignment = HorizontalAlignment.Center; clock.Children.Add(bTime); clock.Children.Add(bDate);
        Part(barRight, clock, () => App.Open(new Widgets()), null);
        bCount.Margin = new Thickness(3, 0, 0, 8); Part(barRight, Line(UI.Glyph("\uEA8F", 15, UI.White), bCount), App.ShowNotes, "Notifications");
        // the light sweeps past when a new song starts (Pulse)
        string song = ""; Media.Changed += () => { if (Media.Title == song) return; song = Media.Title; if (look == "pulse" && active && !tucked && Media.Playing) { glass.Sweep(); StartAnimating(); } if (look == "horizon") PaintBar(); };
        Rest();
    }
    static StackPanel Line(params UIElement[] e)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (FrameworkElement x in e) { if (s.Children.Count > 0 && x.Margin.Left == 0) x.Margin = new Thickness(7, 0, 0, 0); s.Children.Add(x); } return s;
    }
    Border Part(Panel to, UIElement what, Action click, string tip) { var b = UI.Clickable(what, 10, click, tip); b.Padding = new Thickness(9, 0, 9, 0); b.Margin = new Thickness(3, 5, 3, 5); to.Children.Add(b); cells.Add(b); return b; }
    // up the side of the screen the bar is narrow: each part stands upright and shows only its short form
    void DressBar()
    {
        bool up = side != 0; barLeft.Height = barRight.Height = Base; barLeft.Margin = barRight.Margin = new Thickness(8, 0, 8, 0);
        foreach (var b in cells) { var c = (FrameworkElement)b.Child; c.LayoutTransform = new RotateTransform(-Angle(side)); b.Padding = up ? new Thickness(8, 0, 8, 0) : new Thickness(9, 0, 9, 0); var s = c as StackPanel; if (s != null && b != bSong && s.Children[0] != bTime) { s.Orientation = up ? Orientation.Vertical : Orientation.Horizontal; for (int i = 1; i < s.Children.Count; i++) ((FrameworkElement)s.Children[i]).Margin = up ? new Thickness(0, 4, 0, 0) : new Thickness(6, 0, 0, 0); foreach (FrameworkElement x in s.Children) x.HorizontalAlignment = HorizontalAlignment.Center; } }
        ((FrameworkElement)bTitle.Parent).Visibility = up ? Visibility.Collapsed : Visibility.Visible; PaintBar();
    }
    void PaintBar()
    {
        bool song = Media.HasSession; bSong.Visibility = song ? Visibility.Visible : Visibility.Collapsed;
        if (song) { bTitle.Text = Media.Title; bArtist.Text = Media.Artist; bArt.Background = Media.Art != null ? new ImageBrush(Media.Art) { Stretch = Stretch.UniformToFill } : (Brush)UI.Accent; }
        string buds = global::Notch.Headphones; bBuds.Text = buds; bHead.Visibility = buds.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        bool known = !double.IsNaN(Weather.Temp); bWeather.Visibility = known ? Visibility.Visible : Visibility.Collapsed; if (known) { bTemp.Text = Math.Round(Weather.Temp) + "\u00B0"; bSky.Text = Weather.Icon(Weather.Code); }
        var now = DateTime.Now; bTime.Text = now.ToString("h:mm"); bDate.Text = now.ToString("d MMM"); int n = global::Notch.Waiting; bCount.Text = n > 0 ? n.ToString() : "";
    }

    // the dock of each style, resting and with the cursor on it, as pictures
    public static void Pictures(string dir, Action<Window, double, string> snap)
    {
        foreach (var s in global::Notch.Styles)
        {
            global::Notch.Force = s; var d = new DockBar(); d.watch.Stop(); d.poll.Stop();
            foreach (bool on in new[] { false, true })
            {
                var c = (Grid)d.Content; c.LayoutTransform = null; double w = s == "horizon" ? 1400 : 760; c.Measure(new Size(w, 160)); c.Arrange(new Rect(0, 0, w, 160)); c.UpdateLayout(); d.glass.Width = s == "horizon" ? w : d.row.ActualWidth + 4;
                if (s == "mini") { d.wantOpen = on; d.open = on ? 1 : 0; d.ShowOpen(); }
                foreach (var it in d.items) it.Center = it.View.TranslatePoint(new Point(Slot / 2, 0), d.row).X;
                d.mouseX = on && d.items.Count > 0 ? d.items[d.items.Count / 2].Center : double.NaN; for (int i = 0; i < 90; i++) if (s == "classic") d.glass.Step(d.mouseX + 2, .016); else d.Motion(.016);
                c.Height = 150; d.Content = c; snap(d, w, System.IO.Path.Combine(dir, "dock-" + s + (on ? "-on" : "") + ".png")); ((Border)c.Parent).Child = null; d.Content = c;
            }
        }
        global::Notch.Force = null;
    }
}

partial class DockGlass
{
    public string Look = "classic"; public double Open = 1; double growL, growR, sweep = 1;
    public void Grow(double left, double right) { if (left == growL && right == growR) return; growL = left; growR = right; InvalidateVisual(); }
    public void Sweep() { sweep = 0; }

    // the same colour as the notch, solid where the style wants a solid dock
    Brush Solid_() { var c = ((SolidColorBrush)fill).Color; var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)); b.Freeze(); return b; }
    void Draw(DrawingContext c, double w, double h)
    {
        double a = Math.Max(0, Math.Min(1, up)); light = Theme.Accent; var white = pale ? Colors.Black : Colors.White;
        if (Look == "mini")
        {
            double o = Math.Max(0, Open), ww = 96 + (w - 96) * o, hh = Math.Max(4, 5 + (h - Head - 5) * o), r = Math.Min(hh / 2, 22); var bar = new Rect((w - ww) / 2, h - hh - (1 - Math.Min(1, o)) * 2, ww, hh);
            c.DrawRoundedRectangle(o < .35 ? Mix(o / .35) : fill, new Pen(new SolidColorBrush(Alpha(white, .22 * Math.Min(1, o))), 1), bar, r, r); return;
        }
        if (Look == "horizon")
        {
            c.DrawRectangle(fill, null, new Rect(0, Head, w, h - Head)); c.DrawRectangle(new LinearGradientBrush(Alpha(Colors.White, .10), Alpha(Colors.White, 0), 90), null, new Rect(0, Head, w, (h - Head) * .5));
            c.DrawRectangle(new SolidColorBrush(Alpha(white, .16)), null, new Rect(0, Head, w, 1));
            if (a > .01) { c.DrawRectangle(Glow(x, Head, 170, 2, Alpha(light, .95 * a), Alpha(light, 0)), null, new Rect(x - 170, Head, 340, 1.6)); c.DrawRectangle(Glow(x, Head, 130, h - Head, Alpha(light, .20 * a), Alpha(light, 0)), null, new Rect(x - 130, Head, 260, h - Head)); }
            return;
        }
        if (Look == "nook") { c.DrawRoundedRectangle(Solid_(), edge, new Rect(-growL + .5, Head + .5, Math.Max(1, w + growL + growR - 1), h - Head - 1), 20, 20); return; }
        if (Look == "droplet")
        {
            // one drop swells out of the bar: steep sides, round top; it sags a little while it runs after the cursor
            double r = (h - Head) / 2, wide = 34 + 16 * speed, tall = Math.Max(0, up) * (25 - 7 * speed), lean = Math.Max(-9, Math.Min(9, -vx * .008)); var g = new StreamGeometry();
            Func<double, double> top = px => { double d = Math.Abs(px - x - lean * .5) / wide, edgeOut = Math.Max(0, Math.Min(1, Math.Min(px, w - px) / 22)); return Head - tall * edgeOut * Math.Exp(-Math.Pow(d, 2.6) * 1.1); };
            using (var s = g.Open())
            {
                s.BeginFigure(new Point(0, Head + r), true, true); s.ArcTo(new Point(r, Head), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                if (tall > .1) for (double px = r; px < w - r; px += 3) s.LineTo(new Point(px, top(px)), true, true);
                s.LineTo(new Point(w - r, Head), true, false); s.ArcTo(new Point(w - r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false); s.LineTo(new Point(r, h), true, false); s.ArcTo(new Point(0, Head + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze(); c.DrawGeometry(Solid_(), null, g);
            c.PushClip(g); c.DrawRectangle(Glow(x - 12, Head - tall + 5, 26, 9, Alpha(Colors.White, .34 * a), Alpha(Colors.White, 0)), null, new Rect(x - 60, Head - 30, 120, 60));   // the wet shine on it
            if (ring < 1) { double e = 1 - Math.Pow(1 - ring, 3); c.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(Colors.White, .35 * (1 - ring))), 5 * (1 - ring) + 1), new Point(ringX, (h + Head) / 2), 12 + e * 90, 8 + e * 40); }
            c.Pop(); return;
        }
        // Pulse
        var box = new Rect(.5, Head + .5, w - 1, h - Head - 1); var body = new RectangleGeometry(box, 15, 15); c.DrawGeometry(fill, null, body);
        c.PushClip(body); if (a > .01) c.DrawRectangle(Glow(x, h, 120, h - Head, Alpha(light, .5 * a), Alpha(light, 0)), null, box); if (sweep < 1) Beam(c, -80 + (w + 160) * Ease(sweep), h, 1 - .3 * sweep); if (ring < 1) foreach (int d in new[] { -1, 1 }) Beam(c, ringX + d * ring * w * .7, h, 1 - ring); c.Pop();
        c.DrawGeometry(null, new Pen(new LinearGradientBrush(Alpha(light, .05), Alpha(light, .55), 90), 1.2), body); var lit = new LineGeometry(new Point(15, h - 1), new Point(w - 15, h - 1));
        if (a > .01) c.DrawGeometry(null, new Pen(Glow(x, h, 110, 12, Alpha(Colors.White, a), Alpha(light, 0)), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, lit);
    }
    void Beam(DrawingContext c, double at, double h, double a) { c.DrawRectangle(Glow(at, h, 90, 34, Alpha(light, .9 * a), Alpha(light, 0)), null, new Rect(at - 90, h - 40, 180, 40)); c.DrawRectangle(Glow(at, h, 46, 8, Alpha(Colors.White, .95 * a), Alpha(Colors.White, 0)), null, new Rect(at - 46, h - 8, 92, 8)); }
    static double Ease(double t) { return t * t * (3 - 2 * t); }
    // the resting bar is light, so you can find it on a dark wallpaper; it takes the dock's colour as it opens
    Brush Mix(double t) { var a = pale ? Color.FromArgb(150, 40, 36, 46) : Color.FromArgb(190, 235, 235, 240); var b = ((SolidColorBrush)fill).Color; Func<byte, byte, byte> m = (p, q) => (byte)(p + (q - p) * t); return new SolidColorBrush(Color.FromArgb(m(a.A, b.A), m(a.R, b.R), m(a.G, b.G), m(a.B, b.B))); }
}
