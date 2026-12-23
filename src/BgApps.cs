using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

// Background apps: the apps sitting in Windows' tray (the ^ "hidden icons"), with how much processor and memory each
// uses, heaviest first, so a hungry one can be closed. Windows lists every tray icon it has seen, with a picture of it,
// under HKCU\Control Panel\NotifyIconSettings; the ones whose program is running now are shown. An app is counted with
// all its helpers, like Task Manager's app groups: every process it started, plus programs from its own folder (EA's
// memory sits in EACefSubProcess.exe, not EADesktop.exe). Memory is Task Manager's figure too: the private working set.
class BgApps : DropPanel
{
    // the arrow in the notch turns with this
    static int opened; public static bool IsOpen { get { return opened > 0; } } public static event Action Turned; static void Tell() { if (Turned != null) Turned(); }
    public class App_ { public string Exe, Path, Name; public byte[] Snapshot; public List<Proc> Procs = new List<Proc>(); public double Cpu = -1, Disk = -1, Net = -1; public long Mem; public double By(int page) { return page == 0 ? Cpu : page == 1 ? Mem : page == 2 ? Disk : Net; } }

    // never offered for closing: Windows' own shell, Germu itself, and Windows' security and helper hosts
    static readonly string[] Protected = { "explorer.exe", "germunotch.exe", "rundll32.exe", "svchost.exe", "securityhealthsystray.exe", "microsoftsecurityapp.exe", "monotificationux.exe" };

