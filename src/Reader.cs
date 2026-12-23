using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Reading without moving your eyes: one word at a time in the same place, held longer when it is long or ends a sentence.
static class Reader
{
    // words as they are shown: a very long one in two parts, a lone dash with the word before it
    internal static List<string> Words(string s) { var l = new List<string>(); foreach (string w in Regex.Split(s.Trim(), @"\s+")) { if (w.Length == 0) continue; if (l.Count > 0 && Regex.IsMatch(w, @"^[-\u2013\u2014]+$")) { l[l.Count - 1] += " " + w; continue; } string x = w; while (x.Length > 16 && !x.Contains("://")) { int at = x.IndexOf('-', 4); int cut = at > 0 && at < 15 ? at + 1 : 12; l.Add(x.Substring(0, cut) + (at > 0 && at < 15 ? "" : "-")); x = x.Substring(cut); } l.Add(x.Length > 40 ? x.Substring(0, 39) + "\u2026" : x); } return l; }
    // the letter the eye rests on: a little left of the middle
    internal static int Pivot(string w) { int a = 0; while (a < w.Length - 1 && !char.IsLetterOrDigit(w[a])) a++; int n = 0; while (a + n < w.Length && (char.IsLetterOrDigit(w[a + n]) || w[a + n] == '\'' || w[a + n] == '\u2019' || w[a + n] == '-')) n++; return Math.Min(w.Length - 1, a + (n <= 1 ? 0 : n <= 5 ? 1 : n <= 9 ? 2 : n <= 13 ? 3 : 4)); }
    // how long a word stays, in words of ordinary length
    internal static double Hold(string w) { double k = w.Length > 12 ? 1.5 : w.Length > 8 ? 1.2 : w.Length < 3 ? .85 : 1; char c = w[w.Length - 1]; if (c == '"' || c == ')' || c == '\u201D') c = w.Length > 1 ? w[w.Length - 2] : c; return k + (".!?\u2026".IndexOf(c) >= 0 ? 1.3 : ",;:\u2014\u2013".IndexOf(c) >= 0 ? .6 : 0) + (w.Any(char.IsDigit) ? .3 : 0); }
    internal static string Copied() { try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch (Exception) { return ""; } }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(speed read(er|ing)?|read fast|fast read(er|ing)?|rsvp)$", RegexOptions.IgnoreCase)) { string t = Copied(); int n = Words(t.Length > 400000 ? t.Substring(0, 400000) : t).Count; yield return new Orders.Order { Glyph = "\uE7BC", Text = "Speed reader", Kind = n > 3 ? n.ToString("#,0") + " words copied" : "Copy a text first", Act = () => App.Open(new ReaderPanel(t)) }; } }
}

