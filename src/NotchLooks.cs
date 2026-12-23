using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// The notch styles. Classic is Notch.cs; all the others share Minimal's pages (NotchMini.cs) and differ here in shape, size,
// spring and how pages change:
//   Horizon  clear glass hanging from the top edge, a long row of thin icons, a dashboard; pages melt into each other
//   Droplet  a black drop that wobbles as it stretches, and splits off a second drop for the song or timer
//   Nook     a wide panel that rolls down, with a file tray beside every page; pages slide sideways
//   Pulse    a thin notch whose edge glows, beats with the music, and lights up when it opens
partial class Notch
{
    public static readonly string[] Styles = { "classic", "mini", "horizon", "droplet", "nook", "pulse" }, StyleNames = { "Classic", "Minimal", "Horizon", "Droplet", "Nook", "Pulse" };
    public static readonly string[] StyleSays = {
        "Classic: Germu, your song, timer and battery, and everything in one panel when you rest the cursor on it.",
        "Minimal: one shape that springs from size to size, with pages for music, timer, quick settings, notifications, calls and your phone. Its dock is a small bar that springs open when the cursor comes near.",
        "Horizon: frosted glass hanging from the top edge, bright over a bright window and dark over a dark one, with a dashboard and a long row of thin icons. Its dock is one glass bar along the whole edge, with your song, headphones, weather and clock in it.",
        "Droplet: a black drop that stretches and wobbles, and splits off a second drop for the song or timer. Its dock is a string of wet drops, one per icon: they swell under the cursor and the icons bounce.",
        "Nook: a wide panel that rolls down, with a tray for files beside every page. Drop files on it at any time. Its dock is a shelf on the screen's edge with a niche for every icon, and magnifies like a lens.",
        "Pulse: a thin notch whose edge glows and beats with the music. Its dock is a neon sign with cut corners, and light sweeps along its foot." };
    internal static string Force;   // only for the pictures --render makes
    public static string Style { get { string s = Force ?? Settings.Get("notch.style", "classic"); return Array.IndexOf(Styles, s) < 0 ? "classic" : s; } }
    static bool Is(string s) { return Style == s; }

    public static string Headphones = "";                         // for Horizon's dock
    public static int Waiting { get { return history.Count; } }
    public void OpenNotes() { Open(); if (Mini) Choose(Tab.Notes); }

    double WinW = 640;
    readonly NotchShape shape = new NotchShape();
    readonly StackPanel tabBar = new StackPanel { Orientation = Orientation.Horizontal }, more = new StackPanel { Orientation = Orientation.Horizontal };
    readonly Border[] tabButton = new Border[TabGlyphs.Length];
    readonly Ellipse tabDot = new Ellipse { Width = 4, Height = 4, Fill = UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = new TranslateTransform(), IsHitTestVisible = false };
    string dressed = "";

