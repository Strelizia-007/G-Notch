using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Puzzles made here, each with exactly one solution. The one you are in is kept, so you can close it and go on later.
static class Sudoku
{
    public static readonly string[] Levels = { "Easy", "Medium", "Hard" }; static readonly int[] shown = { 42, 33, 26 };
    // counts solutions up to a number, trying the cell with the fewest ways first; order: the digits to try
    internal static int Solve(int[] g, int upTo, int[] order, int[] first)
    {
        var row = new int[9]; var col = new int[9]; var box = new int[9]; for (int i = 0; i < 81; i++) if (g[i] > 0) { int b = 1 << g[i]; if (((row[i / 9] | col[i % 9] | box[i / 27 * 3 + i % 9 / 3]) & b) != 0) return 0; row[i / 9] |= b; col[i % 9] |= b; box[i / 27 * 3 + i % 9 / 3] |= b; }
        int found = 0; Action go = null; go = () => { int best = -1, ways = 10, can = 0; for (int i = 0; i < 81 && ways > 1; i++) { if (g[i] > 0) continue; int free = ~(row[i / 9] | col[i % 9] | box[i / 27 * 3 + i % 9 / 3]) & 0x3FE, n = 0; for (int f = free; f != 0; f &= f - 1) n++; if (n < ways) { ways = n; best = i; can = free; } } if (best < 0) { if (found++ == 0 && first != null) g.CopyTo(first, 0); return; } int r = best / 9, c = best % 9, q = best / 27 * 3 + c / 3; foreach (int d in order) { int b = 1 << d; if ((can & b) == 0) continue; g[best] = d; row[r] |= b; col[c] |= b; box[q] |= b; go(); g[best] = 0; row[r] &= ~b; col[c] &= ~b; box[q] &= ~b; if (found >= upTo) return; } }; go(); return found;
    }
    static int[] Mixed(Random r, int from, int n) { return Enumerable.Range(from, n).OrderBy(x => r.Next()).ToArray(); }
    // a full grid, then numbers are taken away in pairs across the middle as long as there is one solution
    public static int[] Make(int level, Random r, int[] answer)
    {
        var g = new int[81]; var top = Mixed(r, 1, 9); for (int i = 0; i < 9; i++) g[i] = top[i]; Solve(g, 1, Mixed(r, 1, 9), answer); answer.CopyTo(g, 0); int left = 81; var all = Mixed(r, 1, 9); foreach (int i in Mixed(r, 0, 41)) { int j = 80 - i, n = i == j ? 1 : 2; if (left - n < shown[level]) continue; int a = g[i], b = g[j]; g[i] = g[j] = 0; if (Solve((int[])g.Clone(), 2, all, null) == 1) left -= n; else { g[i] = a; g[j] = b; } } return g;
    }
    // which other cells hold the same number in the same row, column or box
    internal static bool Clash(int[] g, int i) { if (g[i] == 0) return false; for (int j = 0; j < 81; j++) if (j != i && g[j] == g[i] && (j / 9 == i / 9 || j % 9 == i % 9 || j / 27 == i / 27 && j % 9 / 3 == i % 9 / 3)) return true; return false; }
    public class Game { public int Level, Seconds; public int[] Given = new int[81], Now = new int[81], Answer = new int[81], Notes = new int[81]; public bool Done { get { return Now.SequenceEqual(Answer); } } }
    static string Digits(int[] g) { return string.Concat(g.Select(x => (char)('0' + x))); } static int[] Digits(string s) { return s.Length == 81 && s.All(c => c >= '0' && c <= '9') ? s.Select(c => c - '0').ToArray() : null; }
    internal static string Write(Game g) { return g.Level + " " + g.Seconds + " " + Digits(g.Given) + " " + Digits(g.Now) + " " + string.Join(",", g.Notes.Select(n => n.ToString("x"))); }
    internal static Game Read(string s) { var p = s.Split(' '); int l, t; if (p.Length != 5 || !int.TryParse(p[0], out l) || l < 0 || l > 2 || !int.TryParse(p[1], out t)) return null; var g = new Game { Level = l, Seconds = Math.Max(0, t), Given = Digits(p[2]), Now = Digits(p[3]) }; var n = p[4].Split(','); if (g.Given == null || g.Now == null || n.Length != 81) return null; for (int i = 0; i < 81; i++) { int v; if (!int.TryParse(n[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return null; g.Notes[i] = v & 0x3FE; if (g.Given[i] > 0) g.Now[i] = g.Given[i]; } return Solve((int[])g.Given.Clone(), 2, Enumerable.Range(1, 9).ToArray(), g.Answer) == 1 ? g : null; }
    public static string Clock(int s) { return s / 60 + ":" + (s % 60).ToString("00"); }
    public static string State { get { return Settings.Get("sudoku.now", "").Length > 0 ? "Go on" : "Three levels"; } }
}

class SudokuPanel : DropPanel
{
    readonly Board board; readonly WrapPanel ways = new WrapPanel(); readonly TextBlock clock = UI.Text("", 13, UI.Grey, FontWeights.SemiBold), says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); readonly Border notes; readonly List<Border> pads = new List<Border>(); readonly System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    Sudoku.Game g; bool pencil, busy; readonly Stack<int[]> back = new Stack<int[]>();   // cell, number and notes before
    public SudokuPanel() : base(450)
    {
        Title = "Sudoku"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(ways, Dock.Right); head.Children.Add(ways); head.Children.Add(Kit.Title(Title)); for (int i = 0; i < 3; i++) { int n = i; ways.Children.Add(Kit.Pill(Sudoku.Levels[i], () => New(n))); } Body.Children.Add(head); board = new Board(398); Body.Children.Add(board);
        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-2, 10, -2, 0) }; for (int i = 1; i <= 9; i++) { int d = i; var x = UI.Text(d.ToString(), 19, UI.White, FontWeights.SemiBold); x.HorizontalAlignment = HorizontalAlignment.Center; x.VerticalAlignment = VerticalAlignment.Center; var b = UI.Clickable(x, 12, () => Put(d), d.ToString()); b.Height = 44; b.Margin = new Thickness(2); b.Background = UI.Tile; pads.Add(b); row.Children.Add(b); } Body.Children.Add(row);
        var foot = new DockPanel { Margin = new Thickness(0, 9, 0, 0) }; var tools = new WrapPanel(); notes = Kit.Pill("Notes", () => { pencil = !pencil; Mark(); }); notes.ToolTip = "Small numbers to think with (N)"; tools.Children.Add(notes); tools.Children.Add(Kit.Pill("Undo", Undo)); tools.Children.Add(Kit.Pill("Hint", Hint)); DockPanel.SetDock(tools, Dock.Left); foot.Children.Add(tools); clock.HorizontalAlignment = HorizontalAlignment.Right; clock.VerticalAlignment = VerticalAlignment.Center; foot.Children.Add(clock); Body.Children.Add(foot); says.Margin = new Thickness(4, 8, 0, 0); Body.Children.Add(says);
        Focusable = true; Loaded += (s, e) => { Focus(); t.Start(); }; t.Tick += (s, e) => { if (g == null || g.Done || !IsActive) return; g.Seconds++; clock.Text = Sudoku.Clock(g.Seconds); }; Closed += (s, e) => { t.Stop(); Keep(); }; board.Picked += () => Tell(); PreviewKeyDown += (s, e) => { var k = e.Key; int d = k >= Key.D1 && k <= Key.D9 ? k - Key.D0 : k >= Key.NumPad1 && k <= Key.NumPad9 ? k - Key.NumPad0 : 0; if (d > 0) Put(d); else if (k == Key.Back || k == Key.Delete || k == Key.D0 || k == Key.NumPad0) Put(0); else if (k == Key.N) { pencil = !pencil; Mark(); } else if (k == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) Undo(); else if (k == Key.Left) board.Go(-1, 0); else if (k == Key.Right) board.Go(1, 0); else if (k == Key.Up) board.Go(0, -1); else if (k == Key.Down) board.Go(0, 1); else return; e.Handled = true; };
        g = Sudoku.Read(Settings.Get("sudoku.now", "")); if (g == null) New((int)Settings.Num("sudoku.level", 0, 0, 2)); else Show_();
    }
    async void New(int level) { if (busy) return; busy = true; says.Text = "Making a new one\u2026"; var n = await Task.Run(() => { var a = new int[81]; var given = Sudoku.Make(level, new Random(), a); return new Sudoku.Game { Level = level, Given = given, Now = (int[])given.Clone(), Answer = a }; }); busy = false; g = n; back.Clear(); Settings.Set("sudoku.level", level); if (IsLoaded || !App.Shooting) Keep(); Show_(); }
    void Show_() { board.Show(g); clock.Text = Sudoku.Clock(g.Seconds); Mark(); Tell(); }
    void Keep() { if (g != null) Settings.Set("sudoku.now", g.Done ? "" : Sudoku.Write(g)); }
    void Mark() { for (int i = 0; i < 3; i++) Lit((Border)ways.Children[i], g != null && g.Level == i); Lit(notes, pencil); if (g != null) for (int d = 1; d <= 9; d++) pads[d - 1].Opacity = g.Now.Count(x => x == d) >= 9 ? .3 : 1; }
    static void Lit(Border b, bool on) { b.Background = on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; }
    void Tell() { if (g == null) return; if (g.Done) { double best = Settings.Num("sudoku.best" + g.Level, 0); says.Text = "Solved in " + Sudoku.Clock(g.Seconds) + (best > 0 && best < g.Seconds ? ". Your best is " + Sudoku.Clock((int)best) : ", your best " + Sudoku.Levels[g.Level].ToLower() + " one") + "."; } else says.Text = (81 - g.Now.Count(x => x > 0)) + " to go. Arrow keys and numbers work too."; }
    void Put(int d) { int i = board.At; if (busy || g == null || g.Done || i < 0 || g.Given[i] > 0) return; back.Push(new[] { i, g.Now[i], g.Notes[i] }); if (pencil && d > 0) { if (g.Now[i] == 0) g.Notes[i] ^= 1 << d; } else { g.Now[i] = g.Now[i] == d ? 0 : d; if (g.Now[i] > 0) { g.Notes[i] = 0; board.Pop(i); } } After(); }
    void Undo() { if (back.Count == 0 || busy || g.Done) return; var b = back.Pop(); g.Now[b[0]] = b[1]; g.Notes[b[0]] = b[2]; board.At = b[0]; After(); }
    // the cell you are in, or any empty one; it costs half a minute
    void Hint() { if (busy || g == null || g.Done) return; int i = board.At; if (i < 0 || g.Now[i] == g.Answer[i]) { var open = Enumerable.Range(0, 81).Where(k => g.Now[k] != g.Answer[k]).ToList(); i = open[Quick.Any(open.Count)]; } back.Push(new[] { i, g.Now[i], g.Notes[i] }); g.Now[i] = g.Answer[i]; g.Notes[i] = 0; g.Seconds += 30; board.At = i; board.Pop(i); clock.Text = Sudoku.Clock(g.Seconds); After(); }
    void After() { if (g.Done) { string key = "sudoku.best" + g.Level; double best = Settings.Num(key, 0); if (best == 0 || g.Seconds < best) Settings.Set(key, g.Seconds); Keep(); board.Win(); } board.InvalidateVisual(); Mark(); Tell(); }

