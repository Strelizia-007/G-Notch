using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// The song's lines on a tape that runs past the beat (the needle). A shift nudges the tape: it leans, swings past its new place and goes on running with the song.
class LyricsTape : Grid
{
    const double P = 74; readonly double w, h; readonly SpringRun run; readonly Canvas tape = new Canvas(); readonly TranslateTransform move = new TranslateTransform(); readonly SkewTransform lean = new SkewTransform(); readonly ScaleTransform press = new ScaleTransform(1, 1); readonly RotateTransform bend = new RotateTransform();
    readonly List<Tuple<double, double, Border>> blocks = new List<Tuple<double, double, Border>>(); object shown; double origin, x, v, t = 9; internal Func<double> Now = () => Media.LivePosition().TotalSeconds;
    public LyricsTape(double w, double h)
    {
        this.w = w; this.h = h; Width = w; Height = h; IsHitTestVisible = false; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); x = Lyrics.Shift;
        tape.RenderTransform = new TransformGroup { Children = { lean, press, move } }; lean.CenterY = press.CenterY = h;
        var g = new GradientStopCollection { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, .14), new GradientStop(Colors.Black, .86), new GradientStop(Colors.Transparent, 1) };
        Children.Add(new Canvas { ClipToBounds = true, OpacityMask = Mat.F(new LinearGradientBrush(g, new Point(0, 0), new Point(w, 0)) { MappingMode = BrushMappingMode.Absolute }), Children = { tape } });
        Children.Add(new Grid { Width = 7, Height = h, HorizontalAlignment = HorizontalAlignment.Center, RenderTransformOrigin = new Point(.5, 1), RenderTransform = bend, Children = {
            new Rectangle { Width = 1.4, Fill = UI.Accent, Opacity = .3 }, new Path { Data = Geometry.Parse("M0 0 H7 L3.5 5 Z"), Fill = UI.Accent }, new Rectangle { Width = 1.8, Height = 12, VerticalAlignment = VerticalAlignment.Bottom, Fill = UI.Accent } } });   // thin where it crosses the words
        Build(); Pose();
    }
    public void Go() { if (shown != Lyrics.Raw || Math.Abs(Now() - origin) > 6) { Build(); } t = 0; if (!Motions.Full) { x = Lyrics.Shift; v = 0; t = 9; Pose(); return; } run.Go(); }
    void Build()
    {
        shown = Lyrics.Raw; origin = Now(); tape.Children.Clear(); blocks.Clear(); var l = Lyrics.Raw; double from = origin - 14, to = origin + 20, high = h - 13;
        var ticks = new StreamGeometry(); using (var c = ticks.Open()) for (int i = (int)Math.Floor(from * 4); i < to * 4; i++) { double at = (i / 4.0 - origin) * P; c.BeginFigure(new Point(at, h), false, false); c.LineTo(new Point(at, h - (i % 4 == 0 ? 8 : 4)), true, false); } ticks.Freeze();
        tape.Children.Add(new Path { Data = ticks, Stroke = UI.Grey, StrokeThickness = 1, Opacity = .6 });
        for (int i = 0; i < l.Count; i++)
        {
            double a = l[i].Item1.TotalSeconds, b = i + 1 < l.Count ? l[i + 1].Item1.TotalSeconds : a + 5; if (b < from || a > to || b - a < .1) continue; double wide = Math.Max(4, (b - a) * P - 4);
            var text = UI.Text(l[i].Item2.Length > 0 ? l[i].Item2 : "\u266A", 12, UI.White, FontWeights.SemiBold); text.Margin = new Thickness(9, 0, 9, 1); text.VerticalAlignment = VerticalAlignment.Center; text.TextTrimming = TextTrimming.CharacterEllipsis;
            var lit = new Border { CornerRadius = new CornerRadius(8), Background = UI.AccentSoft, BorderBrush = UI.Accent, BorderThickness = new Thickness(1), Opacity = 0 };
            var block = new Grid { Width = wide, Height = high, Children = { new Border { CornerRadius = new CornerRadius(8), Background = UI.Tile, BorderBrush = Rim, BorderThickness = new Thickness(1) }, lit, text } }; Canvas.SetLeft(block, (a - origin) * P); tape.Children.Add(block); blocks.Add(Tuple.Create(a, b, lit));
        }
    }
    static readonly Brush Rim = Mat.Down(Color.FromArgb(0x5C, 255, 255, 255), Color.FromArgb(0x0C, 255, 255, 255));
    internal bool Step(double dt)
    {
        t += dt; Notch.Step(ref x, ref v, Lyrics.Shift, dt, 230, 13); bool still = Math.Abs(x - Lyrics.Shift) < .002 && Math.Abs(v) < .01; if (still) { x = Lyrics.Shift; v = 0; }
        Pose(); return !still || Media.Playing && t < 2.2;
    }
    void Pose()
    {
        double at = Now() - x; move.X = w / 2 - (at - origin) * P; lean.AngleX = Math.Max(-14, Math.Min(14, -v * 5)); press.ScaleY = 1 - Math.Min(.12, Math.Abs(v) * .04); bend.Angle = Math.Max(-9, Math.Min(9, v * 3));
        foreach (var b in blocks) b.Item3.Opacity = Mat.In(Math.Min(at - b.Item1, b.Item2 - at) / .08 + .5);
    }

    // The number beside it: the old one leaves the way the tape goes, the new one follows
    public class Number : Grid
    {
        readonly double size; TextBlock now;
        public Number(double size, double wide, double from) { this.size = size; Width = wide; ClipToBounds = true; now = Make(from); Children.Add(now); }
        TextBlock Make(double shift) { var t = UI.Text(Lyrics.Says(shift), size, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; t.RenderTransform = new TranslateTransform(); return t; }
        public void To(int way)
        {
            string s = Lyrics.Says(Lyrics.Shift); if (now.Text == s) return; if (!Motions.Full) { now.Text = s; return; }
            var old = now; now = Make(Lyrics.Shift); now.Foreground = old.Foreground; Children.Add(now); while (Children.Count > 2) Children.RemoveAt(0);
            var gone = new DoubleAnimation(way * 22, TimeSpan.FromMilliseconds(170)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } }; gone.Completed += (o, e) => Children.Remove(old);
            old.RenderTransform.BeginAnimation(TranslateTransform.XProperty, gone); old.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(150)));
            now.RenderTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-way * 24, 0, TimeSpan.FromMilliseconds(340)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } }); now.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }
    }

    // in the closed notch
    public class Act : OsdAct
    {
        readonly LyricsTape tape = new LyricsTape(372, 42); internal readonly Number num; internal int Way;
        public Act(int way) { Way = way; double from = Lyrics.Shift - .25 * way; tape.x = from; tape.Pose(); num = new Number(13.5, 70, from); Height = 54; IsHitTestVisible = false; Children.Add(new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { tape, num } }); }
        public override double Wide { get { return 476; } }
        public override void Go() { tape.Go(); num.To(Way); }
        public override void Gather() { }
        internal void At(double from, double t, double pos) { tape.Now = () => pos + t; tape.x = from; tape.Build(); tape.Pose(); for (double q = 0; q < t; q += .005) tape.Step(.005); }
    }

    // ---- the player's menu ----
    public static PopMenu Fill(PopMenu m)
    {
        if (!Settings.Lyrics || !Media.HasSession) return m; m.Line();
        if (Lyrics.Raw.Count > 0)
        {
            var tape = new LyricsTape(186, 38) { Margin = new Thickness(0, 4, 0, 4) }; var num = new Number(13, 92, Lyrics.Shift); num.Height = 28;
            Action<int> go = way => { Lyrics.Nudge(way); tape.Go(); num.To(way); };
            m.Add(tape).Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4), Children = { UI.IconButton("\uE738", 14, () => go(-1), "Lyrics earlier"), num, UI.IconButton("\uE710", 14, () => go(1), "Lyrics later") } });
        }
        m.Item("\uE8FD", "Other lyrics", Others);
        if (Lyrics.Off) m.Item("\uE8BD", "Show lyrics for this song", () => Lyrics.Hide(false)); else m.Item("\uE711", "No lyrics for this song", () => Lyrics.Hide(true)); return m.Line();
    }
    static async void Others()
    {
        double k = Scr.K; var at = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(at.X / k, at.Y / k + 8) { Down = true, Width = 320 }.Header("Lyrics for " + Media.Title); var list = new StackPanel(); m.Add(list); Say(list, "Asking lrclib.net\u2026"); string song = Lyrics.Key; App.Open(m);
        List<Lyrics.Song> got = null; try { got = await Lyrics.All(); } catch (Exception e) { App.Log("other lyrics: " + e.GetType().Name); }
        if (!m.IsVisible) return; list.Children.Clear(); if (got == null) Say(list, "lrclib.net didn't answer. Try again in a moment."); else if (got.Count == 0) Say(list, "lrclib.net has nothing for this song."); else Rows(list, got, s => { m.Close(); Lyrics.Take(s, song); });
    }
    static void Say(Panel p, string text) { var t = UI.Text(text, 12.5, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(10, 4, 10, 8); p.Children.Add(t); }
    static void Rows(Panel list, List<Lyrics.Song> got, Action<Lyrics.Song> take)
    {
        int i = 0; foreach (var one in got)
        {
            var s = one; bool timed = s.Lrc.Length > 0; var len = TimeSpan.FromSeconds(s.Length); var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Children = { Right((int)len.TotalMinutes + ":" + len.Seconds.ToString("00"), UI.White), Right(timed ? "Synced" : "Not synced", timed ? (Brush)UI.Accent : UI.Grey) } }; DockPanel.SetDock(side, Dock.Right);
            var top = UI.Text(s.Artist, 13, UI.White, FontWeights.SemiBold); var low = UI.Text(s.Album.Length > 0 ? s.Album : s.Title, 11.5, UI.Grey, FontWeights.Normal); top.TextTrimming = low.TextTrimming = TextTrimming.CharacterEllipsis;
            var row = new DockPanel { Margin = new Thickness(10, 7, 10, 7), Children = { side, new StackPanel { Children = { top, low } } } }; FrameworkElement el = timed ? (FrameworkElement)UI.Clickable(row, 10, () => take(s), "Use these lyrics") : new Border { Child = row, Opacity = .45, ToolTip = "Without times, so it can't follow the song" };
            var go = new TranslateTransform(); var wrap = new Grid { Children = { el }, RenderTransform = go }; list.Children.Add(wrap); if (!Motions.Full || !list.IsVisible) continue; var wait = TimeSpan.FromMilliseconds(35 * i++);
            go.X = -18; go.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(360)) { BeginTime = wait, EasingFunction = new BackEase { Amplitude = .4, EasingMode = EasingMode.EaseOut } }); wrap.Opacity = 0; wrap.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)) { BeginTime = wait });
        }
    }
    static TextBlock Right(string s, Brush b) { var t = UI.Text(s, 11.5, b, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Right; return t; }

    // ---- looks ----
    internal const string Sample = "[00:02.00]Paper boats along the bay\n[00:04.60]We count the lights\n[00:06.40]One for every word you say\n[00:09.80]Two for the nights\n[00:12.00]Hold the line and let it sway\n[00:15.50]Hold it right\n[00:18.00]Paper boats";
    internal static void Try(string what)   // lyrics sample <shift> | later | earlier | other | off | on | (nothing: what is known, without the words)
    {
        var p = what.Split(' '); if (p[0] == "sample") Lyrics.Pretend(string.Join("\n", Enumerable.Range(0, 400).Select(i => string.Format("[{0:00}:{1:00}.00]Made-up line number {2}", i * 3 / 60, i * 3 % 60, i + 1))), p.Length > 1 ? double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : 0);
        else if (p[0] == "later") Lyrics.Nudge(1); else if (p[0] == "earlier") Lyrics.Nudge(-1); else if (p[0] == "other") Others(); else if (p[0] == "off") Lyrics.Hide(true); else if (p[0] == "on") Lyrics.Hide(false);
        App.Log("lyrics: " + Lyrics.Raw.Count + " lines, shift " + Lyrics.Says(Lyrics.Shift) + (Lyrics.Off ? ", hidden" : ""));
    }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        bool had = Media.HasSession, playing = Media.Playing; string title = Media.Title; Media.HasSession = Media.Playing = true; Media.Title = "Paper Boats"; string was = Settings.Get("music.lyrics", "0"); Lyrics.Pretend(Sample, .25);
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; foreach (double at in new[] { 0, .05, .1, .16, .22, .3, .42, .9 }) { var a = new Act(1); a.num.To(1); a.At(0, at, 5.6); all.Children.Add(Polished.Pill(a, a.Wide)); } snap(new Window { Content = all }, 2 * 488, System.IO.Path.Combine(dir, "film-lyrics.png"));
        Settings.Hold("music.lyrics", "1"); snap(Fill(new PopMenu(300, 300) { Down = true }.Header("Playing from Spotify")), 250, System.IO.Path.Combine(dir, "lyrics-menu.png")); Settings.Hold("music.lyrics", was);
        var m = new PopMenu(300, 300) { Down = true, Width = 320 }.Header("Lyrics for Paper Boats"); var list = new StackPanel(); m.Add(list); Rows(list, new List<Lyrics.Song> { new Lyrics.Song { Artist = "The Tides", Album = "Harbour", Length = 201, Lrc = "x" }, new Lyrics.Song { Artist = "The Tides", Album = "Harbour (Deluxe Anniversary Edition)", Length = 214, Lrc = "x" }, new Lyrics.Song { Artist = "Mara", Title = "Paper Boats", Length = 188 } }, s => { }); snap(m, 320, System.IO.Path.Combine(dir, "lyrics-other.png"));
        Media.HasSession = had; Media.Playing = playing; Media.Title = title;
    }
}

