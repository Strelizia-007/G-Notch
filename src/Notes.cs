using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

// Your notes, each a plain text file in data\notes; the first line is the name. Tick boxes are "- [ ]" and "- [x]" in the file. UI thread only.
static class Notes
{
    public class Note { public string File, Text = ""; public bool Busy; public string Id { get { return Path.GetFileName(File); } } }   // Busy: there, but it could not be read, so it is never written
    const string First = "0-notes.txt", Quick = "1-quick.txt"; public const string Off = "\uE739", Done = "\uE73A";   // how the boxes look while you type
    static string dir = Path.Combine(Settings.DataDir, "notes"), old = Path.Combine(Settings.DataDir, "notes.txt"); static bool demo;
    static List<Note> all; static readonly HashSet<Note> dirty = new HashSet<Note>(); static readonly DispatcherTimer save = new DispatcherTimer();
    public static event Action<Note> Changed; public static Note Shown, Gone; static DeskWidgets.Spec gonePin;

    static Notes() { save.Tick += (s, e) => Flush(); if (Application.Current != null) Application.Current.Exit += (s, e) => Flush(); }
    static bool Disk(Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) return false; App.Log("notes: " + e.Message); return true; }
    static void Sort() { all.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id)); }

    public static List<Note> All { get { if (all == null) Look(); return all; } }
    public static void Look()   // also tries again what could not be read before
    {
        if (demo) return; if (all == null) all = new List<Note>(); all.RemoveAll(n => n.Text.Length == 0 && !n.Busy && !File.Exists(n.File));
        try { Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir, "*.txt").Where(f => all.All(n => n.File != f))) all.Add(new Note { File = f, Busy = true }); } catch (Exception e) { if (!Disk(e)) throw; }
        try { Move(); } catch (Exception e) { if (!Disk(e)) throw; }
        foreach (var n in all.Where(n => n.Busy)) try { n.Text = Settings.Text(n.File); n.Busy = false; if (Changed != null) Changed(n); } catch (Exception e) { if (!Disk(e)) throw; }
        Sort();
    }
    // The one text from before becomes the first note, and its file stays for an older version. Written in there since: that comes as a new note.
    static void Move()
    {
        string t = Settings.Text(old), mark = Path.Combine(dir, "moved"), seen = Settings.Text(mark), now = t.Length + "." + t.GetHashCode(); if (t.Trim().Length == 0 || seen == now) return;
        string to = seen.Length == 0 ? Path.Combine(dir, First) : Fresh(); if (!File.Exists(to)) { Settings.Write(to, t); all.Add(new Note { File = to, Text = t }); } Settings.Write(mark, now);
    }
    static string Fresh() { return Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture) + ".txt"); }

    public static Note New() { var n = new Note { File = Fresh() }; All.Add(n); Sort(); return n; }   // no file until something is in it
    public static void Set(Note n, string text) { if (n.Busy || n == Gone) return; if (!All.Contains(n)) { all.Add(n); Sort(); } n.Text = text; Later(n, 600); if (Changed != null) Changed(n); }
    static void Later(Note n, int ms) { dirty.Add(n); save.Stop(); save.Interval = TimeSpan.FromMilliseconds(ms); save.Start(); }
    public static bool Flush()
    {
        save.Stop(); foreach (var n in dirty.ToList()) try { if (!demo && (n.Text.Length > 0 || File.Exists(n.File))) Settings.Write(n.File, n.Text); dirty.Remove(n); } catch (Exception e) { if (!Disk(e)) throw; Later(n, 5000); }
        return dirty.Count == 0;
    }
    public static bool Add(string what)   // the command bar's "note ..."
    {
        Look(); string f = Path.Combine(dir, Quick); var n = all.FirstOrDefault(x => x.File == f); if (n == null) { if (File.Exists(f)) return false; all.Add(n = new Note { File = f }); Sort(); }
        if (n.Busy) return false; string t = n.Text.Trim().Length == 0 ? "Quick notes" : n.Text; Set(n, t + (t.EndsWith("\n") ? "" : Environment.NewLine) + what); Flush(); return !dirty.Contains(n);
    }
    public static bool Delete(Note n, bool toBin = true)
    {
        if (n.Busy) return false; if (!demo) try { if (toBin && File.Exists(n.File) && new FileInfo(n.File).Length > 0) Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(n.File, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing); else File.Delete(n.File); if (File.Exists(n.File)) return false; } catch (Exception e) { if (!Disk(e)) throw; return false; }
        dirty.Remove(n); all.Remove(n); Gone = n; var w = DeskWidgets.Of("notes", n.Id); gonePin = w == null ? null : w.Spec; if (w != null) DeskWidgets.Remove(w); return true;
    }
    public static Note Undo() { var n = Gone; Gone = null; if (All.Any(x => x.File == n.File)) { n.File = Fresh(); gonePin = null; } all.Add(n); Sort(); dirty.Add(n); Flush(); if (gonePin != null) DeskWidgets.Put(gonePin); return n; }
    public static bool Pinned(Note n) { return DeskWidgets.Of("notes", n.Id) != null; }
    public static void Pin(Note n) { if (demo || n.Busy) return; var w = DeskWidgets.Of("notes", n.Id); if (w != null) { DeskWidgets.Remove(w); return; } dirty.Add(n); if (n.Text.Length == 0) n.Text = "New note"; Flush(); DeskWidgets.Add("notes", n.Id); if (Changed != null) Changed(n); }

    // ---- the words ----
    internal static readonly Regex Marker = new Regex(@"(?m)^([ \t]*)((?:[-*] )?\[([ xX])?\])(?=\s|$)"); static readonly Regex box = new Regex("(?m)^([ \t]*)([" + Off + Done + "])");
    internal static string Look(Match m) { return m.Groups[3].Success && m.Groups[3].Value != " " ? Done : Off; }
    internal static string Show(string text) { return Marker.Replace(text, m => m.Groups[1].Value + Look(m)); }
    internal static string Plain(string shown) { return box.Replace(shown, m => m.Groups[1].Value + (m.Groups[2].Value == Done ? "- [x]" : "- [ ]")); }
    internal static int BoxOf(string shown, int at)   // where the tick box of the line with this letter is, or -1
    {
        int from = at <= 0 ? 0 : shown.LastIndexOf('\n', Math.Min(at, shown.Length) - 1) + 1; var m = box.Match(shown, from); return m.Success && m.Index == from ? m.Groups[2].Index : -1;
    }
    public static string Name(Note n) { return n.Busy ? "Busy" : Name(n.Text); }
    internal static string Name(string text) { string l = text.Split('\n').Select(x => Marker.Replace(x, "").Trim(' ', '\t', '\r', '#')).FirstOrDefault(x => x.Length > 0) ?? "New note"; return l.Length > 20 ? l.Substring(0, 19).TrimEnd() + "\u2026" : l; }
    internal static bool Has(string text, string q) { return q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(w => text.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0); }

    // ---- made-up notes for pictures and --trace; yours come back untouched ----
    static List<Note> real; static Note realGone;
    internal static void Demo(bool on)
    {
        if (on == demo) return; Shown = null; if (!on) { dirty.Clear(); demo = false; all = real; Gone = realGone; return; }
        Flush(); real = All; realGone = Gone; Gone = null; demo = true; all = new[] { "Physics\r\n[x] Read chapter 4\r\n[ ] Problems 12 to 18\r\n[ ] Ask about the lens formula\r\n\r\nf = 1 / (1/a + 1/b)", "Quick notes\r\nBring the calculator on Friday", "Essay\r\nStart with the letter from 1916, then the two maps." }.Select((t, i) => new Note { File = Path.Combine(dir, "demo" + i), Text = t }).ToList();
    }

    internal static void Test(Action<string, bool> check, string tmp)
    {
        string d = dir, o = old; var a = all; dir = Path.Combine(tmp, "notes"); old = Path.Combine(tmp, "notes.txt"); all = null;
        try
        {
            string was = "My list\r\n[] milk\r\n  \u00E9\u4E2D"; File.WriteAllText(old, was); Look(); check("notes: the old text is the first note, and its file is untouched", all.Count == 1 && all[0].Text == was && File.ReadAllText(old) == was && File.ReadAllText(all[0].File) == was);
            Add("one"); Add("two"); var q = all.Single(n => n.Id == Quick); Set(all[0], "changed"); Flush(); all = null; Look(); check("notes: \"note ...\" adds to Quick notes, and the old text does not come twice", all.Count == 2 && all[0].Text == "changed" && q.Text == "Quick notes\r\none\r\ntwo" && all[1].Text == q.Text);
            File.WriteAllText(old, "from the older version"); Look(); check("notes: what an older version wrote comes as a note of its own", all.Count == 3 && all[0].Text == "changed" && all[2].Text == "from the older version");
            var gone = all[0]; Delete(gone, false); bool off = !File.Exists(gone.File); Undo(); check("notes: deleted, and back with Undo", off && all[0] == gone && File.ReadAllText(gone.File) == "changed");
            Delete(q = all.Single(n => n.Id == Quick), false); Set(q, "typed on"); bool stays = !dirty.Contains(q); Add("three"); Undo(); check("notes: Undo after a newer Quick note keeps both, and typing doesn't bring a deleted one back", stays && all.Count(n => n.Id == Quick) == 1 && all.Select(n => n.File).Distinct().Count() == all.Count && File.ReadAllText(q.File) == "Quick notes\r\none\r\ntwo" && all.Any(n => n.Text == "Quick notes\r\nthree")); Delete(q, false); Gone = null;
            var fresh = New(); Look(); Set(fresh, "late"); Flush(); Look(); check("notes: an empty note that was tidied away comes back once when you write in it", all.Count(n => n.File == fresh.File) == 1); Delete(fresh, false);
            all = null; using (new FileStream(gone.File, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { Look(); Set(all[0], "lost"); Flush(); } bool safe = File.ReadAllText(gone.File) == "changed" && all[0].Busy; Look(); check("notes: one that can't be read is left alone, and read later", safe && all[0].Text == "changed");
        }
        finally { dirty.Clear(); save.Stop(); dir = d; old = o; all = a; Gone = null; }
        string file = "a\r\n- [ ] b\r\n  - [x] c\r\nx [ ] no\r\n[link](d)", shown = Show(file); check("notes: tick boxes there and back", shown == "a\r\n" + Off + " b\r\n  " + Done + " c\r\nx [ ] no\r\n[link](d)" && Plain(shown) == file && Plain(Show("[] b\n[X] c")) == "- [ ] b\n- [x] c");
        check("notes: which box a line has", BoxOf(shown, 0) == -1 && BoxOf(shown, 3) == 3 && BoxOf(shown, 5) == 3 && BoxOf(shown, 12) == 10 && BoxOf(shown, shown.Length) == -1 && BoxOf("", 0) == -1);
        check("notes: names and search", Name("\r\n# Maths \r\nx") == "Maths" && Name("[ ] milk") == "milk" && Name(" ") == "New note" && Has("Read the Lens chapter", "lens read") && !Has("Read", "lens read") && Has("x", ""));
    }
    internal static void Make(string to, Action<Window, double, string> snap)
    {
        Demo(true); snap(new TodayPanel(), 420, Path.Combine(to, "notes.png"));
        var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (double angle in new[] { 0, 40, 72, 100, 135, 165, 188, 180.0 }) { var v = new NotesView { Width = 250, Margin = new Thickness(8) }; v.Turned(angle, All[2]); row.Children.Add(v); } snap(new Window { Content = new Border { Background = UI.Panel, Child = row } }, 8 * 266, Path.Combine(to, "film-notes.png"));
        snap(new Window { Content = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(20), Padding = new Thickness(16), Child = NoteBox.Desk(All[0]) } }, 262, Path.Combine(to, "notes-desk.png")); Demo(false);
    }
}

