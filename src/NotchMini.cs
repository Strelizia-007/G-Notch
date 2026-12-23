using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Devices.Radios;

// The Minimal notch style (Settings > Notch > Style): a smaller pill that opens into one tab at a time and moves like a spring.
// Closed: weather and time, or the song. Open: music (with a lyrics drawer), timer, quick controls, notification history,
// call, phone code, and a row with every other G-Notch page. Status moments, notifications, meetings, downloads, lyrics in
// the pill and the shelf are the same code as the Classic notch.
partial class Notch
{
    public static bool Mini { get { return Style != "classic"; } }   // every style but Classic uses these pages (see NotchLooks.cs)
    internal static bool Floats { get { return Settings.NotchFloating || Style == "droplet"; } }   // a drop never touches the edge
    enum Tab { Music, Timer, Quick, Notes, Call, Phone, More, Home }
    static readonly string[] TabGlyphs = { "\uE8D6", "\uE916", "\uE706", "\uEA8F", "\uE717", "\uE8EA", "\uE712", "\uE80F" }, TabTips = { "Music", "Timer", "Quick controls", "Notifications", "Call", "Phone sharing", "Everything else", "Dashboard" };
    const double Drawer = 232;

    // closed pill
    readonly StackPanel weatherBox = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    readonly TextBlock weatherGlyph = UI.Glyph("\uE706", 13, UI.Accent), weatherText = UI.Text("", 13, UI.White, FontWeights.SemiBold);
    readonly TextBlock miniTitle = UI.Text("", 13, UI.White, FontWeights.SemiBold);
    readonly StackPanel callBox = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
    readonly TextBlock callGlyph = UI.Glyph("\uE720", 12, UI.White), callTime = UI.Text("", 12.5, UI.White, FontWeights.SemiBold);
    readonly Border tint = new Border { Opacity = 0, IsHitTestVisible = false };   // the cover, out of focus, behind everything
    // open card
    readonly Grid open = new Grid { Opacity = 0, IsHitTestVisible = false }; readonly Grid pages = new Grid();
    readonly FrameworkElement[] page = new FrameworkElement[TabGlyphs.Length]; readonly TextBlock[] tabGlyph = new TextBlock[TabGlyphs.Length];
    Tab tab = Tab.Quick; bool tabChosen, drawer;
    readonly TextBlock bigLine = new TextBlock { FontFamily = UI.Font, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = UI.Accent, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(20, 0, 20, 13), Visibility = Visibility.Collapsed };   // the next big day, under the quick controls (Classic and Horizon have a place of their own)
    // game strip
    readonly Grid strip = new Grid { Opacity = 0, IsHitTestVisible = false, Margin = new Thickness(18, 0, 18, 0) }; readonly TextBlock[] stat = new TextBlock[5]; readonly StackPanel fpsBox = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed }; bool game;

    void BuildMini(Grid host)
    {
        weatherGlyph.Margin = new Thickness(6, 0, 7, 0); weatherBox.Children.Add(weatherGlyph); weatherBox.Children.Add(weatherText);
        miniTitle.MaxWidth = 170; miniTitle.Margin = new Thickness(3, 0, 8, 0); miniTitle.Visibility = Visibility.Collapsed;
        leftBox.Children.Add(weatherBox); leftBox.Children.Add(miniTitle);
        callGlyph.Margin = new Thickness(0, 0, 5, 0); callBox.Children.Add(callGlyph); callBox.Children.Add(callTime); rightBox.Children.Insert(2, callBox);
        host.Children.Insert(0, tint); host.Children.Add(open); host.Children.Add(strip);

        open.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) }); open.RowDefinitions.Add(new RowDefinition());
        BuildTray(); BuildMore(); var bar = tabBar;
        for (int i = 0; i < TabGlyphs.Length; i++)
        {
            int n = i;
            var b = UI.IconButton(TabGlyphs[i], 13.5, () => Choose((Tab)n), TabTips[i]); b.Margin = new Thickness(3, 0, 3, 0);
            tabGlyph[i] = (TextBlock)((Grid)b.Child).Children[0];
            tabGlyph[i].RenderTransformOrigin = new Point(.5, .5); tabGlyph[i].RenderTransform = new ScaleTransform(1, 1);
            tabButton[i] = b; if ((Tab)i == Tab.Home) bar.Children.Insert(0, b); else bar.Children.Add(b);
        }
        bar.Children.Add(more); Grid.SetRowSpan(tray, 2); open.Children.Add(tray); open.Children.Add(bar); open.Children.Add(tabDot); Grid.SetRow(pages, 1); open.Children.Add(pages);
        page[0] = MusicPage(); page[1] = TimerPage(); page[2] = QuickPage(); page[3] = NotesPage(); page[4] = CallPage(); page[5] = PhonePage(); page[6] = MorePage(); page[7] = HomePage();
        foreach (var p in page) { p.VerticalAlignment = VerticalAlignment.Top; p.Opacity = 0; p.Visibility = Visibility.Collapsed; p.RenderTransformOrigin = new Point(.5, .5); p.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new TranslateTransform() } }; pages.Children.Add(p); }

        pages.Children.Add(bigLine);

        string[] names = { "CPU", "GPU", "RAM", "" };
        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < 4; i++)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (names[i].Length > 0) { var l = UI.Text(names[i], 11.5, UI.Grey, FontWeights.SemiBold); l.Margin = new Thickness(0, 0, 6, 0); s.Children.Add(l); }
            stat[i] = UI.Text("", 12, UI.White, FontWeights.SemiBold); s.Children.Add(stat[i]); row.Children.Add(s);
        }
        var fl = UI.Text("FPS", 11.5, UI.Grey, FontWeights.SemiBold); fl.Margin = new Thickness(0, 0, 6, 0); fpsBox.Children.Add(fl); stat[4] = UI.Text("", 12, UI.White, FontWeights.SemiBold); fpsBox.Children.Add(stat[4]); row.Children.Insert(0, fpsBox);   // only there once you allowed it
        strip.Children.Add(row);

        waveTimer.Tick += (s, e) => Wave();
        DateTime turned = DateTime.MinValue;   // scroll over the open notch: next or previous tab, one per quarter second so a touchpad doesn't race through them
        pill.MouseWheel += (s, e) =>
        {
            if (!expanded || !Mini || DateTime.Now - turned < TimeSpan.FromMilliseconds(250)) return;
            turned = DateTime.Now; e.Handled = true; var shown = tabBar.Children.OfType<Border>().Where(b => b.Visibility == Visibility.Visible).ToList();
            int n = shown.Count, at = shown.IndexOf(tabButton[(int)tab]); Choose((Tab)Array.IndexOf(tabButton, shown[(at + (e.Delta < 0 ? 1 : n - 1)) % n]));
        };
        Notify.Arrived += Remember;
        Phone.Changed += () => { PaintPhone(); if (expanded) Layout(); }; Liked.Changed += PaintLiked;
        Theme.Changed += () => { if (expanded && Mini) PaintTabs(); };
    }

    // ---- which tab, and how big ----
    int way = 1;
    void Choose(Tab t) { way = Math.Sign(tabBar.Children.IndexOf(tabButton[(int)t]) - tabBar.Children.IndexOf(tabButton[(int)tab])); tab = t; tabChosen = true; drawer = false; ShowTab(); Layout(); }
    void MiniOpened()
    {
        if (!tabChosen) tab = InCall ? Tab.Call : Is("horizon") && !Media.HasSession ? Tab.Home : Media.HasSession ? Tab.Music : tab == Tab.Music || tab == Tab.Call ? Tab.Quick : tab;
        ShowTab(); Weather.RefreshIfOld();
    }
    void MiniClosed() { Thaw(); tabChosen = false; drawer = false; waveTimer.Stop(); }

    void ShowTab()
    {
        PaintTabs();
        switch (tab)
        {
            case Tab.Quick: SyncQuick(); bigLine.Text = BigDays.Line; break;
            case Tab.Notes: PaintNotes(); break;
            case Tab.Phone: PaintPhone(); break;
            case Tab.Call: PaintCall(); break;
            case Tab.Timer: PaintTimer(); break;
            case Tab.Music: PaintMusic(); PaintLiked(); break;
            case Tab.Home: PaintHome(); break;
        }
        for (int i = 0; i < page.Length; i++)
        {
            var p = page[i];
            if (i != (int)tab)
            {
                if (p.Visibility != Visibility.Visible) continue;
                p.IsHitTestVisible = false;
                var gone = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)); gone.Completed += (s, e) => { if (p != page[(int)tab]) p.Visibility = Visibility.Collapsed; };
                p.BeginAnimation(OpacityProperty, gone); continue;
            }
            if (p.Visibility == Visibility.Visible && p.IsHitTestVisible && p.Opacity > .9) continue;
            p.Visibility = Visibility.Visible; p.IsHitTestVisible = true;
            if (!SystemParameters.ClientAreaAnimation) { p.BeginAnimation(OpacityProperty, null); p.Opacity = 1; continue; }
            PageIn(p, way);
        }
    }
    void PaintTabs()
    {
        bool drop = Is("droplet"); MoveDot();
        for (int i = 0; i < tabGlyph.Length; i++)
        {
            bool on = i == (int)tab; tabGlyph[i].Foreground = on || Is("horizon") ? fg : fg2; tabGlyph[i].Opacity = !on && Is("horizon") ? .72 : 1;
            var a = new DoubleAnimation(on ? drop ? 1.4 : Is("horizon") ? 1.08 : 1.2 : 1, TimeSpan.FromMilliseconds(drop ? 800 : 260)) { EasingFunction = Motions.Ease(drop ? (IEasingFunction)new ElasticEase { Oscillations = 2, Springiness = 4, EasingMode = EasingMode.EaseOut } : new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = .8 }) };
            tabGlyph[i].RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, a); tabGlyph[i].RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
    }

    void MiniSize(out double w, out double h)
    {
        switch (tab)
        {
            case Tab.Music: w = 420; h = 150 + (drawer ? Drawer : 0); break;
            case Tab.Timer: w = 420; h = 128; break;
            case Tab.Quick: w = 430; h = 164; break;
            case Tab.Notes: w = 420; h = history.Count == 0 ? 96 : 40 + Math.Min(4, history.Count) * 42 + 30; break;
            case Tab.Call: w = 340; h = 118; break;
            case Tab.Phone: w = 440; h = 196; break;
            case Tab.Home: w = 540; h = 214; break;
            default: w = 420; h = 92; break;
        }
        StyleSize(ref w, ref h); bool day = tab == Tab.Quick && !Is("horizon") && bigLine.Text.Length > 0; Show(bigLine, day); if (day) h += 20;
    }

    // What the closed pill shows in this style; called from Layout after the Classic choices.
    void MiniPill(bool music)
    {
        dot.Visibility = colorDot.Visibility = Visibility.Collapsed;   // Germu stays: she steps aside only for a song, as in Classic
        Show(miniArt, music); Show(miniTitle, music); Show(weatherBox, !music && Shown.Top("weather") && weatherText.Text.Length > 0); Show(callBox, InCall); Show(time, Shown.Top("clock"));
    }

    // ---- a spring for the pill: it overshoots a little and settles, like something with weight ----
    double springW, springH, velW, velH, goalW, goalH; bool springing; DateTime springAt;
    void Move(double w, double h)
    {
        goalW = w; goalH = h;
        if (!Mini || !SystemParameters.ClientAreaAnimation)
        {
            if (springing) { CompositionTarget.Rendering -= Spring; springing = false; }
            UI.Animate(pill, WidthProperty, w, 280); UI.Animate(pill, HeightProperty, h, 280); return;
        }
        if (springing) return;
        springW = pill.Width; springH = pill.Height;
        if (Math.Abs(springW - w) < .5 && Math.Abs(springH - h) < .5) { Still(); return; }
        pill.BeginAnimation(WidthProperty, null); pill.BeginAnimation(HeightProperty, null); pill.Width = springW; pill.Height = springH;
        velW = velH = 0; springAt = DateTime.UtcNow; springing = true; CompositionTarget.Rendering += Spring;
    }
    void Spring(object sender, EventArgs e)
    {
        double dt = (DateTime.UtcNow - springAt).TotalSeconds; if (dt < .011) return;   // at most about 90 steps a second, however fast the screen is
        springAt = DateTime.UtcNow; dt = Math.Min(.05, dt);
        var f = Feel(); Step(ref springW, ref velW, goalW, dt, f[0], f[1]); Step(ref springH, ref velH, goalH, dt, f[2], f[3]);
        if (Math.Abs(goalW - springW) < .3 && Math.Abs(goalH - springH) < .3 && Math.Abs(velW) < 6 && Math.Abs(velH) < 6) { springW = goalW; springH = goalH; springing = false; CompositionTarget.Rendering -= Spring; Still(); }
        pill.Width = Math.Max(20, springW); pill.Height = Math.Max(4, springH); Round(pill.Height);
    }
    internal static void Step(ref double x, ref double v, double goal, double dt, double k = 210, double c = 21)
    {
        c = Motions.Brake(k, c); for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); v += (k * (goal - x) - c * v) * d; x += v * d; }
    }
    void Round(double h) { double r = Math.Min(h / 2, Is("droplet") ? 44 : Is("pulse") ? 20 : Is("horizon") ? 26 : 34); pill.CornerRadius = tint.CornerRadius = Floats ? new CornerRadius(r) : new CornerRadius(0, 0, r, r); }
    void Still() { if (!expanded && !Caring && Height > SmallH) Height = SmallH; }

    // ---- music ----
    readonly Border cArt = new Border { Width = 62, Height = 62, CornerRadius = new CornerRadius(16), Background = UI.Tile };
    readonly TextBlock cTitle = UI.Text("", 16, UI.White, FontWeights.SemiBold), cArtist = UI.Text("", 12.5, UI.Grey, FontWeights.Normal), cPlay = UI.Glyph("\uE768", 21, UI.White);
    readonly Path waveAll = new Path { StrokeThickness = 3, Stroke = UI.B(0x40FFFFFF), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    readonly Path waveDone = new Path { StrokeThickness = 3, Stroke = UI.Accent, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    readonly Ellipse waveDot = new Ellipse { Width = 11, Height = 11, Fill = UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    readonly DispatcherTimer waveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
    readonly StackPanel lyricLines = new StackPanel(); readonly TranslateTransform lyricMove = new TranslateTransform();
    object lyricsShown; int lyricAt = -2; double swell = 1;
    const double WaveW = 380;

    FrameworkElement MusicPage()
    {
        var all = new StackPanel { Margin = new Thickness(20, 4, 20, 0) };
        var top = new DockPanel();
        var ctl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        ctl.Children.Add(UI.IconButton("\uE892", 16, Media.Previous, "Previous"));
        ctl.Children.Add(UI.Clickable(new Grid { Width = 40, Height = 40, Children = { cPlay } }, 20, () => { var u = Media.HasSession ? null : Server(Settings.Get("music.server", "")); if (u != null) AppId.Launch(u.AbsoluteUri); else Media.PlayPause(); }, "Play / pause"));
        ctl.Children.Add(UI.IconButton("\uE893", 16, Media.Next, "Next"));
        ctl.Children.Add(UI.IconButton("\uE8BD", 14, () => { drawer = !drawer; lyricsShown = null; Layout(); Wave(); }, "Lyrics"));
        DockPanel.SetDock(ctl, Dock.Right); top.Children.Add(ctl);
        cTitle.MaxWidth = 150;
        var name = new StackPanel { Orientation = Orientation.Horizontal }; name.Children.Add(cTitle); name.Children.Add(LikedMark());
        var names = new StackPanel { Margin = new Thickness(13, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(name); cArtist.Margin = new Thickness(0, 3, 0, 0); names.Children.Add(cArtist); swapMini = Deck(cArt, names, all); DockPanel.SetDock(swapMini, Dock.Left); top.Children.Insert(0, swapMini); top.Children.Add(names); all.Children.Add(top);

        var line = new Grid { Width = WaveW, Height = 22, Margin = new Thickness(0, 8, 0, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        line.Children.Add(waveAll); line.Children.Add(waveDone); line.Children.Add(waveDot);
        line.MouseLeftButtonUp += (s, e) => { if (Media.Duration > TimeSpan.Zero) Media.Seek(TimeSpan.FromTicks((long)(Media.Duration.Ticks * Math.Max(0, Math.Min(1, e.GetPosition(line).X / WaveW))))); };
        all.Children.Add(line); all.Children.Add(wideVol);

        lyricLines.Width = 360;
        var canvas = new Canvas { Height = Drawer - 14, Width = 372, ClipToBounds = true, Margin = new Thickness(0, 8, 0, 0) }; Canvas.SetLeft(lyricLines, 4); canvas.Children.Add(lyricLines);   // a canvas: the list keeps its full height above the clip
        canvas.OpacityMask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, .16), new GradientStop(Colors.Black, .8), new GradientStop(Colors.Transparent, 1) }, 90);
        LyricKick(canvas); all.Children.Add(canvas); return all;
    }

    void PaintMusic()
    {
        bool on = Media.HasSession;
        cTitle.Text = on ? Media.Title : "Nothing playing"; miniTitle.Text = Media.Title;
        cArtist.Text = !on ? Server(Settings.Get("music.server", "")) != null ? "Press play for your music server" : "Play something in any app" : Media.Artist.Length > 0 ? Media.Artist : AppName(Media.App);
        cArt.Background = Media.Art != null ? new ImageBrush(Media.Art) { Stretch = Stretch.UniformToFill } : tileB;
        cPlay.Text = Media.Playing ? "\uE769" : "\uE768";
        // a 12-dot copy of the cover stretched over the card is already out of focus: no blur to work out while it moves
        if (Media.Art == null) { tint.Background = null; return; }
        var small = new TransformedBitmap(Media.Art, new ScaleTransform(12.0 / Media.Art.PixelWidth, 12.0 / Media.Art.PixelHeight)); small.Freeze();
        tint.Background = new ImageBrush(small) { Stretch = Stretch.UniformToFill };
    }
    // Spotify's round mark: green with a tick when the song is in your liked songs, a ring with a plus when it isn't (Classic shows it too)
    readonly List<Border> likedMarks = new List<Border>();
    Border LikedMark()
    {
        var b = UI.Clickable(new Border { Width = 19, Height = 19, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1.5), Child = UI.Glyph("\uE73E", 10, UI.White) }, 10, Liked.Toggle, null);
        b.Margin = new Thickness(8, 0, 0, 0); b.Visibility = Visibility.Collapsed; likedMarks.Add(b); return b;
    }
    void PaintLiked()
    {
        bool? l = Liked.State;
        foreach (var b in likedMarks)
        {
            Show(b, l.HasValue && Media.HasSession); if (!l.HasValue) continue;
            Brush green = UI.B(0xFF1ED760); var ring = (Border)b.Child; var mark = (TextBlock)ring.Child;
            mark.Text = l.Value ? "\uE73E" : "\uE710"; mark.Foreground = l.Value ? UI.B(0xFF0B0B0F) : fg;
            ring.Background = l.Value ? green : Brushes.Transparent; ring.BorderBrush = l.Value ? green : fg2;
            b.ToolTip = l.Value ? "In your liked songs. Click to remove" : "Add to your liked songs";
        }
    }

    // the progress line: waves while the song plays, straight when it rests
    static Geometry WaveLine(double from, double to, double amp, double t)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(from, 11), false, false);
            for (double x = from + 3; ; x += 3) { x = Math.Min(x, to); c.LineTo(new Point(x, 11 + Math.Sin(x / 7.5 - t) * amp * Math.Min(1, (x - from) / 14)), true, true); if (x >= to) break; }
        }
        g.Freeze(); return g;
    }
    void Wave()
    {
        if (!expanded || tab != Tab.Music) { waveTimer.Stop(); return; }
        var pos = Media.LivePosition(); double f = Media.Duration > TimeSpan.Zero ? Math.Max(0, Math.Min(1, pos.TotalSeconds / Media.Duration.TotalSeconds)) : 0;
        swell += ((Media.Playing ? 1 : 0) - swell) * .25;
        double x = 5 + f * (WaveW - 12);
        waveDone.Data = WaveLine(2, Math.Max(3, x), swell * 4.2, Environment.TickCount % 1000000 / 170.0); waveAll.Data = WaveLine(Math.Min(x + 7, WaveW - 3), WaveW - 2, 0, 0); waveDot.Margin = new Thickness(x - 5.5, 5.5, 0, 0);
        if (drawer) FollowLyrics(pos);
        bool move = Media.Playing || swell > .02; if (move != waveTimer.IsEnabled) waveTimer.IsEnabled = move;
    }

    void FollowLyrics(TimeSpan pos)
    {
        var lines = Lyrics.Lines;
        if (lyricsShown != Lyrics.Raw)
        {
            lyricsShown = Lyrics.Raw; lyricAt = -2; lyricLines.Children.Clear(); lyricMove.BeginAnimation(TranslateTransform.YProperty, null); lyricMove.Y = 50;
            if (lines.Count == 0)
            {
                var say = UI.Text(Settings.Lyrics ? "No lyrics for this song" : "Lyrics are off. To find them, the song's title and artist are sent to lrclib.net.", 13, fg2, FontWeights.Normal);
                say.TextWrapping = TextWrapping.Wrap; say.TextAlignment = TextAlignment.Center; lyricLines.Children.Add(say);
                if (!Settings.Lyrics) { var b = Kit.Pill("Turn on lyrics", () => { Settings.Set("music.lyrics", true); lyricsShown = null; }); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 12, 0, 0); lyricLines.Children.Add(b); }
                return;
            }
            foreach (var l in lines)
                lyricLines.Children.Add(new TextBlock { Text = l.Item2.Length > 0 ? l.Item2 : "\u266A", FontSize = 17, FontWeight = FontWeights.SemiBold, FontFamily = UI.Font, Foreground = fg, Opacity = .35, TextWrapping = TextWrapping.Wrap, MaxWidth = 330, HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 13), RenderTransform = new ScaleTransform(1, 1), RenderTransformOrigin = new Point(0, .5) });
            lyricLines.UpdateLayout();
        }
        if (lines.Count == 0) return;
        int i = -1; while (i + 1 < lines.Count && lines[i + 1].Item1 <= pos) i++;
        if (i == lyricAt) return;
        if (lyricAt >= 0) LineLook(lyricAt, false);
        lyricAt = i; if (i >= 0) LineLook(i, true);
        double y = 0; for (int k = 0; k < i; k++) y += ((FrameworkElement)lyricLines.Children[k]).ActualHeight + 13;
        lyricMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Drawer * .34 - y, TimeSpan.FromMilliseconds(620)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
    void LineLook(int i, bool on)
    {
        var el = (TextBlock)lyricLines.Children[i]; el.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : .35, TimeSpan.FromMilliseconds(300)));
        var a = new DoubleAnimation(on ? 1.08 : 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        el.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, a); el.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    // ---- timer ----
    readonly TextBlock tBig = UI.Text("", 34, UI.White, FontWeights.Light), tSay = UI.Text("", 12.5, UI.Grey, FontWeights.Normal);
    readonly StackPanel tRun = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly WrapPanel tStart = new WrapPanel { Width = 246, VerticalAlignment = VerticalAlignment.Center };
    TextBlock tPause;
    FrameworkElement TimerPage()
    {
        var d = new DockPanel { Margin = new Thickness(26, 4, 18, 0), Height = 80 };
        var pause = UI.IconButton("\uE769", 16, () => { if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); }, "Pause / resume"); tPause = (TextBlock)((Grid)pause.Child).Children[0];
        tRun.Children.Add(pause); tRun.Children.Add(UI.IconButton("\uE893", 16, FocusTimer.Skip, "Skip to the next part")); tRun.Children.Add(UI.IconButton("\uE71A", 16, FocusTimer.Reset, "Stop"));
        tStart.Children.Add(Kit.Pill("Focus", FocusTimer.StartPomodoro));
        foreach (int m in new[] { 5, 10, 30, 60 }) { int min = m; tStart.Children.Add(Kit.Pill(min + " min", () => FocusTimer.StartTimer(min))); }
        tStart.Children.Add(Kit.Pill("Stopwatch", FocusTimer.StartStopwatch));
        var right = new Grid(); right.Children.Add(tRun); right.Children.Add(tStart); DockPanel.SetDock(right, Dock.Right); d.Children.Add(right);
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(tBig); left.Children.Add(tSay); d.Children.Add(left);
        FocusTimer.Changed += () => { if (expanded && Mini && tab == Tab.Timer) PaintTimer(); };
        return d;
    }
    void PaintTimer()
    {
        bool on = FocusTimer.Active;
        tBig.Text = on ? FocusTimer.Label() : "0:00"; tSay.Text = on ? FocusTimer.Phase + (FocusTimer.Running ? "" : ", paused") : "Pick one"; tPause.Text = FocusTimer.Running ? "\uE769" : "\uE768";
        Show(tRun, on); Show(tStart, !on);
    }

    // ---- quick controls ----
    UpBar qVol, qLight; readonly Border[] qTile = new Border[3]; readonly TextBlock[] qState = new TextBlock[3]; Radio wifi, blue; DateTime lightAt;
    FrameworkElement QuickPage()
    {
        var d = new DockPanel { Margin = new Thickness(20, 6, 20, 0), Height = 112 };
        qVol = new UpBar("\uE767") { Margin = new Thickness(0, 0, 10, 0), ToolTip = "Volume" }; qLight = new UpBar("\uE706") { Margin = new Thickness(0, 0, 14, 0), ToolTip = "Brightness" };
        qVol.Changed += v => Audio.Volume = v;
        qLight.Changed += v => { if (DateTime.Now - lightAt < TimeSpan.FromMilliseconds(60)) return; lightAt = DateTime.Now; Light(v); }; qLight.Settled += Light;
        DockPanel.SetDock(qVol, Dock.Left); DockPanel.SetDock(qLight, Dock.Left); d.Children.Add(qVol); d.Children.Add(qLight);
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition());
        string[] names = { "Wi-Fi", "Bluetooth", "Phone sharing" };
        Action[] act = { () => Flip(true), () => Flip(false), () => { bool on = !Phone.On; Settings.Set("phone.on", on); if (on) Choose(Tab.Phone); else SyncQuick(); } };
        for (int i = 0; i < 3; i++)
        {
            int n = i; var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 10, 0) };
            p.Children.Add(UI.Text(names[i], 13.5, UI.White, FontWeights.SemiBold)); qState[i] = UI.Text("", 11.5, UI.White, FontWeights.Normal); qState[i].Opacity = .7; p.Children.Add(qState[i]);
            qTile[i] = new Border { Child = p, CornerRadius = new CornerRadius(17), Margin = new Thickness(i == 1 ? 8 : 0, i == 2 ? 8 : 0, 0, 0), Cursor = Cursors.Hand, Background = UI.Tile };
            qTile[i].MouseLeftButtonUp += (s, e) => { e.Handled = true; act[n](); };
            if (i == 1) Grid.SetColumn(qTile[i], 1);
            if (i == 2) { Grid.SetRow(qTile[i], 1); Grid.SetColumnSpan(qTile[i], 2); }
            g.Children.Add(qTile[i]);
        }
        d.Children.Add(g); return d;
    }
    static void Light(double v) { System.Threading.Tasks.Task.Run(() => Brightness.Set((int)Math.Round(v * 100))); }
    async void Flip(bool isWifi)
    {
        try { var r = isWifi ? wifi : blue; if (r == null) return; await Radios.Set(r, r.State != RadioState.On); SyncQuick(); }
        catch (Exception e) { App.Log("quick controls: " + e.Message); }
    }
    async void SyncQuick()
    {
        try
        {
            qVol.Fill(Audio.Muted ? 0 : Audio.Volume); Tile(2, Phone.On, !Phone.On ? "Off" : Phone.Connected ? "Phone connected" : "Ready");
            int b = await System.Threading.Tasks.Task.Run(() => Brightness.Get()); Show(qLight, b >= 0); if (b >= 0) qLight.Fill(b / 100.0);
            if (wifi == null) wifi = await Radios.Find(RadioKind.WiFi);
            if (blue == null) blue = await Radios.Find(RadioKind.Bluetooth);
            bool w = wifi != null && wifi.State == RadioState.On, bt = blue != null && blue.State == RadioState.On;
            Tile(0, w, w ? "On" : "Off"); Tile(1, bt, bt ? "On" : "Off");
        }
        catch (Exception e) { App.Log("quick controls: " + e.Message); }
    }
    void Tile(int i, bool on, string say)
    {
        qTile[i].Background = on ? UI.Accent : tileB; qState[i].Text = say;
        foreach (TextBlock t in ((StackPanel)qTile[i].Child).Children) t.Foreground = !on ? fg : Skin.Light(Theme.Accent) > 140 ? UI.B(0xFF111111) : UI.White;
    }

    // ---- notification history: this session only, nothing is written to disk ----
    static readonly List<Tuple<Notify.Item, DateTime>> history = new List<Tuple<Notify.Item, DateTime>>();
    readonly StackPanel noteList = new StackPanel();
    void Remember(Notify.Item it)
    {
        history.Insert(0, Tuple.Create(it, DateTime.Now)); if (history.Count > 30) history.RemoveAt(30);
        if (expanded && Mini && tab == Tab.Notes) { PaintNotes(); Layout(); }
    }
    FrameworkElement NotesPage() { return new ScrollViewer { Content = noteList, Margin = new Thickness(14, 4, 14, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, MaxHeight = 4 * 42 + 30 }; }
    internal static string Ago(TimeSpan t) { return t.TotalMinutes < 1 ? "now" : t.TotalHours < 1 ? (int)t.TotalMinutes + "m" : t.TotalDays < 1 ? (int)t.TotalHours + "h" : (int)t.TotalDays + "d"; }
    static string OwnGlyph(string id)
    {
        return id == WaterNudge ? "\uEB42" : id == "germu.meet" ? "\uE787" : id == "germu.download" ? "\uE896" : id == "germu.gear" ? "\uEBA1" : id == "germu.buds" ? "\uE7F6" : id == "germu.phone" || id == "germu.phone.on" ? "\uE8EA" : id == "germu.day" ? "\uE787" : id == "germu.air" ? "\uE706" : id == "germu.site" ? "\uE7B3" : id == "germu.class" ? "\uE7BE" : id == "germu.event" ? "\uE787" : id == "germu.habit" ? "\uE73E" : id == "germu.morning" ? "\uE706" : id == "germu.battery" ? "\uE83F" : id == "germu.rename" ? "\uE8AC" : id == "germu.cards" ? "\uE7BE" : "\uEA8F";
    }
    void PaintNotes()
    {
        noteList.Children.Clear();
        if (history.Count == 0) { var none = UI.Text("No notifications yet", 13, fg2, FontWeights.Normal); none.HorizontalAlignment = HorizontalAlignment.Center; none.Margin = new Thickness(0, 12, 0, 0); noteList.Children.Add(none); return; }
        foreach (var h in history)
        {
            var it = h.Item1; var row = new DockPanel { Height = 38, Margin = new Thickness(8, 0, 8, 0) };
            var icon = string.IsNullOrEmpty(it.AppId) || it.AppId.StartsWith("germu.") ? null : ShellIcon.Get(AppId.Key(it.AppId), 60);
            var ic = icon != null ? (FrameworkElement)new Image { Source = icon, Width = 26, Height = 26 } : new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = UI.Tile, Child = UI.Glyph(OwnGlyph(it.AppId), 12, UI.Accent) };
            DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
            var ago = UI.Text(Ago(DateTime.Now - h.Item2), 11.5, fg2, FontWeights.Normal); DockPanel.SetDock(ago, Dock.Right); row.Children.Add(ago);
            var txt = new StackPanel { Margin = new Thickness(11, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(UI.Text(it.Title, 12.5, fg, FontWeights.SemiBold)); if (it.Body.Length > 0) txt.Children.Add(UI.Text(it.Body, 11.5, fg2, FontWeights.Normal));
            row.Children.Add(txt);
            var b = UI.Clickable(row, 12, () => { Notify.Open(it); Expand(false); }, null); b.Margin = new Thickness(0, 0, 0, 4); noteList.Children.Add(b);
        }
        var clear = UI.Clickable(UI.Text("Clear all", 12, fg2, FontWeights.SemiBold), 10, () => { history.Clear(); PaintNotes(); Layout(); }, null);
        clear.HorizontalAlignment = HorizontalAlignment.Center; clear.Padding = new Thickness(12, 3, 12, 4); noteList.Children.Add(clear);
    }

    // ---- call: an app has been using the microphone for a few seconds ----
    DateTime micSince = DateTime.MaxValue;
    bool InCall { get { return micSince != DateTime.MaxValue && Settings.Bool("call.on", true) && DateTime.Now - micSince > TimeSpan.FromSeconds(3); } }
    readonly TextBlock cTime = UI.Text("", 24, UI.White, FontWeights.SemiBold), cSay = UI.Text("", 12.5, UI.Grey, FontWeights.Normal), cMute = UI.Glyph("\uE720", 21, UI.White); Border cButton;
    FrameworkElement CallPage()
    {
        cButton = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(29), Child = cMute, Background = UI.Tile, Cursor = Cursors.Hand, ToolTip = "Turn your microphone off or on, for every app" };
        cButton.MouseLeftButtonUp += (s, e) => { e.Handled = true; Mic.Toggle(); PaintCall(); };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(26, 6, 20, 0) }; row.Children.Add(cButton);
        var t = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(cTime); cSay.TextWrapping = TextWrapping.Wrap; cSay.MaxWidth = 200; t.Children.Add(cSay); row.Children.Add(t); return row;
    }
    void PaintCall()
    {
        bool m = Mic.Muted, on = InCall;
        cMute.Text = m ? "\uF781" : "\uE720"; cButton.Background = m ? UI.B(0xFFE5484D) : tileB;
        cTime.Text = on ? Fmt(DateTime.Now - micSince) : "No call"; cSay.Text = m ? "Microphone off" : on ? "Microphone on" : "Counts when an app uses the microphone";
    }

    // ---- phone ----
    readonly Border qr = new Border { Width = 136, Height = 136, Background = Brushes.White, CornerRadius = new CornerRadius(16), Padding = new Thickness(3) };
    readonly TextBlock pHead = UI.Text("", 16.5, UI.White, FontWeights.SemiBold), pSay = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); Border pOn; readonly StackPanel pList = new StackPanel { Margin = new Thickness(0, 4, 0, 8) }; string pHad = "";
    FrameworkElement PhonePage()
    {
        var d = new DockPanel { Margin = new Thickness(22, 8, 20, 0) }; DockPanel.SetDock(qr, Dock.Left); d.Children.Add(qr);
        pHead.TextWrapping = pSay.TextWrapping = TextWrapping.Wrap; pSay.Margin = new Thickness(0, 6, 0, 10);
        pOn = Kit.Pill("Turn on", () => { Settings.Set("phone.on", true); PaintPhone(); });
        var b = new WrapPanel(); b.Children.Add(pOn); b.Children.Add(Kit.Pill("Phone settings", () => { Expand(false); ConfigWindow.OpenPage("Phone sharing"); }));
        var t = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(pHead); t.Children.Add(pSay); t.Children.Add(pList); t.Children.Add(b); d.Children.Add(t);
        pDog.RenderTransform = pHop; pDog.MouseLeftButtonUp += (s, e) => { patted = DateTime.Now; PaintDog(); };
        return new Grid { Children = { d, pDog } };
    }
    // Germu looks over the edge: asleep while sharing is off, curious while she waits, pleased when a phone is there, and a treat when something lands.
    readonly Image pDog = new Image { Width = 74, Height = 61, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 16, -3), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Germu" }; readonly TranslateTransform pHop = new TranslateTransform(); Mood pMood; DateTime patted;
    void PaintDog()
    {
        if (!Show(pDog, Settings.MascotOn) && !Settings.MascotOn) return; var now = DateTime.Now; bool here = Phone.Connected;
        var m = now - patted < TimeSpan.FromSeconds(3) ? Mood.Love : now - PhoneFx.Landed < TimeSpan.FromSeconds(12) ? Mood.Treat : !Phone.On ? Mood.Sleep : now.Second % 5 == 0 ? Mood.Blink : here ? now.Second % 20 < 12 ? Mood.Happy : Mood.Love : now.Second % 16 < 6 ? Mood.Tilt : Mood.Idle;
        pDog.Source = Mascot.Get(m, m == Mood.Idle ? -2 : 0); bool glad = m != pMood && (m == Mood.Treat || m == Mood.Love || m == Mood.Happy && pMood == Mood.Tilt); pMood = m;   // looking at the code
        if (glad && Motions.Full) pHop.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimationUsingKeyFrames { KeyFrames = { new SplineDoubleKeyFrame(-13, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))), new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(270))), new SplineDoubleKeyFrame(-7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380))), new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(500))) } });
    }
    void PaintPhone()
    {
        if (!Mini || !expanded || tab != Tab.Phone) return;
        bool ready = Phone.Url.Length > 0; Show(qr, ready); Show(pOn, !Phone.On); if (ready) Code(qr);
        pHead.Text = !Phone.On ? "Phone sharing is off" : !ready ? "Not ready" : Phone.Connected ? "Phone connected" : "Scan with your phone";
        pSay.Text = !Phone.On ? "Send photos and files from an iPhone or Android over your own Wi-Fi." : !ready ? Phone.Problem : "On the same Wi-Fi. Files land in Downloads, From phone.";
        int n = Phone.Devices.Length; Show(pList, n > 0); Show(pSay, n == 0); if (n > 0) pHead.Text = n == 1 ? "Phone connected" : n + " phones connected";
        string now = PhoneKey(); if (now != pHad) { pHad = now; PhoneRows(pList, 4); }
        PaintDog();
    }
    // One row per phone, used by both styles: its name, whether its page is open right now, and Disconnect.
    const int MostPhones = 2;   // that fit; the settings window lists them all
    static string PhoneKey() { return string.Join("|", Phone.Devices.Select(d => d.Pass + d.Here)); }
    static void PhoneRows(StackPanel to, double gap)
    {
        to.Children.Clear();
        foreach (var d in Phone.Devices.Take(MostPhones))
        {
            var who = d; var row = new DockPanel();
            var bye = UI.IconButton("\uE711", 10.5, () => Phone.Disconnect(who), "Disconnect. It has to scan the new code to connect again."); DockPanel.SetDock(bye, Dock.Right); row.Children.Add(bye);
            var g = UI.Glyph("\uE8EA", 14, d.Here ? UI.Accent : UI.Grey); g.Margin = new Thickness(0, 0, 8, 0); g.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(g, Dock.Left); row.Children.Add(g);
            var t = UI.Text(d.Name + (d.Here ? "" : " \u00B7 asleep"), 12.5, UI.White, FontWeights.SemiBold); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; row.Children.Add(t);
            to.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4, 4, 4), Margin = new Thickness(0, gap, 0, 0), Height = 36, Child = row });
        }
    }
    // the phone page's address as a code (also used by the settings window)
    internal static void Code(Border box)
    {
        if (Equals(box.Tag, Phone.Url)) return; box.Tag = Phone.Url;
        var i = new Image { Source = Qr.Picture(Phone.Url) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.NearestNeighbor); box.Child = i;
    }

    static FrameworkElement MorePage() { var t = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(18, 8, 18, 0) }; Modules(t); return t; }

    // ---- once a second, from Extras ----
    void MiniSecond(DateTime now)
    {
        if (!Privacy.Mic) micSince = DateTime.MaxValue; else if (micSince == DateTime.MaxValue) micSince = now;
        bool call = InCall;
        if (call) { string t = Fmt(now - micSince); bool longer = t.Length != callTime.Text.Length; callTime.Text = t; if (now.Second % 2 == 0) callGlyph.Text = Mic.Muted ? "\uF781" : "\uE720"; if (longer) Layout(); }
        if (call != (callBox.Visibility == Visibility.Visible)) Layout();
        if (expanded && tab == Tab.Call) PaintCall(); if (expanded && tab == Tab.Phone) PaintDog();
        bool play = Settings.Bool("game.strip", true) && Game.InFront(); if (play != game) { game = play; if (!game) Fps.Stop(); Layout(); }
        if (!game) return;
        if (now.Second % 2 == 0) { string f = Fps.Of(Game.Pid); Show(fpsBox, f.Length > 0); stat[4].Text = f; }
        if (now.Second % 2 == 0) Game.Sample(s => { for (int i = 0; i < 3; i++) if (stat[i].Text != s[i]) stat[i].Text = s[i]; });
        stat[3].Text = time.Text;
    }
}

