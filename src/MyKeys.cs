using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Your own shortcuts: a key combination opens an app, a file, a web page or a panel, or pastes a text you saved.
// Kept in data\shortcuts.txt, a line for each: keys, kind, name, what. What is in a saved text is never logged or shown in the notch.
static class MyKeys
{
    public class Item { public int Mods, Vk; public string Kind = "open", Name = "", Arg = ""; public bool Taken; public string Says { get { return Text(Mods, Vk); } } }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint how);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    public const int Alt = 1, Ctrl = 2, Shift = 4, Win = 8; const int First = 100, Trial = 99;   // Windows' own numbers for the four; ids below are the app's own hotkeys

    static readonly string File_ = Path.Combine(Settings.DataDir, "shortcuts.txt"); static List<Item> all; static IntPtr window; static int held;   // held: how many ids are registered now
    public static event Action<Item, string> Ran;
    public static List<Item> All { get { if (all != null) return all; try { return all = File.Exists(File_) ? File.ReadAllLines(File_).Select(Parse).Where(i => i != null).ToList() : new List<Item>(); } catch (IOException e) { App.Log("shortcuts: " + e.Message); return new List<Item>(); } } }   // busy: read again next time, never saved over as empty
    static bool Active { get { return window != IntPtr.Zero && Settings.Hotkeys && Settings.Enabled; } }

    public static void Start(IntPtr w) { window = w; Register(); bool was = Active; Settings.Changed += () => { if (Active == was) return; was = Active; Register(); }; }
    static void Register()
    {
        for (int i = 0; i < held; i++) UnregisterHotKey(window, First + i); held = 0; if (!Active) return; held = All.Count;
        for (int i = 0; i < held; i++) { var it = All[i]; it.Taken = !RegisterHotKey(window, First + i, (uint)it.Mods | 0x4000, (uint)it.Vk); if (it.Taken) App.Log("own shortcut " + it.Says + " is taken by another app"); }
    }
    public static bool Save()
    {
        try { File.WriteAllLines(File_ + ".new", All.Select(Format)); File.Copy(File_ + ".new", File_, true); File.Delete(File_ + ".new"); return true; }
        catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("shortcuts: " + e.Message); return false; }
        finally { Register(); }
    }

    // ---- keys as numbers, words and lines ----
    internal static string Format(Item i) { return i.Mods + "\t" + i.Vk + "\t" + i.Kind + "\t" + Pack(i.Name) + "\t" + Pack(i.Arg); }
    internal static Item Parse(string line)
    {
        var p = line.Split('\t'); int m, v; if (p.Length != 5 || !int.TryParse(p[0], out m) || !int.TryParse(p[1], out v) || Array.IndexOf(Kinds, p[2]) < 0 || Why(m, v) != null) return null;
        return new Item { Mods = m, Vk = v, Kind = p[2], Name = Unpack(p[3]), Arg = Unpack(p[4]) };
    }
    internal static string Pack(string s) { return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n"); }
    internal static string Unpack(string s) { var b = new StringBuilder(); for (int i = 0; i < s.Length; i++) { if (s[i] != '\\' || i + 1 == s.Length) { b.Append(s[i]); continue; } char c = s[++i]; b.Append(c == 't' ? '\t' : c == 'r' ? '\r' : c == 'n' ? '\n' : c); } return b.ToString(); }

    internal static int ModOf(int vk) { return vk == 0x11 || vk == 0xA2 || vk == 0xA3 ? Ctrl : vk == 0x12 || vk == 0xA4 || vk == 0xA5 ? Alt : vk == 0x10 || vk == 0xA0 || vk == 0xA1 ? Shift : vk == 0x5B || vk == 0x5C ? Win : 0; }
    internal static List<string> Names(int mods) { var l = new List<string>(); if ((mods & Win) != 0) l.Add("Win"); if ((mods & Ctrl) != 0) l.Add("Ctrl"); if ((mods & Alt) != 0) l.Add("Alt"); if ((mods & Shift) != 0) l.Add("Shift"); return l; }
    public static List<string> Names(int mods, int vk) { var l = Names(mods); l.Add(KeyName(vk)); return l; }
    public static string Text(int mods, int vk) { return string.Join("+", Names(mods, vk)); }
    static readonly Dictionary<int, string> words = new Dictionary<int, string> { { 0x08, "Backspace" }, { 0x09, "Tab" }, { 0x0D, "Enter" }, { 0x13, "Pause" }, { 0x14, "Caps" }, { 0x1B, "Esc" }, { 0x20, "Space" }, { 0x21, "PgUp" }, { 0x22, "PgDn" }, { 0x23, "End" }, { 0x24, "Home" },
        { 0x25, "\u2190" }, { 0x26, "\u2191" }, { 0x27, "\u2192" }, { 0x28, "\u2193" }, { 0x2C, "PrtSc" }, { 0x2D, "Ins" }, { 0x2E, "Del" }, { 0x5D, "Menu" }, { 0x6A, "Num *" }, { 0x6B, "Num +" }, { 0x6D, "Num -" }, { 0x6E, "Num ." }, { 0x6F, "Num /" }, { 0x90, "NumLock" }, { 0x91, "ScrLock" } };
    static string KeyName(int vk)
    {
        string s; if (words.TryGetValue(vk, out s)) return s; if (vk >= 0x30 && vk <= 0x39 || vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString(); if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60); if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        uint c = MapVirtualKey((uint)vk, 2) & 0xFFFF; return c > 32 ? char.ToUpperInvariant((char)c).ToString() : "Key " + vk;
    }

    // Why a combination can't be used, or null. Windows says itself which ones are taken; these are the ones it would give away although everybody needs them.
    internal static string Why(int mods, int vk)
    {
        if (vk < 8 || vk > 254 || ModOf(vk) != 0 || vk == 0x14 || vk == 0x90 || vk == 0x91) return "Add a letter, a number or an F-key.";
        if (vk == 0xE8 || vk == 0xE7 || vk >= 0xA6 && vk <= 0xB7) return "This key can't be used.";
        bool f = vk >= 0x70 && vk <= 0x87; string says = Text(mods, vk);
        if ((mods & (Ctrl | Alt | Win)) == 0) return vk >= 0x7C && vk <= 0x87 ? null : "Hold Ctrl, Alt or Win with it.";
        if (mods == Alt && vk == 0x20 || mods == (Ctrl | Alt) && vk == 0x46 || mods == (Ctrl | Alt | Shift) && vk == 0x4D) return App.Name + " uses " + says + " itself.";
        bool moves = vk >= 0x21 && vk <= 0x28 || vk == 0x08 || vk == 0x09 || vk == 0x0D || vk == 0x1B || vk == 0x20 || vk == 0x2D || vk == 0x2E;
        const string used = " is used inside most apps. Add Alt or Win.";
        if (mods == Ctrl && (!f || vk == 0x73 || vk == 0x74)) return says + used;
        if (mods == (Ctrl | Shift) && (moves || "ABCFINPRSTVWXZ".IndexOf((char)vk) >= 0)) return says + used;
        if ((mods == Alt || mods == (Alt | Shift)) && (vk == 0x09 || vk == 0x1B || vk == 0x20 || vk == 0x0D || vk == 0x73 || vk == 0x2C || vk >= 0x25 && vk <= 0x28)) return says + " belongs to Windows and most apps.";
        if (mods == (Ctrl | Alt) && (vk == 0x2E || vk == 0x09) || mods == Win && (vk == 0x4C || vk == 0x09)) return says + " belongs to Windows.";
        return null;
    }
    // the same, and whether somebody has it already. Asked by taking it for a moment
    public static string Refused(int mods, int vk, Item but)
    {
        string w = Why(mods, vk); if (w != null) return w; var o = All.FirstOrDefault(i => i != but && i.Mods == mods && i.Vk == vk); if (o != null) return "You use it already, for " + Title(o) + "."; if (window == IntPtr.Zero || but != null && but.Mods == mods && but.Vk == vk) return null;
        if (RegisterHotKey(window, Trial, (uint)mods, (uint)vk)) { UnregisterHotKey(window, Trial); return null; }
        int e = Marshal.GetLastWin32Error(); App.Log("shortcut " + Text(mods, vk) + ": Windows says no, " + e); return e == 1409 ? "Windows or another app already has " + Text(mods, vk) + ". Try another." : "Windows doesn't allow " + Text(mods, vk) + ".";
    }

    // ---- what they do ----
    public static readonly string[] Kinds = { "open", "web", "panel", "text" };
    public class Panel { public string Id, Glyph, Name; public Action Open; }
    static Panel P(string id, string g, string name, Action a) { return new Panel { Id = id, Glyph = g, Name = name, Open = a }; }
    public static readonly Panel[] Panels =
    {
        P("tools", "\uE90F", "Tools", () => App.Open(new ToolsPanel())), P("search", "\uE721", "Search", () => App.Open(new SearchPanel())), P("elements", "\uE9F5", "Periodic table", () => App.Open(new ElementsPanel(null))), P("bills", "\uE8C7", "Bills and subscriptions", () => App.Open(new BillsPanel())), P("walls", "\uE8B9", "Wallpapers", () => App.Open(new WallsPanel(false, ""))), P("show", "\uE8B9", "Wallpaper show", WallShow.Start), P("demo", "\uE768", "Play the demo", () => Tour.Start(false)), P("reel", "\uE714", "Record a reel", Recorder.Reel), P("lettercam", "\uE722", "Letters mirror", LetterCam.Start), P("holdup", "\uE790", "What colour is it?", HoldUp.Start), P("remap", "\uE765", "Change what keys do", () => App.Open(new RemapPanel())), P("cite", "\uE9B2", "References", () => App.Open(new CitePanel(""))), P("trim", "\uE8C6", "Trim a video", () => App.Open(new TrimPanel(Trim.Newest()))), P("reader", "\uE7BC", "Speed reader", () => App.Open(new ReaderPanel(Reader.Copied()))), P("expander", "\uE8D2", "Text expander", () => App.Open(new ExpanderPanel())), P("frame", "\uE91B", "Frame a picture", () => App.Open(new FramerPanel(Framer.Copied()))), P("pulse", "\uE9D2", "Your numbers", () => App.Open(new PulsePanel())), P("magazine", "\uE8A1", "Page of the day", () => App.Open(new MagazinePanel())), P("podcasts", "\uEC44", "Podcasts", () => App.Open(new PodcastPanel(null))), P("radio", "\uEC05", "Radio", () => App.Open(new RadioPanel(null))), P("piano", "\uE8D6", "Piano", () => App.Open(new PianoPanel())), P("symbols", "\uED59", "Symbols", () => App.Open(new SymbolsPanel())), P("daymap", "\uE909", "Day and night map", () => App.Open(new DayMapPanel())), P("board", "\uF0E2", "Board", () => App.Open(new KanbanPanel())), P("typesound", "\uE765", "Typing sounds", () => App.Open(new TypeSoundPanel())), P("moon", "\uE708", "The moon", () => App.Open(new MoonPanel())), P("plot", "\uE9D9", "Graphs", () => App.Open(new PlotPanel(null))), P("garden", "\uEC0A", "Focus garden", () => App.Open(new GardenPanel())), P("later", "\uE8A4", "Reading list", () => App.Open(new LaterPanel())), P("trivia", "\uE897", "Trivia", () => App.Open(new TriviaPanel())), P("evening", "\uE706", "Evening light", () => App.Open(new EveningPanel())), P("keys", "\uE765", "Shortcut guide", () => App.Open(new KeyGuide())), P("discover", "\uE82F", "Discover", () => App.Open(new DiscoverPanel())), P("tidy", "\uE8B7", "Tidy Downloads", () => App.Open(new TidyPanel(Native.Downloads))), P("duplicates", "\uE8C8", "Duplicate files", () => App.Open(new TwinsPanel())), P("sites", "\uE7B3", "Your sites", () => App.Open(new SitesPanel())), P("mood", "\uE76E", "Mood diary", () => App.Open(new MoodPanel())), P("ring", "\uE9A1", "Ring", Ring.Toggle), P("attendance", "\uE9D5", "Attendance", () => App.Open(new AttendancePanel())), P("money", "\uE8C7", "Spending", () => App.Open(new MoneyPanel())), P("run", "\uE7FC", "Germu runs", () => App.Open(new RunPanel())), P("sudoku", "\uE80A", "Sudoku", () => App.Open(new SudokuPanel())), P("fiveword", "\uE8D2", "Five letters", () => App.Open(new FiveWordPanel())), P("2048", "\uF0E2", "2048", () => App.Open(new MeltPanel())), P("typing", "\uE92E", "Typing test", () => App.Open(new TypingPanel())), P("metronome", "\uEC4F", "Metronome", () => App.Open(new MetronomePanel())), P("space", "\uEDA2", "Disk space", () => App.Open(new SpacePanel())), P("battery", "\uE83F", "Battery", () => App.Open(new BatteryPanel())), P("news", "\uE7C3", "News", () => App.Open(new NewsPanel())), P("morning", "\uE706", "Your morning", () => App.Open(new MorningPanel())), P("ruler", "\uECC6", "Ruler", () => Lens.Open(true)), P("lens", "\uE8A3", "Magnifier", () => Lens.Open(false)), P("breathe", "\uE95E", "Breathe", () => App.Open(new BreathPanel())), P("speed", "\uEC4A", "Speed test", () => App.Open(new SpeedPanel(true))), P("calendar", "\uE787", "Calendar", () => App.Open(new CalendarPanel())), P("habits", "\uE73E", "Habits", () => App.Open(new HabitPanel())), P("alarms", "\uEA8F", "Alarms", () => App.Open(new AlarmPanel())), P("emoji", "\uE76E", "Emoji", () => App.Open(new EmojiPanel())), P("control", "\uE713", "Control Center", App.ShowControlCenter), P("notch", "\uE737", "Notch", App.ShowNotch), P("mirror", "\uE8B8", "Mirror", () => App.Open(new MirrorPanel())),
        P("notes", "\uE70B", "Notes", App.ShowNotes), P("tasks", "\uE73E", "Tasks", () => App.Open(new TodayPanel())), P("focus", "\uE916", "Focus timer", () => App.Open(new FocusPanel())), P("clipboard", "\uE77F", "Clipboard", () => App.Open(new ClipboardPanel())), P("shelf", "\uE7B8", "Shelf", () => App.Open(new ShelfPanel())),
        P("read", "\uE8D2", "Read text", ReadText.Pick), P("aloud", "\uE767", "Read aloud", ReadAloud.Toggle), P("draw", "\uE70F", "Draw on the screen", Sketch.Toggle), P("voice", "\uE720", "Record a note", VoiceNote.Toggle), P("colour", "\uEF3C", "Color picker", () => App.Open(new ColourPanel(null))), P("convert", "\uE8EF", "Convert", () => App.Open(new ConvertPanel())), P("mixer", "\uE767", "App volume", () => App.Open(new MixerPanel())), P("workspaces", "\uE7C4", "Workspaces", () => App.Open(new WorkspacePanel())), P("widgets", "\uECA5", "Widgets", App.ShowWidgets), P("output", "\uE7F5", "Next sound output", Outputs.Next),
    };
    static Panel Of(Item i) { return Panels.FirstOrDefault(p => p.Id == i.Arg); }
    public static string Title(Item i) { var p = Of(i); return i.Kind == "panel" ? (p == null ? i.Arg : p.Name) : i.Kind == "text" ? "a saved text" : i.Name; }
    public static string Verb(Item i) { return i.Kind == "text" ? "Paste \u201C" + Short(i.Arg) + "\u201D" : i.Kind == "panel" && (i.Arg == "output" || i.Arg == "aloud" || i.Arg == "draw" || i.Arg == "voice") ? Title(i) : "Open " + Title(i); }
    internal static string Short(string s) { s = string.Join(" ", s.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)); return s.Length > 34 ? s.Substring(0, 33) + "\u2026" : s; }

    // what was typed as a web address, or null: only pages, never files or programs
    internal static string Web(string s)
    {
        s = s.Trim(); if (s.Length == 0 || s.Any(char.IsWhiteSpace)) return null; if (s.IndexOf("://", StringComparison.Ordinal) < 0) s = "https://" + s;
        Uri u; return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && (u.Host.Contains(".") || u.Host == "localhost") ? u.AbsoluteUri : null;
    }

    public static bool Heard(int id) { int i = id - First; if (i < 0 || i >= All.Count) return false; Run(All[i]); return true; }
    public static void Run(Item i)
    {
        if ((i.Mods & Alt) != 0) { Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero); Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero); }   // the app in front saw only Alt: without this its menu bar opens when you let go
        try
        {
            if (i.Kind == "panel") { var p = Of(i); if (p == null) return; Tell(i, p.Name); p.Open(); }
            else if (i.Kind == "text") Paste(i, IntPtr.Zero);
            else if (i.Kind == "web") { Tell(i, i.Name); Task.Run(() => AppId.Launch(i.Arg)); }
            else Task.Run(() => { bool there = AppId.IsKey(i.Arg) || File.Exists(i.Arg) || Directory.Exists(i.Arg); App.UI.BeginInvoke(new Action(() => Tell(i, there ? i.Name : i.Name + " is gone"))); if (there) AppId.Launch(i.Arg); });   // a sleeping network drive may take its time to answer
        }
        catch (Exception e) { App.Log("own shortcut " + i.Says + ": " + e.Message); }
    }
    static void Tell(Item i, string says) { if (i.Vk == 0) Osd.Show("\uE77F", says, -1); else if (Ran != null) Ran(i, says); }   // no keys: it was chosen in a panel

    // ---- paste ----
    public static bool Quiet; static DispatcherTimer wait; static DataObject back; static int puts;   // Quiet: what passes through the clipboard now is not for the clipboard history
    static bool Down(int k) { return (GetAsyncKeyState(k) & 0x8000) != 0; }
    // a text chosen in a panel: call it once the panel is closed, and it goes to the app that was in front before
    public static void PasteText(string text) { var i = new Item { Kind = "text", Arg = text }; var to = DropPanel.Before; if (to == IntPtr.Zero) Tell(i, "Click where the text should go first"); else Paste(i, to); }
    // into: the window that gets it, brought back to the front first; none: the one in front
    static void Paste(Item i, IntPtr into)
    {
        if (wait != null) return; uint pid; Native.GetWindowThreadProcessId(into == IntPtr.Zero ? Native.GetForegroundWindow() : into, out pid); if (AltDrag.Above(pid)) { Tell(i, "This app runs as administrator"); return; }
        int left = 150, there = 0; wait = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };   // only until you let go of the keys: Ctrl+V with Alt still down is another combination
        wait.Tick += (s, e) =>
        {
            bool away = into != IntPtr.Zero && Native.GetForegroundWindow() != into; if (away && left % 10 == 0) Native.SetForegroundWindow(into); there = away ? 0 : there + 1;   // its text field needs a moment to get the keyboard back
            bool busy = away || into != IntPtr.Zero && there < 3 || new[] { 0x0D, 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(Down); if (busy && --left > 0) return; wait.Stop(); wait = null; if (!busy) Put(i); else if (away) Tell(i, "Not pasted, your app didn't come back");
        };
        wait.Start();
    }
    static void Put(Item i)
    {
        uint mine; int mark = ++puts; Action loud = () => { if (mark == puts) { Quiet = false; back = null; } };   // twice in a row: what was there before the first is what comes back
        try { bool lost = false; if (!Quiet) back = Keep(out lost); if (lost) { Tell(i, "Not pasted, it would lose what you copied"); return; } Quiet = true; Clipboard.SetDataObject(Hidden(new DataObject(DataFormats.UnicodeText, i.Arg)), true); mine = GetClipboardSequenceNumber(); }
        catch (Exception) { try { if (Quiet && back != null) Clipboard.SetDataObject(Hidden(back), true); else if (Quiet) Clipboard.Clear(); } catch (Exception) { } Tell(i, "The clipboard is busy, try again"); Soon(300, loud); return; }   // it can fail after the text is already on it
        Native.PressKeys(0x11, 0x56); Tell(i, "Pasted");
        Soon(700, () => { if (mark != puts) return; try { if (GetClipboardSequenceNumber() == mine) { if (back == null) Clipboard.Clear(); else Clipboard.SetDataObject(Hidden(back), true); } } catch (Exception) { } Soon(300, loud); });   // the app has read it by now: what you had copied is back
    }
    static void Soon(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }
    // Windows' own clipboard history and cloud clipboard leave this out
    static DataObject Hidden(DataObject d) { d.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4])); return d; }
    // shortcut: text with its look, files and pictures come back; an app's own kinds (Excel cells as cells) come back as text. Copy every format if someone misses that
    static DataObject Keep(out bool lost)
    {
        lost = false; var o = Clipboard.GetDataObject(); if (o == null || o.GetFormats(false).Length == 0) return null; var d = new DataObject(); bool any = false;
        foreach (var f in new[] { DataFormats.UnicodeText, DataFormats.Rtf, DataFormats.Html, DataFormats.FileDrop, "Preferred DropEffect" /* cut or copied */ }) if (o.GetDataPresent(f)) { var v = o.GetData(f); if (v != null) { d.SetData(f, v); any = true; } }
        if (!o.GetDataPresent(DataFormats.UnicodeText) && Clipboard.ContainsImage()) { var p = Clipboard.GetImage(); if (p != null) { d.SetImage(p); any = true; } } lost = !any; return any ? d : null;
    }

    // ---- recording ----
    // While the settings page listens, the keyboard hook hands every key to it instead of to Windows: that way Win and Alt combinations can be pressed too.
    public static Action<int, bool> Listens; static readonly HashSet<int> kept = new HashSet<int>();
    public static bool Key(int vk, bool down)
    {
        if (Listens == null) { if (!kept.Contains(vk)) return false; if (!down) kept.Remove(vk); return true; }   // the rest of a press that went here
        if (!down && !kept.Contains(vk)) return false; if (down) { if (!kept.Add(vk)) return true; } else kept.Remove(vk);
        var to = Listens; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => to(vk, down))); return true;
    }

    // ---- the card on the settings page ----
    static Item editing, fresh;
    static readonly string[] kindNames = { "App or file", "Web page", App.Name + " panel", "Paste text" }; static readonly string[] kindGlyphs = { "\uE8E5", "\uE774", "\uE737", "\uE77F" };
    static bool Still { get { return !Motions.Full; } }
    public static void Card(StackPanel page, Action<string, string, Action<string>> pick, Action again)
    {
        page.Children.Add(Set.Head("Your own shortcuts")); var c = Set.Card(page);
        foreach (var one in All.ToList())
        {
            var it = one; if (it == editing) continue; var caps = new KeyCaps(27, false, false).Rest(Names(it.Mods, it.Vk)); caps.Margin = new Thickness(0); FrameworkElement row = null;
            if (it == fresh) { fresh = null; caps.Loaded += (s, e) => caps.Play(Names(it.Mods, it.Vk)); }
            var edit = Set.Button("Edit", () => { editing = it; again(); }); edit.Margin = new Thickness(14, 0, 8, 0);
            row = Set.Row(c, Verb(it), it.Taken ? "Another app has these keys now." : null, Set.Side(caps, edit, Set.Button("Delete", () => Away(row, () => { All.Remove(it); Save(); again(); }))));
        }
        Editor(c, pick, again);
    }
    static void Away(FrameworkElement e, Action then)
    {
        if (Still) { Motions.FadeOut(e, then); return; } e.IsHitTestVisible = false; var k = new ScaleTransform(1, 1); e.LayoutTransform = k; var ease = new CubicEase { EasingMode = EasingMode.EaseIn }; var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(190)) { EasingFunction = ease }; a.Completed += (s, x) => then();
        e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120))); k.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
    internal static void Arrive(UIElement e, int after)
    {
        Motions.FadeIn(e); if (Still) return; var t = new TranslateTransform(0, 12); e.RenderTransform = t; e.Opacity = 0; var at = TimeSpan.FromMilliseconds(after);
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(380)) { BeginTime = at, EasingFunction = new BackEase { Amplitude = .7, EasingMode = EasingMode.EaseOut } }); e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)) { BeginTime = at });
    }

    static void Editor(StackPanel c, Action<string, string, Action<string>> pick, Action again)
    {
        var from = editing ?? new Item(); int kind = Array.IndexOf(Kinds, from.Kind); string panel = from.Kind == "panel" ? from.Arg : "", app = from.Kind == "open" ? from.Arg : "", appName = from.Name;
        var form = new StackPanel { Margin = new Thickness(16, 14, 16, 16) }; form.Children.Add(Set.T(editing == null ? "Add a shortcut" : "Change this one", 14, true, null));
        var wrong = Set.T("", 12.5, true, Skin.Text); wrong.VerticalAlignment = VerticalAlignment.Center; wrong.Margin = new Thickness(6, 0, 0, 0); Action<string> say = s => { wrong.Text = s; if (s.Length > 0) Arrive(wrong, 0); };
        var rec = new KeyRecorder(from.Mods, from.Vk, editing) { Margin = new Thickness(0, 10, 0, 12) }; form.Children.Add(rec); rec.Pressed += () => say("");

        var room = new Grid { MinHeight = 74 }; var place = new List<FrameworkElement>();
        // an app or a file: its name finds it, or choose it
        var file = Set.Input("Type an app's name", from.Kind == "open" ? from.Name : "", 0); var fbox = Set.Box(file); var hits = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; var choose = Set.Button("Choose a file", () => pick("Choose an app or a file", "Everything|*.*", f => { app = f; appName = Path.GetFileNameWithoutExtension(f); fbox.Text = appName; hits.Children.Clear(); say(""); })); choose.Margin = new Thickness(8, 0, 0, 0);
        var line = new DockPanel(); DockPanel.SetDock(choose, Dock.Right); line.Children.Add(choose); line.Children.Add(file); place.Add(new StackPanel { Children = { line, hits } });
        List<AppCatalog.Entry> apps = null; bool asked = false; Action find = () =>
        {
            hits.Children.Clear(); string q = fbox.Text.Trim(); if (apps == null || q.Length == 0 || app.Length > 0 && q == appName) return;
            int n = 0; foreach (var a in SearchPanel.Apps(apps, q).Take(5)) { var hit = a; var b = Set.Button(a.Name, () => { app = hit.Key; appName = hit.Name; fbox.Text = hit.Name; hits.Children.Clear(); say(""); }); b.Margin = new Thickness(0, 0, 6, 6); hits.Children.Add(b); Arrive(b, 35 * n++); }
        };
        fbox.TextChanged += (s, e) =>
        {
            if (app.Length > 0 && fbox.Text != appName) app = ""; find(); if (asked) return; asked = true;
            var t = new System.Threading.Thread(() => { var got = AppCatalog.All(); App.UI.BeginInvoke(new Action(() => { apps = got; find(); })); }); t.SetApartmentState(System.Threading.ApartmentState.STA); t.IsBackground = true; t.Start();
        };
        var web = Set.Input("example.com", from.Kind == "web" ? from.Arg : "", 0); web.VerticalAlignment = VerticalAlignment.Top; place.Add(web);
        var tiles = new WrapPanel { Margin = new Thickness(0, 0, -6, 0) }; Action paint = null; foreach (var one in Panels)
        {
            var p = one; var g = UI.Glyph(p.Glyph, 13, null); var t = Set.T(p.Name, 12.5, true, null); t.TextWrapping = TextWrapping.NoWrap; t.Margin = new Thickness(8, 0, 0, 0); Border b = null; b = Set.Press(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(11, 7, 13, 8), Children = { g, t } }, 10, () => { panel = p.Id; paint(); say(""); }, null); b.Margin = new Thickness(0, 0, 6, 6);
            paint += () => { bool on = panel == p.Id; b.Background = on ? Skin.Pick : Skin.Line; g.Foreground = t.Foreground = on ? Skin.OnPick : Skin.Text; }; tiles.Children.Add(b);
        }
        paint(); place.Add(tiles);
        var text = Set.Input("The text to paste", from.Kind == "text" ? from.Arg : "", 0); var tb = Set.Box(text); tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.MaxLength = 5000; tb.MinHeight = 76; tb.MaxHeight = 170; tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; tb.VerticalContentAlignment = VerticalAlignment.Top; var th = (FrameworkElement)text.Children[1]; th.VerticalAlignment = VerticalAlignment.Top; th.Margin = new Thickness(12, 7, 0, 0);
        var careful = Set.T("Kept on this PC as plain text, so not for passwords.", 12, false, Skin.Soft); careful.Margin = new Thickness(3, 6, 0, 0); place.Add(new StackPanel { Children = { text, careful } });

        Action<bool> show = move => { for (int i = 0; i < place.Count; i++) place[i].Visibility = i == kind ? Visibility.Visible : Visibility.Collapsed; if (move) Arrive(place[kind], 0); }; foreach (var p in place) room.Children.Add(p); show(false);
        var kinds = Set.Choice(kindNames, kind, n => { if (kind == n) return; kind = n; say(""); show(true); }); kinds.Margin = new Thickness(0, 0, 0, 12); form.Children.Add(kinds); form.Children.Add(room);

        var ok = Set.Button(editing == null ? "Add" : "Save", () =>
        {
            string arg = "", name = "", bad = null;
            if (rec.Vk == 0) bad = "Press the keys first."; else if (kind == 0) { arg = app; name = appName; if (arg.Length == 0) { string typed = fbox.Text.Trim().Trim('"'); if (Path.IsPathRooted(Safe(typed)) && (File.Exists(typed) || Directory.Exists(typed))) { arg = typed; name = Path.GetFileNameWithoutExtension(typed); if (name.Length == 0) name = typed; } else bad = "Pick the app from the list, or choose a file."; } }
            else if (kind == 1) { arg = Web(Set.Box(web).Text); if (arg == null) bad = "That is not a web address."; else name = new Uri(arg).Host.Replace("www.", ""); }
            else if (kind == 2) { arg = panel; if (arg.Length == 0) bad = "Choose what to open."; } else { arg = tb.Text; if (arg.Trim().Length == 0) bad = "Write the text first."; }
            if (bad == null) bad = Refused(rec.Mods, rec.Vk, editing); if (bad == null && editing == null && All.Count >= 40) bad = "40 shortcuts is the most."; if (bad != null) { say(bad); rec.Shake(); return; }
            var it = editing ?? new Item(); it.Mods = rec.Mods; it.Vk = rec.Vk; it.Kind = Kinds[kind]; it.Arg = arg; it.Name = name; if (editing == null) All.Add(it); editing = null; fresh = it; bool saved = Save(); again(); if (!saved) Osd.Show("\uE783", "The shortcut could not be saved", -1);
        }, true);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) }; foot.Children.Add(ok); if (editing != null) foot.Children.Add(Set.Button("Cancel", () => { editing = null; again(); })); foot.Children.Add(wrong); form.Children.Add(foot);
        Set.Add(c, form);
    }
    static string Safe(string s) { return s.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ? "" : s; }

    internal static void Test(Action<string, bool> check)
    {
        var t = new Item { Mods = Ctrl | Alt, Vk = 0x4B, Kind = "text", Name = "", Arg = "Hi\\there\tyou\r\nbye" }; var r = Parse(Format(t));
        check("own shortcuts: a saved one reads back, a broken line is left out", r != null && r.Arg == t.Arg && r.Mods == 3 && r.Vk == 0x4B && r.Kind == "text" && !Format(t).Contains("\n") && Parse("3\t75\topen\tx") == null && Parse("2\t67\topen\tx\ty") == null && Parse("a\tb\tc\td\te") == null && Parse("3\t75\tformat\tx\ty") == null && Parse("") == null);
        check("own shortcuts: keys in words", Text(Ctrl | Alt | Shift, 0x4B) == "Ctrl+Alt+Shift+K" && Text(Win | Alt, 0x31) == "Win+Alt+1" && Text(0, 0x7C) == "F13" && Text(Ctrl | Alt, 0x26) == "Ctrl+Alt+\u2191" && Text(Alt, 0x61) == "Alt+Num 1" && ModOf(0xA5) == Alt && ModOf(0x5C) == Win && ModOf(0x41) == 0);
        Func<int, int, bool> ok = (m, v) => Why(m, v) == null;
        check("own shortcuts: common keys stay with the apps", !ok(0, 0x41) && !ok(Shift, 0x41) && !ok(0, 0x70) && !ok(Ctrl, 0x43) && !ok(Ctrl, 0x56) && !ok(Ctrl, 0x25) && !ok(Ctrl | Shift, 0x1B) && !ok(Ctrl | Shift, 0x54) && !ok(Alt, 0x09) && !ok(Alt, 0x73) && !ok(Alt, 0x20) && !ok(Ctrl | Alt, 0x46) && !ok(Ctrl | Alt, 0x2E) && !ok(Win, 0x4C) && !ok(Ctrl | Alt, 0x11) && !ok(Ctrl | Alt, 0));
        check("own shortcuts: the rest is yours", ok(0, 0x7C) && ok(0, 0x87) && ok(Ctrl | Alt, 0x4B) && ok(Alt, 0x4B) && ok(Win | Shift, 0x4B) && ok(Ctrl, 0x78) && ok(Ctrl | Shift, 0x4B));
        check("own shortcuts: only web pages count as one", Web("example.com/a") == "https://example.com/a" && Web("http://localhost:80/") == "http://localhost/" && Web("file:///c:/x.exe") == null && Web("javascript:alert(1)") == null && Web("calc") == null && Web("a b.com") == null && Web("") == null);
        var win = new Native.RECT { Left = 100, Top = 100, Right = 500, Bottom = 400 }; Func<Native.RECT, string> say = q => q.Left + "," + q.Top + "," + q.Right + "," + q.Bottom;
        check("alt drag: the near corner follows, the far one stays", say(AltDrag.Size(win, false, false, 50, -20, 120, 40)) == "100,100,550,380" && say(AltDrag.Size(win, true, true, 50, -20, 120, 40)) == "150,80,500,400" && say(AltDrag.Size(win, true, false, -10, 10, 120, 40)) == "90,100,500,410");
        check("alt drag: never smaller than allowed, and the far corner still stays", say(AltDrag.Size(win, true, true, 900, 900, 120, 40)) == "380,360,500,400" && say(AltDrag.Size(win, false, true, -900, 0, 200, 40)) == "100,100,300,400");
        check("alt drag: a maximized window comes off under the cursor, full screen is left alone", say(AltDrag.Loose(new Native.RECT { Right = 2000, Bottom = 1000 }, 800, 600, 1000, 100)) == "600,40,1400,640" && AltDrag.Covers(new Native.RECT { Right = 1920, Bottom = 1080 }, new Native.RECT { Right = 1920, Bottom = 1080 }) && !AltDrag.Covers(win, new Native.RECT { Right = 1920, Bottom = 1080 }) && !AltDrag.On);
        var keep = Listens; Listens = null; check("own shortcuts: no key is held back unless you record", !Key(0x41, true) && !Key(0x41, false)); Listens = keep;
        var k = new KeyCaps(40, false, true); k.Play(new[] { "Ctrl", "Alt", "K" }); int n = 0; while (k.Step(.016) && n < 400) n++; check("keycaps come to rest", n > 20 && n < 130);
        var gm = new GripMark(false, false, false); for (n = 0; gm.Step(.016, 0, 0) && n < 400;) n++; gm.Gone = true; int m2 = 0; while (gm.Step(.016, 0, 0) && m2 < 400) m2++; check("the grip comes to rest and lets go", n > 5 && n < 90 && m2 > 5 && m2 < 30);
    }

    // both moments as film strips, for --render
    internal static void Pictures(string dir, Action<Window, double, string> snap)
    {
        Func<string, UIElement, Brush, Border> cell = (t, e, b) => new Border { Background = b, CornerRadius = new CornerRadius(12), Margin = new Thickness(4), Width = 226, Height = 108, Child = new Grid { Children = { e, new TextBlock { Text = t, FontSize = 10, Foreground = UI.Grey, Margin = new Thickness(9, 6, 0, 0) } } } };
        foreach (bool dark in new[] { false, true })
        {
            Skin.Force = dark; Skin.Refresh(); var sheet = new WrapPanel { Background = dark ? UI.B(0xFF17171B) : UI.B(0xFFF7F7F9) };
            foreach (int ms in new[] { 40, 100, 170, 300, 420, 540, 640, 900 }) { var k = new KeyCaps(40, false, true) { Width = 210, VerticalAlignment = VerticalAlignment.Center }; k.Measure(new Size(210, 60)); k.Arrange(new Rect(0, 0, 210, 46)); k.Play(new[] { "Ctrl", "Alt", "K" }); for (int t = 0; t < ms; t += 10) k.Step(.01); sheet.Children.Add(cell(ms + " ms", k, dark ? UI.B(0x12FFFFFF) : UI.B(0x0D000000))); }
            foreach (int ms in new[] { 20, 60, 110, 170 }) { var k = new KeyCaps(40, false, true) { Width = 210, VerticalAlignment = VerticalAlignment.Center }; k.Measure(new Size(210, 60)); k.Arrange(new Rect(0, 0, 210, 46)); k.Rest(new[] { "Ctrl", "C" }); k.Refuse(); for (int t = 0; t < ms; t += 10) k.Step(.01); sheet.Children.Add(cell("refused, " + ms + " ms", k, dark ? UI.B(0x12FFFFFF) : UI.B(0x0D000000))); }
            snap(new Window { Content = sheet }, 4 * 234, Path.Combine(dir, "strip-keycaps-" + (dark ? "dark" : "light") + ".png"));
        }
        var kept = All; foreach (bool dark in new[] { false, true })   // the card, with one of each kind and each of them open
        {
            Skin.Force = dark; Skin.Refresh(); all = new List<Item> { new Item { Mods = Ctrl | Alt, Vk = 0x53, Kind = "open", Name = "Spotify", Arg = "x" }, new Item { Mods = Win | Alt, Vk = 0x47, Kind = "web", Name = "github.com", Arg = "https://github.com/", Taken = true }, new Item { Mods = Ctrl | Alt | Shift, Vk = 0x4E, Kind = "panel", Arg = "notes" }, new Item { Mods = 0, Vk = 0x7C, Kind = "text", Arg = "Kind regards,\nSam" } };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Skin.Back }; foreach (var it in new Item[] { null, all[2], all[3] }) { editing = it; var p = new StackPanel { Width = 640, Margin = new Thickness(16) }; Card(p, null, null); row.Children.Add(p); } editing = null;
            snap(new Window { Content = row }, 3 * 672, Path.Combine(dir, "own-shortcuts-" + (dark ? "dark" : "light") + ".png"));
        }
        all = kept; Skin.Force = null; Skin.Refresh();
        var grips = new WrapPanel(); var sky = new LinearGradientBrush(Color.FromRgb(236, 238, 242), Color.FromRgb(74, 84, 110), 20); sky.Freeze();
        foreach (bool size in new[] { false, true }) foreach (int ms in new[] { 30, 90, 170, 330, 620, 700, 780, 900 })
        {
            var g = new GripMark(size, true, true) { Width = 132, Height = 132 }; for (int t = 0; t < ms; t += 10) { if (t >= 620) g.Gone = true; g.Step(.01, t > 180 && t < 560 ? 1500 : 0, t > 180 && t < 560 ? 700 : 0); }
            grips.Children.Add(new Border { Background = sky, Width = 132, Height = 132, Margin = new Thickness(3), CornerRadius = new CornerRadius(12), Child = new Grid { Children = { g, new TextBlock { Text = ms + " ms", FontSize = 10, Foreground = UI.B(0xFF333333), Margin = new Thickness(8, 5, 0, 0) } } } });
        }
        snap(new Window { Content = grips }, 8 * 138, Path.Combine(dir, "strip-grip.png"));
    }
}