    void BuildLooks(Grid root)
    {
        var behind = new Grid { LayoutTransform = zoom, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        behind.Children.Add(sat); behind.Children.Add(shape); root.Children.Insert(0, behind);
        pill.SizeChanged += (s, e) => { shape.Fit(pill.ActualWidth, pill.ActualHeight); PlaceSat(); };
        sat.Child = new Grid { Children = { satTrack, satLine, satGlyph } };
        sat.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (!FocusTimer.Active) Media.PlayPause(); else if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); PaintSat(); };
    }

    // ---- Horizon: frosted glass. As the notch opens, what is behind it is looked at once, blurred, and mixed with the surface's colour. Over something
    // bright the glass is bright and the text dark, over something dark the other way round.
    // shortcut: looked at once per opening, not while it stays open; look again every second if someone keeps it open over a video
    int frostNo;
    void Frost()
    {
        if (!Is("horizon") || Force != null) return;
        shape.Frosted(null, 0, 0, 0, SurfaceLight[Surface()]); int no = ++frostNo; double k = Scr.K, wide = WinW, tall = 420; var tint = ((SolidColorBrush)UI.B(Fill(Surface()))).Color;
        var at = new System.Drawing.Rectangle((int)(Left * k), Scr.Px.Top, (int)(wide * k), (int)(tall * k)); double pw = pill.ActualWidth * zoom.ScaleX * k + 40, ph = (Top - Scr.T + pill.ActualHeight * zoom.ScaleY) * k;
        System.Threading.Tasks.Task.Run(() =>
        {
            int nx = at.Width / Glass.Cell, ny = at.Height / Glass.Cell; var px = new Color[nx, ny];
            using (var full = new System.Drawing.Bitmap(at.Width, at.Height)) using (var small = new System.Drawing.Bitmap(nx, ny))
            {
                using (var g = System.Drawing.Graphics.FromImage(full)) g.CopyFromScreen(at.Location, System.Drawing.Point.Empty, at.Size);
                using (var g = System.Drawing.Graphics.FromImage(small)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(full, new System.Drawing.Rectangle(0, 0, nx, ny)); }
                for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) { var c = small.GetPixel(x, y); px[x, y] = Color.FromRgb(c.R, c.G, c.B); }
            }
            int skip = Math.Min(ny - 1, (int)Math.Ceiling(ph / Glass.Cell) + 1);   // the closed notch itself is in the picture: what is just below it takes its place
            for (int x = 0; x < nx; x++) if (Math.Abs((x + .5) * Glass.Cell - at.Width / 2.0) < pw / 2) for (int y = 0; y < skip; y++) px[x, y] = px[x, skip];
            bool light; var pic = Glass.Make(px, tint, out light); return Tuple.Create(pic, light);
        }).ContinueWith(t => App.UI.BeginInvoke(new Action(() =>
        {
            if (t.Exception != null) { App.Log("glass: " + t.Exception.InnerException.Message); return; }   // locked screen: the plain glass stays
            if (no != frostNo || !Is("horizon")) return; double high = (Top - Scr.T) / zoom.ScaleY;
            bool light = t.Result.Item2; shape.Frosted(t.Result.Item1, wide / zoom.ScaleX, tall / zoom.ScaleY, high, light);
            if (light) { var a = Theme.Accent; double f = Math.Min(1, 70 / Math.Max(1, Skin.Light(a))); var ink = new SolidColorBrush(Color.FromRgb((byte)(a.R * f), (byte)(a.G * f), (byte)(a.B * f))); ink.Freeze(); Wear(UI.B(0xFF121015), UI.B(0xFF3B3742), ink, PaleTile); }
            else Wear(UI.White, UI.B(0xFFD2D4DC), UI.Accent, UI.Tile);
            ShowTab();
        })));
    }
    // closing: the glass fades out by itself, the text goes back to the closed notch's colours
    void Thaw() { frostNo++; if (Is("horizon")) { shape.Pale(SurfaceLight[Surface()]); ApplySurface(); } }

    // what differs between the styles and stays put: called when the settings change
    void Dress()
    {
        string s = Style; bool hz = s == "horizon", nk = s == "nook";
        double width = Math.Max(640, ((nk ? 660 : hz ? 580 : 500) + 60) * zoom.ScaleX);
        if (Math.Abs(width - WinW) > .5 || Math.Abs(Width - WinW) > .5) { WinW = width; Width = WinW; Left = Scr.Mid - WinW / 2; }
        frostNo++; shape.Frosted(null, 0, 0, 0, SurfaceLight[Surface()]); shape.Look(s, UI.B(Solid(Fill(Surface()), hz ? 0xA6u : 0xFFu)), SurfaceLight[Surface()], Settings.NotchFloating);
        if (hz) pill.Background = Brushes.Transparent; else if (s == "droplet") pill.Background = UI.B(Solid(Fill(Surface()), 0xFF));
        if (hz || s == "pulse" || s == "droplet") rim = null;
        sat.Background = pill.Background; satLine.Stroke = fgA;
        if (s == dressed) return; dressed = s;
        open.Margin = new Thickness(0, hz ? 17 : 0, 0, 0);
        tabBar.HorizontalAlignment = nk ? HorizontalAlignment.Left : HorizontalAlignment.Center; tabBar.Margin = new Thickness(nk ? 14 : 0, nk ? 7 : 5, 0, 0);
        Show(tabButton[(int)Tab.Home], hz); Show(tabButton[(int)Tab.More], !hz); Show(more, hz); Show(tabDot, hz); Show(wideVol, hz);
        Show(tray, nk); pages.HorizontalAlignment = nk ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        if (!hz && tab == Tab.Home) tab = Tab.Quick;
        foreach (var p in page) { p.Effect = null; ((TransformGroup)p.RenderTransform).Children[0] = new ScaleTransform(1, 1); ((TransformGroup)p.RenderTransform).Children[1] = new TranslateTransform(); }
    }
    internal static uint Solid(uint argb, uint alpha) { uint a = argb >> 24; return (argb & 0xFFFFFF) | (alpha == 0xFF ? 0xFFu : Math.Min(a, alpha)) << 24; }

    // native page size -> size of the whole notch in this style; the pages keep their own width
    void StyleSize(ref double w, ref double h)
    {
        pages.Width = tab == Tab.Home ? 540 : w;
        if (Is("horizon")) { if (tab == Tab.Music) h += 34; w = tab == Tab.Home ? 560 : Math.Max(w, 540); h += 17; }
        else if (Is("droplet")) { w += 14; h += 8; }
        else if (Is("nook")) { w += 204; h = Math.Max(h, 164); PaintTray(); }
    }

    // how the notch moves from size to size: stiffness and damping for width and height
    static double[] Feel()
    {
        switch (Style)
        {
            case "horizon": return new double[] { 190, 27, 190, 27 };    // glides, no overshoot
            case "droplet": return new double[] { 250, 13.5, 310, 15 };  // wobbles
            case "nook": return new double[] { 340, 36, 130, 21 };       // wide first, then rolls down
            case "pulse": return new double[] { 460, 40, 460, 40 };      // snaps
            default: return new double[] { 210, 21, 210, 21 };
        }
    }

    // how one page takes the place of another
    void PageIn(FrameworkElement p, int way)
    {
        var g = (TransformGroup)p.RenderTransform; var size = (ScaleTransform)g.Children[0]; var move = (TranslateTransform)g.Children[1];
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut }; string s = Motions.Calm ? "" : Style; Func<int, TimeSpan> ms = n => TimeSpan.FromMilliseconds(n);
        p.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, ms(s == "horizon" ? 320 : s == "pulse" ? 150 : 260)) { BeginTime = ms(s == "pulse" ? 40 : 90) }); if (Motions.Calm) return;
        if (s == "droplet")
        {
            var pop = new DoubleAnimation(.82, 1, ms(760)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 6, EasingMode = EasingMode.EaseOut } };
            size.BeginAnimation(ScaleTransform.ScaleXProperty, pop); size.BeginAnimation(ScaleTransform.ScaleYProperty, pop); return;
        }
        if (s == "nook") { move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(way * 70, 0, ms(420)) { EasingFunction = ease }); return; }
        if (s == "pulse") { shape.Sweep(520); return; }
        if (s == "mini") move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, ms(420)) { EasingFunction = ease });
        double fog = s == "horizon" ? 24 : 14; var blur = new System.Windows.Media.Effects.BlurEffect { Radius = fog, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance }; p.Effect = blur;
        var sharp = new DoubleAnimation(fog, 0, ms(s == "horizon" ? 360 : 300)) { BeginTime = ms(90), EasingFunction = ease }; sharp.Completed += (o, e) => { if (p.Effect == blur) p.Effect = null; };
        blur.BeginAnimation(System.Windows.Media.Effects.BlurEffect.RadiusProperty, sharp);
    }
    // the dot under the open page (Horizon) glides along the row
    void MoveDot()
    {
        if (!Is("horizon")) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var b = tabButton[(int)tab]; if (b.ActualWidth == 0 || !tabBar.IsVisible) return;
            double x = b.TranslatePoint(new Point(b.ActualWidth / 2 - 2, 0), (UIElement)tabDot.Parent).X;
            ((TranslateTransform)tabDot.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }), DispatcherPriority.Loaded);
    }

    // ---- Droplet: the second drop ----
    readonly Border sat = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, RenderTransform = new TranslateTransform(), Cursor = Cursors.Hand };
    readonly TextBlock satGlyph = UI.Glyph("\uE769", 11, UI.White);
    readonly Ellipse satTrack = new Ellipse { Width = 26, Height = 26, Stroke = UI.B(0x33FFFFFF), StrokeThickness = 2.4 };
    readonly Path satLine = new Path { Width = 14, Height = 14, StrokeThickness = 1.3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, LayoutTransform = new ScaleTransform(1.86, 1.86) };
    double satGap = -36, satV; bool satOn, satMoving; DateTime satAt;
    void Split(bool on)
    {
        on = on && Is("droplet"); if (on) PaintSat(); if (on == satOn) return; satOn = on;
        if (!SystemParameters.ClientAreaAnimation) { satGap = on ? 9 : -36; Show(sat, on); PlaceSat(); return; }
        if (on) { sat.Visibility = Visibility.Visible; satV = 60; }
        if (satMoving) return; satMoving = true; satAt = DateTime.UtcNow; CompositionTarget.Rendering += SatStep;
    }
    void SatStep(object o, EventArgs e)
    {
        double dt = (DateTime.UtcNow - satAt).TotalSeconds; if (dt < .011) return; satAt = DateTime.UtcNow;
        double goal = satOn ? 9 : -36; Step(ref satGap, ref satV, goal, Math.Min(.05, dt), satOn ? 170 : 260, satOn ? 11 : 26);
        if (Math.Abs(goal - satGap) < .2 && Math.Abs(satV) < 4) { satGap = goal; satMoving = false; CompositionTarget.Rendering -= SatStep; if (!satOn) sat.Visibility = Visibility.Collapsed; }
        PlaceSat();
    }
    void PlaceSat()
    {
        if (sat.Visibility != Visibility.Visible) { shape.Neck = 99; return; }
        var t = (TranslateTransform)sat.RenderTransform; t.X = pill.ActualWidth / 2 + satGap + 17; t.Y = Math.Max(0, Math.Min(pill.ActualHeight, 40) - 34) / 2; shape.Neck = satGap; sat.Opacity = satOn ? 1 : Math.Max(0, Math.Min(1, (satGap + 22) / 24));   // gone before the notch has grown past it
    }
    void PaintSat()
    {
        bool t = FocusTimer.Active; double f = t ? FocusTimer.Fraction : Media.Duration > TimeSpan.Zero ? Media.LivePosition().TotalSeconds / Media.Duration.TotalSeconds : 0;
        satLine.Data = Arc(f); satGlyph.Text = (t ? FocusTimer.Running : Media.Playing) ? "\uE769" : "\uE768"; satGlyph.Foreground = fg; sat.ToolTip = t ? "Pause or go on" : "Play / pause";
    }
    bool OnSat()
    {
        if (!satOn || !sat.IsVisible) return false;
        var m = System.Windows.Forms.Control.MousePosition; var a = sat.PointToScreen(new Point(0, 0)); var b = sat.PointToScreen(new Point(34, 34)); return m.X >= a.X && m.X <= b.X && m.Y >= a.Y && m.Y <= b.Y;
    }

    // ---- Nook: the file tray ----
    readonly WrapPanel trayFiles = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; string trayHad;
    readonly Border tray = new Border { Width = 184, Margin = new Thickness(0, 12, 14, 12), HorizontalAlignment = HorizontalAlignment.Right, Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
    readonly Rectangle trayEdge = new Rectangle { RadiusX = 18, RadiusY = 18, StrokeThickness = 1.4, StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = UI.B(0x14FFFFFF) };
    void BuildTray()
    {
        tray.Child = new Grid { Children = { trayEdge, trayFiles } }; Glow_(false);
        tray.MouseLeftButtonUp += (s, e) => { e.Handled = true; App.Open(new ShelfPanel()); };
        Shelf.Changed += () => { if (Is("nook") && expanded) PaintTray(); };
    }
    void Glow_(bool on) { trayEdge.Stroke = on ? (Brush)UI.Accent : UI.B(0x44FFFFFF); trayEdge.StrokeThickness = on ? 2.4 : 1.4; }
    void PaintTray()
    {
        string now = string.Join("|", Shelf.Items); if (now == trayHad) return; trayHad = now; trayFiles.Children.Clear();
        if (Shelf.Items.Count == 0)
        {
            var g = new StackPanel(); g.Children.Add(UI.Glyph("\uE7B8", 22, fg2)); var t = UI.Text("Drop files here", 12, fg2, FontWeights.SemiBold); t.Margin = new Thickness(0, 7, 0, 0); g.Children.Add(t); trayFiles.Children.Add(g); return;
        }
        foreach (var f in Shelf.Items.Take(Shelf.Items.Count > 6 ? 5 : 6)) { var cell = ShelfPanel.Cell(f, 32, 54, fg, null); cell.MouseLeftButtonUp += (s, e) => e.Handled = true; trayFiles.Children.Add(cell); }
        if (Shelf.Items.Count > 6) trayFiles.Children.Add(new Border { Width = 54, Height = 50, Child = UI.Text("+" + (Shelf.Items.Count - 5), 14, fg2, FontWeights.SemiBold) });
    }

    // ---- Horizon: the dashboard ----
    readonly TextBlock hDay = Wide("", 15), hDate = Wide("", 11), hTime = Wide("", 32), hTemp = Wide("", 24), hSky = UI.Text("", 11.5, UI.Grey, FontWeights.Normal), hSkyGlyph = UI.Glyph("\uE706", 20, UI.Accent), hNet = UI.Text("", 11, UI.Grey, FontWeights.Normal), hBellCount = UI.Text("", 10, UI.White, FontWeights.SemiBold);
    readonly TextBlock[] hStat = new TextBlock[3]; readonly Polyline[] hLine = new Polyline[3]; readonly List<double>[] hSeen = { new List<double>(), new List<double>(), new List<double>() }; readonly StackPanel hTasks = new StackPanel();
    readonly DispatcherTimer home = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; long netDown, netUp; DateTime netAt;
    readonly BarSlider wideVol = new BarSlider("\uE767") { Width = 380, Height = 24, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
    static TextBlock Wide(string s, double size) { return new TextBlock { Text = s, FontFamily = new FontFamily("Bahnschrift, Segoe UI"), FontSize = size, FontWeight = FontWeights.SemiBold, Foreground = UI.White, LayoutTransform = new ScaleTransform(1.28, 1), VerticalAlignment = VerticalAlignment.Center }; }

    FrameworkElement HomePage()
    {
        var g = new Grid { Height = 164, Margin = new Thickness(2, 6, 2, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition());
        Action<UIElement, int, int, Action> tile = (e, col, row, click) =>
        {
            var b = new Border { Child = e, Background = UI.Tile, CornerRadius = new CornerRadius(16), Margin = new Thickness(col == 0 ? 0 : 4, row == 0 ? 0 : 4, col == 0 ? 4 : 0, row == 0 ? 4 : 0), Padding = new Thickness(16, 6, 14, 6) };
            if (click != null) { b.Cursor = Cursors.Hand; b.MouseLeftButtonUp += (s, a) => { a.Handled = true; click(); }; } Grid.SetColumn(b, col); Grid.SetRow(b, row); g.Children.Add(b);
        };
        var when = new DockPanel(); DockPanel.SetDock(hTime, Dock.Right); when.Children.Add(hTime); var day = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; hDate.Foreground = UI.Grey; hDate.Margin = new Thickness(0, 5, 0, 0); hDay.HorizontalAlignment = hDate.HorizontalAlignment = HorizontalAlignment.Left; day.Children.Add(hDay); day.Children.Add(hDate); when.Children.Add(day);
        tile(when, 0, 0, () => App.Open(new Widgets()));
        var sky = new DockPanel { Margin = new Thickness(12, 0, 0, 0) }; DockPanel.SetDock(hSkyGlyph, Dock.Right); sky.Children.Add(hSkyGlyph); var deg = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; hTemp.HorizontalAlignment = HorizontalAlignment.Left; deg.Children.Add(hTemp); deg.Children.Add(hSky); sky.Children.Add(deg);
        tile(sky, 1, 0, () => App.Open(new Widgets()));
        var pc = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var three = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; string[] names = { "CPU", "GPU", "RAM" };
        for (int i = 0; i < 3; i++)
        {
            var one = new StackPanel { Margin = new Thickness(0, 0, 12, 0) }; var top = new DockPanel(); hStat[i] = UI.Text("", 11, UI.White, FontWeights.SemiBold); DockPanel.SetDock(hStat[i], Dock.Right); top.Children.Add(hStat[i]); top.Children.Add(UI.Text(names[i], 10, UI.Grey, FontWeights.SemiBold)); one.Children.Add(top);
            hLine[i] = new Polyline { Stroke = UI.Accent, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, Height = 22, Margin = new Thickness(0, 4, 0, 0) }; one.Children.Add(hLine[i]); three.Children.Add(one);
        }
        pc.Children.Add(three); hNet.Margin = new Thickness(0, 5, 0, 0); pc.Children.Add(hNet); tile(pc, 0, 1, () => App.Open(new BgApps()));
        var todo = new DockPanel { Margin = new Thickness(12, 0, 0, 0) }; var plus = UI.IconButton("\uE710", 11, () => App.Open(new TodayPanel()), "Tasks and notes"); DockPanel.SetDock(plus, Dock.Right); plus.VerticalAlignment = VerticalAlignment.Center; todo.Children.Add(plus); hTasks.VerticalAlignment = VerticalAlignment.Center; todo.Children.Add(hTasks);
        tile(todo, 1, 1, () => App.Open(new TodayPanel()));
        // the round bell where the four tiles meet
        var bell = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Background = UI.B(0xFF15161C), BorderBrush = UI.B(0x40FFFFFF), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = "Notifications", Tag = "own" };
        hBellCount.HorizontalAlignment = HorizontalAlignment.Right; hBellCount.VerticalAlignment = VerticalAlignment.Top; hBellCount.Margin = new Thickness(0, 5, 8, 0); hBellCount.Foreground = UI.Accent; bell.Child = new Grid { Children = { UI.Glyph("\uEA8F", 15, UI.White), hBellCount } };
        bell.MouseLeftButtonUp += (s, e) => { e.Handled = true; Choose(Tab.Notes); };
        var over = new Grid { Width = 42, Height = 42, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Children = { bell } }; Grid.SetColumnSpan(over, 2); Grid.SetRowSpan(over, 2); g.Children.Add(over); g.SizeChanged += (s, e) => over.Margin = new Thickness(g.ActualWidth * 1.25 / 2.25 - 21, 0, 0, 0);
        home.Tick += (s, e) => { if (!expanded || tab != Tab.Home) { home.Stop(); return; } Feed(); };
        return g;
    }
    void PaintHome()
    {
        var now = DateTime.Now; hDay.Text = now.ToString("dddd").ToUpper(); hDate.Text = now.ToString("d MMMM").ToUpper(); hTime.Text = now.ToString("h:mm"); hBellCount.Text = history.Count > 0 ? history.Count.ToString() : "";
        bool known = !double.IsNaN(Weather.Temp); hTemp.Text = known ? Math.Round(Weather.Temp) + "\u00B0" : "\u2013"; hSky.Text = known ? Weather.Describe(Weather.Code) + (Weather.City.Length > 0 ? ", " + Weather.City : "") : "No weather yet"; hSkyGlyph.Text = Weather.Icon(Weather.Code);
        hTasks.Children.Clear(); string big = BigDays.Line; var left = Planner.Now.Where(t => !t.Done).Take(big.Length > 0 ? 2 : 3).ToList();
        if (left.Count == 0) hTasks.Children.Add(UI.Text("Nothing to do", 12, fg2, FontWeights.Normal));
        foreach (var t in left)
        {
            var task = t; var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new Ellipse { Width = 11, Height = 11, Stroke = fgA, StrokeThickness = 1.4, Margin = new Thickness(0, 0, 7, 0) }); var n = UI.Text(t.Text, 11.5, fg, FontWeights.Normal); n.MaxWidth = 130; row.Children.Add(n);
            var b = UI.Clickable(row, 6, () => { task.Done = true; Today.Save(); PaintHome(); }, "Done"); b.Padding = new Thickness(0, 2, 0, 2); hTasks.Children.Add(b);
        }
        if (big.Length > 0) { var b = UI.Text(big, 11.5, fgA, FontWeights.SemiBold); b.MaxWidth = 150; b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 3, 0, 0); hTasks.Children.Add(b); }
        if (!home.IsEnabled) { netAt = DateTime.MinValue; Feed(); home.Start(); }
    }
    void Feed()
    {
        hTime.Text = DateTime.Now.ToString("h:mm");
        Game.Sample(s =>
        {
            double[] v = { Percent(s[0]), Percent(s[1]), Percent(s[3]) }; string[] say = { s[0], s[1], s[2] };
            for (int i = 0; i < 3; i++)
            {
                hStat[i].Text = say[i]; var h = hSeen[i]; h.Add(v[i]); if (h.Count > 24) h.RemoveAt(0);
                var pts = new PointCollection(); for (int k = 0; k < h.Count; k++) pts.Add(new Point((24 - h.Count + k) * 3.1, 21 - h[k] * .2)); pts.Freeze(); hLine[i].Points = pts;
            }
        });
        System.Threading.Tasks.Task.Run(() =>
        {
            long d = 0, u = 0; foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue; var st = n.GetIPStatistics(); d = Math.Max(d, st.BytesReceived); u = Math.Max(u, st.BytesSent); }
            return Tuple.Create(d, u);
        }).ContinueWith(t => App.UI.BeginInvoke(new Action(() =>
        {
            if (t.Exception != null) { App.Log("network speed: " + t.Exception.InnerException.Message); return; }
            var now = DateTime.UtcNow; double sec = (now - netAt).TotalSeconds; if (netAt != DateTime.MinValue && sec > .2 && t.Result.Item1 >= netDown) hNet.Text = "\u2193 " + Speed((t.Result.Item1 - netDown) / sec) + "   \u2191 " + Speed((t.Result.Item2 - netUp) / sec);
            netAt = now; netDown = t.Result.Item1; netUp = t.Result.Item2;
        })));
    }
    static string Speed(double perSecond) { return perSecond >= 1048576 ? (perSecond / 1048576).ToString("0.0") + " MB/s" : Math.Round(perSecond / 1024) + " KB/s"; }
    internal static double Percent(string s) { double d; return double.TryParse(s.TrimEnd('%'), out d) ? Math.Max(0, Math.Min(100, d)) : 0; }

    void BuildMore()
    {
        Action<string, string, Func<Window>> add = (g, tip, make) => { var b = UI.IconButton(g, 13.5, () => App.Open(make()), tip); b.Margin = new Thickness(1, 0, 1, 0); more.Children.Add(b); };
        add("\uECA5", "Widgets", () => new Widgets()); add("\uE9D5", "Tasks, notes, water", () => new TodayPanel()); add("\uE77F", "Clipboard history", () => new ClipboardPanel()); add("\uE7B8", "Shelf", () => new ShelfPanel()); add("\uE90F", "Tools", () => new ToolsPanel()); add("\uE713", "Control Center", () => new ControlCenter());
        var c = UI.IconButton("\uE790", 13.5, () => { Expand(false); ConfigWindow.OpenPage("Appearance"); }, "Colours"); more.Children.Add(c); more.Opacity = .72;
        wideVol.Changed += v => { Audio.Volume = v; if (Audio.Muted) Audio.Muted = false; }; wideVol.IconClick = () => { Audio.Muted = !Audio.Muted; wideVol.Value = Audio.Muted ? 0 : Audio.Volume; };
    }

    // the notch, closed and on every page, as pictures
    public static void Pictures(string dir, Action<Window, double, string> snap)
    {
        foreach (var s in Styles.Skip(1))
        {
            Force = s;
            for (int i = -1; i < TabGlyphs.Length; i++)
            {
                if (i >= 0 && (s == "horizon" ? i == (int)Tab.More : i == (int)Tab.Home)) continue;
                var n = new Notch(); n.weatherText.Text = "24\u00B0"; n.pill.BeginAnimation(OpacityProperty, null);
                if (i >= 0) { n.expanded = true; n.tab = (Tab)i; n.tabChosen = true; n.ShowTab(); n.home.Stop(); }
                n.Layout(); n.UpdateMascot(DateTime.Now); if (n.springing) { CompositionTarget.Rendering -= n.Spring; n.springing = false; }
                n.pill.BeginAnimation(WidthProperty, null); n.pill.BeginAnimation(HeightProperty, null); n.pill.Width = n.goalW; n.pill.Height = n.goalH; n.Round(n.goalH); n.shape.Fit(n.goalW, n.goalH); n.satMoving = false; CompositionTarget.Rendering -= n.SatStep; n.satGap = n.satOn ? 9 : -36; n.sat.Visibility = n.satOn ? Visibility.Visible : Visibility.Collapsed; ((Grid)n.Content).UpdateLayout(); n.PlaceSat();
                foreach (var e in new UIElement[] { n.collapsed, n.open, n.strip, n.osd, n.note, n.expandedMedia, n.expandedIdle }) { e.BeginAnimation(OpacityProperty, null); e.Opacity = e == (i >= 0 ? (UIElement)n.open : n.collapsed) ? 1 : 0; }
                for (int k = 0; k < n.page.Length; k++) { n.page[k].BeginAnimation(OpacityProperty, null); n.page[k].Opacity = k == i ? 1 : 0; n.page[k].Effect = null; }
                ((Grid)n.Content).Height = i < 0 ? 70 : n.goalH + 40; snap(n, 720, System.IO.Path.Combine(dir, "style-" + s + (i < 0 ? "" : "-" + (Tab)i) + ".png")); n.clock.Stop(); n.Close();
            }
        }
        Force = null;
    }
}