class ReaderPanel : DropPanel
{
    const double Wide = 596; readonly Stage stage = new Stage(); readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.SemiBold), pace = UI.Text("", 12.5, UI.White, FontWeights.SemiBold); readonly TextBox box = Kit.Input("Paste a text here"); readonly TextBlock play; List<string> words = new List<string>(); double[] ends = new double[0]; int at; double wait; bool on; readonly SpringRun run;
    public ReaderPanel(string text) : base(652)
    {
        Title = "Speed reader"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; var b = new StackPanel { Orientation = Orientation.Horizontal }; b.Children.Add(UI.IconButton("\uE738", 11, () => Faster(-25), "Slower")); pace.VerticalAlignment = VerticalAlignment.Center; pace.MinWidth = 104; pace.TextAlignment = TextAlignment.Center; b.Children.Add(pace); b.Children.Add(UI.IconButton("\uE710", 11, () => Faster(25), "Faster")); DockPanel.SetDock(b, Dock.Right); head.Children.Add(b); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(stage); stage.MouseLeftButtonDown += (s, e) => { double y = e.GetPosition(stage).Y; if (y > stage.Height - 22 && words.Count > 0) { at = Math.Min(words.Count - 1, (int)(e.GetPosition(stage).X / stage.Width * words.Count)); wait = 0; Look(); } else Turn(); };
        var foot = new DockPanel { Margin = new Thickness(0, 11, 0, 0) }; var ways = new StackPanel { Orientation = Orientation.Horizontal }; var p = Kit.Pill("Start", Turn); play = (TextBlock)p.Child; ways.Children.Add(p); ways.Children.Add(Kit.Pill("Sentence back", Back)); ways.Children.Add(Kit.Pill("What I copied", () => Take(Reader.Copied()))); foot.Children.Add(ways); says.HorizontalAlignment = HorizontalAlignment.Right; says.VerticalAlignment = VerticalAlignment.Center; foot.Children.Add(says); Body.Children.Add(foot); box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.Height = 96; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; box.Margin = new Thickness(0, 10, 0, 0); box.TextChanged += (s, e) => { if (box.IsKeyboardFocused) Take(box.Text); }; Body.Children.Add(box);
        run = new SpringRun(dt => { if (!on) return false; wait -= dt; if (wait > 0) return true; if (at + 1 >= words.Count) { Stop(); at = 0; says.Text = "The end"; return false; } at++; wait = Math.Max(wait, -.1) + Each(at); Look(); return on; }); Closed += (s, e) => { on = false; run.Stop(); }; Focusable = true; Loaded += (s, e) => { if (words.Count > 3) Focus(); else box.Focus(); };
        PreviewKeyDown += (s, e) => { if (box.IsKeyboardFocused) return; if (e.Key == Key.Space) Turn(); else if (e.Key == Key.Up) Faster(25); else if (e.Key == Key.Down) Faster(-25); else if (e.Key == Key.Left) Back(); else return; e.Handled = true; }; Take(text ?? "");
    }
    static double Pace { get { return Settings.Num("reader.pace", 300, 100, 1000); } } double Each(int i) { return 60 / Pace * Reader.Hold(words[i]); }
    void Take(string t) { on = false; if (t.Length > 400000) t = t.Substring(0, 400000); words = Reader.Words(t); if (words.Count < 4) words.Clear(); at = 0; if (box.Text != t && !box.IsKeyboardFocused) box.Text = words.Count > 0 ? t : ""; double sum = 0; ends = words.Select(w => sum += Reader.Hold(w)).ToArray(); Look(); play.Text = "Start"; }
    void Faster(int n) { Settings.Set("reader.pace", Math.Max(100, Math.Min(1000, Pace + n))); Look(); }
    void Stop() { on = false; play.Text = at > 0 && at + 1 < words.Count ? "Go on" : "Start"; Look(); } void Turn() { if (words.Count == 0) { box.Focus(); return; } if (on) { Stop(); return; } Focus(); on = true; wait = Each(at) + .35; play.Text = "Pause"; run.Go(); }
    // to the start of this sentence, or of the one before when it has only just begun
    void Back() { int i = Math.Max(0, at - 3); while (i > 0 && !Regex.IsMatch(words[i - 1], @"[.!?\u2026][""')\u201D]?$")) i--; at = i; wait = .5; Look(); }
    void Look() { pace.Text = Pace + " a minute"; stage.Set(words.Count == 0 ? "" : words[at], words.Count == 0 ? 0 : (at + 1) / (double)words.Count); if (words.Count == 0) { says.Text = ""; return; } double left = (ends[ends.Length - 1] - (at == 0 ? 0 : ends[at - 1])) * 60 / Pace; says.Text = (at + 1).ToString("#,0") + " of " + words.Count.ToString("#,0") + " \u00B7 " + (left >= 60 ? Math.Round(left / 60) + " min left" : Math.Ceiling(left) + " s left"); }
    internal void Try(string t, int i) { Take(t); at = i; Look(); }   // for pictures

    class Stage : FrameworkElement
    {
        string word = ""; double part; static readonly Typeface face = new Typeface(new FontFamily("Georgia, Cambria"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Brush ground = Mat.F(new LinearGradientBrush(Color.FromArgb(0x50, 0, 0, 0), Color.FromArgb(0x28, 0, 0, 0), 90)), faint = Mat.S(Color.FromArgb(0x30, 255, 255, 255)); public Stage() { Width = Wide; Height = 168; HorizontalAlignment = HorizontalAlignment.Left; Cursor = Cursors.Hand; } public void Set(string w, double p) { word = w; part = p; InvalidateVisual(); }
        static FormattedText T(string s, double size, Brush b) { return new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, b); }
        protected override void OnRender(DrawingContext d)
        {
            double w = Width, h = Height, x = w * .38, y = h / 2 - 6; d.DrawRoundedRectangle(ground, new Pen(faint, 1), new Rect(.5, .5, w - 1, h - 1), 22, 22); d.DrawRectangle(faint, null, new Rect(x - 1, 20, 2, 20)); d.DrawRectangle(faint, null, new Rect(x - 1, h - 52, 2, 20)); d.DrawRoundedRectangle(faint, null, new Rect(18, h - 14, w - 36, 4), 2, 2); if (part > 0) d.DrawRoundedRectangle(UI.Accent, null, new Rect(18, h - 14, Math.Max(4, (w - 36) * part), 4), 2, 2); if (word.Length == 0) { var e = T("Copy a text, then open this", 19, UI.Grey); d.DrawText(e, new Point((w - e.Width) / 2, y - e.Height / 2)); return; }
            int k = Reader.Pivot(word); double size = 44; FormattedText a, b, c; do { a = T(word.Substring(0, k), size, Brushes.White); b = T(word.Substring(k, 1), size, Hot); c = T(word.Substring(k + 1), size, Brushes.White); size -= 3; } while (size > 14 && (a.WidthIncludingTrailingWhitespace + b.Width / 2 > x - 16 || b.Width / 2 + c.Width > w - x - 16)); double top = y - a.Height / 2, left = x - b.WidthIncludingTrailingWhitespace / 2; d.DrawText(b, new Point(left, top)); d.DrawText(a, new Point(left - a.WidthIncludingTrailingWhitespace, top)); d.DrawText(c, new Point(left + b.WidthIncludingTrailingWhitespace, top));
        }
        static readonly Brush Hot = Mat.S(Color.FromRgb(0xFF, 0x6B, 0x5E));
    }
}
