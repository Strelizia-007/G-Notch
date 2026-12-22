using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;

// Right-click on the desktop while Stage is on: over a piece, its styles, Hide and Reset; over an empty spot, widgets, hidden
// pieces and Windows' own menu. Over a desktop icon Windows gets the click back and shows the icon's menu as always.
static class StageMenu
{
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr extra);
    public static readonly UIntPtr Ours = new UIntPtr(0x47E2);   // marks a click we give back to Windows, so the hook lets it through

    public class Piece { public string Id, Name; public string[] Looks, Says; }
    public static readonly Piece[] All = {
        new Piece { Id = "st.clock", Name = "Date and time", Looks = new[] { "metal", "outline", "neon", "stack", "thin", "day" }, Says = new[] { "Metal", "Outline", "Neon", "Stacked", "Thin", "Big day" } },
        new Piece { Id = "st.words", Name = "Lyrics", Looks = new[] { "line", "roll", "echo", "box" }, Says = new[] { "Whole line", "Barrel", "Echo", "Boxed word" } },
        new Piece { Id = "st.list", Name = "Recent songs", Looks = new[] { "tilt", "flat", "bare" }, Says = new[] { "Tilted glass", "Flat glass", "No card" } },
        new Piece { Id = "st.cover", Name = "Covers", Looks = new[] { "row", "fan", "round" }, Says = new[] { "Row", "Fanned out", "Round" } },
        new Piece { Id = "st.bar", Name = "Player", Looks = new[] { "glass", "colour", "bare" }, Says = new[] { "Glass", "Song's colour", "No bar" } } };

    public static string Look(Piece p) { string l = Settings.Get(p.Id + ".look", p.Looks[0]); return p.Looks.Contains(l) ? l : p.Looks[0]; }
    public static bool Hidden(string id) { return Settings.Bool(id + ".hide", false); }
    public static string Js() { return "{ " + string.Join(", ", All.Select(p => p.Id.Substring(3) + ": \"" + (Hidden(p.Id) ? "off" : Look(p)) + "\"")) + " }"; }
    static void Set(string key, object v) { Settings.Set(key, v); DeskLayout.Write(); }

    // called when the hook has held back a right-click at (x, y), in real pixels
    public static void Clicked(int x, int y)
    {
        var icon = Task.Run(() => { try { var e = AutomationElement.FromPoint(new Point(x, y)); return e != null && e.Current.ControlType == ControlType.ListItem; } catch (Exception) { return true; } });
        Task.WhenAny(icon, Task.Delay(700)).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (!icon.IsCompleted || icon.Result) GiveBack(); else Show(x, y); })));   // no answer in time: Windows' menu, as if we were not here
    }
    static void GiveBack() { mouse_event(0x8, 0, 0, 0, Ours); mouse_event(0x10, 0, 0, 0, Ours); }

    static void Show(int x, int y)
    {
        var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; string id = DeskLayout.Hit(x, y, b.Width, b.Height); var piece = All.FirstOrDefault(p => p.Id == id);
        double k = SystemParameters.PrimaryScreenWidth / b.Width; For(piece, x * k + 125, y * k).Show();
    }
    internal static PopMenu For(Piece p, double cx, double y)
    {
        var m = new PopMenu(cx, y) { Down = true }; const string Tick = "\uE73E", None = " ";
        if (p != null)
        {
            m.Header(p.Name); string now = Look(p);
            for (int i = 0; i < p.Looks.Length; i++) { string l = p.Looks[i]; m.Item(l == now ? Tick : None, p.Says[i], () => Set(p.Id + ".look", l)); }
            m.Line(); m.Item("\uED1A", "Hide", () => Set(p.Id + ".hide", true)); m.Item("\uE72C", "Reset", () => { Set(p.Id + ".look", p.Looks[0]); DeskLayout.Reset(p.Id); }); m.Item("\uE90D", "Move and resize", LayoutEditor.Toggle); return m;
        }
        m.Header("Stage"); foreach (var q in All.Where(q => Hidden(q.Id))) { var show = q; m.Item("\uE890", "Show " + q.Name.ToLowerInvariant(), () => Set(show.Id + ".hide", false)); }
        m.Item("\uE710", "Add a widget", () => AddWidget(cx, y).Show()); m.Item("\uE90D", "Move and resize", LayoutEditor.Toggle); m.Item("\uE713", "Settings", App.ShowConfig); m.Line(); m.Item("\uE712", "Windows' menu", () => { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; t.Tick += (s, e) => { t.Stop(); GiveBack(); }; t.Start(); }); return m;
    }
    internal static PopMenu AddWidget(double cx, double y)
    {
        var m = new PopMenu(cx, y) { Down = true }; m.Header("Add a widget"); for (int i = 0; i < DeskWidgets.Kinds.Length; i++) { string kind = DeskWidgets.Kinds[i]; m.Item("\uE710", DeskWidgets.Names[i], () => DeskWidgets.Add(kind, "")); }
        m.Line(); m.Item("\uE774", "Your own: web page or HTML file", () => ConfigWindow.OpenPage("Widgets")); return m;
    }
}