static class Glass
{
    public const int Cell = 24;   // pixels of screen that become one of the glass
    // px: the screen behind, small. Blurs it, evens it out, and mixes in the surface's colour; light: the result is bright, so the text on it must be dark.
    internal static BitmapSource Make(Color[,] px, Color tint, out bool light)
    {
        int nx = px.GetLength(0), ny = px.GetLength(1); var v = new double[nx, ny, 3]; var mean = new double[3];
        for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) { v[x, y, 0] = px[x, y].R; v[x, y, 1] = px[x, y].G; v[x, y, 2] = px[x, y].B; for (int i = 0; i < 3; i++) mean[i] += v[x, y, i] / nx / ny; }
        for (int pass = 0; pass < 3; pass++)
        {
            var o = new double[nx, ny, 3];
            for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) for (int i = 0; i < 3; i++) { double s = 0; for (int a = -1; a < 2; a++) for (int b = -1; b < 2; b++) s += v[Math.Max(0, Math.Min(nx - 1, x + a)), Math.Max(0, Math.Min(ny - 1, y + b)), i]; o[x, y, i] = s / 9; } v = o;
        }
        Func<double, double, double, double> lum = (r, g, b) => .2126 * r + .7152 * g + .0722 * b; bool plain = Math.Max(tint.R, Math.Max(tint.G, tint.B)) - Math.Min(tint.R, Math.Min(tint.G, tint.B)) < 24;
        if (plain && lum(mean[0], mean[1], mean[2]) > 135) tint = Color.FromRgb(0xF4, 0xF4, 0xF6);   // black, grey or white glass goes with the light behind it; a coloured one keeps its colour
        double[] t = { tint.R, tint.G, tint.B }, sum = new double[3]; for (int i = 0; i < 3; i++) sum[i] = mean[i] * (1 - Tint) + t[i] * Tint; light = lum(sum[0], sum[1], sum[2]) > 128;
        var bytes = new byte[nx * ny * 4];
        for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) { int n = (y * nx + x) * 4; for (int i = 0; i < 3; i++) bytes[n + 2 - i] = (byte)Math.Max(0, Math.Min(255, (mean[i] + (v[x, y, i] - mean[i]) * .55) * (1 - Tint) + t[i] * Tint)); bytes[n + 3] = 255; }
        var pic = BitmapSource.Create(nx, ny, 96, 96, PixelFormats.Bgra32, null, bytes, nx * 4); pic.Freeze(); return pic;
    }
    const double Tint = .62;
}

