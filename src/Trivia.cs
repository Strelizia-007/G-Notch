using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Ten questions from the Open Trivia Database (opentdb.com, CC BY-SA 4.0), asked for when a round begins. Keys 1 to 4 answer too.
static class Trivia
{
    public class Ask { public string Text, Right; public List<string> All; public int Level; }
    public static readonly string[] Names = { "Anything", "General", "Science", "Computers", "Geography", "History", "Animals", "Films", "Music", "Sports", "Books" }; public static readonly int[] Ids = { 0, 9, 17, 18, 22, 23, 27, 11, 12, 21, 10 }; public static readonly int[] Looks = { 0x2728, 0x1F4A1, 0x1F52C, 0x1F4BB, 0x1F30D, 0x1F3DB, 0x1F981, 0x1F3AC, 0x1F3B8, 0x26BD, 0x1F4DA };
    internal static List<Ask> Read(string json, Random r)
    {
        var l = new List<Ask>(); object o; var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); if (!d.TryGetValue("response_code", out o) || Convert.ToInt32(o) != 0 || !d.TryGetValue("results", out o)) return l; Func<object, string> s = x => Uri.UnescapeDataString((string)x ?? "").Trim();
        foreach (Dictionary<string, object> q in (ArrayList)o) { var a = new Ask { Text = s(q["question"]), Right = s(q["correct_answer"]), Level = Array.IndexOf(new[] { "easy", "medium", "hard" }, s(q["difficulty"])) }; a.All = ((ArrayList)q["incorrect_answers"]).Cast<object>().Select(s).Concat(new[] { a.Right }).Distinct().OrderBy(x => r.Next()).ToList(); if (a.All.Count > 1 && a.Text.Length > 0) l.Add(a); } return l.OrderBy(a => a.Level).ToList();
    }
    static DateTime last; public static async Task<List<Ask>> Get(int kind)
    {
        var wait = last.AddSeconds(5.2) - DateTime.UtcNow; if (wait > TimeSpan.Zero) await Task.Delay(wait); last = DateTime.UtcNow;   // they ask for five seconds between two rounds
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) }) return Read(await http.GetStringAsync("https://opentdb.com/api.php?amount=10&type=multiple&encode=url3986" + (Ids[kind] > 0 ? "&category=" + Ids[kind] : "")), new Random());
    }
    // quicker answers and harder questions are worth more
    internal static int Points(int level, double seconds) { return (Math.Max(0, level) + 1) * 100 + (int)Math.Round(Math.Max(0, 1 - seconds / 20) * 100); }
}

