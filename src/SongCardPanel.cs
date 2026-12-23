using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

static partial class SongCard
{
    static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "G-Notch"); } }
    public static PopMenu Fill(PopMenu m) { return Media.HasSession && Media.Title.Length > 0 ? m.Item("\uE8B9", "Song card", Open) : m; }
    public static void Open() { var s = Now(); if (s == null) Osd.Show("\uE8D6", "Play a song first", -1); else App.Open(new CardPanel(s, Media.ArtBytes, false)); }
    internal static void Try(int n) { App.Open(new CardPanel(Sample(n), null, true)); }   // a made-up song; Save keeps nothing
    internal static byte[] Png(BitmapSource b) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
    internal static string Keep(byte[] png, string name) { Directory.CreateDirectory(Folder); string to = Phone.Free(Path.Combine(Folder, name)); File.WriteAllBytes(to, png); return to; }
}

// A photo print hanging out of the notch: it is pulled, it falls a little too far, swings and comes to rest
class CardPrint : Grid
{
    const double Rim = 8; readonly Image old = Pic(), now = Pic(); readonly Grid paper = new Grid(), light = new Grid { Opacity = 0, IsHitTestVisible = false }; readonly TranslateTransform drop = new TranslateTransform(), sweep = new TranslateTransform(); readonly RotateTransform swing = new RotateTransform(); readonly ScaleTransform size = new ScaleTransform(1, 1);
    readonly Border shine; readonly double high; double y, v, a, w; readonly SpringRun run;
    static Image Pic() { return new Image { Stretch = Stretch.Fill }; }
    public CardPrint(double high)
    {
        this.high = high; Height = high + 26; run = new SpringRun(Move); HorizontalAlignment = HorizontalAlignment.Center; for (int i = 9; i >= 1; i--) paper.Children.Add(new Border { Background = UI.B(0x0A000000), CornerRadius = new CornerRadius(4 + i * 1.2), Margin = new Thickness(-i * 1.2, i, -i * 1.2, -i * 1.9) });
        var sheet = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFD), Color.FromRgb(0xE6, 0xE5, 0xE2), 70); sheet.Freeze(); paper.Children.Add(new Border { Background = sheet, CornerRadius = new CornerRadius(4) }); foreach (var p in new[] { old, now }) { p.Margin = new Thickness(Rim); paper.Children.Add(p); }
        var band = new LinearGradientBrush { StartPoint = new Point(0, .3), EndPoint = new Point(1, .7) }; foreach (var s in new[] { Tuple.Create(0.0, 0), Tuple.Create(.38, 0), Tuple.Create(.46, 0x40), Tuple.Create(.5, 0xF0), Tuple.Create(.525, 0x50), Tuple.Create(.55, 0x90), Tuple.Create(.6, 0) }) band.GradientStops.Add(new GradientStop(Color.FromArgb((byte)s.Item2, 255, 255, 255), s.Item1)); band.Freeze();
        light.ClipToBounds = true; light.Children.Add(new Border { Background = UI.B(0x30FFFFFF) }); light.Children.Add(shine = new Border { Background = band, RenderTransform = sweep }); paper.Children.Add(light);
        paper.VerticalAlignment = VerticalAlignment.Top; paper.HorizontalAlignment = HorizontalAlignment.Center; paper.Height = high; paper.RenderTransformOrigin = new Point(.5, 0); paper.RenderTransform = new TransformGroup { Children = { size, swing, drop } }; Children.Add(paper);
    }
    public void Show(BitmapSource b, bool first)
    {
        double wide = (high - 2 * Rim) * b.PixelWidth / b.PixelHeight + 2 * Rim, tall = high; if (wide > 330) { tall = 330; wide = 330; } bool other = !double.IsNaN(paper.Width) && Math.Abs(paper.Width - wide) > 1;
        old.Source = first || other ? null : now.Source; now.Source = b; paper.Width = wide; paper.Height = tall; light.Width = wide; shine.Margin = new Thickness(-wide, 0, -wide, 0); light.Height = tall; if (first || !Motions.Any) return;
        now.BeginAnimation(OpacityProperty, new DoubleAnimation(other ? .4 : 0, 1, TimeSpan.FromMilliseconds(260))); if (Motions.Full) { v += 160; w += 26; run.Go(); }   // the new print is set down: the same little weight
    }
    public void Pull() { if (!Motions.Full) { Motions.FadeIn(this); return; } Begin(); run.Go(); }
    internal void Begin() { y = -high - 24; v = 240; a = -3.2; w = 0; Put(); }
    void Put() { drop.Y = y; swing.Angle = a; size.ScaleY = 1 + Math.Max(-.02, Math.Min(.045, v / 42000)); size.ScaleX = 1 - (size.ScaleY - 1) * .6; }
    internal bool Move(double dt)
    {
        for (int i = 0; i < 4; i++) { double h = dt / 4; v += (-128 * y - 15.5 * v) * h; y += v * h; w += (-150 * a - 9 * w + v * .012) * h; a += w * h; }
        bool on = Math.Abs(y) > .15 || Math.Abs(v) > 3 || Math.Abs(a) > .03 || Math.Abs(w) > .4; if (!on) y = v = a = w = 0; Put(); return on;
    }
    static DoubleAnimation Go(double to, int ms, int wait, EasingMode mode) { return new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(wait), EasingFunction = new CubicEase { EasingMode = mode } }; }
    internal void Lit(double t) { sweep.X = paper.Width * (t * 2.2 - 1.1); light.Opacity = Math.Sin(Math.PI * t); }   // for the pictures
    public void Flash()
    {
        if (!Motions.Any) return; double r = paper.Width * 1.1; var o = new DoubleAnimationUsingKeyFrames(); o.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(70))); o.KeyFrames.Add(new LinearDoubleKeyFrame(.8, TimeSpan.FromMilliseconds(330))); o.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(480))); light.BeginAnimation(OpacityProperty, o);
        var x = Go(r, 480, 0, EasingMode.EaseInOut); x.From = -r; sweep.BeginAnimation(TranslateTransform.XProperty, x); if (Motions.Full) { w += 22; run.Go(); }
    }
    // it is put away behind the buttons
    public void Away(Action then)
    {
        if (!Motions.Full) { Motions.FadeOut(this, then); return; } run.Stop(); var down = Go(high + 30, 330, 40, EasingMode.EaseIn); down.Completed += (s, e) => then(); drop.BeginAnimation(TranslateTransform.YProperty, down); swing.BeginAnimation(RotateTransform.AngleProperty, Go(-5, 300, 0, EasingMode.EaseInOut));
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) size.BeginAnimation(p, Go(.2, 340, 30, EasingMode.EaseIn));
    }
    public void Back() { if (!Motions.Full) return; run.Stop(); drop.BeginAnimation(TranslateTransform.YProperty, Go(-high - 40, 165, 0, EasingMode.EaseIn)); }
    public void Stop() { run.Stop(); }
}

