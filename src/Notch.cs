using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

// The island at the top centre.
// Collapsed: art/dot, time, and a running focus timer or music bars.
// Status moments: volume, brightness, battery, timers and reminders slide in for a moment.
// Hover: the now-playing card (with lyrics) or date/weather/battery, plus a row of module buttons.
// Drop files on it to park them on the shelf.
partial class Notch : Window
{
    const double WinH = 360, SmallH = 80;   // room for the open notch at the largest size (scaled 1.3x); closed: 54 high at most, scaled
    readonly DispatcherTimer shrink = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
    readonly Border pill = new Border { Width = 170, Height = 34, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true };
    readonly Grid collapsed = new Grid(), osd = new Grid(), expandedMedia = new Grid(), expandedIdle = new Grid();
    readonly TextBlock time = UI.Text("", 14, UI.White, FontWeights.SemiBold);
    // Island G logo (same drawing as the app icon); its pill is the notch's own black, so the G and accent dot show.
    readonly FrameworkElement dot = UI.PrismLogo(40);   // the G logo in Prism glass: shown instead of Germu when the mascot is off
    // plain dot in the wallpaper's colour, right of Germu (UI.Accent follows the wallpaper)
    readonly Ellipse colorDot = new Ellipse { Width = 7, Height = 7, Fill = UI.Accent, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };

