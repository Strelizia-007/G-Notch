using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// Mac-style dock: Start, your taskbar pins, then other open apps. Icons magnify under the mouse.
// While it runs, the Windows taskbar is set to auto-hide (restored on exit) and the dock reserves its strip.
partial class DockBar : Window
{
    // Sizes come from Settings (default 30-unit icons, a little larger than the Windows taskbar's 24); the dock is rebuilt when they change.
    static double IconSize, Slot, MaxScale, Reach, Base, MaxIcon;
    double mouseX = double.NaN;
    DateTime lastFrame;
    bool animating;
    class Item { public string Key /* its shortcut, when other pins start the same program (web apps) */; public string Id { get { return Key ?? Exe; } } public string Name, Lnk, Exe, Place /* a folder, or the Recycle Bin */; public string[] Members /* a group of apps */; public bool Pinned; public Grid View; public Image Img; public Rectangle Dot; public ScaleTransform Zoom; public TranslateTransform Lift; public double Center, VS, VY; public Grid Marks; public Border Count, Pin; }

    readonly StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 6, 6) };
    readonly DockGlass glass = new DockGlass { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
    readonly List<Item> items = new List<Item>();
    readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
    static readonly string PinDir = Environment.ExpandEnvironmentVariables(@"%APPDATA%\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
    static readonly string StateFile = System.IO.Path.Combine(Wallpaper.Root, "taskbar-state.txt");
    IntPtr hwnd;
    int side = -1;
    readonly Action Fit;   // sizes the window to the row of icons, along the bottom or up the side
    readonly RotateTransform turn = new RotateTransform(0);
    static double Angle(int side) { return side == 1 ? 90 : side == 2 ? -90 : 0; }   // left: the dock's bottom edge faces the left screen edge

    // Pop-ups from a side dock open beside it, level with the icon they came from. Anchor() arms this for the next pop-up only.
    public static Rect AnchorRect;
    static bool beside;
    public double Depth { get { return Base + (look == "horizon" ? 0 : 6); } }   // how far it reaches in from the edge of the screen
    public static bool TakeBeside() { bool b = beside; beside = false; return b; }
    public static void PlaceBeside(Window w)
    {
        double ww = double.IsNaN(w.Width) ? w.ActualWidth : w.Width, wh = double.IsNaN(w.Height) || w.SizeToContent != SizeToContent.Manual ? w.ActualHeight : w.Height;   // a window that fits its content can still carry an old Height
        var r = AnchorRect;
        w.Left = Settings.DockSide == 1 ? r.Right + 12 : r.Left - 12 - ww;
        w.Top = Math.Max(Scr.T + 8, Math.Min(Scr.B - wh - 8, r.Top + r.Height / 2 - wh / 2));
    }
    static Rect ScreenRect(FrameworkElement el)
    {
        double k = Scr.K;
        var a = el.PointToScreen(new Point(0, 0)); var b = el.PointToScreen(new Point(el.ActualWidth, el.ActualHeight));
        return new Rect(new Point(Math.Min(a.X, b.X) / k, Math.Min(a.Y, b.Y) / k), new Point(Math.Max(a.X, b.X) / k, Math.Max(a.Y, b.Y) / k));
    }
    readonly TranslateTransform slide = new TranslateTransform();
    readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
    bool tucked;
    DateTime lastNear = DateTime.Now, nearSince = DateTime.MaxValue;

    // Maximized or fullscreen app in front: slide the dock away, give it the whole screen, and bring the dock
    // back while the cursor is at the bottom edge or over the dock (hides again 0.5 s after the cursor leaves).
    void AutoHide()
    {
        var b = Scr.Px;
        double k = Scr.K;                 // DIPs -> pixels
        var p = System.Windows.Forms.Control.MousePosition;
        int sd = Settings.DockSide;
        bool inSpan = sd == 0 ? p.X >= Left * k && p.X <= (Left + Width) * k : p.Y >= Top * k && p.Y <= (Top + Height) * k;
        double fromEdge = sd == 0 ? b.Bottom - p.Y : sd == 1 ? p.X - b.Left : b.Right - p.X;   // cursor's distance from the dock's screen edge
        inSpan = inSpan && fromEdge >= 0;   // below or beside the edge there can be another screen
        bool near = inSpan && (fromEdge <= 3 || (!tucked && fromEdge <= (Base + 6 + MaxIcon * 0.5) * k));
        if (!near) nearSince = DateTime.MaxValue; else if (nearSince == DateTime.MaxValue) nearSince = DateTime.Now;
        if (near && (!tucked || DateTime.Now - nearSince >= TimeSpan.FromSeconds(Settings.RevealDelay))) lastNear = DateTime.Now;
        if (near) preview.KeepOpen();
        Near(inSpan, fromEdge / k);
        bool hide = Settings.DockAutoHide && Native.ForegroundCoversScreen() && DateTime.Now - lastNear > TimeSpan.FromMilliseconds(500);
        if (hide == tucked) { Pace(!near && !(look == "mini" && wantOpen) && Untouched.Now()); return; }
        tucked = hide;
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(hide ? Base + 14 : 0, TimeSpan.FromMilliseconds(hide ? 200 : 160)) { EasingFunction = new QuadraticEase { EasingMode = hide ? EasingMode.EaseIn : EasingMode.EaseOut } });
    }

    // cursor at rest, away from the dock: only a window that opens by itself can still change anything
    void Pace(bool slow) { var t = TimeSpan.FromMilliseconds(slow ? 500 : 120); if (watch.Interval != t) watch.Interval = t; }

    public DockBar()
    {
        UI.Overlay(this, true);
        Loaded += (s, e) => Zoom.Takeover(true, IconFor);   // every minimize goes into the dock (see Zoom)
        Closed += (s, e) => Zoom.Takeover(false, null);
        // Only as wide as the dock: a transparent window repaints its whole area every frame.
        Width = 400; Left = Scr.Mid - Width / 2;
        Sizes();
        var host = new Grid { RenderTransform = slide }; host.Children.Add(glass); host.Children.Add(row); BuildBar(host);
        Theme.Changed += () => { DressTiles(); foreach (var it in items) if (it.Members == null && string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) it.Img.Source = SelfIcon((int)Math.Ceiling(MaxIcon * Scr.K)); };
        DockSurface(); Settings.Changed += () => { if (look != global::Notch.Style) Apply(); DockSurface(); };
        row.HorizontalAlignment = HorizontalAlignment.Center;
        HearScreens(); Content = new Grid { LayoutTransform = turn, Children = { host } };   // the slide happens inside the turn, so it always moves toward the screen edge
        MouseRightButtonUp += (s, e) => BarMenu(e);   // icons and parts with a menu of their own have taken it by now
        watch.Tick += (s, e) => AutoHide(); watch.Start(); Action quick = () => Pace(false); Untouched.Woke += quick; Closed += (s, e) => Untouched.Woke -= quick;
        row.MouseMove += (s, e) => { mouseX = e.GetPosition(row).X; StartAnimating(); };
        row.MouseLeave += (s, e) => { mouseX = double.NaN; StartAnimating(); };
        row.PreviewMouseLeftButtonDown += (s, e) => { Jump(e.GetPosition(row).X); glass.Click(e.GetPosition(row).X + Off); StartAnimating(); };
        row.SizeChanged += (s, e) => Fit();
        Fit = () =>
        {
            glass.Width = row.ActualWidth + 4;
            double len = row.ActualWidth + (look == "nook" ? 240 : 60);   // room for magnified edge icons
            if (look == "horizon") { len = side == 0 ? Scr.W : Scr.H; glass.Width = len; Share(len); }
            if (side == 0) { Width = len; Left = Scr.Mid - Width / 2; }
            else { Height = len; Top = Scr.T + (Scr.H - Height) / 2; }
            Spots();
        };

        row.Children.Add(StartButton()); if (Settings.Bool("dock.search", true)) row.Children.Add(SearchButton());
        row.Children.Add(divider); App.Stamp("  dock: window");
        LoadPins(); App.Stamp("  dock: pins");
        // "Pin to taskbar" / "Unpin" anywhere in Windows writes this folder: reload the left half shortly after it changes
        if (Directory.Exists(PinDir))
        {
            var debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            debounce.Tick += (s, e) => { debounce.Stop(); LoadPins(); Poll(); };
            pinWatch = new FileSystemWatcher(PinDir, "*.lnk") { EnableRaisingEvents = true };
            FileSystemEventHandler changed = (s, e) => Dispatcher.BeginInvoke(new Action(() => { debounce.Stop(); debounce.Start(); }));
            pinWatch.Created += changed; pinWatch.Deleted += changed; pinWatch.Changed += changed;
            pinWatch.Renamed += (s, e) => changed(s, e);
        }

        SourceInitialized += (s, e) => { hwnd = new WindowInteropHelper(this).Handle; TaskbarAsync(true); };
        Closed += (s, e) => { lock (taskbarLock) HideTaskbar(false); preview.Close(); if (pinWatch != null) pinWatch.Dispose(); };
        poll.Tick += (s, e) => Poll(); poll.Start(); Action bin = () => LookInBin(true); Bin.Changed += bin; Closed += (s, e) => { Bin.Changed -= bin; LetGo(); }; Action count = () => { if (active) States(OpenWindows()); }; Notify.UnreadChanged += count; Closed += (s, e) => Notify.UnreadChanged -= count;
        Poll(); App.Stamp("  dock: open apps");
    }

    // Icon size and zoom from Settings. Called again when they change: the dock is resized in place, never closed,
    // so the Windows taskbar never gets a moment to come back.
    void Sizes()
    {
        look = global::Notch.Style; bool edge = look == "horizon";
        IconSize = Settings.DockIcon; MaxScale = look == "nook" ? Math.Max(1.6, Settings.DockZoom) : look == "classic" ? Settings.DockZoom : 1.24; Slot = IconSize + (look == "nook" ? 16 : 20); Reach = IconSize * 3.3; Base = IconSize + (edge ? 20 : 26); MaxIcon = IconSize * MaxScale;
        glass.Look = look; bool low = edge || look == "nook"; glass.Margin = new Thickness(0, 0, 0, low ? 0 : 6); row.Margin = new Thickness(6, 0, 6, edge ? 0 : 6);
        double thick = Base + MaxIcon + 20;
        side = Settings.DockSide; turn.Angle = Angle(side);
        if (side == 0) { Height = thick; Top = Scr.B - Height; }
        else { Width = thick; Left = side == 1 ? Scr.L : Scr.R - thick; }
        glass.Height = Base + DockGlass.Head + (look == "nook" ? 6 : 0); glass.Icon = IconSize; Rest();
    }

    // the dock wears the notch's surface (Appearance page): same fill, with a light edge on dark and see-through
    // surfaces and a soft dark edge on light ones; a fully opaque fill is kept a touch see-through like a dock should be
    void DockSurface()
    {
        int i = global::Notch.Surface();
        uint fill = global::Notch.Fill(i);
        if ((fill >> 24) == 0xFF) fill = (fill & 0x00FFFFFF) | 0xE6000000;
        glass.Surface(fill, global::Notch.SurfaceLight[i]); DressTiles();
    }

    public void Apply()
    {
        double icon = IconSize, zoom = MaxScale;
        shownTail = null;
        if (look != global::Notch.Style || icon != Settings.DockIcon || look == "classic" && zoom != Settings.DockZoom || look == "nook" && zoom != Math.Max(1.6, Settings.DockZoom) || side != Settings.DockSide)
        {
            Sizes();
            foreach (var it in items.ToList()) row.Children.Remove(it.View);
            items.Clear();
            LoadPins();
            UpdateLayout(); Fit();
        }
        else if (PinsNow() != pinsShown) LoadPins();
        Poll();
    }

    // Dock switched off: hide it and give the bottom of the screen back to the Windows taskbar, without closing anything.
    public bool Active { get { return active; } }
    bool active = true;
    public void SetActive(bool on)
    {
        if (on == active) return;
        active = on; Zoom.Takeover(on, IconFor);
        if (on) { Show(); poll.Start(); watch.Start(); Poll(); }
        else { preview.Hide(); poll.Stop(); watch.Stop(); Hide(); LetGo(); }
        TaskbarAsync(on);
    }

    // Changing the taskbar's auto-hide makes Explorer re-lay out every window and can take a second:
    // do it off the UI thread so nothing freezes, always ending in the latest wanted state.
    // One worker at a time; quick on/off flips while it works collapse into the last one.
    static bool taskbarHidden, taskbarBusy;
    static readonly object taskbarLock = new object(), taskbarGate = new object();
    static void TaskbarAsync(bool hide)
    {
        lock (taskbarGate) { taskbarHidden = hide; if (taskbarBusy) return; taskbarBusy = true; }
        System.Threading.Tasks.Task.Run(() =>
        {
            while (true)
            {
                bool want; lock (taskbarGate) want = taskbarHidden;
                try { lock (taskbarLock) HideTaskbar(want); } catch (Exception e) { App.Log("taskbar: " + e.Message); }
                lock (taskbarGate) if (want == taskbarHidden) { taskbarBusy = false; return; }
            }
        });
    }

    UIElement StartButton()
    {
        var logo = new UniformGrid { Width = 20, Height = 20, Rows = 2, Columns = 2 };
        for (int i = 0; i < 4; i++) logo.Children.Add(new Rectangle { Fill = UI.Accent, RadiusX = 1.5, RadiusY = 1.5, Margin = new Thickness(0.9) });
        var tile = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), Background = UI.B(0xE6FFFFFF), Child = logo, Margin = new Thickness(6, 0, 6, 9), VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.Hand, ToolTip = "Start" }; startTile = tile; Rest();
        tile.MouseLeftButtonUp += (s, e) =>
        {
            if (preview.IsVisible || PopMenu.IsOpen) { preview.Hide(); PopMenu.CloseOpen(); return; }
            double cx, top; Anchor(tile, out cx, out top); App.Open(new StartPanel(cx, top));
        };
        tile.MouseRightButtonUp += (s, e) => { double cx, top; Anchor(tile, out cx, out top); WinTools.StartMenu(cx, top); e.Handled = true; };
        return tile;
    }

    readonly Rectangle divider = new Rectangle { Width = 1, Height = 32, Fill = UI.B(0x55FFFFFF), Margin = new Thickness(4, 0, 4, 12), VerticalAlignment = VerticalAlignment.Bottom };
    FileSystemWatcher pinWatch;

    // Left half: Start tile + your taskbar pins, oldest pin first (new pins appear at the end, like the taskbar).
    void LoadPins()
    {
        foreach (var it in items.Where(i => i.Pinned).ToList()) { row.Children.Remove(it.View); items.Remove(it); }
        var lnks = Directory.Exists(PinDir) ? Directory.GetFiles(PinDir, "*.lnk").OrderBy(f => File.GetCreationTime(f)).ToList() : new List<string>();
        int at = row.Children.IndexOf(divider); taskbarPins = new List<string>();
        foreach (var lnk in lnks)
        {
            var it = new Item { Name = System.IO.Path.GetFileNameWithoutExtension(lnk), Lnk = lnk, Exe = Shortcut.Target(lnk) ?? ExplorerPin(lnk) ?? AppId.KeyOfLink(lnk), Pinned = true }; taskbarPins.Add(it.Exe ?? lnk);
            if (Grouped(it.Exe) || Gone(lnk) || it.Exe != null && Gone(it.Exe)) continue;
            Add(it);
            row.Children.Remove(it.View); row.Children.Insert(at++, it.View);   // before the divider
        }
        foreach (var app in Own())
        {
            bool link = IsLink(app); if (link ? !File.Exists(app) : !AppId.Exists(app)) continue;
            var it = new Item { Name = link ? System.IO.Path.GetFileNameWithoutExtension(app) : NameOf(app), Lnk = link ? app : null, Exe = link ? LinkTo(app) : app, Pinned = true };
            if (Grouped(it.Exe) || Gone(app) || it.Exe != null && Gone(it.Exe) || !link && Has(items.Where(i => i.Pinned && i.Exe != null).Select(i => i.Exe), app)) continue;
            Add(it); row.Children.Remove(it.View); row.Children.Insert(at++, it.View);
        }
        foreach (var same in items.Where(i => i.Pinned && i.Exe != null).GroupBy(i => i.Exe, StringComparer.OrdinalIgnoreCase).Where(s => s.Count() > 1)) foreach (var it in same) it.Key = it.Lnk ?? it.Exe;
        pinsShown = PinsNow(); foreach (var g in Groups()) { var apps = g.Apps.Where(AppId.Exists).ToArray(); if (apps.Length == 0) continue; var it = new Item { Name = g.Name, Members = apps, Pinned = true }; Add(it); row.Children.Remove(it.View); row.Children.Insert(at++, it.View); }
        shownTail = null;   // pinned set changed: rebuild the right half on the next poll
    }
    List<string> shownTail; string pinsShown = ""; static string PinsNow() { return Settings.Get("dock.groups", "") + "\n" + Settings.Get("dock.removed", "") + "\n" + Settings.Get("dock.apps", ""); }

    void Add(Item it)
    {
        it.Zoom = new ScaleTransform(1, 1); it.Lift = new TranslateTransform();
        int px = (int)Math.Ceiling(MaxIcon * Scr.K);
        bool self = it.Exe != null && string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase);
        it.Img = new Image { Width = IconSize, Height = IconSize, Source = it.Members != null ? GroupIcon(it.Members, px) : self ? SelfIcon(px) : it.Place != null ? ShellIcon.Fresh(it.Place, px) : ShellIcon.Get(it.Lnk ?? it.Exe, px), LayoutTransform = new RotateTransform(-Angle(Settings.DockSide)) };
        var zoomBox = new Grid { Width = IconSize, Height = IconSize, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 1), RenderTransform = new TransformGroup { Children = { it.Zoom, it.Lift } }, Children = { it.Img } };
        // Source is exactly the fully-zoomed pixel size, so HighQuality only ever shrinks it a little: crisp edges, cheap on a 56-px image
        RenderOptions.SetBitmapScalingMode(it.Img, BitmapScalingMode.HighQuality);
        it.Dot = new Rectangle { Width = look == "horizon" ? 16 : look == "pulse" ? 18 : look == "nook" ? 4 : 5, Height = look == "horizon" ? 3 : look == "pulse" ? 2.5 : look == "nook" ? 4 : 5, RadiusX = 2.5, RadiusY = 2.5, Fill = DotInk, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3), Visibility = Visibility.Hidden };
        it.View = new Grid { Width = Slot, Height = Base, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = new ToolTip { Content = it.Name } };
        it.View.ToolTipOpening += (s, e) => e.Handled = preview.IsVisible;   // the card has the name on it
        ToolTipService.SetInitialShowDelay(it.View, look == "horizon" ? 80 : 500);
        it.View.Children.Add(zoomBox); it.View.Children.Add(it.Dot);
        it.View.MouseLeftButtonUp += (s, e) => { preview.Hide(); if (it.Members != null) GroupClick(it); else if (it.Place != null) PlaceClick(it); else Click(it); };
        it.View.MouseRightButtonUp += (s, e) => { preview.Hide(); if (it.Members != null) GroupMenu(it); else if (it.Place != null) PlaceMenu(it); else ItemMenu(it); e.Handled = true; };
        var hover = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        hover.Tick += (s, e) => { hover.Stop(); if (it.View.IsMouseOver && !PopMenu.IsOpen) ShowPreview(it); };
        it.View.MouseEnter += (s, e) => hover.Start();
        it.View.MouseLeave += (s, e) => { hover.Stop(); preview.HideSoon(); };
        Drops(it); Dragging(it); Sound(it); Mouse_(it);
        items.Add(it);
        row.Children.Add(it.View);
    }

    Brush DotInk { get { return look != "classic" ? FgA : global::Notch.SurfaceLight[global::Notch.Surface()] ? UI.B(0xCC1A1A1A) : UI.B(0xD9FFFFFF); } }   // classic: against the glass it lies on
    UIElement SearchButton()
    {
        var g = UI.Glyph("\uE721", 17, UI.B(0xFF1A1A1A)); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center;
        var tile = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), Background = UI.B(0xE6FFFFFF), Child = g, Margin = new Thickness(0, 0, 6, 9), VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.Hand, ToolTip = "Search" }; searchTile = tile; Rest();
        tile.MouseLeftButtonUp += (s, e) => { preview.Hide(); PopMenu.CloseOpen(); App.Open(new SearchPanel()); };
        tile.MouseRightButtonUp += (s, e) => { double cx, top; Anchor(tile, out cx, out top); e.Handled = true; new PopMenu(cx, top).Header("Search").Item("\uE738", "Remove from dock", () => { Settings.Set("dock.search", false); App.RebuildDock(); }).Show(); };
        return tile;
    }

    // Files on an app's icon: let go to open them with it, or wait half a second and its window comes up to drop them in.
    void Drops(Item it)
    {
        if (it.Place != null)
        {
            it.View.AllowDrop = true; DragEventHandler hold = (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy & e.AllowedEffects | DragDropEffects.Link & e.AllowedEffects : DragDropEffects.None; e.Handled = true; }; it.View.DragEnter += hold; it.View.DragOver += hold;
            it.View.Drop += (s, e) => { e.Handled = true; e.Effects = DragDropEffects.None; var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null || f.Length == 0) return; if (it.Place == Bin.Place) Bin.Take(f); else Bin.Move(f, it.Place); };   // "None": Windows does the moving, so the app it came from must not delete anything itself
            return;
        }
        if (it.Exe == null || !AppId.Exists(it.Exe) || AppId.IsKey(it.Exe) || string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) return;
        it.View.AllowDrop = true; var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
        wait.Tick += (s, e) => { wait.Stop(); var w = WindowsOf(it).FirstOrDefault(); if (w == IntPtr.Zero) return; if (Native.IsIconic(w)) Native.Restore(w); Native.Front(w); };
        DragEventHandler over = (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy & e.AllowedEffects | DragDropEffects.Link & e.AllowedEffects : DragDropEffects.None; e.Handled = true; };
        it.View.DragEnter += (s, e) => { over(s, e); preview.Hide(); wait.Stop(); wait.Start(); }; it.View.DragOver += over; it.View.DragLeave += (s, e) => wait.Stop();
        it.View.Drop += (s, e) =>
        {
            wait.Stop(); e.Handled = true; var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files == null || files.Length == 0) return;
            try { Process.Start(new ProcessStartInfo(it.Exe, Args(files)) { UseShellExecute = true }); } catch (Exception x) { App.Log("drop on " + it.Name + ": " + x.Message); Osd.Show("\uE783", it.Name + " can't open this", -1); }
        };
    }
    // a path that ends in \ would swallow its closing quote
    internal static string Args(string[] files) { return string.Join(" ", files.Select(f => "\"" + f + (f.EndsWith("\\") ? "\\" : "") + "\"")); }

    readonly Preview preview = new Preview();
    static readonly string SelfExe = Process.GetCurrentProcess().MainModule.FileName;
    static System.Windows.Media.Imaging.BitmapSource SelfIcon(int px) { using (var b = Theme.DrawAppIcon(px, UI.Drawing(Theme.Accent))) return UI.ToSource(b); }

    void ShowPreview(Item it)
    {
        if (it.Exe == null) return;
        var wins = OpenWindows().Where(p => string.Equals(p.Value, it.Exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).Take(4).ToList();
        bool self = string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase); if (wins.Count == 0 && !self) return;
        var c = it.View.PointToScreen(new Point(Slot / 2, 0));                 // pixels
        AnchorRect = ScreenRect(it.View); var says = it.View.ToolTip as ToolTip; if (says != null) says.IsOpen = false;
        if (wins.Count == 0) preview.ShowSelf(c.X, c.Y); else preview.ShowFor(wins, c.X, c.Y);
    }

    // Each icon keeps a fixed slot and only scales upwards from its base, so neighbours never shift.
    // Every display frame, each icon moves a fraction of the way to its target size: it follows a fast cursor
    // with no restarted animations queuing up, and only runs while something is still moving.
    void StartAnimating()
    {
        if (animating) return;
        // icon centres for this hover: layout is settled by the time the mouse arrives, and slots don't move while zooming
        foreach (var it in items) it.Center = it.View.TranslatePoint(new Point(Slot / 2, 0), row).X;
        Spots(); animating = true; lastFrame = DateTime.Now;
        CompositionTarget.Rendering += Frame;
    }

    void Frame(object sender, EventArgs e)
    {
        var now = DateTime.Now;
        double dt = Math.Min(0.05, (now - lastFrame).TotalSeconds);
        if (dt < 0.012) return;   // about 70 steps a second, however fast the screen is: half the work of 144, and it looks the same
        lastFrame = now;
        if (look != "classic") { if (!Motion(dt)) { CompositionTarget.Rendering -= Frame; animating = false; } return; }
        double k = 1 - Math.Exp(-dt / (double.IsNaN(mouseX) ? 0.07 : 0.035));   // ~35 ms follow, ~70 ms settle on leave
        bool moving = glass.Step(mouseX + 2, dt), waves = Settings.Bool("dock.glass", true);
        foreach (var it in items)
        {
            double target = 1, rise = 0;
            if (!double.IsNaN(mouseX))
            {
                double c = it.Center;   // measured on layout change, not every frame
                double t = Math.Max(0, 1 - Math.Abs(mouseX - c) / Reach);
                double near = t * t * (3 - 2 * t);   // smoothstep falloff
                target = 1 + (MaxScale - 1) * near; if (waves) rise = -7 * near;   // the icons ride up on the swelling glass
            }
            double s = it.Zoom.ScaleX, next = Math.Abs(target - s) < 0.002 ? target : s + (target - s) * k;
            if (next != s) { it.Zoom.ScaleX = it.Zoom.ScaleY = next; moving = true; }
            double y = it.Lift.Y, up = Math.Abs(rise - y) < 0.05 ? rise : y + (rise - y) * k; if (up != y) { it.Lift.Y = up; moving = true; }
        }
        if (!moving) {   // also with the cursor resting on the dock: its next move starts this again
            CompositionTarget.Rendering -= Frame; animating = false; }
    }

    // Icons keep their place while you switch apps (sorted by last use they swapped under the cursor); new ones join at the end.
    internal static List<string> Steady(List<string> shown, List<string> now)
    {
        if (shown == null) return now;
        return shown.Where(x => now.Contains(x, StringComparer.OrdinalIgnoreCase)).Concat(now.Where(x => !shown.Contains(x, StringComparer.OrdinalIgnoreCase))).ToList();
    }

    // Running dots + the right half (recently used apps). Rebuilds the right half only when its list changes.
    // shortcut: use is sampled every 1.5 s, so an app in front for less than that may not count; a foreground WinEvent hook would catch it.
    void Poll()
    {
        if (App.Tracing && IsVisible) File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "germu-dock.txt"), items.Select(i => { var r = IconRect(i); return i.Name + "\t" + (r.Left + r.Right) / 2 + "\t" + (r.Top + r.Bottom) / 2; }).Concat(cells.Where(c => c.IsVisible).Select(c => { var r = ScreenRect(c); double k = Scr.K; return "bar:" + c.ToolTip + "\t" + (int)((r.Left + r.Width / 2) * k) + "\t" + (int)((r.Top + r.Height / 2) * k); })));   // for tests: where to click
        if (global::Notch.Force == null) KeepTaskbarHidden(); if (look == "horizon") PaintBar();
        LookInBin(false); var open = OpenWindows();
        var running = new HashSet<string>(open.Values, StringComparer.OrdinalIgnoreCase) { SelfExe };   // Germu is always running, even with no window open
        string fgExe; if (open.TryGetValue(Native.GetForegroundWindow(), out fgExe)) RecentApps.Touch(fgExe);
        foreach (var it in items) it.Dot.Visibility = it.Exe != null && running.Contains(it.Exe) || it.Members != null && it.Members.Any(running.Contains) ? Visibility.Visible : Visibility.Hidden;
        States(open);
        var pinnedExes = new HashSet<string>(items.Where(i => i.Pinned && i.Exe != null).Select(i => i.Exe).Concat(items.Where(i => i.Members != null).SelectMany(i => i.Members)).Concat(RecentApps.Order.Concat(running).Where(Gone)), StringComparer.OrdinalIgnoreCase); Hear();
        var tail = RecentApps.Pick(RecentApps.Order, running, pinnedExes, (int)Settings.DockRecent, AppId.Exists);
        tail = Steady(shownTail, tail);
        divider.Visibility = tail.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (shownTail != null && tail.SequenceEqual(shownTail, StringComparer.OrdinalIgnoreCase)) return;
        shownTail = tail;
        foreach (var it in items.Where(i => !i.Pinned).ToList()) { row.Children.Remove(it.View); items.Remove(it); }
        foreach (var exe in tail)
        {
            string name = exe;
            if (AppId.IsKey(exe)) name = ShellIcon.Name(exe);
            else try { name = FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch (Exception) { }
            if (string.IsNullOrWhiteSpace(name)) name = System.IO.Path.GetFileNameWithoutExtension(exe);
            Add(new Item { Name = name, Exe = exe });
            items[items.Count - 1].Dot.Visibility = running.Contains(exe) ? Visibility.Visible : Visibility.Hidden;
        }
        foreach (var f in Folders()) if (Directory.Exists(f)) Add(new Item { Name = ShellIcon.Name(f), Place = f });
        if (Settings.Bool("dock.bin", true)) Add(new Item { Name = "Recycle Bin", Place = Bin.Place });
        divider.Visibility = items.Any(i => !i.Pinned) ? Visibility.Visible : Visibility.Collapsed; States(open);
    }

    internal static void Bench(Action<string, int, Action> time)
    {
        var d = new DockBar(); d.watch.Stop(); d.poll.Stop();   // never shown, so the taskbar is left alone
        time("open windows", 500, () => OpenWindows()); d.active = false; time("dock look, without sound", 300, d.Poll); d.active = true; time("dock cursor", 20000, d.AutoHide);
    }

    // ---- folders and the Recycle Bin, at the end of the dock ----
    static readonly string DownloadsDir = Native.Downloads;
    internal static List<string> Folders() { return Settings.Get("dock.folders", DownloadsDir).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList(); }
    internal static void SetFolders(IEnumerable<string> all) { Settings.Set("dock.folders", string.Join("|", all.Distinct(StringComparer.OrdinalIgnoreCase))); App.RebuildDock(); }
    void PlaceClick(Item it)
    {
        if (it.Place == Bin.Place) { Process.Start("explorer.exe", Bin.Place); return; }
        double cx, top; Anchor(it.View, out cx, out top); App.Open(new FolderPop(it.Place, cx, top));
    }
    // Apps taken off the dock stay off, pinned in Windows or open, until they are pinned again from the Start menu or Settings > Dock.
    internal static List<string> Removed() { return Settings.Get("dock.removed", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList(); }
    static bool Gone(string app) { return Removed().Any(a => SameApp(a, app)); }
    // some apps (Discord) move to a new folder with every update: ...\app-1.0.9\x.exe
    internal static bool SameApp(string a, string b) { Func<string, string> bare = p => System.Text.RegularExpressions.Regex.Replace(p, @"\\app-[\d.]+\\", @"\app\"); return string.Equals(bare(a), bare(b), StringComparison.OrdinalIgnoreCase); }
    static void PutBack(string app) { Settings.Set("dock.removed", string.Join("|", Without(Removed(), app))); App.RebuildDock(); }
    static void TakeOff(string app) { Settings.Set("dock.removed", string.Join("|", Removed().Concat(new[] { app }).Distinct(StringComparer.OrdinalIgnoreCase))); }
    static void Remove(Item it)
    {
        string app = it.Id ?? it.Lnk; if (app == null) return; string own = Own().FirstOrDefault(a => a == it.Lnk || SameApp(a, app)); if (own != null) Settings.Set("dock.apps", string.Join("|", Without(Own(), own))); TakeOff(app); App.RebuildDock();
        Notify.Own("germu.removed", it.Name + " is off the dock", "It stays off while it is open too. Right-click it in the Start menu to pin it again.", Tuple.Create<string, Action>("Undo", () => { if (own != null) Pin(own); else PutBack(app); }));
    }
    // The app can still ask to save. A minimized one would ask where nobody sees it, so one that is still there a moment later comes up.
    internal static async void CloseWindow(IntPtr w)
    {
        bool small = Native.IsIconic(w); Native.PostMessage(w, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); if (!small) return;
        await System.Threading.Tasks.Task.Delay(1500); if (Native.IsWindowVisible(w) && Native.IsIconic(w)) Bring(w);
    }
    void PlaceMenu(Item it)
    {
        double cx, top; Anchor(it.View, out cx, out top); var m = new PopMenu(cx, top).Header(it.Name).Item("\uE838", "Open", () => Process.Start("explorer.exe", it.Place == Bin.Place ? it.Place : "\"" + it.Place + "\""));
        if (it.Place == Bin.Place) { if (Bin.Count > 0) m.Item("\uE74D", "Empty Recycle Bin\u2026", () => Bin.Empty()); m.Line().Item("\uE738", "Remove from dock", () => { Settings.Set("dock.bin", false); App.RebuildDock(); }); }
        else m.Line().Item("\uE738", "Remove from dock", () => SetFolders(Folders().Where(f => f != it.Place)));
        m.Show();
    }
    // the bin's picture follows what is in it; asking Windows can wait for a sleeping drive, so never on the UI thread
    bool binFull; volatile bool binBusy; DateTime binAt, binCounted; string binSeen;
    void LookInBin(bool now)
    {
        var it = items.LastOrDefault(i => i.Place == Bin.Place); if (it == null || binBusy || !now && DateTime.Now - binAt < TimeSpan.FromSeconds(4)) return; binBusy = true; binAt = DateTime.Now;
        System.Threading.Tasks.Task.Run(() =>
        {
            string seen = Bin.Seen(); if (!now && seen == binSeen && DateTime.UtcNow - binCounted < TimeSpan.FromMinutes(1)) { binBusy = false; return; }   // nothing came or went
            bool full = Bin.Count > 0; binSeen = seen; binCounted = DateTime.UtcNow; if (full == binFull) { binBusy = false; return; }
            Dispatcher.BeginInvoke(new Action(() => { binBusy = false; binFull = full; it.Img.Source = ShellIcon.Fresh(Bin.Place, (int)Math.Ceiling(MaxIcon * Scr.K)); }));
        }).ContinueWith(t => { binBusy = false; App.Log("bin: " + t.Exception.InnerException.Message); }, System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
    }

    static readonly string ExplorerExe = Environment.ExpandEnvironmentVariables(@"%WINDIR%\explorer.exe");

    // Windows' File Explorer pin points at a shell location, not a program, so it has no target path.
    // shortcut: matched by name, so a renamed or non-English "File Explorer" pin is missed; read the link's ID list to upgrade.
    static string ExplorerPin(string lnk)
    {
        return System.IO.Path.GetFileNameWithoutExtension(lnk).IndexOf("Explorer", StringComparison.OrdinalIgnoreCase) >= 0 ? ExplorerExe : null;
    }

    // Top-level app windows (visible, unowned, titled, not cloaked) -> exe path.
    static readonly Dictionary<IntPtr, Tuple<uint, string>> appOf = new Dictionary<IntPtr, Tuple<uint, string>>();
    internal static Dictionary<IntPtr, string> OpenWindows()
    {
        var map = new Dictionary<IntPtr, string>();
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h) || Native.GetWindow(h, 4) != IntPtr.Zero) return true;   // GW_OWNER
            if ((Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0) return true;
            int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
            var t = new StringBuilder(2); if (Native.GetWindowText(h, t, 2) == 0) return true;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            string path; Tuple<uint, string> known;
            if (appOf.TryGetValue(h, out known) && known.Item1 == pid) { map[h] = known.Item2; return true; }   // a window never changes program: look it up once
            path = Native.ProcessPath(pid);
            if (path == null) return true;
            // Store and packaged apps are named by their app ID (shell:AppsFolder\...), the same thing their pin and Start entry use
            if (path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) { string id = AppId.OfWindow(h); if (id == null) return true; path = AppId.Key(id); }
            else if (path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) { string id = AppId.OfProcess(pid) ?? AppId.OfWindow(h); if (id != null) path = AppId.Key(id); }
            // explorer.exe also owns the desktop ("Program Manager"): only real folder windows count, so closing never hits the desktop
            if (string.Equals(path, ExplorerExe, StringComparison.OrdinalIgnoreCase))
            {
                var cls = new StringBuilder(32); Native.GetClassName(h, cls, 32);
                if (cls.ToString() != "CabinetWClass") return true;
            }
            map[h] = path; appOf[h] = Tuple.Create(pid, path);
            return true;
        }, IntPtr.Zero);
        if (appOf.Count > map.Count + 60) foreach (var gone in appOf.Keys.Where(h => !map.ContainsKey(h)).ToList()) appOf.Remove(gone);
        return map;
    }

    // Screen DIPs: horizontal centre of an element and a point a little above the dock, for placing a menu.
    void Anchor(FrameworkElement el, out double centerX, out double bottomY)
    {
        double k = Scr.K;
        var c = el.PointToScreen(new Point(el.ActualWidth / 2, 0));
        centerX = c.X / k; bottomY = Top + Height - Base - 10;
        AnchorRect = ScreenRect(el); beside = Settings.DockSide != 0;
    }

    List<IntPtr> WindowsOf(Item it)
    {
        return it.Exe == null ? new List<IntPtr>() : OpenWindows().Where(p => string.Equals(p.Value, it.Exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToList();
    }

    // Right-click on an app: like the Windows taskbar menu.
    // shortcut: no app tasks (like "New InPrivate window"); Windows keeps those in an undocumented store.
    void ItemMenu(Item it)
    {
        var wins = WindowsOf(it);
        double cx, top; Anchor(it.View, out cx, out top);
        var m = new PopMenu(cx, top).Header(it.Name);
        Recents(m, it); string target = it.Lnk ?? it.Exe;
        if (target != null) m.Item(wins.Count > 0 ? "\uE8A7" : "\uE768", wins.Count > 0 ? "New window" : "Open", () => AppId.Launch(target));
        if (it.Exe != null && File.Exists(it.Exe)) m.Item("\uE838", "Open file location", () => WinTools.ShowInFolder(it.Exe));
        WindowItems(m, it, wins);
        if (wins.Count == 1) Park.Offer(m, wins[0]);
        if (wins.Count == 1) m.Item("\uE711", "Close window", () => CloseWindow(wins[0]));
        if (wins.Count > 1) m.Item("\uE711", "Close all " + wins.Count + " windows", () => { foreach (var w in wins) CloseWindow(w); });
        m.Line().Item("\uE738", "Remove from dock", () => Remove(it)).Show();
    }

    void Click(Item it)
    {
        if (it.Exe != null && string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase)) { ConfigWindow.Toggle(); return; }   // Germu itself: open its configure window, or shrink it away if it's in front
        var wins = it.Exe == null ? new List<IntPtr>() : OpenWindows().Where(p => string.Equals(p.Value, it.Exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToList();
        if (wins.Count == 0)
        {
            if (Park.OutOf(it.Exe)) return;
            AppId.Launch(it.Lnk ?? it.Exe);
            return;
        }
        IntPtr fg = Native.GetForegroundWindow();
        if (wins.Contains(fg) && wins.Count == 1 && !Native.IsIconic(fg)) { Zoom.Minimize(fg, IconRect(it)); return; }
        // several windows: cycle to the one after the current foreground
        int i = wins.IndexOf(fg); IntPtr target = wins[(i + 1) % wins.Count];
        if (Native.IsIconic(target)) Zoom.Restore(target, IconRect(it), () => Bring(target));
        else Bring(target);
    }

    // the dock icon of the app that owns a window (for minimize animations), or null if it has none in the dock
    public Zoom.RECT? IconFor(IntPtr w)
    {
        string exe; if (!OpenWindows().TryGetValue(w, out exe)) return null;
        return IconOf(exe);
    }
    public Zoom.RECT? IconOf(string exe)
    {
        var it = items.FirstOrDefault(x => Has(x, exe));
        if (it == null || !it.Img.IsVisible) return null;
        return IconRect(it);
    }

    // the icon's rectangle on screen in pixels (the dock is turned on the sides, so take the corners' min and max)
    static Zoom.RECT IconRect(Item it)
    {
        Point a = it.Img.PointToScreen(new Point(0, 0)), b = it.Img.PointToScreen(new Point(it.Img.ActualWidth, it.Img.ActualHeight));
        return new Zoom.RECT { Left = (int)Math.Min(a.X, b.X), Top = (int)Math.Min(a.Y, b.Y), Right = (int)Math.Max(a.X, b.X), Bottom = (int)Math.Max(a.Y, b.Y) };
    }

    // Brings a window forward, the way Alt+Tab does if the plain way didn't work. Never starts the app again: that made a second window.
    public static void Bring(IntPtr w)
    {
        if (Native.IsIconic(w)) Native.Restore(w); Native.Front(w);
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        t.Tick += (s, e) => { t.Stop(); if (Native.IsIconic(w)) Native.SwitchToThisWindow(w, true); };
        t.Start();
    }

    // Remembers the taskbar's original state in a file, so a crash can still be undone on the next start or by undo.ps1.
    static void HideTaskbar(bool hide)
    {
        if (Soak.On) return;
        // Auto-hide frees the taskbar's screen strip; hiding its window stops it popping up for flashing apps.
        IntPtr tray = Native.FindWindow("Shell_TrayWnd", null);
        var d = new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = tray };
        Second(hide); if (hide && Under(tray))
        {
            Native.ShowWindow(tray, Native.SW_HIDE);   // first: the window goes at once, the slow auto-hide change follows
            if (!File.Exists(StateFile)) File.WriteAllText(StateFile, ((int)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref d)).ToString());
            d.lParam = (IntPtr)Native.ABS_AUTOHIDE;
            Native.SHAppBarMessage(Native.ABM_SETSTATE, ref d);
            Native.ShowWindow(tray, Native.SW_HIDE);
        }
        else
        {
            Native.ShowWindow(tray, Native.SW_SHOWNA);   // also when the dock lives on another monitor: this one keeps its bar
            int st; if (!File.Exists(StateFile) || !int.TryParse(File.ReadAllText(StateFile), out st)) return;
            d.lParam = (IntPtr)st; File.Delete(StateFile);
            Native.SHAppBarMessage(Native.ABM_SETSTATE, ref d);
        }
    }

    // Explorer re-shows the taskbar now and then (Start menu, explorer restart).
    static void KeepTaskbarHidden()
    {
        IntPtr tray = Native.FindWindow("Shell_TrayWnd", null);
        if (tray != IntPtr.Zero && Native.IsWindowVisible(tray) && Under(tray) || Wrong()) TaskbarAsync(true);
    }
}

static class Shortcut
{
    // Any target (documents too), for Windows' Recent folder.
    public static string AnyTarget(string lnk)
    {
        try
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var sc = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            string t = (string)sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null);
            return string.IsNullOrEmpty(t) ? null : t;
        }
        catch (Exception) { return null; }
    }

    public static string Target(string lnk)
    {
        try
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var sc = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            string t = (string)sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null);
            return string.IsNullOrEmpty(t) || !t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? null : t;
        }
        catch (Exception) { return null; }
    }
}

