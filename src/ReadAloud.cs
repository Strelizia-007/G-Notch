using System;
using System.Collections.Generic;
using System.Linq;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// Reads a text aloud with Windows' own voice, on this PC only. The text is never written down anywhere, and the voice is let go when it is done.
// Pausing and changing the speed stop the voice and start it again at the word it was on.
static class ReadAloud
{
    static SpeechSynthesizer voice; static Prompt now; static Task work = Task.FromResult(0); static int from; static bool mute, heard;
    public static List<string> All = new List<string>(); public static int At, Pos; public static bool On, Paused; public static event Action Changed;   // Pos: the letter the current word begins at
    public static int Rate { get { return (int)Math.Max(-6, Math.Min(10, Settings.Num("read.rate", 0))); } }
    public static string Speed(int rate) { return Math.Pow(3, rate / 10.0).ToString("0.0") + "\u00D7"; }
    static void Fire() { if (Changed != null) Changed(); }
    // the voice's own calls, one after another, away from the UI thread
    static void Do(Action a) { work = work.ContinueWith(t => { try { a(); } catch (Exception e) { App.Log("read aloud: " + e); App.UI.BeginInvoke(new Action(() => { if (On) End("Reading aloud failed"); })); } }); }

    public static void Toggle() { if (On) End(null); else Copied(); }
    static void Copied()
    {
        string t = null;
        try { var d = Clipboard.GetDataObject(); if (ClipHistory.Secret(d)) { Osd.Show("\uE72E", "That copy is private", -1); return; } if (Clipboard.ContainsText()) t = Clipboard.GetText(); } catch (Exception) { }   // busy in another app: what the history has
        if (t == null) t = ClipHistory.Items.Where(i => i.Text != null).OrderByDescending(i => i.At).Select(i => i.Text).FirstOrDefault(); Start(t ?? "");
    }
    public static void Start(string text, bool silent = false)
    {
        var l = Sentences(text); if (l.Count == 0) { Osd.Show("\uE767", "Copy some text first", -1); return; }
        All = l; At = 0; On = true; Paused = heard = false; mute = silent; Quiet(); Speak(0);
    }
    public static void Pause()
    {
        if (!On) return; Paused = !Paused; if (!Paused) { Quiet(); Speak(Pos); return; } now = null; Do(() => { if (voice != null) voice.SpeakAsyncCancelAll(); }); Loud(); Fire();
    }
    public static void Faster(int by) { Settings.Set("read.rate", Math.Max(-6, Math.Min(10, Rate + by))); if (On && !Paused) Speak(Pos); else Fire(); }
    static void Speak(int start)
    {
        Pos = from = start; var p = now = new Prompt(All[At].Substring(start)); int rate = Rate; bool m = mute;
        Do(() =>
        {
            if (voice == null) { voice = new SpeechSynthesizer(); voice.SetOutputToDefaultAudioDevice(); voice.SpeakProgress += (s, e) => { int c = e.CharacterPosition; var of = e.Prompt; App.UI.BeginInvoke(new Action(() => { if (of != now) return; heard = true; Pos = from + c; Fire(); })); }; voice.SpeakCompleted += (s, e) => { var of = e.Prompt; bool bad = e.Error != null; App.UI.BeginInvoke(new Action(() => { if (of == now) Next(bad); })); }; }
            voice.SpeakAsyncCancelAll(); voice.Rate = rate; voice.Volume = m ? 0 : 100; voice.SpeakAsync(p);
        }); Fire();
    }
    static void Next(bool bad) { if (bad) End("Reading aloud failed"); else if (At + 1 < All.Count) { At++; Speak(0); } else End(heard ? null : "No voice here can read that"); }
    static void Hush() { Do(() => { var v = voice; voice = null; if (v != null) { v.SpeakAsyncCancelAll(); v.Dispose(); } }); }
    public static void Quit() { On = false; now = null; Hush(); work.Wait(1500); MusicBack(); }   // G-Notch closes: the waiting calls first, one of them may still turn the music down
    public static void End(string say)
    {
        On = Paused = false; now = null; All = new List<string>(); At = Pos = 0; Hush(); Loud(); Fire(); if (say != null) Osd.Show("\uE767", say, -1);
    }