// What a style draws behind the notch: Horizon's glass, Droplet's neck between its two drops, Pulse's glowing edge.
class NotchShape : FrameworkElement
{
    const double M = 44;   // room around the notch for the glow and the round inner corners
    string look = ""; Brush fill; bool light, floats; double w, h, level, neck = 99;
    public NotchShape() { IsHitTestVisible = false; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Top; }
    public void Look(string s, Brush b, bool pale, bool floating) { look = s; fill = b; light = pale; floats = floating; Fit(w, h); InvalidateVisual(); }
    public void Fit(double width, double height) { w = width; h = height; Width = w + 2 * M; Height = h + M; if (look == "horizon" || look == "pulse" || neck < 20) InvalidateVisual(); }
    BitmapSource frost; double frostW, frostH, frostTop;
    public void Frosted(BitmapSource pic, double width, double height, double top, bool pale) { frost = pic; frostW = width; frostH = height; frostTop = top; light = pale; InvalidateVisual(); }
    public void Pale(bool pale) { light = pale; InvalidateVisual(); }
    public double Neck { set { if (neck == value) return; neck = value; InvalidateVisual(); } }
    public double Level { set { double v = level + (value - level) * (value > level ? .7 : .25); if (Math.Abs(v - level) < .01) return; level = v; InvalidateVisual(); } }
    static readonly DependencyProperty RunProperty = DependencyProperty.Register("Run", typeof(double), typeof(NotchShape), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public void Sweep(int ms) { if (SystemParameters.ClientAreaAnimation) BeginAnimation(RunProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }); }

