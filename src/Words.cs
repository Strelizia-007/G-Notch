using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

// "define serendipity": the meaning from dictionaryapi.dev (Wiktionary). Asked when you pause or press Enter; kept in memory only.
static class Words
{
    public class Entry { public string Word = "", Sound = "", Example = "", Failed; public List<Tuple<string, string>> Meanings = new List<Tuple<string, string>>(); public List<string> Same = new List<string>(); }   // Meanings: part of speech, meaning
    static readonly Dictionary<string, Entry> known = new Dictionary<string, Entry>(); static readonly DispatcherTimer pause = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; static string want; static Action then;
    static Words() { pause.Tick += async (s, e) => { pause.Stop(); string w = want; var t = then; await Find(w); if (w == want && t != null) t(); }; }
    public static void Quiet() { pause.Stop(); want = null; }

    // the word in "define x" or "meaning of x", or null
    internal static string Asked(string low) { var m = Regex.Match(low, @"^(?:define|meaning of)\s+(\p{L}[\p{L} -]{0,39})$"); return m.Success ? Regex.Replace(m.Groups[1].Value.Trim(), @"\s+", " ") : null; }

    public static IEnumerable<Orders.Order> Read(string low, Action again)
    {
        string w = Asked(low); if (w == null) { Quiet(); return new Orders.Order[0]; }
        Entry e; known.TryGetValue(w, out e); if (again != null && e == null && w != want) { want = w; then = again; pause.Stop(); pause.Start(); }
        return new[] { new Orders.Order { Glyph = "\uE82D", Text = e == null ? "Look up \u201C" + w + "\u201D" : e.Failed ?? e.Meanings[0].Item2, Kind = "Dictionary", Act = () => App.Open(new WordPanel(w)) } };
    }

    public static async Task<Entry> Find(string word)
    {
        Entry e; if (known.TryGetValue(word, out e) && e.Failed != Away) return e;
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 2 << 20 }) using (var r = await http.GetAsync("https://api.dictionaryapi.dev/api/v2/entries/en/" + Uri.EscapeDataString(word)))
            {
                if (r.StatusCode != System.Net.HttpStatusCode.NotFound) r.EnsureSuccessStatusCode(); e = r.IsSuccessStatusCode ? Parse(await r.Content.ReadAsStringAsync()) : new Entry { Failed = None };
            }
        }
        catch (Exception x) { App.Log("dictionary: " + x.GetType().Name); e = new Entry { Failed = Away }; }   // not the message: it can hold the word
        if (e.Word.Length == 0) e.Word = word; if (known.Count > 200) known.Clear(); return known[word] = e;
    }
    public const string None = "No meaning found", Away = "Can't reach the dictionary";

    // up to 4 meanings: the first of every part of speech before the second of any
    internal static Entry Parse(string json)
    {
        var e = new Entry(); var all = new JavaScriptSerializer().DeserializeObject(json) as object[]; if (all == null) return new Entry { Failed = None };
        var found = new List<Tuple<int, string, string, string>>();   // place within its part of speech, part, meaning, example
        foreach (var o in all.OfType<Dictionary<string, object>>())
        {
            if (e.Word.Length == 0) e.Word = Str(o, "word"); if (e.Sound.Length == 0) e.Sound = Str(o, "phonetic");
            foreach (var m in List(o, "meanings").OfType<Dictionary<string, object>>())
            {
                string part = Str(m, "partOfSpeech"); int n = found.Count(f => f.Item2 == part); e.Same.AddRange(List(m, "synonyms").OfType<string>());
                foreach (var d in List(m, "definitions").OfType<Dictionary<string, object>>()) { string s = Str(d, "definition"); if (s.Length > 0) found.Add(Tuple.Create(n++, part, s, Str(d, "example"))); e.Same.AddRange(List(d, "synonyms").OfType<string>()); }
            }
        }
        var best = found.OrderBy(f => f.Item1).Take(4).ToList(); if (best.Count == 0) return new Entry { Failed = None };   // OrderBy keeps the dictionary's own order
        e.Meanings = best.OrderBy(f => best.FindIndex(b => b.Item2 == f.Item2)).Select(f => Tuple.Create(f.Item2, f.Item3)).ToList(); e.Example = best.Concat(found).Select(f => f.Item4).FirstOrDefault(x => x.Length > 0) ?? "";
        e.Same = e.Same.Where(s => !string.Equals(s, e.Word, StringComparison.OrdinalIgnoreCase)).Distinct().Take(6).ToList(); return e;
    }
    static string Str(Dictionary<string, object> o, string key) { object v; return o.TryGetValue(key, out v) ? (v as string ?? "").Trim() : ""; }
    static object[] List(Dictionary<string, object> o, string key) { object v; return o.TryGetValue(key, out v) ? v as object[] ?? new object[0] : new object[0]; }
    internal static string Text(Entry e) { return e.Word + "\r\n" + string.Join("\r\n", e.Meanings.Select((m, i) => i + 1 + ". " + (m.Item1.Length > 0 ? "(" + m.Item1 + ") " : "") + m.Item2)); }
}

class WordPanel : DropPanel
{
    readonly TextBlock sound = UI.Text("", 12.5, UI.Grey, FontWeights.Normal);
    public WordPanel(string word) : base(440)
    {
        Tag = word; var big = UI.Text(word, 28, UI.White, FontWeights.Light); Body.Children.Add(Kit.Title("Dictionary")); Body.Children.Add(big); Body.Children.Add(sound); sound.Visibility = Visibility.Collapsed;
        var says = UI.Text("Looking it up...", 13, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(0, 10, 0, 2); Body.Children.Add(says); Ask(word, big, says);
    }
    internal WordPanel(Words.Entry e) : base(440) { Body.Children.Add(Kit.Title("Dictionary")); Body.Children.Add(UI.Text(e.Word, 28, UI.White, FontWeights.Light)); Body.Children.Add(sound); Show(e); }
    async void Ask(string word, TextBlock big, TextBlock says)
    {
        var e = await Words.Find(word); if (e.Failed != null) { says.Text = e.Failed; return; } big.Text = e.Word; Body.Children.Remove(says); Show(e);
    }
    void Show(Words.Entry e)
    {
        sound.Text = e.Sound; sound.Visibility = e.Sound.Length > 0 ? Visibility.Visible : Visibility.Collapsed; string part = null; var list = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
        Action<string, double, System.Windows.Media.Brush, double> line = (s, size, ink, top) => { var t = UI.Text(s, size, ink, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, top, 0, 0); list.Children.Add(t); };
        foreach (var m in e.Meanings) { if (m.Item1 != part) { part = m.Item1; if (part.Length > 0) line(part, 12, UI.Accent, 12); } line(m.Item2, 13.5, UI.White, 4); }
        if (e.Example.Length > 0) line("\u201C" + e.Example + "\u201D", 12.5, UI.Grey, 12); if (e.Same.Count > 0) line("Similar: " + string.Join(", ", e.Same), 12.5, UI.Grey, 10);
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var foot = new DockPanel { Margin = new Thickness(0, 14, 0, 0) }; var copy = Kit.Pill("Copy", () => { try { Clipboard.SetText(Words.Text(e)); Osd.Show("\uE8C8", "Copied", -1); Close(); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy, try again", -1); } }); copy.Margin = new Thickness(0);
        DockPanel.SetDock(copy, System.Windows.Controls.Dock.Right); foot.Children.Add(copy); foot.Children.Add(UI.Text("Wiktionary, CC BY-SA", 11, UI.Grey, FontWeights.Normal)); Body.Children.Add(foot);
    }
}