// Where the keys are recorded: a soft hollow the caps fall into. Click it, or Tab to it and press Enter; Esc or a click elsewhere stops.
class KeyRecorder : Border
{
    public int Mods, Vk; public event Action Pressed; readonly KeyCaps caps = new KeyCaps(42, false, true) { VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock says = Set.T("", 13, false, Skin.Soft); readonly Border rim = new Border { CornerRadius = new CornerRadius(14), BorderBrush = Skin.Pick, BorderThickness = new Thickness(2), Opacity = 0 };
    readonly TextBlock sign = UI.Glyph("\uE765", 26, Skin.Soft); readonly MyKeys.Item but; int now; bool on; readonly Action<int, bool> hear; const string Idle = "Click here and press your keys", Again = "Click to press other keys";
    public KeyRecorder(int mods, int vk, MyKeys.Item editing)
    {
        Mods = mods; Vk = vk; but = editing; hear = Hear; Height = 108; CornerRadius = new CornerRadius(14); Background = Skin.Line; Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null; System.Windows.Automation.AutomationProperties.SetName(this, "Record a key combination");
        says.HorizontalAlignment = HorizontalAlignment.Center; says.VerticalAlignment = VerticalAlignment.Bottom; says.Margin = new Thickness(12, 0, 12, 10); says.TextAlignment = TextAlignment.Center; caps.Margin = new Thickness(8, 0, 8, 22);
        var lip = new Border { CornerRadius = new CornerRadius(14), BorderBrush = Skin.Line, BorderThickness = new Thickness(1, 1.5, 1, 0), IsHitTestVisible = false }; sign.Margin = new Thickness(0, 0, 0, 20); sign.Opacity = Vk == 0 ? .7 : 0; Child = new Grid { Children = { lip, sign, caps, says, rim } };
        if (Vk != 0) { caps.Rest(MyKeys.Names(Mods, Vk)); says.Text = Again; } else says.Text = Idle;
        MouseLeftButtonDown += (s, e) => { e.Handled = true; if (on) Stop(); else { Focus(); Begin(); } }; KeyDown += (s, e) => { if (!on && (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space)) { e.Handled = true; Begin(); } };
        LostKeyboardFocus += (s, e) => Stop(); Unloaded += (s, e) => Stop(); MouseEnter += (s, e) => { if (!on) UI.Animate(rim, OpacityProperty, .35, 160); }; MouseLeave += (s, e) => { if (!on) UI.Animate(rim, OpacityProperty, 0, 200); }; GotKeyboardFocus += (s, e) => { if (!on && InputManager.Current.MostRecentInputDevice is KeyboardDevice) UI.Animate(rim, OpacityProperty, .6, 160); };
    }
    void Say(string t) { if (says.Text == t) return; says.Text = t; if (SystemParameters.ClientAreaAnimation) says.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))); }
    void Begin() { on = true; refused = false; now = 0; UI.Animate(sign, OpacityProperty, 0, 140); Vk = Mods = 0; caps.Clear(); MyKeys.Listens = hear; UI.Animate(rim, OpacityProperty, 1, 160); Say("Hold Ctrl, Alt or Win and press a key. Esc stops."); if (Pressed != null) Pressed(); }
    void Stop() { if (MyKeys.Listens == hear) MyKeys.Listens = null; if (!on) return; on = false; UI.Animate(rim, OpacityProperty, 0, 220); if (Vk == 0) { caps.Clear(); Say(Idle); UI.Animate(sign, OpacityProperty, .7, 260); } else Say(Again); }
    public void Shake() { caps.Refuse(); }

    internal void Hear(int vk, bool down)
    {
        if (!on) { if (!down) caps.LetGo(null); return; }   // the last keys come up after the combination is complete
        int m = MyKeys.ModOf(vk);
        if (m != 0) { now = down ? now | m : now & ~m; if (down) caps.Hold(MyKeys.Names(now), null); else if (now == 0 && !refused) caps.Clear(); else caps.LetGo(MyKeys.Names(m)[0]); if (now == 0) refused = false; else if (down) Say("Now a letter, a number or an F-key"); return; }
        if (!down) return; if (vk == 0x1B && now == 0) { Stop(); return; }
        var names = MyKeys.Names(now, vk); caps.Hold(names, names[names.Count - 1]); string why = MyKeys.Refused(now, vk, but); if (Pressed != null) Pressed();
        if (why != null) { refused = true; caps.Refuse(); Say(why); return; } Mods = now; Vk = vk; caps.Join(); Stop();
    }
    bool refused;
}

