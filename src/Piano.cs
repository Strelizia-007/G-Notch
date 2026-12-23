using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Two octaves and a bit, under the keyboard's middle row or the mouse. The sounds are made here.
static class Piano
{
    public static readonly string[] Sounds = { "Piano", "Marimba", "Music box", "Organ" }; const int Rate = 44100; static readonly float[][] made = new float[Sounds.Length][];
    // one wave for each sound, at middle C; the other notes are the same wave, faster or slower
    internal static float[] Make(int kind)
    {
        double hz = 261.626; int n = (int)(Rate * (kind == 1 ? 1.1 : kind == 3 ? 6 : 3.4)); var b = new double[n]; var r = new Random(5); Action<double, double, double> ring = (times, loud, sec) => { double w = 2 * Math.PI * hz * times / Rate, p = r.NextDouble() * .5, fall = Math.Exp(-1 / (sec * Rate)), g = loud; for (int i = 0; i < n; i++) { b[i] += g * Math.Sin(w * i + p); g *= fall; } };
        if (kind == 0) for (int k = 1; k <= 9; k++) { double t = k * Math.Sqrt(1 + .00035 * k * k), a = Math.Pow(k, -1.25) * (k == 7 ? .3 : 1); ring(t, a * .6, 1.5 / Math.Pow(k, .75)); ring(t * 1.0006, a * .4, .5 / Math.Pow(k, .5)); }
        else if (kind == 1) { ring(1, 1, .28); ring(3.93, .32, .09); ring(9.4, .1, .03); } else if (kind == 2) { ring(2, .9, .9); ring(4.02, .3, .5); ring(10.7, .16, .16); ring(1, .12, .4); } else foreach (var k in new[] { new[] { 1, .8 }, new[] { 2, .5 }, new[] { 3, .28 }, new[] { 4, .22 }, new[] { 8, .08 }, new[] { .5, .35 } }) ring(k[0], k[1], 60);
        if (kind < 2) { double a = 0; for (int i = 0; i < 700; i++) { a += .2 * (r.NextDouble() * 2 - 1 - a); b[i] += a * .5 * Math.Exp(-i / 160.0); } }   // the hammer
        double most = b.Max(v => Math.Abs(v)); var f = new float[n]; int start = kind == 3 ? 900 : 60, end = Rate / 8; for (int i = 0; i < n; i++) f[i] = (float)(b[i] / most * .8 * Math.Min(1, i / (double)start) * Math.Min(1, (n - i) / (double)end)); return f;
    }
    public static void Cool() { Array.Clear(made, 0, made.Length); }
    public static void Warm(int kind) { if (made[kind] == null) made[kind] = Make(kind); }
    public static TypeSound.Voice Play(int kind, int note) { Warm(kind); var wave = made[kind] ?? Make(kind); return TypeSound.Note(wave, Math.Pow(2, note / 12.0), .5, Math.Max(0, Math.Min(1, (note + 12) / 36.0))); }   // note: half tones from middle C
    internal static bool Black(int note) { int k = (note % 12 + 12) % 12; return k == 1 || k == 3 || k == 6 || k == 8 || k == 10; }
    static readonly string[] names = { "C", "C\u266F", "D", "D\u266F", "E", "F", "F\u266F", "G", "G\u266F", "A", "A\u266F", "B" }; public static string Name(int note) { return names[(note % 12 + 12) % 12] + (4 + (int)Math.Floor(note / 12.0)); }
    // the keys as they lie: the middle row is white, the row above it black
    public static readonly Key[] Keys = { Key.A, Key.W, Key.S, Key.E, Key.D, Key.F, Key.T, Key.G, Key.Y, Key.H, Key.U, Key.J, Key.K, Key.O, Key.L, Key.P, Key.OemSemicolon, Key.OemQuotes };
    // Beethoven's Ode to Joy: half tone and length in beats
    public const string Joy = "4 1,4 1,5 1,7 1,7 1,5 1,4 1,2 1,0 1,0 1,2 1,4 1,4 1.5,2 .5,2 2,4 1,4 1,5 1,7 1,7 1,5 1,4 1,2 1,0 1,0 1,2 1,4 1,2 1.5,0 .5,0 2";
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(piano|keyboard piano|marimba|music box|organ|play piano)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE8D6", Text = "Piano", Kind = "Play with your keyboard", Act = () => App.Open(new PianoPanel()) }; }
}

