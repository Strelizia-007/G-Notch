using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// Germu's own live wallpaper player: shows lively\index.html behind the desktop icons with the web engine that is part
// of Windows (WebView2). It replaced Lively Wallpaper, which needed three more programs of its own for the same page.
// It has its own thread: a window inside Explorer's desktop shares its input queue with Explorer, and the notch must not.
static class Desk
{
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Native.RECT r, int size);

    class Surface : Form
    {
        public Surface() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(5, 7, 10); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x80000; return p; } }   // no activation, no Alt+Tab, layered (Windows 11's desktop needs it)
    }

    // Measured against --in-process-gpu and --disable-gpu: those save about 60 MB but draw everything on the processor (a whole core).
    internal static string Flags = "--autoplay-policy=no-user-gesture-required --disable-features=HardwareMediaKeyHandling,msSmartScreenProtection,Translate,OptimizationHints,MediaRouter,WebRtcHideLocalIpsWithMdns";
    const int NapAfter = 60;   // seconds covered before the web engine is closed
    static IntPtr hwnd;
    static DateTime restAt;
    static Surface form;
    static CoreWebView2Controller view;
    static CoreWebView2Environment env;
    static DateTime smallAt = DateTime.UtcNow;
    static bool building, paused;   // building: opening or closing the page, Look waits
    static volatile bool photo, noEngine; static bool told;   // photo: there is one to show; until then the page would only hide your own wallpaper. noEngine: Windows has no WebView2
    static int failures, retry;
    static System.Windows.Forms.Timer look;
    static Control post;

    public static void Start()
    {
        photo = Wallpaper.On && Wallpaper.Current() != null; Settings.Changed += () => noEngine = false;
        var t = new Thread(() =>
        {
            post = new Control(); post.CreateControl(); var h = post.Handle;
            look = new System.Windows.Forms.Timer { Interval = 250 };
            look.Tick += (s, e) => { try { Pace(view != null && Untouched.Now()); Look(); if ((DateTime.UtcNow - smallAt).TotalSeconds >= 10) { smallAt = DateTime.UtcNow; KeepSmall(); } } catch (Exception x) { App.Log("desk: " + x.Message); } };
            look.Start(); Untouched.Woke += () => post.BeginInvoke(new Action(() => Pace(false)));
            Build();
            Application.Run();
        }) { IsBackground = true, Name = "desk" };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    public static bool Awake { get { return view != null && !paused && !building; } }   // the page is open and you can see it

    // Something changed: the page looks right away instead of at its next look.
    public static void PhotoChanged() { photo = true; Page("checkWallpaper()"); }
    public static void Page(string js) { if (post != null) post.BeginInvoke(new Action(async () => { try { if (view != null) await view.CoreWebView2.ExecuteScriptAsync(js); } catch (Exception e) { App.Log("desk: " + e.Message); } })); }

    // For things that change many times a second (a drag, a colour under the cursor): only the newest of each kind is sent,
    // and never while the page is still busy with the one before, so the desktop can't fall behind.
    static readonly Dictionary<string, string> newest = new Dictionary<string, string>();
    static bool sending;
    public static void Latest(string kind, string js)
    {
        lock (newest) { newest[kind] = js; if (sending || post == null) return; sending = true; }
        post.BeginInvoke(new Action(Send));
    }
    static async void Send()
    {
        for (;;)
        {
            string js;
            lock (newest) { if (newest.Count == 0) { sending = false; return; } js = string.Join(";", newest.Values); newest.Clear(); }
            try { if (view != null) await view.CoreWebView2.ExecuteScriptAsync(js); } catch (Exception e) { App.Log("desk: " + e.Message); }
        }
    }

    static async void Build()
    {
        if (building || !photo || noEngine) return;
        building = true;
        try
        {
            var root = Native.FindWindow("Progman", null);
            if (root == IntPtr.Zero) return;                       // Explorer is restarting: Look tries again
            if (form == null)
            {
                Layer(root);
                form = new Surface(); form.Bounds = Scr.Px;
                hwnd = form.Handle; SetLayeredWindowAttributes(hwnd, 0, 0, 2);   // unseen until the page is drawn: no dark flash over the photo
                Attach(hwnd); form.Show(); Attach(hwnd);
            }
            env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.DataDir, "webview"), new CoreWebView2EnvironmentOptions(Flags));
            var v = await env.CreateCoreWebView2ControllerAsync(hwnd);
            v.DefaultBackgroundColor = Color.FromArgb(5, 7, 10);
            v.Bounds = new Rectangle(Point.Empty, form.Size);
            var c = v.CoreWebView2;
            c.Settings.AreDevToolsEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsStatusBarEnabled = c.Settings.AreHostObjectsAllowed = false;
            // the page is ours and only ever shows files beside it: nothing may take it anywhere else
            string page = new Uri(Path.Combine(Wallpaper.Live, "index.html")).AbsoluteUri;
            c.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(page, StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
            c.NewWindowRequested += (s, e) => e.Handled = true;
            c.WebMessageReceived += (s, e) => { try { Stage.FromPage(e.TryGetWebMessageAsString()); } catch (Exception x) { App.Log("desk: " + x.Message); } };
            c.ProcessFailed += (s, e) => { App.Log("desk: web engine stopped (" + e.ProcessFailedKind + "), starting it again"); post.BeginInvoke(new Action(Drop)); };
            var loaded = new System.Threading.Tasks.TaskCompletionSource<bool>();
            c.NavigationCompleted += (s, e) => loaded.TrySetResult(e.IsSuccess);
            c.SetVirtualHostNameToFolderMapping("desk.g-notch", Wallpaper.Live, CoreWebView2HostResourceAccessKind.Allow);   // only inside this engine: so the page can read the colours of the video it draws in letters
            c.Navigate(page);
            view = v;
            await System.Threading.Tasks.Task.WhenAny(loaded.Task, System.Threading.Tasks.Task.Delay(10000));
            await System.Threading.Tasks.Task.Delay(300);            // the song, its cover and the clock arrive just after the page
            if (view != v) return;                                   // stopped meanwhile
            for (int a = 25; a <= 255 && view == v; a += 23) { SetLayeredWindowAttributes(hwnd, 0, (byte)a, 2); await System.Threading.Tasks.Task.Delay(25); }   // fades in
            paused = false; failures = 0;
        }
        catch (WebView2RuntimeNotFoundException e)   // trying again is no use until something changes
        {
            noEngine = true; Drop(); if (told) return; told = true; App.Log("desk: " + e.Message);
            App.UI.BeginInvoke(new Action(() => Notify.Own("germu.desk", "The live desktop can't show", "Windows is missing Microsoft Edge WebView2. Install it, then start G-Notch again.", Tuple.Create<string, Action>("Get it", () => System.Diagnostics.Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/")))));
        }
        catch (Exception e) { failures++; App.Log("desk: " + e.Message); Drop(); }
        finally { building = false; }
    }
    // Every 10 s: Germu and its web engine together stay under 200 MB. From 170 MB on, memory that is not in use is handed
    // back; if that isn't enough for half a minute, the web engine starts afresh (the photo shows for about a second).
    // Counted like Task Manager's Memory column: what only these programs hold.
    static int high; static DateTime freshAt;
    static void KeepSmall()
    {
        if (DeskLayout.Moving || Theme.Trying || Stage.Streaming) return;   // handing memory back makes everything stutter for a moment: not in the middle of a drag
        var ids = new List<int> { System.Diagnostics.Process.GetCurrentProcess().Id };
        if (view != null) try { foreach (var p in env.GetProcessInfos()) ids.Add(p.ProcessId); } catch (Exception) { }
        double mb = ids.Sum(id => Ram.Private(id));
        if (mb < 170) { high = 0; return; }
        GC.Collect();
        foreach (int id in ids) Ram.HandBack(id);
        high = mb > 190 ? high + 1 : 0;
        if (high < 3 || view == null || building || DateTime.Now - freshAt < TimeSpan.FromMinutes(5)) return;
        high = 0; freshAt = DateTime.Now; App.Log("desk: " + mb.ToString("0") + " MB, starting the web engine afresh"); Nap();
    }
    static void Drop()
    {
        CloseView();
        var f = form; form = null; hwnd = IntPtr.Zero;
        if (f != null) try { f.Dispose(); } catch (Exception) { }
    }
    static void CloseView()
    {
        var v = view; view = null; paused = false;
        if (v != null) try { v.Close(); } catch (Exception) { }
    }

    // Covered for a while: the web engine closes and gives all its memory back. Until the page is back (about a second
    // after you see the desktop again) the Windows wallpaper shows, which is the same photo.
    static void Nap() { SetLayeredWindowAttributes(hwnd, 0, 0, 2); CloseView(); }
    // Asks Explorer to give the Windows photo a layer of its own; without it Explorer paints the photo over the page.
    static void Layer(IntPtr root) { IntPtr r; SendMessageTimeout(root, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out r); }
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr r);

    // Inside Explorer's desktop window, directly under the icons. Before Windows 11 24H2 the layer is a WorkerW of its own.
    static Rectangle at;
    static void Attach(IntPtr h)
    {
        var root = Native.FindWindow("Progman", null);
        var icons = FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
        var b = Scr.Px; var host = root;
        if (icons == IntPtr.Zero)
        {
            IntPtr layer = IntPtr.Zero;
            Native.EnumWindows((w, l) => { if (FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) layer = FindWindowEx(IntPtr.Zero, w, "WorkerW", null); return true; }, IntPtr.Zero);
            if (layer != IntPtr.Zero) host = layer;
        }
        var v = SystemInformation.VirtualScreen;
        if (GetParent(h) != host) { Native.SetWindowLong(h, -16, (Native.GetWindowLong(h, -16) & 0x7FFFFFFF) | 0x40000000); SetParent(h, host); }   // pop-up window -> child window
        at = b; SetWindowPos(h, icons, b.X - v.X, b.Y - v.Y, b.Width, b.Height, 0x0010);
    }

    static void Pace(bool slow) { int ms = slow ? 1000 : 250; if (look.Interval != ms) look.Interval = ms; }
    // Four times a second, once a second while nobody touches the PC: still attached? still the screen's size? can anyone see it?
    static void Look()
    {
        if (building) return; if (!Wallpaper.On) { photo = false; if (form != null) Drop(); return; }   // your own wallpaper stays in sight
        if (form != null && !IsWindow(hwnd)) Drop();                 // Explorer restarted and took the window with it
        if (form == null) { if (retry++ % (2 << Math.Min(failures, 5)) == 0) Build(); return; }
        var root = Native.FindWindow("Progman", null);
        var icons = root == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
        var size = Scr.Px.Size;   // of the screen G-Notch is on
        if (icons != IntPtr.Zero && FindWindowEx(root, IntPtr.Zero, "WorkerW", null) == IntPtr.Zero) { Layer(root); Attach(hwnd); }   // a new Windows wallpaper rebuilds the layers
        if (form.Size != size || at != Scr.Px || (icons != IntPtr.Zero && Native.GetWindow(icons, 2) != hwnd)) { Attach(hwnd); if (view != null) view.Bounds = new Rectangle(Point.Empty, size); }   // 2 = the window right below
        bool rest = Covered() || OnBatteryRest();
        if (view == null) { if (!rest) Build(); return; }            // napping
        if (rest != paused) Rest(rest);
        else if (rest && DateTime.Now - restAt > TimeSpan.FromSeconds(NapAfter)) Nap();
    }
    // The page keeps its last picture on screen but stops all work, and the engine gives back what memory it can.
    static async void Rest(bool rest)
    {
        paused = rest; restAt = DateTime.Now;
        try
        {
            view.CoreWebView2.MemoryUsageTargetLevel = rest ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            await view.CoreWebView2.ExecuteScriptAsync("window.germuRest && germuRest(" + (rest ? "true" : "false") + ")");
        }
        catch (Exception e) { App.Log("desk: " + e.Message); }
    }
    static bool OnBatteryRest()
    {
        if (Settings.Bool("desk.keep", true)) return false;
        return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline || Osd.Saver;
    }

    internal static void Bench(Action<string, int, Action> time) { time("desktop covered", 500, () => Covered()); }
    // True when windows hide the whole desktop: one maximized window, or several side by side.
    static bool Covered()
    {
        var rects = new List<Rectangle>(); var cls = new StringBuilder(64);
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;   // another virtual desktop, a sleeping store app
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if ((ex & 0x20) != 0 || ((ex & 0x80000) != 0 && !Native.IsZoomed(h))) return true;   // see-through overlays (the notch, dock, game overlays)
            cls.Clear(); Native.GetClassName(h, cls, 64); string n = cls.ToString();
            if (n == "Progman" || n == "WorkerW") return true;
            Native.RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) return true;   // the frame without its shadow
            r = Scr.Ours(r); rects.Add(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
            return true;
        }, IntPtr.Zero);
        return Hides(Scr.Area, rects);
    }
    internal static bool Hides(Rectangle area, List<Rectangle> rects)
    {
        var left = new List<Rectangle> { area };
        foreach (var r in rects)
        {
            var next = new List<Rectangle>();
            foreach (var a in left)
            {
                var x = Rectangle.Intersect(a, r);
                if (x.Width <= 0 || x.Height <= 0) { next.Add(a); continue; }
                next.Add(Rectangle.FromLTRB(a.Left, a.Top, a.Right, x.Top)); next.Add(Rectangle.FromLTRB(a.Left, x.Bottom, a.Right, a.Bottom));
                next.Add(Rectangle.FromLTRB(a.Left, x.Top, x.Left, x.Bottom)); next.Add(Rectangle.FromLTRB(x.Right, x.Top, a.Right, x.Bottom));
            }
            next.RemoveAll(a => a.Width <= 0 || a.Height <= 0); left = next;
        }
        double open = 0; foreach (var a in left) open += (double)a.Width * a.Height;
        return open < area.Width * (double)area.Height * 0.02;   // slivers between windows don't count
    }
}

static class Ram
{
    [StructLayout(LayoutKind.Sequential)]
    struct Counters { public uint cb, Faults; public UIntPtr PeakWs, Ws, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile, PrivateUsage, PrivateWs; public ulong SharedCommit; }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")] static extern bool GetProcessMemoryInfo(IntPtr h, ref Counters c, uint size);
    [DllImport("kernel32.dll", EntryPoint = "K32EmptyWorkingSet")] static extern bool EmptyWorkingSet(IntPtr h);

    // MB in Task Manager's Memory column
    public static double Private(int id)
    {
        IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return 0;
        try { var c = new Counters(); c.cb = (uint)Marshal.SizeOf(typeof(Counters)); return GetProcessMemoryInfo(h, ref c, c.cb) ? c.PrivateWs.ToUInt64() / 1048576.0 : 0; }
        finally { CloseHandle(h); }
    }
    public static void HandBack(int id)
    {
        IntPtr h = OpenProcess(0x1100, false, id); if (h == IntPtr.Zero) return;
        try { EmptyWorkingSet(h); } finally { CloseHandle(h); }
    }
}