// One note to read and write in. Click a box (or Ctrl + Enter) to tick its line.
class NoteBox : Grid
{
    public readonly TextBox Box = Kit.Input("Note"); readonly TextBlock pop = UI.Glyph(Notes.Done, 14, UI.Accent); Notes.Note note; bool mine;
    public NoteBox()
    {
        Box.ToolTip = null; Box.Background = Brushes.Transparent; Box.AcceptsReturn = true; Box.TextWrapping = TextWrapping.Wrap; Box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; Box.IsInactiveSelectionHighlightEnabled = true; Box.FontFamily = new FontFamily(UI.Font.Source + ", Segoe Fluent Icons, Segoe MDL2 Assets");
        pop.HorizontalAlignment = HorizontalAlignment.Left; pop.VerticalAlignment = VerticalAlignment.Top; pop.IsHitTestVisible = false; pop.Opacity = 0; pop.RenderTransformOrigin = new Point(.5, .5); Children.Add(Box); Children.Add(pop);
        Box.TextChanged += Typed; Box.PreviewMouseLeftButtonDown += (s, e) => { int i = Under(e.GetPosition(Box)); if (i >= 0) { e.Handled = true; Tick(i); } }; Box.PreviewMouseMove += (s, e) => Box.Cursor = Under(e.GetPosition(Box)) >= 0 ? Cursors.Hand : null;
        Box.PreviewKeyDown += (s, e) => { int i = e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control ? Notes.BoxOf(Box.Text, Box.CaretIndex) : -1; if (i >= 0) { e.Handled = true; Tick(i); } };
        DataObject.AddCopyingHandler(Box, (s, e) => e.DataObject.SetData(DataFormats.UnicodeText, Notes.Plain(Box.SelectedText)));   // the boxes are letters of an icon font
        Loaded += (s, e) => { Notes.Changed -= Heard; Notes.Changed += Heard; if (note != null) Heard(note); }; Unloaded += (s, e) => Notes.Changed -= Heard;
    }
    public Notes.Note Note { get { return note; } set { note = value; mine = true; Box.IsReadOnly = note.Busy; Box.Text = note.Busy ? "This note can't be read right now. Open Tasks again in a moment." : Notes.Show(note.Text); mine = false; } }
    void Heard(Notes.Note n) { if (n == note && (Box.IsReadOnly != n.Busy || Notes.Plain(Box.Text) != n.Text && Box.Text != Notes.Show(n.Text))) Note = n; }   // written in the other place it is shown