class CardPanel : DropPanel
{
    readonly SongCard.Song song; readonly CardPrint print; int look = Math.Max(0, Math.Min(2, (int)Settings.Num("songcard.look", 0))), turn; bool tall = Settings.Bool("songcard.tall", true), mark = Settings.Bool("songcard.mark", true), busy, shown; readonly bool trial; readonly byte[] art; readonly TextBlock tick;
    public CardPanel(SongCard.Song song, byte[] art, bool trial) : base(392)
    {
        this.song = song; this.art = art; this.trial = trial; Title = "Song card"; double high = Math.Max(300, Math.Min(500, Scr.H - 44 - 250)); print = new CardPrint(high); print.ToolTip = song.Title;
        var card = (UIElement)Content; Content = null; Content = new Grid { ClipToBounds = true, RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Auto } }, Children = { print, card } }; Grid.SetRow(card, 1);
        Body.Children.Add(Pick(SongCard.Looks, look, n => { look = n; Settings.Set("songcard.look", n.ToString()); Redraw(); })); var sizes = Pick(new[] { "Story", "Square" }, tall ? 0 : 1, n => { tall = n == 0; Settings.Set("songcard.tall", tall ? "1" : "0"); Redraw(); });
        tick = UI.Glyph("\uE73E", 12, UI.White); var words = UI.Text("G-Notch mark", 12.5, UI.White, FontWeights.Normal); words.Margin = new Thickness(7, 0, 0, 0); tick.Opacity = mark ? 1 : .15; var small = UI.Clickable(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 7, 12, 7), Children = { tick, words } }, 11, () => { mark = !mark; UI.Animate(tick, OpacityProperty, mark ? 1 : .15, 160); Settings.Set("songcard.mark", mark ? "1" : "0"); Redraw(); }, "A small name at the foot of the picture");
        var row = new Grid { Margin = new Thickness(0, 8, 0, 12), ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }, new ColumnDefinition() } }; Grid.SetColumn(small, 1); small.HorizontalAlignment = HorizontalAlignment.Right; row.Children.Add(sizes); row.Children.Add(small); Body.Children.Add(row);
        var acts = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-4, 0, -4, 0) }; acts.Children.Add(Act("\uE8C8", "Copy", Copy)); acts.Children.Add(Act("\uE74E", "Save", Save)); if (Phone.On) acts.Children.Add(Act("\uE8EA", "To phone", ToPhone)); Body.Children.Add(acts);
        Closed += (s, e) => { turn = -1; print.Stop(); }; Loaded += (s, e) => { if (!shown) Redraw(); };
    }
    protected override void Leaving() { print.Back(); }
    // Joined buttons with one light behind the chosen one, which slides
    static Grid Pick(string[] names, int at, Action<int> pick)
    {
        var g = new Grid { Height = 32 }; var spot = new Border { Background = UI.B(0x2EFFFFFF), CornerRadius = new CornerRadius(10), BorderBrush = UI.B(0x30FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(2) }; var x = new TranslateTransform(); spot.RenderTransform = x; g.Children.Add(new Border { Background = UI.B(0x14FFFFFF), CornerRadius = new CornerRadius(12) }); g.Children.Add(spot);
        for (int i = 0; i < names.Length; i++) { int n = i; g.ColumnDefinitions.Add(new ColumnDefinition()); var t = UI.Text(names[i], 12.5, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; var b = UI.Clickable(t, 11, () => { if (n == at) return; at = n; double to = n * g.ColumnDefinitions[0].ActualWidth; if (Motions.Any) x.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(300)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut }) }); else x.X = to; pick(n); }, null); b.Margin = new Thickness(2); Grid.SetColumn(b, n); g.Children.Add(b); }
        Grid.SetColumnSpan(g.Children[0], names.Length); g.SizeChanged += (s, e) => { x.BeginAnimation(TranslateTransform.XProperty, null); x.X = at * g.ActualWidth / names.Length; }; return g;
    }
    static Border Act(string glyph, string name, Action go)
    {
        var g = UI.Glyph(glyph, 14, UI.White); var t = UI.Text(name, 13, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(8, 0, 0, 0); var b = UI.Clickable(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 10), Children = { g, t } }, 13, go, null);
        return new Border { Background = UI.B(0x1CFFFFFF), CornerRadius = new CornerRadius(13), Margin = new Thickness(4, 0, 4, 0), Child = b };
    }
    System.Threading.Tasks.Task<T> Work<T>(double k, Func<BitmapSource, T> then) { int l = look; bool t = tall, m = mark; return SongCard.Aside(() => { lock (song) { if (song.Cover == null) song.Cover = SongCard.Square(art); } return then(SongCard.Draw(song, l, t, m, k)); }); }
    async void Redraw()
    {
        int mine = ++turn; try { var b = await Work(.55, x => x); if (mine != turn) return; bool first = !shown; shown = true; print.Show(b, first); if (first) print.Pull(); } catch (Exception e) { App.Log("song card: " + e.Message); if (mine == turn) Osd.Show("\uE783", "Can't draw this card", -1); }
    }
    async void Do(Func<System.Threading.Tasks.Task> work) { if (busy || !shown) return; busy = true; try { await work(); } catch (Exception e) { App.Log("song card: " + e.GetType().Name); Osd.Show("\uE783", "That didn't work, try again", -1); } finally { busy = false; } }
    void Copy() { Do(async () => { var b = await Work(1, x => x); Clipboard.SetImage(b); print.Flash(); Osd.Show("\uE8C8", "Card copied", -1); }); }
    void Save() { Do(async () => { string name = SongCard.FileName(song); bool dry = trial; await Work(1, b => { var p = SongCard.Png(b); return dry ? "" : SongCard.Keep(p, name); }); if (turn < 0) { Osd.Show("\uE73E", "Card saved", -1); return; } print.Away(() => { Close(); Osd.Show("\uE73E", dry ? "Test, not saved" : "Saved in Pictures, G-Notch", -1); }); }); }
    void ToPhone() { Do(async () => { Phone.Give(await Work(1, b => SongCard.Png(b))); print.Flash(); Osd.Show("\uE8EA", Phone.Connected ? "On your phone now" : "Open the G-Notch page on your phone", -1); }); }

    // ---- pictures ----
    internal void Set_(BitmapSource b) { shown = true; print.Show(b, true); }
    internal static Window Film(BitmapSource b)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = UI.B(0xFF39485C) }; Action<double, double> add = (t, lit) => { var p = new CardPrint(300) { Width = 180, ClipToBounds = true }; p.Show(b, true); p.Begin(); for (double x = 0; x < t; x += .01) p.Move(.01); if (lit > 0) p.Lit(lit); row.Children.Add(p); };
        foreach (double t in new[] { .06, .13, .2, .3, .42, .7 }) add(t, 0); add(3, .35); add(3, .6); return new Window { Content = row };
    }
}