// A round bar that fills upwards; drag or scroll it. It fills from empty each time it appears.
class UpBar : Border
{
    readonly Border fill = new Border { Background = Brushes.White, VerticalAlignment = VerticalAlignment.Bottom };
    double v; public event Action<double> Changed, Settled;
    public UpBar(string glyph)
    {
        Width = 44; Background = UI.Tile; CornerRadius = new CornerRadius(22); Cursor = Cursors.Hand;
        var g = new Grid(); g.Children.Add(fill); var i = UI.Glyph(glyph, 15, UI.B(0xFF8A8A92)); i.VerticalAlignment = VerticalAlignment.Bottom; i.Margin = new Thickness(0, 0, 0, 13); g.Children.Add(i); Child = g;
        SizeChanged += (s, e) => { g.Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 22, 22); Lay(0); };
        MouseLeftButtonDown += (s, e) => { CaptureMouse(); From(e); };
        MouseMove += (s, e) => { if (IsMouseCaptured) From(e); };
        MouseLeftButtonUp += (s, e) => { e.Handled = true; if (!IsMouseCaptured) return; ReleaseMouseCapture(); if (Settled != null) Settled(v); };
        MouseWheel += (s, e) => { v = Math.Max(0, Math.Min(1, v + e.Delta / 2400.0)); Lay(90); if (Changed != null) Changed(v); if (Settled != null) Settled(v); e.Handled = true; };
    }
    void From(MouseEventArgs e) { v = Math.Max(0, Math.Min(1, 1 - e.GetPosition(this).Y / Math.Max(1, ActualHeight))); Lay(0); if (Changed != null) Changed(v); }
    public void Fill(double to) { if (IsMouseCaptured) return; v = Math.Max(0, Math.Min(1, to)); fill.BeginAnimation(HeightProperty, null); fill.Height = 0; Lay(460); }
    void Lay(int ms) { double h = Math.Max(0, ActualHeight * v); if (ms == 0) { fill.BeginAnimation(HeightProperty, null); fill.Height = h; } else UI.Animate(fill, HeightProperty, h, ms); }
}

