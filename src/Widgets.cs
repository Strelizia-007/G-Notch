using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Desktop widgets: small cards on the desktop, always under your app windows. Hold and drag to move, right-click to remove.
// Kept in data\widgets.txt, one per line: kind, x, y, extra (web address or HTML file for custom widgets).
static class DeskWidgets
{
    public static readonly string[] Kinds = { "system", "calendar", "weather", "clock", "music", "actions", "notes", "battery", "world", "prayer" };
    public static readonly string[] Names = { "System monitor", "Calendar", "Weather", "Clock", "Music", "Quick actions", "Notes", "Battery", "World weather", "Prayer times" };
    static readonly string File_ = Path.Combine(Settings.DataDir, "widgets.txt");
    static readonly List<DeskWidget> open = new List<DeskWidget>();

    public class Spec { public string Kind, Arg = ""; public double X, Y, S = 1; }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    // the desktop window when it is in front (Show desktop, or every app minimized), else zero
    static IntPtr DesktopInFront()
    {
        IntPtr fg = GetForegroundWindow();
        var sb = new System.Text.StringBuilder(32); GetClassName(fg, sb, 32);
        string c = sb.ToString(); return c == "Progman" || c == "WorkerW" ? fg : IntPtr.Zero;
    }
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h, uint cmd);

    public static void Start()
    {
        if (File.Exists(File_))
            foreach (var l in File.ReadAllLines(File_))
            {
                var sp = Parse(l);
                if (sp == null) continue;
                try { Show(sp); } catch (Exception e) { App.Log("widget " + sp.Kind + ": " + e.Message); }   // one broken widget must not stop the others
            }
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (s, e) =>
        {
            IntPtr desk = DesktopInFront();
            foreach (var w in open.ToList()) { w.Tick(); if (desk != IntPtr.Zero) w.OverDesktop(desk); }
        };
        t.Start();
        Settings.Changed += () => { foreach (var w in open) w.Visibility = Settings.Enabled ? Visibility.Visible : Visibility.Hidden; };
    }

    internal static Spec Parse(string line)
    {
        var p = line.Split('\t');
        double x, y;
        if (p.Length < 3 || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return null;
        if (Array.IndexOf(Kinds, p[0]) < 0 && p[0] != "web") return null;
        return new Spec { Kind = p[0], X = x, Y = y, Arg = p.Length > 3 ? p[3] : "", S = p.Length > 4 ? Size(p[4]) : 1 };
    }
    static double Size(string t) { double s; return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out s) ? Math.Max(.6, Math.Min(2.5, s)) : 1; }
    internal static string Format(Spec s) { return string.Join("\t", s.Kind, s.X.ToString(CultureInfo.InvariantCulture), s.Y.ToString(CultureInfo.InvariantCulture), (s.Arg ?? "").Replace("\t", " "), s.S.ToString("0.##", CultureInfo.InvariantCulture)); }

    public static void Add(string kind, string arg)
    {
        int n = open.Count;
        Show(new Spec { Kind = kind, Arg = arg ?? "", X = 80 + 36 * (n % 8), Y = 140 + 36 * (n % 8) });
        Save();
    }

    static void Show(Spec sp) { var w = new DeskWidget(sp); open.Add(w); w.Show(); }
    public static void Remove(DeskWidget w) { open.Remove(w); w.Close(); Save(); }
    public static void Save() { File.WriteAllLines(File_, open.Select(w => Format(w.Spec))); }

    // Windows' own widget board (Win+W). Its widgets can't be placed elsewhere: Microsoft keeps that API to itself.
    public static void OpenWindowsBoard() { Native.PressKeys(0x5B, 0x57); }
}

