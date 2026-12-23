using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// What the shelf can do with several files at once: one PDF from pictures, pictures without their hidden details, and new names for all.
static class FileTools
{
    // A page for each picture, as wide as A4 and as tall as the picture needs. Only JPEG pictures and the few lines a PDF asks for.
    internal static string Pdf(string[] pictures)
    {
        string to = ShelfWork.Free(pictures[0], pictures.Length == 1 ? Path.GetFileNameWithoutExtension(pictures[0]) : "Pictures", "pdf");
        try
        {
            using (var f = File.Create(to))
            {
                var at = new List<long>(); Action<string> say = s => { var b = Encoding.ASCII.GetBytes(s); f.Write(b, 0, b.Length); }; Action<string> thing = s => { at.Add(f.Position); say(at.Count + " 0 obj\n" + s); }; int n = pictures.Length;
                say("%PDF-1.4\n"); f.Write(new byte[] { 37, 200, 201, 202, 203, 10 }, 0, 6); thing("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"); thing("<< /Type /Pages /Count " + n + " /Kids [" + string.Join(" ", Enumerable.Range(0, n).Select(i => 3 + i * 3 + " 0 R")) + "] >>\nendobj\n");
                for (int i = 0; i < n; i++)
                {
                    int w, h; byte[] jpg = ShelfWork.Jpeg(pictures[i], 2480, 88, out w, out h); bool wide = w > h; double pw = wide ? 842 : 595, ph = pw * h / w; string size = pw.ToString("0.##", CultureInfo.InvariantCulture) + " " + ph.ToString("0.##", CultureInfo.InvariantCulture); int no = 3 + i * 3; string draw = "q " + pw.ToString("0.##", CultureInfo.InvariantCulture) + " 0 0 " + ph.ToString("0.##", CultureInfo.InvariantCulture) + " 0 0 cm /P Do Q";
                    thing("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + size + "] /Contents " + (no + 1) + " 0 R /Resources << /XObject << /P " + (no + 2) + " 0 R >> >> >>\nendobj\n"); thing("<< /Length " + draw.Length + " >>\nstream\n" + draw + "\nendstream\nendobj\n");
                    thing("<< /Type /XObject /Subtype /Image /Width " + w + " /Height " + h + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpg.Length + " >>\nstream\n"); f.Write(jpg, 0, jpg.Length); say("\nendstream\nendobj\n");
                }
                long x = f.Position; say("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n" + string.Concat(at.Select(p => p.ToString("0000000000") + " 00000 n \n")) + "trailer\n<< /Size " + (at.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + x + "\n%%EOF\n");
            }
        }
        catch (Exception) { File.Delete(to); throw; } return to;
    }

    // The new names, in the same order; # is a number, ## one with two digits. Without a pattern, "find" becomes "with".
    internal static List<string> Names(List<string> old, string pattern, string find, string with)
    {
        pattern = pattern.Trim(); if (pattern.Length > 0 && !pattern.Contains("#") && old.Count > 1) pattern += " #"; int i = 0;
        return old.Select(o => { i++; string ext = Path.GetExtension(o), name = Path.GetFileNameWithoutExtension(o); if (pattern.Length > 0) name = Regex.Replace(pattern, "#+", m => i.ToString(new string('0', m.Length))); else if (find.Length > 0) name = Regex.Replace(name, Regex.Escape(find), with.Replace("$", "$$"), RegexOptions.IgnoreCase); return name.Trim() + ext; }).ToList();
    }
    // why these names can't be used, or null
    internal static string Wrong(List<string> paths, List<string> to)
    {
        if (to.Any(n => Path.GetFileNameWithoutExtension(n).Length == 0)) return "A name would be empty"; if (to.Any(n => n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return "Names can't have \\ / : * ? \" < > |"; if (to.Any(n => n.Length > 200)) return "Too long";
        var full = paths.Select((p, i) => Path.Combine(Path.GetDirectoryName(p), to[i])).ToList(); if (full.Distinct(StringComparer.OrdinalIgnoreCase).Count() < full.Count) return "Two files would get the same name"; var mine = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase); var taken = full.FirstOrDefault(p => !mine.Contains(p) && (File.Exists(p) || Directory.Exists(p))); if (taken != null) return Path.GetFileName(taken) + " is there already";
        return paths.SequenceEqual(full) ? "" : null;
    }
    // In two steps, so that a and b can swap names; when one can't be moved, all go back.
    internal static List<string> Rename(List<string> paths, List<string> to)
    {
        var full = paths.Select((p, i) => Path.Combine(Path.GetDirectoryName(p), to[i])).ToList(); var mid = paths.Select(p => p + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp").ToList(); var done = new Stack<Tuple<string, string>>();
        Action<string, string> go = (a, b) => { if (Directory.Exists(a)) Directory.Move(a, b); else File.Move(a, b); done.Push(Tuple.Create(a, b)); };
        try { for (int i = 0; i < paths.Count; i++) go(paths[i], mid[i]); for (int i = 0; i < paths.Count; i++) go(mid[i], full[i]); return full; }
        catch (Exception) { while (done.Count > 0) { var d = done.Pop(); try { if (Directory.Exists(d.Item2)) Directory.Move(d.Item2, d.Item1); else File.Move(d.Item2, d.Item1); } catch (Exception e) { App.Log("rename back: " + e.Message); } } throw; }
    }
    internal static void Swap(List<string> was, List<string> now) { for (int i = 0; i < was.Count; i++) { int n = Shelf.Items.FindIndex(x => string.Equals(x, was[i], StringComparison.OrdinalIgnoreCase)); if (n >= 0) Shelf.Items[n] = now[i]; } Shelf.Put(Shelf.Items[Shelf.Items.Count - 1]); }

    public static void Menu(double x, double y)
    {
        var all = Shelf.Items.ToList(); var pics = all.Where(ShelfWork.IsPicture).ToArray(); var m = new PopMenu(x, y) { Down = true }.Header(all.Count + " together"); m.Item("\uE8AC", "New names\u2026", () => App.Open(new RenamePanel(all))); m.Item("\uE7B8", "Zip", () => ShelfWork.Do("Zipping", () => ShelfWork.Zip(all.ToArray())));
        if (pics.Length > 0) m.Item("\uEA90", pics.Length == 1 ? "Picture to PDF" : pics.Length + " pictures to one PDF", () => ShelfWork.Do("Making a PDF", () => Pdf(pics))); m.Show();
    }
}

// The files with their names now and to be, changing while you type.
class RenamePanel : DropPanel
{
    readonly List<string> paths; readonly StackPanel list = new StackPanel(); readonly TextBox name = Kit.Input("New name, # is the number: Trip ##"), find = Kit.Input("Or find"), with = Kit.Input("and put this there"); readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.Normal); readonly Border go; readonly List<TextBlock> after = new List<TextBlock>();
    public RenamePanel(List<string> files) : base(480)
    {
        paths = files.Where(p => File.Exists(p) || Directory.Exists(p)).ToList(); Title = "New names"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("New names for " + paths.Count + (paths.Count == 1 ? " file" : " files"))); Body.Children.Add(name); var two = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 8, -8, 10) }; find.Margin = with.Margin = new Thickness(0, 0, 8, 0); two.Children.Add(find); two.Children.Add(with); Body.Children.Add(two);
        foreach (var p in paths)
        {
            var d = new Grid { Margin = new Thickness(11, 7, 11, 7) }; d.ColumnDefinitions.Add(new ColumnDefinition()); d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); d.ColumnDefinitions.Add(new ColumnDefinition()); var a = UI.Text(Path.GetFileName(p), 12.5, UI.Grey, FontWeights.Normal); a.TextTrimming = TextTrimming.CharacterEllipsis; var arrow = UI.Glyph("\uE72A", 10, UI.Grey); arrow.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(arrow, 1); var b = UI.Text("", 12.5, UI.White, FontWeights.SemiBold); b.TextTrimming = TextTrimming.CharacterEllipsis; Grid.SetColumn(b, 2); after.Add(b); d.Children.Add(a); d.Children.Add(arrow); d.Children.Add(b); list.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 6, 5), Child = d });
        }
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; go = Kit.Pill("Rename", Go); go.Background = UI.Accent; ((TextBlock)go.Child).Foreground = UI.OnAccent; go.Margin = new Thickness(0); DockPanel.SetDock(go, Dock.Right); foot.Children.Add(go); says.VerticalAlignment = VerticalAlignment.Center; says.Margin = new Thickness(4, 0, 8, 0); foot.Children.Add(says); Body.Children.Add(foot);
        foreach (var x in new[] { name, find, with }) { x.TextChanged += (s, e) => Look(); x.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Go(); } }; } Loaded += (s, e) => name.Focus(); Look();
    }
    List<string> To { get { return FileTools.Names(paths.Select(Path.GetFileName).ToList(), name.Text, find.Text, with.Text); } }
    string Look()
    {
        var to = To; string no = paths.Count == 0 ? "" : FileTools.Wrong(paths, to); for (int i = 0; i < to.Count; i++) if (after[i].Text != to[i]) { after[i].Text = to[i]; if (IsLoaded && Motions.Any && i < 9) Mat.Pop(after[i], i * 18); }
        says.Text = no == null ? "The files themselves get these names" : no.Length == 0 ? "Write a name, or what to replace" : no; go.Opacity = no == null ? 1 : .4; return no;
    }
    void Go()
    {
        if (paths.Count == 0 || Look() != null) return; var was = paths.ToList(); var to = To; Close();
        try { var now = FileTools.Rename(was, to); FileTools.Swap(was, now); Notify.Own("germu.rename", was.Count + (was.Count == 1 ? " file renamed" : " files renamed"), Path.GetFileName(now[0]) + (now.Count > 1 ? " to " + Path.GetFileName(now[now.Count - 1]) : ""), Tuple.Create<string, Action>("Undo", () => { try { FileTools.Rename(now, was.Select(Path.GetFileName).ToList()); FileTools.Swap(now, was); Osd.Show("\uE7A7", "The old names are back", -1); } catch (Exception e) { App.Log("rename undo: " + e.Message); Osd.Show("\uE783", "A file has moved, nothing was changed", -1); } })); }
        catch (Exception e) { App.Log("rename: " + e.Message); Osd.Show("\uE783", "A file is in use, nothing was renamed", -1); }
    }
    internal void Try(string s) { name.Text = s; }
}
