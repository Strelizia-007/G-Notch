using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Short words that become long ones while you type, in any app: ;mail turns into your address. In data\expander.txt.
// It has to see what is typed, so: it looks only while you have such words, holds the last few characters in memory, and forgets them at every click, arrow key and change of window.
static class Expander
{
    public class Item { public string Short = "", Text = ""; } static readonly string File_ = Path.Combine(Settings.DataDir, "expander.txt"); static volatile List<Item> all; public static event Action Changed; const int Longest = 24;
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public int Type; public KEY Key; } [StructLayout(LayoutKind.Sequential, Size = 32)] struct KEY { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int size); [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk); [DllImport("user32.dll")] static extern short GetKeyState(int vk); [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder to, int max, uint flags, IntPtr layout);
    public static List<Item> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(i => i != null).ToList()); } }
    internal static string Write(Item i) { return i.Short + "\t" + i.Text.Replace("\\", "\\\\").Replace("\r\n", "\n").Replace("\n", "\\n").Replace("\t", "\\t"); } internal static Item Read(string l) { int t = l.IndexOf('\t'); if (t < 0 || !Good(l.Substring(0, t))) return null; return new Item { Short = l.Substring(0, t), Text = Regex.Replace(l.Substring(t + 1), @"\\(.)", m => m.Groups[1].Value == "n" ? "\n" : m.Groups[1].Value == "t" ? "\t" : m.Groups[1].Value) }; }
    public static bool Good(string s) { return s.Length >= 2 && s.Length <= Longest && !s.Any(char.IsWhiteSpace); }
    static void Keep(List<Item> l) { all = l; Settings.Write(File_, l.Select(Write)); if (Changed != null) Changed(); } public static void Set_(string s, string text) { var l = All.Where(i => i.Short != s).ToList(); l.Insert(0, new Item { Short = s, Text = text }); Keep(l); } public static void Remove(Item i) { Keep(All.Where(x => x != i).ToList()); }
    public static bool On { get { return Settings.Bool("expander.on", true); } } static volatile bool live; public static void Start() { Action look = () => live = Settings.Enabled && On && All.Count > 0; look(); Settings.Changed += look; Changed += look; }

    // ---- watching ----
    static bool trying; internal static void Try() { trying = live = true; all = new[] { ";hi\tHello \u20B9 {cursor},\\nbye", "brb\tbe right back" }.Select(Read).ToList(); }   // for a test with sent keys; not saved
    static readonly StringBuilder last = new StringBuilder(); static IntPtr where; public static void Forget() { if (last.Length > 0) last.Clear(); }
    // what the typed characters, with this one at their end, mean: the word that is finished, and whether the last character only ended it. A word that starts with a sign acts at once, one of letters needs a space or a sign after it
    internal static Item Match(List<Item> l, string typed, out bool ended)
    {
        ended = false; if (typed.Length == 0) return null; char c = typed[typed.Length - 1]; foreach (var i in l.OrderByDescending(x => x.Short.Length)) { bool sign = !char.IsLetterOrDigit(i.Short[0]); if (sign) { if (typed.EndsWith(i.Short, StringComparison.Ordinal)) return i; continue; } if (char.IsLetterOrDigit(c) || c == '\'' || !typed.Substring(0, typed.Length - 1).EndsWith(i.Short, StringComparison.Ordinal)) continue; int at = typed.Length - 2 - i.Short.Length; if (at >= 0 && (char.IsLetterOrDigit(typed[at]) || typed[at] == '\'' || typed[at] == '@' || typed[at] == '.' || typed[at] == '/' || typed[at] == '_' || typed[at] == '-')) continue; ended = true; return i; } return null;
    }
    // from the keyboard hook. True: this key is not passed on, the long text comes in its place
    public static bool Key(int vk, bool press, IntPtr l)
    {
        if (!live || !press) return false; int flags = Marshal.ReadInt32(l, 8); if ((flags & 0x10) != 0 && (!trying || Marshal.ReadInt64(l, 16) == 0x474E)) return false;   // sent by a program, ours too
        if (vk >= 0xA0 && vk <= 0xA1 || vk == 0x10 || vk == 0x14) return false; if ((GetAsyncKeyState(0x11) & 0x8000) != 0 != ((GetAsyncKeyState(0x12) & 0x8000) != 0) || (GetAsyncKeyState(0x5B) | GetAsyncKeyState(0x5C)) < 0) { Forget(); return false; }   // a shortcut; Ctrl and Alt together are AltGr
        if (vk == 0x08) { if (last.Length > 0) last.Length--; return false; } if (vk < 0x20 || vk >= 0x21 && vk <= 0x2E || vk >= 0x70 && vk <= 0x87) { Forget(); return false; } IntPtr f = Native.GetForegroundWindow(); if (f != where) { Forget(); where = f; }
        uint pid, thread = Native.GetWindowThreadProcessId(f, out pid); var state = new byte[256]; foreach (int k in new[] { 0x10, 0x11, 0x12 }) if ((GetAsyncKeyState(k) & 0x8000) != 0) state[k] = 0x80; if ((GetKeyState(0x14) & 1) != 0) state[0x14] = 1; var to = new StringBuilder(8); int n = ToUnicodeEx((uint)vk, (uint)Marshal.ReadInt32(l, 4), state, to, 8, 4, GetKeyboardLayout(thread)); if (n != 1 || char.IsControl(to[0])) { if (n != 0) Forget(); return false; }   // 4: leaves accents that wait for their letter alone
        last.Append(to[0]); if (last.Length > Longest + 8) last.Remove(0, last.Length - Longest - 8); bool ended; var hit = Match(All, last.ToString(), out ended); if (hit == null) return false; string tail = ended ? to[0].ToString() : ""; int back = ended ? hit.Short.Length : hit.Short.Length - 1; Forget(); App.UI.BeginInvoke(new Action(() => Send(back, hit.Text, tail))); return true;
    }
    // {date}, {time}, {day}, {clipboard} and {cursor}; from: how many characters the cursor goes back at the end
    internal static string Fill(string s, DateTime now, Func<string> copied, out int from) { s = Regex.Replace(s, @"\{(date|time|day|clipboard)\}", m => m.Groups[1].Value == "date" ? now.ToString("d") : m.Groups[1].Value == "time" ? now.ToString("t") : m.Groups[1].Value == "day" ? now.ToString("dddd") : copied()); int at = s.IndexOf("{cursor}", StringComparison.Ordinal); s = s.Replace("{cursor}", ""); from = at < 0 ? 0 : s.Length - at; return s; }
    // one key, down or up, marked as ours
    internal static void Press(int vk, bool up) { bool far = vk >= 0x21 && vk <= 0x2E && vk != 0x2C || vk >= 0x5B && vk <= 0x5D || vk == 0xA3 || vk == 0xA5 || vk == 0x6F || vk == 0x90 || vk >= 0xAD && vk <= 0xB3; SendInput(1, new[] { new INPUT { Type = 1, Key = new KEY { Vk = (ushort)vk, Scan = (ushort)MapVirtualKey((uint)vk, 0), Flags = (up ? 2u : 0) | (far ? 1u : 0), Extra = (IntPtr)0x474E } } }, Marshal.SizeOf(typeof(INPUT))); }
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint vk, uint how);
    static void Send(int back, string text, string tail)
    {
        int from; text = Fill(text.Replace("\r", ""), DateTime.Now, () => { try { return Clipboard.ContainsText() ? Clipboard.GetText().Replace("\r", "") : ""; } catch (Exception) { return ""; } }, out from); if (text.Length > 4000) text = text.Substring(0, 4000); if (from > 0) tail = ""; var l = new List<INPUT>(); Action<ushort, uint> vk = (k, f) => l.Add(new INPUT { Type = 1, Key = new KEY { Vk = k, Flags = f, Extra = (IntPtr)0x474E } }); Action<ushort> tap = k => { vk(k, 0); vk(k, 2); }; bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0; if (shift) { vk(0xA0, 2); vk(0xA1, 2); } for (int i = 0; i < back; i++) tap(8);
        foreach (char c in text + tail) { if (c == '\n') { vk(0xA0, 0); tap(0x0D); vk(0xA0, 2); continue; } if (c == '\t') { tap(9); continue; } l.Add(new INPUT { Type = 1, Key = new KEY { Scan = c, Flags = 4, Extra = (IntPtr)0x474E } }); l.Add(new INPUT { Type = 1, Key = new KEY { Scan = c, Flags = 6, Extra = (IntPtr)0x474E } }); } for (int i = 0; i < Math.Min(from, 2000); i++) { vk(0x25, 1); vk(0x25, 3); }   // a new line with Shift: chats send at Enter alone
        for (int i = 0; i < l.Count; i += 200) { var part = l.Skip(i).Take(200).ToArray(); SendInput((uint)part.Length, part, Marshal.SizeOf(typeof(INPUT))); }
    }
    public static string State { get { return !On ? "Off" : All.Count == 0 ? "Short words to long" : All.Count + (All.Count == 1 ? " word" : " words"); } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(text expander|expander|expand|snippets?|abbreviations?)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE8D2", Text = "Text expander", Kind = State, Act = () => App.Open(new ExpanderPanel()) }; var m = Regex.Match(q, @"^(?:expand|snippet) (\S+) ?= ?(.+)$", RegexOptions.IgnoreCase); if (m.Success && Good(m.Groups[1].Value)) { string s = m.Groups[1].Value, t = m.Groups[2].Value; yield return new Orders.Order { Glyph = "\uE710", Text = s + " becomes " + (t.Length > 40 ? t.Substring(0, 39) + "\u2026" : t), Kind = "New short word", Act = () => { Set_(s, t); Osd.Show("\uE8D2", s + " is ready", -1); } }; }
    }
}

class ExpanderPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly TextBox small = Kit.Input(";mail"), long_ = Kit.Input("What it becomes. {date} {time} {clipboard} {cursor} work too"); readonly TextBlock says = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); readonly Border add; const string Hint = "Start it with a sign such as ; and it acts at once. A plain word acts after a space.";
    public ExpanderPanel() : base(500)
    {
        Title = "Text expander"; ConfigWindow.ThinBars(this); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; TextBlock w = null; var on = Kit.Pill(Expander.On ? "On" : "Off", () => { Settings.Set("expander.on", !Expander.On); w.Text = Expander.On ? "On" : "Off"; }); w = (TextBlock)on.Child; DockPanel.SetDock(on, Dock.Right); head.Children.Add(on); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; small.Width = 104; small.Margin = new Thickness(0, 0, 8, 0); small.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(small, Dock.Left); row.Children.Add(small); long_.AcceptsReturn = true; long_.TextWrapping = TextWrapping.Wrap; long_.MaxHeight = 130; long_.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; row.Children.Add(long_); Body.Children.Add(row); var foot = new DockPanel { Margin = new Thickness(0, 9, 0, 0) }; add = Kit.Pill("Add", Add); add.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(add, Dock.Right); foot.Children.Add(add); says.Text = Hint; says.TextWrapping = TextWrapping.Wrap; says.VerticalAlignment = VerticalAlignment.Center; says.Margin = new Thickness(4, 0, 0, 0); foot.Children.Add(says); Body.Children.Add(foot);
        small.KeyDown += (s, e) => { if (e.Key == Key.Enter) { long_.Focus(); e.Handled = true; } }; long_.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { Add(); e.Handled = true; } }; Expander.Changed += Fill; Closed += (s, e) => Expander.Changed -= Fill; Loaded += (s, e) => small.Focus(); Fill();
    }
    void Add() { string s = small.Text.Trim(); if (!Expander.Good(s)) { says.Text = "The short one needs 2 to 24 characters, without a space."; small.Focus(); return; } if (long_.Text.Trim().Length == 0) { says.Text = "And what should it become?"; long_.Focus(); return; } Expander.Set_(s, long_.Text); small.Text = long_.Text = ""; says.Text = "Ready. Type " + s + " anywhere."; small.Focus(); }
    void Fill()
    {
        list.Children.Clear(); if (Expander.All.Count == 0) { var t = UI.Text("Type ;mail anywhere and your address stands there. Add your first below. What you type is not kept or sent; without words here, nothing is looked at.", 13, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(4, 2, 4, 4); list.Children.Add(t); } int k = 0;
        foreach (var x in Expander.All) { var i = x; var d = new DockPanel { Margin = new Thickness(11, 9, 6, 9) }; var tag = new Border { Background = Mat.S(Color.FromArgb(0x40, UI.Accent.Color.R, UI.Accent.Color.G, UI.Accent.Color.B)), CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 4, 9, 5), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = i.Short, Foreground = UI.White, FontSize = 13, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Cascadia Mono, Consolas") } }; d.Children.Add(tag); var del = UI.IconButton("\uE711", 9, () => Expander.Remove(i), "Delete"); DockPanel.SetDock(del, Dock.Right); d.Children.Add(del); var t = UI.Text(Regex.Replace(i.Text, @"\s+", " "), 13, UI.Grey, FontWeights.Normal); t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); var card = UI.Clickable(d, 15, () => { small.Text = i.Short; long_.Text = i.Text; long_.Focus(); }, "Change it"); card.Background = UI.Tile; card.Margin = new Thickness(0, 0, 6, 6); list.Children.Add(card); if (Motions.Any && !IsLoaded && k < 8) Mat.Pop(card, 40 + k * 40); k++; }
    }
}