    // ---- the music steps back meanwhile ----
    static volatile SleepTimer.Fader duck; static volatile float goal; const float Low = .3f;
    static void Quiet()
    {
        if (mute || !Media.Playing || SleepTimer.Fading) return; string id = Media.App, called = Sources.Name(id);
        Do(() => Duck(() => FadeBack.Open(id, called)));
    }
    internal static void Duck(Func<Tuple<Func<float[]>, Action<float[]>>> open)
    {
        MusicBack(); goal = Low; duck = new SleepTimer.Fader(() => { var v = open(); return v == null ? null : Tuple.Create<Func<float[]>, Action<float[]>>(() => { Ramp(); return v.Item1(); }, v.Item2); });
    }
    // asked before each step of the fade: down in half a second, up in one
    static void Ramp() { var f = duck; if (f == null) return; f.Gain = goal < f.Gain ? Math.Max(goal, f.Gain - .12f) : Math.Min(goal, f.Gain + .06f); if (goal == 1 && f.Gain == 1) f.Stop(); }
    static void Loud() { Do(Up); }
    internal static void Up() { goal = 1; }
    public static void MusicBack() { var f = duck; duck = null; if (f != null) { f.Stop(); f.Wait(); } }   // at once: the sleep timer takes over

    // ---- splitting ----
    static readonly Regex Short = new Regex(@"^(?:mr|mrs|ms|dr|prof|st|vs|e\.g|i\.e|cf|ca|approx|jr|sr|dept|[A-HJ-Z]|(?:[A-Z]\.)+[A-Z])$", RegexOptions.IgnoreCase), Numbered = new Regex(@"^(?:no|nos|fig|figs|eq|vol|p|pp|ch|sec|art)$", RegexOptions.IgnoreCase);
    const int Most = 240;
    internal static List<string> Sentences(string text)
    {
        var l = new List<string>(); text = text.Replace("\r", "").Replace("\u00AD", "");
        foreach (var part in Regex.Split(text, @"\n\s*\n|\n(?=\s*(?:[-*\u2022\u2013]|\d{1,3}[.)])\s)"))
        {
            string s = Regex.Replace(part, @"\s+", " ").Trim(); int begin = 0;
            foreach (Match m in Regex.Matches(s, @"[\u3002\uFF01\uFF1F]+|[.!?\u2026\u0964]+[""'\u201D\u2019)\]]*(?= )")) { int end = m.Index + m.Length; if (Ends(s, begin, m, end)) { Add(l, s.Substring(begin, end - begin)); begin = end; } }
            Add(l, s.Substring(begin));
        }
        return l;
    }
    static bool Ends(string s, int begin, Match m, int end)
    {
        if (m.Value != ".") return end >= s.Length || m.Value[0] != '\u2026' && m.Value != "..." || !char.IsLower(s, Math.Min(s.Length - 1, end + 1)); char next = s[end + 1]; if (char.IsLower(next)) return false;
        int w = s.LastIndexOf(' ', m.Index) + 1; w = Math.Max(w, begin); string word = s.Substring(w, m.Index - w).TrimStart('(', '"', '\u201C', '[');
        if (word.Length == 1 && char.IsLower(word[0]) || word.Length > 1 && word.ToLowerInvariant() == word && Regex.IsMatch(word, @"^[ap]\.m$")) return !char.IsDigit(next); if (Numbered.IsMatch(word)) return !char.IsDigit(next);
        return !Short.IsMatch(word) && !(s.Substring(begin, m.Index - begin).Trim().All(char.IsDigit));   // "1. Introduction"
    }
    static void Add(List<string> to, string s)
    {
        s = s.Trim(); while (s.Length > Most) { int cut = s.LastIndexOfAny(new[] { ',', ';', ':' }, Most - 2) + 1; if (cut < Most / 2 || s[cut] != ' ') cut = s.LastIndexOf(' ', Most); if (cut <= 0) cut = char.IsHighSurrogate(s[Most - 1]) ? Most - 1 : Most; to.Add(s.Substring(0, cut).Trim()); s = s.Substring(cut).Trim(); }
        if (s.Any(char.IsLetterOrDigit)) to.Add(s);
    }
    internal static Match[] Words(string s) { return Regex.Matches(s, @"\S+").Cast<Match>().ToArray(); }
    // the word a letter belongs to: the voice splits "3.5" or "well-known" further than the eye does
    internal static int Word(Match[] words, int pos) { int i = Array.FindLastIndex(words, w => w.Index <= pos); return Math.Max(0, i); }

