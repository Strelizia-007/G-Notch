using System;
using System.Diagnostics;
using System.IO;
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
        Loaded += (s, e) => { Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); };
        if (open != null && open.IsLoaded) open.Close();
        open = this;
    }

    void Place()
    {
        if (besideDock) { DockBar.PlaceBeside(this); return; }
        Left = Math.Max(4, Math.Min(SystemParameters.PrimaryScreenWidth - ActualWidth - 4, centerX - ActualWidth / 2));
        Top = Down ? Math.Min(bottomY, SystemParameters.PrimaryScreenHeight - ActualHeight - 4) : Math.Max(4, bottomY - ActualHeight);
    }

    public PopMenu Header(string text)
    {
        var t = UI.Text(text, 12, UI.Grey, FontWeights.SemiBold); t.Margin = new Thickness(10, 0, 10, 6); t.TextTrimming = TextTrimming.CharacterEllipsis;
        Body.Children.Add(t); return this;
    }

    public PopMenu Item(string glyph, string label, Action act)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 7, 10, 7) };
        var g = UI.Glyph(glyph, 14, UI.White); g.Width = 22;
        row.Children.Add(g);
        var t = UI.Text(label, 13, UI.White, FontWeights.Normal); t.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(t);
        var b = UI.Clickable(row, 10, () => { Close(); try { act(); } catch (Exception e) { App.Log("menu " + label + ": " + e.Message); } }, null);
        Body.Children.Add(b); return this;
    }

    public PopMenu Line() { Body.Children.Add(new Border { Height = 1, Background = UI.B(0x22FFFFFF), Margin = new Thickness(8, 5, 8, 5) }); return this; }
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
