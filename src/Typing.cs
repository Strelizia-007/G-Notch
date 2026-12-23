using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// How fast you type: common words for 30 seconds or a minute. Only the best result is kept, never what was typed.
class TypingPanel : DropPanel
{
    const string Words_ = "the of and to in is you that it he was for on are as with his they at be this have from or one had by word but not what all were we when your can said there use an each which she do how their if will up other about out many then them these so some her would make like him into time has look two more write go see number no way could people my than first water been call who oil its now find long down day did get come made may part over new sound take only little work know place year live me back give most very after thing our just name good sentence man think say great where help through much before line right too mean old any same tell boy follow came want show also around form three small set put end does another well large must big even such because turn here why ask went men read need land different home us move try kind hand picture again change off play spell air away animal house point page letter mother answer found study still learn should world high every near add food between own below country plant last school father keep tree never start city earth eye light thought head under story saw left few while along might close something seem next hard open example begin life always those both paper together got group often run";
    readonly WrapPanel text = new WrapPanel { Width = 560 }; readonly TranslateTransform roll = new TranslateTransform(); readonly List<TextBlock> words = new List<TextBlock>(); readonly TextBlock clock = UI.Text("", 26, UI.White, FontWeights.Light), says = UI.Text("", 13, UI.Grey, FontWeights.Normal), big = UI.Text("", 54, UI.White, FontWeights.Light); readonly StackPanel done = new StackPanel { Visibility = Visibility.Collapsed }; readonly Border caret = new Border { Width = 2.5, Height = 24, CornerRadius = new CornerRadius(1.2), Background = UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; readonly TranslateTransform at = new TranslateTransform(); readonly SpringRun run; double x, y, vx, vy, tx, ty; readonly Grid stage = new Grid { Height = 114, ClipToBounds = true }; readonly WrapPanel ways = new WrapPanel();
    string[] want; readonly List<string> typed = new List<string>(); int secs; DateTime began; readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; bool over; readonly List<double> pace = new List<double>(); int good, all;
    public TypingPanel() : base(620)
    {
        Title = "Typing test"; secs = (int)Settings.Num("typing.secs", 30) == 60 ? 60 : 30; Body.Children.Add(Kit.Title("Typing test")); var head = new DockPanel { Margin = new Thickness(2, 0, 2, 10) }; DockPanel.SetDock(ways, Dock.Right); head.Children.Add(ways); head.Children.Add(clock); Body.Children.Add(head); foreach (int s in new[] { 30, 60 }) { int n = s; ways.Children.Add(Kit.Pill(n + " s", () => { secs = n; Settings.Set("typing.secs", n); New(); })); } ways.Children.Add(Kit.Pill("New words", New));
        text.RenderTransform = roll; caret.RenderTransform = at; stage.Children.Add(text); stage.Children.Add(caret); text.VerticalAlignment = VerticalAlignment.Top; Body.Children.Add(stage); big.HorizontalAlignment = HorizontalAlignment.Center; done.Children.Add(big); Body.Children.Add(done); says.HorizontalAlignment = HorizontalAlignment.Center; says.Margin = new Thickness(0, 10, 0, 0); says.TextAlignment = TextAlignment.Center; Body.Children.Add(says);
        run = new SpringRun(dt => { vx += ((tx - x) * 900 - vx * Motions.Brake(900, 48)) * dt; vy += ((ty - y) * 500 - vy * Motions.Brake(500, 38)) * dt; x += vx * dt; y += vy * dt; bool more = Math.Abs(tx - x) + Math.Abs(ty - y) > .2 || Math.Abs(vx) + Math.Abs(vy) > 4; if (!more) { x = tx; y = ty; } at.X = x; at.Y = y; return more; }); tick.Tick += (s, e) => Look(); Closed += (s, e) => { tick.Stop(); run.Stop(); }; Focusable = true; Loaded += (s, e) => { Focus(); Move(); };
        PreviewTextInput += (s, e) => { foreach (char c in e.Text) if (!char.IsControl(c)) Hit(c); e.Handled = true; }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Back) { Back((Keyboard.Modifiers & ModifierKeys.Control) != 0); e.Handled = true; } else if (e.Key == Key.Space) { Hit(' '); e.Handled = true; } else if (e.Key == Key.Tab || e.Key == Key.Enter && over) { New(); e.Handled = true; } }; New();
    }
    static int Best(int secs) { return (int)Settings.Num("typing.best" + secs, 0); }
    void New()
    {
        over = false; began = DateTime.MinValue; typed.Clear(); typed.Add(""); pace.Clear(); good = all = 0; tick.Stop(); var pool = Words_.Split(' '); want = Enumerable.Range(0, 200).Select(i => pool[Quick.Any(pool.Length)]).ToArray(); for (int i = 1; i < want.Length; i++) if (want[i] == want[i - 1]) want[i] = pool[(Array.IndexOf(pool, want[i]) + 7) % pool.Length];
        text.Children.Clear(); words.Clear(); foreach (var w in want) { var t = new TextBlock { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 20, Foreground = UI.Grey, Margin = new Thickness(0, 0, 12, 0), Height = 38 }; foreach (char c in w) t.Inlines.Add(new System.Windows.Documents.Run(c.ToString())); words.Add(t); text.Children.Add(t); } roll.BeginAnimation(TranslateTransform.YProperty, null); roll.Y = 0; clock.Text = secs + ""; stage.Visibility = Visibility.Visible; done.Visibility = Visibility.Collapsed; int b = Best(secs); says.Text = "Just start to type. Tab gives new words." + (b > 0 ? " Your best is " + b + " words a minute." : "");
        for (int i = 0; i < 2; i++) { var p = (Border)ways.Children[i]; bool me = i == 0 == (secs == 30); p.Background = me ? (Brush)UI.Accent : UI.Tile; ((TextBlock)p.Child).Foreground = me ? UI.OnAccent : UI.White; } if (IsLoaded) { UpdateLayout(); Move(); Focus(); }
    }
    void Hit(char c)
    {
        if (over) return; if (began == DateTime.MinValue) { if (c == ' ') return; began = DateTime.UtcNow; tick.Start(); says.Text = ""; } int w = typed.Count - 1; string now = typed[w];
        if (c == ' ') { if (now.Length == 0) return; all++; if (now == want[w]) good++; if (w + 1 >= want.Length) { End(); return; } typed.Add(""); Ink(w, true); } else { if (now.Length >= want[w].Length + 6) return; all++; if (now.Length < want[w].Length && want[w][now.Length] == c) good++; typed[w] = now + c; Ink(w, false); } Move();
    }
    void Back(bool word) { if (over) return; int w = typed.Count - 1; if (typed[w].Length == 0) { if (w == 0 || typed[w - 1] == want[w - 1]) return; typed.RemoveAt(w); w--; } else typed[w] = word ? "" : typed[w].Substring(0, typed[w].Length - 1); Ink(w, false); Move(); }
    static readonly Brush wrong = UI.B(0xFFFF6B6B);
    void Ink(int w, bool closed)
    {
        var t = words[w]; string now = typed[w]; while (t.Inlines.Count > want[w].Length) t.Inlines.Remove(t.Inlines.LastInline); int i = 0; foreach (System.Windows.Documents.Run r in t.Inlines) { r.Foreground = i >= now.Length ? closed ? wrong : UI.Grey : now[i] == want[w][i] ? UI.White : wrong; i++; } for (; i < now.Length; i++) t.Inlines.Add(new System.Windows.Documents.Run(now[i].ToString()) { Foreground = UI.B(0x90FF6B6B) }); t.TextDecorations = closed && now != want[w] ? new TextDecorationCollection { new TextDecoration(TextDecorationLocation.Underline, new Pen(wrong, 1.4), 1, TextDecorationUnit.Pixel, TextDecorationUnit.Pixel) } : null;
    }
    void Move()
    {
        UpdateLayout(); int w = typed.Count - 1; var t = words[w]; var p = t.TranslatePoint(new Point(0, 0), text); double cell = t.Inlines.Count > 0 ? t.ActualWidth / t.Inlines.Count : 11; double line = Math.Round(p.Y / 38); double up = Math.Max(0, line - 1) * 38; if (Math.Abs(roll.Y + up) > .5) { if (Motions.Any) roll.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-up, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); else roll.Y = -up; }
        tx = p.X + cell * typed[w].Length - 1; ty = p.Y - up + 1; if (Motions.Any) run.Go(); else { at.X = x = tx; at.Y = y = ty; }
    }
    // five letters are a word; only words that are right count, with the space after them
    internal static double Speed(IList<string> want, IList<string> typed, double seconds) { int n = 0; for (int i = 0; i < typed.Count; i++) { if (i < typed.Count - 1) { if (typed[i] == want[i]) n += want[i].Length + 1; } else if (want[i].StartsWith(typed[i], StringComparison.Ordinal)) n += typed[i].Length; } return seconds <= 0 ? 0 : n / 5.0 * 60 / seconds; }
    void Look() { double gone = (DateTime.UtcNow - began).TotalSeconds; clock.Text = Math.Max(0, Math.Ceiling(secs - gone)).ToString("0"); if (gone > 1.5) pace.Add(Speed(want, typed, gone)); if (gone >= secs) End(); }
    void End()
    {
        over = true; tick.Stop(); double gone = Math.Min(secs, (DateTime.UtcNow - began).TotalSeconds); int wpm = (int)Math.Round(Speed(want, typed, gone)), was = Best(secs), sure = all == 0 ? 0 : (int)Math.Round(100.0 * good / all); if (wpm > was && sure >= 60) Settings.Set("typing.best" + secs, wpm); stage.Visibility = Visibility.Collapsed; done.Visibility = Visibility.Visible; clock.Text = "";
        while (done.Children.Count > 1) done.Children.RemoveAt(1); if (pace.Count > 4) done.Children.Add(new Line_(pace.ToList(), 520, 60)); says.Text = "words a minute, " + sure + "% right" + (wpm > was && was > 0 && sure >= 60 ? ". Your new best!" : was > 0 ? ". Your best is " + was + "." : "") + "\nEnter for another round"; int n = 0; if (!Motions.Any || wpm == 0) { big.Text = wpm.ToString(); return; }
        var c = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) }; c.Tick += (s, e) => { n++; double k = 1 - Math.Pow(1 - Math.Min(1, n / 42.0), 3); big.Text = Math.Round(wpm * k).ToString("0"); if (n >= 42 || !over) c.Stop(); }; c.Start(); Mat.Pop(big, 0);
    }
    class Line_ : FrameworkElement
    {
        readonly List<double> l; public Line_(List<double> l, double w, double h) { this.l = l; Width = w; Height = h; Margin = new Thickness(0, 6, 0, 0); }
        protected override void OnRender(DrawingContext d) { double top = Math.Max(1, l.Max()), low = l.Min() * .8; var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < l.Count; i++) { var p = new Point(Width * i / (l.Count - 1), Height - 4 - (Height - 8) * (l[i] - low) / Math.Max(1, top - low)); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); } g.Freeze(); d.DrawGeometry(null, new Pen(UI.Accent, 2.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); }
    }
    internal void Try(int n) { foreach (char c in string.Join(" ", want.Take(n)) + " teh") Hit(c); }
}

