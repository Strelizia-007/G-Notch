using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WF = System.Windows.Forms;

// Rest the cursor in a corner of the main screen and something happens. All four do nothing until you choose.
// The mouse hook that is there anyway (ClockDrag) says where the cursor is, so nothing is polled.
static class Corners
{
    public static readonly string[] Where = { "Top left", "Top right", "Bottom left", "Bottom right" };
    public static readonly string[] Ids = { "", "start", "desktop", "search", "lock", "control" }, Names = { "Nothing", "Start menu", "Show desktop", "Search", "Lock the PC", "Control Center" }, Glyphs = { "\uE711", "\uE71D", "\uE7F4", "\uE721", "\uE72E", "\uE713" };
    const int Near = 2; static volatile bool on; static volatile int at = -1; static volatile bool pressed; static string[] does = Read();
    static DispatcherTimer rest;   // made in Start: the hook may be the first to touch this class, and a timer made on its thread never ticks

    public static void Start() { rest = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; rest.Tick += (s, e) => { rest.Stop(); Rested(); }; Sync(); Settings.Changed += Sync; }
    static void Sync() { does = Read(); on = does.Any(x => x.Length > 0); }
    internal static string[] Read() { var p = Settings.Get("corners", "").Split(','); return Enumerable.Range(0, 4).Select(i => i < p.Length && Array.IndexOf(Ids, p[i]) > 0 ? p[i] : "").ToArray(); }
    public static int Of(int corner) { return Array.IndexOf(Ids, does[corner]); }
    public static void Set(int corner, int what) { var p = Read(); p[corner] = Ids[what]; Settings.Set("corners", string.Join(",", p)); }

    internal static int Which(int x, int y, System.Drawing.Rectangle s)
    {
        bool l = x <= s.Left + Near, r = x >= s.Right - 1 - Near, t = y <= s.Top + Near, b = y >= s.Bottom - 1 - Near; return !(l || r) || !(t || b) ? -1 : (t ? 0 : 2) + (l ? 0 : 1);
    }
    // on the hook's thread, for every move and click: numbers only
    public static void Mouse(int msg, int x, int y, System.Drawing.Rectangle screen)
    {
        if (!on || rest == null) return; if (msg != 0x200) { if (at >= 0) pressed = true; return; }   // a click there means the button that sits in the corner
        int c = Which(x, y, screen); if (c == at) return; at = c; pressed = false; if (c >= 0 && does[c].Length > 0) App.UI.BeginInvoke(new Action(() => { rest.Stop(); rest.Start(); }));
    }
    static void Rested()
    {
        int c = at; var m = WF.Control.MousePosition; if (!WF.Screen.PrimaryScreen.Bounds.Contains(m)) { at = -1; return; }   // along the edge of a second screen; the real corner may still come
        if (c < 0 || pressed || !Settings.Enabled || WF.Control.MouseButtons != WF.MouseButtons.None || Which(m.X, m.Y, WF.Screen.PrimaryScreen.Bounds) != c) return;
        if (LayoutEditor.IsOpen || Native.ForegroundIsFullscreen()) return; uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); if (Game.IsGame(Native.ProcessPath(pid))) return;   // a game in a window too
        try { Do(does[c], c); } catch (Exception e) { App.Log("corner: " + e.Message); }
    }
    internal static void Do(string what, int corner)
    {
        if (what == "desktop") { WinTools.Desktop(); return; } if (what == "lock") { SessionCmd.Lock(); return; }
        double k = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; Window w = what == "start" ? new StartPanel(corner % 2 == 0 ? 0 : SystemParameters.PrimaryScreenWidth, App.Free.Bottom / k - 8) : what == "search" ? (Window)new SearchPanel() : what == "control" ? new ControlCenter() : null; if (w == null) return;
        App.Open(w); var h = new WindowInteropHelper(w).Handle; if (h != IntPtr.Zero && w.IsVisible) Native.Front(h);   // nobody clicked, so Windows would not give it the keyboard, and then it would not close by itself either
    }

    // a small screen with a button in each corner
    public static FrameworkElement Picture()
    {
        var all = new List<Border>(); var g = global::Set.Screen(); g.Height = 132; g.Margin = new Thickness(16, 2, 16, 16); g.SizeChanged += (s, e) => g.Clip = new RectangleGeometry(new Rect(0, 0, g.ActualWidth, g.ActualHeight), 12, 12);
        for (int i = 0; i < 4; i++)
        {
            int n = i; var ic = UI.Glyph("", 13, UI.White); var t = UI.Text("", 12.5, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(8, 0, 0, 0); ic.VerticalAlignment = t.VerticalAlignment = VerticalAlignment.Center;
            Border b = null; Action paint = () => { int k = Of(n); ic.Text = k == 0 ? "\uE710" : Glyphs[k]; t.Text = Names[k]; b.Opacity = k == 0 ? .7 : 1; System.Windows.Automation.AutomationProperties.SetName(b, Where[n] + ": " + Names[k]); };
            b = global::Set.Press(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 7, 14, 8), Children = { ic, t } }, 11, () =>
            {
                double z = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; var p = WF.Control.MousePosition; var m = new PopMenu(p.X / z, p.Y / z + 6) { Down = true }.Header(Where[n]);
                for (int j = 0; j < Ids.Length; j++) { int k = j; m.Item(k == Of(n) ? "\uE73E" : Glyphs[k], Names[k], () => { Set(n, k); paint(); }); } m.Show();
            }, Where[n]);
            b.Background = UI.B(0xE60B0B0F); b.HorizontalAlignment = n % 2 == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right; b.VerticalAlignment = n < 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom; b.Margin = new Thickness(8); paint(); g.Children.Add(b);
        }
        return g;
    }
}
