using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using WF = System.Windows.Forms;

static class App
{
    static readonly string LogFile = Path.Combine(Wallpaper.Root, "germu.log");
    static readonly string DockOff = Path.Combine(Wallpaper.Root, "dock.off");
    public const string FullName = "Germu Notch", Name = "G-Notch", Version = "v1.15";   // raise the version with every update, and add it to CHANGELOG.md
    public static Dispatcher UI;
    static WF.NotifyIcon tray;
    static DockBar dock;
    static Window panel;

    // --zoomtest <window> <left> <top> <right> <bottom>: the dock's minimize animation into that rectangle, then restore out of it
    // GermuNotch.exe --nettest <file> (as administrator): a download of a known size, and what the network page would say about it
    static int NetTest(string file)
    {
        NetApps.Start(); Thread.Sleep(1500); const int size = 20000000; var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "curl.exe"), "-s -o NUL https://speed.cloudflare.com/__down?bytes=" + size) { UseShellExecute = false, CreateNoWindow = true });
        int id = p.Id; p.WaitForExit(40000); Thread.Sleep(2500); var now = NetApps.Now(); long n; now.TryGetValue(id, out n);
        File.WriteAllText(file, "failed " + NetApps.Failed + ", curl exit " + p.ExitCode + "\r\nasked " + size + ", counted " + n + "\r\n" + string.Join("\r\n", now.OrderByDescending(x => x.Value).Take(8).Select(x => { string w = "?"; try { using (var q = Process.GetProcessById(x.Key)) w = q.ProcessName; } catch (Exception) { } return w + " " + x.Value; })));
        NetApps.Stop(); return 0;
    }
    static int ZoomTest(string[] a)
    {
        var w = new IntPtr(long.Parse(a[1]));
        var r = new Zoom.RECT { Left = int.Parse(a[2]), Top = int.Parse(a[3]), Right = int.Parse(a[4]), Bottom = int.Parse(a[5]) };
        var app = new Application();
        Action<int, Action> after = (ms, f) => { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); f(); }; t.Start(); };
        app.Startup += (s, e) =>
        {
            Zoom.Minimize(w, r);
            after(1500, () => Zoom.Restore(w, r, () => { Native.ShowWindow(w, Native.SW_RESTORE); Native.SetForegroundWindow(w); }));
            after(3500, app.Shutdown);
        };
        return app.Run();
    }

    // --bench: opens the notch and plays the full-screen effects by itself, and writes how smooth each was
    static void Show_(string what)
    {
        if (what.StartsWith("sky ")) Sky.Try = int.Parse(what.Substring(4)); else if (what.StartsWith("drive ")) Drives.Came(what.Substring(6)); else if (what == "evening") Recap.Look(DateTime.Today.AddHours(21.1)); else if (what == "recap") Open(new RecapPanel()); else if (what == "workspaces") Open(new WorkspacePanel()); else if (what.StartsWith("save ")) Log("saved " + Workspaces.Save(what.Substring(5))); else if (what.StartsWith("load ")) Workspaces.Open(what.Substring(5)); else if (what.StartsWith("search ")) { var sp = new SearchPanel(); Open(sp); sp.Try(what.Substring(7)); } else if (what == "mirror") Open(new MirrorPanel()); else if (what == "prompter") Open(new PrompterPanel()); else if (what.StartsWith("words ")) Prompter.Begin(what.Substring(6)); else if (what == "tools") Open(new ToolsPanel()); else if (what == "apps") Open(new BgApps());
        else if (what.StartsWith("lang ")) TypingLanguage.Show(Convert.ToInt64(what.Substring(5), 16)); else if (what.StartsWith("gear ")) Gear.Low(new Earbuds.Device { Name = "Test mouse", Battery = int.Parse(what.Substring(5)) }); else if (what.StartsWith("script ")) Log("script " + ScriptShow.Heard(ScriptShow.Parse(what.Substring(7).Split('|')))); else if (what.StartsWith("corner ")) Corners.Do(what.Substring(7), 0);
        else if (what.StartsWith("alt ") || what.StartsWith("altsize ")) AltDrag.Try(what.Split(' '), what[3] != ' '); else if (what.StartsWith("key ")) { int kn = int.Parse(what.Substring(4)); if (!MyKeys.Heard(99 + kn)) Log("no shortcut " + kn); } else if (what == "close") { var dp = panel as DropPanel; if (dp != null && dp.IsLoaded) dp.Leave(); } else if (what == "updates") UpdateWindow.Open(); else if (what == "days") Open(new DaysPanel("")); else if (what == "morning") { Settings.Set("days.last", "", "air.last", ""); BigDays.Again(); BigDays.Look(DateTime.Today.AddHours(9)); Air.Look(DateTime.Today.AddHours(9)); } else if (what.StartsWith("air ")) { var au = what.Split(' '); Air.Pretend(double.Parse(au[1]), double.Parse(au[2])); } else if (what.StartsWith("word ")) Open(new WordPanel(what.Substring(5))); else if (what == "cards") Open(new CardsPanel()); else if (what == "quiz") Open(new QuizPanel(Cards.Round(), false)); else if (what == "offer") Cards.Offer();
        else if (what == "sources" && notch != null) notch.TrySources(); else if (what == "swap" && notch != null) notch.TrySwap(); else if (what == "shake") Shake.Try(); else if (what.StartsWith("desktop ")) { var d = what.Split(' ').Skip(1).Select(int.Parse).ToArray(); Desktops.Show(DeskCards.Try(d.Length > 2 ? d[2] - 1 : d[0] > 1 ? d[0] - 2 : 1, d[0] - 1, d[1])); }   // desktop <to> <of> [from]
        else if (what == "sound stop") Sounds.Stop(); else if (what.StartsWith("sound ")) Sounds.Play(what.Substring(6)); else if (what == "treat") Treats.Pretend(); else if (what.StartsWith("break ")) notch.Break(what.Substring(6)); else if (what == "week") { Diary.Demo = null; Open(new WeekPanel()); } else if (what == "week demo" || what == "week card") { Diary.Demo = Week.Sample(DateTime.Today); if (what == "week card") Week.Card(DateTime.Now, true); else Open(new WeekPanel()); } else if (what.StartsWith("bond ")) { Bond.Pretend = Math.Max(0, Math.Min(10, int.Parse(what.Substring(5)))); if (Bond.Pretend > 1) notch.Celebrate(Bond.Pretend); } else if (what == "focus") Open(new FocusPanel()); else if (what == "widgets") ShowWidgets();
        else if (what == "claude") Open(new ClaudePanel()); else if (what.StartsWith("awake ")) Awake.Set(double.Parse(what.Substring(6))); else if (what == "awakemenu") Awake.Menu(); else if (what == "notch") ShowNotch(); else if (what == "settings") ShowConfig(); else if (what.StartsWith("set ")) { var kv = what.Substring(4).Split('='); Settings.Set(kv[0], kv[1]); PaintDock(); } else if (what.StartsWith("recent ")) JumpList.Trace(what.Substring(7)); else if (what.StartsWith("unread ") && dock != null) dock.Fake(what.Substring(7)); else if (what.StartsWith("eject ")) Drives.Eject(what.Substring(6), "TESTSTICK"); else if (what.StartsWith("empty")) Bin.Empty(what.Length > 6 ? what.Substring(6) : null); else if (what.StartsWith("take ")) { Log("bin before " + Bin.Count); Bin.Changed += () => Log("bin after " + Bin.Count); Bin.Take(new[] { what.Substring(5) }); }
    }
    static async void Bench()
    {
        await Task.Delay(8000); int n = 0; var last = TimeSpan.Zero; double worst = 0;
        EventHandler count = (s, e) => { var t = ((System.Windows.Media.RenderingEventArgs)e).RenderingTime; if (t == last) return; if (last != TimeSpan.Zero) worst = Math.Max(worst, (t - last).TotalMilliseconds); last = t; n++; };
        System.Windows.Media.CompositionTarget.Rendering += count; var me = Process.GetCurrentProcess();
        Func<string, Action, int, Task> run = async (name, go, ms) =>
        {
            n = 0; worst = 0; last = TimeSpan.Zero; me.Refresh(); double c = me.TotalProcessorTime.TotalMilliseconds; var w = Stopwatch.StartNew(); go(); await Task.Delay(ms); me.Refresh();
            Log("bench: " + name + " " + (n * 1000.0 / w.ElapsedMilliseconds).ToString("0") + " frames a second, longest gap " + worst.ToString("0") + " ms, cpu " + ((me.TotalProcessorTime.TotalMilliseconds - c) / w.ElapsedMilliseconds * 100).ToString("0") + "% of one core, " + (me.PrivateMemorySize64 >> 20) + " MB");
        };
        for (int i = 0; i < 2; i++) { await run("notch opens", () => notch.Bench(true), 900); await run("notch closes", () => notch.Bench(false), 900); }
        foreach (var f in PhoneFx.Names) { await run(f, () => PhoneFx.Play(null, f), 2500); while (PhoneFx.Busy) await Task.Delay(50); if (PhoneShow.Names.Contains(f)) Log("bench: " + PhoneShow.Said); await Task.Delay(400); }
        System.Windows.Media.CompositionTarget.Rendering -= count; Log("bench: done");
    }
    static bool tracing; internal static bool Tracing { get { return tracing; } } internal static void Stamp(string what) { if (tracing) Log("trace: " + what + " " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0")); }
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--show")) return ScriptShow.Send(args);   // a script says how far it is: goes to the running app, and that is all this start does
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;   // built without a target framework, .NET would only offer TLS 1.0, which GitHub and others refuse
        if (args.Contains("--selftest")) return SelfTest.Run();
        if (args.Length == 2 && args[0] == "--remove-files") { Remove.Files(args[1], 0).WaitForExit(); return 0; }   // for testing on a copy
        int old; if (args.Length == 3 && args[0] == "--install" && int.TryParse(args[1], out old))   // this is the new version, still in its download folder
        {
            int r = Update.Finish(Wallpaper.Root, args[2], old); Process.Start(new ProcessStartInfo(Path.Combine(args[2], "GermuNotch.exe"), "--quiet") { UseShellExecute = true, WorkingDirectory = args[2] }); return r;
        }
        if (args.Length == 2 && args[0] == "--render") return RenderPanels(args[1]);
        if (args.Length == 2 && args[0] == "--nettest") return NetTest(args[1]);
        if (args.Length == 6 && args[0] == "--zoomtest") return ZoomTest(args);
        tracing = args.Contains("--trace"); Stamp("main"); Native.FullSpeed();
        // Windows remembers which code the last start needed and compiles it ahead on the other cores
        System.Runtime.ProfileOptimization.SetProfileRoot(Settings.DataDir); System.Runtime.ProfileOptimization.StartProfile("startup.profile");
        bool created;
        using (var mutex = new Mutex(true, "GermuNotch.SingleInstance", out created))
        {
            if (!created)
            {
                // already running (opened again from a pin, the Start menu or the exe): ask that copy to show its configure window.
                // This launch was started by the user, so it may hand the right to come to the front to the running copy.
                AllowSetForegroundWindow(-1);
                try { EventWaitHandle.OpenExisting(ShowSignal).Set(); } catch (Exception) { }
                return 0;
            }
            RegisterApplicationRestart("--quiet", 4 | 8);   // Windows starts Germu again if it crashes (after it ran for a minute), not after an update or restart: the sign-in task does that
            Stamp("before wpf"); var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            UI = app.Dispatcher;
            app.DispatcherUnhandledException += (s, e) => { Log("ui error: " + e.Exception); e.Handled = true; };
            app.Startup += (s, e) => Start(args.Contains("--startup"), args.Contains("--quiet"));
            app.Exit += (s, e) => { Fps.Stop(); NetApps.Stop(); Tiler.Stop(); Notify.DndOffNow(); if (dock != null) dock.Close(); if (tray != null) tray.Dispose(); };
            // Drawn by the processor: the graphics driver alone takes 60 to 100 MB in here, and the notch opens just as smoothly without it (--bench measures it).
            // shortcut: a full-screen effect needs most of one core this way, so bigger screens keep the graphics card
            var screen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            Stamp("wpf made"); if (!args.Contains("--gpu") && screen.Width * screen.Height <= 2560 * 1600) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; app.Run();
        }
        return 0;
    }

    // The notch goes on screen first; everything else follows in steps with a gap for drawing between them, so the
    // notch never waits for icons, colours, the desktop page or the dock. --quiet: no configure window (restart after an update).
    static void Start(bool signIn, bool quiet)
    {
        Stamp("wpf started"); Glide.Start(); Stamp("glide"); notch = new Notch(); Stamp("notch made");
        notch.ContentRendered += (s, e) => Log("notch on screen " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0") + " ms after launch");
        notch.Show(); Private.Start();
        // --trace: writes how long each step held the notch up
        bool trace = tracing; int nr = 0; Stamp("notch shown");
        Action<Action> then = step => { int k = ++nr; UI.BeginInvoke(DispatcherPriority.Background, trace ? () => { var w = Stopwatch.StartNew(); step(); Log("trace: step " + k + " " + step.Method.DeclaringType.Name + "." + step.Method.Name + " " + w.ElapsedMilliseconds + " ms, done " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0")); } : step); };
        Directory.CreateDirectory(Wallpaper.Live);
        string cur = Wallpaper.Current();
        then(BuildTray);
        then(() => { if (!File.Exists(DockOff) && Settings.Enabled) SetDock(true); });
        then(() => { Media.Start(UI); });
        then(Today.Start);
        then(Routines.Start);
        then(Services.Start);
        then(ClockDrag.Start);
        then(Notify.Start);
        then(Downloads.Start);
        then(Gear.Start);
        then(Beat.Start);   // before Scene, which writes its address for the page
        then(Scene.Start);
        then(() => Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(Wallpaper.Root));   // once for the whole program, before Desk and PhoneShow
        then(PhoneFx.Watch); then(Phone.Start);
        then(Liked.Start); then(ClaudeCode.Start); then(Tiler.Start);
        then(Desk.Start);
        then(DeskWidgets.Start);
        then(ScreenTime.Start); then(Recap.Start); then(Sounds.Start); then(AutoStandby.Start); then(ScriptShow.Start); then(Corners.Start); then(AutoDark.Start); then(Shake.Start); then(Desktops.Start);
        if (Environment.GetCommandLineArgs().Contains("--bench")) then(Bench);
        if (Tracing) then(() => { string ask = Path.Combine(Path.GetTempPath(), "germu-open.txt"); var look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; look.Tick += (s, e) => { if (!File.Exists(ask)) return; string w = File.ReadAllText(ask).Trim(); File.Delete(ask); Show_(w); }; look.Start(); });   // for tests: opens a panel by name
        then(() => Task.Delay(5000).ContinueWith(x => System.Runtime.ProfileOptimization.StartProfile(null)));   // saves it now: Windows only does so when the app closes, and a sign-out ends it before that
        then(() => Task.Delay(8000).ContinueWith(x => { try { Update.Clear(); } catch (Exception) { } }));   // an update's leftovers, once its installer has closed
        if (cur != null) Task.Run(() => Theme.FromWallpaper(cur, false));
        if (!signIn && !quiet) then(ShowConfig);   // opened by hand (not the sign-in autostart): show the configure window
        // New wallpaper at every sign-in (after a restart or shutdown) or when none is set yet.
        if (signIn || cur == null) NextWallpaper(); else then(() => Wallpaper.SetLockScreen(cur));
    }

    // makes real files in a folder of its own under Temp and reads them back
    internal static void TestFiles(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "germu-test-" + Process.GetCurrentProcess().Id); Directory.CreateDirectory(dir);
        try
        {
            var v = new System.Windows.Media.DrawingVisual(); using (var c = v.RenderOpen()) { c.DrawRectangle(System.Windows.Media.Brushes.White, null, new Rect(0, 0, 2400, 1200)); c.DrawText(new System.Windows.Media.FormattedText("Hello from the notch", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new System.Windows.Media.Typeface("Segoe UI"), 120, System.Windows.Media.Brushes.Black), new System.Windows.Point(200, 400)); }
            var r = new System.Windows.Media.Imaging.RenderTargetBitmap(2400, 1200, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); r.Render(v); r.Freeze(); string png = Path.Combine(dir, "a.png"); using (var f = File.Create(png)) { var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r)); e.Save(f); }
            Func<string, int> wide = p => { using (var f = File.OpenRead(p)) return System.Windows.Media.Imaging.BitmapDecoder.Create(f, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0].PixelWidth; };
            string small = ShelfWork.Picture(png, "jpg", 1920, 80), again = ShelfWork.Picture(png, "jpg", 0, 92), zip = ShelfWork.Zip(new[] { png, small, again }); int inside; using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) inside = z.Entries.Count;
            check("shelf: smaller, converted and zipped, original kept", wide(small) == 1920 && wide(again) == 2400 && wide(png) == 2400 && inside == 3 && ShelfWork.Free(png, "a", "png") != png);
            bool ci = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";   // that machine can lack Windows' text reader and video encoder: a failure there is only noted
            bool read; try { read = Task.Run(() => ReadText.From(r)).Result.ToLowerInvariant().Contains("hello from the notch"); } catch (Exception e) { read = e.GetBaseException().Message.StartsWith("Windows has no text reader"); } check("read text: finds the words in a picture" + (ci && !read ? " (not on this machine)" : ""), read || ci);
            string gif = Path.Combine(dir, "a.gif"); using (var f = File.Create(gif)) { for (int i = 0; i < 3; i++) Recorder.AddFrame(f, new System.Windows.Media.Imaging.TransformedBitmap(r, new System.Windows.Media.ScaleTransform(.1 , .1)), 10, i == 0); f.WriteByte(0x3B); }
            using (var f = File.OpenRead(gif)) { var g = System.Windows.Media.Imaging.BitmapDecoder.Create(f, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); check("GIF: every picture is in it", g.Frames.Count == 3 && g.Frames[2].PixelWidth == 240); }
            string mp4 = Path.Combine(dir, "a.mp4"); bool made; try { var sw = Stopwatch.StartNew(); Task.Run(() => Recorder.Video(new System.Drawing.Rectangle(0, 0, 640, 360), mp4, () => sw.Elapsed.TotalSeconds > 1.2)).Wait(20000); made = new FileInfo(mp4).Length > 2000; if (made) made = new FileInfo(ShelfWork.Video(mp4)).Length > 1000; } catch (Exception e) { Log("test video: " + e.GetBaseException().Message); made = false; } check("recording: a video is made, and can be made smaller" + (ci && !made ? " (not on this machine)" : ""), made || ci);
        }
        catch (Exception e) { check("files: " + e.GetBaseException().Message, false); }
        finally { Directory.Delete(dir, true); }
    }

    static void BuildTray()
    {
        Theme.Changed += () => { if (tray != null) { var old = tray.Icon; tray.Icon = Theme.MakeIcon(Drawing(Theme.Accent)); if (old != null) old.Dispose(); } };
        tray = new WF.NotifyIcon { Text = FullName, Icon = Theme.MakeIcon(Drawing(Theme.Accent)), Visible = true };
        var menu = new WF.ContextMenuStrip();
        menu.Items.Add("Next wallpaper", null, (s, e) => NextWallpaper());
        menu.Items.Add("Control Center", null, (s, e) => ShowControlCenter());
        menu.Items.Add("Widgets", null, (s, e) => ShowWidgets());
        menu.Items.Add("Tasks and notes", null, (s, e) => Open(new TodayPanel()));
        menu.Items.Add("Focus timer", null, (s, e) => Open(new FocusPanel()));
        menu.Items.Add("Clipboard history", null, (s, e) => Open(new ClipboardPanel()));
        menu.Items.Add("Shelf", null, (s, e) => Open(new ShelfPanel()));
        menu.Items.Add("Tools", null, (s, e) => Open(new ToolsPanel()));
        menu.Items.Add("Standby", null, (s, e) => new Standby().Show());
        menu.Items.Add("Edit desktop layout", null, (s, e) => LayoutEditor.Toggle());
        menu.Items.Add("Settings", null, (s, e) => ShowConfig());
        var dockItem = new WF.ToolStripMenuItem("Dock") { Checked = !File.Exists(DockOff), CheckOnClick = true };
        dockItem.CheckedChanged += (s, e) => SetDock(dockItem.Checked);
        menu.Items.Add(dockItem);
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Quit " + FullName, null, (s, e) => Application.Current.Shutdown());
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) ShowControlCenter(); };

        var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal);
        ThreadPool.RegisterWaitForSingleObject(show, (s, timedOut) => UI.BeginInvoke(new Action(ShowConfig)), null, -1, false);
    }

    public static Task NextWallpaper()
    {
        return Task.Run(() => Wallpaper.Next()).ContinueWith(t => { if (t.Exception != null) Log("wallpaper: " + t.Exception.InnerException); });
    }

    // Master switch: off hides the notch and dock and gives the taskbar, volume keys and shortcuts back to Windows.
    // Germu keeps running in the tray so it can be switched on again.
    public static void SetEnabled(bool on)
    {
        Settings.Set("germu.enabled", on);
        if (on) { if (!File.Exists(DockOff)) SetDock(true); }
        else if (dock != null) dock.SetActive(false);
    }

    public static Zoom.RECT? DockIcon() { return DockOn ? dock.IconOf(Process.GetCurrentProcess().MainModule.FileName) : null; }   // where G-Notch's own icon is, or null when there is none
    // the screen without the dock, in pixels
    public static System.Drawing.Rectangle Free
    {
        get
        {
            var a = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea; if (!DockOn) return a; int d = (int)Math.Ceiling(dock.Depth * System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth), sd = Settings.DockSide;
            return sd == 1 ? System.Drawing.Rectangle.FromLTRB(a.Left + d, a.Top, a.Right, a.Bottom) : sd == 2 ? System.Drawing.Rectangle.FromLTRB(a.Left, a.Top, a.Right - d, a.Bottom) : System.Drawing.Rectangle.FromLTRB(a.Left, a.Top, a.Right, a.Bottom - d);
        }
    }
    // to a window; a minimized one grows back out of its dock icon
    public static void Bring(IntPtr w) { var icon = DockOn && Native.IsIconic(w) ? dock.IconFor(w) : null; if (icon != null) Zoom.Restore(w, icon.Value, () => DockBar.Bring(w)); else DockBar.Bring(w); }
    public static bool DockOn { get { return dock != null && dock.Active; } }
    public static void SetDock(bool on)
    {
        if (on) { if (dock == null) { dock = new DockBar(); dock.Show(); } else dock.SetActive(true); if (File.Exists(DockOff)) File.Delete(DockOff); }
        else { if (dock != null) dock.SetActive(false); File.WriteAllText(DockOff, ""); }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int RegisterApplicationRestart(string args, int flags);
    const string ShowSignal = "GermuNotch.Show";
    static Notch notch;
    public static void ShowNotes() { if (notch != null) notch.OpenNotes(); }
    public static void AboveAll() { foreach (Window w in new Window[] { dock, notch }) if (w != null) DockBar.Above(w); }
    public static void ShowNotch() { if (notch != null) notch.Open(); }
    public static void ShowConfig() { ConfigWindow.ShowOrFocus(); }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

    public static void ShowControlCenter() { Open(new ControlCenter()); }
    public static void ShowWidgets() { Open(new Widgets()); }
    public static void PaintDock() { if (DockOn) dock.PaintBar(); }
    public static void RebuildDock() { if (dock != null) dock.Apply(); }
    public static void Open(Window w) { Open(w, true); }
    public static void Open(Window w, bool toggle)
    {
        if (panel != null && panel.IsLoaded && panel.GetType() == w.GetType() && Equals(panel.Tag, w.Tag)) { if (toggle) { var dp = panel as DropPanel; if (dp != null) dp.Leave(); else panel.Close(); } return; }   // second click toggles it shut; hovering again keeps it
        if (toggle && DropPanel.LastClosed == w.GetType() && DateTime.Now - DropPanel.LastClosedAt < TimeSpan.FromMilliseconds(400)) return;   // that click just closed it
        if (panel != null && panel.IsLoaded) panel.Close();
        panel = w; w.Show();
    }

    // GermuNotch.exe --render <folder> : draws the panels to PNGs (visual check without opening them on screen).
    static int RenderPanels(string dir)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        UI = app.Dispatcher;
        app.Startup += (s, e) =>
        {
            string cur = Wallpaper.Current(); if (cur != null) Theme.FromWallpaper(cur, false);
            Media.Start(UI); Weather.RefreshIfOld();
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            t.Tick += (a, b) =>
            {
                t.Stop(); if (File.Exists(Path.Combine(dir, "only-new")) || File.Exists(Path.Combine(dir, "only-care"))) { NewOnes(dir); app.Shutdown(); return; } if (File.Exists(Path.Combine(dir, "only-styles"))) { Notch.Pictures(dir, (w, d, f) => Snap(w, d, f)); DockBar.Pictures(dir, (w, d, f) => Snap(w, d, f)); app.Shutdown(); return; }
                ConfigWindow.Pictures(dir, (w, d, f) => Snap(w, d, f)); if (File.Exists(Path.Combine(dir, "only-settings"))) { app.Shutdown(); return; }
                Snap(new ControlCenter(), 376, Path.Combine(dir, "control-center.png")); Snap(ControlCenter.InEditMode(), 376, Path.Combine(dir, "control-center-edit.png"));
                Snap(new Widgets(), 760, Path.Combine(dir, "widgets.png"));
                Snap(new Notch(), 540, Path.Combine(dir, "notch.png")); Notch.Pictures(dir, (w, d, f) => Snap(w, d, f));
                Snap(new TodayPanel(), 420, Path.Combine(dir, "today.png"));
                Snap(new FocusPanel(), 360, Path.Combine(dir, "focus.png"));
                Snap(new ToolsPanel(), 570, Path.Combine(dir, "tools.png"));
                Snap(new MixerPanel(), 400, Path.Combine(dir, "mixer.png")); Snap(new ScreenTimePanel(), 400, Path.Combine(dir, "screentime.png"));
                Snap(new ClipboardPanel(), 380, Path.Combine(dir, "clipboard.png"));
                Snap(new ShelfPanel(), 400, Path.Combine(dir, "shelf.png"));
                NewOnes(dir);
                Snap(new StartPanel(500, 900, false, 1), 460, Path.Combine(dir, "start.png"));
                try { Snap(new LayoutEditor(), SystemParameters.PrimaryScreenWidth, Path.Combine(dir, "layout-editor.png")); } catch (Exception ex) { Log("render layout editor: " + ex); }
                var shows = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6 };   // every phone effect at six moments
                foreach (var n in PhoneFx.Names.Except(PhoneShow.Names)) foreach (double at in new[] { .1, .25, .42, .58, .74, .88 }) shows.Children.Add(new System.Windows.Controls.Border { Background = System.Windows.Media.Brushes.SteelBlue, Margin = new Thickness(2), Child = new PhoneFx { Name_ = n, P = at, T = at * 2600, Width = 250, Height = 141 } });
                Snap(new Window { Content = shows }, 6 * 254, Path.Combine(dir, "effects.png"));
                // every dog in every mood: idle, look left, look right, blink, happy, sleep, charge
                var sheet = new System.Windows.Controls.WrapPanel { Background = System.Windows.Media.Brushes.Black };
                foreach (var act in Mascot.DayActs.Concat(Mascot.NightActs))   // the acts: day set, then night set
                    sheet.Children.Add(new System.Windows.Controls.Image { Source = Mascot.Get(act.Item1, act.Item2, 0), Width = 80, Height = 66, Margin = new Thickness(4) });
                foreach (var st in new[] { "A", "C", "K" })
                    foreach (var md in new[] { Mood.Happy, Mood.Sleep, Mood.Charge })
                        sheet.Children.Add(new System.Windows.Controls.Image { Source = Mascot.Get(st, md, 0), Width = 80, Height = 66, Margin = new Thickness(4) });
                Snap(new Window { Content = sheet }, 9 * 88, Path.Combine(dir, "mascots.png"));
                app.Shutdown();
            };
            t.Start();
        };
        app.Run();
        return 0;
    }

    static void NewOnes(string dir)
    {
        CarePictures.Make(dir, (w, d, f) => Snap(w, d, f)); Action care = () => { Bond.Pretend = 5; Notch.CarePictures_(dir, (w, d, f) => Snap(w, d, f)); Bond.Pretend = 0; }; if (File.Exists(Path.Combine(dir, "only-care"))) { care(); return; }
        MyKeys.Pictures(dir, (w, d, f) => Snap(w, d, f));
        DockBar.MarkPictures(dir, (w, d, f) => Snap(w, d, f));
        foreach (int pg in new[] { 0, 1, 2, 3 }) { var bg = new BgApps(); bg.Turn(pg); for (int k = 0; k < 6; k++) { Thread.Sleep(120); bg.Refresh(); } Snap(bg, 420, Path.Combine(dir, "bgapps-" + pg + ".png")); }
        Snap(new TrayPop(BgApps.Read(), 300, 300), 400, Path.Combine(dir, "tray.png")); Snap(new FolderPop(Path.Combine(Wallpaper.Root, "thumbs"), 300, 300), 416, Path.Combine(dir, "folder.png"));
        Snap(new DaysPanel(""), 400, Path.Combine(dir, "days.png")); Snap(new WordPanel(Words.Parse(HelpersTest.Word)), 440, Path.Combine(dir, "word.png")); Snap(new CardsPanel(), 440, Path.Combine(dir, "cards.png")); Snap(new QuizPanel(Cards.Round(), false), 420, Path.Combine(dir, "quiz.png")); Snap(new QuizPanel(Cards.Round(), true), 420, Path.Combine(dir, "quiz-open.png")); Snap(new QuizPanel(new List<Cards.Card>(), false), 420, Path.Combine(dir, "quiz-end.png"));
        Air.Pretend(168, 8.6); Snap(new Widgets(), 760, Path.Combine(dir, "widgets.png")); Snap(new FocusPanel(), 360, Path.Combine(dir, "focus.png")); Snap(new TodayPanel(), 420, Path.Combine(dir, "today.png"));
        foreach (var q in new[] { "exam on 14 march", "days until 25 december", "define serendipity", "rain", "quiz" }) { var o = new SearchPanel(); o.Try(q); Snap(o, 736, Path.Combine(dir, "ask-" + q.Split(' ')[0] + ".png")); }
        Snap(new RecapPanel(), 400, Path.Combine(dir, "recap.png")); Snap(new WorkspacePanel(), 400, Path.Combine(dir, "workspaces.png")); foreach (var q in new[] { "tea 5 min", "20% of 850", "dark", "5 km in miles", "volume 30" }) { var o = new SearchPanel(); o.Try(q); Snap(o, 736, Path.Combine(dir, "order-" + q.Split(' ')[0].TrimEnd('%') + ".png")); }
        { string ex = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), np = Path.Combine(Environment.SystemDirectory, "notepad.exe"), cm = Path.Combine(Environment.SystemDirectory, "cmd.exe"); Snap(new GroupPop("Work", new[] { ex, np, cm }, 300, 300), 308, Path.Combine(dir, "group.png")); }
        Snap(new MirrorPanel(), 460, Path.Combine(dir, "mirror.png")); Snap(new Prompter("Good morning everyone. Today I want to show you what we changed since last week, and why the new version starts so much faster than the old one."), 560, Path.Combine(dir, "words.png")); Snap(new PrompterPanel(), 480, Path.Combine(dir, "prompter.png")); Snap(new ToolsPanel(), 570, Path.Combine(dir, "tools.png")); Snap(new LayoutPick(), 0, Path.Combine(dir, "layouts.png"));
        Func<string, string, string, Dictionary<string, object>> say = (id, ev, ask) => new Dictionary<string, object> { { "session_id", id }, { "hook_event_name", ev }, { "cwd", "C:\\Projects\\" + id }, { "prompt", ask }, { "transcript_path", "" } };
        ClaudeCode.Heard(say("website", "UserPromptSubmit", "Add a dark theme to the settings page")); ClaudeCode.Heard(say("api", "UserPromptSubmit", "Fix the failing login test")); ClaudeCode.Heard(say("api", "Notification", "")); ClaudeCode.Heard(say("notes", "UserPromptSubmit", "Write the changelog")); ClaudeCode.Heard(say("notes", "Stop", "")); Snap(new ClaudePanel(), 400, Path.Combine(dir, "claude.png"));
        Snap(new ColourPanel(null), 330, Path.Combine(dir, "colour.png")); var sp = new SearchPanel(); sp.Try("s"); Snap(sp, 736, Path.Combine(dir, "search.png")); foreach (int z in new[] { 0, 2 }) Snap(new StartPanel(500, 900, true, z), 700, Path.Combine(dir, "drawer" + z + ".png"));
        foreach (var kind in new[] { "world", "prayer" }) Snap(new DeskWidget(new DeskWidgets.Spec { Kind = kind }), 270, Path.Combine(dir, "w-" + kind + ".png"));
        foreach (bool dark in new[] { false, true }) { Skin.Force = dark; Snap(new UpdateWindow(), 420, Path.Combine(dir, "settings-" + (dark ? "dark" : "light") + "-update.png"), 472); } Skin.Force = null;
        if (Media.App.Length == 0) Media.App = "Spotify.exe"; Snap(Sources.Menu(), 250, Path.Combine(dir, "sources.png")); Snap(CoverSwap.Film(), 4 * 212, Path.Combine(dir, "film-covers.png")); Snap(DeskCards.Film(), 620, Path.Combine(dir, "film-desktops.png")); Snap(ShakeTray.Film(), 5 * 380, Path.Combine(dir, "film-shake.png")); Notch.DeskPicture(dir, (w, d, f) => Snap(w, d, f));
        // last: these closed notches still hear about settings
        Notch.KeyPictures(dir, (w, d, f) => Snap(w, d, f)); foreach (var q in new[] { "Backup|60|42 of 70 files", "Build|25|", "Upload|90|" }) { var w = q.Split('|'); ScriptShow.Heard(ScriptShow.Parse(new[] { "--show", w[0], "--progress", w[1], "--text", w[2] })); Notch.Closed_(dir, "scripts" + ScriptShow.Now.Count, (a, b, c) => Snap(a, b, c)); } ScriptShow.Now.Clear(); care();
    }
    internal static System.Windows.Media.Color Color_(int c) { return System.Windows.Media.Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static void Snap(Window w, double width, string file, double height = 0)
    {
        var el = (FrameworkElement)w.Content; w.Content = null; el.Width = width; if (height > 0) el.Height = height - 32;
        var host = new System.Windows.Controls.Border { Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x6A, 0x8C, 0xB0)), Child = el, Padding = new Thickness(20) };
        host.Measure(new System.Windows.Size(width + 40 + el.Margin.Left + el.Margin.Right, double.PositiveInfinity)); host.Arrange(new System.Windows.Rect(host.DesiredSize)); host.UpdateLayout();
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(host.ActualWidth * 1.25), (int)(host.ActualHeight * 1.25), 120, 120, System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(host);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using (var f = File.Create(file)) enc.Save(f);
    }

    static Color Drawing(System.Windows.Media.Color c) { return Color.FromArgb(c.R, c.G, c.B); }

    static readonly object logLock = new object();
    public static void Log(string s)
    {
        lock (logLock)
        {
            try
            {
                if (File.Exists(LogFile) && new FileInfo(LogFile).Length > 512 * 1024) File.Delete(LogFile);
                File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine);
            }
            catch (IOException) { }
        }
    }
}

