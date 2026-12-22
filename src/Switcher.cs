using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Alt+Tab in place of Windows' own: live pictures of the open windows under the notch. Keep Alt down and press Tab (Shift goes back),
// the arrows or the mouse to choose; let go of Alt to go there; Esc stays where you are. A quick Alt+Tab goes back to the last window without showing anything.
// shortcut: the order is the order the windows lie in, so an always-on-top window comes first; keep a list of activations if that bothers someone
static class Switcher
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    static bool active; static List<IntPtr> wins; static int at; static SwitchView view; static DispatcherTimer show, held;
    static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

    // From the keyboard hook, so quick. True: the key is ours.
    public static bool Key(int vk, bool down, bool alt)
    {
        if (!active && !(vk == 9 && down && alt && !Down(0x11) && Settings.Enabled && Settings.Bool("switch.on", true))) return false;
        if (vk == 9)
        {
            if (!down) return active;
            if (!active) { if (Native.ForegroundIsFullscreen() && Game.IsGame(Front())) return false; active = true; wins = null; Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero); Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero); }   // a game keeps Windows' own. The key without a meaning: else the app in front takes the bare Alt as "open the menu"
            int step = Down(0x10) ? -1 : 1; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => Step(step))); return true;
        }
        if (vk == 0x12 || vk == 0xA4 || vk == 0xA5) { if (!down) { active = false; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => End(true))); } return false; }
        if (vk == 0x1B) { if (down) { active = false; App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => End(false))); } return true; }
        int move = vk == 0x25 ? -1 : vk == 0x27 ? 1 : vk == 0x26 ? -100 : vk == 0x28 ? 100 : 0; if (move == 0) return false;
        if (down) App.UI.BeginInvoke(DispatcherPriority.Input, new Action(() => Step(move))); return true;
    }
    static string Front() { uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); return Native.ProcessPath(pid); }

    static void Step(int by)
    {
        if (wins == null)
        {
            IntPtr fg = Native.GetForegroundWindow(); wins = DockBar.OpenWindows().Keys.Take(18).ToList(); at = wins.Remove(fg) ? 0 : -1; if (at == 0) wins.Insert(0, fg);
            if (show == null)
            {
                show = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) }; show.Tick += (s, e) => { show.Stop(); if (wins == null || wins.Count == 0) return; if (view == null) view = new SwitchView(); view.Open(wins, at); };
                held = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; held.Tick += (s, e) => { if (Down(0x12)) return; held.Stop(); if (wins != null) { active = false; End(true); } };   // the release can be missed, over an administrator window
            }
            show.Start(); held.Start();
        }
        if (wins.Count == 0) return; int col = view != null && view.IsVisible ? view.Columns : wins.Count;
        at = Math.Abs(by) < 100 ? ((at + by) % wins.Count + wins.Count) % wins.Count : Math.Max(0, Math.Min(wins.Count - 1, at + Math.Sign(by) * col)); if (view != null && view.IsVisible) view.Mark(at, true);
    }
    internal static void Pick(int i, bool go) { if (wins == null) return; at = i; if (go) { active = false; End(true); } else view.Mark(i, true); }
    static void End(bool go)
    {
        if (wins == null) return; var w = go && at >= 0 && at < wins.Count ? wins[at] : IntPtr.Zero; bool same = w == Native.GetForegroundWindow(); wins = null; show.Stop(); held.Stop(); if (view != null) view.Away();
        if (w != IntPtr.Zero && !same) App.Bring(w);
        if (App.Tracing) { var sb = new System.Text.StringBuilder(80); Native.GetWindowText(w, sb, 80); App.Log("switch: to " + at + " " + sb + ", same " + same + ", in front " + (Native.GetForegroundWindow() == w)); }
    }
}