// Large, alpha-correct icons from the shell (same images Explorer shows).
static class ShellIcon
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbmp); }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellItemImageFactory f);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int size, ref BITMAP bm);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    public static BitmapSource Get(string path) { return Get(path, 128); }

    // Same icon at the same size is asked for again on every dock resize and Start menu open: keep it.
    // shortcut: never evicted; it holds one small bitmap per app and size, a few MB at most.
    static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv); void GetParent(out IShellItem p); void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellItem item);

    // Display name of a file or "shell:AppsFolder\..." app (what Start shows).
    public static string Name(string path)
    {
        try { IShellItem it; SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItem).GUID, out it); string n; it.GetDisplayName(0, out n); return n; }
        catch (Exception) { return path; }
    }

    // px = the size it will be shown at on screen, so the shell does the (good) scaling instead of WPF.
    public static BitmapSource Get(string path, int px)
    {
        if (path == null) return null;
        BitmapSource hit; string key = px + "|" + path;
        if (cache.TryGetValue(key, out hit)) return hit;
        return cache[key] = Load(path, px);
    }

    // What Explorer shows as a thumbnail (a photo, a video's frame, a PDF's first page), or null. Slow: never on the UI thread.
    public static BitmapSource Thumb(string path, int px) { return Load(path, px, 0x8); }   // THUMBNAILONLY

    public static BitmapSource Fresh(string path, int px) { return Load(path, px); }   // asked again each time: the Recycle Bin changes its picture

    static BitmapSource Load(string path, int px, int how = 0x4)   // ICONONLY, exact size
    {
        IntPtr hbmp = IntPtr.Zero;
        try
        {
            IShellItemImageFactory f;
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
            if (f.GetImage(new SIZE { cx = px, cy = px }, how, out hbmp) != 0) return null;
            var bm = new BITMAP(); GetObject(hbmp, Marshal.SizeOf(typeof(BITMAP)), ref bm);
            if (bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32) return null;
            int stride = bm.bmWidthBytes, h = Math.Abs(bm.bmHeight);
            var bits = new byte[stride * h]; Marshal.Copy(bm.bmBits, bits, 0, bits.Length);
            bool anyAlpha = false; for (int i = 3; i < bits.Length; i += 4) if (bits[i] != 0) { anyAlpha = true; break; }
            if (anyAlpha) Defringe(bits, bm.bmWidth, h, stride);
            BitmapSource src = BitmapSource.Create(bm.bmWidth, h, 96, 96, anyAlpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, bits, stride);
            if (how != 0x8) src = new TransformedBitmap(src, new ScaleTransform(1, -1));   // icons come with the bottom row first, thumbnails with the top one; the header of both says the same
            src.Freeze();
            return src;
        }
        catch (Exception) { return null; }
        finally { if (hbmp != IntPtr.Zero) DeleteObject(hbmp); }
    }

    // Removes the light halo many app icons have on their soft edge (made for white backgrounds).
    // Each half-transparent edge pixel that is clearly lighter than the solid icon next to it takes that solid colour
    // (same transparency, so the edge stays smooth); faint light specks with nothing solid nearby are dropped.
    // Works on premultiplied BGRA, as the shell returns it.
    public static void Defringe(byte[] p, int w, int h, int stride)
    {
        var src = (byte[])p.Clone();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4, a = src[i + 3];
                if (a == 0 || a >= 250) continue;
                double b = src[i] * 255.0 / a, g = src[i + 1] * 255.0 / a, r = src[i + 2] * 255.0 / a;
                double lum = 0.299 * r + 0.587 * g + 0.114 * b;
                int best = -1, bestD = int.MaxValue;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int j = ny * stride + nx * 4, d = dx * dx + dy * dy;
                        if (src[j + 3] >= 250 && d < bestD) { bestD = d; best = j; }
                    }
                if (best < 0)
                {
                    if (a < 48 && lum > 200) p[i] = p[i + 1] = p[i + 2] = p[i + 3] = 0;   // stray halo speck
                    continue;
                }
                double nLum = 0.299 * src[best + 2] + 0.587 * src[best + 1] + 0.114 * src[best];
                if (lum < nLum + 40) continue;   // edge is not lighter than the icon: real detail, keep it
                for (int c = 0; c < 3; c++) p[i + c] = (byte)(src[best + c] * a / 255);
            }
    }
}

