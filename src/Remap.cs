using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// One key does the work of another: Caps Lock as Esc, say. It is done while G-Notch runs and changes nothing in Windows, so closing G-Notch gives every key back.
static class Remap
{
    // kept as 14:1B 91:A3, the key numbers of Windows
    internal static Dictionary<int, int> Read(string s) { var d = new Dictionary<int, int>(); foreach (Match m in Regex.Matches(s, @"\b([0-9A-F]{1,2}):([0-9A-F]{1,2})\b")) { int a = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber), b = int.Parse(m.Groups[2].Value, NumberStyles.HexNumber); if (Wrong(a, b) == null) d[a] = b; } return d; }
    internal static string Write(Dictionary<int, int> d) { return string.Join(" ", d.Select(p => p.Key.ToString("X2") + ":" + p.Value.ToString("X2"))); }
    // why it can't be, or null
    internal static string Wrong(int from, int to) { if (from < 8 || from > 254 || to < 0 || to > 254) return "This key can't be used"; if (from == to) return "That is the same key"; if (from == 0x5B || from == 0x5C) return "The Windows key stays: it always gets you out"; if (from >= 0x30 && from <= 0x5A && to == 0) return "A letter or a number can't be switched off"; return null; }   // to 0: the key does nothing
    static volatile Dictionary<int, int> map = new Dictionary<int, int>(); static readonly Dictionary<int, int> held = new Dictionary<int, int>(); internal static bool Trying;
    public static Dictionary<int, int> All { get { return map; } } public static void Set_(int from, int to) { var d = new Dictionary<int, int>(Read(Settings.Get("keys.map", ""))); d[from] = to; Settings.Set("keys.map", Write(d)); } public static void Remove(int from) { var d = Read(Settings.Get("keys.map", "")); d.Remove(from); Settings.Set("keys.map", Write(d)); }
    public static void Start() { Action look = () => { map = Settings.Enabled ? Read(Settings.Get("keys.map", "")) : new Dictionary<int, int>(); }; look(); Settings.Changed += look; Application.Current.Exit += (s, e) => Free(); }
    static void Free() { foreach (int to in held.Values.Where(v => v > 0).ToList()) Expander.Press(to, true); held.Clear(); }   // or a Ctrl would stay down for ever
    internal static bool Paused;   // while the panel waits for a key
    // from the keyboard hook, before everything else. True: this press is not passed on
    public static bool Key(int vk, bool press, bool sent, bool ours)
    {
        if (ours || sent && !Trying || Paused || map.Count == 0 && held.Count == 0) return false; int to; if (!press) { if (!held.TryGetValue(vk, out to)) return false; held.Remove(vk); if (to > 0) Expander.Press(to, true); return true; }
        if (held.TryGetValue(vk, out to)) { if (to > 0) Expander.Press(to, false); return true; } if (!map.TryGetValue(vk, out to)) return false; held[vk] = to; if (to > 0) Expander.Press(to, false); return true;
    }
    static readonly Dictionary<int, string> names = new Dictionary<int, string> { { 0, "Nothing" }, { 0x08, "Backspace" }, { 0x09, "Tab" }, { 0x0D, "Enter" }, { 0x13, "Pause" }, { 0x14, "Caps Lock" }, { 0x1B, "Esc" }, { 0x20, "Space" }, { 0x21, "Page Up" }, { 0x22, "Page Down" }, { 0x23, "End" }, { 0x24, "Home" }, { 0x25, "Left" }, { 0x26, "Up" }, { 0x27, "Right" }, { 0x28, "Down" }, { 0x2C, "Print Screen" }, { 0x2D, "Insert" }, { 0x2E, "Delete" }, { 0x5B, "Left Windows" }, { 0x5C, "Right Windows" }, { 0x5D, "Menu key" }, { 0x90, "Num Lock" }, { 0x91, "Scroll Lock" }, { 0xA0, "Left Shift" }, { 0xA1, "Right Shift" }, { 0xA2, "Left Ctrl" }, { 0xA3, "Right Ctrl" }, { 0xA4, "Left Alt" }, { 0xA5, "Right Alt" }, { 0xAD, "Mute" }, { 0xAE, "Volume down" }, { 0xAF, "Volume up" }, { 0xB0, "Next song" }, { 0xB1, "Song before" }, { 0xB3, "Play or pause" } };
    public static string Name(int vk) { string s; if (names.TryGetValue(vk, out s)) return s; if (vk >= 0x30 && vk <= 0x5A) return ((char)vk).ToString(); if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60); if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F); s = System.Windows.Input.KeyInterop.KeyFromVirtualKey(vk).ToString(); return s == "None" ? "Key " + vk.ToString("X2") : s; }
    static int Find(string s) { s = s.Trim().ToLowerInvariant(); s = s == "escape" ? "esc" : s == "ctrl" || s == "control" ? "left ctrl" : s == "shift" ? "left shift" : s == "alt" ? "left alt" : s == "caps" || s == "capslock" ? "caps lock" : s == "del" ? "delete" : s; foreach (var p in names) if (p.Value.ToLowerInvariant() == s) return p.Key; for (int i = 0x30; i <= 0x87; i++) if (Name(i).ToLowerInvariant() == s) return i; return -1; }
    public static string State { get { return map.Count == 0 ? "Caps Lock as Esc" : map.Count + (map.Count == 1 ? " key changed" : " keys changed"); } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(remap|remap keys?|change keys?|swap keys?|key remap(per)?)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE765", Text = "Change what keys do", Kind = State, Act = () => App.Open(new RemapPanel()) };
        var m = Regex.Match(q, "^(?:remap |make )(.+?) (?:to|as|into|act as|act like|like) (.+)$", RegexOptions.IgnoreCase); if (!m.Success) yield break; int a = Find(m.Groups[1].Value), b = Find(m.Groups[2].Value); if (a < 0 || b < 0 || Wrong(a, b) != null) yield break; yield return new Orders.Order { Glyph = "\uE765", Text = Name(a) + " works as " + Name(b), Kind = "Until you change it back", Act = () => { Set_(a, b); Osd.Show("\uE765", Name(a) + " is " + Name(b) + " now", -1); } };
    }
}

class RemapPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly Border from, to; readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.Normal); int a = -1, b = -1, waits;   // waits: 1 for the first key, 2 for the second
    const string Hint = "Click a field and press the key. Closing G-Notch gives every key back.";
    public RemapPanel() : base(470)
    {
        Title = "Change what keys do"; Body.Children.Add(Kit.Title(Title)); Body.Children.Add(list); var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) }; from = Field("Press a key", 1); to = Field("Works as", 2); var none = Kit.Pill("Nothing", () => { waits = 0; b = 0; Draw(); Done(); }); none.ToolTip = "The key does nothing"; none.VerticalAlignment = VerticalAlignment.Center; none.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(none, Dock.Right); row.Children.Add(none); var arrow = UI.Glyph("\uE72A", 14, UI.Grey); arrow.Margin = new Thickness(10, 0, 10, 0); arrow.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(from); row.Children.Add(arrow); row.Children.Add(to); Body.Children.Add(row);
        var quick = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; foreach (var x in new[] { new[] { 0x14, 0x1B }, new[] { 0x14, 0xA2 }, new[] { 0x14, 0x08 }, new[] { 0x91, 0xB3 } }) { int p = x[0], q = x[1]; quick.Children.Add(Kit.Pill(Remap.Name(p) + " \u2192 " + Remap.Name(q), () => { Remap.Set_(p, q); Fill(); })); } Body.Children.Add(quick); says.Text = Hint; says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(4, 8, 0, 0); Body.Children.Add(says);
        Focusable = true; Loaded += (s, e) => Focus(); PreviewKeyDown += (s, e) => { if (waits == 0) return; e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key; int vk = KeyInterop.VirtualKeyFromKey(k); if (vk == 0) return; if (waits == 1) { a = vk; Wait(2); } else { b = vk; Wait(0); Done(); } }; Closed += (s, e) => Remap.Paused = false; Deactivated += (s, e) => Remap.Paused = false; Fill(); Draw();
    }
    Border Field(string hint, int n) { var t = UI.Text(hint, 14, UI.Grey, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; var f = UI.Clickable(t, 14, () => Wait(n), null); f.Width = 134; f.Height = 46; f.Background = UI.Tile; f.BorderThickness = new Thickness(2); return f; }
    void Wait(int n) { waits = n; Remap.Paused = n > 0; if (n > 0) Focus(); Draw(); }
    void Draw() { foreach (var x in new[] { Tuple.Create(from, a, 1, "Press a key"), Tuple.Create(to, b, 2, "Works as") }) { var t = (TextBlock)x.Item1.Child; t.Text = x.Item2 >= 0 ? Remap.Name(x.Item2) : waits == x.Item3 ? "Press it now" : x.Item4; t.Foreground = x.Item2 >= 0 || waits == x.Item3 ? UI.White : UI.Grey; x.Item1.BorderBrush = waits == x.Item3 ? (Brush)UI.Accent : Brushes.Transparent; } }
    void Done() { if (a < 0 || b < 0) return; string w = Remap.Wrong(a, b); says.Text = w ?? Hint; if (w == null) { Remap.Set_(a, b); Fill(); } a = b = -1; Draw(); }
    static Border Cap(string s) { return new Border { MinWidth = 46, Height = 36, CornerRadius = new CornerRadius(10), Background = Mat.Down(Color.FromRgb(0x5A, 0x5E, 0x6A), Color.FromRgb(0x36, 0x39, 0x43)), BorderBrush = Mat.S(Color.FromArgb(0x48, 255, 255, 255)), BorderThickness = new Thickness(1, 1, 1, 3), Padding = new Thickness(12, 0, 12, 0), Child = new TextBlock { Text = s, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; }
    internal void Try(Dictionary<int, int> d) { Settings.Hold("keys.map", Remap.Write(d)); Fill(); }   // for pictures
    void Fill() { list.Children.Clear(); int k = 0; foreach (var p in Remap.Read(Settings.Get("keys.map", ""))) { int f = p.Key; var d = new DockPanel { Margin = new Thickness(12, 9, 6, 9) }; var x = UI.IconButton("\uE711", 9, () => { Remap.Remove(f); Fill(); }, "Give the key back"); DockPanel.SetDock(x, Dock.Right); d.Children.Add(x); d.Children.Add(Cap(Remap.Name(f))); var g = UI.Glyph("\uE72A", 14, UI.Grey); g.Margin = new Thickness(13, 0, 13, 0); g.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(g); var c = Cap(Remap.Name(p.Value)); c.HorizontalAlignment = HorizontalAlignment.Left; d.Children.Add(c); var card = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 0, 7), Child = d }; list.Children.Add(card); if (Motions.Any && !IsLoaded) Mat.Pop(card, 40 + k++ * 40); } }
}
