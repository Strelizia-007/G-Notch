using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// A board with three columns for what is to do, under way and done. In data\board.txt, top to bottom.
static class Kanban
{
    public class Card { public int Column, Tone; public string Text = ""; } public static readonly string[] Columns = { "To do", "Doing", "Done" }; public const int Most = 60;
    public static readonly Color[] Tones = { Color.FromRgb(0x6B, 0x73, 0x84), Color.FromRgb(0x4F, 0x9D, 0xF0), Color.FromRgb(0x5F, 0xC0, 0x8A), Color.FromRgb(0xF4, 0xB4, 0x3E), Color.FromRgb(0xF0, 0x6A, 0xA0), Color.FromRgb(0x9A, 0x7B, 0xF0) };
    static readonly string File_ = Path.Combine(Settings.DataDir, "board.txt"); static List<Card> all; public static event Action Changed;
    public static List<Card> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(c => c != null).ToList()); } }
    internal static string Write(Card c) { return c.Column + "\t" + c.Tone + "\t" + Regex.Replace(c.Text, @"\s+", " ").Trim(); }
    internal static Card Read(string s) { var p = s.Split(new[] { '\t' }, 3); int c, t; return p.Length == 3 && int.TryParse(p[0], out c) && c >= 0 && c < 3 && int.TryParse(p[1], out t) && t >= 0 && t < Tones.Length && p[2].Trim().Length > 0 ? new Card { Column = c, Tone = t, Text = p[2] } : null; }
    public static void Save() { Settings.Write(File_, All.Select(Write)); if (Changed != null) Changed(); }
    public static bool Add(string text) { if (text.Trim().Length == 0) return false; if (All.Count >= Most) { Osd.Show("\uE783", "The board is full. Clear Done first", -1); return false; } All.Add(new Card { Text = text.Trim() }); Save(); return true; }
    // puts a card at this place of a column; place counts the other cards of it
    internal static void Move(List<Card> l, Card c, int column, int place) { l.Remove(c); c.Column = column; var there = l.Where(x => x.Column == column).ToList(); if (place >= there.Count) l.Add(c); else l.Insert(l.IndexOf(there[Math.Max(0, place)]), c); }
    public static string State { get { int d = All.Count(c => c.Column == 1), t = All.Count(c => c.Column == 0); return t + d == 0 ? "Nothing on it" : t + " to do, " + d + " doing"; } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(board|kanban|task board|my board)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uF0E2", Text = "Board", Kind = State, Act = () => App.Open(new KanbanPanel()) };
        var m = Regex.Match(q, "^board (.+)$", RegexOptions.IgnoreCase); if (m.Success) { string t = m.Groups[1].Value.Trim(); yield return new Orders.Order { Glyph = "\uE710", Text = "Put on the board: " + t, Kind = "To do", Act = () => { if (Add(t)) Osd.Show("\uF0E2", "On the board", -1); } }; }
    }
}