// GermuNotch.exe --selftest : checks colour extraction and icon writing without touching the desktop.
static class SelfTest
{
    static Process StartChild()   // while a server runs, and leaves it closed
    {
        var web = new Http(System.Net.IPAddress.Loopback, 47699, "test", (q, a) => Http.Res.No(404));
        try { return Process.Start(new ProcessStartInfo("ping.exe", "-n 20 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); } finally { web.Stop(); }
    }
    public static int Run()
    {
        string dir = Path.Combine(Path.GetTempPath(), "germu-selftest"); Directory.CreateDirectory(dir);
        int fails = 0;
        Func<Color, string> img = c => { string p = Path.Combine(dir, c.ToArgb().ToString("X") + ".png"); using (var b = new Bitmap(200, 120)) { using (var g = Graphics.FromImage(b)) g.Clear(c); b.Save(p); } return p; };
        var report = new System.Text.StringBuilder();
        Action<string, bool> check = (name, ok) => { report.AppendLine((ok ? "PASS " : "FAIL ") + name); if (!ok) fails++; };

        var red = Theme.Dominant(img(Color.FromArgb(200, 30, 40)));
        check("red wallpaper -> red accent", red.R > 150 && red.G < 90 && red.B < 90);
        var wsp = DeskWidgets.Parse(DeskWidgets.Format(new DeskWidgets.Spec { Kind = "web", X = 12.5, Y = 300, S = 1.4, Arg = "https://example.com/a" }));
        check("widgets: saved line reads back", wsp != null && wsp.Kind == "web" && wsp.X == 12.5 && wsp.Y == 300 && wsp.Arg == "https://example.com/a"
            && wsp.S == 1.4 && DeskWidgets.Parse("clock\t1\t2").S == 1 && DeskWidgets.Parse("nonsense\t1\t2") == null && DeskWidgets.Parse("clock\tx\t2") == null);
        check("commons: only big WebM uploads are used",
            Scene.Pick("https://upload.wikimedia.org/a.webm", "video/webm", 5000000, 1920) && !Scene.Pick("https://upload.wikimedia.org/a.webm", "video/webm", 5000000, 640) && !Scene.Pick("https://upload.wikimedia.org/a.webm", "video/webm", 5000000, 3840)
            && !Scene.Pick("https://evil.example/a.webm", "video/webm", 5000000, 1920) && !Scene.Pick("https://upload.wikimedia.org/a.ogv", "video/ogg", 5000000, 1920)
            && !Scene.Pick("https://upload.wikimedia.org/a.webm", "video/webm", 500L * 1024 * 1024, 1920));
        var green = Theme.Dominant(img(Color.FromArgb(60, 160, 70)));
        check("green wallpaper -> green accent", green.G > 150 && green.R < 120 && green.B < 120);
        var grey = Theme.Dominant(img(Color.FromArgb(128, 128, 128)));
        check("grey wallpaper -> fallback blue", grey == Color.FromArgb(0x4A, 0x9F, 0xE8));

        string ico = Path.Combine(dir, "t.ico"); Theme.SaveIco(ico, Color.Orange);
        using (var icon = new Icon(ico, 48, 48)) check("icon file loads at 48px", icon.Width == 48);
        using (var b = Theme.DrawIcon(96, Color.Lime)) check("icon dot uses accent", b.GetPixel(68, 48).G > 200 && b.GetPixel(68, 48).R < 60);

        check("weather code 0 = Clear", Weather.Describe(0) == "Clear" && Weather.Describe(63) == "Rain" && Weather.Describe(95) == "Thunderstorm");
        var noon = new DateTime(2026, 1, 1, 12, 0, 0);
        var r1 = Today.Parse("Call mom 18:30", noon);
        check("task time today", r1.Text == "Call mom" && r1.At == new DateTime(2026, 1, 1, 18, 30, 0));
        var r2 = Today.Parse("Standup at 9.15", noon);
        check("past time -> tomorrow", r2.Text == "Standup" && r2.At == new DateTime(2026, 1, 2, 9, 15, 0));
        var r3 = Today.Parse("Buy milk", noon);
        check("task without time", r3.Text == "Buy milk" && !r3.At.HasValue);
        check("25:00 is not a time", !Today.Parse("Score 25:00", noon).At.HasValue);
        var lrc = Lyrics.Parse("[00:01.50]one\n[00:04.00]two\n[01:00.00]three");
        check("lyrics parse", lrc.Count == 3 && lrc[1].Item1 == TimeSpan.FromSeconds(4) && lrc[2].Item2 == "three");
        FocusTimer.Left = TimeSpan.FromSeconds(65); FocusTimer.Mode = FocusTimer.Kind.Timer;
        check("timer label", FocusTimer.Label() == "1:05");
        FocusTimer.Left = TimeSpan.Zero;
        // 6x6 icon: solid red 2x2 centre with a half-transparent white ring around it
        var ic = new byte[6 * 6 * 4];
        Action<int, int, byte, byte, byte, byte> put = (x, y, b, gg, r, a) => { int i = (y * 6 + x) * 4; ic[i] = b; ic[i + 1] = gg; ic[i + 2] = r; ic[i + 3] = a; };
        for (int y = 1; y <= 4; y++) for (int x = 1; x <= 4; x++) put(x, y, 128, 128, 128, 128);
        for (int y = 2; y <= 3; y++) for (int x = 2; x <= 3; x++) put(x, y, 0, 0, 200, 255);
        var dark = new byte[ic.Length]; for (int i = 0; i < dark.Length; i += 4) { dark[i + 3] = 128; dark[i + 2] = 20; }   // dark red half-transparent: must stay
        ShellIcon.Defringe(ic, 6, 6, 24);
        int ring = (1 * 6 + 2) * 4;
        check("icon halo takes icon colour", ic[ring + 2] == 100 && ic[ring] == 0 && ic[ring + 3] == 128);
        var speck = new byte[6 * 6 * 4]; speck[0] = speck[1] = speck[2] = speck[3] = 30;   // faint white pixel, nothing solid within 2 px
        ShellIcon.Defringe(speck, 6, 6, 24);
        check("stray halo speck removed", speck[3] == 0);
        check("solid centre untouched", ic[(2 * 6 + 2) * 4 + 2] == 200);
        var dark2 = (byte[])dark.Clone(); ShellIcon.Defringe(dark2, 6, 6, 24);
        check("dark edges kept", dark2[2] == 20 && dark2[3] == 128);
        Func<string, bool> any = p => true;
        var pick = RecentApps.Pick(new[] { "c.exe", "a.exe", "pin.exe", "d.exe", "e.exe" }, new[] { "e.exe", "z.exe" }, new[] { "pin.exe" }, 2, any);
        check("recent: newest first, pins skipped", pick.Count >= 2 && pick[0] == "c.exe" && pick[1] == "a.exe");
        check("recent: open apps never dropped", pick.Contains("e.exe") && pick.Contains("z.exe") && !pick.Contains("d.exe") && pick[pick.Count - 1] == "z.exe");
        check("recent: deleted apps skipped", RecentApps.Pick(new[] { "gone.exe", "a.exe" }, new string[0], new string[0], 5, p => p != "gone.exe").SequenceEqual(new[] { "a.exe" }));

        bool allDogs = true;
        foreach (var st in Mascot.Styles)
            foreach (Mood md in Enum.GetValues(typeof(Mood)))
                for (int lk = -2; lk <= 2; lk++)
                    try { var d = Mascot.Get(st, md, lk); if (d == null || d.Width < 79 || d.Height < 65) allDogs = false; } catch (Exception) { allDogs = false; }
        check("mascot: 12 looks x 5 moods draw on the same 80x66 frame", allDogs);
        var cb = DeskLayout.ClockRect(0.5, 0.205, 1, 1920, 1080); var cb2 = DeskLayout.ClockRect(0.5, 0.205, 2, 1920, 1080);
        check("clock grab area covers the digits and grows with its size", cb2.Contains(960, 600) && cb2.Width > cb.Width * 1.9 && cb.Contains(960, 300) && cb.Contains(960, 160) && !cb.Contains(960, 600) && !cb.Contains(300, 300));
        check("desktop pieces: the music template wins over the lyrics' wide box", Array.IndexOf(DeskLayout.Pieces, "music") < Array.IndexOf(DeskLayout.Pieces, "lyric"));
        var tone = new double[2048]; for (int i = 0; i < tone.Length; i++) tone[i] = 0.5 * Math.Sin(2 * Math.PI * 60 * i / 48000);
        var lv = Beat.Levels(tone, 48000); var lv0 = Beat.Levels(new double[2048], 48000);
        check("beat: a 60 Hz bass tone lights the bass bands only, silence lights none", Array.IndexOf(lv, lv.Max()) <= 3 && lv.Max() > 70 && lv.Skip(10).Max() < 25 && lv0.Max() == 0);
        check("dock: open apps keep their place, a new one joins at the end, a closed one leaves", string.Join(",", DockBar.Steady(new List<string> { "a", "b", "c" }, new List<string> { "d", "C", "a" })) == "a,c,d");
        double hh, ss, vv; Theme.ToHsv(Color.FromArgb(0x0A, 0x84, 0xFF), out hh, out ss, out vv); var back = Theme.FromHsv(hh, ss, vv);
        check("colour wheel: a colour comes back the same", Math.Abs(back.R - 0x0A) < 2 && Math.Abs(back.G - 0x84) < 2 && Math.Abs(back.B - 0xFF) < 2);
        ColourWheel.At(1, 0, out hh, out ss); double h2, s2; ColourWheel.At(0, 0, out h2, out s2);
        check("colour wheel: red on the right edge, white in the middle", hh == 0 && ss == 1 && s2 == 0);
        check("memory: this program's use can be read", Ram.Private(System.Diagnostics.Process.GetCurrentProcess().Id) > 1);
        var meter = new Beat.Meter(); var bar = new double[4]; double least = 1, most = 0;
        for (int i = 0; i < 400; i++)   // a kick drum every half second over a steady tune
        {
            var v = new int[Beat.Bands]; for (int b = 0; b < v.Length; b++) v[b] = b < 5 ? 40 + (int)(45 * Math.Exp(-(i % 20) / 4.0)) : 50;
            meter.Hear(v, 0.025); if (i % 2 == 1) { meter.Take(bar); if (i > 200) { least = Math.Min(least, bar[0]); most = Math.Max(most, bar[0]); } }
        }
        check("notch bars: the bass bar jumps on each kick and falls between them, a steady note stays low", most > 0.9 && least < 0.2 && bar[2] < 0.2);
        check("surface brightness: normal keeps the colour, lighter/darker move toward white/black, transparency kept",
            Notch.Bright(0x8C0B0B0F, 1) == 0x8C0B0B0F && Notch.Bright(0xFF000000, 1.4) == 0xFF666666 && Notch.Bright(0xFFFFFFFF, 0.6) == 0xFF999999 && (Notch.Bright(0x8C808080, 0.5) >> 24) == 0x8C);
        var scr = new System.Drawing.Rectangle(0, 0, 1920, 1080); Func<int, int, int, int, System.Drawing.Rectangle> box = (x, y, w, h) => new System.Drawing.Rectangle(x, y, w, h);
        check("desktop page: rests behind one big window or two side by side, not behind a smaller one", Desk.Hides(scr, new List<System.Drawing.Rectangle> { box(-8, -8, 1936, 1096) })
            && Desk.Hides(scr, new List<System.Drawing.Rectangle> { box(0, 0, 960, 1080), box(960, 0, 960, 1080) }) && !Desk.Hides(scr, new List<System.Drawing.Rectangle> { box(100, 100, 1700, 900), box(300, 0, 500, 500) }) && !Desk.Hides(scr, new List<System.Drawing.Rectangle>()));
        var za = new Zoom.RECT { Left = 0, Top = 100, Right = 800, Bottom = 700 }; var zb = new Zoom.RECT { Left = 10, Top = 300, Right = 60, Bottom = 350 };
        var zh = Zoom.Lerp(za, zb, 0.5);
        check("dock zoom: the picture moves from the window to the icon", Zoom.Lerp(za, zb, 0).Right == 800 && Zoom.Lerp(za, zb, 1).Left == 10 && zh.Left == 5 && zh.Top == 200 && zh.Right == 430);
        var wa = new System.Drawing.Rectangle(48, 0, 1872, 1080); var pl = Tiler.Layouts.Select(l => l.Select(r => Tiler.Place(r, wa)).ToArray()).ToArray();
        check("arrange: places stay on the screen and never overlap", pl.All(l => l.All(r => wa.Contains(r) && r.Width > 300) && l.All(r => l.Count(o => o.IntersectsWith(r)) == 1)));
        var ot = Tiler.Outer(new Native.RECT { Left = 100, Top = 50, Right = 516, Bottom = 358 }, new Native.RECT { Left = 108, Top = 50, Right = 508, Bottom = 350 }, new System.Drawing.Rectangle(10, 20, 600, 400));
        check("arrange: the invisible edge of a window is left out", ot.Left == 2 && ot.Top == 20 && ot.Right == 618 && ot.Bottom == 428);
        string cs = "{\"theme\":\"dark\",\"n\":[1,2.5,true,null],\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"echo \\\"a & b\\\" \\u00e9\"}]}]}}", ck = "0123456789abcdef0123", c1 = ClaudeCode.Merge(cs, ck), c2 = ClaudeCode.Merge(c1, ck), c3 = ClaudeCode.Merge(c2, null);
        Func<string, string> flat = x => { var j = new System.Web.Script.Serialization.JavaScriptSerializer(); return j.Serialize(j.DeserializeObject(x)); };
        check("claude: hooks go in once and come out again, the rest stays", c1.Contains("a & b") && c1.Length == c2.Length && c1.Contains(ck) && flat(c3) == flat(cs) && ClaudeCode.Merge(cs, null) == null && flat(ClaudeCode.Merge(ClaudeCode.Merge("{}", ck), null)) == "{}");
        bool bad = false; try { ClaudeCode.Merge("{ // mine\n }", ck); } catch (Exception) { bad = true; } check("claude: a file it can't read is left alone", bad);
        check("keep awake: time left", Awake.Says(TimeSpan.FromMinutes(29.2)) == "30m" && Awake.Says(TimeSpan.FromMinutes(60)) == "1h" && Awake.Says(TimeSpan.FromMinutes(90)) == "1h 30m" && Drives.Size(3L << 30) == "3 GB");
        check("background apps: processor % is of all cores, capped at 100", Math.Abs(BgApps.CpuPercent(TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)) - 50.0 / Environment.ProcessorCount) < 0.01
            && BgApps.CpuPercent(TimeSpan.FromSeconds(99), TimeSpan.FromSeconds(1)) == 100 && BgApps.CpuPercent(TimeSpan.Zero, TimeSpan.Zero) == 0);
        { var m = new BgApps.App_(); m.Procs.Add(new BgApps.Proc { Id = 5, Created = 1, Io = 3 << 20, Cpu = TimeSpan.FromSeconds(3), Mem = 7 }); m.Procs.Add(new BgApps.Proc { Id = 6, Created = 9, Io = 1L << 40, Mem = 1 });   // 6: a new program that got an old one's number
          BgApps.Measure(new List<BgApps.App_> { m }, new Dictionary<int, BgApps.Proc> { { 5, new BgApps.Proc { Id = 5, Created = 1, Io = 1 << 20, Cpu = TimeSpan.FromSeconds(2) } }, { 6, new BgApps.Proc { Id = 6, Created = 2 } } }, new Dictionary<int, long> { { 5, 3000 } }, new Dictionary<int, long> { { 5, 1000 } }, 2);
          check("background apps: processor, memory, disk and network per second", m.Mem == 8 && m.Disk == 1 << 20 && m.Net == 1000 && Math.Abs(m.Cpu - 50.0 / Environment.ProcessorCount) < .01 && BgApps.Says(2, m.Disk) == "1.0 MB/s" && BgApps.Says(3, -1) == "\u2013"); }
        Func<int, int, string, string, long, BgApps.Proc> pr = (id, par, nm, folder, born) => new BgApps.Proc { Id = id, Parent = par, Session = 1, Name = nm, Path = folder + "\\" + nm, Created = born, Mem = 1 };
        var ea = new BgApps.App_ { Exe = "EADesktop.exe", Path = @"C:\EA\EADesktop.exe" }; var st2 = new BgApps.App_ { Exe = "steam.exe", Path = @"C:\Steam\steam.exe" };
        BgApps.Group(new List<BgApps.Proc> { pr(1, 0, "EADesktop.exe", @"C:\EA", 1), pr(2, 99, "EACefSubProcess.exe", @"C:\EA", 2), pr(3, 1, "helper.exe", @"C:\Other", 3), pr(4, 3, "deep.exe", @"C:\Other", 4),
            pr(5, 1, "steam.exe", @"C:\Steam", 5), pr(6, 1, "chrome.exe", @"C:\Chrome", 6), pr(7, 6, "chrome2.exe", @"C:\Chrome", 7), pr(8, 1, "old.exe", @"C:\Old", 0) }, new List<BgApps.App_> { ea, st2 }, new HashSet<int> { 6 });
        check("background apps: helpers counted with their app, other apps and windows are not", string.Join(",", ea.Procs.Select(p => p.Id)) == "1,2,3,4" && string.Join(",", st2.Procs.Select(p => p.Id)) == "5");
        var ev = Meetings.ParseIcs("BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nSUMMARY:Stand\r\n up\\, daily\r\nDTSTART:20261221T093000Z\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nSUMMARY:Lunch\r\nDTSTART;TZID=Asia/Kolkata:20261221T130000\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nSUMMARY:Holiday\r\nDTSTART;VALUE=DATE:20261225\r\nEND:VEVENT\r\nEND:VCALENDAR");
        check("calendar file: timed events read, folded lines joined, all-day skipped", ev.Count == 2 && ev[0].Title == "Standup, daily"
            && ev[0].Start == new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc).ToLocalTime() && ev[1].Title == "Lunch" && ev[1].Start == new DateTime(2026, 12, 21, 13, 0, 0));
        bool budsOk = true; try { Earbuds.Read(); } catch (Exception) { budsOk = false; }
        check("headphones: Bluetooth devices read without error", budsOk);
        var lc = Lyrics.Clean("Rick Astley - Never Gonna Give You Up (Official Video) [4K Remaster]", "Rick Astley");
        var lc2 = Lyrics.Clean("Blinding Lights", "The Weeknd - Topic");
        check("lyrics: video titles cleaned", lc.Item1 == "Never Gonna Give You Up" && lc.Item2 == "Rick Astley" && lc2.Item1 == "Blinding Lights" && lc2.Item2 == "The Weeknd");
        var n1 = Notify.Split("Discord", "x", new[] { "Friend", "hi there", "second" }); var n2 = Notify.Split("Power & Battery", "", new[] { "Energy saver is on" });
        check("notifications: title and message split", n1.Title == "Friend" && n1.Body == "hi there  second" && n2.Title == "Power & Battery" && n2.Body == "Energy saver is on");
        check("start menu groups", AppCatalog.GroupOf("Claude") == "AI" && AppCatalog.GroupOf("Microsoft Teams") == "Internet" && AppCatalog.GroupOf("EA") == "Games"
            && AppCatalog.GroupOf("Visual Studio Code") == "Developer" && AppCatalog.GroupOf("Steam") == "Games" && AppCatalog.GroupOf("Zzz Thing") == "Other");
        check("app ids: Store keys count as existing", AppId.Exists(AppId.Key("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App")) && !AppId.Exists(@"C:\nope\gone.exe") && !AppId.Exists(@"C:\Program Files\WindowsApps\x\a.exe"));
        var rt = new Routines.Item { Text = "Stretch", At = 540, Every = 90, Until = 1080, Days = 31 }; var mon = new DateTime(2026, 12, 21); var day = new Routines.Item { Text = "Read", At = 1290 };
        check("reminders: every 90 minutes from 9:00, weekdays only, never twice", Routines.Due(rt, mon.AddHours(8), mon.AddHours(9)) && !Routines.Due(rt, mon.AddHours(9), mon.AddMinutes(629)) && Routines.Due(rt, mon.AddMinutes(629), mon.AddMinutes(630))
            && !Routines.Due(rt, mon.AddHours(8), mon.AddHours(8.9)) && !Routines.Due(rt, mon.AddHours(18.1), mon.AddHours(23)) && !Routines.Due(rt, mon.AddDays(5), mon.AddDays(5).AddHours(10)));
        check("reminders: once a day at its time, after sleep only once", Routines.Due(day, mon.AddHours(20), mon.AddMinutes(1290)) && !Routines.Due(day, mon.AddMinutes(1290), mon.AddHours(23)) && Routines.Due(day, mon.AddHours(1), mon.AddHours(23)));
        var rb = Routines.Parse(Routines.Format(rt)); check("reminders: a saved one reads back, times are understood", rb != null && rb.Text == "Stretch" && rb.Every == 90 && rb.Days == 31 && Routines.Parse("x\ty") == null && Routines.Minutes("9:30") == 570 && Routines.Minutes("24:00") == -1 && Routines.Minutes("7") == 420);
        check("phone: file names stay in the folder, only ordinary types get in", Phone.CleanName("..\\..\\a/b.JPG") == "_.._a_b.jpg" && Phone.CleanName("virus.exe") == null && Phone.CleanName("a.jpg.exe") == null && Phone.CleanName("con.txt") == "Phone con.txt" && Phone.CleanName("") == null && Phone.CleanName("x.png:evil") == null);
        var ip = System.Net.IPAddress.Parse("192.168.1.20"); var ms = System.Net.IPAddress.Parse("255.255.255.0");
        check("phone: only the same network is let in", Phone.SameNetwork(System.Net.IPAddress.Parse("192.168.1.77"), ip, ms) && !Phone.SameNetwork(System.Net.IPAddress.Parse("192.168.2.77"), ip, ms) && !Phone.SameNetwork(System.Net.IPAddress.IPv6Loopback, ip, ms));
        var rq = Http.Read(new MemoryStream(System.Text.Encoding.ASCII.GetBytes("POST /k/up?name=a%20b.jpg&left=2 HTTP/1.1\r\nContent-Length: 5\r\n\r\nhello")));
        check("web server: a request is read, a broken one refused", rq != null && rq.Path == "/k/up" && rq.Q("name") == "a b.jpg" && rq.Q("left") == "2" && rq.Text() == "hello" && Http.Read(new MemoryStream(new byte[] { 65, 10 })) == null && Http.Same("abc", "abc") && !Http.Same("abd", "abc") && !Http.Same(null, "abc"));
        var qrm = Qr.Make("http://192.168.100.200:47616/0123456789abcdef0123/"); File.WriteAllLines(Path.Combine(Path.GetTempPath(), "germu-qr.txt"), Enumerable.Range(0, 33).Select(y => new string(Enumerable.Range(0, 33).Select(x => qrm[y, x] ? '1' : '0').ToArray())));
        check("phone code: the three corner marks and the fixed dot are there", qrm[0, 0] && qrm[3, 3] && !qrm[1, 1] && qrm[0, 32] && qrm[32, 0] && qrm[25, 8] && !qrm[7, 7]);
        check("liked mark: only an extension may report, and only for the song that plays", Liked.Allowed("chrome-extension://abc") && !Liked.Allowed("https://evil.example") && !Liked.Allowed(null) && Liked.SameSong("Harbour", "harbour ") && Liked.SameSong("Tokyo  - Night", "Tokyo - Night") && !Liked.SameSong("", "x") && !Liked.SameSong("One", "Two"));
        double px = 172, pv = 0, top = 0; for (int i = 0; i < 90; i++) { Notch.Step(ref px, ref pv, 420, 1 / 60.0); top = Math.Max(top, px); }
        check("notch spring: overshoots a little, then settles", top > 422 && top < 450 && Math.Abs(px - 420) < 0.5);
        check("codes: found in messages", Notify.CodeIn("Your verification code is 482913. Do not share it.") == "482913" && Notify.CodeIn("G-551204 is your Google code") == "551204" && Notify.CodeIn("Use OTP 123-456 to pay Rs 5000") == "123456");
        check("codes: not in other messages", Notify.CodeIn("Rs 5000 was paid at 18:30 on 21-12-2026") == null && Notify.CodeIn("Code review at 14:30") == null && Notify.CodeIn("Call me on 9876543210 about the code") == null && Notify.CodeIn("") == null);
        var log8 = Update.Section("# C\n\n## 2026-12-21\n\n### v1.10\n\n#### Added\n- **Notch:** new `thing`.\n- plain\n\n### v1.9\n- old", "v1.10");
        check("update: this version's notes and date", log8.Date == "2026-12-21" && log8.News.Count == 2 && log8.News[0][0] == "Notch" && log8.News[0][1] == "New thing." && log8.News[1][0] == "" && Update.Section("", "v1").News.Count == 0);
        check("update: versions in order", Update.Code("v1.10") > Update.Code("v1.9") && Update.Code("v2.0") > Update.Code("v1.99") && Update.Code("1.x") == 0 && Update.Code(App.Version) > 0);
        bool free = false; using (var child = StartChild()) try { new Http(System.Net.IPAddress.Loopback, 47699, "test", (q, a) => Http.Res.No(404)).Stop(); free = true; } catch (System.Net.Sockets.SocketException) { } finally { child.Kill(); }
        check("web server: a program G-Notch starts doesn't keep its port", free);
        string rel = "{\"tag_name\":\"v9.1\",\"body\":\"- **A:** b\",\"published_at\":\"2027-01-02T10:00:00Z\",\"assets\":[{\"name\":\"x.zip\",\"size\":5,\"digest\":\"sha256:ab\",\"browser_download_url\":\"https://evil.example/x.zip\"},{\"name\":\"G-Notch.zip\",\"size\":7,\"digest\":\"sha256:cd\",\"browser_download_url\":\"https://github.com/Strelizia-007/G-Notch/releases/download/v9.1/G-Notch.zip\"}]}";
        var got = Update.Read(rel); check("update: only this project's own file", got.Version == "v9.1" && got.Size == 7 && got.Sha == "cd" && got.Url.EndsWith("G-Notch.zip") && got.News.Count == 1);
        string up = Path.Combine(dir, "up"); if (Directory.Exists(up)) Directory.Delete(up, true); string fresh = Path.Combine(up, "update", "new"), home = Path.Combine(up, "home"); Directory.CreateDirectory(Path.Combine(fresh, "phone")); Directory.CreateDirectory(Path.Combine(fresh, "data")); Directory.CreateDirectory(Path.Combine(home, "data"));
        File.WriteAllText(Path.Combine(fresh, "a.txt"), "new"); File.WriteAllText(Path.Combine(fresh, "phone", "b.txt"), "new"); File.WriteAllText(Path.Combine(fresh, "data", "settings.txt"), "new"); File.WriteAllText(Path.Combine(home, "a.txt"), "old"); File.WriteAllText(Path.Combine(home, "data", "settings.txt"), "mine");
        int moved8 = Update.Finish(fresh, home, 0); check("update: files in place, your settings untouched", moved8 == 0 && File.ReadAllText(Path.Combine(home, "a.txt")) == "new" && File.Exists(Path.Combine(home, "phone", "b.txt")) && File.ReadAllText(Path.Combine(home, "data", "settings.txt")) == "mine");
        File.WriteAllText(Path.Combine(home, "a.txt"), "old"); Directory.CreateDirectory(Path.Combine(home, "z.txt")); File.WriteAllText(Path.Combine(fresh, "z.txt"), "new");   // a folder is in the way of the last file
        moved8 = Update.Finish(fresh, home, 0); check("update: all or nothing", moved8 == 1 && File.ReadAllText(Path.Combine(home, "a.txt")) == "old");
        check("network speed in words", NetSpeed.Says(2048) == "2 KB/s" && NetSpeed.Says(1572864) == "1.5 MB/s");
        var st8 = new Dictionary<string, Dictionary<string, int>>(); ScreenTime.Add(st8, "d", "a", 5); ScreenTime.Add(st8, "d", "a", 5); check("screen time adds up", st8["d"]["a"] == 10 && ScreenTime.Says(3900) == "1 h 5 min" && ScreenTime.Says(59) == "0 min");
        { double l, r; var x = DockBar.Push(new[] { 1, 1.5, 2, 1.5, 1.0 }, new double[] { 25, 75, 125, 175, 225 }, 50, 30, 125, out l, out r); check("dock lens: the icon under the cursor stays, the others make room", Math.Abs(x[2]) < .01 && x[1] < x[2] && x[3] > x[2] && Math.Abs(x[1] + x[3]) < .01 && Math.Abs(l + r - 60) < .01 && x[0] < x[1] + .01); }
        try { foreach (var s in Notch.Styles) { Notch.Force = s; check("settings: every page opens in " + s, ConfigWindow.TryAll() > 8); } } catch (Exception e) { check("settings: every page opens (" + Notch.Style + "): " + e.Message + " " + e.StackTrace.Split('\n')[Math.Min(3, e.StackTrace.Split('\n').Length - 1)].Trim(), false); } Notch.Force = null;
        bool want; Func<string, string> ans = q => Units.Answer(q, out want) ?? "none";
        // against published timetables (aladhan.com): Mecca by Umm al-Qura, London by the Muslim World League with the later Asr
        Func<double[], string, bool> near = (t, says) => says.Split(' ').Select((x, k) => Math.Abs(TimeSpan.Parse(x).TotalHours - t[k]) < .026).All(x => x); var winter = new DateTime(2026, 12, 22);
        check("prayer times: Mecca and London, and none where the sun stays up", near(Prayer.Times(winter, 21.42, 39.83, 3, 1, false), "05:33 06:54 12:19 15:23 17:44 19:14") && near(Prayer.Times(winter, 51.5, -.12, 0, 0, true), "06:00 08:04 11:59 14:08 15:54 17:52") && double.IsNaN(Prayer.Times(new DateTime(2026, 6, 21), 69.65, 18.96, 2, 0, false)[0]) && Prayer.Clock(double.NaN) == "\u2013");
        { var c = App.Color_(0xBA6633); check("colour: codes and contrast", ColourPanel.Code(c, 0) == "#BA6633" && ColourPanel.Code(c, 1) == "rgb(186, 102, 51)" && ColourPanel.Code(c, 2) == "hsl(23, 57%, 46%)" && ColourPanel.Code(c, 3) == "cmyk(0%, 45%, 73%, 27%)" && Math.Abs(ColourPanel.Contrast(c, System.Windows.Media.Colors.White) - 4.2) < .06);
          var cam = new byte[64 * 48 * 4]; for (int n = 0; n < cam.Length; n += 4) { cam[n] = 51; cam[n + 1] = 102; cam[n + 2] = 186; } check("camera colour: the middle of the picture", Eye.Middle(cam, 64, 48) == c); }
        bool opens; try { var win = new UpdateWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = 0, ShowInTaskbar = false, ShowActivated = false }; win.Show(); win.Arrive(); win.UpdateLayout(); opens = win.ActualWidth > 400 && win.ActualHeight < 480; win.Close(); } catch (Exception e) { opens = false; report.AppendLine("  " + e.Message); }
        check("update window: opens, and is about square", opens);
        check("standby by itself", AutoStandby.Due(5, 301, false) && !AutoStandby.Due(5, 299, false) && !AutoStandby.Due(0, 9999, false) && !AutoStandby.Due(5, 400, true));
        check("dock: dropped files become arguments", DockBar.Args(new[] { @"C:\a b.txt", @"C:\" }) == "\"C:\\a b.txt\" \"C:\\\\\"");
        check("music server: only web addresses", global::Notch.Server("http://192.168.1.5:4533") != null && global::Notch.Server("file:///c:/x.exe") == null && global::Notch.Server("calc.exe") == null);
        check("convert: units", ans("5 km in miles") == "3.107 mi" && ans("72 f") == "22.222 \u00B0C" && ans("1,000 g to kg") == "1 kg" && ans("6 ft") == "1.829 m" && ans("10 in in cm") == "25.4 cm" && ans("5 km in kg") == "none" && ans("hello") == "none" && ans("") == "none" && Units.Whole());
        { var keep = Units.Rates; string was = Units.Day; bool read = Units.Parse("<Cube time='2026-12-21'><Cube currency='USD' rate='1.25'/><Cube currency='INR' rate='100'/><Cube currency='GBP' rate='0.8'/><Cube currency='JPY' rate='160'/><Cube currency='CHF' rate='0.95'/>"); check("convert: money", read && ans("100 usd in inr") == "8,000.00 INR" && ans("\u20AC10 usd") == "12.50 USD" && ans("$ 5 gbp") == "3.20 GBP" && !Units.Parse("<html>")); Units.Rates = keep; Units.Day = was; }
        check("translate: long text goes in pieces, nothing is lost", string.Concat(ReadText.Pieces(new string('a', 900) + " b " + string.Concat(Enumerable.Repeat("word \u0D05\u0D06 ", 200)), 450)).Replace(" ", "").Length == 901 + 200 * 6 && ReadText.Pieces(string.Concat(Enumerable.Repeat("word \u0D05\u0D06 ", 200)), 450).All(x => System.Text.Encoding.UTF8.GetByteCount(x) <= 450));
        check("players: short names", Media.Short("Spotify.exe") == "Spotify" && Media.Short("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify") == "SpotifyMusic" && Media.Short("MSEdge") == "MSEdge");
        App.TestFiles(check); MyKeys.Test(check);
        {
            string page = File.ReadAllText(Path.Combine(Wallpaper.Live, "index.html")); bool whole = StageMenu.All.All(p => p.Looks.Length == p.Says.Length && p.Looks.Skip(1).All(l => page.Contains("." + (p.Id == "st.list" ? "pl" : p.Id == "st.clock" ? "sck" : p.Id == "st.words" ? "say" : p.Id == "st.cover" ? "cov" : "bar") + "[data-look=" + l + "]")));
            int built = 0; foreach (var p in StageMenu.All.Concat(new StageMenu.Piece[] { null })) { StageMenu.For(p, 300, 300).Close(); built++; } StageMenu.AddWidget(300, 300).Close(); check("Stage's right-click menu: every piece opens, every style is on the page", whole && built == 6);
        }
        {
            Func<int, int, System.Drawing.Rectangle, bool, byte[]> pic = (w, h, at, clear) => { using (var b = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) using (var g = System.Drawing.Graphics.FromImage(b)) using (var m = new MemoryStream()) { g.Clear(clear ? System.Drawing.Color.Transparent : System.Drawing.Color.Black); g.FillRectangle(System.Drawing.Brushes.Orange, at); if (clear) g.FillRectangle(System.Drawing.Brushes.Green, 40, 250, 90, 30); b.Save(m, System.Drawing.Imaging.ImageFormat.Png); return m.ToArray(); } };
            Func<byte[], string, string> size = (d, app) => { using (var b = new System.Drawing.Bitmap(new MemoryStream(Media.Clean(d, app)))) return b.Width + "x" + b.Height; };
            check("covers: bars and Spotify's card come off, whole covers stay", size(pic(480, 360, new System.Drawing.Rectangle(0, 45, 480, 270), false), "Chrome") == "480x270" && size(pic(480, 270, new System.Drawing.Rectangle(105, 0, 260, 270), false), "MSEdge").EndsWith("x270") && size(pic(300, 300, new System.Drawing.Rectangle(33, 0, 234, 234), true), "Spotify.exe") == "234x234" && size(pic(150, 150, new System.Drawing.Rectangle(0, 0, 150, 150), false), "Chrome") == "150x150" && size(pic(150, 150, new System.Drawing.Rectangle(70, 70, 10, 10), false), "Chrome") == "150x150");
        }
        { Func<string, double> sum = q => { double r; return Orders.Sum(q, out r) ? Math.Round(r, 6) : double.NaN; }; Func<string, double> min = q => { double m; return Orders.Minutes(q, out m) ? m : -1; };
          check("command bar: sums, percentages and brackets", sum("2+3*4") == 14 && sum("(2+3) x 4") == 20 && sum("20% of 850") == 170 && sum("850 + 20%") == 1020 && sum("1,250 - 10%") == 1125 && sum("2^3^2") == 512 && sum("-3 + 5") == 2 && sum("10/4=") == 2.5);
          check("command bar: other words are no sum", new[] { "", "850", "9 30", "call mom", "10/0", "2+", "(2+3", "1.2.3+4", "c++" }.All(q => double.IsNaN(sum(q))));
          check("command bar: timers", min("tea 5 min") == 5 && min("timer 10") == 10 && min("90 sec") == 1.5 && min("1.5 h timer") == 90 && min("5 m") == -1 && min("volume 30") == -1 && min("chrome") == -1 && min("0 min") == -1); }
        { var ws = new[] { "junk", "# Study", "C:\\a.exe\t\t1\t-8\t0\t1920\t1040", "explorer\tD:\\x y\t0\t1\t2\t3\t4", "broken\tline", "# Empty" }; var all = Workspaces.Parse(ws); check("workspaces: read and written the same", all.Count == 2 && all[0].Item2.Count == 2 && all[0].Item2[0].At.Left == -8 && all[0].Item2[1].Folder == "D:\\x y" && Workspaces.Format(all).SequenceEqual(ws.Where((x, i) => i != 0 && i != 4))); }
        { var g = DockBar.ReadGroups("Work|a.exe|b.exe||bad||Play|c.exe|d.exe"); check("dock groups: read and written the same", g.Count == 2 && DockBar.WriteGroups(g) == "Work|a.exe|b.exe||Play|c.exe|d.exe");
          g = DockBar.Join(g, "c.exe", null, "Work"); check("dock groups: an app moves over, and a group of one goes", g.Count == 1 && g[0].Apps.Count == 3); g = DockBar.Join(g, "x.exe", "y.exe", null); check("dock groups: two apps make a new one", g.Count == 2 && g[1].Name == "Group" && g[1].Apps.SequenceEqual(new[] { "y.exe", "x.exe" }) && DockBar.Join(g, "x.exe", "x.exe", null).Count == 2); }
        { string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), sys = Environment.GetFolderPath(Environment.SpecialFolder.System); check("recent files: an app without an id goes by its path", JumpList.PathId(pf + @"\VLC\vlc.exe") == @"{6D809377-6AF0-444B-8957-A3773F02200E}\VLC\vlc.exe" && JumpList.PathId(sys + @"\cmd.exe") == @"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\cmd.exe" && JumpList.PathId(@"D:\x\a.exe") == @"D:\x\a.exe"); }
        check("recent files: network files are not looked at, names are short", JumpList.Far(@"\\nas\a.txt") && !JumpList.Far(Path.GetTempPath()) && JumpList.Label(@"C:\a\b.txt") == "b.txt" && JumpList.Label(@"D:\") == @"D:\");
        check("dock numbers: a notification finds its app by id or name", DockBar.Sent("Chrome", "Google Chrome", new[] { "chrome" }) && DockBar.Sent("x", "Discord", new string[0], null, "Discord") && !DockBar.Sent("", "", new[] { "" }, "") && !DockBar.Sent("a", "Word", new[] { "b" }, "WordPad") && DockBar.Number(9) == "9" && DockBar.Number(10) == "9+");
        check("dock: End task is never for Explorer or G-Notch", !DockBar.MayEnd(@"C:\Windows\explorer.exe") && !DockBar.MayEnd(Process.GetCurrentProcess().MainModule.FileName) && DockBar.MayEnd(@"C:\a.exe"));
        check("sky: weather codes", Sky.Of(0, false) == Sky.Kind.Sun && Sky.Of(1, true) == Sky.Kind.Stars && Sky.Of(3, true) == Sky.Kind.Clouds && Sky.Of(45, false) == Sky.Kind.Fog && Sky.Of(61, false) == Sky.Kind.Rain && Sky.Of(81, false) == Sky.Kind.Rain && Sky.Of(75, true) == Sky.Kind.Snow && Sky.Of(86, true) == Sky.Kind.Snow && Sky.Of(95, false) == Sky.Kind.Storm);
        check("notch styles: names, words and springs", Notch.Styles.Length == Notch.StyleNames.Length && Notch.Styles.Length == Notch.StyleSays.Length);
        { double p = 0, v = 0, top2 = 0; for (int i = 0; i < 300; i++) { Notch.Step(ref p, ref v, 100, .016, 250, 13.5); top2 = Math.Max(top2, p); } double q = 0, u = 0, top3 = 0; for (int i = 0; i < 300; i++) { Notch.Step(ref q, ref u, 100, .016, 190, 27); top3 = Math.Max(top3, q); } check("notch styles: Droplet wobbles, Horizon glides, both arrive", top2 > 112 && top3 < 100.6 && Math.Abs(p - 100) < .5 && Math.Abs(q - 100) < .5); }
        { double a = 0, b = 0; for (int i = 0; i < 60; i++) a = Glide.Near(a, 100, 1 / 60.0, 11); for (int i = 0; i < 144; i++) b = Glide.Near(b, 100, 1 / 144.0, 11); check("scrolling: arrives, and the same at 60 and 144 frames a second", a > 99.9 && a <= 100 && Math.Abs(a - b) < .01); }
        check("Horizon bar: icons stay in the middle when there is room, and keep off the parts at the ends when there isn't", DockBar.Aside(1000, 400, 100, 200) == 0 && DockBar.Aside(864, 500, 40, 260) == -78 && DockBar.Aside(864, 500, 260, 40) == 78);
        { var at = new double[] { 28, 78, 128 }; check("Droplet dock: round at every icon, a neck in between, and closed at both ends", Math.Abs(DockGlass.Bead(at, 28, 78) - 28) < .6 && DockGlass.Bead(at, 28, 53) < 24 && DockGlass.Bead(at, 28, 53) > 8 && DockGlass.Bead(at, 28, 0) < 1); }
        { Func<byte, byte, bool> pale = (behind, tint) => { var seen = new System.Windows.Media.Color[8, 6]; for (int x = 0; x < 8; x++) for (int y = 0; y < 6; y++) seen[x, y] = System.Windows.Media.Color.FromRgb(behind, behind, behind); bool light; Glass.Make(seen, System.Windows.Media.Color.FromRgb(tint, tint, tint), out light); return light; };
          check("Horizon glass: bright over a bright window, dark over a dark one", pale(250, 58) && pale(160, 11) && !pale(20, 58) && !pale(110, 58)); }
        check("phone effects: the chosen one exists", PhoneFx.Names.Contains(PhoneFx.Chosen));
        { string js = File.ReadAllText(Path.Combine(Wallpaper.Root, "effects", "scenes1.js")) + File.ReadAllText(Path.Combine(Wallpaper.Root, "effects", "scenes2.js")) + File.ReadAllText(Path.Combine(Wallpaper.Root, "effects", "scenes3.js")); check("phone effects: each played one has its scene and its pictures", PhoneShow.Names.All(n => PhoneFx.Names.Contains(n) && js.Contains("FX." + n + " = {") && File.Exists(FxPicture.Sheet(n)))); }
        check("phone effects: every one has a group and words", PhoneFx.Groups.SelectMany(g => g.Item2).OrderBy(x => x).SequenceEqual(PhoneFx.Names.OrderBy(x => x)) && PhoneFx.Says.Length == PhoneFx.Names.Length);
        check("fps: 61 pictures in one second", Fps.Rate(61, 0, 10000000) == "60" && Fps.Rate(1, 5, 5) == "\u2013");
        check("stage: only song clips from Spotify and Apple are opened", Stage.ClipAllowed("https://canvaz.scdn.co/a.mp4") && !Stage.ClipAllowed("http://canvaz.scdn.co/a.mp4") && !Stage.ClipAllowed("https://scdn.co.evil.example/a.mp4") && !Stage.ClipAllowed("file:///c:/x.mp4") && !Stage.ClipAllowed(null));
        check("stage: search words can't leave the address", !Stage.Address("a&b=c #d", "").Contains("&b=") && !Stage.Address("a&b=c #d", "").Contains("#"));
        check("phone: names", Phone.Kind("Mozilla/5.0 (iPhone; CPU iPhone OS 19_0)") == "iPhone" && Phone.Kind("Mozilla/5.0 (Linux; Android 16)") == "Android phone" && Phone.Kind(null) == "Device");
        check("private notch: open and new windows are left out of captures, and come back", Private.Test());
        check("typing language: short and full name", TypingLanguage.Says(0x409).StartsWith("ENG \u00B7 ") && TypingLanguage.Says(0x44C).StartsWith("MAL \u00B7 ") && TypingLanguage.Says(0xFFFF) == null);
        { int st9 = 0; var cards = new List<int>(); foreach (int b9 in new[] { 40, 22, 20, 18, 12, 10, 8, 12, 19, 25, 60, 20, 5 }) { int n9 = Gear.Step(st9, b9); if (n9 != st9 && n9 > 0) cards.Add(b9); st9 = n9; } check("device batteries: one card at 20%, one at 10%, again after a charge", cards.SequenceEqual(new[] { 20, 10, 20, 5 })); }
        { Func<string, ScriptShow.Item> say9 = q => ScriptShow.Parse(q.Split('|')); var p9 = say9("--progress|140%|--show| Back\u202Eup\n |--text|" + new string('x', 99));
          check("scripts: words are cut and cleaned, numbers kept in range", p9.Name == "Back up" && p9.Percent == 100 && p9.Text.Length == 60 && !p9.Done && say9("--show|a|--done").Done && say9("--show|a|--progress|-5").Percent == 0);
          check("scripts: anything else is refused", new[] { "", "--show", "--show| ", "--progress|5", "--show|a|--progress|NaN", "--show|a|--run|calc.exe", "--show|a|--progress" }.All(q => say9(q) == null));
          var l9 = new List<ScriptShow.Item>(); var t9 = new DateTime(2026, 1, 1); ScriptShow.Take(l9, say9("--show|a"), t9); ScriptShow.Take(l9, say9("--show|b"), t9.AddMinutes(9)); check("scripts: gone after ten minutes without news", !ScriptShow.Old(l9, t9.AddMinutes(9)) && ScriptShow.Old(l9, t9.AddMinutes(11)) && l9.Count == 1 && l9[0].Name == "b");
          check("scripts: through the pipe and back, three at most", ScriptShow.Test()); }
        { Func<string, byte, bool> mark = (f, v) => { var d = new DataObject(); d.SetText("x"); if (f != null) d.SetData(f, new MemoryStream(new byte[] { v, 0, 0, 0 })); return ClipHistory.Secret(d); };
          check("clipboard history: marked passwords are left out", !mark(null, 0) && mark("ExcludeClipboardContentFromMonitorProcessing", 1) && mark("CanIncludeInClipboardHistory", 0) && !mark("CanIncludeInClipboardHistory", 1)); }
        check("removed apps: still off after an update moved them", DockBar.SameApp(@"C:\a\Discord\app-1.0.9\Discord.exe", @"C:\a\Discord\app-1.0.12\discord.exe") && !DockBar.SameApp(@"C:\a\app-1\x.exe", @"C:\a\app-1\y.exe"));
        { var s9 = new System.Drawing.Rectangle(0, 0, 1536, 864); check("hot corners: only the very corner, and a little beyond", Corners.Which(0, 0, s9) == 0 && Corners.Which(1540, -3, s9) == 1 && Corners.Which(1, 863, s9) == 2 && Corners.Which(1535, 862, s9) == 3 && Corners.Which(0, 400, s9) == -1 && Corners.Which(12, 0, s9) == -1); }
        { Func<double, double, double, string> part9 = (h, rise, set) => AutoDark.Part(new DateTime(2026, 6, 21).AddHours(h), rise, set, true); check("dark by time: one name for each day and each night", part9(12, 7, 19) == "2026-06-21d" && part9(7, 7, 19) == "2026-06-21d" && part9(19, 7, 19) == "2026-06-21n" && part9(26, 7, 19) == "2026-06-21n" && part9(31, 7, 19) == "2026-06-22d" && part9(12, double.NaN, double.NaN) == "d" && AutoDark.Part(new DateTime(2026, 6, 21), double.NaN, double.NaN, false) == "n"); }
        check("game strip: games are told from ordinary full-screen apps", Game.IsGame(@"D:\SteamLibrary\steamapps\common\X\x.exe") && !Game.IsGame(@"C:\Program Files\Google\Chrome\Application\chrome.exe") && !Game.IsGame(null));
        HelpersTest.Run(check, s => report.AppendLine("  " + s)); SourcesTest.Run(check); CareTest.Run(check);
        Directory.Delete(dir, true);
        report.AppendLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "germu-selftest.txt"), report.ToString());   // winexe has no console
        return fails;
    }
}
