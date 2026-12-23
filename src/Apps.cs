using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Store and packaged apps have no plain .exe you can start; Windows names them by an app ID (AUMID).
// The dock keys them as "shell:AppsFolder\<id>", which also opens them and gives their icon and name.
static class AppId
{
    const string Prefix = @"shell:AppsFolder\";
    public static string Key(string id) { return Prefix + id; }
    public static bool IsKey(string s) { return s != null && s.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase); }
    // A Store app's own .exe (under WindowsApps) is listed by its app ID instead, so it never shows twice.
    public static bool Exists(string s) { return IsKey(s) || (File.Exists(s) && s.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0); }

    public static void Launch(string target)
    {
        try
        {
            if (IsKey(target)) Process.Start("explorer.exe", target);
            else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception e) { App.Log("launch " + target + ": " + e.Message); }
    }

    // What the dock calls an app of the Start menu: its program, so its windows are found, or its ID when it has none or needs arguments (web apps).
    public static string Program(string key)
    {
        if (string.Equals(key, Key("Microsoft.Windows.Explorer"), StringComparison.OrdinalIgnoreCase)) return Environment.ExpandEnvironmentVariables(@"%WINDIR%\explorer.exe");
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic it = shell.NameSpace("shell:AppsFolder").ParseName(key.Substring(Prefix.Length));
            string exe = it.ExtendedProperty("System.Link.TargetParsingPath") as string, args = it.ExtendedProperty("System.Link.Arguments") as string;
            if (exe != null && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Exists(exe) && (string.IsNullOrEmpty(args) || args.StartsWith("--source-shortcut-location"))) return exe;   // Chrome and Edge only say where they were started from
        }
        catch (Exception e) { App.Log("program of " + key + ": " + e.Message); }
        return key;
    }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Explicit)] struct PROPVARIANT { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p; [FieldOffset(16)] public IntPtr p2; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint c);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        [PreserveSig] int SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        [PreserveSig] int Commit();
    }
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid riid, out IPropertyStore store);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr pbc, int flags, ref Guid riid, out IPropertyStore store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder id);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static Guid IID_IPropertyStore = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
    static PROPERTYKEY AumidKey = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };

    static string Read(IPropertyStore store)
    {
        if (store == null) return null;
        try
        {
            PROPVARIANT v;
            if (store.GetValue(ref AumidKey, out v) != 0) return null;
            string s = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : null;   // VT_LPWSTR
            PropVariantClear(ref v);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    public static string OfWindow(IntPtr h)
    {
        IPropertyStore st; return SHGetPropertyStoreForWindow(h, ref IID_IPropertyStore, out st) == 0 ? Read(st) : null;
    }

    public static string OfProcess(uint pid)
    {
        IntPtr ph = OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION
        if (ph == IntPtr.Zero) return null;
        try { uint n = 256; var sb = new StringBuilder(256); return GetApplicationUserModelId(ph, ref n, sb) == 0 ? sb.ToString() : null; }
        finally { CloseHandle(ph); }
    }

    // Taskbar pins of Store apps point at no .exe; their link carries the app ID instead.
    public static string KeyOfLink(string lnk)
    {
        IPropertyStore st;
        if (SHGetPropertyStoreFromParsingName(lnk, IntPtr.Zero, 0, ref IID_IPropertyStore, out st) != 0) return null;
        string id = Read(st);
        return id == null ? null : Key(id);
    }
}

// Everything in Windows' "All apps" list, sorted into groups by name.
static class AppCatalog
{
    public class Entry { public string Name, Key, Group; }
    static List<Entry> cache; static DateTime cachedAt;

    public static readonly string[] Groups = { "AI", "Internet", "Work", "Developer", "Media", "Games", "Tools", "Other" };
    static readonly Dictionary<string, string[]> words = new Dictionary<string, string[]>
    {
        { "AI", new[] { "claude", "chatgpt", "copilot", "gemini", "perplexity", "ollama", "lm studio" } },
        { "Internet", new[] { "chrome", "edge", "firefox", "brave", "opera", "telegram", "whatsapp", "discord", "outlook", "mail", "teams", "zoom", "skype", "slack", "messenger", "instagram" } },
        { "Work", new[] { "word", "excel", "powerpoint", "onenote", "notion", "onedrive", "google drive", "drive", "acrobat", "pdf", "notepad", "office", "calendar", "to do" } },
        { "Developer", new[] { "visual studio", "code", "terminal", "powershell", "command prompt", "git", "python", "node", "docker", "android studio", "intellij", "pycharm", "cursor", "wsl", "ubuntu", "vmware", "virtualbox", "postman" } },
        { "Media", new[] { "spotify", "vlc", "media player", "photos", "camera", "music", "movies", "netflix", "prime video", "youtube", "obs", "clipchamp", "capcut", "lively", "sound recorder", "paint", "photoshop", "premiere", "gimp" } },
        { "Games", new[] { "steam", "ea", "epic", "xbox", "minecraft", "game", "roblox", "riot", "ubisoft", "battle.net", "gog", "valorant", "fortnite" } },
        { "Tools", new[] { "settings", "calculator", "snipping", "task manager", "control panel", "clock", "file explorer", "explorer", "7-zip", "winrar", "everything", "powertoys", "store", "defender", "security", "germu" } },
    };

    public static string GroupOf(string name)
    {
        string n = " " + name.ToLowerInvariant() + " ";
        foreach (var g in words)
            foreach (var w in g.Value)
                if (w.Length <= 3 ? n.Contains(" " + w + " ") : n.Contains(w)) return g.Key;   // short words must stand alone ("ea", not "Teams")
        return "Other";
    }

    static readonly string[] junk = { "uninstall", "readme", "help", "documentation", "release notes", "license", "website", "manual" };

    // Shell.Application lists the same entries as Start's "All apps", Store apps included. Cached for a minute.
    public static List<Entry> All()
    {
        if (cache != null && DateTime.Now - cachedAt < TimeSpan.FromMinutes(1)) return cache;
        var list = new List<Entry>();
        try
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            var flags = System.Reflection.BindingFlags.InvokeMethod;
            object folder = shell.GetType().InvokeMember("NameSpace", flags, null, shell, new object[] { "shell:AppsFolder" });
            var items = (System.Collections.IEnumerable)folder.GetType().InvokeMember("Items", flags, null, folder, null);
            foreach (object item in items)
            {
                var get = System.Reflection.BindingFlags.GetProperty;
                string name = (string)item.GetType().InvokeMember("Name", get, null, item, null), path = (string)item.GetType().InvokeMember("Path", get, null, item, null);
                if (string.IsNullOrEmpty(name) || junk.Any(j => name.ToLowerInvariant().Contains(j))) continue;
                list.Add(new Entry { Name = name, Key = AppId.Key(path), Group = GroupOf(name) });
            }
        }
        catch (Exception e) { App.Log("app list: " + e.Message); }
        cache = list.GroupBy(e => e.Name).Select(g => g.First()).OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        cachedAt = DateTime.Now;
        return cache;
    }

    // Recently opened files, newest first (Windows' own Recent folder).
    public static List<string> RecentFiles(int max)
    {
        string dir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        try
        {
            return new DirectoryInfo(dir).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime)
                .Select(f => Shortcut.AnyTarget(f.FullName)).Where(p => p != null && File.Exists(p)).Distinct().Take(max).ToList();
        }
        catch (Exception) { return new List<string>(); }
    }
}

