using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Small Germu-style menu that pops up above a point on the dock (right-click menus). Closes on click elsewhere or Esc.
class PopMenu : DropPanel
{
    static PopMenu open;
    public static bool IsOpen { get { return open != null && open.IsVisible; } }
    public static void CloseOpen() { if (IsOpen) open.Close(); }
    readonly bool besideDock = DockBar.TakeBeside();
    readonly double centerX, bottomY; public bool Down;   // Down: hang under the point instead

    // centerX / bottomY in screen DIPs: the menu is centred on centerX with its bottom edge at bottomY.
    public PopMenu(double centerX, double bottomY) : base(250)
    {
        this.centerX = centerX; this.bottomY = bottomY;
        SizeChanged += (s, e) => Place();
        // the dock never takes focus, so give the menu focus ourselves: Esc and clicking elsewhere then close it
        Loaded += (s, e) => Native.Front(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        System.Windows.Input.KeyboardNavigation.SetDirectionalNavigation(Body, System.Windows.Input.KeyboardNavigationMode.Cycle);
        KeyDown += (s, e) => { bool down = e.Key == System.Windows.Input.Key.Down; if (!(System.Windows.Input.Keyboard.FocusedElement is Tap) && (down || e.Key == System.Windows.Input.Key.Up)) { e.Handled = true; Body.MoveFocus(new System.Windows.Input.TraversalRequest(down ? System.Windows.Input.FocusNavigationDirection.First : System.Windows.Input.FocusNavigationDirection.Last)); } };
        if (open != null && open.IsLoaded) open.Close();
        open = this;
    }

    protected override Point Origin { get { return new Point(.5, besideDock ? .5 : Down ? 0 : 1); } }
    void Place()
    {
        if (besideDock) { DockBar.PlaceBeside(this); return; }
        Left = Math.Max(Scr.L + 4, Math.Min(Scr.R - ActualWidth - 4, centerX - ActualWidth / 2));
        Top = Down ? Math.Min(bottomY, Scr.B - ActualHeight - 4) : Math.Max(Scr.T + 4, bottomY - ActualHeight);
    }

    public PopMenu Header(string text)
    {
        var t = UI.Text(text, 12, UI.Grey, FontWeights.SemiBold); t.Margin = new Thickness(10, 0, 10, 6); t.TextTrimming = TextTrimming.CharacterEllipsis;
        Body.Children.Add(t); return this;
    }

    // A place in the menu that is filled once, when what goes there is known. The menu grows up from the dock, so what is already there stays put.
    Panel to;
    public Action<Action<PopMenu>> Room() { var p = new StackPanel(); Body.Children.Add(p); return fill => { if (p.Children.Count > 0) return; to = p; try { fill(this); } finally { to = null; } }; }
    public PopMenu Note(string text) { var t = UI.Text(text, 12, UI.White, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(10, 0, 10, 8); Body.Children.Add(t); return this; }

    public PopMenu Item(string glyph, string label, Action act, string tip = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 7, 10, 7) };
        var g = UI.Glyph(glyph, 14, UI.White); g.Width = 22;
        row.Children.Add(g);
        var t = UI.Text(label, 13, UI.White, FontWeights.Normal); t.Margin = new Thickness(8, 0, 0, 0); if (tip != null) t.MaxWidth = 156;
        row.Children.Add(t);
        var b = UI.Clickable(row, 10, () => { Close(); try { act(); } catch (Exception e) { App.Log("menu " + (tip == null ? label : "item") + ": " + e.Message); } }, tip);
        (to ?? Body).Children.Add(b); return this;
    }

    public PopMenu Add(UIElement e) { (to ?? Body).Children.Add(e); return this; }
    public PopMenu Line() { (to ?? Body).Children.Add(new Border { Height = 1, Background = UI.B(0x22FFFFFF), Margin = new Thickness(8, 5, 8, 5) }); return this; }
}

// Things Windows' own taskbar and Win+X menu used to give access to.
static class WinTools
{
    static void Run(string file, string args = "") { Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true }); }

    public static void TaskManager() { Run("taskmgr.exe"); }
    public static void Settings() { Run("ms-settings:"); }
    public static void Explorer() { Run("explorer.exe"); }
    public static void RunDialog()
    {
        var shell = Type.GetTypeFromProgID("Shell.Application");
        shell.InvokeMember("FileRun", System.Reflection.BindingFlags.InvokeMethod, null, Activator.CreateInstance(shell), null);
    }
    public static void Terminal()
    {
        string wt = Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Microsoft\WindowsApps\wt.exe");
        if (File.Exists(wt)) Run(wt); else Run("powershell.exe");
    }
    public static void Page(string name) { Run("ms-settings:" + name); }
    public static void Desktop() { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); shell.ToggleDesktop(); }

    // Windows' own cascade and tile, on the part of the screen the dock leaves free
    [DllImport("user32.dll")] static extern ushort CascadeWindows(IntPtr parent, uint how, ref Native.RECT area, uint n, IntPtr[] w);
    [DllImport("user32.dll")] static extern ushort TileWindows(IntPtr parent, uint how, ref Native.RECT area, uint n, IntPtr[] w);
    public static List<IntPtr> Loose() { return DockBar.OpenWindows().Keys.Where(w => !Native.IsIconic(w)).ToList(); }
    public static void Arrange(int how, List<IntPtr> w)
    {
        var f = App.Free; var r = new Native.RECT { Left = f.Left, Top = f.Top, Right = f.Right, Bottom = f.Bottom }; if (w.Count == 0) return;
        System.Threading.Tasks.Task.Run(() => { foreach (var h in w) if (Native.IsZoomed(h)) Native.Restore(h); System.Threading.Thread.Sleep(60); if (how == 0) CascadeWindows(IntPtr.Zero, 0, ref r, (uint)w.Count, w.ToArray()); else TileWindows(IntPtr.Zero, how == 1 ? 0u : 1u, ref r, (uint)w.Count, w.ToArray()); });   // a program that doesn't answer must not hold up the dock
    }

    public static void SignOut() { Run("shutdown.exe", "/l"); }
    public static void Restart() { Run("shutdown.exe", "/r /t 0"); }
    public static void ShutDown() { Run("shutdown.exe", "/s /t 0"); }
    public static void ShowInFolder(string path) { Run("explorer.exe", "/select,\"" + path + "\""); }

    // Right-click on the dock's Start tile: like Windows' Win+X menu.
    public static void StartMenu(double centerX, double bottomY)
    {
        new PopMenu(centerX, bottomY)
            .Item("\uE721", "Search", () => App.Open(new SearchPanel()))
            .Item("\uE9D9", "Task Manager", TaskManager)
            .Item("\uE713", "Settings", Settings)
            .Item("\uEC50", "File Explorer", Explorer)
            .Item("\uE756", "Terminal", Terminal)
            .Item("\uE7C4", "Run", RunDialog)
            .Line()
            .Item("\uE72E", "Lock", SessionCmd.Lock)
            .Item("\uE708", "Sleep", SessionCmd.Sleep)
            .Item("\uF3B1", "Sign out", SignOut)
            .Item("\uE777", "Restart", Restart)
            .Item("\uE7E8", "Shut down", ShutDown)
            .Show();
    }
}
