using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Saved texts in the search bar. ";" lists them, ";sig" finds one and Enter pastes it, ";sig = Kind regards" saves one, ";sig =" forgets it.
// The texts of your own shortcuts are listed too. Kept as plain text in data\snippets.txt, a name and a text on each line; what is in them is never logged and never leaves this PC.
static class Snippets
{
    const int Most = 100; const string Careful = "Plain text, not for passwords"; static readonly string File_ = Path.Combine(Settings.DataDir, "snippets.txt"); static List<KeyValuePair<string, string>> all;
    static List<KeyValuePair<string, string>> All { get { if (all != null) return all; try { return all = File.Exists(File_) ? Parse(File.ReadAllLines(File_)) : new List<KeyValuePair<string, string>>(); } catch (Exception e) { App.Log("saved texts: " + e.Message); return null; } } }   // null: busy, read again next time and never saved over
    internal static bool Demo;   // for the pictures
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase); }

    public static List<Orders.Order> Read(string q)
    {
        if (Demo) return Read(q, Parse(new[] { "sig\tKind regards,\\nStefan", "address\tHarbour Street 14, 2nd floor", "thanks\tThank you, that helps a lot!" }), new List<MyKeys.Item> { new MyKeys.Item { Kind = "text", Arg = "I am in a meeting and call you back later", Mods = 3, Vk = 0x4B } }, null, Keep); var mine = All; var last = ClipHistory.Items.Where(x => x.Text != null).OrderByDescending(x => x.At).FirstOrDefault();
        return Read(q, mine ?? new List<KeyValuePair<string, string>>(), MyKeys.All.Where(i => i.Kind == "text").ToList(), last == null ? null : last.Text, mine == null ? null : (Action<string, string>)Keep);
    }
    // keep(name, null) forgets it
    internal static List<Orders.Order> Read(string q, List<KeyValuePair<string, string>> mine, List<MyKeys.Item> keys, string copied, Action<string, string> keep)
    {
        var to = new List<Orders.Order>(); Action<string, string, string, Action> add = (g, t, k, a) => to.Add(new Orders.Order { Glyph = g, Text = t, Kind = k, Act = a });
        var m = Regex.Match(q, @"^;\s*([\w-]{1,24})\s*=\s*(.*)$", RegexOptions.Singleline);
        if (m.Success)
        {
            if (keep == null) return to; string name = m.Groups[1].Value, text = m.Groups[2].Value.Trim(); bool there = mine.Any(x => Same(x.Key, name));
            if (text.Length > 0) { if (text.Length <= 5000 && (there || mine.Count < Most)) add("\uE74E", (there ? "Change ;" : "Save as ;") + name, Careful, () => keep(name, text)); return to; }
            if (copied != null && copied.Length <= 5000 && (there || mine.Count < Most)) add("\uE77F", "Save \u201C" + MyKeys.Short(copied) + "\u201D as ;" + name, Careful, () => keep(name, copied)); if (there) add("\uE74D", "Forget ;" + name, "Saved text", () => keep(name, null)); return to;
        }
        string find = q.TrimStart(';', ' ');
        foreach (var x in mine.Where(x => Has(x.Key, find) || find.Length > 2 && Has(x.Value, find)).OrderBy(x => Same(x.Key, find) ? 0 : x.Key.StartsWith(find, StringComparison.CurrentCultureIgnoreCase) ? 1 : Has(x.Key, find) ? 2 : 3).ThenBy(x => x.Key).Take(8)) { string t = x.Value; add("\uE77F", ";" + x.Key + "   " + MyKeys.Short(t), "Enter pastes it", () => MyKeys.PasteText(t)); }
        foreach (var i in keys.Where(i => Has(i.Arg, find)).Take(5)) { string t = i.Arg; add("\uE765", MyKeys.Short(t), i.Says, () => MyKeys.PasteText(t)); }
        if (to.Count == 0) add("\uE946", Regex.IsMatch(find, @"^[\w-]{1,24}$") ? "Type ;" + find + " = your text, and Enter saves it" : "Type ;name = your text, and Enter saves it", Careful, null);
        return to;
    }
    static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.CurrentCultureIgnoreCase) >= 0; }
    static void Keep(string name, string text)
    {
        var l = All; if (l == null) return; l.RemoveAll(x => Same(x.Key, name)); if (text != null) l.Add(new KeyValuePair<string, string>(name, text));
        try { File.WriteAllLines(File_ + ".new", l.Select(Line)); File.Copy(File_ + ".new", File_, true); File.Delete(File_ + ".new"); Osd.Show(text == null ? "\uE74D" : "\uE74E", (text == null ? "Forgot ;" : "Saved as ;") + name, -1); }
        catch (Exception e) { App.Log("saved texts: " + e.Message); all = null; Osd.Show("\uE783", "The text could not be saved", -1); }
    }
    internal static string Line(KeyValuePair<string, string> x) { return x.Key + "\t" + MyKeys.Pack(x.Value); }
    internal static List<KeyValuePair<string, string>> Parse(IEnumerable<string> lines) { return lines.Select(l => l.Split('\t')).Where(p => p.Length == 2 && p[0].Length > 0).Select(p => new KeyValuePair<string, string>(p[0], MyKeys.Unpack(p[1]))).ToList(); }
}