partial class Notch
{
    LyricsTape.Act tapeAct; int wheel; readonly TranslateTransform lyricKick = new TranslateTransform(); double kick, kickV; SpringRun kickRun; LyricsTape.Number kickSays; Border kickBox;
    static bool Ctrl { get { return (Keyboard.Modifiers & ModifierKeys.Control) != 0; } }
    bool TapeHeld { get { return Ctrl && Media.Playing && Lyrics.Raw.Count > 0; } }   // Ctrl on the closed notch means its lyrics: it doesn't open
    bool LyricsOpen { get { return expanded && (Mini ? tab == Tab.Music && drawer : lyric.IsVisible); } }
    void HearLyrics()
    {
        Lyrics.Nudged += LyricsNudged; Closed += (s, e) => Lyrics.Nudged -= LyricsNudged; kickRun = new SpringRun(dt => { Step(ref kick, ref kickV, 0, dt, 230, 13); bool still = Math.Abs(kick) < .1 && Math.Abs(kickV) < 1; if (still) kick = kickV = 0; lyricKick.Y = kick; return !still; });
        pill.PreviewMouseWheel += (s, e) =>
        {
            if (!Ctrl || Lyrics.Raw.Count == 0 || !(expanded ? LyricsOpen : Media.Playing)) return; e.Handled = true; openTimer.Stop();
            if (Math.Sign(wheel) != Math.Sign(e.Delta)) wheel = 0; wheel += e.Delta; int n = wheel / 120; wheel -= n * 120; if (n != 0) Lyrics.Nudge(Math.Sign(n));
        };
    }
    void LyricsNudged(int way)
    {
        if (!expanded) { if (tapeAct == null || live != tapeAct) tapeAct = new LyricsTape.Act(way); tapeAct.Way = way; ShowAct(tapeAct, 1900); return; }
        if (!LyricsOpen || !Mini || kickBox == null) return; kickBox.BeginAnimation(OpacityProperty, null); kickSays.To(way); kick += way * 16; kickRun.Go();   // the lines of the drawer give way and spring back
        var a = new DoubleAnimationUsingKeyFrames(); a.KeyFrames.Add(new EasingDoubleKeyFrame(1, TimeSpan.FromMilliseconds(120))); a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(1500))); a.KeyFrames.Add(new EasingDoubleKeyFrame(0, TimeSpan.FromMilliseconds(1700))); kickBox.BeginAnimation(OpacityProperty, a);
    }
    void LyricKick(Canvas on)
    {
        kickSays = new LyricsTape.Number(12.5, 74, 0) { Height = 24 }; kickBox = new Border { Child = kickSays, Background = UI.Tile, CornerRadius = new CornerRadius(12), Opacity = 0, IsHitTestVisible = false }; Canvas.SetRight(kickBox, 2); Canvas.SetTop(kickBox, 22); on.Children.Add(kickBox);
        lyricLines.RenderTransform = new TransformGroup { Children = { lyricMove, lyricKick } };
    }
}