    void Typed(object s, TextChangedEventArgs e)
    {
        if (mine || note == null) return;
        if (e.UndoAction != UndoAction.Undo && e.UndoAction != UndoAction.Redo) for (var m = Notes.Marker.Match(Box.Text); m.Success; m = Notes.Marker.Match(Box.Text)) Put(m.Groups[2].Index, m.Groups[2].Length, Notes.Look(m));
        Notes.Set(note, Notes.Plain(Box.Text));
    }
    void Put(int at, int length, string s)   // as if typed, so Ctrl + Z knows it
    {
        bool was = mine; mine = true; int c = Box.CaretIndex; Box.Select(at, length); Box.SelectedText = s; Box.Select(c >= at + length ? c + s.Length - length : Math.Min(c, at + s.Length), 0); mine = was;
    }
    int Under(Point p) { if (Box.IsReadOnly) return -1; int i = Box.GetCharacterIndexFromPoint(p, false); if (i < 0) return -1; int b = Notes.BoxOf(Box.Text, i); return i == b ? b : -1; }
    void Tick(int i)
    {
        bool on = Box.Text[i] == Notes.Off[0]; Put(i, 1, on ? Notes.Done : Notes.Off); Notes.Set(note, Notes.Plain(Box.Text)); var r = Box.GetRectFromCharacterIndex(i); if (!Motions.Full || r.IsEmpty) return;
        pop.Text = on ? Notes.Done : Notes.Off; pop.Margin = new Thickness(r.X - .5, r.Y, 0, 0); var size = new ScaleTransform(); pop.RenderTransform = size; var a = new DoubleAnimation(on ? 2.3 : .5, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 5 } };
        size.BeginAnimation(ScaleTransform.ScaleXProperty, a); size.BeginAnimation(ScaleTransform.ScaleYProperty, a); pop.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180)) { BeginTime = TimeSpan.FromMilliseconds(330), FillBehavior = FillBehavior.Stop });
    }

    internal static UIElement Desk(Notes.Note n)
    {
        if (n == null) return UI.Text("This note is gone. Right-click to remove it.", 13, UI.Grey, FontWeights.Normal);
        var head = UI.Text("Note", 13, UI.Accent, FontWeights.SemiBold); head.Margin = new Thickness(2, 0, 0, 6); var b = new NoteBox { Note = n, Width = 230, Height = 150 }; b.Box.Padding = new Thickness(0); b.Box.FontSize = 13.5; return new StackPanel { Children = { head, b } };
    }
}