class SwitchView : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref PROPS p);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE s);
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct PROPS { public int dwFlags; public Native.RECT rcDestination, rcSource; public byte opacity; public bool fVisible, fSourceClientAreaOnly; }
    const double Pad = 16, Gap = 10, Label = 30, In = 8; double tw, th; public int Columns = 1;
    readonly Canvas canvas = new Canvas(); readonly Border mark = new Border { CornerRadius = new CornerRadius(14), Background = UI.B(0x26FFFFFF), BorderBrush = UI.Accent, BorderThickness = new Thickness(2.5) };
    readonly List<Tuple<IntPtr, Rect>> pics = new List<Tuple<IntPtr, Rect>>(); IntPtr me; DateTime from; bool moving;

    public SwitchView()
    {
        Title = "G-Notch windows"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false; ShowActivated = false; Background = UI.Panel; Content = canvas;   // not layered: live pictures don't show in those
        SourceInitialized += (s, e) => { me = new WindowInteropHelper(this).Handle; Native.MakeToolWindow(me, true); int round = 2; DwmSetWindowAttribute(me, 33, ref round, 4); };
    }
    static double Px { get { return System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; } }

    public void Open(List<IntPtr> wins, int at)
    {
        Clear(); double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight; int n = wins.Count;
        Columns = n <= 5 ? n : n <= 8 ? 4 : n <= 10 ? 5 : 6; int rows = (n + Columns - 1) / Columns; tw = Math.Min(rows > 2 ? 200 : 236, (sw - 80 - 2 * Pad) / Columns - 2 * In - Gap); th = tw * .6;
        double cw = tw + 2 * In, ch = th + Label + 2 * In; Width = Columns * (cw + Gap) - Gap + 2 * Pad; Height = rows * (ch + Gap) - Gap + 2 * Pad; Left = (sw - Width) / 2; Top = Math.Max(56, Math.Min(72, sh - Height - 40)); if (!IsVisible) Show();
        mark.Width = cw + 4; mark.Height = ch + 4; canvas.Children.Add(mark);
        for (int i = 0; i < n; i++)
        {
            int k = i; IntPtr w = wins[i], t; int inRow = i / Columns == rows - 1 ? n - (rows - 1) * Columns : Columns; double x = Pad + (Columns - inRow) * (cw + Gap) / 2 + i % Columns * (cw + Gap), y = Pad + i / Columns * (ch + Gap);
            var sb = new System.Text.StringBuilder(120); Native.GetWindowText(w, sb, 120); string exe; DockBar.OpenWindows().TryGetValue(w, out exe);
            var line = new DockPanel { Width = tw, Height = Label - 8, LastChildFill = true }; if (exe != null) { var ic = new Image { Source = ShellIcon.Get(exe, 40), Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0) }; line.Children.Add(ic); }
            var name = UI.Text(sb.ToString(), 12, UI.White, FontWeights.SemiBold); name.VerticalAlignment = VerticalAlignment.Center; name.TextTrimming = TextTrimming.CharacterEllipsis; line.Children.Add(name);
            var card = new Border { Width = cw, Height = ch, Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(In, In - 1, In, 0), Child = new Grid { Children = { line } } }; line.VerticalAlignment = VerticalAlignment.Top; Canvas.SetLeft(card, x); Canvas.SetTop(card, y); card.Tag = new Point(x, y); canvas.Children.Add(card);
            Point first = new Point(double.NaN, 0); card.MouseMove += (s, e) => { var p = PointToScreen(e.GetPosition(this)); if (double.IsNaN(first.X)) { first = p; return; } if ((p - first).Length > 4 && !card.IsStylusOver) Switcher.Pick(k, false); };   // a cursor that merely lies there doesn't choose
            card.MouseLeftButtonUp += (s, e) => Switcher.Pick(k, true);
            var area = new Rect(x + In, y + In + Label - 4, tw, th); SIZE src;
            if (Native.IsIconic(w) || DwmRegisterThumbnail(me, w, out t) != 0) { var big = new Image { Source = exe == null ? null : ShellIcon.Get(exe, 96), Width = 48, Height = 48, IsHitTestVisible = false, Opacity = .85 }; Canvas.SetLeft(big, area.X + (tw - 48) / 2); Canvas.SetTop(big, area.Y + (th - 48) / 2); canvas.Children.Add(big); continue; }   // minimized: Windows has no picture of it
            DwmQueryThumbnailSourceSize(t, out src); double f = Math.Min(tw / Math.Max(1, src.x), th / Math.Max(1, src.y)); pics.Add(Tuple.Create(t, new Rect(area.X + (tw - src.x * f) / 2, area.Y + (th - src.y * f) / 2, src.x * f, src.y * f)));
        }
        Mark(at, false); from = DateTime.UtcNow; if (SystemParameters.ClientAreaAnimation) { canvas.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))); if (!moving) { moving = true; CompositionTarget.Rendering += Frame; } } else Pictures(1);
    }
    // the pictures come down out of the notch
    void Frame(object s, EventArgs e) { double t = Math.Min(1, (DateTime.UtcNow - from).TotalMilliseconds / 230); Pictures(1 - Math.Pow(1 - t, 3)); if (t >= 1) Still(); }
    void Still() { if (moving) { moving = false; CompositionTarget.Rendering -= Frame; } }
    void Pictures(double t)
    {
        double k = Px, mx = Width / 2; foreach (var p in pics)
        {
            var r = p.Item2; double z = .55 + .45 * t, w = r.Width * z, h = r.Height * z, x = mx + (r.X + r.Width / 2 - mx) * t - w / 2, y = (r.Y + r.Height / 2) * t - h / 2 * t;
            var q = new PROPS { dwFlags = 0x1 | 0x4 | 0x8, opacity = (byte)(255 * Math.Min(1, t * 1.3)), fVisible = true, rcDestination = new Native.RECT { Left = (int)(x * k), Top = (int)(y * k), Right = (int)((x + w) * k), Bottom = (int)((y + h) * k) } }; DwmUpdateThumbnailProperties(p.Item1, ref q);
        }
    }
    public void Mark(int at, bool glide)
    {
        var card = canvas.Children.OfType<Border>().Where(b => b.Tag is Point).ElementAtOrDefault(at); if (card == null) return; var p = (Point)card.Tag; var t = TimeSpan.FromMilliseconds(glide && SystemParameters.ClientAreaAnimation ? 190 : 0);
        if (!glide) { mark.BeginAnimation(Canvas.LeftProperty, null); mark.BeginAnimation(Canvas.TopProperty, null); Canvas.SetLeft(mark, p.X - 2); Canvas.SetTop(mark, p.Y - 2); return; }
        var ease = new BackEase { Amplitude = .25, EasingMode = EasingMode.EaseOut }; mark.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(p.X - 2, t) { EasingFunction = ease }); mark.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(p.Y - 2, t) { EasingFunction = ease });
    }
    public void Away() { if (IsVisible) Hide(); Clear(); }
    void Clear() { Still(); foreach (var p in pics) DwmUnregisterThumbnail(p.Item1); pics.Clear(); canvas.Children.Clear(); }
}