    class Board : FrameworkElement
    {
        readonly double w, c; Sudoku.Game g; public int At = -1; public event Action Picked; double t, win = -1; readonly double[] pop = new double[81], speed = new double[81]; double cx, cy, vx, vy; readonly SpringRun run;
        static readonly Typeface face = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), light = new Typeface("Segoe UI"); static readonly Brush ink = Brushes.White, mine = Mat.S(Color.FromRgb(0x8E, 0xC8, 0xFF)), bad = Mat.S(Color.FromRgb(0xFF, 0x7A, 0x70)), grey = Mat.S(Color.FromArgb(0xA0, 255, 255, 255)), cell = Mat.S(Color.FromArgb(0x1C, 255, 255, 255)), line = Mat.S(Color.FromArgb(0x12, 255, 255, 255)), same = Mat.S(Color.FromArgb(0x42, 255, 255, 255));
        public Board(double size)
        {
            w = size; c = (size - 12) / 9; Width = Height = size; Cursor = Cursors.Hand; for (int i = 0; i < 81; i++) pop[i] = 1; run = new SpringRun(dt => { t += dt; bool on = t < 1.3; if (win >= 0) { win += dt; on |= win < 2; if (win >= 2) win = -1; } for (int i = 0; i < 81; i++) { if (pop[i] == 1 && speed[i] == 0) continue; speed[i] += ((1 - pop[i]) * 520 - speed[i] * 22) * dt; pop[i] += speed[i] * dt; if (Math.Abs(1 - pop[i]) + Math.Abs(speed[i]) * .02 < .004) { pop[i] = 1; speed[i] = 0; } else on = true; } if (At >= 0) { var p = Of(At); vx += ((p.X - cx) * 700 - vx * 40) * dt; vy += ((p.Y - cy) * 700 - vy * 40) * dt; cx += vx * dt; cy += vy * dt; if (Math.Abs(p.X - cx) + Math.Abs(p.Y - cy) + (Math.Abs(vx) + Math.Abs(vy)) * .02 > .1) on = true; else { cx = p.X; cy = p.Y; vx = vy = 0; } } InvalidateVisual(); return on; }); Unloaded += (s, e) => run.Stop();
            MouseLeftButtonDown += (s, e) => { var p = e.GetPosition(this); int x = -1, y = -1; for (int i = 0; i < 9; i++) { double o = Off(i); if (p.X >= o && p.X < o + c) x = i; if (p.Y >= o && p.Y < o + c) y = i; } if (x >= 0 && y >= 0) Pick(y * 9 + x); };
        }
        double Off(int i) { return i * c + i / 3 * 6; } Point Of(int i) { return new Point(Off(i % 9), Off(i / 9)); }
        void Pick(int i) { if (At < 0 || !Motions.Any) { var p = Of(i); cx = p.X; cy = p.Y; } At = i; run.Go(); InvalidateVisual(); if (Picked != null) Picked(); }
        public void Go(int dx, int dy) { if (At < 0) { Pick(40); return; } Pick((At / 9 + dy + 9) % 9 * 9 + (At % 9 + dx + 9) % 9); }
        public void Show(Sudoku.Game x) { g = x; At = -1; win = -1; t = Motions.Any ? 0 : 9; if (Motions.Any) run.Go(); InvalidateVisual(); }
        public void Pop(int i) { if (!Motions.Any) return; pop[i] = 1.45; speed[i] = 0; run.Go(); } public void Win() { At = -1; if (Motions.Any) { win = 0; run.Go(); } }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, w)); if (g == null) return; int look = At >= 0 ? g.Now[At] : 0; for (int i = 0; i < 81; i++) { var p = Of(i); bool near = At >= 0 && (i / 9 == At / 9 || i % 9 == At % 9 || i / 27 == At / 27 && i % 9 / 3 == At % 9 / 3); d.DrawRoundedRectangle(look > 0 && g.Now[i] == look ? same : cell, null, new Rect(p.X + 1, p.Y + 1, c - 2, c - 2), 9, 9); if (near) d.DrawRoundedRectangle(line, null, new Rect(p.X + 1, p.Y + 1, c - 2, c - 2), 9, 9); }
            if (At >= 0) { var a = UI.Accent.Color; d.DrawRoundedRectangle(Mat.S(Color.FromArgb(0x40, a.R, a.G, a.B)), new Pen(UI.Accent, 2), new Rect(cx + 1, cy + 1, c - 2, c - 2), 9, 9); }
            for (int i = 0; i < 81; i++)
            {
                var p = Of(i); double x = p.X + c / 2, y = p.Y + c / 2, late = (i / 9 + i % 9) * .045, k = Math.Max(0, Math.Min(1, (t - late) / .4)); k = k >= 1 ? 1 : 1 + Math.Pow(2, -9 * k) * Math.Sin((k * 9 - .75) * 2.1); double jump = 0; if (win >= 0) { double q = Math.Sqrt(Math.Pow(i / 9 - 4, 2) + Math.Pow(i % 9 - 4, 2)) * .14, z = Math.Max(0, Math.Min(1, (win - q) / .7)); jump = Math.Sin(z * Math.PI); if (jump > 0) { var a = Money.Tones[(i / 9 + i % 9) % 7]; d.DrawRoundedRectangle(Mat.S(Color.FromArgb((byte)(jump * 170), a.R, a.G, a.B)), null, new Rect(p.X + 1, p.Y + 1, c - 2, c - 2), 9, 9); } }
                if (g.Now[i] > 0) { var f = new FormattedText(g.Now[i].ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 22, Sudoku.Clash(g.Now, i) && g.Given[i] == 0 ? bad : g.Given[i] > 0 ? ink : mine); double z = k * pop[i] * (1 + jump * .3); d.PushTransform(new ScaleTransform(z, z, x, y)); d.DrawText(f, new Point(x - f.Width / 2, y - f.Height / 2)); d.Pop(); }
                else for (int n = 1; n <= 9; n++) if ((g.Notes[i] >> n & 1) == 1) { var f = new FormattedText(n.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, light, 10, grey); d.DrawText(f, new Point(p.X + c * (.22 + (n - 1) % 3 * .28) - f.Width / 2, p.Y + c * (.22 + (n - 1) / 3 * .28) - f.Height / 2)); }
            }
        }
    }
}