class KanbanPanel : DropPanel
{
    const double Wide = 212, Gap = 12, Top = 38; readonly Canvas space = new Canvas { Width = Wide * 3 + Gap * 2, ClipToBounds = false }; readonly List<Tile> tiles = new List<Tile>(); readonly Border[] beds = new Border[3]; readonly TextBlock[] counts = new TextBlock[3]; readonly SpringRun run; readonly ScrollViewer view; Tile held; Point grab; bool moved;
    public KanbanPanel() : base(Wide * 3 + Gap * 2 + 60)
    {
        Title = "Board"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var clear = Kit.Pill("Clear Done", () => { if (Kanban.All.RemoveAll(c => c.Column == 2) > 0) { Kanban.Save(); } }); DockPanel.SetDock(clear, Dock.Right); head.Children.Add(clear); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head);
        for (int i = 0; i < 3; i++) { beds[i] = new Border { Width = Wide, Background = Mat.S(Color.FromArgb(0x12, 255, 255, 255)), BorderBrush = Mat.S(Color.FromArgb(0x18, 255, 255, 255)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20) }; Canvas.SetLeft(beds[i], i * (Wide + Gap)); space.Children.Add(beds[i]); var t = UI.Text(Kanban.Columns[i], 13, UI.White, FontWeights.SemiBold); Canvas.SetLeft(t, i * (Wide + Gap) + 14); Canvas.SetTop(t, 11); space.Children.Add(t); counts[i] = UI.Text("", 12, UI.Grey, FontWeights.SemiBold); counts[i].Width = 40; counts[i].TextAlignment = TextAlignment.Right; Canvas.SetLeft(counts[i], i * (Wide + Gap) + Wide - 54); Canvas.SetTop(counts[i], 12); space.Children.Add(counts[i]); }
        view = new ScrollViewer { Content = space, MaxHeight = 470, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) }; Body.Children.Add(view); var box = Kit.Input("Something to do, then Enter"); box.Margin = new Thickness(0, 12, 0, 0); box.MaxLength = 200; Body.Children.Add(box); box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; if (Kanban.Add(box.Text)) box.Text = ""; }; var tip = UI.Text("Drag a card to move it. Right-click it for its colour, or to change it.", 11.5, UI.Grey, FontWeights.Normal); tip.Margin = new Thickness(4, 7, 0, 0); Body.Children.Add(tip);
        run = new SpringRun(dt => { bool on = false; foreach (var t in tiles) on |= t.Step(dt, t == held); return on || held != null; }); Kanban.Changed += Fill; Closed += (s, e) => { Kanban.Changed -= Fill; run.Stop(); }; Loaded += (s, e) => { box.Focus(); Lay(false); if (Motions.Any) foreach (var t in tiles) { t.Y -= 26; t.O = 0; } run.Go(); }; Fill();
    }
    void Fill()
    {
        foreach (var t in tiles.Where(t => !Kanban.All.Contains(t.Card)).ToList()) { tiles.Remove(t); space.Children.Remove(t); if (held == t) held = null; } foreach (var c in Kanban.All.Where(c => !tiles.Any(t => t.Card == c)).ToList()) { var t = new Tile(c, Wide - 16); tiles.Add(t); space.Children.Add(t); Hear(t); t.Fresh = IsLoaded; } Lay(true);
    }
    // each card's place from the order of the list; the held one leaves its gap where it would fall
    void Lay(bool soft) { double most = 120; for (int i = 0; i < 3; i++) { double y = Top; int n = 0; foreach (var c in Kanban.All.Where(c => c.Column == i)) { var t = tiles.FirstOrDefault(x => x.Card == c); if (t == null) continue; t.ToX = i * (Wide + Gap) + 8; t.ToY = y; y += t.High + 7; n++; if (t.Fresh) { t.X = t.ToX; t.Y = t.ToY + 30; t.O = 0; t.Fresh = false; } if (!soft || !Motions.Any) t.Snap(); } counts[i].Text = n.ToString(); most = Math.Max(most, y + 6); } space.Height = most; foreach (var b in beds) b.Height = most; if (IsLoaded) run.Go(); }
    void Hear(Tile t)
    {
        t.MouseLeftButtonDown += (s, e) => { held = t; moved = false; grab = e.GetPosition(t); t.CaptureMouse(); Panel.SetZIndex(t, 9); run.Go(); e.Handled = true; }; t.MouseMove += (s, e) => { if (held != t) return; var p = e.GetPosition(space); double x = p.X - grab.X, y = p.Y - grab.Y; if (!moved && Math.Abs(x - t.X) + Math.Abs(y - t.Y) < 5) return; moved = true; t.ToX = x; t.ToY = y; int col = Math.Max(0, Math.Min(2, (int)Math.Floor((p.X + Gap / 2) / (Wide + Gap)))); double mid = y + t.High / 2; int place = tiles.Where(k => k != t && k.Card.Column == col).Count(k => k.ToY + k.High / 2 < mid); var there = Kanban.All.Where(c => c.Column == col).ToList(); if (t.Card.Column == col && there.IndexOf(t.Card) == place) return; Kanban.Move(Kanban.All, t.Card, col, place); Lay(true); t.ToX = x; t.ToY = y; };
        t.LostMouseCapture += (s, e) => { if (held != t) return; held = null; Panel.SetZIndex(t, 0); if (moved) Kanban.Save(); Lay(true); }; t.MouseLeftButtonUp += (s, e) => t.ReleaseMouseCapture();
        t.MouseRightButtonUp += (s, e) => { e.Handled = true; Hold = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K + 6) { Down = true, Owner = this }.Header(t.Card.Text.Length > 30 ? t.Card.Text.Substring(0, 29) + "\u2026" : t.Card.Text); m.Item("\uE790", "Another colour", () => { t.Card.Tone = (t.Card.Tone + 1) % Kanban.Tones.Length; t.Paint(); Kanban.Save(); }).Item("\uE70F", "Change the words", () => t.Edit(() => { if (t.Card.Text.Trim().Length == 0) Kanban.All.Remove(t.Card); Kanban.Save(); })).Item("\uE74D", "Delete", () => { Kanban.All.Remove(t.Card); Kanban.Save(); }); m.Closed += (o, a) => { Hold = false; Activate(); }; m.Show(); };
    }
    class Tile : Border
    {
        public readonly Kanban.Card Card; public double X, Y, ToX, ToY, O = 1; double vx, vy, lift, tilt; public bool Fresh; readonly TextBlock words; readonly TranslateTransform at = new TranslateTransform(); readonly RotateTransform turn = new RotateTransform(); readonly ScaleTransform size = new ScaleTransform(1, 1); readonly double wide;
        public double High { get { return DesiredSize.Height; } }
        public Tile(Kanban.Card c, double w) { Card = c; wide = w; Width = w; CornerRadius = new CornerRadius(14); BorderThickness = new Thickness(1); BorderBrush = Mat.S(Color.FromArgb(0x30, 255, 255, 255)); Padding = new Thickness(12, 10, 10, 11); Cursor = Cursors.Hand; words = UI.Text(c.Text, 13, UI.White, FontWeights.SemiBold); words.TextWrapping = TextWrapping.Wrap; Child = words; RenderTransformOrigin = new Point(.5, .5); RenderTransform = new TransformGroup { Children = { size, turn, at } }; System.Windows.Automation.AutomationProperties.SetName(this, c.Text); Paint(); Size_(); }
        void Size_() { Measure(new Size(wide, 900)); } public void Paint() { var t = Kanban.Tones[Card.Tone]; Background = Mat.Down(Theme.Shade(t, .06, 235), Theme.Shade(t, -.28, 235)); }
        public void Snap() { X = ToX; Y = ToY; vx = vy = tilt = 0; Put(); } void Put() { at.X = X; at.Y = Y; size.ScaleX = size.ScaleY = 1 + lift * .05; turn.Angle = tilt; Opacity = Math.Min(1, O); }
        public bool Step(double dt, bool held) { double k = held ? 1100 : 330, f = held ? 52 : 25; vx += ((ToX - X) * k - vx * f) * dt; vy += ((ToY - Y) * k - vy * f) * dt; X += vx * dt; Y += vy * dt; lift += ((held ? 1 : 0) - lift) * Math.Min(1, dt * 14); double lean = held ? Math.Max(-9, Math.Min(9, vx * .011)) : 0; tilt += (lean - tilt) * Math.Min(1, dt * 12); O = Math.Min(1, O + dt * 5); bool on = Math.Abs(ToX - X) + Math.Abs(ToY - Y) + (Math.Abs(vx) + Math.Abs(vy)) * .02 > .1 || O < 1 || !held && lift > .01 || Math.Abs(tilt) > .05; if (!on && !held) { lift = tilt = 0; X = ToX; Y = ToY; vx = vy = 0; } Put(); return on; }
        public void Edit(Action done) { var box = new TextBox { Text = Card.Text, TextWrapping = TextWrapping.Wrap, MaxLength = 200, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White, CaretBrush = Brushes.White, FontSize = 13, Padding = new Thickness(0) }; bool over = false; Action end = () => { if (over) return; over = true; Card.Text = box.Text.Trim(); words.Text = Card.Text; Child = words; Size_(); done(); }; Child = box; box.Loaded += (s, e) => { box.Focus(); box.SelectAll(); }; box.LostKeyboardFocus += (s, e) => end(); box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; end(); } }; }
    }
}