// Which apps are open and where their windows stand, under a name, to bring back with one click. Kept in data\workspaces.txt:
// "# name", then a line per window: program, folder (File Explorer), state, left, top, right, bottom.
// shortcut: a window comes back with what its app itself reopens (tabs, files); only File Explorer's folders are remembered here
static class Workspaces
{
    public class Win { public string Exe, Folder = ""; public int State; public Native.RECT At; }   // State: 0 as it is, 1 maximized, 2 minimized
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    static readonly string File_ = Path.Combine(Settings.DataDir, "workspaces.txt"); static List<Tuple<string, List<Win>>> all;
    static List<Tuple<string, List<Win>>> Read() { if (all == null) all = Parse(File.Exists(File_) ? File.ReadAllLines(File_) : new string[0]); return all; }
    internal static List<Tuple<string, List<Win>>> Parse(string[] lines)
    {
        var r = new List<Tuple<string, List<Win>>>(); foreach (var l in lines)
        {
            if (l.StartsWith("# ")) { r.Add(Tuple.Create(l.Substring(2), new List<Win>())); continue; } var p = l.Split('\t'); int[] n = new int[5]; if (r.Count == 0 || p.Length != 7 || !Enumerable.Range(0, 5).All(i => int.TryParse(p[i + 2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i]))) continue;
            r[r.Count - 1].Item2.Add(new Win { Exe = p[0], Folder = p[1], State = n[0], At = new Native.RECT { Left = n[1], Top = n[2], Right = n[3], Bottom = n[4] } });
        }
        return r;
    }
    internal static List<string> Format(List<Tuple<string, List<Win>>> a) { return a.SelectMany(w => new[] { "# " + w.Item1 }.Concat(w.Item2.Select(x => string.Join("\t", x.Exe, x.Folder, x.State, x.At.Left, x.At.Top, x.At.Right, x.At.Bottom)))).ToList(); }
    static void Keep() { File.WriteAllLines(File_, Format(Read())); }
    public static List<string> All() { return Read().Select(w => w.Item1).ToList(); }
    public static List<Win> Of(string name) { var w = Read().FirstOrDefault(x => x.Item1 == name); return w == null ? new List<Win>() : w.Item2; }
    public static void Delete(string name) { Read().RemoveAll(w => w.Item1 == name); Keep(); }