// A metronome with a real pendulum: the weight sets how fast it swings, and it clicks at each end.
class MetronomePanel : DropPanel
{
    int bpm, beats, n; double t; readonly SpringRun run; readonly Swing swing = new Swing(); readonly TextBlock big = UI.Text("", 30, UI.White, FontWeights.Light), word = UI.Text("", 12, UI.Grey, FontWeights.SemiBold); readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 10) }; readonly WrapPanel ways = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; bool on; Border go; readonly List<DateTime> taps = new List<DateTime>(); readonly System.Media.SoundPlayer hi, lo; readonly System.Diagnostics.Stopwatch w = new System.Diagnostics.Stopwatch(); double from;
    public MetronomePanel() : base(372)
    {
        Title = "Metronome"; bpm = (int)Math.Max(30, Math.Min(240, Settings.Num("metro.bpm", 100))); beats = (int)Math.Max(1, Math.Min(6, Settings.Num("metro.beats", 4))); hi = Click(1760, .5); lo = Click(1180, .34); Body.Children.Add(Kit.Title("Metronome")); swing.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(swing); big.HorizontalAlignment = word.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(big); Body.Children.Add(word); Body.Children.Add(dots);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) }; row.Children.Add(UI.IconButton("\uE738", 13, () => Set(bpm - 1), "Slower")); go = Kit.Pill("Start", Toggle); go.Margin = new Thickness(6, 0, 6, 0); row.Children.Add(go); row.Children.Add(UI.IconButton("\uE710", 13, () => Set(bpm + 1), "Faster")); var tap = Kit.Pill("Tap", Tap_); tap.ToolTip = "Tap the beat of a song and the speed follows"; tap.Margin = new Thickness(6, 0, 0, 0); row.Children.Add(tap); Body.Children.Add(row);
        foreach (int b in new[] { 2, 3, 4, 6 }) { int k = b; ways.Children.Add(Kit.Pill(k + " beats", () => { beats = k; Settings.Set("metro.beats", k); n = 0; Paint(); })); } Body.Children.Add(ways); MouseWheel += (s, e) => { e.Handled = true; Set(bpm + (e.Delta > 0 ? 2 : -2)); }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Space) { e.Handled = true; Toggle(); } }; run = new SpringRun(Step); Closed += (s, e) => { run.Stop(); hi.Dispose(); lo.Dispose(); Settings.Set("metro.bpm", bpm); }; Focusable = true; Loaded += (s, e) => Focus(); Paint();
    }
    internal static string Name(int b) { return b < 60 ? "Largo" : b < 76 ? "Adagio" : b < 108 ? "Andante" : b < 120 ? "Moderato" : b < 156 ? "Allegro" : b < 176 ? "Vivace" : b < 200 ? "Presto" : "Prestissimo"; }
    // a short knock as a sound file in memory
    static System.Media.SoundPlayer Click(double hz, double loud)
    {
        const int rate = 44100, len = 2200; var m = new System.IO.MemoryStream(); var b = new System.IO.BinaryWriter(m); b.Write(new[] { 'R', 'I', 'F', 'F' }); b.Write(36 + len * 2); b.Write("WAVEfmt ".ToCharArray()); b.Write(16); b.Write((short)1); b.Write((short)1); b.Write(rate); b.Write(rate * 2); b.Write((short)2); b.Write((short)16); b.Write("data".ToCharArray()); b.Write(len * 2); for (int i = 0; i < len; i++) { double k = Math.Exp(-i / 260.0) * Math.Min(1, i / 12.0); b.Write((short)(k * loud * 32000 * (Math.Sin(2 * Math.PI * hz * i / rate) * .8 + Math.Sin(2 * Math.PI * hz * 2.76 * i / rate) * .2))); } m.Position = 0; var p = new System.Media.SoundPlayer(m); try { p.Load(); } catch (Exception e) { App.Log("metronome: " + e.Message); } return p;
    }
    void Set(int b) { b = Math.Max(30, Math.Min(240, b)); if (b == bpm) return; if (on) { from = Beat; w.Restart(); } bpm = b; Paint(); }
    double Beat { get { return from + w.Elapsed.TotalMinutes * bpm; } }
    void Toggle() { on = !on; ((TextBlock)go.Child).Text = on ? "Stop" : "Start"; if (on) { n = -1; from = 0; w.Restart(); run.Go(); } else { w.Stop(); n = 0; Paint(); } }
    internal static int FromTaps(IList<DateTime> l) { return l.Count < 3 ? 0 : (int)Math.Round(60 / ((l[l.Count - 1] - l[0]).TotalSeconds / (l.Count - 1))); }
    void Tap_() { var now = DateTime.UtcNow; if (taps.Count > 0 && now - taps[taps.Count - 1] > TimeSpan.FromSeconds(2.2)) taps.Clear(); taps.Add(now); if (taps.Count > 8) taps.RemoveAt(0); int b = FromTaps(taps); if (b > 0) Set(b); }
    void Paint()
    {
        big.Text = bpm.ToString(); word.Text = Name(bpm); swing.Weight = 1 - (bpm - 30) / 210.0; swing.InvalidateVisual(); for (int i = 0; i < 4; i++) { var b = (Border)ways.Children[i]; bool me = new[] { 2, 3, 4, 6 }[i] == beats; b.Background = me ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = me ? UI.OnAccent : UI.White; }
        if (dots.Children.Count != beats) { dots.Children.Clear(); for (int i = 0; i < beats; i++) dots.Children.Add(new Ellipse { Width = 11, Height = 11, Margin = new Thickness(5, 0, 5, 0), Fill = UI.Tile, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1) }); } for (int i = 0; i < beats; i++) ((Ellipse)dots.Children[i]).Fill = on && n >= 0 && i == n % beats ? i == 0 ? (Brush)UI.Accent : UI.White : UI.B(0x40FFFFFF);
    }
    bool Step(double dt)
    {
        t += dt; if (!on) { swing.Angle *= Math.Exp(-dt * 5); swing.InvalidateVisual(); return Math.Abs(swing.Angle) > .1; } double b = Beat; int now = (int)Math.Floor(b); if (now != n) { n = now; try { (n % beats == 0 ? hi : lo).Play(); } catch (Exception) { } Paint(); if (Motions.Any) { var s = (ScaleTransform)((Ellipse)dots.Children[n % beats]).RenderTransform; var a = new DoubleAnimation(1.9, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a); } }
        swing.Angle = Math.Cos(b * Math.PI) * 27; swing.InvalidateVisual(); return true;
    }
    class Swing : FrameworkElement
    {
        public double Angle, Weight = .5; static readonly Brush wood = Mat.Down(Color.FromRgb(0xB8, 0x7A, 0x4A), Color.FromRgb(0x5A, 0x32, 0x1A), 60), dark = Mat.Down(Color.FromRgb(0x3A, 0x22, 0x14), Color.FromRgb(0x20, 0x12, 0x0A)), brass = Mat.Down(Color.FromRgb(0xFF, 0xE9, 0xA8), Color.FromRgb(0xB0, 0x7C, 0x24), 30); public Swing() { Width = 220; Height = 190; }
        static Geometry Shape(double top, double bottom, double y1, double y2) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(110 - top, y1), true, true); c.LineTo(new Point(110 + top, y1), true, true); c.LineTo(new Point(110 + bottom, y2), true, true); c.LineTo(new Point(110 - bottom, y2), true, true); } g.Freeze(); return g; }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawGeometry(wood, new Pen(UI.B(0x50FFFFFF), 1), Shape(27, 68, 14, 184)); d.DrawGeometry(dark, null, Shape(16, 44, 30, 150)); for (int i = 0; i < 9; i++) d.DrawLine(new Pen(UI.B(0x60FFE9A8), 1), new Point(104 - (i % 2 == 0 ? 4 : 0), 42 + i * 11), new Point(116 + (i % 2 == 0 ? 4 : 0), 42 + i * 11)); d.PushTransform(new RotateTransform(Angle, 110, 150)); d.DrawLine(new Pen(Mat.Down(Color.FromRgb(0xF4, 0xF5, 0xF8), Color.FromRgb(0x8C, 0x92, 0xA0)), 3.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(110, 150), new Point(110, 10)); double y = 26 + (1 - Weight) * 74; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(99, y), true, true); c.LineTo(new Point(121, y), true, true); c.LineTo(new Point(117, y + 20), true, true); c.LineTo(new Point(103, y + 20), true, true); } g.Freeze(); d.DrawGeometry(brass, new Pen(UI.B(0x60FFFFFF), 1), g); d.Pop(); d.DrawGeometry(wood, null, Shape(47, 68, 148, 184)); d.DrawEllipse(brass, null, new Point(110, 166), 7, 7);
        }
    }
}
