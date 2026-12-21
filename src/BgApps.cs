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
    public class App_ { public string Exe, Path, Name; public byte[] Snapshot; public List<Proc> Procs = new List<Proc>(); public double Cpu = -1; public long Mem; }

    // never offered for closing: Windows' own shell, Germu itself, and Windows' security and helper hosts
    static readonly string[] Protected = { "explorer.exe", "germunotch.exe", "rundll32.exe", "svchost.exe", "securityhealthsystray.exe", "microsoftsecurityapp.exe", "monotificationux.exe" };

    readonly StackPanel list = new StackPanel();
    readonly TextBlock sum = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    Dictionary<int, TimeSpan> lastCpu = new Dictionary<int, TimeSpan>();
    DateTime lastAt;
    string armed; DateTime armedAt;   // End needs a second tap within 3 s

    public BgApps() : base(400)
    {
        Body.Children.Add(Kit.Title("Background apps"));
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 480, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden });
        sum.Margin = new Thickness(2, 6, 0, 0); sum.TextWrapping = TextWrapping.Wrap;
        Body.Children.Add(sum);
        Refresh();
        tick.Tick += (s, e) => Refresh();
        tick.Start();
        Closed += (s, e) => tick.Stop();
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
        public int Id, Parent, Session; public string Name, Path; public long Created, Mem; public TimeSpan Cpu;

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
                            Id = (int)n8(80), Parent = (int)n8(88), Session = System.Runtime.InteropServices.Marshal.ReadInt32(p, 100)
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

    void Refresh()
    {
        var apps = Read();
        var now = DateTime.UtcNow;
        var seen = new Dictionary<int, TimeSpan>();
        foreach (var a in apps)
        {
            TimeSpan used = TimeSpan.Zero; bool any = false;
            foreach (var p in a.Procs)
            {
                a.Mem += p.Mem; seen[p.Id] = p.Cpu; any = true;
                TimeSpan before; if (lastCpu.TryGetValue(p.Id, out before) && p.Cpu > before) used += p.Cpu - before;
            }
            if (any && lastCpu.Count > 0) a.Cpu = CpuPercent(used, now - lastAt);
        }
        lastCpu = seen; lastAt = now;
        Show(apps.OrderByDescending(a => Math.Max(0, a.Cpu)).ThenByDescending(a => a.Mem).ToList());

    }

    void Show(List<App_> apps)
    {
        list.Children.Clear();
        if (apps.Count == 0) list.Children.Add(UI.Text("No apps are running in the background.", 12.5, UI.Grey, FontWeights.Normal));
        foreach (var a in apps) list.Children.Add(Row(a));
        double cpu = apps.Sum(a => Math.Max(0, a.Cpu)); long mem = apps.Sum(a => a.Mem);
        sum.Text = apps.Count + " apps · " + (apps.Any(a => a.Cpu >= 0) ? cpu.ToString("0") + "% processor · " : "") + Size(mem) + " memory. Ending an app closes it at once: unsaved work in it is lost.";
    }

    static string Size(long b) { return b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : (b >> 20) + " MB"; }

    UIElement Row(App_ a)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        ImageSource icon = null;
        try
        {
            if (a.Snapshot != null && a.Snapshot.Length > 0)
            {
                var bi = new BitmapImage(); bi.BeginInit(); bi.StreamSource = new MemoryStream(a.Snapshot); bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze(); icon = bi;
            }
        }
        catch (Exception) { }
        if (icon == null && File.Exists(a.Path)) icon = ShellIcon.Get(a.Path, 48);
        var img = new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(img, Dock.Left); row.Children.Add(img);

        bool armedHere = armed == a.Exe && DateTime.Now - armedAt < TimeSpan.FromSeconds(3);
        var end = Kit.Pill(armedHere ? "Sure?" : "End", () =>
        {
            if (armed == a.Exe && DateTime.Now - armedAt < TimeSpan.FromSeconds(3)) { armed = null; End(a.Exe); }
            else { armed = a.Exe; armedAt = DateTime.Now; Refresh(); }
        });
        if (armedHere) end.Background = UI.B(0xFFD13438);
        end.VerticalAlignment = VerticalAlignment.Center; end.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(end, Dock.Right); row.Children.Add(end);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var name = UI.Text(a.Name, 13, UI.White, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Children.Add(name);
        bool heavy = a.Cpu >= 10 || a.Mem >= 1L << 30;
        string cpu = a.Cpu >= 0 ? a.Cpu.ToString(a.Cpu < 10 ? "0.0" : "0") + "% processor · " : "";
        text.Children.Add(UI.Text(cpu + Size(a.Mem) + (a.Procs.Count > 1 ? " · " + a.Procs.Count + " processes" : ""), 11.5, heavy ? UI.B(0xFFFF9F0A) : UI.Grey, FontWeights.Normal));
        var open = UI.Clickable(text, 10, () => { Open(a); Close(); }, "Open " + a.Name);
        row.Children.Add(open);

        var card = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 8, 8, 8), Child = row };
        return card;
    }

    // Open: bring its window forward if it has one; otherwise start it again, which makes a tray app show its window
    static void Open(App_ a)
    {
        var ids = new HashSet<int>(Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(a.Exe)).Select(p => p.Id));
        foreach (var w in DockBar.OpenWindows()) if (string.Equals(System.IO.Path.GetFileName(w.Value), a.Exe, StringComparison.OrdinalIgnoreCase)) { DockBar.Bring(w.Key, w.Value); return; }
        if (File.Exists(a.Path)) try { Process.Start(a.Path); } catch (Exception e) { global::App.Log("bg open: " + e.Message); }
    }

    // End: ask each window to close, then stop whatever is left after 2 s (tray apps usually have no window to close)
    void End(string exe)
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
            Refresh();
        };
        t.Start();
        sum.Text = "Closing " + System.IO.Path.GetFileNameWithoutExtension(exe) + "…";
    }
}