    public static int Save(string name)
    {
        name = name.Replace("\t", " ").Trim(); var folders = Folders(); string self = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; var now = new List<Win>();
        foreach (var w in DockBar.OpenWindows())
        {
            if (string.Equals(w.Value, self, StringComparison.OrdinalIgnoreCase)) continue; var x = new Win { Exe = w.Value, State = Native.IsIconic(w.Key) ? 2 : Native.IsZoomed(w.Key) ? 1 : 0 }; string f; if (folders.TryGetValue(w.Key, out f)) x.Folder = f; Native.GetWindowRect(w.Key, out x.At); now.Add(x);
        }
        if (now.Count == 0) return 0; int at = Read().FindIndex(w => string.Equals(w.Item1, name, StringComparison.CurrentCultureIgnoreCase)); var one = Tuple.Create(name, now); if (at >= 0) all[at] = one; else all.Add(one); Keep(); return now.Count;
    }
    // the folder each File Explorer window shows
    static Dictionary<IntPtr, string> Folders()
    {
        var r = new Dictionary<IntPtr, string>(); try { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic w in shell.Windows()) { string u = w.LocationURL; if (!string.IsNullOrEmpty(u) && u.StartsWith("file:")) r[new IntPtr((long)w.HWND)] = new Uri(u).LocalPath; } } catch (Exception e) { App.Log("folders: " + e.Message); } return r;
    }

    public static void Open(string name)
    {
        var todo = Of(name).Where(x => AppId.Exists(x.Exe)).ToList(); int gone = Of(name).Count - todo.Count; if (todo.Count == 0) return; var used = new HashSet<IntPtr>(); var set = new List<Tuple<IntPtr, Win, DateTime>>();
        Action<bool> match = first =>
        {
            var open = DockBar.OpenWindows(); var folders = todo.Any(x => x.Folder.Length > 0) ? Folders() : null;
            foreach (var x in todo.ToList())
            {
                var free = open.Where(w => !used.Contains(w.Key) && string.Equals(w.Value, x.Exe, StringComparison.OrdinalIgnoreCase)).Select(w => w.Key).ToList(); if (x.Folder.Length > 0) free = free.Where(w => folders.ContainsKey(w) && string.Equals(folders[w], x.Folder, StringComparison.OrdinalIgnoreCase)).ToList(); if (free.Count == 0) continue;
                used.Add(free[0]); todo.Remove(x); Put(free[0], x); set.Add(Tuple.Create(free[0], x, DateTime.Now));
            }
        };
        match(true); foreach (var x in todo) { if (x.Folder.Length > 0) { if (Directory.Exists(x.Folder)) System.Diagnostics.Process.Start("explorer.exe", "\"" + x.Folder.TrimEnd('\\') + (x.Folder.TrimEnd('\\').EndsWith(":") ? "\\" : "") + "\""); } else AppId.Launch(x.Exe); }
        Osd.Show("\uE7C4", gone > 0 ? name + ", without " + gone + (gone == 1 ? " removed app" : " removed apps") : name, -1);
        // new windows are put in place as they come, and once more a moment later: many apps go back to their own last size while they start
        var until = DateTime.Now.AddSeconds(25); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        t.Tick += (s, e) => { if (todo.Count > 0) match(false); foreach (var p in set.Where(p => (DateTime.Now - p.Item3).TotalSeconds > 1.2).ToList()) { set.Remove(p); Put(p.Item1, p.Item2); } if (todo.Count == 0 && set.Count == 0 || DateTime.Now > until) t.Stop(); }; t.Start();
    }
    static void Put(IntPtr w, Win x)
    {
        if (x.State == 2) { if (!Native.IsIconic(w)) Native.Minimize(w); return; } if (Native.IsIconic(w)) Native.Restore(w); if (x.State == 1) { if (!Native.IsZoomed(w)) Native.Maximize(w); return; }
        if (Native.IsZoomed(w)) Native.Restore(w); var at = new System.Drawing.Rectangle(x.At.Left, x.At.Top, Math.Max(120, x.At.Right - x.At.Left), Math.Max(80, x.At.Bottom - x.At.Top));
        if (!System.Windows.Forms.Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(at))) at.Location = App.Free.Location;   // the screen it was on is not there now
        SetWindowPos(w, IntPtr.Zero, at.X, at.Y, at.Width, at.Height, 0x4 | 0x10 | 0x4000);
    }
}