class TriviaPanel : DropPanel
{
    readonly Grid stage = new Grid(); readonly TextBlock score = UI.Text("", 15, UI.White, FontWeights.SemiBold); readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; List<Trivia.Ask> round; int at, points, right, shown; bool open; DateTime asked; readonly List<Border> rows = new List<Border>(); int kind; readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; Border time;
    public TriviaPanel() : base(470)
    {
        Title = "Trivia"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(score, Dock.Right); head.Children.Add(score); head.Children.Add(dots); Body.Children.Add(head); Body.Children.Add(stage); PreviewKeyDown += (s, e) => { int n = e.Key >= Key.D1 && e.Key <= Key.D4 ? e.Key - Key.D1 : e.Key >= Key.NumPad1 && e.Key <= Key.NumPad4 ? e.Key - Key.NumPad1 : -1; if (n >= 0 && open && n < rows.Count) { e.Handled = true; Answer(n); } }; Focusable = true; Loaded += (s, e) => Focus(); t.Tick += (s, e) => { if (time != null) time.Width = Math.Max(0, 1 - (DateTime.UtcNow - asked).TotalSeconds / 20) * 434; }; Closed += (s, e) => { t.Stop(); round = null; }; Menu_();
    }
    void Put(FrameworkElement e) { shown++; var old = stage.Children.Cast<FrameworkElement>().ToList(); stage.Children.Add(e); if (!Motions.Full || old.Count == 0) { foreach (var o in old) stage.Children.Remove(o); return; } foreach (var o in old) { var x = o; x.IsHitTestVisible = false; var m = new TranslateTransform(); x.RenderTransform = m; var go = new DoubleAnimation(-500, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; go.Completed += (s, a) => stage.Children.Remove(x); m.BeginAnimation(TranslateTransform.XProperty, go); } var i = new TranslateTransform(500, 0); e.RenderTransform = i; i.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(500, 0, TimeSpan.FromMilliseconds(460)) { BeginTime = TimeSpan.FromMilliseconds(90), EasingFunction = new BackEase { Amplitude = .3, EasingMode = EasingMode.EaseOut } }); }
    void Menu_()
    {
        t.Stop(); open = false; score.Text = ""; dots.Children.Clear(); dots.Children.Add(Kit.Title("Trivia")); int best = (int)Settings.Num("trivia.best", 0); var p = new StackPanel(); var says = UI.Text("Ten questions. Quick answers and hard ones count more." + (best > 0 ? " Your best is " + best.ToString("#,0") + "." : ""), 12.5, UI.Grey, FontWeights.Normal); says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(3, 0, 0, 10); p.Children.Add(says); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -8, 0) };
        for (int i = 0; i < Trivia.Names.Length; i++) { int k = i; var n = UI.Text(Trivia.Names[i], 13, UI.White, FontWeights.SemiBold); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 7, 0, 0); var pic = Emoji.Picture(Trivia.Looks[i], 32); pic.HorizontalAlignment = HorizontalAlignment.Center; var b = UI.Clickable(new StackPanel { Margin = new Thickness(6, 13, 6, 11), Children = { pic, n } }, 18, () => Begin(k), null); b.Background = UI.Tile; b.Margin = new Thickness(0, 0, 8, 8); g.Children.Add(b); } p.Children.Add(g); var from = UI.Text("Questions from opentdb.com, in English", 11, UI.Grey, FontWeights.Normal); from.Margin = new Thickness(3, 4, 0, 0); p.Children.Add(from); Put(p);
    }
    async void Begin(int k)
    {
        kind = k; var w = UI.Text("Shuffling the cards\u2026", 14, UI.Grey, FontWeights.Normal); w.Margin = new Thickness(4, 40, 0, 60); w.HorizontalAlignment = HorizontalAlignment.Center; Put(w); int mine = shown; List<Trivia.Ask> l = null; try { l = await Trivia.Get(k); } catch (Exception e) { App.Log("trivia: " + e.Message); } if (mine != shown || !IsVisible) return; if (l == null || l.Count == 0) { Menu_(); Osd.Show("\uE783", "No questions came. Are you online?", -1); return; } Play(l);
    }
    internal void Play(List<Trivia.Ask> l) { round = l; at = points = right = 0; dots.Children.Clear(); foreach (var q in l) dots.Children.Add(new Border { Width = 22, Height = 6, CornerRadius = new CornerRadius(3), Background = UI.B(0x30FFFFFF), Margin = new Thickness(0, 0, 5, 0) }); Next(); }
    void Next()
    {
        if (round == null) return; if (at >= round.Count) { Done(); return; } var q = round[at]; score.Text = points.ToString("#,0"); rows.Clear(); var p = new StackPanel(); var lv = UI.Text(new[] { "Easy", "Medium", "Hard" }[Math.Max(0, q.Level)], 11.5, q.Level == 2 ? UI.B(0xFFFF8A7A) : q.Level == 1 ? UI.B(0xFFFFC94D) : UI.B(0xFF6BD89A), FontWeights.SemiBold); lv.Margin = new Thickness(3, 0, 0, 4); p.Children.Add(lv); var text = UI.Text(q.Text, 18, UI.White, FontWeights.SemiBold); text.TextWrapping = TextWrapping.Wrap; text.LineHeight = 25; text.MinHeight = 56; text.Margin = new Thickness(3, 0, 3, 12); p.Children.Add(text); time = new Border { Height = 3, Width = 434, CornerRadius = new CornerRadius(1.5), Background = UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) }; p.Children.Add(time);
        for (int i = 0; i < q.All.Count; i++) { int n = i; var d = new DockPanel { Margin = new Thickness(12, 11, 12, 11) }; var no = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(8), Background = UI.B(0x30FFFFFF), Margin = new Thickness(0, 0, 11, 0), Child = Middle(UI.Text((i + 1).ToString(), 12, UI.White, FontWeights.SemiBold)) }; d.Children.Add(no); var a = UI.Text(q.All[i], 14.5, UI.White, FontWeights.Normal); a.TextWrapping = TextWrapping.Wrap; a.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(a); var b = UI.Clickable(d, 16, () => Answer(n), null); b.Background = UI.Tile; b.Margin = new Thickness(0, 0, 0, 7); rows.Add(b); p.Children.Add(b); } Put(p); asked = DateTime.UtcNow; open = true; t.Start();
    }
    static TextBlock Middle(TextBlock x) { x.HorizontalAlignment = HorizontalAlignment.Center; x.VerticalAlignment = VerticalAlignment.Center; return x; }
    void Answer(int n)
    {
        if (!open || round == null) return; open = false; t.Stop(); var q = round[at]; bool ok = q.All[n] == q.Right; int good = q.All.IndexOf(q.Right); if (ok) { right++; points += Trivia.Points(q.Level, (DateTime.UtcNow - asked).TotalSeconds); score.Text = points.ToString("#,0"); if (Motions.Any) Mat.Pop(score, 0); } ((Border)dots.Children[at]).Background = ok ? UI.B(0xFF45D07A) : UI.B(0xFFFF6B62); foreach (var r in rows) r.IsHitTestVisible = false; rows[good].Background = UI.B(0x9034B868); if (!ok) { rows[n].Background = UI.B(0x90D8483E); Shake(rows[n]); } else if (Motions.Full) { rows[good].RenderTransformOrigin = new Point(.5, .5); var z = new ScaleTransform(1, 1); rows[good].RenderTransform = z; var a = new DoubleAnimation(1.045, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 5 } }; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
        at++; var w = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ok ? 1000 : 2000) }; int mine = shown; w.Tick += (s, e) => { w.Stop(); if (IsLoaded && mine == shown) Next(); }; w.Start();
    }
    static void Shake(FrameworkElement e) { if (!Motions.Any) return; var m = new TranslateTransform(); e.RenderTransform = m; var a = new DoubleAnimationUsingKeyFrames(); double[] x = { 0, -9, 8, -6, 4, -2, 0 }; for (int i = 0; i < x.Length; i++) a.KeyFrames.Add(new EasingDoubleKeyFrame(x[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 55)))); m.BeginAnimation(TranslateTransform.XProperty, a); }
    void Done()
    {
        int best = (int)Settings.Num("trivia.best", 0); if (points > best) Settings.Set("trivia.best", points); var p = new StackPanel { Margin = new Thickness(0, 8, 0, 4) }; var pic = Emoji.Picture(right >= 9 ? 0x1F3C6 : right >= 6 ? 0x1F389 : right >= 3 ? 0x1F44D : 0x1F4AA, 72); pic.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(pic); foreach (var x in new[] { UI.Text(right + " of " + round.Count, 30, UI.White, FontWeights.SemiBold), UI.Text(points.ToString("#,0") + " points" + (points > best && best > 0 ? ", your new best!" : best > points ? ". Your best is " + best.ToString("#,0") : ""), 14, UI.Grey, FontWeights.Normal) }) { x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 6, 0, 0); p.Children.Add(x); } var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) }; row.Children.Add(Kit.Pill("Another round", () => Begin(kind))); row.Children.Add(Kit.Pill("Other questions", Menu_)); p.Children.Add(row); score.Text = ""; Put(p);
    }
}