    static Color A(Color c, double a) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); }
    // the notch's outline; ears: the round inner corners where it hangs from the screen's edge
    static Geometry Outline(double x, double w, double h, double r, double ear, bool closed)
    {
        var g = new StreamGeometry(); using (var s = g.Open())
        {
            s.BeginFigure(new Point(x - ear, 0), true, closed);
            if (ear > 0) s.ArcTo(new Point(x, ear), new Size(ear, ear), 0, false, SweepDirection.Clockwise, true, false);
            s.LineTo(new Point(x, h - r), true, false); s.ArcTo(new Point(x + r, h), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false);
            s.LineTo(new Point(x + w - r, h), true, false); s.ArcTo(new Point(x + w, h - r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false);
            s.LineTo(new Point(x + w, ear), true, false); if (ear > 0) s.ArcTo(new Point(x + w + ear, 0), new Size(ear, ear), 0, false, SweepDirection.Clockwise, true, false);
        }
        g.Freeze(); return g;
    }
    protected override void OnRender(DrawingContext c)
    {
        if (w < 20 || h < 4 || fill == null) return;
        if (look == "horizon") Horizon(c); else if (look == "droplet" && neck < 14) Drop(c); else if (look == "pulse") Pulse(c);
    }
    void Horizon(DrawingContext c)
    {
        double r = Math.Min(h / 2, 26), wide = Math.Max(0, Math.Min(1, (h - 44) / 60)); var ink = light ? Colors.Black : Colors.White;
        Geometry g = floats ? new RectangleGeometry(new Rect(M, .5, w, h), r, r) : Outline(M, w, h, r, Math.Min(15, h * .36), true);
        c.DrawGeometry(fill, null, g);
        if (wide < 1) { c.PushOpacity((1 - wide) * .55); c.DrawGeometry(light ? Brushes.White : Brushes.Black, null, g); c.Pop(); }   // closed it is darker, so the time stays readable over a bright window
        c.PushClip(g); if (frost != null && wide > 0) { c.PushOpacity(wide); c.DrawImage(frost, new Rect(M + w / 2 - frostW / 2, -frostTop, frostW, frostH)); c.Pop(); }
        var sheen = new LinearGradientBrush(A(Colors.White, .16), A(Colors.White, 0), 90); c.DrawRectangle(sheen, null, new Rect(0, 0, w + 2 * M, Math.Max(12, h * .42)));
        var lamp = new RadialGradientBrush(A(Theme.Accent, .22 * wide), A(Theme.Accent, 0)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(M + w * .8, h), GradientOrigin = new Point(M + w * .8, h), RadiusX = w * .5, RadiusY = h * .8 }; c.DrawRectangle(lamp, null, new Rect(0, 0, w + 2 * M, h));
        c.Pop();
        c.DrawGeometry(null, new Pen(new LinearGradientBrush(A(ink, .14), A(ink, .5), 90), 1), g);
        double cam = Math.Min(1, (h - 92) / 20); if (cam <= 0) return;   // not on the small cards: it would lie behind their words
        c.PushOpacity(cam); c.DrawRoundedRectangle(Brushes.Black, null, new Rect(M + w / 2 - 37, 4, 74, 14), 7, 7); c.DrawEllipse(UI.B(0xFF1D2433), null, new Point(M + w / 2 + 26, 11), 3.4, 3.4); c.DrawEllipse(UI.B(0xFF5B78B8), null, new Point(M + w / 2 + 25, 10), 1.1, 1.1); c.Pop();
    }
    // liquid between the drop and the one leaving it: thins as they part, then lets go
    void Drop(DrawingContext c)
    {
        double k = Math.Max(0, Math.Min(1, 1 - neck / 14)), x0 = M + w - 13, x1 = M + w + neck + 13, y = Math.Min(h, 40) / 2, t = 3 + 9 * k * k, a = 13; if (x1 <= x0 || k <= .02) return;
        var g = new StreamGeometry(); using (var s = g.Open())
        {
            s.BeginFigure(new Point(x0, y - a), true, true); s.BezierTo(new Point(x0 + 12, y - t), new Point(x1 - 12, y - t), new Point(x1, y - a), true, false); s.LineTo(new Point(x1, y + a), true, false); s.BezierTo(new Point(x1 - 12, y + t), new Point(x0 + 12, y + t), new Point(x0, y + a), true, false);
        }
        g.Freeze(); c.DrawGeometry(fill, null, g);
    }
    void Pulse(DrawingContext c)
    {
        double r = Math.Min(h / 2, 20), l = .3 + .7 * level, run = (double)GetValue(RunProperty); var ink = Theme.Accent; var hot = Color.FromRgb((byte)((ink.R + 510) / 3), (byte)((ink.G + 510) / 3), (byte)((ink.B + 510) / 3));
        Geometry g = floats ? new RectangleGeometry(new Rect(M, 0, w, h), r, r) : Outline(M, w, h, r, 0, false);
        // stronger along the bottom, gone at the top edge of the screen
        Func<Color, double, Brush> b = (col, a) => floats ? new SolidColorBrush(A(col, a)) : (Brush)new LinearGradientBrush(A(col, a * .15), A(col, a), 90);
        for (int i = 9; i > 0; i--) c.DrawGeometry(null, new Pen(b(ink, (.022 + .012 * (9 - i)) * l), 3 + i * (2.6 + 1.6 * level)), g); c.DrawGeometry(null, new Pen(b(hot, .55 + .45 * level), 1.8), g);
        if (run >= 1) return;
        foreach (int side in new[] { -1, 1 })   // two lights leave the middle and run up the sides
        {
            var p = new Point(M + w / 2 + side * run * (w / 2 + 30), h - Math.Max(0, run - .7) * h * 2); var spot = new RadialGradientBrush(A(Colors.White, 1 - run * .6), A(ink, 0)) { MappingMode = BrushMappingMode.Absolute, Center = p, GradientOrigin = p, RadiusX = 70, RadiusY = 40 };
            c.DrawGeometry(null, new Pen(spot, 4.5), g);
        }
    }
}