class WorkspacePanel : DropPanel
{
    readonly StackPanel list = new StackPanel();
    public WorkspacePanel() : base(400)
    {
        Body.Children.Add(Kit.Title("Workspaces")); Body.Children.Add(list); Fill();
        var name = Kit.Input("Name, for example Study"); var save = Kit.Pill("Save", null); save.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(save, Dock.Right); var hint = UI.Text("Name for what is open now", 13, UI.Grey, FontWeights.Normal); hint.Margin = new Thickness(13, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false;
        Action go = () => { if (name.Text.Trim().Length == 0) { name.Focus(); return; } string n = name.Text.Trim(); int c = Workspaces.Save(n); Osd.Show("\uE7C4", c == 0 ? "No windows are open" : n + " saved, " + c + (c == 1 ? " window" : " windows"), -1); name.Text = ""; Fill(); };
        name.TextChanged += (s, e) => hint.Visibility = name.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; name.KeyDown += (s, e) => { if (e.Key == Key.Enter) go(); }; save.MouseLeftButtonUp += (s, e) => go();
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; row.Children.Add(save); name.Background = Brushes.Transparent; row.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(14), Child = new Grid { Children = { name, hint } } }); Body.Children.Add(row);
    }
    void Fill()
    {
        list.Children.Clear(); var all = Workspaces.All(); if (all.Count == 0) { var t = UI.Text("Open the apps you use together, put them where you want them, and save them under a name. One click brings them back.", 12.5, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, 0, 2, 8); list.Children.Add(t); }
        foreach (var one in all)
        {
            string n = one; var wins = Workspaces.Of(n); var d = new DockPanel { Margin = new Thickness(14, 11, 12, 11) }; bool sure = false; TextBlock x = UI.Glyph("\uE711", 11, UI.Grey); Border del = null;
            del = UI.Clickable(x, 10, () => { if (sure) { Workspaces.Delete(n); Fill(); return; } sure = true; x.FontFamily = UI.Font; x.Text = "Delete?"; x.FontSize = 12; x.Foreground = UI.B(0xFFFF6B6B); }, "Delete this workspace"); del.Padding = new Thickness(8, 6, 8, 6); DockPanel.SetDock(del, Dock.Right); d.Children.Add(del);
            var icons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0) }; foreach (var exe in wins.Select(w => w.Exe).Distinct(StringComparer.OrdinalIgnoreCase).Take(9)) icons.Children.Add(new Image { Source = ShellIcon.Get(exe, 40), Width = 20, Height = 20, Margin = new Thickness(0, 0, 6, 0) });
            var words = new StackPanel(); words.Children.Add(UI.Text(n, 14, UI.White, FontWeights.SemiBold)); words.Children.Add(icons); d.Children.Add(words);
            var card = UI.Clickable(d, 16, () => { Close(); Workspaces.Open(n); }, "Open " + n); card.Background = UI.Tile; card.Margin = new Thickness(0, 0, 0, 8); list.Children.Add(card);
        }
    }
}