// A word worth knowing, one a day: the word, what it means, and how it is used.
static class DayWords
{
    public static readonly string[] All =
    {
        "Ephemeral|lasting a very short time|The beauty of cherry blossom is ephemeral.", "Resilient|able to recover quickly|Children are often more resilient than we think.", "Meticulous|very careful about small things|She kept meticulous notes.", "Ambiguous|with more than one possible meaning|His answer was ambiguous.", "Pragmatic|practical rather than ideal|We need a pragmatic plan.", "Lucid|clear and easy to understand|A lucid explanation helps everyone.", "Candid|honest and open|Thank you for being so candid.", "Tenacious|not giving up easily|A tenacious student gets there in the end.", "Serene|calm and peaceful|The lake was serene at dawn.", "Ubiquitous|found everywhere|Phones are ubiquitous now.",
        "Concise|short, with all that matters|Keep your summary concise.", "Diligent|working hard and with care|He was diligent in his studies.", "Novel|new and unusual|It was a novel idea.", "Plausible|likely to be true|That is a plausible reason.", "Obsolete|no longer used|The machine is obsolete.", "Vivid|bright, or full of life|I had a vivid dream.", "Reluctant|not willing|She was reluctant to leave.", "Inevitable|certain to happen|Change is inevitable.", "Eloquent|speaking well and with feeling|An eloquent speech moved the hall.", "Frugal|careful with money and things|They live a frugal life.",
        "Arduous|very hard and tiring|It was an arduous climb.", "Benevolent|kind and wanting to help|A benevolent neighbour paid the fee.", "Curtail|to cut short|Rain curtailed the match.", "Deliberate|done on purpose|It was a deliberate choice.", "Empathy|feeling what another feels|A good doctor has empathy.", "Fathom|to understand something deep|I can't fathom why.", "Gregarious|fond of company|Dogs are gregarious animals.", "Hinder|to make something harder|Noise hinders my work.", "Impartial|not taking sides|A judge must be impartial.", "Jubilant|very happy after a success|The fans were jubilant.",
        "Keen|eager, or sharp|She has a keen eye.", "Linger|to stay longer than needed|The smell of coffee lingered.", "Mitigate|to make less severe|Trees mitigate the heat.", "Nuance|a small difference in meaning|He missed the nuance.", "Oblivious|not noticing|She was oblivious to the time.", "Paradox|something that seems to contradict itself|It is a paradox that less is more.", "Quench|to satisfy a thirst|Water quenched his thirst.", "Rectify|to put right|We will rectify the mistake.", "Scrutinize|to look at very closely|They scrutinized every page.", "Trivial|of little importance|Don't worry about trivial things.",
        "Unanimous|agreed by everyone|The vote was unanimous.", "Versatile|able to do many things|Rice is versatile.", "Wary|careful because of danger|Be wary of strange links.", "Yearn|to want very much|He yearned for home.", "Zeal|great energy for a cause|She worked with zeal.", "Alleviate|to make pain or trouble less|This will alleviate the pain.", "Bolster|to support or strengthen|Good sleep bolsters memory.", "Coherent|logical and well joined|Write a coherent essay.", "Discern|to see or understand with effort|I could discern a light far off.", "Elusive|hard to find or catch|Sleep was elusive that night.",
        "Fortuitous|happening by lucky chance|It was a fortuitous meeting.", "Hypothesis|an idea still to be tested|The test proved her hypothesis.", "Intricate|with many small parts|An intricate pattern covered the wall.", "Lament|to express sadness|They lamented the loss.", "Precarious|not safe or steady|The ladder looked precarious.", "Profound|very deep|His words had a profound effect.", "Refute|to prove wrong|She refuted every claim.", "Succinct|short and clear|Give me a succinct answer.", "Tranquil|quiet and calm|A tranquil garden lay behind.", "Vindicate|to show that someone was right|Time vindicated him."
    };
    public static string[] Of(DateTime d, int skip) { return All[(int)((d.Date.Ticks / TimeSpan.TicksPerDay + skip) % All.Length)].Split('|'); }
}