// The notes in the Tasks panel: a row of names, and a card that turns over to the next one.
class NotesView : StackPanel
{
    readonly NoteBox page = new NoteBox { Height = 124 }; readonly WrapPanel names = new WrapPanel(), undo = new WrapPanel(); readonly TextBox find = Kit.Input("Search your notes"); readonly Border card; readonly Rectangle shade = new Rectangle { RadiusX = 16, RadiusY = 16, Fill = Brushes.Black, Opacity = 0, IsHitTestVisible = false };
    readonly ScaleTransform wide = new ScaleTransform(); readonly SkewTransform lean = new SkewTransform(); readonly Border pin, bin; readonly SpringRun run; KeyCaps.Spring turn = new KeyCaps.Spring(180, 150, 17); Notes.Note next; int way = 1;

    public NotesView()
    {
        Notes.Look(); if (Notes.All.Count == 0) Notes.New(); next = Notes.All.Contains(Notes.Shown) ? Notes.Shown : Notes.All[0];
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var plus = UI.IconButton("\uE710", 11, () => { find.Text = ""; var n = Notes.New(); Go(n); Pop(Tab(n)); page.Box.Focus(); }, "New note"); DockPanel.SetDock(plus, System.Windows.Controls.Dock.Right); head.Children.Add(plus);
        find.Width = 150; find.Padding = new Thickness(8, 4, 8, 4); find.FontSize = 12; var glass = UI.Glyph("\uE721", 11, UI.Grey); glass.HorizontalAlignment = HorizontalAlignment.Right; glass.Margin = new Thickness(0, 0, 9, 0); glass.IsHitTestVisible = false; var seek = new Grid { Children = { find, glass }, Margin = new Thickness(0, 0, 4, 0) }; DockPanel.SetDock(seek, System.Windows.Controls.Dock.Right); head.Children.Add(seek);
        var title = Kit.Title("Notes"); title.Margin = new Thickness(2, 0, 0, 0); head.Children.Add(title); Children.Add(head); Children.Add(new ScrollViewer { Content = names, MaxHeight = 68, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        find.TextChanged += (s, e) => { Fill(); var hit = Found(); if (hit.Count > 0 && !hit.Contains(next)) Go(hit[0]); else Mark(); };

        pin = UI.IconButton("\uE718", 11, () => { Notes.Pin(next); Foot(); }, ""); bin = UI.IconButton("\uE74D", 11, Delete, "Delete this note"); var foot = new DockPanel { LastChildFill = true, Margin = new Thickness(10, 0, 6, 4) }; foreach (var b in new[] { bin, pin }) { DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); foot.Children.Add(b); }
        foot.Children.Add(UI.Text("Start a line with [] for a tick box", 11, UI.Grey, FontWeights.Normal)); var inside = new DockPanel { Children = { foot, page } }; DockPanel.SetDock(foot, System.Windows.Controls.Dock.Bottom);
        card = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(16), BorderBrush = UI.B(0x24FFFFFF), BorderThickness = new Thickness(1), Child = new Grid { Children = { inside, shade } }, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { wide, lean } } }; Children.Add(card); Children.Add(undo);
        run = new SpringRun(dt => { for (double left = dt; left > 0; left -= .004) turn.Step(Math.Min(.004, left)); bool rests = Math.Abs(180 - turn.Is) < .3 && Math.Abs(turn.V) < 4; if (rests) turn.Land(); Pose(turn.Is); return !rests; });
        Action<Notes.Note> named = n => { var t = Tab(n); if (t != null) ((TextBlock)t.Child).Text = Notes.Name(n); Foot(); }; Loaded += (s, e) => { Notes.Changed -= named; Notes.Changed += named; }; Unloaded += (s, e) => { Notes.Changed -= named; run.Stop(); Notes.Flush(); };
        page.Note = next; Fill(); Foot(); Offer();
    }
    List<Notes.Note> Found() { return Notes.All.Where(n => Notes.Has(n.Text, find.Text)).ToList(); }
    Border Tab(Notes.Note n) { return names.Children.OfType<Border>().FirstOrDefault(b => b.Tag == n); }
    void Fill()
    {
        names.Children.Clear(); foreach (var x in Found()) { var n = x; var b = (Tap)Kit.Pill(Notes.Name(n), () => Go(n)); b.Tag = n; b.Hands.On = () => next == n; b.BorderThickness = new Thickness(1); names.Children.Add(b); } Paint();
        if (names.Children.Count == 0) { var none = UI.Text("Nothing found", 12, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(2, 4, 0, 10); names.Children.Add(none); }
    }
    void Paint() { foreach (var b in names.Children.OfType<Border>()) { b.Background = b.Tag == next ? UI.AccentSoft : UI.Tile; b.BorderBrush = b.Tag == next ? UI.Accent : Brushes.Transparent; } }
    void Foot() { bool on = Notes.Pinned(next); pin.ToolTip = on ? "Take it off the desktop" : "Pin to the desktop"; ((TextBlock)((Grid)pin.Child).Children[0]).Foreground = on ? UI.Accent : UI.White; }
    void Mark() { string w = find.Text.Trim().Split(' ')[0]; int i = w.Length == 0 ? -1 : page.Box.Text.IndexOf(w, StringComparison.CurrentCultureIgnoreCase); page.Box.Select(Math.Max(0, i), i < 0 ? 0 : w.Length); if (i >= 0 && page.IsLoaded) page.Box.ScrollToLine(Math.Max(0, page.Box.GetLineIndexFromCharacterIndex(i))); }

    void Go(Notes.Note n)
    {
        if (n == next) return; int was = Notes.All.IndexOf(next); next = Notes.Shown = n; if (Tab(n) == null) Fill(); else Paint(); Foot();
        if (!Motions.Full) { page.Note = n; Mark(); Motions.FadeIn(card); return; }
        if (turn.Is >= 90) { way = Notes.All.IndexOf(n) < was ? -1 : 1; turn.Is = Math.Max(0, 180 - turn.Is); } turn.To = 180; run.Go();   // caught in the middle, it turns on from where it is
    }
    void Pose(double angle)
    {
        if (angle >= 90 && page.Note != next) { page.Note = next; Mark(); } double a = angle * Math.PI / 180, s = Math.Sin(a); wide.ScaleX = Math.Max(.015, Math.Abs(Math.Cos(a))); wide.ScaleY = 1 - .05 * Math.Abs(s); lean.AngleY = s * 7 * way * (angle < 90 ? 1 : -1); shade.Opacity = Math.Abs(s) * .4;
    }
    internal void Turned(double angle, Notes.Note to) { next = to; Pose(angle); Paint(); }   // for pictures and --trace
    internal void TryTurn() { var l = Notes.All; Go(l[(l.IndexOf(next) + 1) % l.Count]); }

    void Delete()
    {
        var n = next; int at = Notes.All.IndexOf(n); if (!Notes.Delete(n)) { Osd.Show("\uE783", "Could not delete the note", -1); return; } if (Notes.All.Count == 0) Notes.New();
        var tab = Tab(n); Go(Notes.All[Math.Min(at, Notes.All.Count - 1)]); Offer(); if (undo.Children.Count > 0) Pop((FrameworkElement)undo.Children[0]);
        if (tab == null || tab.Parent == null || !Motions.Full) { Fill(); return; } var size = new ScaleTransform(); tab.LayoutTransform = size; tab.IsHitTestVisible = false; var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(170)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; a.Completed += (s, e) => Fill(); size.BeginAnimation(ScaleTransform.ScaleXProperty, a); UI.Animate(tab, OpacityProperty, 0, 150);
    }
    void Offer()
    {
        undo.Children.Clear(); if (Notes.Gone == null) return; var b = Kit.Pill("Undo: bring back \u201C" + Notes.Name(Notes.Gone) + "\u201D", () => { var n = Notes.Undo(); Offer(); find.Text = ""; Fill(); Go(n); Pop(Tab(n)); }); b.Margin = new Thickness(0, 8, 0, 0); undo.Children.Add(b);
    }
    static void Pop(FrameworkElement e)
    {
        if (e == null || !Motions.Full) return; var size = new ScaleTransform(); e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = size; var a = new DoubleAnimation(.4, 1, TimeSpan.FromMilliseconds(340)) { EasingFunction = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut } }; size.BeginAnimation(ScaleTransform.ScaleXProperty, a); size.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
}