partial class Notch
{
    // your shortcut as small keycaps in the notch, pressed once, with what it did beside them
    KeyCaps osdCaps; double capsW;
    void HearKeys() { Action<MyKeys.Item, string> ran = (i, says) => ShowKeys(MyKeys.Names(i.Mods, i.Vk), says); MyKeys.Ran += ran; Closed += (s, e) => MyKeys.Ran -= ran; }
    void ShowKeys(List<string> keys, string says)
    {
        ShowOsd("", says, -1); osdUntil = DateTime.Now.AddMilliseconds(1900); osdCaps = new KeyCaps(21, true, false) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) }; osdCaps.Play(keys);
        osdCaps.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); capsW = osdCaps.DesiredSize.Width - 22; osdGlyph.Visibility = Visibility.Collapsed; DockPanel.SetDock(osdCaps, Dock.Left); ((DockPanel)osd.Children[0]).Children.Insert(0, osdCaps); Layout();
    }
    void NoKeys() { if (osdCaps == null) return; ((DockPanel)osd.Children[0]).Children.Remove(osdCaps); osdCaps = null; capsW = 0; osdGlyph.Visibility = Visibility.Visible; }

    internal static void KeyPictures(string dir, Action<Window, double, string> snap)
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (int ms in new[] { 60, 150, 260, 420, 540, 900 })
        {
            var n = new Notch(); n.ShowKeys(new List<string> { "Ctrl", "Alt", "K" }, "Spotify"); for (int t = 0; t < ms; t += 10) n.osdCaps.Step(.01); if (n.springing) { CompositionTarget.Rendering -= n.Spring; n.springing = false; } n.clock.Stop();
            var d = n.osd; ((Panel)d.Parent).Children.Remove(d); d.BeginAnimation(OpacityProperty, null); d.Opacity = 1; all.Children.Add(new Border { Width = n.OsdWidth(), Height = 38, Margin = new Thickness(8), Background = Brushes.Black, CornerRadius = new CornerRadius(0, 0, 19, 19), Child = d }); n.Close();
        }
        snap(new Window { Content = all }, 660, System.IO.Path.Combine(dir, "strip-keys-notch.png"));
    }
}