    public static IEnumerable<Orders.Order> Say(string low)
    {
        if (On && low.Length >= 4 && ("stop reading".StartsWith(low) || "read aloud".StartsWith(low))) yield return new Orders.Order { Glyph = "\uE71A", Text = "Stop reading", Kind = "Read aloud", Act = () => End(null) };
        else if (low.Length >= 4 && "read aloud".StartsWith(low)) yield return new Orders.Order { Glyph = "\uE767", Text = "Read aloud what you copied", Kind = "Read aloud", Act = Toggle };
    }
    internal const string Sample = "Plants turn light into sugar. Dr. Silva measured 3.5 grams of it in one single leaf, which is more than anybody expected at the time. That took a day.";
    internal static void Try(string what)   // aloud test: a fixed text, without sound and without touching the music. aloud pause | faster | slower | off
    {
        if (what == "test") Start(Sample, true); else if (what == "pause") Pause(); else if (what == "faster") Faster(2); else if (what == "slower") Faster(-2); else End(null); App.Log("aloud: on " + On + ", paused " + Paused + ", " + Speed(Rate));
    }

    internal static void Test(Action<string, bool> check)
    {
        Func<string, string> cut = t => string.Join("|", Sentences(t));
        check("read aloud: sentences, not after Dr., 3.5 or e.g.", cut(Sample) == Sample.Replace(". Dr", ".|Dr").Replace(". That", ".|That") && cut("See e.g. Germany, Fig. 3 and J. K. Rowling. Is it No. 5? No. It isn't!") == "See e.g. Germany, Fig. 3 and J. K. Rowling.|Is it No. 5?|No.|It isn't!" && cut("At 5 p.m. We left the U.S. Army. \"Go!\" He said... nothing.") == "At 5 p.m.|We left the U.S. Army.|\"Go!\"|He said... nothing.");
        check("read aloud: lines, lists and empty text", cut("1. Cells\n2. Genes and\ntheir work\n\nEnd in 2024. Then") == "1. Cells|2. Genes and their work|End in 2024.|Then" && cut(" \n ... \n") == "" && cut("\u4F60\u597D\u3002\u518D\u89C1\u3002") == "\u4F60\u597D\u3002|\u518D\u89C1\u3002");
        string many = string.Join(" ", Enumerable.Repeat("word", 300)); check("read aloud: long ones go in pieces, nothing is lost", Sentences(many).All(s => s.Length <= Most) && string.Join(" ", Sentences(many)) == many && string.Concat(Sentences(new string('a', 900))).Length == 900);
        var w = Words("It is 3.5 grams"); check("read aloud: the word a letter belongs to", Word(w, 0) == 0 && Word(w, 6) == 2 && Word(w, 8) == 2 && Word(w, 10) == 3 && Word(w, 99) == 3);
        using (var v = new SpeechSynthesizer()) if (v.GetInstalledVoices().Any(x => x.Enabled)) { string s = Sentences(Sample)[1]; var got = new List<int>(); var all = Words(s); v.SetOutputToNull(); v.SpeakProgress += (o, e) => got.Add(Word(all, e.CharacterPosition)); v.Speak(new Prompt(s)); check("read aloud: the voice names every word in order", got.Distinct().SequenceEqual(Enumerable.Range(0, all.Length))); }
        var lv = new[] { .37f, 1f }; Duck(() => Tuple.Create<Func<float[]>, Action<float[]>>(() => lv.ToArray(), x => x.CopyTo(lv, 0))); System.Threading.Thread.Sleep(900); bool low = lv[1] == Low; Up(); System.Threading.Thread.Sleep(1500); check("read aloud: the music steps back and comes back exactly", low && lv[0] == .37f && lv[1] == 1f); MusicBack();
    }
}