    // ---- what the panel shows: one measure at a time, the heaviest app first ----
    static readonly string[] Pages = { "Processor", "Memory", "Disk", "Network" }; const double RowH = 50, Wide = 372;
    int page = (int)Settings.Num("apps.by", 0);
    class Line { public Border View; public TextBlock Value, More; public Border Bar; public App_ App; }
    readonly Dictionary<string, Line> lines = new Dictionary<string, Line>(StringComparer.OrdinalIgnoreCase);
    readonly Canvas rows = new Canvas { Width = Wide }; readonly TextBlock total = UI.Text("", 26, UI.White, FontWeights.Light), says = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    readonly System.Windows.Shapes.Polyline curve = new System.Windows.Shapes.Polyline { StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, Stroke = UI.Accent }; readonly System.Windows.Shapes.Polygon under = new System.Windows.Shapes.Polygon { Fill = UI.AccentSoft, Opacity = .5 };
    readonly Border mark = new Border { CornerRadius = new CornerRadius(10), Background = UI.B(0x30FFFFFF), HorizontalAlignment = HorizontalAlignment.Left, Width = Wide / 4 - 1 }; readonly TranslateTransform markAt = new TranslateTransform(); readonly TextBlock[] tabs = new TextBlock[4];
    readonly List<double>[] past = { new List<double>(), new List<double>(), new List<double>(), new List<double>() };   // the last minute of each measure
    readonly Border ask = new Border { Visibility = Visibility.Collapsed }; readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
    Dictionary<int, Proc> before; Dictionary<int, long> netBefore; DateTime lastAt; const int Kept = 40;
    static readonly System.Windows.Media.Animation.IEasingFunction Ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
    void To(System.Windows.Media.Animation.IAnimatable o, DependencyProperty p, double v, int ms) { if (!IsLoaded) { ((DependencyObject)o).SetValue(p, v); return; } o.BeginAnimation(p, new System.Windows.Media.Animation.DoubleAnimation(v, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? ms : 0)) { EasingFunction = Ease }); }

    public BgApps() : base(Wide + 48)
    { double hangs = App.Shooting ? 0 : Notch.Below; if (hangs > 0) Top = hangs + 2; bool mine = false; Loaded += (s0, e0) => { if (mine) return; mine = true; opened++; Tell(); }; Closed += (s0, e0) => { if (!mine) return; mine = false; opened--; Tell(); };
        page = Math.Max(0, Math.Min(3, page));
        var head = new DockPanel { Margin = new Thickness(2, 0, 2, 10) }; var chart = new Canvas { Width = 150, Height = 40, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Bottom }; chart.Children.Add(under); chart.Children.Add(curve); DockPanel.SetDock(chart, Dock.Right); head.Children.Add(chart);
        var words = new StackPanel(); words.Children.Add(UI.Text("Background apps", 13, UI.Grey, FontWeights.SemiBold)); words.Children.Add(total); words.Children.Add(says); head.Children.Add(words); Body.Children.Add(head);
        mark.RenderTransform = markAt; markAt.X = page * Wide / 4; var names = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        for (int i = 0; i < 4; i++) { int n = i; tabs[i] = UI.Text(Pages[i], 12.5, UI.Grey, FontWeights.SemiBold); tabs[i].HorizontalAlignment = HorizontalAlignment.Center; var b = new Tap { Child = tabs[i], Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Height = 32 }; b.MouseLeftButtonUp += (s, e) => Turn(n); b.Hands.Press = () => Turn(n); b.Hands.On = () => page == n; b.Hands.Give(b, 10, UI.Accent); names.Children.Add(b); }
        Body.Children.Add(new Border { Background = UI.B(0x16FFFFFF), CornerRadius = new CornerRadius(12), Padding = new Thickness(2), Margin = new Thickness(0, 0, 0, 10), Child = new Grid { Children = { mark, names } } });
        Body.Children.Add(ask); Body.Children.Add(new ScrollViewer { Content = rows, MaxHeight = RowH * 9, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden });
        Paint(); Refresh(); tick.Tick += (s, e) => Refresh(); tick.Start(); var soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; soon.Tick += (s, e) => { soon.Stop(); Refresh(); }; soon.Start();   // the first real figures come at once, not after a whole tick
        bool came = false; Loaded += (s, e) => { came = true; if (page == 3) NetApps.Start(); }; Closed += (s, e) => { tick.Stop(); soon.Stop(); if (came) NetApps.Stop(); };   // one that never came up leaves the counting to the one that is open
        PreviewKeyDown += (s, e) => { int go = e.Key == System.Windows.Input.Key.Right ? 1 : e.Key == System.Windows.Input.Key.Left ? 3 : 0; if (go > 0) { Turn((page + go) % 4); e.Handled = true; } };
    }
    internal void Turn(int n) { if (n == page) return; page = n; Settings.Set("apps.by", n); To(markAt, TranslateTransform.XProperty, n * Wide / 4, 260); if (n == 3) NetApps.Start(); Paint(); Show(last); }
    void Paint() { for (int i = 0; i < 4; i++) { tabs[i].Foreground = i == page ? UI.White : UI.Grey; } Permission(); }

    // Windows shows each program's network use only to members of one group: a button asks for it, once
    void Permission()
    {
        bool need = page == 3 && !Fps.Ready; ask.Visibility = need ? Visibility.Visible : Visibility.Collapsed; rows.Visibility = need ? Visibility.Collapsed : Visibility.Visible; if (!need) return;
        bool given = Fps.Granted; var p = new StackPanel(); var t = UI.Text(given ? "Allowed. Sign out of Windows and in again once, and it shows here." : "Windows only shows each app's network use to people you allow. G-Notch asks once, and Windows asks you to confirm. It reads how much, never what.", 12.5, UI.White, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; p.Children.Add(t);
        if (!given) { var b = Kit.Pill("Allow", () => { Admin.Run(Fps.Command(true), true); Permission(); }); b.Background = UI.Accent; ((TextBlock)b.Child).Foreground = UI.OnAccent; b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 0); p.Children.Add(b); }
        ask.Child = Card(p);
    }

    // Tray apps Windows knows of, joined to running processes by program file name
    public static List<App_> Read()
    {
        var res = new Dictionary<string, App_>(StringComparer.OrdinalIgnoreCase);
        using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
            if (root != null)
                foreach (var id in root.GetSubKeyNames())
                    using (var k = root.OpenSubKey(id))
                    {
                        string path = k == null ? null : k.GetValue("ExecutablePath") as string;
                        if (string.IsNullOrEmpty(path)) continue;
                        path = Environment.ExpandEnvironmentVariables(path);
                        if (path.StartsWith("{")) path = KnownFolder(path);   // e.g. {6D809377-...}\app.exe = Program Files
                        string exe = System.IO.Path.GetFileName(path);
                        if (Protected.Contains(exe.ToLowerInvariant()) || res.ContainsKey(exe)) continue;
                        res[exe] = new App_ { Exe = exe, Path = path, Snapshot = k.GetValue("IconSnapshot") as byte[], Name = Describe(path, k.GetValue("InitialTooltip") as string, exe) };
                    }
        var windowed = new HashSet<int>();
        foreach (var h in DockBar.OpenWindows().Keys) { uint pid; Native.GetWindowThreadProcessId(h, out pid); windowed.Add((int)pid); }
        var all = Proc.All();
        foreach (var p in all) p.Path = p.Session == 0 ? null : Native.ProcessPath((uint)p.Id);
        Group(all, res.Values.ToList(), windowed);
        return res.Values.Where(a => a.Procs.Count > 0).ToList();
    }

    // Gives every process to the tray app it belongs to: by program name, by folder (not Windows' own), then everything
    // those started. Another tray app, a protected program or a program with its own window is an app of its own.
    internal static void Group(List<Proc> all, List<App_> apps, HashSet<int> windowed)
    {
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var owner = new Dictionary<int, App_>();
        foreach (var p in all.Where(p => p.Session != 0 && !Protected.Contains(p.Name.ToLowerInvariant())))
        {
            string dir = string.IsNullOrEmpty(p.Path) ? "" : System.IO.Path.GetDirectoryName(p.Path);
            var a = apps.FirstOrDefault(x => string.Equals(x.Exe, p.Name, StringComparison.OrdinalIgnoreCase))
                 ?? (dir.Length == 0 || dir.StartsWith(win, StringComparison.OrdinalIgnoreCase) ? null : apps.FirstOrDefault(x => string.Equals(System.IO.Path.GetDirectoryName(x.Path), dir, StringComparison.OrdinalIgnoreCase)));
            if (a != null) owner[p.Id] = a;
        }
        var byId = all.ToDictionary(p => p.Id);
        for (bool more = true; more;)
        {
            more = false;
            foreach (var p in all)
            {
                App_ a; Proc parent;
                if (owner.ContainsKey(p.Id) || p.Session == 0 || windowed.Contains(p.Id) || Protected.Contains(p.Name.ToLowerInvariant())) continue;
                if (!owner.TryGetValue(p.Parent, out a) || !byId.TryGetValue(p.Parent, out parent) || parent.Created > p.Created) continue;   // a newer "parent" only reused the number
                owner[p.Id] = a; more = true;
            }
        }
        foreach (var p in all) { App_ a; if (owner.TryGetValue(p.Id, out a)) a.Procs.Add(p); }
    }

    // One process as Windows reports it. Unlike the Process class this also covers apps running as administrator.
    public class Proc
    {
        public int Id, Parent, Session; public string Name, Path; public long Created, Mem, Io; public TimeSpan Cpu;   // Io: bytes read and written since it started

        [System.Runtime.InteropServices.DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, IntPtr buf, int size, out int need);
        public static List<Proc> All()
        {
            var list = new List<Proc>();
            int size = 1 << 20, need;
            for (int tries = 0; tries < 6; tries++)
            {
                IntPtr buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(size);
                try
                {
                    int r = NtQuerySystemInformation(5, buf, size, out need);   // SystemProcessInformation (64-bit layout)
                    if (r == unchecked((int)0xC0000004)) { size = need + (1 << 18); continue; }   // list grew
                    if (r != 0) return list;
                    for (IntPtr p = buf; ;)
                    {
                        Func<int, long> n8 = o => System.Runtime.InteropServices.Marshal.ReadInt64(p, o);
                        int len = System.Runtime.InteropServices.Marshal.ReadInt16(p, 56) / 2;
                        if (len > 0) list.Add(new Proc
                        {
                            Mem = n8(8), Created = n8(32), Cpu = TimeSpan.FromTicks(n8(40) + n8(48)), Name = System.Runtime.InteropServices.Marshal.PtrToStringUni((IntPtr)n8(64), len),
                            Id = (int)n8(80), Parent = (int)n8(88), Session = System.Runtime.InteropServices.Marshal.ReadInt32(p, 100), Io = n8(232) + n8(240)
                        });
                        int next = System.Runtime.InteropServices.Marshal.ReadInt32(p, 0);
                        if (next == 0) return list;
                        p = IntPtr.Add(p, next);
                    }
                }
                finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buf); }
            }
            return list;
        }
    }

    static string KnownFolder(string p)
    {
        int end = p.IndexOf('}');
        string guid = p.Substring(1, end - 1).ToUpperInvariant(), rest = p.Substring(end + 1).TrimStart('\\');
        string dir = guid == "6D809377-6AF0-444B-8957-A3773F02200E" ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
                   : guid == "7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E" ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                   : guid == "1AC14E77-02E7-4E5D-B744-2EB1AE5198B7" ? Environment.GetFolderPath(Environment.SpecialFolder.System)
                   : guid == "F38BF404-1D43-42F2-9305-67DE0B28FC23" ? Environment.GetFolderPath(Environment.SpecialFolder.Windows) : "";
        return System.IO.Path.Combine(dir, rest);
    }

    internal static string Describe(string path, string tip, string exe)
    {
        try { if (File.Exists(path)) { var d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d) && d.Length < 40) return d.Trim(); } }
        catch (Exception) { }
        if (!string.IsNullOrWhiteSpace(tip) && tip.Length < 30 && !tip.Contains("\n")) return tip.Trim('\u202A', '\u202C', ' ');
        return System.IO.Path.GetFileNameWithoutExtension(exe);
    }

    // processor % of the whole PC since the last look (all cores = 100%), like Task Manager
    internal static double CpuPercent(TimeSpan used, TimeSpan wall) { return wall.TotalMilliseconds <= 0 ? 0 : Math.Min(100, used.TotalMilliseconds / wall.TotalMilliseconds / Environment.ProcessorCount * 100); }

    // what each app used per second between two looks
    internal static void Measure(List<App_> apps, Dictionary<int, Proc> before, Dictionary<int, long> net, Dictionary<int, long> netBefore, double seconds)
    {
        foreach (var a in apps)
        {
            a.Mem = a.Procs.Sum(p => p.Mem); if (before == null || seconds <= 0) continue; TimeSpan used = TimeSpan.Zero; double io = 0, sent = 0;
            foreach (var p in a.Procs)
            {
                Proc was; if (before.TryGetValue(p.Id, out was) && was.Created == p.Created) { if (p.Cpu > was.Cpu) used += p.Cpu - was.Cpu; io += Math.Max(0, p.Io - was.Io); }
                long n, o = 0; if (net != null && net.TryGetValue(p.Id, out n)) { if (netBefore != null) netBefore.TryGetValue(p.Id, out o); sent += Math.Max(0, n - o); }
            }
            a.Cpu = CpuPercent(used, TimeSpan.FromSeconds(seconds)); a.Disk = io / seconds; if (net != null) a.Net = sent / seconds;
        }
    }
    List<App_> last = new List<App_>();
    internal void Refresh()
    {
        var apps = Read(); var now = DateTime.UtcNow; var net = page == 3 && Fps.Ready && !NetApps.Failed ? NetApps.Now() : null; Measure(apps, before, net, netBefore, (now - lastAt).TotalSeconds);
        bool real = before != null; before = apps.SelectMany(a => a.Procs).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First()); netBefore = net; lastAt = now;
        if (real) for (int i = 0; i < 4; i++) { past[i].Add(apps.Sum(a => Math.Max(0, a.By(i)))); if (past[i].Count > Kept) past[i].RemoveAt(0); }
        Show(apps);
    }

    internal static string Says(int page, double v) { return v < 0 ? "\u2013" : page == 0 ? v.ToString(v < 10 ? "0.0" : "0") + "%" : page == 1 ? Size((long)v) : v < 1024 ? "0 KB/s" : v < 1 << 20 ? (v / 1024).ToString("0") + " KB/s" : (v / (1 << 20)).ToString(v < 10 << 20 ? "0.0" : "0") + " MB/s"; }
    static bool Heavy(int page, double v) { return page == 0 ? v >= 10 : page == 1 ? v >= 1L << 30 : v >= 10 << 20; }

    void Show(List<App_> apps)
    {
        last = apps; var order = apps.OrderByDescending(a => Math.Round(Math.Max(0, a.By(page)), page == 0 ? 1 : 0)).ThenByDescending(a => a.Mem).ToList(); double top = Math.Max(page == 0 ? 5 : page == 1 ? 200 << 20 : 1 << 20, order.Count == 0 ? 0 : order.Max(a => a.By(page)));
        double sum = apps.Sum(a => Math.Max(0, a.By(page))); bool known = apps.Any(a => a.By(page) >= 0); total.Text = Says(page, known ? sum : -1); says.Text = apps.Count == 0 ? "Nothing runs in the background" : apps.Count + (apps.Count == 1 ? " app" : " apps"); Draw();
        foreach (var gone in lines.Keys.Where(k => !apps.Any(a => a.Exe == k)).ToList()) { var v = lines[gone].View; lines.Remove(gone); v.IsHitTestVisible = false; var fade = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); fade.Completed += (s, e) => rows.Children.Remove(v); v.BeginAnimation(OpacityProperty, fade); }
        for (int i = 0; i < order.Count; i++)
        {
            var a = order[i]; Line l; bool fresh = !lines.TryGetValue(a.Exe, out l); if (fresh) { l = lines[a.Exe] = Make(a); rows.Children.Add(l.View); Canvas.SetTop(l.View, i * RowH); if (IsLoaded) { l.View.Opacity = 0; To(l.View, OpacityProperty, 1, 220); } }
            l.App = a; double v = a.By(page); l.Value.Text = Says(page, v); l.Value.Foreground = Heavy(page, v) ? UI.B(0xFFFF9F0A) : UI.White; string more = a.Procs.Count > 1 ? a.Procs.Count + " processes" : ""; l.More.Text = more; l.More.Visibility = more.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            To(l.Bar, WidthProperty, Math.Max(0, Math.Min(1, v / top)) * (Wide - 48), 420); if (!fresh) To(l.View, Canvas.TopProperty, i * RowH, 380);
        }
        To(rows, HeightProperty, Math.Max(1, order.Count) * RowH, 260);
    }
    void Draw()
    {
        var h = past[page]; curve.Points.Clear(); under.Points.Clear(); if (h.Count < 2) return; double top = Math.Max(h.Max() * 1.15, page == 0 ? 5 : page == 1 ? 1 : 1 << 18), low = page == 1 ? h.Min() * .9 : 0;
        for (int i = 0; i < h.Count; i++) { var p = new Point(150 - (h.Count - 1 - i) * 150.0 / (Kept - 1), 38 - (h[i] - low) / (top - low) * 34); curve.Points.Add(p); under.Points.Add(p); }
        under.Points.Add(new Point(150, 40)); under.Points.Add(new Point(curve.Points[0].X, 40));
    }

    static string Size(long b) { return b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : (b >> 20) + " MB"; }

    // the picture Windows shows for it in the tray, or its own icon
    public static ImageSource Icon(App_ a)
    {
        try
        {
            if (a.Snapshot != null && a.Snapshot.Length > 0) { var bi = new BitmapImage(); bi.BeginInit(); bi.StreamSource = new MemoryStream(a.Snapshot); bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze(); if (bi.PixelWidth >= 24) return bi; }
        }
        catch (Exception) { }
        return File.Exists(a.Path) ? ShellIcon.Get(a.Path, 48) : null;
    }

    Line Make(App_ a)
    {
        var l = new Line { App = a }; string exe = a.Exe, name = a.Name; var g = new Grid { Height = RowH - 6, Width = Wide };
        var img = new Image { Source = Icon(a), Width = 24, Height = 24, Margin = new Thickness(8, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(img);
        var words = new StackPanel { Margin = new Thickness(44, 0, 100, 5), VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(UI.Text(name, 13, UI.White, FontWeights.SemiBold)); l.More = UI.Text("", 11, UI.Grey, FontWeights.Normal); words.Children.Add(l.More); g.Children.Add(words);
        l.Value = UI.Text("", 13, UI.White, FontWeights.SemiBold); l.Value.HorizontalAlignment = HorizontalAlignment.Right; l.Value.Margin = new Thickness(0, 0, 10, 5); System.Windows.Documents.Typography.SetNumeralAlignment(l.Value, FontNumeralAlignment.Tabular); g.Children.Add(l.Value);
        g.Children.Add(new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = UI.B(0x18FFFFFF), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(44, 0, 4, 0) });
        l.Bar = new Border { Height = 2, Width = 0, CornerRadius = new CornerRadius(1), Background = UI.Accent, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(44, 0, 0, 0) }; g.Children.Add(l.Bar);
        Border end = null; var calm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; bool sure = false; Action rest = () => { calm.Stop(); sure = false; ((TextBlock)end.Child).Text = "End"; end.Background = UI.B(0xFF3A3A42); }; calm.Tick += (s, e) => rest();
        end = Kit.Pill("End", () => { if (sure) { rest(); says.Text = "Closing " + name + "\u2026"; End(exe, Refresh); } else { sure = true; ((TextBlock)end.Child).Text = "Sure?"; end.Background = UI.B(0xFFD13438); calm.Start(); } }); end.ToolTip = "Closes it at once: unsaved work in it is lost"; end.HorizontalAlignment = HorizontalAlignment.Right; end.VerticalAlignment = VerticalAlignment.Center; end.Margin = new Thickness(0, 0, 6, 5); end.Visibility = Visibility.Collapsed; rest(); g.Children.Add(end);
        l.View = UI.Clickable(g, 12, () => { Close(); Open(l.App); }, "Open " + name); Canvas.SetLeft(l.View, 0);
        l.View.MouseEnter += (s, e) => { end.Visibility = Visibility.Visible; l.Value.Opacity = 0; }; l.View.MouseLeave += (s, e) => { rest(); end.Visibility = Visibility.Collapsed; l.Value.Opacity = 1; };
        return l;
    }

    // Open: bring its window forward if it has one; otherwise start it again, which makes a tray app show its window
    public static void Open(App_ a)
    {
        foreach (var w in DockBar.OpenWindows()) if (string.Equals(System.IO.Path.GetFileName(w.Value), a.Exe, StringComparison.OrdinalIgnoreCase)) { DockBar.Bring(w.Key); return; }
        if (File.Exists(a.Path)) try { Process.Start(a.Path); } catch (Exception e) { global::App.Log("bg open: " + e.Message); }
    }

    // End: ask each window to close, then stop whatever is left after 2 s (tray apps usually have no window to close)
    public static void End(string exe, Action after)
    {
        var procs = new List<Process>();
        foreach (var a in Read()) if (a.Exe == exe) foreach (var p in a.Procs) try { procs.Add(Process.GetProcessById(p.Id)); } catch (Exception) { }   // the app and its helpers
        foreach (var p in procs) try { p.CloseMainWindow(); } catch (Exception) { }
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        t.Tick += (s, e) =>
        {
            t.Stop();
            bool denied = false;
            foreach (var p in procs) try { if (!p.HasExited) p.Kill(); } catch (Exception) { denied = true; }
            if (denied) Osd.Show("\uE7BA", System.IO.Path.GetFileNameWithoutExtension(exe) + " runs as administrator: close it from its own menu", -1);
            if (after != null) after();
        };
        t.Start();
    }
}