// Is a game filling the screen, and how hard is the PC working? The frame rate is in Fps.cs.
static class Game
{
    [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct MEM { public uint size, load; public ulong total, free, c, d, e, f, g; }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    static readonly string[] Folders = { @"\steamapps\common\", @"\epic games\", @"\riot games\", @"\ea games\", @"\xboxgames\", @"\gog games\", @"\ubisoft game launcher\games\", @"\battle.net\", @"\games\" };
    static IntPtr last; static bool lastIs;
    public static int Pid { get { uint p; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out p); return (int)p; } }

    public static bool InFront()
    {
        if (!Native.ForegroundIsFullscreen()) { last = IntPtr.Zero; return false; }
        int st; if (SHQueryUserNotificationState(out st) == 0 && st == 3) return true;   // a game that took the whole screen for itself
        var h = Native.GetForegroundWindow(); if (h == last) return lastIs;
        uint pid; Native.GetWindowThreadProcessId(h, out pid); last = h; return lastIs = IsGame(Native.ProcessPath(pid));
    }
    internal static bool IsGame(string path) { path = (path ?? "").ToLowerInvariant(); return Folders.Any(f => path.Contains(f)); }

    static long idle0, all0; static bool busy;
    public static void Sample(Action<string[]> show)
    {
        if (busy) return; busy = true;
        System.Threading.Tasks.Task.Run(() =>
        {
            long i, k, u; GetSystemTimes(out i, out k, out u); long all = k + u;
            double cpu = all0 == 0 || all == all0 ? 0 : 100.0 * (1 - (i - idle0) / (double)(all - all0)); idle0 = i; all0 = all;
            var m = new MEM(); m.size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEM)); GlobalMemoryStatusEx(ref m);
            return new[] { Math.Round(cpu) + "%", Gpu(), ((m.total - m.free) / 1073741824.0).ToString("0.0") + " GB", m.load + "%" };
        }).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { busy = false; if (t.Exception == null) show(t.Result); else App.Log("game strip: " + t.Exception.InnerException.Message); })));
    }
    static Dictionary<string, System.Diagnostics.CounterSample> before = new Dictionary<string, System.Diagnostics.CounterSample>();
    static string Gpu()
    {
        try
        {
            var data = new System.Diagnostics.PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];
            var now = new Dictionary<string, System.Diagnostics.CounterSample>(); double sum = 0;
            foreach (System.Diagnostics.InstanceData d in data.Values)
            {
                if (!d.InstanceName.EndsWith("engtype_3d", StringComparison.OrdinalIgnoreCase)) continue;
                now[d.InstanceName] = d.Sample; System.Diagnostics.CounterSample b;
                if (before.TryGetValue(d.InstanceName, out b)) sum += System.Diagnostics.CounterSample.Calculate(b, d.Sample);
            }
            before = now; return Math.Round(Math.Min(100, sum)) + "%";
        }
        catch (Exception) { return "\u2013"; }
    }
}