// The sentence in the notch. A light glides along under it like a finger, stretches on the way and lifts the word it is on; each new sentence rises word by word.
class ReadView : OsdAct
{
    class Line { public Canvas On = new Canvas(); public Match[] W; public TextBlock[] T; public TranslateTransform[] Y; public double[] X, Wide, Lit; public double All, Age; public TranslateTransform At = new TranslateTransform(); }
    const double V = 300, H = 44, Base = 60; readonly Grid stage = new Grid { Width = V, Height = H, ClipToBounds = true, Background = Brushes.Transparent /* so the soft edges are the edges of the stage */ }; readonly SpringRun run; readonly TextBlock speed = UI.Text("", 11, UI.Grey, FontWeights.SemiBold); readonly TextBlock go; readonly Canvas light = new Canvas { HorizontalAlignment = HorizontalAlignment.Left };
    readonly ScaleTransform ls = new ScaleTransform(); readonly TranslateTransform lt = new TranslateTransform(); Line line, old; string shown; int word; double x, vx, w, vw, off, vo, dim = 1; bool leaving; readonly Brush ink;
    public ReadView(Brush ink = null)
    {
        this.ink = ink ?? UI.White; run = new SpringRun(Step); Height = H; Unloaded += (s, e) => { run.Stop(); ReadAloud.Changed -= Paint; };
        light.Children.Add(new Ellipse { Width = Base * 1.7, Height = 40, Fill = Mat.F(new RadialGradientBrush(Mat.A(UI.Accent.Color, .5), Mat.A(UI.Accent.Color, 0))) }); var foot = new Rectangle { Width = Base, Height = 2.4, RadiusX = 1.2, RadiusY = 1.2, Fill = UI.Accent }; light.Children.Add(foot); Canvas.SetLeft(light.Children[0], -Base * .85); Canvas.SetTop(light.Children[0], 2); Canvas.SetLeft(foot, -Base / 2); Canvas.SetTop(foot, 33); light.RenderTransform = new TransformGroup { Children = { ls, lt } }; stage.Children.Add(light);
        stage.OpacityMask = Mat.F(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Colors.Black, .06), new GradientStop(Colors.Black, .92), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) }, 0));
        var pause = UI.IconButton("\uE769", 13, ReadAloud.Pause, "Pause or go on"); go = (TextBlock)((Grid)pause.Child).Children[0]; speed.Width = 30; speed.TextAlignment = TextAlignment.Center;
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Children = { pause, UI.IconButton("\uE738", 11, () => ReadAloud.Faster(-2), "Slower"), speed, UI.IconButton("\uE710", 11, () => ReadAloud.Faster(2), "Faster"), UI.IconButton("\uE71A", 12, () => ReadAloud.End(null), "Stop") } };
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { stage, row } });
    }
    public override double Wide { get { return V + 176; } }
    public override double Tall { get { return H; } }
    public override void Go() { ReadAloud.Changed += Paint; Paint(); }
    public override void Gather() { leaving = true; run.Go(); }
    void Paint()
    {
        go.Text = ReadAloud.Paused ? "\uE768" : "\uE769"; speed.Text = ReadAloud.Speed(ReadAloud.Rate); if (ReadAloud.On) Say(ReadAloud.All[ReadAloud.At], ReadAloud.Pos); run.Go();
    }
    void Say(string s, int pos)
    {
        if (!ReferenceEquals(s, shown))
        {
            shown = s; if (old != null) stage.Children.Remove(old.On); old = line; var l = line = new Line { W = ReadAloud.Words(s) }; int n = l.W.Length; l.T = new TextBlock[n]; l.Y = new TranslateTransform[n]; l.X = new double[n]; l.Wide = new double[n]; l.Lit = new double[n];
            for (int i = 0; i < n; i++) { var t = l.T[i] = UI.Text(l.W[i].Value, 14, ink, FontWeights.SemiBold); t.TextTrimming = TextTrimming.None; t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); l.X[i] = l.All; l.Wide[i] = t.DesiredSize.Width; l.All += l.Wide[i] + 5; Canvas.SetLeft(t, l.X[i]); Canvas.SetTop(t, 11.5); t.RenderTransform = l.Y[i] = new TranslateTransform(); l.On.Children.Add(t); }
            l.On.RenderTransform = l.At; stage.Children.Add(l.On); word = ReadAloud.Word(l.W, pos); off = Off(); vo = 0; x = Mid - off; w = vx = vw = 0;   // the light opens at the first word
        }
        word = ReadAloud.Word(line.W, pos);
    }
    double Mid { get { return line.X[word] + line.Wide[word] / 2; } }
    double Off() { return line.All <= V - 40 ? -(V - line.All) / 2 : Math.Max(-20, Math.Min(line.All - V + 25, Mid - V * .4)); }
    internal bool Step(double time)
    {
        if (line == null) return false; double to = Off(), wide = leaving ? 0 : ReadAloud.Paused ? 6 : line.Wide[word] + 4; bool more = false;
        for (; time > 0; time -= .004)
        {
            double dt = Math.Min(.004, time); line.Age += dt; if (old != null) old.Age += dt; Notch.Step(ref off, ref vo, to, dt, 170, Motions.Brake(170, 22)); Notch.Step(ref x, ref vx, Mid - to, dt, 330, Motions.Brake(330, 25)); Notch.Step(ref w, ref vw, wide, dt, 300, Motions.Brake(300, 22)); dim += ((ReadAloud.Paused ? .45 : 1) - dim) * Math.Min(1, dt * 12);
            for (int i = 0; i < line.Lit.Length; i++) line.Lit[i] += ((i == word ? 1 : 0) - line.Lit[i]) * Math.Min(1, dt * (i == word ? 22 : 9));
        }
        if (old != null) { double o = Mat.In(old.Age / .18); old.On.Opacity = 1 - o; old.At.Y = -16 * o * o; if (o >= 1) { stage.Children.Remove(old.On); old = null; } else more = true; }
        for (int i = 0; i < line.T.Length; i++)
        {
            double k = line.Lit[i], up = Motions.Full ? Mat.Ease(0, .26, line.Age - .032 * Math.Min(12, i)) : 1, rest = i < word ? .42 : .66; line.T[i].Opacity = up * (rest + (1 - rest) * k); line.Y[i].Y = 14 * (1 - up) - 1.6 * k; more |= up < 1 || Math.Abs((i == word ? 1 : 0) - k) > .01;
        }
        more |= Math.Abs(to - off) > .1 || Math.Abs(vo) > 1 || Math.Abs(Mid - to - x) > .1 || Math.Abs(vx) > 1 || Math.Abs(wide - w) > .1 || Math.Abs(vw) > 1 || Math.Abs((ReadAloud.Paused ? .45 : 1) - dim) > .01;
        line.At.X = -off; lt.X = x; ls.ScaleX = Math.Max(0, w + Math.Min(46, Math.Abs(vx) * .05)) / Base; light.Opacity = dim; return more;
    }
    // two sentences: the light opens, runs on, and the next line takes over
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; var s = ReadAloud.Sentences(ReadAloud.Sample); var a = s[0]; var b = s[1]; var marks = new[] { .06, .16, .34, .48, .56, .8, .88, 1.6 };
        foreach (double at in marks) { var d = new ReadView(); d.speed.Text = "1.0\u00D7"; int now = -1; for (double t = 0; t < at; t += .004) { int k = t < .4 ? 0 : t < .5 ? 1 : t < .72 ? 2 : t < 1 ? 3 : 4; if (k != now) { now = k; d.Say(k < 3 ? a : b, k == 0 ? 0 : k == 1 ? 7 : k == 2 ? 12 : k == 3 ? 0 : 55); } d.Step(.004); } g.Children.Add(Polished.Pill(d, d.Wide, d.Tall)); }
        return new Window { Content = g };
    }
}

partial class Notch
{
    bool Reading { get { return (Taping || ReadAloud.On && live is ReadView) && !expanded && DateTime.Now < osdUntil; } }
    // it has the notch while it reads; a volume or a card may come in between
    void Voice(DateTime now)
    {
        if (ReadAloud.On && now >= osdUntil && !NoteShowing && !expanded && !dragOver && Settings.Enabled) ShowAct(new ReadView(fg), 86400000); else if (!ReadAloud.On && live is ReadView && osdUntil > now.AddSeconds(1)) osdUntil = now;
    }
}

static class Aloud
{
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        Func<string, string> to = n => System.IO.Path.Combine(dir, n + ".png"); snap(ReadView.Film(), 2 * 490, to("film-aloud")); snap(new TextPanel("Read me, please."), 460, to("aloud-text")); Planner.Make(dir, snap);
    }
}
