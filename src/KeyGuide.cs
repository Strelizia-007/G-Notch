using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// The keys worth knowing, drawn as key caps: first those of the app you were in, then yours, Windows' and G-Notch's.
class KeyGuide : DropPanel
{
    // a list for each program: "keys|what they do", with ; between them
    internal static readonly Dictionary<string, string> Lists = new Dictionary<string, string>
    {
        { "Windows", "Win+V|Clipboard history;Win+Shift+S|Snip a part of the screen;Win+D|Show the desktop;Win+E|File Explorer;Win+L|Lock the PC;Win+I|Settings;Win+A|Quick settings;Win+N|Notifications and calendar;Win+Tab|All windows and desktops;Win+Ctrl+D|New virtual desktop;Win+Ctrl+Right|Next virtual desktop;Win+Ctrl+F4|Close this virtual desktop;Win+Left|Window to the left half;Win+Up|Maximize;Win+M|Minimize all;Win+H|Type by voice;Win+.|Emoji panel;Win+P|Second screen;Win+R|Run;Win+X|Tools for the PC;Win+Plus|Zoom in, with Win+Esc to end;Alt+F4|Close the window;Ctrl+Shift+Esc|Task Manager;F2|Rename;Shift+Delete|Delete for good, not to the bin" },
        { "Browser", "Ctrl+T|New tab;Ctrl+W|Close the tab;Ctrl+Shift+T|Bring back a closed tab;Ctrl+Tab|Next tab;Ctrl+1|First tab, up to 8;Ctrl+9|Last tab;Ctrl+L|Address bar;Ctrl+F|Find on the page;Ctrl+D|Bookmark this page;Ctrl+H|History;Ctrl+J|Downloads;Ctrl+Shift+N|Private window;Ctrl+0|Normal size;F11|Full screen;Ctrl+Shift+R|Load again without the cache;F12|Developer tools;Alt+Left|Back" },
        { "VS Code", "Ctrl+P|Open a file by name;Ctrl+Shift+P|All commands;Ctrl+`|Terminal;Ctrl+B|Side bar;Ctrl+/|Comment the line;Alt+Up|Move the line up;Shift+Alt+Down|Copy the line down;Ctrl+D|Select the next same word;Ctrl+Shift+L|Select all same words;Alt+Click|One more cursor;F2|Rename everywhere;F12|Go to the definition;Shift+Alt+F|Format the file;Ctrl+Shift+F|Search in all files;Ctrl+G|Go to a line;Ctrl+\\|Split the editor;F5|Start debugging" },
        { "Word", "Ctrl+B|Bold;Ctrl+I|Italic;Ctrl+U|Underline;Ctrl+E|Centre;Ctrl+J|Justify;Ctrl+1|Single line spacing;Ctrl+5|One and a half lines;Ctrl+Alt+1|Heading 1;Ctrl+Shift+L|Bullets;Ctrl+Space|Clear the formatting;Ctrl+Enter|New page;Ctrl+K|Link;Ctrl+H|Find and replace;Ctrl+Shift+V|Paste text only;F7|Check spelling;Shift+F3|Switch capitals" },
        { "Excel", "Ctrl+;|Today's date;Ctrl+Shift+:|The time now;Alt+=|Sum;F2|Edit the cell;F4|Repeat, or fix with $;Ctrl+D|Fill down;Ctrl+R|Fill to the right;Ctrl+Shift+L|Filter;Ctrl+T|Make a table;Ctrl+1|Format the cells;Ctrl+Space|Whole column;Shift+Space|Whole row;Ctrl+Plus|Insert;Ctrl+Minus|Delete;Ctrl+Down|To the end of the data;Ctrl+PgDn|Next sheet;Alt+Enter|New line in the cell" },
        { "PowerPoint", "F5|Show from the start;Shift+F5|Show from this slide;Ctrl+M|New slide;Ctrl+D|Duplicate;Ctrl+G|Group;Ctrl+Shift+G|Ungroup;Ctrl+Shift+C|Copy the look;Ctrl+Shift+V|Paste the look;B|Black screen, while showing;Ctrl+L|Laser pointer, while showing;Esc|End the show" },
        { "File Explorer", "Alt+Up|Folder above;Ctrl+Shift+N|New folder;F2|Rename;Alt+Enter|Properties;Ctrl+Shift+C|Copy as path;Ctrl+L|Address bar;Ctrl+F|Search;Ctrl+T|New tab;Alt+P|Preview;Ctrl+Shift+2|Large icons;Ctrl+Shift+6|Details;F5|Refresh" },
        { "Terminal", "Ctrl+Shift+T|New tab;Ctrl+Shift+W|Close it;Alt+Shift+Plus|Split to the right;Alt+Shift+Minus|Split below;Ctrl+Shift+F|Find;Ctrl+Shift+C|Copy;Ctrl+Shift+V|Paste;Ctrl+C|Stop the program;Ctrl+L|Clear;Ctrl+R|Search old commands;Tab|Complete the word;Ctrl+Plus|Bigger letters" },
        { "Spotify", "Space|Play or pause;Ctrl+Right|Next song;Ctrl+Left|Song before;Ctrl+Up|Louder;Ctrl+Down|Quieter;Ctrl+S|Shuffle;Ctrl+R|Repeat;Ctrl+K|Search;Alt+Shift+B|Like the song" }
    };
    static readonly Dictionary<string, string> apps = new Dictionary<string, string> { { "chrome", "Browser" }, { "msedge", "Browser" }, { "firefox", "Browser" }, { "brave", "Browser" }, { "opera", "Browser" }, { "vivaldi", "Browser" }, { "code", "VS Code" }, { "cursor", "VS Code" }, { "windsurf", "VS Code" }, { "winword", "Word" }, { "excel", "Excel" }, { "powerpnt", "PowerPoint" }, { "explorer", "File Explorer" }, { "windowsterminal", "Terminal" }, { "powershell", "Terminal" }, { "cmd", "Terminal" }, { "spotify", "Spotify" } };
    internal static string Of(string exe) { string n; if (string.IsNullOrEmpty(exe)) return null; if (exe.IndexOf("WindowsTerminal", StringComparison.OrdinalIgnoreCase) >= 0) return "Terminal"; if (exe.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0) return "Spotify"; return apps.TryGetValue(Path.GetFileNameWithoutExtension(exe).ToLowerInvariant(), out n) ? n : null; }