    readonly Border miniArt = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 6, 0) };
    // Germu the dog, battery, and the collapsed lyric line
    readonly Pup mascot = new Pup { Width = 36, Height = 30, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock batGlyph = UI.Glyph("", 14, UI.White), batPct = UI.Text("", 12, UI.White, FontWeights.SemiBold);
    readonly TextBlock lyricLine = UI.Text("", 13, UI.White, FontWeights.SemiBold), lyricNote = UI.Glyph("\uE8D6", 13, UI.Accent);
    readonly StackPanel leftBox = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
    readonly StackPanel midBox = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };   // the time stands here, in the middle
    readonly StackPanel rightBox = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
    readonly StackPanel lyricBox = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly BarSlider volume = new BarSlider("\uE767") { Width = 130, Height = 26, HorizontalAlignment = HorizontalAlignment.Right };
    readonly ScaleTransform zoom = new ScaleTransform(1, 1);
    string shownLyric = "", mascotKey = "";
    DateTime helloUntil = DateTime.Now.AddSeconds(5), nextBlink = DateTime.Now.AddSeconds(3), actUntil;
    Mood? felt; DateTime feltTill; bool weak;   // weak: the battery runs low, and so does she
    Mood act = Mood.Idle; bool actNight;
    static readonly Random rnd = new Random();
    readonly StackPanel bars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 14, 0), Height = 16 };
    readonly TextBlock timerText = UI.Text("", 13, UI.Accent, FontWeights.SemiBold);
    // focus ring: a thin circle that empties as the countdown runs, beside the mm:ss
    readonly Path ring = new Path { Width = 14, Height = 14, Stroke = UI.Accent, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Ellipse ringTrack = new Ellipse { Width = 14, Height = 14, Stroke = UI.B(0x33FFFFFF), StrokeThickness = 2.2, Margin = new Thickness(0, 0, -14, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly System.Collections.Generic.List<Action> tileUpdaters = new System.Collections.Generic.List<Action>();
    readonly StackPanel nudgeButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
    readonly StackPanel actButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };   // what the card itself brings: Copy, Disconnect, Allow
    readonly StackPanel taskButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
    DateTime nextNudge = DateTime.Now.AddMinutes(10);
    const string WaterNudge = "germu.water";
    // camera (green) and microphone (orange) in use, the next meeting, a running download and headphones' battery
    readonly Ellipse camDot = new Ellipse { Width = 7, Height = 7, Fill = UI.B(0xFF34C759), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Ellipse micDot = new Ellipse { Width = 7, Height = 7, Fill = UI.B(0xFFFF9F0A), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock meetGlyph = UI.Glyph("\uE787", 12, UI.Accent), meetText = UI.Text("", 12.5, UI.Accent, FontWeights.SemiBold);
    readonly TextBlock dlGlyph = UI.Glyph("\uE896", 12, UI.White), dlText = UI.Text("", 12.5, UI.White, FontWeights.SemiBold);
    readonly TextBlock budsGlyph = UI.Glyph("\uE7F6", 12, UI.White), budsText = UI.Text("", 12.5, UI.White, FontWeights.SemiBold);
    readonly StackPanel meetBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel dlBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock zoneText = UI.Text("", 13, UI.Grey, FontWeights.SemiBold), dateText = UI.Text("", 13, UI.Grey, FontWeights.SemiBold), netGlyph = UI.Glyph("\uE701", 13, UI.White), volGlyph = UI.Glyph("\uE995", 13, UI.White), volText = UI.Text("", 12, UI.White, FontWeights.SemiBold), bellGlyph = UI.Glyph("\uEA8F", 13, UI.White), bellText = UI.Text("", 12, UI.Accent, FontWeights.SemiBold);
    readonly StackPanel awakeBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }, claudeBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock awakeGlyph = UI.Glyph("\uEC32", 13, UI.Accent), awakeText = UI.Text("", 13, UI.White, FontWeights.SemiBold), claudeGlyph = UI.Glyph("\uE756", 13, UI.Accent), claudeText = UI.Text("", 13, UI.White, FontWeights.SemiBold);
    readonly StackPanel budsBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    string meetNoted = "";
    System.Collections.Generic.Dictionary<string, Earbuds.Device> buds = new System.Collections.Generic.Dictionary<string, Earbuds.Device>();
    bool budsBusy;
    DateTime budsRead = DateTime.MinValue;
    // status moment
    readonly TextBlock osdGlyph = UI.Glyph("", 15, UI.White), osdLabel = UI.Text("", 13, UI.White, FontWeights.SemiBold), osdPct = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    readonly Border osdFill = new Border { Background = UI.Accent, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Height = 4 };
    readonly Grid osdBar = new Grid { Width = 90, Height = 4, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0) };
    DateTime osdUntil;
    bool osdHasBar;
    // Windows notification moment: app icon, title and message; click opens the app
    readonly Grid note = new Grid(); readonly ContentControl noteArt = new ContentControl { Focusable = false }; readonly Border noteTile = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(8), Width = 30, Height = 30 };
    readonly Image noteIcon = new Image { Width = 30, Height = 30 };
    readonly TextBlock noteGlyph = UI.Glyph("\uEA8F", 18, UI.White), noteTitle = UI.Text("", 13.5, UI.White, FontWeights.SemiBold), noteBody = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    readonly Queue<Notify.Item> notes = new Queue<Notify.Item>();
    Notify.Item noteShown; DateTime noteUntil;
    readonly StackPanel noteTexts = new StackPanel { Margin = new Thickness(10, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    // expanded media
    readonly Border art = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(14), Background = UI.Tile };
    readonly TextBlock title = UI.Text("", 15, UI.White, FontWeights.SemiBold), artist = UI.Text("", 13, UI.Grey, FontWeights.Normal), lyric = UI.Text("", 13, UI.Accent, FontWeights.SemiBold);
    readonly TextBlock posText = UI.Text("0:00", 11, UI.Grey, FontWeights.Normal), durText = UI.Text("0:00", 11, UI.Grey, FontWeights.Normal);
    readonly Border progressFill = new Border { Background = UI.Accent, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
    readonly Grid progress = new Grid { Height = 4, Margin = new Thickness(8, 0, 8, 0), Cursor = Cursors.Hand };
    TextBlock playGlyph;
    // expanded idle
    readonly TextBlock bigDate = UI.Text("", 13, UI.Grey, FontWeights.Normal), bigTime = UI.Text("", 30, UI.White, FontWeights.Light), status = UI.Text("", 13, UI.Grey, FontWeights.Normal);

    bool expanded, hidden, dragOver, idleStale;
    readonly DispatcherTimer collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
    readonly DispatcherTimer openTimer = new DispatcherTimer();
    DateTime topSince = DateTime.MaxValue;
    readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

    internal void Bench(bool open) { keepOpenUntil = open ? DateTime.Now.AddSeconds(5) : DateTime.MinValue; Expand(open); }
    public Notch()
    {
        UI.Overlay(this, true);
        Width = WinW; Height = WinH; Left = Scr.Mid - WinW / 2;
        pill.Background = UI.Black; App.Stamp("  notch: window");
        var root = new Grid(); root.Children.Add(pill); Content = root; BuildLooks(root); HearTreats(); HearKeys(); HearScreens(); App.Stamp("  notch: looks");
        var host = new Grid(); host.Children.Add(new Sky(() => Settings.Enabled && !expanded && !hidden && !thin && !game && !dragOver && !NoteShowing && DateTime.Now >= osdUntil && !Settings.NotchMinimal && !Native.ForegroundIsFullscreen())); host.Children.Add(collapsed); host.Children.Add(osd); host.Children.Add(note); host.Children.Add(expandedMedia); host.Children.Add(expandedIdle); pill.Child = host;

        BuildCollapsed(); App.Stamp("  notch: pill"); BuildOsd(); HearDesktops(); HearOutputs(); HearActs(); HearLyrics(); BuildNote(); BuildMedia(); App.Stamp("  notch: media"); BuildIdle(); BuildMini(host); BuildScripts(); BuildPark(); BuildCare(host); App.Stamp("  notch: mini");
        RenderOptions.SetBitmapScalingMode(dot, BitmapScalingMode.HighQuality);
        Theme.Changed += () => { Mascot.ClearCache(); mascotKey = ""; };
        // Windows tells us the moment the charger is plugged in or pulled out; the next tick redraws
        Microsoft.Win32.PowerModeChangedEventHandler power = (s, e) => { if (e.Mode == Microsoft.Win32.PowerModes.StatusChange) batDirty = true; };
        Microsoft.Win32.SystemEvents.PowerModeChanged += power;
        Closed += (s, e) => Microsoft.Win32.SystemEvents.PowerModeChanged -= power;   // static event: unhook so the window can go
        pill.LayoutTransform = zoom;
        pill.MouseEnter += (s, e) => { collapseTimer.Stop(); if (expanded) return; openTimer.Interval = TimeSpan.FromSeconds(Settings.RevealDelay); openTimer.Start(); };
        pill.MouseLeave += (s, e) => { openTimer.Stop(); if (expanded) collapseTimer.Start(); };
        pill.MouseLeftButtonUp += (s, e) => { openTimer.Stop(); if (NoteShowing) { var it = noteShown; NextNote(true); Notify.Open(it); return; } if (!expanded) Expand(true); };
        shrink.Tick += (s, e) => { shrink.Stop(); if (!expanded && !Caring) Height = SmallH; };
        pill.MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true; openTimer.Stop(); var at = pill.PointToScreen(new Point(pill.ActualWidth / 2, pill.ActualHeight)); double k = Scr.K; bool off = Settings.Bool("notch.hide", false);
            Func<string, bool, string> on = (key, def) => Settings.Bool(key, def) ? "\uE73E" : ""; Action<string, bool> flip = (key, def) => Settings.Set(key, !Settings.Bool(key, def)); if (expanded) Expand(false);
            App.Open(new PopMenu(at.X / k, Scr.T + 52) { Down = true }.Header("Notch").Item(on("notch.thin", false), "Thin over full apps", () => flip("notch.thin", false)).Item(on("notch.fshide", true), "Hide in full screen", () => flip("notch.fshide", true))
                .Item(off ? "\uE7B3" : "\uED1A", off ? "Show the notch" : "Hide the notch", () => { flip("notch.hide", false); if (!off) Say("germu.hide", "The notch is hidden", "Rest the cursor at the top edge to see it. Right-click it to bring it back."); }).Line().Item("\uE721", "Search", () => App.Open(new SearchPanel())).Item("\uE73F", "Parked windows", () => App.Open(new ParkPanel())).Item("\uE713", "Settings", App.ShowConfig));
        };
        openTimer.Tick += (s, e) => { openTimer.Stop(); if (CursorOnPill() && !NoteShowing && !Reading && !TapeHeld) Expand(true); };
        Notify.Arrived += it => { if (Quiet.Holds(it)) return; felt = Mascot.Feels(it.AppId); feltTill = DateTime.MaxValue; notes.Enqueue(it); while (notes.Count > 5) notes.Dequeue(); if (!NoteShowing) NextNote(false); };
        Action listTurned = () => { if (expanded && !BgApps.IsOpen) { collapseTimer.Stop(); collapseTimer.Start(); } }; Loaded += (s, e) => { BgApps.Turned += listTurned; here = this; }; Closed += (s, e) => { BgApps.Turned -= listTurned; if (here == this) here = null; };
        collapseTimer.Tick += (s, e) => { if (CursorOnPill() || BgApps.IsOpen && !Mini || DateTime.Now < keepOpenUntil) return; collapseTimer.Stop(); Expand(false); };
        // text in the collapsed pill changes at most once a second, so the width check runs once a second, not every 250 ms tick
        int fitSecond = -1;
        barTimer.Tick += (s, e) => MoveBars();
        clock.Tick += (s, e) => { Tick(); int sec = DateTime.Now.Second; if (sec != fitSecond) { fitSecond = sec; Refit(); if (Second != null) Second(); } }; clock.Start();

        AllowDrop = true;
        pill.DragEnter += (s, e) => { if (Is("nook") && e.Data.GetDataPresent(DataFormats.FileDrop)) { if (!expanded) Expand(true); Glow_(true); return; } dragOver = e.Data.GetDataPresent(DataFormats.FileDrop); Layout(); };
        pill.DragLeave += (s, e) => { Glow_(false); if (expanded) collapseTimer.Start(); dragOver = false; Layout(); };
        pill.Drop += (s, e) => { Glow_(false); if (expanded) collapseTimer.Start(); dragOver = false; if (e.Data.GetDataPresent(DataFormats.FileDrop)) Shelf.Add((string[])e.Data.GetData(DataFormats.FileDrop)); Layout(); };

        Media.Changed += () => { Lyrics.Track(); Refresh(); };
        FocusTimer.Changed += Layout; HearSleep();
        Downloads.Finished += name => { if (Settings.Bool("downloads.on", true)) Say("germu.download", "Downloaded", name); };
        Osd.Shown += ShowOsd;
        Settings.Changed += () => { batDirty = true; ApplyStyle(); Lyrics.Track(); };
        ApplyStyle(); Refresh(); Tick();
    }

    // Real cursor position, not WPF's IsMouseOver: that only updates on mouse movement, so a still cursor under a freshly shown pill reads as "not over".
    bool CursorOnPill()
    {
        if (!IsVisible) return false;
        var m = WF.Control.MousePosition; var tl = pill.PointToScreen(new Point(0, 0)); var br = pill.PointToScreen(new Point(pill.ActualWidth, pill.ActualHeight));
        return m.X >= tl.X && m.X <= br.X && m.Y >= tl.Y - 2 && m.Y <= br.Y;
    }

    // where the open notch ends, for the list that hangs below it and leaves the arrow in sight; 0 when it is closed
    static Notch here; internal static double Below { get { var n = here; if (n == null || !n.expanded || Mini || !n.IsVisible) return 0; return n.pill.PointToScreen(new Point(0, n.pill.ActualHeight)).Y / Scr.K; } }
    // where the notch is now, for the light around it; false while it isn't there
    internal static bool Shape(out Rect r, out double round, out bool floats)
    {
        r = Rect.Empty; round = 0; floats = Floats; var n = here; if (n == null || !n.IsVisible || !n.pill.IsVisible || n.pill.Opacity < .3 || n.pill.ActualHeight < 14) return false;
        var a = n.pill.PointToScreen(new Point(0, 0)); var b = n.pill.PointToScreen(new Point(n.pill.ActualWidth, n.pill.ActualHeight)); r = new Rect(new Point(a.X / Scr.K, a.Y / Scr.K), new Point(b.X / Scr.K, b.Y / Scr.K)); round = n.pill.CornerRadius.BottomLeft; return true;
    }
    DateTime keepOpenUntil;

    // While an app is in front the notch never blocks it: clicks go straight through to the app underneath
    // (a browser's new-tab button, a title bar) and the pill turns see-through under the cursor.
    // Rest the cursor on it for 1 s and it turns solid and clickable again.
    bool clickThrough; DateTime overSince = DateTime.MaxValue;
    void PassThrough(DateTime now)
    {
        bool on = CursorOnPill() || OnSat();
        if (!on) overSince = DateTime.MaxValue; else if (overSince == DateTime.MaxValue) overSince = now;
        bool armed = on && now - overSince >= TimeSpan.FromSeconds(1);
        bool want = !expanded && !armed && !Reading && Native.ForegroundIsApp() && DateTime.Now >= keepOpenUntil;
        if (want != clickThrough)
        {
            clickThrough = want;
            Native.SetClickThrough(new System.Windows.Interop.WindowInteropHelper(this).Handle, want);
        }
        double op = clickThrough && on ? 0.3 : 1;
        if (Math.Abs(pill.Opacity - op) > 0.01) pill.BeginAnimation(OpacityProperty, new DoubleAnimation(op, TimeSpan.FromMilliseconds(150)));
    }
    public static event Action Second;   // for all that looks once a second: one wake-up instead of one each
    double fitWidth;
    // The row of the closed notch: what is on the left, the time, what is on the right. When both sides are about as wide, the time stands exactly in the middle; else the gaps are the same.
    internal static double Row(double l, double m, double r, out bool centre) { centre = m > 0 && Math.Abs(l - r) <= 46; return m <= 0 ? l + r + 12 : centre ? 2 * Math.Max(l, r) + m + 16 : l + m + r + 20; }
    double Widths(out double l, out double m, out double r) { var inf = new Size(double.PositiveInfinity, double.PositiveInfinity); leftBox.Measure(inf); midBox.Measure(inf); rightBox.Measure(inf); l = leftBox.DesiredSize.Width; m = midBox.DesiredSize.Width; r = rightBox.DesiredSize.Width; return l + m + r; }
    // the small styles keep the time beside the battery
    void Clock(bool middle) { Panel to = middle ? midBox : rightBox; if (time.Parent != to) { ((Panel)time.Parent).Children.Remove(time); if (middle) midBox.Children.Add(time); else rightBox.Children.Insert(rightBox.Children.IndexOf(batPct), time); time.Margin = new Thickness(middle ? 0 : 8, 0, 0, 0); } }
    // battery %, time or the dog's image change size after the pill was sized: refit when the content width changes
    void Refit()
    {
        if (expanded || rightBox.Visibility != Visibility.Visible) return;
        double l, m, r; if (Math.Abs(Widths(out l, out m, out r) - fitWidth) > 0.5) Layout();
    }

    // Opened from outside (Germu's dock icon, pin or Start menu entry): open now, even over fullscreen apps,
    // stay open 6 s so you can reach it, then close once the cursor is not on it.
    public void Open()
    {
        keepOpenUntil = DateTime.Now.AddSeconds(6);
        openTimer.Stop();
        if (hidden) { hidden = false; Visibility = Visibility.Visible; }
        if (!expanded) Expand(true);
        collapseTimer.Start();
    }

    // Notch surfaces (Appearance page). Light ones switch the notch's text to dark.
    public static readonly string[] SurfaceNames = { "Black", "Pure black", "Pure white", "Graphite", "Glass", "Acrylic", "Rosé", "Lavender", "Peach", "Sakura", "Candy glass" };
    public static readonly uint[] SurfaceFill = { 0xFF0B0B0F, 0xFF000000, 0xFFF4F4F6, 0xFF3A3A40, 0x8C0B0B0F, 0xCC2A2A33, 0xFFE9B8C4, 0xFFC7BDF0, 0xFFF5C9A8, 0xFFF4C0D1, 0x99D4537E };
    public static readonly bool[] SurfaceLight = { false, false, true, false, false, false, true, true, true, true, false };
    // charging colour per surface: a green that reads on dark surfaces, deeper tones that belong to each light theme
    static readonly uint[] SurfaceCharge = { 0xFF5DCA7A, 0xFF5DCA7A, 0xFF1E8E3E, 0xFF7BE39A, 0xFF7BE39A, 0xFF7BE39A, 0xFFB03A5B, 0xFF5B47B8, 0xFFB5531C, 0xFFC2366E, 0xFFFFFFFF };
    // The surface colour with the Appearance brightness (0.6 darker … 1.4 lighter): mixed toward black or white, transparency kept.
    // shortcut: text colour still follows the surface's own light/dark flag, so the extremes are capped at 40%; pick text by the mixed colour's luminance if the range grows
    public static uint Fill(int i) { return Bright(SurfaceFill[i], Settings.Num("notch.bright", 1)); }
    internal static uint Bright(uint c, double f)
    {
        f = Math.Max(0.6, Math.Min(1.4, f));
        Func<int, uint> ch = sh => { double v = (c >> sh) & 0xFF; v = f < 1 ? v * f : v + (255 - v) * (f - 1); return (uint)Math.Round(v) << sh; };
        return (c & 0xFF000000) | ch(16) | ch(8) | ch(0);
    }

    public static int Surface() { return Face >= 0 ? Face : Math.Max(0, Array.IndexOf(SurfaceNames, Settings.Get("notch.surface", "Black"))); }
    static Mascot.On Ground { get { int i = Surface(); return SurfaceLight[i] ? Mascot.On.Pale : i < 2 ? Mascot.On.Black : Mascot.On.Any; } }
    Brush fg = UI.White, fg2 = UI.Grey, rim;

    void ApplySurface()
    {
        int i = Surface();
        pill.Background = Is("horizon") ? Brushes.Transparent : UI.B(Fill(i));   // Horizon's glass is drawn behind it (NotchShape)
        bool glassy = (SurfaceFill[i] >> 24) < 0xFF;
        rim = Is("horizon") ? null : glassy ? UI.B(0x40FFFFFF) : SurfaceLight[i] ? UI.B(0x22000000) : null;   // see-through surfaces get a thin light edge
        Brush nf = SurfaceLight[i] ? UI.B(0xFF1E1A22) : UI.White, nf2 = SurfaceLight[i] ? UI.B(0xFF5A5560) : Is("horizon") ? UI.B(0xFFD2D4DC) : UI.Grey;   // brighter on clear glass
        Wear(nf, nf2, SurfaceLight[i] ? UI.AccentInk : UI.Accent, SurfaceLight[i] ? PaleTile : UI.Tile);
    }

    // every white or grey text in the notch takes the surface's text colours; accent and tiles only change on Horizon's glass (see Frost)
    // shortcut: text whose colour code sets later (e.g. a note title) stays white on light surfaces until the next settings change; route those through fg if it shows
    static readonly Brush PaleTile = UI.B(0x17000000); Brush fgA = UI.Accent, tileB = UI.Tile;
    void Wear(Brush nf, Brush nf2, Brush na, Brush nt) { Recolor(pill, nf, nf2, na, nt); fg = nf; fg2 = nf2; fgA = na; tileB = nt; osdFill.Background = progressFill.Background = na; waveAll.Stroke = nt == UI.Tile ? UI.B(0x40FFFFFF) : UI.B(0x30000000); }
    void Recolor(DependencyObject d, Brush nf, Brush nf2, Brush na, Brush nt)
    {
        var t = d as TextBlock;
        if (t != null) { if (t.Foreground == fg || t.Foreground == UI.White) t.Foreground = nf; else if (t.Foreground == fg2 || t.Foreground == UI.Grey) t.Foreground = nf2; else if (t.Foreground == fgA || t.Foreground == UI.Accent) t.Foreground = na; }
        var b = d as Border; if (b != null) { if ("own".Equals(b.Tag)) return; if (b.Background == tileB || b.Background == UI.Tile) b.Background = nt; if (b.BorderBrush != null && (b.BorderBrush == fgA || b.BorderBrush == UI.Accent)) b.BorderBrush = na; }
        var l = d as Shape; if (l != null) { if (l.Stroke == fgA || l.Stroke == UI.Accent) l.Stroke = na; if (l.Fill == fgA || l.Fill == UI.Accent) l.Fill = na; }
        foreach (var c in LogicalTreeHelper.GetChildren(d)) { var o = c as DependencyObject; if (o != null) Recolor(o, nf, nf2, na, nt); }
    }

    void ApplyStyle()
    {
        ApplySurface(); batDirty = true;   // battery text and charging colour follow the surface
        Top = Scr.T + (Floats ? 8 : 0);
        zoom.ScaleX = zoom.ScaleY = Math.Max(0.7, Math.Min(1.4, Settings.NotchSize));
        Dress();
        if (!Settings.Enabled) { Visibility = Visibility.Hidden; return; }   // Germu switched off in settings
        if (!hidden) Visibility = Visibility.Visible;
        mascotKey = ""; Layout();
    }

    // Collapsed: [album art | G logo | Germu]  ...  [timer | music bars | battery | time]; or one lyric line.
    void BuildCollapsed()
    {
        dot.Margin = new Thickness(2, 0, 4, 0);
        time.Margin = new Thickness(8, 0, 0, 0);
        timerText.Margin = new Thickness(0, 0, 8, 0);
        bars.Margin = new Thickness(0, 0, 8, 0);
        batGlyph.Margin = new Thickness(4, 0, 0, 0); batPct.Margin = new Thickness(8, 0, 0, 0);
        leftBox.Children.Add(miniArt); leftBox.Children.Add(dot); leftBox.Children.Add(mascot); leftBox.Children.Add(colorDot);
        foreach (var pair in new[] { Tuple.Create(meetBox, meetGlyph, meetText), Tuple.Create(dlBox, dlGlyph, dlText), Tuple.Create(budsBox, budsGlyph, budsText), Tuple.Create(awakeBox, awakeGlyph, awakeText), Tuple.Create(claudeBox, claudeGlyph, claudeText) })
        {
            pair.Item2.Margin = new Thickness(0, 1, 4, 0); pair.Item2.VerticalAlignment = pair.Item3.VerticalAlignment = VerticalAlignment.Center;
            pair.Item1.Children.Add(pair.Item2); pair.Item1.Children.Add(pair.Item3); pair.Item1.Visibility = Visibility.Collapsed;
        }
        camDot.Visibility = micDot.Visibility = Visibility.Collapsed;
        rightBox.Children.Add(camDot); rightBox.Children.Add(micDot);
        rightBox.Children.Add(ringTrack); rightBox.Children.Add(ring); rightBox.Children.Add(timerText); rightBox.Children.Add(scripts); rightBox.Children.Add(claudeBox); rightBox.Children.Add(awakeBox); rightBox.Children.Add(meetBox); rightBox.Children.Add(dlBox); rightBox.Children.Add(bars); rightBox.Children.Add(budsBox); rightBox.Children.Add(bellGlyph); rightBox.Children.Add(bellText); rightBox.Children.Add(netGlyph); rightBox.Children.Add(volGlyph); rightBox.Children.Add(volText); rightBox.Children.Add(batPct); rightBox.Children.Add(batGlyph); rightBox.Children.Add(dateText); rightBox.Children.Add(zoneText); rightBox.Children.Add(time);
        foreach (var x in new[] { netGlyph, volGlyph, bellGlyph, bellText, volText, dateText, zoneText }) { x.VerticalAlignment = VerticalAlignment.Center; x.Margin = new Thickness(x == volText || x == bellText ? 4 : 8, x == volText || x == bellText || x == dateText || x == zoneText ? 0 : 1, 0, 0); x.Visibility = Visibility.Collapsed; }
        lyricNote.Margin = new Thickness(0, 0, 8, 0); lyricLine.TextTrimming = TextTrimming.CharacterEllipsis; lyricLine.MaxWidth = 440;
        lyricBox.Children.Add(lyricNote); lyricBox.Children.Add(lyricLine);
        rightBox.Children.Remove(batPct); rightBox.Children.Remove(batGlyph); rightBox.Children.Add(batPct); rightBox.Children.Add(batGlyph);   // the battery ends the row
        collapsed.Children.Add(midBox); collapsed.Children.Add(leftBox); collapsed.Children.Add(rightBox); collapsed.Children.Add(lyricBox);
        for (int i = 0; i < 4; i++)
        {
            var r = new Rectangle { Width = 3, Height = 16, RadiusX = 1.5, RadiusY = 1.5, Fill = UI.Accent, Margin = new Thickness(1.5, 0, 1.5, 0), RenderTransformOrigin = new Point(0.5, 0.5) };
            var st = new ScaleTransform(1, 0.4); r.RenderTransform = st;
            barZoom.Add(st);
            bars.Children.Add(r);
        }
    }

    // One timer moves all four bars to the music (Beat.Bars), 20 times a second, and only while you can see them. As WPF animations (even capped at
    // 24 frames) they made it redraw about 100 times a second.
    readonly System.Collections.Generic.List<ScaleTransform> barZoom = new System.Collections.Generic.List<ScaleTransform>();
    readonly DispatcherTimer barTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
    readonly double[] barNow = new double[4];
    void SetBars(bool on)
    {
        if (on != barTimer.IsEnabled) barTimer.IsEnabled = Beat.Notch = on;
    }
    void MoveBars()
    {
        if (!Beat.Bars(barNow)) for (int i = 0; i < 4; i++) barNow[i] *= 0.8;   // nothing to hear (another device, muted): they rest
        if (Is("pulse")) shape.Level = (barNow[0] + barNow[1] + barNow[2] + barNow[3]) / 4;
        for (int i = 0; i < barZoom.Count; i++) { double y = Math.Round((0.2 + 0.8 * barNow[i]) * 16) / 16; if (y != barZoom[i].ScaleY) barZoom[i].ScaleY = y; }   // whole pixels, redrawn only when one changes
    }
    void BuildOsd()
    {
        var d = new DockPanel { Margin = new Thickness(14, 0, 14, 0) };
        osdGlyph.Width = 22; DockPanel.SetDock(osdGlyph, Dock.Left); d.Children.Add(osdGlyph);
        DockPanel.SetDock(osdPct, Dock.Right); d.Children.Add(osdPct);
        osdBar.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(2) }); osdBar.Children.Add(osdFill);
        DockPanel.SetDock(osdBar, Dock.Right); d.Children.Add(osdBar);
        osdLabel.Margin = new Thickness(8, 0, 0, 0); osdLabel.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(osdLabel);
        osd.Children.Add(d);
    }

    void BuildNote()
    {
        var d = new DockPanel { Margin = new Thickness(12, 0, 10, 0) };
        var iconBox = new Grid { MinWidth = 30, MinHeight = 30, VerticalAlignment = VerticalAlignment.Center };
        iconBox.Children.Add(noteArt); iconBox.Children.Add(noteTile); iconBox.Children.Add(noteGlyph); iconBox.Children.Add(noteIcon);
        DockPanel.SetDock(iconBox, Dock.Left); d.Children.Add(iconBox);
        var close = UI.IconButton("\uE711", 10, () => NextNote(true), "Dismiss");
        close.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(close, Dock.Right); d.Children.Add(close);
        nudgeButtons.Children.Add(Kit.Pill("+1 glass", () => { Today.Water++; nextNudge = DateTime.Now.AddMinutes(WaterGap()); NextNote(true); }));
        nudgeButtons.Children.Add(Kit.Pill("Snooze", () => { nextNudge = DateTime.Now.AddMinutes(30); NextNote(true); }));
        taskButtons.Children.Add(Kit.Pill("Done", () => { if (noteShown != null) Routines.Tick(noteShown.Title); NextNote(true); }));
        taskButtons.Children.Add(Kit.Pill("In 10 min", () => { if (noteShown != null) Routines.Snooze(noteShown.Title); NextNote(true); }));
        foreach (FrameworkElement b in nudgeButtons.Children) b.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(actButtons, Dock.Right); d.Children.Add(actButtons);
        foreach (FrameworkElement b in taskButtons.Children) b.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(taskButtons, Dock.Right); d.Children.Add(taskButtons);
        DockPanel.SetDock(nudgeButtons, Dock.Right); d.Children.Add(nudgeButtons);
        noteTitle.TextTrimming = noteBody.TextTrimming = TextTrimming.CharacterEllipsis;
        noteTexts.Children.Add(noteTitle); noteTexts.Children.Add(noteBody);
        d.Children.Add(noteTexts);
        note.Children.Add(d);
    }

    static double ActsWidth(Notify.Item it) { return it.Acts.Sum(a => 34 + 7.4 * a.Item1.Length); }
    bool NoteShowing { get { return noteShown != null && DateTime.Now < noteUntil; } }

    // Shows the next waiting notification for 5 s (longer while the cursor rests on it), or goes back to normal.
    void NextNote(bool dismiss)
    {
        if (dismiss) noteShown = null;
        if (notes.Count == 0) { noteShown = null; noteUntil = DateTime.MinValue; Layout(); return; }
        var it = notes.Dequeue();
        noteShown = it;
        noteTitle.Text = it.Title; noteBody.Text = it.Body;
        noteBody.Visibility = it.Body.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        bool own = it.AppId != null && it.AppId.StartsWith("germu.");   // Germu's own cards: a glyph, no app icon
        ImageSource icon = own && it.AppId.StartsWith("germu.phone") && Settings.MascotOn ? (ImageSource)Mascot.Get(it.AppId == "germu.phone" ? Mood.Treat : Mood.Happy, 0) : string.IsNullOrEmpty(it.AppId) || own ? null : ShellIcon.Get(AppId.Key(it.AppId), 60);   // Germu brings what your phone sends
        noteIcon.Source = icon; noteGlyph.Visibility = icon == null && it.Art == null ? Visibility.Visible : Visibility.Collapsed;
        bool nudge = it.AppId == WaterNudge, mine = it.AppId == "germu.task"; taskButtons.Visibility = mine ? Visibility.Visible : Visibility.Collapsed;
        actButtons.Children.Clear(); foreach (var a in it.Acts) { var act = a.Item2; var b = Kit.Pill(a.Item1, () => { NextNote(true); act(); }); b.Margin = new Thickness(0, 0, 6, 0); actButtons.Children.Add(b); }
        noteGlyph.Text = OwnGlyph(it.AppId); nudgeButtons.Visibility = nudge ? Visibility.Visible : Visibility.Collapsed;
        // one line fits the notch; anything longer shows in full in a card at the bottom right, where Windows puts its own
        if (TextWidth(noteTitle) > (mine ? 260 : 420 - ActsWidth(it)) || (it.Body.Length > 0 && TextWidth(noteBody) > 420 - ActsWidth(it))) { NoteCard.Show(it, icon); NextNote(true); return; }
        noteArt.Content = it.Art == null ? null : it.Art(); Show(noteTile, it.Art == null);
        noteUntil = DateTime.Now.AddSeconds(nudge || mine || it.Acts.Length > 1 ? 20 : (it.Acts.Length > 0 ? 9 : 5) * Settings.Num("note.stay", 1));   // a nudge or reminder waits longer: it asks for a tap
        if (hidden) { hidden = false; Visibility = Visibility.Visible; }
        Layout();
    }

    // Quick tiles (focus and water) above the module buttons, in both expanded views.
    UIElement Toolbar()
    {
        var all = new StackPanel();
        var tiles = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 10, 0, 0) };
        all.Children.Add(tiles);

        // Focus: "Start focus" when idle; while running, the phase and time with pause / skip / stop
        var fText = UI.Text("", 12.5, UI.White, FontWeights.SemiBold); fText.VerticalAlignment = VerticalAlignment.Center;
        var fCtl = new StackPanel { Orientation = Orientation.Horizontal };
        var pause = UI.IconButton("\uE769", 11, () => { if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); }, "Pause / resume");
        var pauseGlyph = (TextBlock)((Grid)pause.Child).Children[0];
        fCtl.Children.Add(pause); fCtl.Children.Add(UI.IconButton("\uE893", 11, FocusTimer.Skip, "Skip to the next part")); fCtl.Children.Add(UI.IconButton("\uE71A", 11, FocusTimer.Reset, "Stop"));
        var fRow = new DockPanel(); DockPanel.SetDock(fCtl, Dock.Right); fRow.Children.Add(fCtl);
        var fGlyph = UI.Glyph("\uE916", 14, UI.Accent); fGlyph.Margin = new Thickness(0, 0, 8, 0); fGlyph.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(fGlyph, Dock.Left); fRow.Children.Add(fGlyph);
        fRow.Children.Add(fText);
        var fTile = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4, 4, 4), Margin = new Thickness(0, 0, 4, 0), Height = 36, Child = fRow, Cursor = System.Windows.Input.Cursors.Hand };
        fTile.MouseLeftButtonUp += (s, e) => { if (!FocusTimer.Active) FocusTimer.StartPomodoro(); };
        tiles.Children.Add(fTile);

        // Water: today's glasses and +1
        var wText = UI.Text("", 12.5, UI.White, FontWeights.SemiBold); wText.VerticalAlignment = VerticalAlignment.Center;
        var wRow = new DockPanel();
        var plus = UI.IconButton("\uE710", 11, () => { Today.Water++; nextNudge = DateTime.Now.AddMinutes(WaterGap()); UpdateTiles(); }, "One more glass");
        DockPanel.SetDock(plus, Dock.Right); wRow.Children.Add(plus);
        var wGlyph = UI.Glyph("\uEB42", 14, UI.B(0xFF5AC8FA)); wGlyph.Margin = new Thickness(0, 0, 8, 0); wGlyph.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(wGlyph, Dock.Left); wRow.Children.Add(wGlyph);
        wRow.Children.Add(wText);
        tiles.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4, 4, 4), Margin = new Thickness(4, 0, 0, 0), Height = 36, Child = wRow });

        tileUpdaters.Add(() =>
        {
            bool on = FocusTimer.Active;
            fText.Text = on ? FocusTimer.Phase + (FocusTimer.Running ? " \u00B7 " : " paused \u00B7 ") + FocusTimer.Label() : "Start focus \u00B7 " + Settings.PomodoroWork + " min";
            fCtl.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            pauseGlyph.Text = FocusTimer.Running ? "\uE769" : "\uE768";
            wText.Text = "Water " + Today.Water + " / " + (int)Settings.WaterGoal;
        });

        // Phones that are connected, each with its own Disconnect
        var phones = new StackPanel(); all.Children.Add(phones); string had = "";
        tileUpdaters.Add(() => { string now = PhoneKey(); if (now == had) return; had = now; PhoneRows(phones, 8); });

        // module buttons, spread evenly across the whole width of the open notch
        var t = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 8, 0, 0) };
        all.Children.Add(t); Modules(t);
        return all;
    }

    static void Modules(Panel t)
    {
        Page(t, "\uECA5", "Widgets", () => new Widgets());
        Page(t, "\uE9D5", "Tasks, notes, water", () => new TodayPanel());
        Page(t, "\uE916", "Timer, Pomodoro, stopwatch", () => new FocusPanel());
        Page(t, "\uE77F", "Clipboard history", () => new ClipboardPanel());
        Page(t, "\uE7B8", "Shelf", () => new ShelfPanel());
        Page(t, "\uE90F", "Tools", () => new ToolsPanel());
        Arrow(Page(t, "\uE70E", "Background apps", () => new BgApps()));
        Page(t, "\uE713", "Control Center", () => new ControlCenter());
    }

    void UpdateTiles() { foreach (var u in tileUpdaters) u(); }

    // a card in the notch from Germu itself (meeting, download, headphones)
    static void Say(string id, string title, string body) { Notify.Own(id, title, body); }

    static bool Show(UIElement e, bool on)
    {
        var v = on ? Visibility.Visible : Visibility.Collapsed;
        if (e.Visibility == v) return false;
        e.Visibility = v; return true;
    }

    // Once a second: camera/mic dots, meeting countdown, download size, headphones. Each part has its own switch.
    void Extras(DateTime now)
    {
        bool lay = false;

        bool priv = Settings.Bool("privacy.dot", true);
        if ((priv || Mini) && now.Second % 2 == 0) Privacy.Refresh();
        if (Mini) MiniSecond(now); else game = false;
        lay |= Show(camDot, priv && Privacy.Camera);
        lay |= Show(micDot, priv && Privacy.Mic);

        if (Settings.Bool("meet.on", true)) { var refresh = Meetings.RefreshIfOld(); } lay |= Meet(now);

        // a download in progress: size so far
        string dt = "";
        if (Settings.Bool("downloads.on", true))
        {
            Downloads.Poll();
            if (Downloads.Active != null) dt = Downloads.Bytes >= 1 << 30 ? (Downloads.Bytes / (double)(1 << 30)).ToString("0.0") + " GB" : (Downloads.Bytes >> 20) + " MB";
        }
        if (dlText.Text != dt) dlText.Text = dt;
        lay |= Show(dlBox, dt.Length > 0);

        // headphones: read every 20 s off the UI thread; a card when they connect
        if (Settings.Bool("earbuds.on", true) && !budsBusy && now - budsRead >= TimeSpan.FromSeconds(20))
        {
            budsBusy = true; budsRead = now;
            System.Threading.Tasks.Task.Run(() => Earbuds.Read()).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { budsBusy = false; if (t.Exception == null) Buds(t.Result); })));
        }
        if (!Settings.Bool("earbuds.on", true) && buds.Count > 0) { buds.Clear(); budsText.Text = ""; }
        lay |= Show(budsBox, Shown.Top("buds") && budsText.Text.Length > 0); lay |= Chosen(now);

        ScriptShow.Tick(now); TypingLanguage.Look(); string at = Awake.Left; if (awakeText.Text != at) { awakeText.Text = at; lay = true; } lay |= Show(awakeBox, at.Length > 0);
        if (ClaudeCode.On) ClaudeCode.Tick(now); string ct = ClaudeCode.Says; if (claudeText.Text != ct) { lay |= claudeText.Text.Length != ct.Length; claudeText.Text = ct; claudeGlyph.Foreground = ClaudeCode.Waits ? UI.B(0xFFFFB454) : UI.Accent; } lay |= Show(claudeBox, ct.Length > 0);

        if (lay) Layout();
    }

    // date, Wi-Fi, volume, notifications and weather, where you want them in the closed notch; true when something changed its width
    string zoneOf;
    bool Chosen(DateTime now)
    {
        bool lay = false, on; Action<TextBlock, string> say = (t, s) => { if (t.Text == s) return; lay |= t.Text.Length != s.Length; t.Text = s; };
        on = Shown.Top("date"); if (on) say(dateText, now.ToString("d MMM")); lay |= Show(dateText, on);
        on = Shown.Top("zone"); if (on && (now.Second == 0 || zoneText.Text.Length == 0 || zoneOf != Zones.Saved)) { zoneOf = Zones.Saved; var z = Zones.Mine.FirstOrDefault(); say(zoneText, z == null ? "" : (z.Name.Length > 9 ? z.Name.Substring(0, 8) + "\u2026" : z.Name) + " " + z.At(DateTime.UtcNow).ToString("t").Replace(" AM", "").Replace(" PM", "")); } lay |= Show(zoneText, on && zoneText.Text.Length > 0);
        on = Shown.Top("wifi"); if (on) say(netGlyph, Shown.NetGlyph); lay |= Show(netGlyph, on);
        on = Shown.Top("sound"); if (on) try { double v = Audio.Volume; bool m = Audio.Muted; say(volGlyph, Shown.SoundGlyph(v, m)); say(volText, Math.Round(v * 100) + "%"); } catch (Exception) { on = false; } lay |= Show(volGlyph, on); Show(volText, on);
        on = Shown.Top("notes"); if (on) say(bellText, history.Count > 0 ? history.Count.ToString() : ""); lay |= Show(bellGlyph, on); Show(bellText, on && history.Count > 0);
        if (!Shown.Top("weather")) return lay;
        if (now.Second == 0 || weatherText.Text.Length == 0 && now.Second % 20 == 0) Weather.RefreshIfOld();
        string w = double.IsNaN(Weather.Temp) ? "" : Math.Round(Weather.Temp) + "\u00B0"; weatherGlyph.Text = Weather.Icon(Weather.Code); say(weatherText, w); return lay;
    }

    void Buds(System.Collections.Generic.List<Earbuds.Device> list)
    {
        Earbuds.Device shown = null;
        foreach (var d in list.OrderBy(x => x.Connected).ThenByDescending(x => x.Battery).GroupBy(x => x.Name).Select(g => g.Last()))   // two entries with one name: the connected one with less charge
        {
            Earbuds.Device was;
            bool wasOn = buds.TryGetValue(d.Name, out was) && was.Connected;
            if (d.Connected && !wasOn && buds.Count > 0) Say("germu.buds", d.Name + " connected", "Battery " + d.Battery + "%");   // not on Germu's first look
            if (d.Connected) Gear.Low(d);
            buds[d.Name] = d;
            if (d.Connected) shown = d;
        }
        if (buds.Count == 0) buds[""] = new Earbuds.Device();   // marks the first look as done
        string txt = shown != null ? shown.Battery + "%" : "";
        Headphones = txt; if (budsText.Text != txt) { budsText.Text = txt; Show(budsBox, Shown.Top("buds") && txt.Length > 0); Layout(); }
    }

    // minutes between glasses: the goal spread over 9:00 to 21:00
    static double WaterGap() { return 12 * 60 / Math.Max(1, Settings.WaterGoal); }

    // Water nudge: when today's count is behind the goal spread over 9:00-21:00, a notch card asks for a glass
    // (+1 or Snooze 30 min). Checked once a minute; never while a full-screen app hides the notch.
    void CheckWater(DateTime now)
    {
        if (now < nextNudge || !Settings.Bool("water.nudge", true)) return;
        nextNudge = now.AddMinutes(1);
        if (now.Hour < 9 || now.Hour >= 21 || hidden || NoteShowing) return;
        int goal = (int)Settings.WaterGoal, due = Math.Min(goal, 1 + (int)((now - now.Date.AddHours(9)).TotalMinutes / WaterGap()));
        int had = Today.Water;
        if (had >= due) return;
        nextNudge = now.AddMinutes(Math.Max(20, WaterGap() / 2));
        notes.Enqueue(new Notify.Item { App = "Germu", AppId = WaterNudge, Title = "Time for water \u00B7 " + had + " of " + goal, Body = "" });
        NextNote(false);
    }

    // Click opens (or closes) a page; resting on an icon for a moment opens it too, so you can sweep across them.
    // down while the list is closed, up while it is open: the swing of Horizon's dock
    static void Arrow(Border b)
    {
        var turn = new RotateTransform(BgApps.IsOpen ? 0 : -180); var g = (FrameworkElement)b.Child; g.RenderTransformOrigin = new Point(.5, .5); g.RenderTransform = turn;
        Action look = () => turn.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(BgApps.IsOpen ? 0 : -180, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 320 : 0)) { EasingFunction = Motions.Ease(new System.Windows.Media.Animation.BackEase { Amplitude = .5, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }) });
        b.Loaded += (s, e) => { BgApps.Turned -= look; BgApps.Turned += look; look(); }; b.Unloaded += (s, e) => BgApps.Turned -= look;
    }
    static Border Page(Panel bar, string glyph, string tip, Func<Window> make)
    {
        var b = UI.IconButton(glyph, 18, () => App.Open(make()), tip);
        var dwell = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        dwell.Tick += (s, e) => { dwell.Stop(); if (b.IsMouseOver) App.Open(make(), false); };
        b.MouseEnter += (s, e) => dwell.Start();
        b.MouseLeave += (s, e) => dwell.Stop();
        bar.Children.Add(b); return b;
    }

    void BuildMedia()
    {
        var g = expandedMedia; g.Margin = new Thickness(18, 14, 18, 10);
        for (int i = 0; i < 4; i++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new DockPanel();
                var names = new StackPanel { Margin = new Thickness(14, 4, 6, 0) }; var first = new DockPanel { LastChildFill = false }; title.MaxWidth = 260; first.Children.Add(title); first.Children.Add(LikedMark()); names.Children.Add(first); names.Children.Add(artist); names.Children.Add(lyric);
        swapWide = Deck(art, names, top); DockPanel.SetDock(swapWide, Dock.Left); top.Children.Add(swapWide); top.Children.Add(names);
        g.Children.Add(top);

        var line = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(posText, Dock.Left); DockPanel.SetDock(durText, Dock.Right);
        line.Children.Add(posText); line.Children.Add(durText);
        progress.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(2) });
        progress.Children.Add(progressFill);
        progress.Background = Brushes.Transparent;
        progress.MouseLeftButtonUp += (s, e) => { if (Media.Duration > TimeSpan.Zero) Media.Seek(TimeSpan.FromTicks((long)(Media.Duration.Ticks * e.GetPosition(progress).X / progress.ActualWidth))); };
        line.Children.Add(progress);
        Grid.SetRow(line, 1); g.Children.Add(line);

        var ctl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        ctl.Children.Add(UI.IconButton("\uE892", 16, Media.Previous, "Previous"));
        var play = UI.IconButton("\uE768", 20, Media.PlayPause, "Play / pause");
        playGlyph = (TextBlock)((Grid)play.Child).Children[0];
        ctl.Children.Add(play);
        ctl.Children.Add(UI.IconButton("\uE893", 16, Media.Next, "Next"));
        Grid.SetRow(ctl, 2); g.Children.Add(ctl);
        // volume right in the notch
        volume.VerticalAlignment = VerticalAlignment.Center; volume.Margin = new Thickness(0, 4, 0, 0);
        volume.Changed += v => { Audio.Volume = v; if (Audio.Muted) Audio.Muted = false; volume.Icon = "\uE767"; };
        volume.IconClick = () => { bool m = !Audio.Muted; Audio.Muted = m; SyncVolume(); };
        Grid.SetRow(volume, 2); g.Children.Add(volume);
        var tb = Toolbar(); Grid.SetRow(tb, 3); g.Children.Add(tb);
    }

    bool thin;   // a line while an app fills the screen
    // your own music server (Navidrome, Jellyfin...), a click away while nothing plays; null: none, or not a web address
    internal static Uri Server(string s) { Uri u; return Uri.TryCreate((s ?? "").Trim(), UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") ? u : null; }

    void BuildIdle()
    {
        var g = expandedIdle; g.Margin = new Thickness(22, 12, 14, 10);
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(bigDate); left.Children.Add(bigTime); left.Children.Add(status);
        g.Children.Add(left);
        var mus = Kit.Pill("Open my music", () => { var u = Server(Settings.Get("music.server", "")); if (u != null) { Expand(false); AppId.Launch(u.AbsoluteUri); } }); mus.HorizontalAlignment = HorizontalAlignment.Right; mus.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(mus);
        Action seen = () => mus.Visibility = Server(Settings.Get("music.server", "")) != null ? Visibility.Visible : Visibility.Collapsed; seen(); Settings.Changed += seen;
        var tb = Toolbar(); Grid.SetRow(tb, 1); g.Children.Add(tb);
    }

    void Refresh()
    {
        PassCovers();
        var artBrush = Media.Art != null ? (Brush)new ImageBrush(Media.Art) { Stretch = Stretch.UniformToFill } : new SolidColorBrush(((SolidColorBrush)fgA).Color) { Opacity = .33 };
        miniArt.Background = artBrush; art.Background = artBrush;
        PaintMusic(); PaintLiked(); if (Mini && expanded && tab == Tab.Music) Wave();
        PaintLiked(); title.Text = Media.Title; artist.Text = Media.Artist.Length > 0 ? Media.Artist : AppName(Media.App);
        playGlyph.Text = Media.Playing ? "\uE769" : "\uE768";
        Layout();
    }

    static string AppName(string aumid)
    {
        string a = aumid.ToLowerInvariant();
        if (a.Contains("spotify")) return "Spotify";
        if (a.Contains("chrome")) return "Chrome";
        if (a.Contains("edge")) return "Edge";
        if (a.Contains("zune") || a.Contains("media")) return "Media Player";
        return aumid;
    }

    void ShowOsd(string glyph, string label, double level)
    {
        NoKeys(); NoAct(); osdGlyph.Text = glyph; osdLabel.Text = label; deskOn = ballsOn = false;
        osdHasBar = level >= 0;
        osdBar.Visibility = osdPct.Visibility = osdHasBar ? Visibility.Visible : Visibility.Collapsed;
        if (osdHasBar) { osdPct.Text = (int)Math.Round(level * 100) + "%"; osdFill.Width = Math.Max(0, Math.Min(1, level)) * osdBar.Width; }
        bool wasShowing = DateTime.Now < osdUntil;
        osdUntil = DateTime.Now.AddMilliseconds(osdHasBar ? 1600 : 3500);
        Layout();
    }

    void SyncVolume()
    {
        bool m = Audio.Muted;
        volume.Icon = m ? "\uE74F" : "\uE767"; volume.Value = m ? 0 : Audio.Volume;
    }

    // Battery: percentage plus Windows' battery glyph (charging glyph, green, while plugged in). Hidden on PCs without one.
    void UpdateBattery()
    {
        var ps = WF.SystemInformation.PowerStatus;
        bool none = ps.BatteryChargeStatus.HasFlag(WF.BatteryChargeStatus.NoSystemBattery) || ps.BatteryLifePercent > 1;
        batPct.Visibility = batGlyph.Visibility = none || !(Shown.Top("battery") || Mini && ps.BatteryLifePercent <= .2) ? Visibility.Collapsed : Visibility.Visible;
        charging = !none && ps.PowerLineStatus == WF.PowerLineStatus.Online;
        if (none) return;
        int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
        batPct.Text = pct + "%"; weak = pct <= 15;
        batGlyph.Text = Shown.BatteryGlyph(ps.BatteryLifePercent, charging);
        Brush c = charging ? UI.B(SurfaceCharge[Surface()]) : pct <= 15 ? UI.B(0xFFFF6B6B) : fg;
        batGlyph.Foreground = batPct.Foreground = c;
    }
    int extrasSecond = -1;
    bool charging, batDirty = true;
    DateTime batRead = DateTime.MinValue;
    void RefreshBattery(DateTime now)
    {
        batDirty = false; batRead = now;
        bool was = batPct.Visibility == Visibility.Visible, wasCharging = charging; string wasText = batPct.Text;
        UpdateBattery();
        if (was != (batPct.Visibility == Visibility.Visible) || wasText.Length != batPct.Text.Length) Layout();
        if (wasCharging != charging) { mascotKey = ""; if (charging && batRead != DateTime.MinValue && Settings.MascotOn) Halo.Charge(); }   // swap the charging face at once
    }

    // Germu's mood: happy when you hover or just signed in, asleep late at night or after 5 idle minutes,
    // a green bolt while charging, otherwise idle with a blink every few seconds and eyes following the cursor.
    void UpdateMascot(DateTime now)
    {
        if (mascot.Visibility != Visibility.Visible) return;
        // one puppy, many acts: a new look and mood every 25-60 s, from the day or the night set
        bool night = Mascot.Night(now);
        if (now >= actUntil || night != actNight)
        {
            var pool = night ? Mascot.NightActs : Mascot.DayActs;
            Mood next; do next = pool[rnd.Next(pool.Length)]; while (next == act && next != Mood.Idle);
            act = next; actNight = night; actUntil = now.AddSeconds(25 + rnd.Next(36));
        }
        Mood mood;
        if (felt.HasValue && feltTill == DateTime.MaxValue) feltTill = now.AddSeconds(5); if (felt.HasValue && now >= feltTill) felt = null;   // the five seconds start when you can see her
        if (hop) mood = hopMood; else if (felt.HasValue && !CursorOnPill()) mood = felt.Value; else if (weak && !charging && !CursorOnPill() && act != Mood.Idle) mood = Mood.Yawn; else if (CursorOnPill() || now < helloUntil) mood = Mood.Happy;
        else if (now.Hour >= 23 || now.Hour < 6 || Native.IdleSeconds() > 300) mood = Mood.Sleep;
        else if (charging) mood = Mood.Charge;
        else if (act != Mood.Idle) mood = act;   // acting: no blinking over it
        else if (now >= nextBlink) { mood = Mood.Blink; if (now >= nextBlink.AddMilliseconds(200)) nextBlink = now.AddMilliseconds(2500 + rnd.Next(3000)); }
        else mood = Mood.Idle;
        int look = 0;
        if (mood == Mood.Idle || mood == Mood.Charge || mood == Mood.Tilt || mood == Mood.Treat)
        {
            double k = Scr.K;
            double dx = WF.Control.MousePosition.X / k - (Left + WinW / 2);
            look = (int)Math.Max(-2, Math.Min(2, Math.Round(dx / 300)));
        }
        string key = (int)mood + "." + look + Bond.Wear + (int)Ground;
        if (key == mascotKey) return;
        mascotKey = key;
        mascot.Show(mood, look, Ground);
    }

    void Tick()
    {
        var now = DateTime.Now;
        time.Text = now.ToString("h:mm");
        if (hop || treatAt != DateTime.MinValue) Hop(now); if (!expanded && !hidden) UpdateMascot(now);
        // lyric line in the collapsed notch: the pill resizes to each line
        // the desktop's word-by-word lyrics replace the notch line: one place for lyrics at a time
        bool deskLyrics = Settings.Get("music.style", "off") != "off" || Scene.OwnWords;
        string line = Settings.Lyrics && Media.Playing && !expanded && !deskLyrics ? Lyrics.Line(Media.LivePosition()) ?? "" : "";
        if (line != shownLyric) { shownLyric = line; lyricLine.Text = line; Layout(); }
        if (FocusTimer.Active) { timerText.Text = FocusTimer.Label(); ring.Data = Arc(FocusTimer.Fraction); ring.Stroke = FocusTimer.OnBreak && FocusTimer.Mode == FocusTimer.Kind.Pomodoro ? UI.B(0xFF5AC8FA) : UI.Accent; }
        Moon(); if (expanded) UpdateTiles();
        if (now.Second != extrasSecond) { extrasSecond = now.Second; if (satOn) PaintSat(); CheckWater(now); CheckCare(); Park.Look(); Extras(now); }
        Voice(now); Tape(now); if (osdUntil != DateTime.MinValue && now >= osdUntil) { osdUntil = DateTime.MinValue; Layout(); }
        PassThrough(now);
        // battery: at once on plug/unplug (event below), and re-read every 10 s by elapsed time (not by clock second, which a drifting tick can skip for minutes)
        if (batDirty || now - batRead >= TimeSpan.FromSeconds(10)) RefreshBattery(now);
        if (noteShown != null)
        {
            if (CursorOnPill() && !Caring && now.AddSeconds(2) > noteUntil) noteUntil = now.AddSeconds(2);   // reading it: stay
            if (now >= noteUntil) NextNote(true);
        }
        if (expanded && Media.HasSession)
        {
            var p = Media.LivePosition();
            posText.Text = Fmt(p); durText.Text = Fmt(Media.Duration);
            double f = Media.Duration > TimeSpan.Zero ? Math.Min(1, p.TotalSeconds / Media.Duration.TotalSeconds) : 0;
            progressFill.Width = Math.Max(0, progress.ActualWidth * f);
            string l = Settings.Lyrics ? Lyrics.Line(p) : "";
            lyric.Text = l; lyric.Visibility = l.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        if (expanded && !Mini && !Media.HasSession && (now.Millisecond < 250 || idleStale))
        {
            bigTime.Text = now.ToString("h:mm"); string big = BigDays.Line; bigDate.Text = now.ToString("dddd, d MMMM") + (big.Length > 0 ? "   \u00B7   " + big : "");
            var ps = WF.SystemInformation.PowerStatus;
            string bat = ps.BatteryChargeStatus.HasFlag(WF.BatteryChargeStatus.NoSystemBattery) ? "" : "Battery " + (int)Math.Round(ps.BatteryLifePercent * 100) + "%" + (ps.PowerLineStatus == WF.PowerLineStatus.Online ? " · charging" : "");
            string w = Weather.Summary();
            status.Text = w.Length > 0 && bat.Length > 0 ? w + "   ·   " + bat : w + bat;
        }
        if (now.Millisecond < 250 || hidden)
        {
            var m = WF.Control.MousePosition; double k = Scr.K;
            bool atTop = m.Y >= Scr.Px.Top && m.Y <= Scr.Px.Top + 2 && m.X >= (Left + (WinW - 240) / 2) * k && m.X <= (Left + (WinW + 240) / 2) * k;
            // over fullscreen apps: hidden, except status moments, notifications, the cursor resting at the top edge, or while open
            if (!atTop) topSince = DateTime.MaxValue; else if (topSince == DateTime.MaxValue) topSince = now;
            bool dwelt = atTop && now - topSince >= TimeSpan.FromSeconds(Settings.RevealDelay);
            bool full = Native.ForegroundIsFullscreen(), slim = Settings.Bool("notch.thin", false) && Native.ForegroundCoversScreen() && !(full && game);
            if (slim != thin) { thin = slim; Layout(); }
            bool fs = (Settings.Bool("notch.hide", false) || full && Settings.Bool("notch.fshide", true) && !game) && now >= osdUntil && !NoteShowing && !dwelt && !expanded && !PopMenu.IsOpen;
            if (fs != hidden)
            {
                hidden = fs; Visibility = fs ? Visibility.Hidden : Visibility.Visible; Layout();
                if (!fs && dwelt) { Expand(true); collapseTimer.Start(); }   // revealed by resting at the top: open straight away; closes once the cursor leaves
            }
            if (!Settings.Enabled && Visibility == Visibility.Visible) Visibility = Visibility.Hidden;
        }
    }

    internal static void Bench(Action<string, int, Action> time, Action<string> note)
    {
        var n = new Notch(); n.clock.Stop(); n.Left = -4000; n.Show(); CalmTest.Live(1.5); n.clock.Start(); CalmTest.Live(3); n.clock.Stop();   // the first round loads what it needs
        time("notch tick", 4000, () => { n.extrasSecond = DateTime.Now.Second; n.Tick(); }); time("notch second", 500, () => n.Extras(DateTime.Now)); time("notch width", 2000, n.Refit);
        // the middle one of three rounds: what else the PC does moves these by a quarter
        var said = new[] { "still", "with its clock", "sun", "stars", "clouds", "fog", "rain", "snow" }; int[] code = { -1, -1, 0, 1000, 3, 45, 61, 73 }; var got = said.Select(x => new List<double>()).ToArray(); n.collapseTimer.Stop();
        for (int round = 0; round < 3; round++) for (int i = 0; i < code.Length; i++) { Sky.Try = code[i]; Sky.Bench = code[i] >= 0; n.clock.IsEnabled = i == 1; CalmTest.Live(1.2); got[i].Add(CalmTest.Live(3)); }
        for (int i = 0; i < said.Length; i++) note("bench notch, " + said[i] + ": " + got[i].OrderBy(x => x).ElementAt(1).ToString("0.0") + " ms a second"); Sky.Try = -1; Sky.Bench = false; n.Close();
    }

    // Fits the pill to its content: side padding 14+14, glyph 22, gap 8, label, then bar (10+90+8) and percentage.
    double OsdWidth()
    {
        double w = 28 + 22 + 8 + TextWidth(osdLabel) + 4 + capsW;
        if (osdHasBar) w += 108 + TextWidth(osdPct);
        return Math.Max(170, Math.Min(480, Math.Ceiling(w)));
    }

    static double TextWidth(TextBlock t)
    {
        var ft = new FormattedText(t.Text ?? "", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.White, VisualTreeHelper.GetDpi(t).PixelsPerDip);
        return ft.WidthIncludingTrailingWhitespace;
    }

    // the part of a 14 px circle still to go, clockwise from the top
    static Geometry Arc(double f)
    {
        f = Math.Max(0.001, Math.Min(0.999, f));
        double r = 5.9, c = 7, a = f * 2 * Math.PI;
        var end = new Point(c + r * Math.Sin(a), c - r * Math.Cos(a));
        var fig = new PathFigure { StartPoint = new Point(c, c - r), IsClosed = false };
        fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, f > 0.5, SweepDirection.Clockwise, true));
        var g = new PathGeometry(); g.Figures.Add(fig); return g;
    }

    static string Fmt(TimeSpan t) { return (int)t.TotalMinutes + ":" + t.Seconds.ToString("00"); }

    void Expand(bool on)
    {
        if (on && !expanded) Frost(); expanded = on;
        if (Mini) { if (on) MiniOpened(); else MiniClosed(); }
        if (on && Is("pulse")) shape.Sweep(700); if (on && Is("horizon")) wideVol.Value = Audio.Muted ? 0 : Audio.Volume;
        if (on && !Media.HasSession) Weather.RefreshIfOld();
        if (on) SyncVolume();
        idleStale = true; Layout(); Tick(); idleStale = false;   // fill date/time/weather right away, not at the next full second
    }

    // More at once than the window is wide: the least important steps back, at last the class or meeting is cut short. Its Visibility stays as it is, that belongs to Tick.
    readonly Dictionary<FrameworkElement, Tuple<double, Thickness>> tight = new Dictionary<FrameworkElement, Tuple<double, Thickness>>();
    void Squeeze(double most)
    {
        Loose(); Func<double> over = () => { double l, m, r; double all = Widths(out l, out m, out r); return all + (m > 0 ? 20 : 12) - most; }; if (over() <= 0) return;
        var rest = new List<FrameworkElement> { weatherBox, zoneText, dateText, volText, volGlyph, netGlyph, bellText, bellGlyph, budsBox }; rest.AddRange(scripts.Children.OfType<FrameworkElement>().Skip(2).Reverse()); rest.AddRange(new FrameworkElement[] { batPct, batGlyph, miniTitle, dlBox, awakeBox, claudeBox });
        foreach (var e in rest) { if (e.Visibility != Visibility.Visible) continue; Tight(e, 0, e.Margin); if (over() <= 0) return; }
        double last = meetText.DesiredSize.Width; Tight(meetText, Math.Max(40, last - over()), meetText.Margin);
    }
    static void Wide(FrameworkElement e, double w, Thickness m) { e.MaxWidth = w; e.Margin = m; for (var x = e; x != null; x = x.Parent as FrameworkElement) x.InvalidateMeasure(); }   // the boxes round it don't hear about it by themselves
    void Tight(FrameworkElement e, double w, Thickness m) { tight[e] = Tuple.Create(e.MaxWidth, e.Margin); Wide(e, w, m); }
    void Loose() { foreach (var p in tight) Wide(p.Key, p.Value.Item1, p.Value.Item2); tight.Clear(); }
    // beside a lyric line: what still runs, as signs without words. Returns how wide they are
    double Signs()
    {
        Loose(); var keep = new FrameworkElement[] { sleeve, camDot, micDot, ringTrack, ring, scripts, meetBox };
        foreach (var e in rightBox.Children.OfType<FrameworkElement>().Except(keep).Concat(scripts.Children.OfType<FrameworkElement>().Skip(1)).Concat(new[] { meetText }).ToList()) Tight(e, 0, new Thickness());
        rightBox.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); fitWidth = rightBox.DesiredSize.Width; return fitWidth > rightBox.Margin.Right + 1 ? fitWidth : 0;
    }

    void Layout()
    {
        bool showOsd = !expanded && DateTime.Now < osdUntil && !(Reading && NoteShowing);
        bool showNote = !expanded && !showOsd && !dragOver && NoteShowing;
        bool caring = showNote && Caring;
        bool timer = FocusTimer.Active || SleepTimer.On;   // the countdown stays in sight while music plays (the bars step aside)
        bool lyricMode = !expanded && !showOsd && !showNote && shownLyric.Length > 0;
        bool minimal = (Settings.NotchMinimal || thin) && !expanded && !showOsd && !showNote && !lyricMode && !timer && ScriptShow.Now.Count == 0 && Park.Now.Count == 0 && !dragOver;
        // what the collapsed pill shows
        bool m = Media.HasSession;
        miniArt.Visibility = m ? Visibility.Visible : Visibility.Collapsed;
        // music playing: only the album art (Germu and the dots step aside); mascot off: the G logo takes Germu's place
        bool music = m && Media.Playing;
        dot.Visibility = !music && !Settings.MascotOn ? Visibility.Visible : Visibility.Collapsed;
        // the Prism G has its own accent dot, so the separate dot only goes next to the mascot
        colorDot.Visibility = !music && Settings.LogoOn && Settings.MascotOn ? Visibility.Visible : Visibility.Collapsed;
        mascot.Visibility = Settings.MascotOn && (hop || !(m && Media.Playing)) ? Visibility.Visible : Visibility.Collapsed;
        bars.Visibility = m && Media.Playing && !timer ? Visibility.Visible : Visibility.Collapsed;
        timerText.Visibility = ring.Visibility = timer ? Visibility.Visible : Visibility.Collapsed; Show(ringTrack, FocusTimer.Active);
        leftBox.Visibility = midBox.Visibility = lyricMode ? Visibility.Collapsed : Visibility.Visible;
        lyricBox.Visibility = lyricMode ? Visibility.Visible : Visibility.Collapsed;
        bool mini = Mini, play = game && mini && !expanded && !showOsd && !showNote && !dragOver;
        if (mini) MiniPill(music); else { Show(weatherBox, !music && Shown.Top("weather") && weatherText.Text.Length > 0); Show(miniTitle, false); Show(callBox, false); Show(time, Shown.Top("clock")); }
        double w, h, most = Math.Min(580, WinW / zoom.ScaleX - (Is("droplet") ? 104 : 64));
        if (dragOver) { w = 300; h = 54; }
        else if (expanded && mini) { MiniSize(out w, out h); if (tab == Tab.Music) Wave(); }
        else if (expanded) { w = Media.HasSession ? 440 : 400; h = (Media.HasSession ? 286 : 196) + 44 * Math.Min(MostPhones, Phone.Devices.Length); UpdateTiles(); }
        else if (showOsd) { w = live != null ? live.Wide : deskOn ? desks.Wide : ballsOn ? balls.Wide : OsdWidth(); h = live != null ? live.Tall : deskOn || ballsOn ? 54 : 38; }
        else if (caring) { w = careW; h = CareH; }
        else if (showNote) { w = Math.Max(300, Math.Min(520, Math.Max(TextWidth(noteTitle), noteBody.Visibility == Visibility.Visible ? TextWidth(noteBody) : 0) + (noteShown.Art != null ? 114 : 100) + (noteShown.AppId == WaterNudge ? 150 : noteShown.AppId == "germu.task" ? 160 : ActsWidth(noteShown)))); h = 54; }
        else if (play) { w = Math.Min(470, 600 / zoom.ScaleX); h = 30; }
        else if (minimal) { w = 120; h = 10; }
        else if (lyricMode) { double signs = Signs(); w = Math.Min(Math.Min(500 + signs, most), TextWidth(lyricLine) + 64 + signs); h = 34; lyricLine.MaxWidth = w - 60 - signs; lyricBox.Margin = new Thickness(0, 0, signs, 0); }
        else
        {
            Clock(!mini); Squeeze(most); double wl, wm, wr; fitWidth = Widths(out wl, out wm, out wr); bool centre; w = Math.Max(mini ? 172 : 120, Row(wl, wm, wr, out centre)); h = !mini ? 34 : music ? 38 : 36;   // the widths already include the side margins
            if (wm > 0) { midBox.HorizontalAlignment = centre ? HorizontalAlignment.Center : HorizontalAlignment.Left; midBox.Margin = new Thickness(centre ? 0 : wl + (w - wl - wm - wr) / 2, 0, 0, 0); }   
        }
        // Every redraw copies the whole transparent window, so it is only tall while the notch is open or closing
        shrink.Stop();
        bool springs = mini && SystemParameters.ClientAreaAnimation;   // the spring shortens the window itself once it has settled
        if (caring) Height = Math.Max(Height, h * 1.1 * zoom.ScaleY + 10); else if (expanded) Height = mini ? Math.Max(Height, h * 1.1 * zoom.ScaleY + 10) : WinH; else if (Height > SmallH && !springs) shrink.Start();
        Move(w, h);
        double r = expanded || caring ? 30 : h / 2;
        if (!mini) pill.CornerRadius = Floats ? new CornerRadius(r) : new CornerRadius(0, 0, r, r); else if (!springing) Round(h);
        pill.BorderBrush = dragOver ? UI.Accent : rim; pill.BorderThickness = new Thickness(dragOver ? 2 : rim != null ? 1 : 0);
        Split((music || FocusTimer.Active || SleepTimer.On && m) && !expanded && !showOsd && !showNote && !dragOver && !play && !lyricMode && !hidden);
        bool beats = Is("pulse") && music; if (!beats && !barTimer.IsEnabled) shape.Level = 0;
        SetBars((bars.Visibility == Visibility.Visible || beats) && (!expanded || beats) && !showOsd && !hidden && !minimal && !lyricMode && !play);
        bool cover = mini && Media.Art != null && !showOsd && !showNote && !dragOver && !play && !minimal && (expanded ? tab == Tab.Music : music);
        UI.Animate(tint, OpacityProperty, cover ? 0.5 : 0, 300);
        if (minimal) showOsd = false;
        if (dragOver) { NoKeys(); NoAct(); showOsd = true; osdGlyph.Text = "\uE7B8"; osdLabel.Text = "Drop to add to the shelf"; osdBar.Visibility = osdPct.Visibility = Visibility.Collapsed; }
        Fade(collapsed, !expanded && !showOsd && !showNote && !minimal && !play);
        Fade(strip, play); strip.IsHitTestVisible = false; Fade(open, expanded && mini && !dragOver);
        Fade(note, showNote && !caring); Fade(careBox, caring);
        DeskOrLine(showOsd); Fade(osd, showOsd && !expanded);
        Fade(expandedMedia, expanded && !mini && Media.HasSession && !dragOver);
        Fade(expandedIdle, expanded && !mini && !Media.HasSession && !dragOver);
    }

    static void Fade(UIElement e, bool show)
    {
        e.IsHitTestVisible = show;
        e.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(show ? 240 : 90)) { BeginTime = TimeSpan.FromMilliseconds(show ? 90 : 0) });
    }
}
