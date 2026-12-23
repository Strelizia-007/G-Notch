using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// The dock of every notch style but Classic. It follows the notch's style:
//   Minimal  a short bar at rest; it springs open when the cursor comes to it
//   Horizon  one glass bar along the whole edge, with your song, headphones, weather, clock and notifications in it
//   Droplet  a string of wet drops, one per icon; a drop swells under the cursor and lifts the icon; a click makes the icon jump
//   Nook     a shelf that grows out of the screen's edge, every icon in its own niche; a lens: icons grow and the others make room
//   Pulse    a neon sign: dark, cut corners, a glowing outline; light follows the cursor and sweeps by when the song changes
partial class DockBar
{
    string look = "classic"; Border startTile, searchTile;

    double Off { get { return look == "horizon" ? (glass.Width - row.ActualWidth) / 2 + rowShift : 2; } }   // from the row of icons to the glass behind it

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
        foreach (var tile in new[] { startTile, searchTile }) if (tile != null) tile.RenderTransform = new TranslateTransform(-left, 0); divider.RenderTransform = new TranslateTransform(items.Count == 0 ? 0 : DividerShift(x, at), 0);
        int own = spots.Length - items.Count; if (glass.SpotX.Length == spots.Length && own >= 0) for (int i = 0; i < spots.Length; i++) { glass.SpotX[i] = spots[i] + (i < own ? -left : x[i - own]); glass.SpotS[i] = i < own ? 1 : size[i - own]; }
        glass.Grow(left, right);
    }
    // where the tiles and icons stand, left to right, for a glass that shapes itself around them
    double[] spots = new double[0];
    void Spots()
    {
        var all = new List<double>(); foreach (var t in new[] { startTile, searchTile }) if (t != null && t.IsVisible | global::Notch.Force != null) all.Add(t.TranslatePoint(new Point(19, 19), row).X - (t.RenderTransform.Value.OffsetX) + Off);
        all.AddRange(items.Select(i => i.View.TranslatePoint(new Point(Slot / 2, 0), row).X + Off)); spots = all.ToArray(); if (animating && look == "nook") return; glass.SpotX = (double[])spots.Clone(); glass.SpotS = spots.Select(x => 1.0).ToArray(); glass.InvalidateVisual();
    }
    // words, signs and accents that lie on the dock itself: dark on a light surface
    static readonly SolidColorBrush Fg = new SolidColorBrush(Colors.White), Fg2 = new SolidColorBrush(Color.FromRgb(0xA1, 0xA1, 0xAA)); bool pale; Brush FgA { get { return pale ? UI.AccentInk : UI.Accent; } }
    // Start and search belong to the bar they are in
    void DressTiles()
    {
        bool pale = global::Notch.SurfaceLight[global::Notch.Surface()]; Fg.Color = pale ? Color.FromRgb(0x1E, 0x1A, 0x22) : Colors.White; Fg2.Color = pale ? Color.FromRgb(0x5A, 0x55, 0x60) : Color.FromRgb(0xA1, 0xA1, 0xAA); this.pale = pale; divider.Fill = pale ? UI.B(0x40000000) : UI.B(0x55FFFFFF); Brush ink = look == "pulse" ? FgA : look == "nook" ? (pale ? UI.B(0xFF1E1A22) : UI.White) : UI.B(0xFF1A1A1A);
        foreach (var t in new[] { startTile, searchTile }) if (t != null)
        {
            t.CornerRadius = new CornerRadius(look == "droplet" ? 19 : look == "pulse" ? 4 : 10); t.Background = look == "nook" ? Brushes.Transparent : look == "pulse" ? UI.B(0x14FFFFFF) : UI.B(0xE6FFFFFF);
            t.BorderBrush = FgA; t.BorderThickness = new Thickness(look == "pulse" ? 1 : 0);
        }
        if (startTile != null) foreach (Shape q in ((Panel)startTile.Child).Children) q.Fill = look == "pulse" || look == "nook" ? FgA : Skin.Light(Theme.Accent) > 190 ? UI.AccentInk : UI.Accent;   // the others have a white tile
        bSky.Foreground = bCount.Foreground = FgA; foreach (var it in items) it.Dot.Fill = DotInk; if (searchTile != null) ((TextBlock)searchTile.Child).Foreground = ink; divider.Opacity = look == "droplet" ? 0 : 1;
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
    void Jump(double x) { if (look != "droplet" || !Motions.Full) return; foreach (var it in items) if (Math.Abs(x - it.Center) < Slot / 2) { it.VY = -430; it.VS = 2.2; } }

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
        double foot = look == "horizon" || look == "droplet" || look == "nook" || look == "pulse" ? (Base - 38) / 2 : 9; rowShift = 0;
        if (startTile != null) { startTile.RenderTransform = Transform.Identity; startTile.Margin = new Thickness(6, 0, 6, foot); } if (searchTile != null) { searchTile.LayoutTransform = new RotateTransform(-Angle(side)); searchTile.RenderTransform = Transform.Identity; searchTile.Margin = new Thickness(0, 0, 6, foot); } DressTiles(); divider.RenderTransform = new TranslateTransform(); divider.Margin = new Thickness(4, 0, 4, look == "horizon" ? (Base - 32) / 2 : 12);
        bool hz = look == "horizon"; barLeft.Visibility = barRight.Visibility = hz ? Visibility.Visible : Visibility.Collapsed; if (hz && cells.Count > 0) DressBar();   // first call: the parts are not there yet
    }

    // ---- Horizon: what else is in the bar ----
    readonly StackPanel barLeft = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
    readonly StackPanel barRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
    readonly Border bArt = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8) }; readonly TextBlock bTitle = UI.Text("", 12, Fg, FontWeights.SemiBold), bArtist = UI.Text("", 10.5, Fg2, FontWeights.Normal), bBuds = UI.Text("", 11.5, Fg, FontWeights.SemiBold), bTemp = UI.Text("", 12, Fg, FontWeights.SemiBold), bSky = UI.Glyph("\uE706", 15, UI.Accent), bTime = UI.Text("", 13, Fg, FontWeights.SemiBold), bDate = UI.Text("", 10.5, Fg2, FontWeights.Normal), bBat = UI.Glyph("\uEBAA", 16, Fg), bPct = UI.Text("", 12, Fg, FontWeights.SemiBold), bNet = UI.Glyph("\uE701", 14, Fg), bVol = UI.Glyph("\uE767", 14, Fg), bCount = UI.Text("", 10, UI.Accent, FontWeights.SemiBold);
    Border bSong, bHead, bWeather, bApps, bWifi, bSound, bBattery, bClock, bNotes; readonly List<Border> cells = new List<Border>();
    void BuildBar(Grid host)
    {
        host.Children.Add(barLeft); host.Children.Add(barRight);
        var names = new StackPanel { Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; bTitle.MaxWidth = bArtist.MaxWidth = 150; names.Children.Add(bTitle); names.Children.Add(bArtist);
        bSong = Part(barLeft, Line(bArt, names), Media.PlayPause, "Play / pause"); bHead = Part(barLeft, Line(UI.Glyph("\uE7F6", 15, Fg), bBuds), () => App.Open(new ControlCenter()), "Headphones");
        bWeather = Part(barRight, Line(bSky, bTemp), () => App.Open(new Widgets()), "Weather and widgets");
        var arrow = UI.Glyph("\uE70E", 13, Fg); arrow.RenderTransformOrigin = new Point(.5, .5); arrow.RenderTransform = arrowTurn;
        bApps = Part(barRight, arrow, () => { double cx, top; Anchor(bApps, out cx, out top); var pop = new TrayPop(BgApps.Read(), cx, top); pop.Loaded += (s, e) => TurnArrow(true); pop.Closing += (s, e) => TurnArrow(false); App.Open(pop); }, "Apps in the background");
        bWifi = Part(barRight, bNet, () => App.Open(new ControlCenter()), "Wi-Fi and more"); bSound = Part(barRight, bVol, () => App.Open(new ControlCenter()), "Volume. Scroll to change it");
        bSound.MouseWheel += (s, e) => { VolumeKeys.Press(e.Delta > 0 ? 0xAF : 0xAE); PaintBar(); e.Handled = true; };
        bBattery = Part(barRight, Line(bBat, bPct), () => App.Open(new ControlCenter()), "Battery");
        var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; bTime.HorizontalAlignment = bDate.HorizontalAlignment = HorizontalAlignment.Center; clock.Children.Add(bTime); clock.Children.Add(bDate);
        bClock = Part(barRight, clock, () => App.Open(new Widgets()), null);
        bCount.Margin = new Thickness(3, 0, 0, 8); bNotes = Part(barRight, Line(UI.Glyph("\uEA8F", 15, Fg), bCount), App.ShowNotes, "Notifications");
        Menu_(bWifi, "Network", m => m.Item("\uE774", "Network settings", () => WinTools.Page("network-status")).Item("\uE701", "Wi-Fi networks", () => WinTools.Page("network-wifi")).Item("\uE90F", "Fix network problems", () => WinTools.Page("troubleshoot")));
        Menu_(bSound, "Sound", m => Outputs.Fill(m).Item(Audio.Muted ? "\uE767" : "\uE74F", Audio.Muted ? "Unmute" : "Mute", () => { Audio.Muted = !Audio.Muted; PaintBar(); }).Item("\uE9E9", "Volume of each app", () => App.Open(new MixerPanel())).Item("\uE713", "Sound settings", () => WinTools.Page("sound")));
        Menu_(bBattery, "Battery", m => m.Item("\uE945", "Power settings", () => WinTools.Page("powersleep")).Item("\uE83E", "Energy saver settings", () => WinTools.Page("batterysaver")));
        Menu_(bClock, "Date and time", m => m.Item("\uE823", "Change date and time", () => WinTools.Page("dateandtime")).Item("\uE787", "Calendar and widgets", () => App.Open(new Widgets())));
        Menu_(bNotes, "Notifications", m => m.Item("\uEA8F", "Notification centre", App.ShowNotes).Item("\uE713", "Notification settings", () => WinTools.Page("notifications")));
        Menu_(bHead, "Headphones", m => m.Item("\uE702", "Bluetooth settings", () => WinTools.Page("bluetooth")));
        Menu_(bSong, "Now playing", m => Sources.Fill(m.Item("\uE892", "Previous", Media.Previous).Item(Media.Playing ? "\uE769" : "\uE768", Media.Playing ? "Pause" : "Play", Media.PlayPause).Item("\uE893", "Next", Media.Next).Line()));
        // the light sweeps past when a new song starts (Pulse)
        string song = ""; Media.Changed += () => { if (Media.Title == song) return; song = Media.Title; if (look == "pulse" && active && !tucked && Media.Playing) { glass.Sweep(); StartAnimating(); } if (look == "horizon") PaintBar(); };
        Rest();
    }
    void Menu_(Border on, string title, Action<PopMenu> fill) { on.MouseRightButtonUp += (s, e) => { e.Handled = true; preview.Hide(); double cx, top; Anchor(on, out cx, out top); var m = new PopMenu(cx, top).Header(title); fill(m); m.Show(); }; }
    // right-click anywhere else on the dock: what Windows' taskbar offers there
    void BarMenu(MouseButtonEventArgs e)
    {
        e.Handled = true; preview.Hide(); double k = Scr.K; var p = System.Windows.Forms.Control.MousePosition;
        AnchorRect = new Rect(side == 0 ? p.X / k : side == 1 ? Left : Left + Width - Base, side == 0 ? Top + Height - Base : p.Y / k, side == 0 ? 0 : Base, side == 0 ? Base : 0); beside = side != 0;
        bool hides = Settings.DockAutoHide; int some = WinTools.Loose().Count; var m = new PopMenu(p.X / k, Top + Height - Base - 10).Item("\uE9D9", "Task Manager", WinTools.TaskManager).Item("\uE7F4", "Show desktop", WinTools.Desktop);
        if (some > 1) m.Line().Item("\uE8A7", "Cascade windows", () => WinTools.Arrange(0, WinTools.Loose())).Item("\uE745", "Windows side by side", () => WinTools.Arrange(1, WinTools.Loose())).Item("\uE746", "Windows stacked", () => WinTools.Arrange(2, WinTools.Loose()));
        m.Line().Item("\uE7C4", "Workspaces", () => App.Open(new WorkspacePanel())).Item(hides ? "\uE73E" : "\uE739", "Hide over full apps", () => Settings.Set("dock.autohide", !hides)).Item("\uE71D", "Dock settings", () => ConfigWindow.OpenPage("Dock")).Item("\uE713", "Windows taskbar settings", () => WinTools.Page("taskbar")).Show();
    }
    // it points to where the apps come out, and back at the dock while they are out
    readonly RotateTransform arrowTurn = new RotateTransform(); bool arrowOut;
    void TurnArrow(bool on)
    {
        arrowOut = on; double rest = side == 1 ? 90 : side == 2 ? -90 : 0;
        arrowTurn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(rest + (on ? 180 : 0), TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 320 : 0)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut }) });
    }
    static StackPanel Line(params UIElement[] e)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (FrameworkElement x in e) { if (s.Children.Count > 0 && x.Margin.Left == 0) x.Margin = new Thickness(7, 0, 0, 0); s.Children.Add(x); } return s;
    }
    Border Part(Panel to, UIElement what, Action click, string tip) { var b = UI.Clickable(what, 10, click, tip); b.Padding = new Thickness(9, 0, 9, 0); b.Margin = new Thickness(3, 5, 3, 5); to.Children.Add(b); cells.Add(b); return b; }
    // up the side of the screen the bar is narrow: each part stands upright and shows only its short form
    void DressBar()
    {
        TurnArrow(arrowOut); bool up = side != 0; barLeft.Height = barRight.Height = Base; barLeft.Margin = barRight.Margin = new Thickness(8, 0, 8, 0);
        foreach (var b in cells) { var c = (FrameworkElement)b.Child; c.LayoutTransform = new RotateTransform(-Angle(side)); b.Padding = up ? new Thickness(8, 0, 8, 0) : new Thickness(9, 0, 9, 0); var s = c as StackPanel; if (s != null && b != bSong && s.Children[0] != bTime) { s.Orientation = up ? Orientation.Vertical : Orientation.Horizontal; for (int i = 1; i < s.Children.Count; i++) ((FrameworkElement)s.Children[i]).Margin = up ? new Thickness(0, 4, 0, 0) : new Thickness(6, 0, 0, 0); foreach (FrameworkElement x in s.Children) x.HorizontalAlignment = HorizontalAlignment.Center; } }
        ((FrameworkElement)bTitle.Parent).Visibility = up ? Visibility.Collapsed : Visibility.Visible; PaintBar();
    }
    public void PaintBar()
    {
        bool song = Media.HasSession && Shown.Bar("song"); bSong.Visibility = song ? Visibility.Visible : Visibility.Collapsed;
        if (song) { bTitle.Text = Media.Title; bArtist.Text = Media.Artist; bArt.Background = Media.Art != null ? new ImageBrush(Media.Art) { Stretch = Stretch.UniformToFill } : (Brush)UI.Accent; }
        string buds = global::Notch.Headphones; bBuds.Text = buds; bHead.Visibility = buds.Length > 0 && Shown.Bar("buds") ? Visibility.Visible : Visibility.Collapsed;
        bool known = !double.IsNaN(Weather.Temp) && Shown.Bar("weather"); bWeather.Visibility = known ? Visibility.Visible : Visibility.Collapsed; if (known) { bTemp.Text = Math.Round(Weather.Temp) + "\u00B0"; bSky.Text = Weather.Icon(Weather.Code); }
        var now = DateTime.Now; bTime.Text = now.ToString("h:mm"); bDate.Text = now.ToString("d MMM"); int n = global::Notch.Waiting; bCount.Text = n > 0 ? n.ToString() : "";
        Action<Border, bool> show = (c, on) => c.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        show(bApps, Shown.Bar("apps")); show(bWifi, Shown.Bar("wifi")); bNet.Text = Shown.NetGlyph; show(bNotes, Shown.Bar("notes")); try { bVol.Text = Shown.SoundGlyph(Audio.Volume, Audio.Muted); } catch (Exception) { } show(bSound, Shown.Bar("sound"));
        bool time = Shown.Bar("clock"), date = Shown.Bar("date"); bTime.Visibility = time ? Visibility.Visible : Visibility.Collapsed; bDate.Visibility = date ? Visibility.Visible : Visibility.Collapsed; show(bClock, time || date);
        bool cell = Shown.HasBattery && Shown.Bar("battery"); show(bBattery, cell); if (cell) { var p = System.Windows.Forms.SystemInformation.PowerStatus; bool plugged = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; bBat.Text = Shown.BatteryGlyph(p.BatteryLifePercent, plugged); bPct.Text = Math.Round(p.BatteryLifePercent * 100) + "%"; bBat.Foreground = plugged ? (pale ? UI.B(0xFF1E8E3E) : UI.B(0xFF7EE08A)) : p.BatteryLifePercent <= .15 ? UI.B(0xFFFF6B6B) : Fg; }
        if (look == "horizon" && glass.Width > 0) Share(glass.Width);
    }
    // The icons and the parts at both ends share one bar. The icons give way first: they move aside, then stand closer. Only when that isn't enough
    // do parts leave, the least needed first; the battery goes last.
    // shortcut: about 16 icons fit up the side of a 1080-line screen before the row itself is cut off; let the row scroll if someone needs more
    double rowShift;
    void Share(double len)
    {
        if (bNotes == null || row.ActualWidth == 0) return;
        const double gap = 10; double wide = IconSize + 20, close = IconSize + 10, all = row.ActualWidth + items.Count * (wide - Slot), left = Need(barLeft), right = Need(barRight);
        double slot = left + right + all + 2 * gap > len ? close : wide, now = all - items.Count * (wide - slot);
        if (slot != Slot) { Slot = slot; foreach (var it in items) it.View.Width = slot; }
        foreach (var c in new[] { bWeather, bHead, bNotes, bSong, bWifi, bSound, bApps, bClock, bBattery }) { if (left + right + now + 2 * gap <= len) break; c.Visibility = Visibility.Collapsed; left = Need(barLeft); right = Need(barRight); }
        rowShift = Aside(len, now, left + gap, right + gap); row.Margin = new Thickness(6 + Math.Max(0, 2 * rowShift), 0, 6 + Math.Max(0, -2 * rowShift), 0);
    }
    static double Need(FrameworkElement e) { e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return e.DesiredSize.Width; }
    // how far something of this width leaves the middle to stay between what is at the left and at the right
    internal static double Aside(double len, double width, double left, double right) { double mid = (len - width) / 2; return Math.Max(left, Math.Min(mid, len - right - width)) - mid; }

    // the dock of each style, resting and with the cursor on it, as pictures
    public static void Pictures(string dir, Action<Window, double, string> snap)
    {
        foreach (var s in global::Notch.Styles)
        {
            global::Notch.Force = s; var d = new DockBar(); d.watch.Stop(); d.poll.Stop();
            foreach (bool on in new[] { false, true })
            {
                var c = (Grid)d.Content; c.LayoutTransform = null; double w = s == "horizon" ? 1400 : 860; c.Measure(new Size(w, 160)); c.Arrange(new Rect(0, 0, w, 160)); c.UpdateLayout(); d.glass.Width = s == "horizon" ? w : d.row.ActualWidth + 4;
                if (s == "horizon") d.Share(w); c.UpdateLayout(); d.Spots(); if (s == "mini") { d.wantOpen = on; d.open = on ? 1 : 0; d.ShowOpen(); }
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
        if (Look == "nook")
        {
            // it stands on the screen's edge and flares out into it
            double l = -growL, r = w + growR, q = 18, ear = 14, foot = h + 1; var g = new StreamGeometry();
            using (var s = g.Open())
            {
                s.BeginFigure(new Point(l - ear, foot), true, true); s.ArcTo(new Point(l, foot - ear), new Size(ear, ear), 0, false, SweepDirection.Counterclockwise, true, false); s.LineTo(new Point(l, Head + q), true, false); s.ArcTo(new Point(l + q, Head), new Size(q, q), 0, false, SweepDirection.Clockwise, true, false);
                s.LineTo(new Point(r - q, Head), true, false); s.ArcTo(new Point(r, Head + q), new Size(q, q), 0, false, SweepDirection.Clockwise, true, false); s.LineTo(new Point(r, foot - ear), true, false); s.ArcTo(new Point(r + ear, foot), new Size(ear, ear), 0, false, SweepDirection.Counterclockwise, true, false);
            }
            g.Freeze(); c.DrawGeometry(Solid_(), edge, g); c.PushClip(g); double sit = Head + (h - Head - 6) / 2 + Icon / 2 + 6;   // the foot of every niche
            var deep = new LinearGradientBrush(Alpha(Colors.Black, pale ? .16 : .42), Alpha(pale ? Colors.Black : Colors.White, pale ? .04 : .07), 90); var lip = new Pen(new LinearGradientBrush(Alpha(Colors.Black, pale ? .12 : .35), Alpha(Colors.White, pale ? .8 : .22), 90), 1);
            for (int i = 0; i < SpotX.Length; i++) { double b = Icon * SpotS[i] + 12; c.DrawRoundedRectangle(deep, lip, new Rect(SpotX[i] - b / 2, sit - b, b, b), 11, 11); }
            c.Pop(); return;
        }
        if (Look == "droplet")
        {
            // a drop around every icon, run together by a thin neck; the one under the cursor swells out: steep sides, round top; it sags a little while it runs
            if (SpotX.Length == 0) return; double r = (h - Head) / 2, mid = Head + r, from = SpotX[0] - r, to = SpotX[SpotX.Length - 1] + r, wide = 34 + 16 * speed, tall = Math.Max(0, up) * (25 - 7 * speed), lean = Math.Max(-9, Math.Min(9, -vx * .008)); var g = new StreamGeometry();
            if (beadsOf != SpotX || beadR != r) { beadsOf = SpotX; beadR = r; beads = new double[(int)((to - from) / 1.5) + 2]; for (int i = 0; i < beads.Length; i++) beads[i] = Bead(SpotX, r, from + i * 1.5); }
            Func<int, double> at = i => Math.Min(to, from + i * 1.5), top = i => { double d = Math.Abs(at(i) - x - lean * .5) / wide, ends = Math.Max(0, Math.Min(1, Math.Min(at(i) - from, to - at(i)) / 22)); return mid - beads[i] - tall * ends * Math.Exp(-Math.Pow(d, 2.6) * 1.1); };
            using (var s = g.Open()) { s.BeginFigure(new Point(from, mid), true, true); for (int i = 1; i < beads.Length; i++) s.LineTo(new Point(at(i), top(i)), true, true); for (int i = beads.Length - 1; i > 0; i--) s.LineTo(new Point(at(i), mid + beads[i]), true, true); }
            g.Freeze(); c.DrawGeometry(Solid_(), new Pen(new LinearGradientBrush(Alpha(Colors.White, pale ? .9 : .34), Alpha(pale ? Colors.Black : Colors.White, .08), 90), 1.1), g);
            c.PushClip(g); c.DrawRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Alpha(Colors.White, pale ? .5 : .17), 0), new GradientStop(Alpha(Colors.White, 0), .5), new GradientStop(Alpha(light, 0), .62), new GradientStop(Alpha(light, .20), 1) }, 90), null, new Rect(from, Head - tall, to - from, h - Head + tall));
            foreach (double b in SpotX) { c.PushTransform(new RotateTransform(-24, b - r * .46, Head + r * .30)); c.DrawEllipse(new SolidColorBrush(Alpha(Colors.White, pale ? .95 : .62)), null, new Point(b - r * .46, Head + r * .30), r * .19, r * .075); c.Pop(); c.DrawEllipse(new SolidColorBrush(Alpha(Colors.White, pale ? .8 : .40)), null, new Point(b - r * .74, Head + r * .58), r * .05, r * .05); }   // wet
            c.DrawRectangle(Glow(x - 12, Head - tall + 5, 26, 9, Alpha(Colors.White, .34 * a), Alpha(Colors.White, 0)), null, new Rect(x - 60, Head - 30, 120, 60));   // the wet shine on the swell
            if (ring < 1) { double e = 1 - Math.Pow(1 - ring, 3); c.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(Colors.White, .35 * (1 - ring))), 5 * (1 - ring) + 1), new Point(ringX, (h + Head) / 2), 12 + e * 90, 8 + e * 40); }
            c.Pop(); return;
        }
        // Pulse: a neon sign with cut corners
        var box = new Rect(-3, Head + .5, w + 6, h - Head - 1); var body = new StreamGeometry(); double cut = 13;
        using (var s = body.Open()) { s.BeginFigure(new Point(box.Left + cut, box.Top), true, true); s.PolyLineTo(new[] { new Point(box.Right - cut, box.Top), new Point(box.Right, box.Top + cut), new Point(box.Right, box.Bottom - cut), new Point(box.Right - cut, box.Bottom), new Point(box.Left + cut, box.Bottom), new Point(box.Left, box.Bottom - cut), new Point(box.Left, box.Top + cut) }, true, false); } body.Freeze();
        for (int i = 4; i > 0; i--) c.DrawGeometry(null, new Pen(new SolidColorBrush(Alpha(light, .05 + .02 * (4 - i))), 2 + i * 2.6) { LineJoin = PenLineJoin.Round }, body);
        var hue = ((SolidColorBrush)fill).Color; c.DrawGeometry(pale ? fill : new SolidColorBrush(Color.FromArgb(0xF2, (byte)(hue.R * .35), (byte)(hue.G * .35), (byte)(hue.B * .35))), null, body);
        c.PushClip(body); if (a > .01) c.DrawRectangle(Glow(x, h, 120, h - Head, Alpha(light, .5 * a), Alpha(light, 0)), null, box); if (sweep < 1) Beam(c, -80 + (w + 160) * Ease(sweep), h, 1 - .3 * sweep); if (ring < 1) foreach (int d in new[] { -1, 1 }) Beam(c, ringX + d * ring * w * .7, h, 1 - ring); c.Pop();
        var hot = Color.FromRgb((byte)((light.R + 255) / 2), (byte)((light.G + 255) / 2), (byte)((light.B + 255) / 2)); c.DrawGeometry(null, new Pen(new SolidColorBrush(Alpha(pale ? light : hot, .95)), 1.4), body); var lit = new LineGeometry(new Point(cut, h - 1), new Point(w - cut, h - 1));
        if (a > .01) c.DrawGeometry(null, new Pen(Glow(x, h, 110, 12, Alpha(Colors.White, a), Alpha(light, 0)), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, lit);
    }
    public double[] SpotX = new double[0], SpotS = new double[0]; public double Icon = 30;
    double[] beads, beadsOf; double beadR;
    // half the height of the string of drops at one place: round at every icon, a thin neck in between
    internal static double Bead(double[] at, double r, double x)
    {
        double sum = x > at[0] && x < at[at.Length - 1] ? 1e4 : 0; foreach (double p in at) { double h = r * r - (x - p) * (x - p); if (h > 0) sum += h * h; }
        return Math.Min(r, Math.Sqrt(Math.Sqrt(sum)));
    }
    void Beam(DrawingContext c, double at, double h, double a) { c.DrawRectangle(Glow(at, h, 90, 34, Alpha(light, .9 * a), Alpha(light, 0)), null, new Rect(at - 90, h - 40, 180, 40)); c.DrawRectangle(Glow(at, h, 46, 8, Alpha(Colors.White, .95 * a), Alpha(Colors.White, 0)), null, new Rect(at - 46, h - 8, 92, 8)); }
    static double Ease(double t) { return t * t * (3 - 2 * t); }
    // the resting bar is light, so you can find it on a dark wallpaper; it takes the dock's colour as it opens
    Brush Mix(double t) { var a = pale ? Color.FromArgb(150, 40, 36, 46) : Color.FromArgb(190, 235, 235, 240); var b = ((SolidColorBrush)fill).Color; Func<byte, byte, byte> m = (p, q) => (byte)(p + (q - p) * t); return new SolidColorBrush(Color.FromArgb(m(a.A, b.A), m(a.R, b.R), m(a.G, b.G), m(a.B, b.B))); }
}