class DeskWidget : Window
{
    public readonly DeskWidgets.Spec Spec;
    readonly Border card;
    Action tick = () => { };
    IntPtr hwnd;

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    public DeskWidget(DeskWidgets.Spec spec)
    {
        Spec = spec;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false; ShowActivated = false; SizeToContent = SizeToContent.WidthAndHeight; FontFamily = UI.Font; Foreground = UI.White;
        Left = spec.X; Top = spec.Y;
        card = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(20), Padding = new Thickness(16), BorderBrush = UI.B(0x22FFFFFF), BorderThickness = new Thickness(1), Child = Build() };
        // the dot at the corner shows while the cursor is on the widget: drag it, or Ctrl + scroll, to change the size
        var dot = new System.Windows.Controls.Primitives.Thumb { Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.SizeNWSE, Opacity = 0, ToolTip = "Drag to resize" };
        var look = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse)); look.SetValue(System.Windows.Shapes.Shape.FillProperty, Brushes.White); look.SetValue(System.Windows.Shapes.Shape.StrokeProperty, UI.Accent); look.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 3.0);
        dot.Template = new ControlTemplate(typeof(System.Windows.Controls.Primitives.Thumb)) { VisualTree = look };
        var all = new Grid(); all.Children.Add(card); all.Children.Add(dot); Content = all; Scale();
        MouseEnter += (s, e) => dot.Opacity = 1; MouseLeave += (s, e) => { if (!dot.IsDragging) dot.Opacity = 0; };
        dot.DragDelta += (s, e) => { Spec.S *= Math.Max(.5, (card.ActualWidth * Spec.S + e.HorizontalChange) / Math.Max(1, card.ActualWidth * Spec.S)); Scale(); }; dot.DragCompleted += (s, e) => DeskWidgets.Save();
        PreviewMouseWheel += (s, e) => { if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return; Spec.S *= e.Delta > 0 ? 1.08 : 1 / 1.08; Scale(); DeskWidgets.Save(); e.Handled = true; };
        if (!Settings.Enabled) Visibility = Visibility.Hidden;
        // A normal (not topmost) window: apps you open cover it. Never owned by Explorer's desktop window: that ties our UI
        // thread to Explorer's, and Show desktop (Win+D) then froze Germu's whole interface.
        SourceInitialized += (s, e) => { hwnd = new WindowInteropHelper(this).Handle; };
        card.MouseLeftButtonDown += (s, e) =>
        {
            if (e.OriginalSource is TextBox || FindButton(e.OriginalSource as DependencyObject)) return;
            DragMove();
            Spec.X = Math.Round(Left); Spec.Y = Math.Round(Top); DeskWidgets.Save();
        };
        card.MouseRightButtonUp += (s, e) =>
        {
            var p = PointToScreen(e.GetPosition(this)); double k = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth;
            App.Open(new PopMenu(p.X / k, p.Y / k).Header(Title).Item("\uE74D", "Remove widget", () => DeskWidgets.Remove(this)));
            e.Handled = true;
        };
    }

    // the desktop came to the front (Show desktop, or all apps minimized): lift the widget over it, without taking focus
    // the desktop is in front: lift the widget over it if the desktop window is stacked above us (each Show desktop restacks it)
    public void OverDesktop(IntPtr desk)
    {
        if (hwnd == IntPtr.Zero || !Settings.Enabled) return;
        bool below = WindowState == WindowState.Minimized;
        for (IntPtr h = DeskWidgets.GetWindow(hwnd, 3); h != IntPtr.Zero && !below; h = DeskWidgets.GetWindow(h, 3)) below = h == desk;   // GW_HWNDPREV: walk up
        if (!below) return;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;   // Show desktop minimizes every window, ours too
        // Windows won't raise a background app's window over the foreground desktop with HWND_TOP; going topmost and straight
        // back does it, and leaves the widget a normal window that the next app you open still covers
        SetWindowPos(hwnd, (IntPtr)(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);   // HWND_TOPMOST, show, no size/move/activate
        SetWindowPos(hwnd, (IntPtr)(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);            // HWND_NOTOPMOST
    }

    void Scale()
    {
        Spec.S = Math.Max(.6, Math.Min(2.5, Spec.S));
        if (web != null) { web.Width = 320 * Spec.S; web.Height = 240 * Spec.S; } else card.LayoutTransform = new ScaleTransform(Spec.S, Spec.S);   // a web page is Windows' own surface: it takes a size, not a transform
    }
    WebBrowser web;

    static bool FindButton(DependencyObject d)
    {
        for (; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d is Button || (d is Border && ((Border)d).Cursor == Cursors.Hand)) return true;
        return false;
    }

    public void Tick() { tick(); }

    static TextBlock T(string s, double size, Brush b, FontWeight w) { return UI.Text(s, size, b, w); }

    UIElement Build()
    {
        int i = Array.IndexOf(DeskWidgets.Kinds, Spec.Kind);
        Title = i >= 0 ? DeskWidgets.Names[i] : "Web widget";
        var p = new StackPanel();
        switch (Spec.Kind)
        {
            case "clock":
            {
                var time = T("", 46, UI.White, FontWeights.Bold); var date = T("", 14, UI.Grey, FontWeights.Normal);
                p.Children.Add(time); p.Children.Add(date); p.MinWidth = 180;
                tick = () => { time.Text = DateTime.Now.ToString("t"); date.Text = DateTime.Now.ToString("dddd, d MMMM"); };
                break;
            }
            case "calendar":
            {
                var head = T("", 15, UI.White, FontWeights.SemiBold); head.Margin = new Thickness(2, 0, 0, 8); p.Children.Add(head);
                var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 }; p.Children.Add(grid);
                DateTime shown = DateTime.MinValue;
                tick = () =>
                {
                    var today = DateTime.Today; if (today == shown) return; shown = today;
                    head.Text = today.ToString("MMMM yyyy"); grid.Children.Clear();
                    foreach (var d in new[] { "M", "T", "W", "T", "F", "S", "S" }) { var h = T(d, 11, UI.Grey, FontWeights.SemiBold); h.HorizontalAlignment = HorizontalAlignment.Center; grid.Children.Add(h); }
                    var first = new DateTime(today.Year, today.Month, 1);
                    for (int k = 0; k < ((int)first.DayOfWeek + 6) % 7; k++) grid.Children.Add(new Border());
                    for (int day = 1; day <= DateTime.DaysInMonth(today.Year, today.Month); day++)
                    {
                        bool now = day == today.Day;
                        grid.Children.Add(new Border { Width = 28, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(1), Background = now ? (Brush)UI.Accent : Brushes.Transparent,
                            Child = new TextBlock { Text = day.ToString(), FontSize = 12.5, Foreground = now ? UI.OnAccent : UI.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = now ? FontWeights.Bold : FontWeights.Normal } });
                    }
                };
                break;
            }
            case "weather":
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = UI.Glyph("", 30, UI.Accent); icon.VerticalAlignment = VerticalAlignment.Center; var temp = T("", 34, UI.White, FontWeights.Bold); temp.Margin = new Thickness(10, 0, 0, 0);
                row.Children.Add(icon); row.Children.Add(temp); p.Children.Add(row);
                var what = T("", 13, UI.Grey, FontWeights.Normal); p.Children.Add(what); p.MinWidth = 170;
                tick = () =>
                {
                    Weather.RefreshIfOld();
                    if (double.IsNaN(Weather.Temp)) { what.Text = "Waiting for the forecast…"; return; }
                    icon.Text = Weather.Icon(Weather.Code); temp.Text = Math.Round(Weather.Temp) + "°";
                    what.Text = Weather.Describe(Weather.Code) + (Weather.City.Length > 0 ? " · " + Weather.City : "") + "\nH " + Math.Round(Weather.Max) + "°  L " + Math.Round(Weather.Min) + "°";
                };
                break;
            }
            case "system":
            {
                var cpuBar = Bar(); var ramBar = Bar(); var cpuT = T("", 12.5, UI.White, FontWeights.Normal); var ramT = T("", 12.5, UI.White, FontWeights.Normal);
                p.Children.Add(cpuT); p.Children.Add(cpuBar.Item1); p.Children.Add(ramT); p.Children.Add(ramBar.Item1); p.Width = 210; var net = new NetSpeed(); var netT = T("", 12.5, UI.White, FontWeights.Normal); p.Children.Add(netT);
                PerformanceCounter cpu = null;
                try { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpu.NextValue(); } catch (Exception) { }
                tick = () =>
                {
                    double c = cpu != null ? cpu.NextValue() : 0;
                    var m = new MemStatus { Length = 64 }; GlobalMemoryStatusEx(ref m);
                    net.Look(); netT.Text = "\u2193 " + net.Down + "    \u2191 " + net.Up;
                    cpuT.Text = "Processor  " + Math.Round(c) + "%"; cpuBar.Item2.Width = 178 * c / 100;
                    ramT.Text = "Memory  " + m.Load + "%  (" + Math.Round((m.Total - m.Avail) / 1073741824.0, 1) + " of " + Math.Round(m.Total / 1073741824.0) + " GB)"; ramBar.Item2.Width = 178 * m.Load / 100.0;
                };
                break;
            }
            case "battery":
            {
                var big = T("", 34, UI.White, FontWeights.Bold); var st = T("", 13, UI.Grey, FontWeights.Normal);
                p.Children.Add(big); p.Children.Add(st); p.MinWidth = 160;
                tick = () =>
                {
                    var ps = System.Windows.Forms.SystemInformation.PowerStatus;
                    if (ps.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)) { big.Text = "AC"; st.Text = "No battery"; return; }
                    big.Text = Math.Round(ps.BatteryLifePercent * 100) + "%";
                    bool plugged = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
                    st.Text = plugged ? (ps.BatteryLifePercent >= 1 ? "Plugged in, full" : "Charging") : ps.BatteryLifeRemaining > 0 ? TimeSpan.FromSeconds(ps.BatteryLifeRemaining).ToString(@"h\h\ mm\m") + " left" : "On battery";
                };
                break;
            }
            case "world":
            {
                var rows = new StackPanel(); var says = T("", 13, UI.Grey, FontWeights.Normal); p.Children.Add(rows); p.Children.Add(says); p.Width = 250;
                tick = () =>
                {
                    World.RefreshIfOld(); rows.Children.Clear();
                    foreach (var c in World.Places)
                    {
                        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 9) }; var deg = T(double.IsNaN(c.Temp) ? "\u2013" : Math.Round(c.Temp) + "\u00B0", 24, UI.White, FontWeights.SemiBold); deg.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(deg, Dock.Right); d.Children.Add(deg);
                        var info = new StackPanel(); info.Children.Add(T(c.Name, 14.5, UI.White, FontWeights.SemiBold)); info.Children.Add(T(DateTime.UtcNow.AddHours(c.Utc).ToString("t") + " \u00B7 " + Weather.Describe(c.Code), 12, UI.Grey, FontWeights.Normal)); d.Children.Add(info); rows.Children.Add(d);
                    }
                    says.Text = World.Wanted.Length == 0 ? "Add your cities in Settings > Widgets." : World.Problem.Length > 0 ? World.Problem : World.Places.Count == 0 ? "Waiting for the forecast\u2026" : ""; says.TextWrapping = TextWrapping.Wrap;
                    says.Visibility = says.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                };
                break;
            }
            case "prayer":
            {
                var next = T("", 12.5, UI.Accent, FontWeights.SemiBold); var rows = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; p.Children.Add(next); p.Children.Add(rows); p.Width = 220; string was = null;
                tick = () =>
                {
                    Weather.RefreshIfOld(); if (double.IsNaN(Weather.Lat)) { next.Text = "Finding your place\u2026"; return; }
                    DateTime there; var at = Prayer.Today(out there); string key = there.ToString("yyyyMMddHHmm") + Weather.Lat + Weather.Lon + Prayer.Method + Settings.Get("prayer.hanafi", ""); if (key == was) return; was = key;
                    double now = there.TimeOfDay.TotalHours; int up = -1; for (int k = 0; k < 6 && up < 0; k++) if (k != 1 && at[k] > now) up = k;
                    double left = (up < 0 ? at[0] + 24 : at[up]) - now; next.Text = Prayer.Names[Math.Max(0, up)] + (double.IsNaN(left) ? "" : " in " + (left >= 1 ? (int)left + " h " : "") + (int)(left % 1 * 60) + " min") + (Weather.City.Length > 0 ? " \u00B7 " + Weather.City : ""); if (up < 0) up = 0;
                    rows.Children.Clear();
                    for (int k = 0; k < 6; k++) { var d = new DockPanel { Margin = new Thickness(10, 5, 10, 5) }; var t = T(Prayer.Clock(at[k]), 14, UI.White, FontWeights.SemiBold); DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); d.Children.Add(T(Prayer.Names[k], 14, k == 1 ? UI.Grey : UI.White, FontWeights.Normal)); rows.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = k == up ? UI.Tile : Brushes.Transparent, Child = d }); }
                };
                break;
            }
            case "music":
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var art = new Image { Width = 56, Height = 56, Stretch = Stretch.UniformToFill }; var artBox = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = art, Background = UI.Tile };
                var info = new StackPanel { Margin = new Thickness(12, 2, 0, 0), Width = 170 };
                var title = T("", 14, UI.White, FontWeights.SemiBold); title.TextTrimming = TextTrimming.CharacterEllipsis; var who = T("", 12, UI.Grey, FontWeights.Normal); who.TextTrimming = TextTrimming.CharacterEllipsis;
                info.Children.Add(title); info.Children.Add(who);
                var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-6, 4, 0, 0) };
                var play = UI.IconButton("\uE768", 15, Media.PlayPause, "Play / pause");
                btns.Children.Add(UI.IconButton("\uE892", 14, Media.Previous, "Previous")); btns.Children.Add(play); btns.Children.Add(UI.IconButton("\uE893", 14, Media.Next, "Next"));
                info.Children.Add(btns);
                row.Children.Add(artBox); row.Children.Add(info); p.Children.Add(row);
                tick = () =>
                {
                    title.Text = Media.HasSession ? Media.Title : "Nothing playing"; who.Text = Media.HasSession ? Media.Artist : "";
                    art.Source = Media.Art; SetGlyph(play, Media.Playing ? "\uE769" : "\uE768");
                };
                break;
            }
            case "actions":
            {
                var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
                grid.Children.Add(Action("\uE72E", "Lock", SessionCmd.Lock));
                grid.Children.Add(Action("\uE722", "Snip", () => Native.PressKeys(0x5B, 0x10, 0x53)));
                grid.Children.Add(Action("\uE713", "Settings", WinTools.Settings));
                grid.Children.Add(Action("\uE9D9", "Tasks", WinTools.TaskManager));
                grid.Children.Add(Action("\uE8B7", "Files", () => Process.Start("explorer.exe")));
                grid.Children.Add(Action("\uE7C4", "Widgets", DeskWidgets.OpenWindowsBoard));
                p.Children.Add(grid);
                break;
            }
            case "notes":
            {
                string file = Path.Combine(Settings.DataDir, "widget-notes.txt");
                var box = new TextBox { Width = 230, Height = 150, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, Foreground = UI.White, CaretBrush = UI.White,
                    BorderThickness = new Thickness(0), FontFamily = UI.Font, FontSize = 13.5, Text = File.Exists(file) ? File.ReadAllText(file) : "" };
                var head = T("Notes", 13, UI.Accent, FontWeights.SemiBold); head.Margin = new Thickness(2, 0, 0, 6);
                p.Children.Add(head); p.Children.Add(box);
                var save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                save.Tick += (s, e) => { save.Stop(); File.WriteAllText(file, box.Text); };
                box.TextChanged += (s, e) => { save.Stop(); save.Start(); };
                Closed += (s, e) => { if (save.IsEnabled) File.WriteAllText(file, box.Text); };
                ShowActivated = false;
                break;
            }
            default:   // "web": a web address or an HTML file of your own
            {
                // shortcut: WPF's WebBrowser is the old IE11 engine (set to IE11 mode in HKCU), so modern sites may look off; switch to WebView2 if that matters
                WebMode();
                web = new WebBrowser { Width = 320, Height = 240 };
                string a = Spec.Arg ?? "";
                try { if (a.Length > 0) web.Navigate(File.Exists(a) ? new Uri(Path.GetFullPath(a)) : new Uri(a.Contains("://") ? a : "https://" + a)); } catch (Exception e) { App.Log("web widget: " + e.Message); }
                var head = T(a.Length > 0 ? Path.GetFileName(a.TrimEnd('/')) : "Web widget", 12, UI.Grey, FontWeights.Normal); head.Margin = new Thickness(2, 0, 0, 6); head.Cursor = Cursors.SizeAll;
                p.Children.Add(head); p.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = web });
                break;
            }
        }
        tick();
        return p;
    }

    static void SetGlyph(Border b, string g) { var t = b.Child as TextBlock; if (t != null && t.Text != g) t.Text = g; }

    static Tuple<Border, Border> Bar()
    {
        var fill = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        var track = new Border { Height = 6, Width = 178, CornerRadius = new CornerRadius(3), Background = UI.Tile, Child = fill, Margin = new Thickness(0, 4, 0, 10), HorizontalAlignment = HorizontalAlignment.Left };
        return Tuple.Create(track, fill);
    }

    static UIElement Action(string glyph, string label, Action act)
    {
        var col = new StackPanel { Margin = new Thickness(6, 4, 6, 4) };
        var c = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = UI.Tile, Child = UI.Glyph(glyph, 17, UI.White), HorizontalAlignment = HorizontalAlignment.Center };
        col.Children.Add(c); var t = UI.Text(label, 11.5, UI.Grey, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0); col.Children.Add(t);
        return UI.Clickable(col, 12, act, null);
    }

    // IE11 document mode for this exe's WebBrowser controls (HKCU only)
    static bool webMode;
    static void WebMode()
    {
        if (webMode) return; webMode = true;
        try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION")) k.SetValue(Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName), 11001, Microsoft.Win32.RegistryValueKind.DWord); }
        catch (Exception e) { App.Log("web widget mode: " + e.Message); }
    }

    [StructLayout(LayoutKind.Sequential)] struct MemStatus { public uint Length, Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);
}
