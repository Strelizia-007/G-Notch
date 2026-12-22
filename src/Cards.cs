using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

// Your own quiz cards in five boxes: one you knew moves up a box and comes back later, one you missed starts again.
// Saved in data\cards.txt: box, day it is due, front, back (tabs between). Box 0: a line without "=", kept as you wrote it and never asked.
static class Cards
{
    public class Card { public int Box = 1; public DateTime Due; public string Front = "", Back = ""; }
    static readonly int[] Wait = { 0, 1, 2, 4, 8, 16 }; static readonly string File_ = Path.Combine(Settings.DataDir, "cards.txt"); static List<Card> all;
    public static List<Card> All { get { if (all == null) all = File.Exists(File_) ? File.ReadAllLines(File_).Select(Read).Where(c => c != null).ToList() : new List<Card>(); return all; } }
    internal static Card Read(string line) { var p = line.Split('\t'); int b; DateTime d; return p.Length == 4 && int.TryParse(p[0], out b) && b >= 0 && b <= 5 && DateTime.TryParseExact(p[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? new Card { Box = b, Due = d, Front = p[2], Back = p[3] } : null; }
    internal static string Write(Card c) { return c.Box + "\t" + c.Due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + c.Front + "\t" + c.Back; }
    static void Save() { File.WriteAllLines(File_, All.Select(Write)); }

    public static string Text(IEnumerable<Card> l) { return string.Join(Environment.NewLine, l.Select(c => c.Box == 0 ? c.Front : c.Front + " = " + c.Back)); }
    // The text box is the whole pile. A card that was there before keeps its box and day.
    internal static List<Card> From(string text, IEnumerable<Card> before, DateTime today)
    {
        var old = new Dictionary<string, Card>(); foreach (var c in before) old[c.Front + "\t" + c.Back] = c; var l = new List<Card>(); var seen = new HashSet<string>();
        foreach (var raw in text.Split('\n'))
        {
            string s = raw.Replace('\t', ' ').Replace("\r", "").Trim(); if (s.Length == 0) continue; int i = s.IndexOf(" = "), skip = 3; if (i < 0) { i = s.IndexOf('='); skip = 1; }
            string f = i < 0 ? "" : s.Substring(0, i).Trim(), b = i < 0 ? "" : s.Substring(i + skip).Trim(); var c = f.Length == 0 || b.Length == 0 ? new Card { Box = 0, Due = today, Front = s } : new Card { Due = today, Front = f, Back = b };
            string key = c.Front + "\t" + c.Back; if (!seen.Add(key)) continue; Card was; l.Add(old.TryGetValue(key, out was) ? was : c);
        }
        return l;
    }
    public static void Keep(string text, IEnumerable<Card> before) { all = From(text, before, DateTime.Today); Save(); }

    internal static List<Card> Due(IEnumerable<Card> l, DateTime today, Random r) { return l.Where(c => c.Box > 0 && c.Due <= today).OrderBy(c => c.Due).ThenBy(c => c.Box).ThenBy(c => r.Next()).Take(10).ToList(); }
    public static List<Card> Round() { return Due(All, DateTime.Today, new Random()); }
    public static int Count { get { return All.Count(c => c.Box > 0); } } public static int Waiting { get { return All.Count(c => c.Box > 0 && c.Due <= DateTime.Today); } }
    internal static void Move(Card c, bool knew, DateTime today) { c.Box = knew ? Math.Min(5, c.Box + 1) : 1; c.Due = today.AddDays(Wait[c.Box]); }
    public static void Answer(Card c, bool knew) { Move(c, knew, DateTime.Today); Save(); }

    // one card at the end of a focus round, if you asked for that
    public static void Offer() { if (!Settings.Bool("cards.focus", false)) return; var one = Round().Take(1).ToList(); if (one.Count > 0) Notify.Own("germu.cards", one[0].Front, "Do you know it?", Tuple.Create<string, Action>("Show answer", () => App.Open(new QuizPanel(one, true)))); }
    public static IEnumerable<Orders.Order> Say(string low)
    {
        if (low.Length < 3 || !new[] { "quiz", "quiz me", "quiz cards", "flashcards" }.Any(w => w.StartsWith(low))) yield break;
        int n = Waiting; yield return new Orders.Order { Glyph = "\uE7BE", Text = n > 0 ? "Quiz me" : "Quiz cards", Kind = Count == 0 ? "Write your first ones" : n > 0 ? n + " due" : "Nothing due today", Act = () => { if (n > 0) App.Open(new QuizPanel(Round(), false)); else App.Open(new CardsPanel()); } };
    }
}

class CardsPanel : DropPanel
{
    public CardsPanel() : base(440)
    {
        Body.Children.Add(Kit.Title("Quiz cards")); var hint = UI.Text("One card a line, front = back. For example: chat = cat", 11.5, UI.Grey, FontWeights.Normal); hint.Margin = new Thickness(2, 0, 0, 6); Body.Children.Add(hint);
        var before = Cards.All.ToList(); var box = Kit.Input("Your cards. They save as you type"); box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.Height = 220; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; box.Text = Cards.Text(before); Body.Children.Add(box);
        var says = UI.Text("", 12, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(2, 8, 0, 8); Body.Children.Add(says); bool changed = false;
        Action paint = () => { int n = Cards.Count, odd = Cards.All.Count - n; says.Text = n == 0 && odd == 0 ? "No cards yet" : n + (n == 1 ? " card, " : " cards, ") + Cards.Waiting + " due today" + (odd == 0 ? "" : odd == 1 ? ". One line has no = in it" : ". " + odd + " lines have no = in them"); }; paint();
        Action keep = () => { if (!changed) return; changed = false; Cards.Keep(box.Text, before); }; var save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; save.Tick += (s, e) => { save.Stop(); keep(); paint(); };
        box.TextChanged += (s, e) => { changed = true; save.Stop(); save.Start(); }; Closed += (s, e) => { save.Stop(); keep(); };
        var row = new WrapPanel(); Body.Children.Add(row); var go = Kit.Pill("Quiz me", () => { keep(); paint(); if (Cards.Waiting == 0) { if (Cards.Count > 0) says.Text = "Nothing due today. The next one comes " + BigDays.In((Cards.All.Where(c => c.Box > 0).Min(c => c.Due) - DateTime.Today).Days); return; } Close(); App.Open(new QuizPanel(Cards.Round(), false)); }); go.Background = UI.Accent; ((TextBlock)go.Child).Foreground = UI.OnAccent; row.Children.Add(go);
        Border after = null; Action mark = () => { bool on = Settings.Bool("cards.focus", false); after.Background = on ? (System.Windows.Media.Brush)UI.Accent : UI.Tile; ((TextBlock)after.Child).Foreground = on ? UI.OnAccent : UI.White; };
        after = Kit.Pill("One after focus", () => { Settings.Set("cards.focus", !Settings.Bool("cards.focus", false)); mark(); }); after.ToolTip = "Offers one card at the end of each focus round"; mark(); row.Children.Add(after); Loaded += (s, e) => { box.Focus(); box.CaretIndex = box.Text.Length; };
    }
}

class QuizPanel : DropPanel
{
    readonly List<Cards.Card> left; readonly HashSet<Cards.Card> missed = new HashSet<Cards.Card>(); readonly int all; int knew; bool open;
    readonly TextBlock front = UI.Text("", 24, UI.White, FontWeights.SemiBold), back = UI.Text("", 18, UI.Accent, FontWeights.Normal), count = UI.Text("", 12, UI.Grey, FontWeights.Normal); readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 12, 0, 0) };
    public QuizPanel(List<Cards.Card> round, bool shown) : base(420)
    {
        left = round; all = round.Count; open = shown; var head = new DockPanel(); DockPanel.SetDock(count, System.Windows.Controls.Dock.Right); count.VerticalAlignment = VerticalAlignment.Top; head.Children.Add(count); head.Children.Add(Kit.Title("Quiz")); Body.Children.Add(head);
        foreach (var t in new[] { front, back }) { t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; } back.Margin = new Thickness(0, 12, 0, 0);
        Body.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(20, 24, 20, 24), MinHeight = 150, Child = new ScrollViewer { MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalAlignment = VerticalAlignment.Center, Content = new StackPanel { Children = { front, back } } } }); Body.Children.Add(buttons);
        PreviewKeyDown += (s, e) =>
        {
            if (left.Count == 0) { if (e.Key == Key.Enter || e.Key == Key.Space) Close(); return; }
            if (!open && (e.Key == Key.Space || e.Key == Key.Enter)) { open = true; Paint(); } else if (open && (e.Key == Key.Right || e.Key == Key.Enter)) Say(true); else if (open && e.Key == Key.Left) Say(false); else return; e.Handled = true;
        };
        Paint();
    }
    // a missed card comes round again until you know it, but only the first answer counts for its box
    void Say(bool ok) { var c = left[0]; left.RemoveAt(0); if (!missed.Contains(c)) { Cards.Answer(c, ok); if (ok) knew++; } if (!ok) { missed.Add(c); left.Add(c); } if (left.Count == 0) Diary.Add(0, 0, 0, 1); open = false; Paint(); }
    void Paint()
    {
        buttons.Children.Clear(); Action<string, Action, bool> add = (s, a, main) => { var b = Kit.Pill(s, a); if (main) { b.Background = UI.Accent; ((TextBlock)b.Child).Foreground = UI.OnAccent; } buttons.Children.Add(b); };
        if (left.Count == 0) { count.Text = ""; front.Text = all == 0 ? "Nothing due today" : knew == all ? "All " + (all == 1 ? "done" : all + " known") : "You knew " + knew + " of " + all; back.Text = knew == all ? "" : "The others come back tomorrow"; back.Visibility = knew == all ? Visibility.Collapsed : Visibility.Visible; int more = Cards.Waiting; if (more > 0) add("Next round, " + more + " due", () => { Close(); App.Open(new QuizPanel(Cards.Round(), false), false); }, false); add("Done", Close, true); return; }
        count.Text = left.Count + " left"; front.Text = left[0].Front; back.Text = left[0].Back; back.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open) add("Show answer", () => { open = true; Paint(); }, true); else { add("Again", () => Say(false), false); add("Got it", () => Say(true), true); }
    }
    internal QuizPanel Try() { open = true; Paint(); return this; }   // for the pictures --render makes
}