class PianoPanel : DropPanel
{
    readonly Stage stage = new Stage(); readonly WrapPanel ways = new WrapPanel(); readonly Dictionary<Key, int> held = new Dictionary<Key, int>(); readonly Dictionary<int, TypeSound.Voice> on = new Dictionary<int, TypeSound.Voice>(); int kind, shift; int touched = int.MinValue; bool tune;
    public PianoPanel() : base(700)
    {
        Title = "Piano"; kind = (int)Settings.Num("piano.sound", 0, 0, Piano.Sounds.Length - 1); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(ways, Dock.Right); head.Children.Add(ways); head.Children.Add(Kit.Title(Title)); foreach (string s in Piano.Sounds) { int n = ways.Children.Count; ways.Children.Add(Kit.Pill(s, () => { kind = n; Settings.Set("piano.sound", n); Mark(); Focus(); })); } Body.Children.Add(head); Body.Children.Add(stage);
        var foot = new DockPanel { Margin = new Thickness(0, 11, 0, 0) }; var joy = Kit.Pill("Play me something", Joy); joy.Margin = new Thickness(0); DockPanel.SetDock(joy, Dock.Right); foot.Children.Add(joy); var tip = UI.Text("The keys A to ' are white, W E T Y U O P black. Z and X go an octave down or up.", 11.5, UI.Grey, FontWeights.Normal); tip.VerticalAlignment = VerticalAlignment.Center; tip.Margin = new Thickness(4, 0, 0, 0); foot.Children.Add(tip); Body.Children.Add(foot); Mark();
        Focusable = true; Loaded += (s, e) => { Focus(); TypeSound.Mute = true; if (!App.Shooting) TypeSound.Ready(); int k = kind; Task.Run(() => Piano.Warm(k)); }; Closed += (s, e) => { tune = false; TypeSound.Mute = false; Piano.Cool(); foreach (int n in on.Keys.ToList()) Up(n); }; Deactivated += (s, e) => { foreach (int n in on.Keys.ToList()) Up(n); held.Clear(); };
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.None) return; int i = Array.IndexOf(Piano.Keys, e.Key); if (i >= 0) { e.Handled = true; if (e.IsRepeat || held.ContainsKey(e.Key)) return; int n = i + shift; held[e.Key] = n; Down(n); } else if (e.Key == Key.Z || e.Key == Key.X) { e.Handled = true; if (!e.IsRepeat) shift = Math.Max(-12, Math.Min(12, shift + (e.Key == Key.Z ? -12 : 12))); } }; PreviewKeyUp += (s, e) => { int n; if (held.TryGetValue(e.Key, out n)) { held.Remove(e.Key); Up(n); e.Handled = true; } };
        stage.MouseLeftButtonDown += (s, e) => { stage.CaptureMouse(); Touch(stage.Hit(e.GetPosition(stage))); e.Handled = true; }; stage.MouseMove += (s, e) => { if (stage.IsMouseCaptured) Touch(stage.Hit(e.GetPosition(stage))); }; stage.LostMouseCapture += (s, e) => Touch(int.MinValue); stage.MouseLeftButtonUp += (s, e) => stage.ReleaseMouseCapture();
    }
    void Mark() { for (int i = 0; i < ways.Children.Count; i++) { var b = (Border)ways.Children[i]; b.Background = i == kind ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = i == kind ? UI.OnAccent : UI.White; } }
    void Touch(int n) { if (n == touched) return; if (touched != int.MinValue) Up(touched); touched = n; if (n != int.MinValue) Down(n); }
    void Down(int n) { if (on.ContainsKey(n)) Up(n); on[n] = Piano.Play(kind, n); stage.Press(n, true); } void Up(int n) { TypeSound.Voice v; if (!on.TryGetValue(n, out v)) return; on.Remove(n); if (v != null && kind != 1 && kind != 2) v.Off = true; stage.Press(n, false); }   // a marimba and a music box ring on
    async void Joy() { if (tune) { tune = false; return; } tune = true; Focus(); foreach (string x in Piano.Joy.Split(',')) { var p = x.Split(' '); int n = int.Parse(p[0]), ms = (int)(double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) * 400); Down(n); await Task.Delay(ms - 45); Up(n); await Task.Delay(45); if (!tune) return; } tune = false; }

    // the keys, and above them the notes as light that rises while a key is down
    class Stage : FrameworkElement
    {
        public const int First = -12, Last = 24; const double W = 652, Air = 150, H = 132; static readonly int[] whites = Enumerable.Range(First, Last - First + 1).Where(n => !Piano.Black(n)).ToArray(); static readonly double Each = W / whites.Length; class Beam { public int Note; public double Top, Foot; public bool Held = true; } readonly List<Beam> beams = new List<Beam>(); readonly double[] at = new double[Last - First + 1], v = new double[Last - First + 1]; readonly bool[] down = new bool[Last - First + 1]; readonly SpringRun run;
        static readonly Brush ivory = Mat.Down(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xD6, 0xDA, 0xE2)), ebony = Mat.Down(Color.FromRgb(0x46, 0x4A, 0x56), Color.FromRgb(0x14, 0x15, 0x1B)), dark = Mat.S(Color.FromArgb(0x60, 0, 0, 0)); static readonly Pen edge = new Pen(Mat.S(Color.FromArgb(0x50, 0, 0, 0)), 1);
        public Stage() { Width = W; Height = Air + H; ClipToBounds = true; Cursor = Cursors.Hand; run = new SpringRun(dt => { bool on = false; for (int i = 0; i < at.Length; i++) { double to = down[i] ? 1 : 0; v[i] += ((to - at[i]) * 1100 - v[i] * 42) * dt; at[i] += v[i] * dt; if (Math.Abs(to - at[i]) + Math.Abs(v[i]) * .02 > .004) on = true; else { at[i] = to; v[i] = 0; } } for (int i = beams.Count - 1; i >= 0; i--) { var b = beams[i]; b.Top += dt * 95; if (!b.Held) b.Foot += dt * 95; if (b.Foot > Air + 20) beams.RemoveAt(i); } InvalidateVisual(); return on || beams.Count > 0; }); Unloaded += (s, e) => run.Stop(); }
        static Rect Key_(int n) { int w = Array.IndexOf(whites, n); if (w >= 0) return new Rect(w * Each, Air, Each, H); w = Array.IndexOf(whites, n - 1); return new Rect((w + 1) * Each - Each * .31, Air, Each * .62, H * .61); }
        public int Hit(Point p) { if (p.Y < Air || p.X < 0 || p.X >= W || p.Y > Air + H) return int.MinValue; for (int n = First; n <= Last; n++) if (Piano.Black(n) && Key_(n).Contains(p)) return n; return whites[Math.Min(whites.Length - 1, (int)(p.X / Each))]; }
        public void Press(int n, bool d) { if (n < First || n > Last) return; down[n - First] = d; if (d) beams.Add(new Beam { Note = n }); else foreach (var b in beams.Where(b => b.Note == n)) b.Held = false; if (Motions.Any) run.Go(); else { beams.Clear(); at[n - First] = d ? 1 : 0; InvalidateVisual(); } }
        static Color Tone(int n) { double h = ((n % 12 + 12) % 12) / 12.0 * 6; Func<double, byte> c = o => (byte)(110 + 145 * Math.Max(0, Math.Min(1, Math.Abs((h + o) % 6 - 3) - 1))); return Color.FromRgb(c(0), c(4), c(2)); }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(0x40, 0, 0, 0), Color.FromArgb(0x90, 8, 10, 20), 90), null, new Rect(0, 0, W, Air + 16), 16, 16); d.PushClip(new RectangleGeometry(new Rect(0, 0, W, Air + 16), 16, 16)); foreach (var b in beams) { var k = Key_(b.Note); var c = Tone(b.Note); double x = k.X + 3, w = k.Width - 6, top = Air - b.Top, high = Math.Max(6, b.Top - b.Foot); double o = Math.Max(0, Math.Min(1, (Air - b.Foot) / 60)); d.PushOpacity(o); d.DrawRoundedRectangle(Mat.S(Color.FromArgb(0x38, c.R, c.G, c.B)), null, new Rect(x - 5, top - 5, w + 10, high + 10), 10, 10); d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(0xFF, c.R, c.G, c.B), Color.FromArgb(0x90, c.R, c.G, c.B), 90), new Pen(Mat.S(Color.FromArgb(0x80, 255, 255, 255)), 1), new Rect(x, top, w, high), 6, 6); d.Pop(); } d.Pop();
            foreach (bool black in new[] { false, true }) for (int n = First; n <= Last; n++)
                {
                    if (Piano.Black(n) != black) continue; double p = at[n - First]; var k = Key_(n); var r = new Rect(k.X + (black ? 0 : 1), k.Y + p * (black ? 4 : 5) - 8, k.Width - (black ? 0 : 2), k.Height + 8 - (black ? 0 : 7)); d.PushClip(new RectangleGeometry(new Rect(0, Air, W, H))); if (black) d.DrawRoundedRectangle(dark, null, new Rect(r.X + 2, r.Y + 5, r.Width, r.Height), 6, 6); else d.DrawRoundedRectangle(dark, null, new Rect(r.X, k.Y, r.Width, k.Height), 7, 7); d.DrawRoundedRectangle(black ? ebony : ivory, edge, r, black ? 6 : 8, black ? 6 : 8); if (black) d.DrawRoundedRectangle(Mat.S(Color.FromArgb(0x24, 255, 255, 255)), null, new Rect(r.X + 3, r.Y, r.Width - 6, r.Height - 12), 4, 4);
                    if (p > .02) { var c = Tone(n); d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb((byte)(Math.Min(1, p) * 230), c.R, c.G, c.B), Color.FromArgb((byte)(Math.Min(1, p) * 90), c.R, c.G, c.B), 90), null, r, black ? 6 : 8, black ? 6 : 8); } if (!black && (n % 12 + 12) % 12 == 0) { var f = new FormattedText(Piano.Name(n), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9.5, Mat.S(Color.FromArgb(0x90, 0, 0, 0))); d.DrawText(f, new Point(r.X + (r.Width - f.Width) / 2, r.Bottom - 18)); } d.Pop();
                }
        }
    }
    internal void Show_(int[] notes) { foreach (int n in notes) { stage.Press(n, true); } }   // for pictures, silent
}
