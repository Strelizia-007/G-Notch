using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

// The files an app opened last, for the top of its menu in the dock. Windows keeps such a list for every app ("jump list") and hands it out by app id.
static class JumpList
{
    [ComImport, Guid("3c594f9f-9f30-47a1-979a-c9e83d3d0a06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationDocumentLists { [PreserveSig] int SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int GetList(int type, uint most, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object list); }
    [ComImport, Guid("92CA9DCD-5622-4bba-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IObjectArray { [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetAt(uint i, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object item); }
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { [PreserveSig] int BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv); [PreserveSig] int GetParent(out IShellItem p); [PreserveSig] int GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name); }
    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager { [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string args, int options, out uint pid); [PreserveSig] int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.IUnknown)] object files, [MarshalAs(UnmanagedType.LPWStr)] string verb, out uint pid); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object item);
    [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromShellItem([MarshalAs(UnmanagedType.IUnknown)] object item, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object array);
    [DllImport("ole32.dll")] static extern int CoAllowSetForegroundWindow([MarshalAs(UnmanagedType.IUnknown)] object o, IntPtr zero);
    static object New(string clsid) { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid))); }

    internal static void Sta(string what, Action a) { var t = new Thread(() => { try { a(); } catch (Exception e) { App.Log(what + ": " + e.Message); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); }

    // ---- the ids Windows may know an app by, and its name ----
    public class Who { public List<string> Ids = new List<string>(); public string Name; public bool Seen; /* had a window: that says its id for sure */ }
    static readonly Dictionary<string, Who> who = new Dictionary<string, Who>(StringComparer.OrdinalIgnoreCase);
    public static Who Known(string exe) { Who w; lock (who) return who.TryGetValue(exe, out w) ? w : null; }

    // An app that names no id of its own goes by its path, with the usual folders written as their fixed ids.
    static readonly Tuple<string, string>[] homes = new[] { Tuple.Create(Environment.SpecialFolder.SystemX86, "D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27"), Tuple.Create(Environment.SpecialFolder.System, "1AC14E77-02E7-4E5D-B744-2EB1AE5198B7"), Tuple.Create(Environment.SpecialFolder.Windows, "F38BF404-1D43-42F2-9305-67DE0B28FC23"), Tuple.Create(Environment.SpecialFolder.ProgramFilesX86, "7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E"), Tuple.Create(Environment.SpecialFolder.ProgramFiles, "6D809377-6AF0-444B-8957-A3773F02200E") }.Select(h => Tuple.Create(Environment.GetFolderPath(h.Item1) + "\\", "{" + h.Item2 + "}\\")).ToArray();
    internal static string PathId(string exe) { var h = homes.FirstOrDefault(x => x.Item1.Length > 1 && exe.StartsWith(x.Item1, StringComparison.OrdinalIgnoreCase)); return h == null ? exe : h.Item2 + exe.Substring(h.Item1.Length); }
    static string Bare(string key) { return key == null ? null : key.Substring(AppId.Key("").Length); }

    // not on the UI thread
    public static Who Learn(string exe, string lnk, IntPtr win)
    {
        var old = Known(exe); if (old != null && (old.Seen || win == IntPtr.Zero)) return old; var w = new Who { Seen = win != IntPtr.Zero, Name = DockBar.NameOf(exe) };
        if (AppId.IsKey(exe)) w.Ids.Add(Bare(exe));
        else if (exe.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { w.Name = System.IO.Path.GetFileNameWithoutExtension(exe); try { var own = Bare(AppId.KeyOfLink(exe)); if (own != null) w.Ids.Add(own); } catch (Exception e) { App.Log("app id: " + e.Message); } }   // one of several pins on the same program: only what is its own
        else try
        {
            foreach (var id in new[] { win == IntPtr.Zero ? null : AppId.OfWindow(win), lnk == null ? null : Bare(AppId.KeyOfLink(lnk)) }) if (id != null) w.Ids.Add(id);
            if (exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) w.Ids.Add("Microsoft.Windows.Explorer"); string id_; if (start != null && start.TryGetValue(exe, out id_)) w.Ids.Add(id_); w.Ids.Add(PathId(exe));
        }
        catch (Exception e) { App.Log("app id: " + e.Message); }
        lock (who) who[exe] = w; return w;
    }

    // An app that says its id nowhere we can look (Telegram, or Word while it is closed): the Start menu knows. Slow (a second or more), so once, and only when there was no other way.
    static volatile Dictionary<string, string> start; static readonly object startLock = new object();
    public static string StartId(string exe) { string id; return start != null && start.TryGetValue(exe, out id) ? id : null; }   // once ReadStart is done
    public static bool StartRead { get { return start != null; } }
    public static void ReadStart()
    {
        lock (startLock)
        {
            if (start != null) return; var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic it in shell.NameSpace("shell:AppsFolder").Items()) { string to = it.ExtendedProperty("System.Link.TargetParsingPath") as string; if (!string.IsNullOrEmpty(to) && !all.ContainsKey(to)) all[to] = (string)it.Path; } }
            catch (Exception e) { App.Log("start menu ids: " + e.Message); }
            start = all; string id; lock (who) foreach (var w in who) if (all.TryGetValue(w.Key, out id) && !w.Value.Ids.Contains(id)) w.Value.Ids = w.Value.Ids.Concat(new[] { id }).ToList();
        }
    }

    // ---- the files ----
    public class Doc { public string Path; public bool Folder; }
    static Guid array = typeof(IObjectArray).GUID, one = typeof(IShellItem).GUID;
    static List<Doc> Ask(string id, int most)
    {
        var all = new List<Doc>(); var lists = (IApplicationDocumentLists)New("86bec222-30f2-47e0-9f25-60d11cd75c28"); object got; uint n;
        if (lists.SetAppID(id) != 0 || lists.GetList(0, 20, ref array, out got) != 0 || ((IObjectArray)got).GetCount(out n) != 0) return all;   // 0: the newest first
        for (uint i = 0; i < n && all.Count < most; i++)
        {
            object o; string path; if (((IObjectArray)got).GetAt(i, ref one, out o) != 0 || ((IShellItem)o).GetDisplayName(0x80058000, out path) != 0 || string.IsNullOrEmpty(path)) continue;   // web pages and settings have no path
            bool far = Far(path), folder = !far && Directory.Exists(path); if (far || folder || File.Exists(path)) all.Add(new Doc { Path = path, Folder = folder });
        }
        return all;
    }
    // On a network a look can take half a minute: those are listed without one.
    internal static bool Far(string path) { if (path.StartsWith(@"\\")) return true; try { return new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network; } catch (ArgumentException) { return false; } }

    // One look at a time, for the icon the cursor is on now; the menu shows what is known and is filled in when the answer comes. UI thread only.
    class Known_ { public DateTime At; public List<Doc> Docs; }
    static readonly Dictionary<string, Known_> known = new Dictionary<string, Known_>(StringComparer.OrdinalIgnoreCase);
    static Action next; static bool busy; static string waitingFor; static Action<List<Doc>> waiting;
    public static void Prepare(string exe, string lnk, Func<IntPtr> window)
    {
        Known_ k; if (known.TryGetValue(exe, out k) && DateTime.UtcNow - k.At < TimeSpan.FromSeconds(20)) return; var win = window();
        next = () =>
        {
            var docs = new List<Doc>();
            try
            {
                var w = Learn(exe, lnk, win); docs = First(w.Ids); if (docs.Count == 0 && win == IntPtr.Zero && !AppId.IsKey(exe) && !StartRead) { ReadStart(); docs = First(Known(exe).Ids); }
            }
            catch (Exception e) { App.Log("recent files: " + e.Message); }
            App.UI.BeginInvoke(new Action(() => { known[exe] = new Known_ { At = DateTime.UtcNow, Docs = docs }; if (waiting != null && string.Equals(waitingFor, exe, StringComparison.OrdinalIgnoreCase)) { var show = waiting; waiting = null; show(docs); } if (App.Tracing) App.Log("recent files: " + docs.Count + " for " + Path.GetFileName(exe)); }));
        };
        if (busy) return; busy = true; Run();
    }
    static void Run() { var go = next; next = null; if (go == null) { busy = false; return; } Sta("recent files", () => { try { go(); } finally { App.UI.BeginInvoke(new Action(Run)); } }); }
    static List<Doc> First(List<string> ids) { foreach (var id in ids.Distinct()) { var d = Ask(id, 6); if (d.Count > 0) return d; } return new List<Doc>(); }
    public static void Get(string exe, Action<List<Doc>> show) { Known_ k; waiting = null; if (known.TryGetValue(exe, out k)) { show(k.Docs); return; } waitingFor = exe; waiting = show; }

    public static void Fill(PopMenu m, string exe, string name, List<Doc> docs)
    {
        foreach (var d in docs) { string path = d.Path; m.Item(d.Folder ? "\uE8B7" : "\uE8A5", Label(path), () => Open(exe, name, path), path); } if (docs.Count > 0) m.Line();
    }
    internal static string Label(string path) { string n = Path.GetFileName(path.TrimEnd('\\')); return n.Length == 0 ? path : n; }

    static void Open(string exe, string name, string path)
    {
        Sta("open " + name, () =>
        {
            bool ok = Far(path) || File.Exists(path) || Directory.Exists(path); if (!ok) { App.UI.BeginInvoke(new Action(() => Osd.Show("\uE783", "This file is gone", -1))); return; }
            try { if (AppId.IsKey(exe)) { int r = Packaged(Bare(exe), path); ok = r == 0; if (!ok) App.Log("open with " + name + ": " + r.ToString("x")); } else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, DockBar.Args(new[] { path })) { UseShellExecute = true }); }
            catch (Exception e) { ok = false; App.Log("open with " + name + ": " + e.Message); }
            if (!ok) App.UI.BeginInvoke(new Action(() => Osd.Show("\uE783", name + " can't open this", -1)));
        });
    }
    // a Store app has no program to hand the file to; Windows does it
    internal static int Packaged(string id, string path)
    {
        object item, files; uint pid; var items = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"); int r = SHCreateItemFromParsingName(path, IntPtr.Zero, ref one, out item); if (r != 0) return r; r = SHCreateShellItemArrayFromShellItem(item, ref items, out files); if (r != 0) return r;
        var m = (IApplicationActivationManager)New("45BA127D-10A8-46EA-8AB7-56EA9078943C"); CoAllowSetForegroundWindow(m, IntPtr.Zero); return m.ActivateForFile(id, files, null, out pid);
    }
    // for tests: how many files Windows gives for each id
    internal static void Trace(string exe) { Sta("recent files", () => { Learn(exe, null, IntPtr.Zero); ReadStart(); var w = Known(exe); App.Log("recent files of " + w.Name + ": " + string.Join(", ", w.Ids.Select(i => i + " " + Ask(i, 6).Count))); }); }
}