// Germu's Start menu (left-click the Start tile): search, app groups, all apps, recent files, power.
// The Windows key still opens Windows' own Start.
class StartPanel : DropPanel
{
    readonly TextBox search;
    readonly StackPanel content = new StackPanel();
    readonly StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 10) };
    string tab = "Groups", openGroup;
    readonly double anchorTop;

    readonly bool drawer; readonly int size;   // the drawer: every app as a big icon, in three sizes
    static readonly double[] Pics = { 40, 54, 70 }; static readonly int[] PerRow = { 7, 6, 5 };
    public StartPanel(double centerX, double top) : this(centerX, top, Settings.Get("start.style", "groups") == "drawer", (int)Settings.Num("start.size", 1)) { }
    public StartPanel(double centerX, double top, bool drawer, int size) : base(drawer ? 700 : 460)
    {
        ConfigWindow.ThinBars(this); this.drawer = drawer; this.size = Math.Max(0, Math.Min(2, size));
        anchorTop = top;
        Left = Math.Max(Scr.L + 8, Math.Min(Scr.R - Width - 8, centerX - 40));
        bool besideDock = DockBar.TakeBeside();
        Loaded += (s, e) => { if (besideDock) DockBar.PlaceBeside(this); else Top = anchorTop - ActualHeight; search.Focus(); };
        SizeChanged += (s, e) => { if (besideDock) DockBar.PlaceBeside(this); else Top = anchorTop - ActualHeight; };   // grows upwards from the dock

        search = Kit.Input("Search apps");
        search.TextChanged += (s, e) => Fill();
        search.KeyDown += (s, e) =>
        {
            if (e.Key != Key.Enter) return;
            var hit = Matches().FirstOrDefault();
            if (hit != null) { Close(); AppId.Launch(hit.Key); }
        };
        Body.Children.Add(search);
        foreach (var t in new[] { "Groups", "All apps", "Recent" })
        {
            string name = t;
            tabs.Children.Add(Kit.Pill(name, () => { tab = name; openGroup = null; Fill(); }));
        }
        if (!drawer) Body.Children.Add(tabs); else search.Margin = new Thickness(0, 0, 0, 12);
        Body.Children.Add(new ScrollViewer { Content = content, MaxHeight = drawer ? 470 : 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Body.Children.Add(Footer());
        Fill();
    }

    List<AppCatalog.Entry> Matches()
    {
        string q = search.Text.Trim();
        return AppCatalog.All().Where(a => a.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
            .OrderBy(a => a.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1).ThenBy(a => a.Name).Take(12).ToList();
    }

    void Fill()
    {
        content.Children.Clear();
        if (drawer) { var all_ = new WrapPanel(); foreach (var a in search.Text.Trim().Length > 0 ? Matches() : AppCatalog.All()) all_.Children.Add(Big(a)); content.Children.Add(all_); return; }
        for (int i = 0; i < tabs.Children.Count; i++)
        {
            var b = (Border)tabs.Children[i]; bool on = new[] { "Groups", "All apps", "Recent" }[i] == tab && search.Text.Length == 0;
            b.Background = on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White;
        }
        if (search.Text.Trim().Length > 0) { foreach (var a in Matches()) content.Children.Add(Row(a)); return; }
        if (tab == "All apps") { foreach (var a in AppCatalog.All()) content.Children.Add(Row(a)); return; }
        if (tab == "Recent")
        {
            var files = AppCatalog.RecentFiles(10);
            if (files.Count == 0) content.Children.Add(UI.Text("No recent files", 13, UI.Grey, FontWeights.Normal));
            foreach (var f in files) { string p = f; content.Children.Add(Line(ShellIcon.Get(p, 32), Path.GetFileName(p), () => AppId.Launch(p))); }
            return;
        }
        var all = AppCatalog.All();
        if (openGroup != null)
        {
            content.Children.Add(Line(null, "‹  " + openGroup, () => { openGroup = null; Fill(); }));
            var grid = new WrapPanel();
            foreach (var a in all.Where(x => x.Group == openGroup)) grid.Children.Add(Tile(a));
            content.Children.Add(grid);
            return;
        }
        var folders = new WrapPanel();
        foreach (var g in AppCatalog.Groups)
        {
            var apps = all.Where(x => x.Group == g).ToList();
            if (apps.Count == 0) continue;
            string name = g;
            var mini = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 52, Height = 52 };
            foreach (var a in apps.Take(4)) { var img = new Image { Width = 22, Height = 22, Margin = new Thickness(2) }; LoadIcon(img, a.Key, 44); mini.Children.Add(img); }
            var box = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(14), Padding = new Thickness(8), Child = mini, HorizontalAlignment = HorizontalAlignment.Center };
            var cell = new StackPanel { Width = 100, Margin = new Thickness(0, 0, 0, 10) };
            cell.Children.Add(box);
            var label = UI.Text(name + " · " + apps.Count, 12, UI.White, FontWeights.Normal); label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new Thickness(0, 4, 0, 0);
            cell.Children.Add(label);
            folders.Children.Add(UI.Clickable(cell, 12, () => { openGroup = name; Fill(); }, null));
        }
        content.Children.Add(folders);
        var recent = AppCatalog.RecentFiles(3);
        if (recent.Count > 0)
        {
            content.Children.Add(Kit.Title("Recent files"));
            foreach (var f in recent) { string p = f; content.Children.Add(Line(ShellIcon.Get(p, 32), Path.GetFileName(p), () => AppId.Launch(p))); }
        }
    }

    UIElement Row(AppCatalog.Entry a)
    {
        var img = new Image { Width = 22, Height = 22 }; LoadIcon(img, a.Key, 44);
        return Pins(Line(img, a.Name, () => AppId.Launch(a.Key)), a);
    }

    // Right-click, as in Windows' own Start. The list stays open behind the menu, so several apps can be pinned in a row.
    UIElement Pins(UIElement view, AppCatalog.Entry a)
    {
        view.MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true; string app = AppId.Program(a.Key); bool on = DockBar.OnDock(app); var at = PointToScreen(e.GetPosition(this)); Hold = true;
            var m = new PopMenu(at.X / Scr.K, at.Y / Scr.K) { Down = true, Owner = this }.Header(a.Name).Item("\uE768", "Open", () => { Close(); AppId.Launch(a.Key); })
                .Item(on ? "\uE77A" : "\uE718", on ? "Unpin from dock" : "Pin to dock", () => { if (on) DockBar.Unpin(app); else DockBar.Pin(app); });
            m.Closed += (x, y) => { Hold = false; Dispatcher.BeginInvoke(new Action(() => { if (!IsLoaded || PopMenu.IsOpen) return; if (Ours(Native.GetForegroundWindow())) Activate(); else Leave(); }), DispatcherPriority.Background); };
            m.Show();
        };
        return view;
    }

    UIElement Big(AppCatalog.Entry a)
    {
        double w = Math.Floor(630.0 / PerRow[size]), px = Pics[size]; var img = new Image { Width = px, Height = px, HorizontalAlignment = HorizontalAlignment.Center }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); LoadIcon(img, a.Key, (int)Math.Round(px * 1.5));
        var t = UI.Text(a.Name, 12, UI.White, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = w - 14; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 8, 0, 0);
        var cell = new StackPanel { Width = w, Margin = new Thickness(0, 11, 0, 11) }; cell.Children.Add(img); cell.Children.Add(t); return Pins(UI.Clickable(cell, 16, () => { Close(); AppId.Launch(a.Key); }, a.Name), a);
    }

    UIElement Tile(AppCatalog.Entry a)
    {
        var img = new Image { Width = 36, Height = 36 }; LoadIcon(img, a.Key, 72);
        var cell = new StackPanel { Width = 100, Margin = new Thickness(0, 4, 0, 8) };
        img.HorizontalAlignment = HorizontalAlignment.Center; cell.Children.Add(img);
        var t = UI.Text(a.Name, 11.5, UI.White, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = 92; t.Margin = new Thickness(0, 4, 0, 0);
        cell.Children.Add(t);
        return Pins(UI.Clickable(cell, 12, () => { Close(); AppId.Launch(a.Key); }, a.Name), a);
    }

    UIElement Line(object icon, string text, Action click)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6) };
        var img = icon as Image ?? new Image { Width = 22, Height = 22, Source = icon as ImageSource };
        if (icon != null) { img.Margin = new Thickness(0, 0, 10, 0); row.Children.Add(img); }
        row.Children.Add(UI.Text(text, 13, UI.White, FontWeights.Normal));
        return UI.Clickable(row, 10, () => { if (!text.StartsWith("‹")) Close(); click(); }, null);
    }

    // Icons load just after the list appears, a few per frame, so opening the menu never waits on them.
    void LoadIcon(Image img, string key, int px)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => img.Source = ShellIcon.Get(key, px)));
    }

    UIElement Footer()
    {
        var d = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(UI.IconButton("\uE713", 13, () => { Close(); WinTools.Settings(); }, "Settings"));
        btns.Children.Add(UI.IconButton("\uE72E", 13, () => { Close(); SessionCmd.Lock(); }, "Lock"));
        btns.Children.Add(UI.IconButton("\uE7E8", 13, () =>
        {
            var p = PointToScreen(new Point(ActualWidth - 30, ActualHeight - 30));
            double k = Scr.K;
            Close();
            new PopMenu(p.X / k, p.Y / k).Header("Power")
                .Item("\uE708", "Sleep", SessionCmd.Sleep).Item("\uE7E8", "Shut down", WinTools.ShutDown)
                .Item("\uE777", "Restart", WinTools.Restart).Item("\uF3B1", "Sign out", WinTools.SignOut).Show();
        }, "Power"));
        DockPanel.SetDock(btns, Dock.Right); d.Children.Add(btns);
        d.Children.Add(UI.Text(Environment.UserName, 13, UI.White, FontWeights.SemiBold));
        return d;
    }
}