// Live window thumbnails above a dock icon (DWM draws them; nothing is captured or stored). Click one to switch.
class Preview : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref PROPS p);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out PSIZE s);
    [StructLayout(LayoutKind.Sequential)] struct PSIZE { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct PROPS { public int dwFlags; public Native.RECT rcDestination, rcSource; public byte opacity; public bool fVisible, fSourceClientAreaOnly; }
    const double TW = 220, TH = 140, Pad = 10, Label = 22;
    readonly List<IntPtr> thumbs = new List<IntPtr>();
    readonly Canvas canvas = new Canvas();
    readonly DispatcherTimer hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
    IntPtr me;

    public Preview()
    {
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        Background = UI.Panel; Content = canvas;   // not layered: DWM thumbnails need a normal window
        SourceInitialized += (s, e) => { me = new WindowInteropHelper(this).Handle; Native.MakeToolWindow(me, true); int round = 2; DwmSetWindowAttribute(me, 33, ref round, 4); };   // Windows 11 rounded corners
        hideTimer.Tick += (s, e) => { hideTimer.Stop(); if (!IsMouseOver) Hide(); };
        MouseLeave += (s, e) => HideSoon();
        MouseEnter += (s, e) => hideTimer.Stop();
    }

    public void KeepOpen() { if (IsMouseOver) hideTimer.Stop(); }
    public void HideSoon() { hideTimer.Stop(); hideTimer.Start(); }

    public new void Hide() { Clear(); base.Hide(); }

    void Clear() { foreach (var t in thumbs) DwmUnregisterThumbnail(t); thumbs.Clear(); canvas.Children.Clear(); }

    // G-Notch runs without a window most of the time, so there is nothing to picture: what you would open it for is here instead
    public void ShowSelf(double centerPx, double topPx)
    {
        hideTimer.Stop(); At(1, centerPx, topPx); Clear(); Self();
    }
    internal void Self()
    {
        var name = UI.Text(App.Name + " is running", 11.5, UI.White, FontWeights.Normal); Canvas.SetLeft(name, Pad); Canvas.SetTop(name, Pad - 2); canvas.Children.Add(name);
        var all = new[] { Tuple.Create("\uE713", "Settings", (Action)ConfigWindow.ShowOrFocus), Tuple.Create("\uE737", "Open the notch", (Action)App.ShowNotch), Tuple.Create("\uE9E9", "Control Center", (Action)(() => App.Open(new ControlCenter()))), Tuple.Create("\uE721", "Search", (Action)(() => App.Open(new SearchPanel()))) };
        for (int i = 0; i < all.Length; i++)
        {
            var a = all[i]; var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var g = UI.Glyph(a.Item1, 19, UI.Accent); g.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(g);
            var t = UI.Text(a.Item2, 11, UI.White, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(t);
            var b = UI.Clickable(s, 12, () => { Hide(); a.Item3(); }, null); b.Background = UI.Tile; b.Width = (TW - 8) / 2; b.Height = (TH - 8) / 2; Canvas.SetLeft(b, Pad + i % 2 * (b.Width + 8)); Canvas.SetTop(b, Pad + Label + i / 2 * (b.Height + 8)); canvas.Children.Add(b);
        }
    }
    void At(int cards, double centerPx, double topPx)
    {
        double k = Scr.K;
        Width = cards * (TW + Pad) + Pad; Height = TH + Label + Pad * 2;
        Left = Math.Max(Scr.L + 4, Math.Min(Scr.R - Width - 4, centerPx / k - Width / 2));
        Top = topPx / k - Height - 14;
        if (Settings.DockSide != 0) DockBar.PlaceBeside(this);
        if (!IsVisible) Show();
    }

    public void ShowFor(List<IntPtr> wins, double centerPx, double topPx)
    {
        hideTimer.Stop(); double k = Scr.K;
        At(wins.Count, centerPx, topPx); Clear();
        for (int i = 0; i < wins.Count; i++)
        {
            IntPtr w = wins[i]; IntPtr th;
            double x = Pad + i * (TW + Pad);
            var sb = new System.Text.StringBuilder(120); Native.GetWindowText(w, sb, 120);
            var label = UI.Text(sb.ToString(), 11.5, UI.White, FontWeights.Normal); label.Width = TW - 28;
            Canvas.SetLeft(label, x); Canvas.SetTop(label, Pad - 2); canvas.Children.Add(label);
            var hit = new Border { Width = TW, Height = TH + Label, Background = Brushes.Transparent, Cursor = Cursors.Hand, CornerRadius = new CornerRadius(8) };
            hit.MouseEnter += (s, e) => hit.Background = UI.Hover; hit.MouseLeave += (s, e) => hit.Background = Brushes.Transparent;
            hit.MouseLeftButtonUp += (s, e) => { Hide(); DockBar.Bring(w); };
            hit.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true; var at = PointToScreen(e.GetPosition(this)); string exe; DockBar.OpenWindows().TryGetValue(w, out exe); Hide(); bool big = Native.IsZoomed(w), small = Native.IsIconic(w);
                var m = new PopMenu(at.X / k, at.Y / k).Header(sb.ToString()).Item("\uE8A7", "Open", () => DockBar.Bring(w));
                if (!small) m.Item("\uE921", "Minimize", () => Native.Minimize(w));
                Park.Offer(m, w);
                m.Item(big ? "\uE923" : "\uE922", big ? "Restore size" : "Maximize", () => { if (big) Native.Restore(w); else Native.Maximize(w); Native.SetForegroundWindow(w); }).Line().Item("\uE711", "Close window", () => DockBar.CloseWindow(w)); App.Open(m);
            };
            Canvas.SetLeft(hit, x); Canvas.SetTop(hit, Pad - 4); canvas.Children.Add(hit);
            var x_ = UI.IconButton("\uE711", 10.5, () => { var rest = wins.Where(o => o != w).ToList(); if (rest.Count == 0) Hide(); else ShowFor(rest, centerPx, topPx); DockBar.CloseWindow(w); }, "Close"); System.Windows.Automation.AutomationProperties.SetName(x_, "Close " + sb);
            Canvas.SetLeft(x_, x + TW - 22); Canvas.SetTop(x_, Pad - 5); canvas.Children.Add(x_);
            if (DwmRegisterThumbnail(me, w, out th) != 0) continue;
            thumbs.Add(th);
            PSIZE src; DwmQueryThumbnailSourceSize(th, out src);
            double scale = Math.Min(TW / Math.Max(1, src.x), TH / Math.Max(1, src.y));
            double dw = src.x * scale, dh = src.y * scale, dx = x + (TW - dw) / 2, dy = Pad + Label + (TH - dh) / 2;
            var p = new PROPS { dwFlags = 0x1 | 0x4 | 0x8 | 0x10, opacity = 255, fVisible = true, fSourceClientAreaOnly = false,
                rcDestination = new Native.RECT { Left = (int)(dx * k), Top = (int)(dy * k), Right = (int)((dx + dw) * k), Bottom = (int)((dy + dh) * k) } };
            DwmUpdateThumbnailProperties(th, ref p);
        }
    }
}