    readonly WrapPanel tabs = new WrapPanel(); readonly StackPanel list = new StackPanel(); readonly TextBox find = Kit.Input("Find a shortcut"); string on;
    public KeyGuide() : base(560)
    {
        Title = "Shortcuts"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title(Title)); Body.Children.Add(find); tabs.Margin = new Thickness(0, 10, 0, 4); Body.Children.Add(tabs); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 400, MinHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); string exe = null; var w = DropPanel.Before; if (w != IntPtr.Zero) DockBar.OpenWindows().TryGetValue(w, out exe); on = Of(exe) ?? "Windows"; string first = on;
        foreach (var n in new[] { first, "Yours", "Windows" }.Concat(Lists.Keys).Distinct()) { string name = n; tabs.Children.Add(Kit.Pill(n, () => { on = name; find.Text = ""; Fill(); })); ((FrameworkElement)tabs.Children[tabs.Children.Count - 1]).Tag = n; } find.TextChanged += (s, e) => Fill(); Loaded += (s, e) => find.Focus(); Fill();
    }
    static IEnumerable<string[]> Yours() { yield return new[] { "Ctrl+Alt+F", "G-Notch: search, or say what to do" }; yield return new[] { "Alt+Space", "G-Notch: Control Center" }; yield return new[] { "Ctrl+Alt+Shift+M", "G-Notch: microphone on or off" }; yield return new[] { "Ctrl, Ctrl", "G-Notch: find the cursor" }; foreach (var i in MyKeys.All) yield return new[] { MyKeys.Text(i.Mods, i.Vk), MyKeys.Verb(i) }; }
    static IEnumerable<string[]> Rows(string name) { return name == "Yours" ? Yours() : Split(Lists[name]); }
    // the ; that is a key itself stays: a new entry starts only after one that has its meaning already
    internal static List<string[]> Split(string s) { var l = new List<string[]>(); string part = ""; foreach (var x in s.Split(';')) { part = part.Length > 0 ? part + ";" + x : x; int bar = part.IndexOf('|'); if (bar < 0) continue; l.Add(new[] { part.Substring(0, bar), part.Substring(bar + 1) }); part = ""; } return l; }
    static UIElement Caps(string keys)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var l = keys.Split('+'); for (int i = 0; i < l.Length; i++) { string k = l[i].Trim(); if (k.Length == 0) continue; string s = k == "Left" ? "\u2190" : k == "Right" ? "\u2192" : k == "Up" ? "\u2191" : k == "Down" ? "\u2193" : k == "Plus" ? "+" : k == "Minus" ? "\u2212" : k; FrameworkElement t = k == "Win" ? new System.Windows.Shapes.Path { Data = Geometry.Parse("M0 0 H5.4 V5.4 H0 Z M6.6 0 H12 V5.4 H6.6 Z M0 6.6 H5.4 V12 H0 Z M6.6 6.6 H12 V12 H6.6 Z"), Fill = UI.White, ToolTip = "Windows key" } : (FrameworkElement)UI.Text(s, 12, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(7, 2, 7, 3); p.Children.Add(new Border { MinWidth = 28, Height = 27, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 4, 0), Background = Mat.Down(Color.FromArgb(0x5C, 255, 255, 255), Color.FromArgb(0x2A, 255, 255, 255)), BorderBrush = Mat.Down(Color.FromArgb(0x70, 255, 255, 255), Color.FromArgb(0x60, 0, 0, 0)), BorderThickness = new Thickness(1, 1, 1, 2.5), Child = t }); } return p;
    }
    void Fill()
    {
        string q = find.Text.Trim(); foreach (Border b in tabs.Children) { bool me = q.Length == 0 && (string)b.Tag == on; b.Background = me ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = me ? UI.OnAccent : UI.White; } list.Children.Clear(); var rows = q.Length == 0 ? Rows(on).Select(r => new[] { r[0], r[1], "" }) : new[] { "Yours" }.Concat(Lists.Keys).SelectMany(n => Rows(n).Select(r => new[] { r[0], r[1], n })).Where(r => (r[0] + " " + r[1] + " " + r[2]).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0); int i = 0;
        foreach (var r in rows.Take(60)) { var d = new DockPanel { Margin = new Thickness(12, 7, 14, 7) }; var caps = Caps(r[0]); DockPanel.SetDock(caps, Dock.Right); d.Children.Add(caps); var t = UI.Text(r[1] + (r[2].Length > 0 && r[2] != "Yours" ? "  \u00B7  " + r[2] : ""), 13.5, UI.White, FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(t); var row = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 6, 5), Child = d }; list.Children.Add(row); if (Motions.Any && i < 10) Mat.Pop(row, i * 22); i++; }
        if (i == 0) { var none = UI.Text("No shortcut like that here", 13, UI.Grey, FontWeights.Normal); none.Margin = new Thickness(5, 6, 0, 0); list.Children.Add(none); }
    }
    internal void Try(string name) { on = name; Fill(); }
}
