using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;

// The settings window. It follows Windows' light or dark mode and your colour (see Skin), and is built from the parts in ConfigKit.cs.
class ConfigWindow : Window
{
    static ConfigWindow open;
    // Germu's dock icon: first click opens (or brings forward) the window; a click while it's the
    // window in front minimizes it (Windows' own shrink-to-taskbar animation). Like clicking an app's taskbar button.
    static DateTime lostFocusAt = DateTime.MinValue;
    public static void Toggle()
    {
        bool inFront = open != null && open.IsLoaded && open.WindowState != WindowState.Minimized
            && (open.IsActive || DateTime.Now - lostFocusAt < TimeSpan.FromMilliseconds(400));   // the dock click itself may have taken focus a moment ago
        if (inFront) open.Tuck(); else ShowOrFocus();
    }
    void Tuck() { var icon = App.DockIcon(); if (icon == null) WindowState = WindowState.Minimized; else Zoom.Minimize(new WindowInteropHelper(this).Handle, icon.Value); }
    bool closing;

    public static void ShowOrFocus()
    {
        if (open == null || !open.IsLoaded) { open = new ConfigWindow(); open.Deactivated += (s, e) => lostFocusAt = DateTime.Now; Zoom.Open(open, App.DockIcon()); return; }
        IntPtr w = new WindowInteropHelper(open).Handle; Action front = () => { if (Native.IsIconic(w)) Native.Restore(w); open.Activate(); Native.SetForegroundWindow(w); }; var icon = App.DockIcon();
        if (Native.IsIconic(w) && icon != null) Zoom.Restore(w, icon.Value, front); else front();
    }
    public static void OpenPage(string title) { ShowOrFocus(); open.Go(open.sections.FindIndex(x => x.Title == title)); }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

    class Section { public string Glyph, Title, Sub, Words = ""; public Action<StackPanel> Build; public Border Nav; public bool Screen; }
    readonly List<Section> sections = new List<Section>();
    readonly StackPanel page = new Spread { Margin = new Thickness(32, 26, 32, 32) };
    readonly ScrollViewer scroller;
    int shown = -1;
    Action leave;   // what the page on show wants undone when you leave it

    public ConfigWindow()
    {
        Title = App.Name + " " + App.Version; Width = 960; Height = 680; MinWidth = 760; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Card.For(this); Skin.Refresh(); Background = Skin.Back; Foreground = Skin.Text; FontFamily = UI.Font;
        try { Icon = BitmapFrame.Create(new Uri(Path.Combine(Wallpaper.Root, "germu.ico"))); } catch (Exception) { }

        // light or dark with Windows, and your colour while the window is open
        Action tint = () => { Skin.Refresh(); TitleBar(); };
        UserPreferenceChangedEventHandler mode = (s, e) => { if (e.Category == UserPreferenceCategory.General) Dispatcher.BeginInvoke(tint); };
        SystemEvents.UserPreferenceChanged += mode; Theme.Changed += tint;
        SourceInitialized += (s, e) =>
        {
            TitleBar(); HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook((IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
            { if (msg == 0x112 && ((int)wp & 0xFFF0) == 0xF020 && App.DockIcon() != null) { handled = true; Tuck(); } return IntPtr.Zero; });   // its minimize button: into the dock too
        };
        Closing += (s, e) => { if (!closing && IsLoaded && Zoom.Close(this, App.DockIcon(), () => { closing = true; Close(); })) e.Cancel = true; };
        Closed += (s, e) => { SystemEvents.UserPreferenceChanged -= mode; Theme.Changed -= tint; if (leave != null) leave(); leave = null; };

        Action<string, string, string, bool, string, Action<StackPanel>> add = (g, t, sub, screen, words, build) => sections.Add(new Section { Glyph = g, Title = t, Sub = sub, Screen = screen, Words = words, Build = build });
        add("\uE80F", "General", "", false, "screen monitor display second startup battery charger standby idle on off guide data update version download new release", General);
        add("\uE790", "Appearance", "Your colour and the notch's surface.", false, "theme surface glass acrylic white black graphite rose lavender peach sakura candy colour color accent wheel brightness dark light mode night sunset movement motion animation calm spring", Appearance);
        add("\uE8D6", "Music and lyrics", "What plays along on your desktop and in the notch.", false, "template orbit edge glow microdots vinyl cassette tape half record cascade stage video youtube lyrics kinetic fisheye code messages constellation clock highlighter poster liked favourite songs spotify chrome helper extension layout player source hidden never show", MusicPage);
        add("\uE8EA", "Phone sharing", "Send photos and files from your phone, or use it as a remote.", false, "iphone android wifi qr code remote trackpad effects rainbow aurora portal meteor volcano wave goal plane germu fetch dig balloons firewall", PhonePage);
        add("\uE737", "Notch", "The island at the top of your screen.", true, "park parked windows breaks eyes rest stand virtual desktops shake files shelf private screen share sharing record hide typing language script progress classic minimal style germu mascot size floating thin alerts volume notifications privacy camera microphone meeting calendar downloads headphones call game", Notch);
        add("\uE71D", "Dock", "The app bar on the edge of your screen.", true, "taskbar glass zoom icon size position recent autohide start menu drawer search", Dock);
        add("\uE8A9", "Widgets", "Cards on your desktop, under your apps.", true, "widget system monitor calendar weather clock music quick actions notes battery custom html web world city cities prayer salat", WidgetsPage);
        add("\uE774", "World clock", "The time in your country and anywhere else.", true, "world clock time zone country city cities timezone local utc", ClocksPage);
        add("\uE91B", "Wallpaper and clock", "What is behind your icons.", true, "wallpaper photo live video wikimedia ascii date time clock crystal flip analog stacked words ring neon month layout drag resize", Looks);
        add("\uE916", "Focus and health", "Timer, water, reminders and daily tasks.", true, "focus shield distract veil block screen time apps used today pomodoro break water glasses reminder reminders daily task tasks routine repeat", Focus);
        add("\uE765", "Shortcuts", "", true, "keys keyboard mouse hotkeys hot corners corner own record paste text snippet open app web alt drag move resize window", Keys);
        add("\uE946", "About", "", true, "version services remove undo", About);

        ThinBars(this);
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(222) }); root.ColumnDefinitions.Add(new ColumnDefinition());
        root.Children.Add(Glow(1, 0, .75, .65, .26)); root.Children.Add(Glow(0, 1, .6, .6, .16));   // your colour, softly in two corners

        var side = new StackPanel { Margin = new Thickness(12, 16, 12, 14) };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 16) }; brand.Children.Add(UI.PrismLogo(42));
        var name = Set.T("Notch", 17, true, null); name.Margin = new Thickness(10, 0, 0, 0); brand.Children.Add(name); side.Children.Add(brand);

        // search: hides entries whose title, text or keywords don't match; Enter opens the first match
        var find = Set.Input("Search", "", 0); find.Margin = new Thickness(0, 0, 0, 10); var box = Set.Box(find); side.Children.Add(find);
        var head = Set.T("On your screen", 11.5, true, Skin.Soft); head.Margin = new Thickness(11, 12, 0, 6);
        box.TextChanged += (s, e) => { string q = box.Text.Trim().ToLowerInvariant(); foreach (var sc in sections) sc.Nav.Visibility = Matches(sc, q) ? Visibility.Visible : Visibility.Collapsed; head.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
        box.KeyDown += (s, e) => { if (e.Key != System.Windows.Input.Key.Enter) return; int hit = sections.FindIndex(sc => sc.Nav.Visibility == Visibility.Visible); if (hit >= 0) Go(hit); };
        for (int i = 0; i < sections.Count; i++)
        {
            int n = i; if (sections[i].Screen && !sections[i - 1].Screen) side.Children.Add(head);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(11, 7, 11, 8) };
            var gl = UI.Glyph(sections[i].Glyph, 15, Skin.Text); gl.Width = 20; row.Children.Add(gl);
            var tx = Set.T(sections[i].Title, 13.5, false, null); tx.Margin = new Thickness(10, 0, 0, 0); row.Children.Add(tx);
            var nav = Set.Press(row, 10, () => Go(n), null); nav.Margin = new Thickness(0, 0, 0, 1); sections[i].Nav = nav; nav.Hands.On = () => shown == n; side.Children.Add(nav);
        }
        root.Children.Add(new Border { BorderBrush = Skin.Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = new ScrollViewer { Content = side, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden } });
        scroller = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; page.CacheMode = new BitmapCache(Scr.K) { SnapsToDevicePixels = true };   // scrolling moves one picture instead of drawing every letter again
        Grid.SetColumn(scroller, 1); root.Children.Add(scroller);
        KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
        Content = root; Go(0);
    }
    static UIElement Glow(double cx, double cy, double rx, double ry, double strength)
    {
        var mask = new RadialGradientBrush(Color.FromArgb((byte)(255 * strength), 0, 0, 0), Colors.Transparent) { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = rx, RadiusY = ry };
        var r = new Rectangle { Fill = Skin.Glow1, OpacityMask = mask, IsHitTestVisible = false }; Grid.SetColumnSpan(r, 2); return r;
    }
    // a thin rounded scroll bar in the window's own colours
    const string ThinBar = "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'><Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>"
        + "<Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='{DynamicResource bar}' CornerRadius='3' Margin='2,3'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
    // its brush is a copy: a style freezes the brush it is given, and a frozen Skin.Track made every later colour change fail
    internal static void ThinBars(Window w)
    {
        Action bar = () => w.Resources["bar"] = new SolidColorBrush(Skin.Track.Color); bar(); Skin.Changed += bar; w.Closed += (s, e) => Skin.Changed -= bar;
        w.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = System.Windows.Markup.XamlReader.Parse(ThinBar);
    }
    void TitleBar() { TitleBar(this); }
    internal static void TitleBar(Window w)
    {
        var h = new WindowInteropHelper(w).Handle; if (h == IntPtr.Zero) return;
        int on = Skin.Dark ? 1 : 0; DwmSetWindowAttribute(h, 20, ref on, 4); var c = Skin.Back.Color; int bgr = c.R | c.G << 8 | c.B << 16; DwmSetWindowAttribute(h, 35, ref bgr, 4);   // the title bar joins the window
    }

    void Go(int i)
    {
        if (i < 0) return; if (leave != null) leave(); leave = null;
        bool same = i == shown; double at = scroller.VerticalOffset; shown = i;
        foreach (var s in sections) { bool on = s == sections[i]; s.Nav.Background = on ? Skin.Line : Brushes.Transparent; var kids = ((StackPanel)s.Nav.Child).Children; ((TextBlock)kids[0]).Foreground = on ? Skin.Pick : Skin.Text; ((TextBlock)kids[1]).FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal; }
        int held = same ? Hands.All(page).ToList().IndexOf(System.Windows.Input.Keyboard.FocusedElement as FrameworkElement) : -1;   // built again: the keyboard stays where it was
        page.Children.Clear();
        page.Children.Add(Set.T(sections[i].Title, 25, true, null)); var sub = Set.T(sections[i].Sub, 13, false, Skin.Soft); sub.Margin = new Thickness(0, 3, 0, 16); page.Children.Add(sub);
        sections[i].Build(page);
        if (held >= 0) { page.UpdateLayout(); var again = Hands.All(page).ElementAtOrDefault(held); if (again != null) again.Focus(); }
        if (same) scroller.ScrollToVerticalOffset(at);
        else
        {
            scroller.ScrollToTop(); if (!SystemParameters.ClientAreaAnimation) return;
            var up = new TranslateTransform(); if (Motions.Full) page.RenderTransform = up; else page.RenderTransform = null; var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            up.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease }); page.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        }
    }
    internal static void Page(string title, double down) { ShowOrFocus(); open.Go(open.sections.FindIndex(x => x.Title == title)); open.UpdateLayout(); open.scroller.ScrollToVerticalOffset(down); }   // for tests
    void Again() { Go(shown); }

    const string NatureSays = "Free videos from Wikimedia Commons, checked by Microsoft Defender. It pauses while windows cover the desktop.";
    // The button is the progress bar: it fills while the video comes, ticks when it is on the desktop, and is ready for the next one.
    internal static Border VideoButton(Action set)
    {
        var says = Set.T("", 12.5, true, Skin.OnPick); says.TextWrapping = TextWrapping.NoWrap; says.HorizontalAlignment = HorizontalAlignment.Center; var icon = UI.Glyph("", 12, Skin.OnPick); icon.Margin = new Thickness(0, 1, 7, 0);
        var up = new TranslateTransform(); var face = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 7, 14, 7), RenderTransform = up, Children = { icon, says } };
        var size = new ScaleTransform(0, 1); var fill = new Border { Background = Skin.OnPick, Opacity = .2, RenderTransform = size }; var box = new Grid { ClipToBounds = true, Children = { fill, face } }; box.SizeChanged += (s, e) => box.Clip = new RectangleGeometry(new Rect(0, 0, box.ActualWidth, box.ActualHeight), 10, 10);
        var b = Set.Press(box, 10, () => { if (!Scene.Fetching) Scene.NextVideo(); }, null); b.Background = Skin.Pick; b.Margin = new Thickness(0, 0, 8, 0); b.Width = 180; string was = null;
        var rest = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        Action show = () =>
        {
            string st = Scene.Step; if (st == "" && Scene.Fetching) st = "look"; bool busy = st == "look" || st == "load" || st == "check", end = st == "set" || st == "none" || st == "fail"; rest.Stop(); if (end) rest.Start();
            says.Text = st == "look" ? "Finding a video\u2026" : st == "load" ? "Downloading " + Math.Round(Scene.Part * 100) + "%" : st == "check" ? "Checking it\u2026" : st == "set" ? "Set as wallpaper" : st == "none" ? "None found" : st == "fail" ? "Try again" : "Next video";
            icon.Text = st == "set" ? "\uE73E" : busy ? "\uE896" : st == "fail" ? "\uE72C" : ""; icon.Visibility = icon.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; b.Cursor = busy ? null : System.Windows.Input.Cursors.Hand;
            double to = st == "load" ? Scene.Part : st == "check" ? 1 : 0; if (SystemParameters.ClientAreaAnimation) size.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); else { size.BeginAnimation(ScaleTransform.ScaleXProperty, null); size.ScaleX = to; }
            if (was != null && was != st && SystemParameters.ClientAreaAnimation) up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(380)) { EasingFunction = new BackEase { Amplitude = .7, EasingMode = EasingMode.EaseOut } }); was = st;
        };
        rest.Tick += (s, e) => { rest.Stop(); if (Scene.Fetching) return; bool now = Scene.Step == "set"; Scene.Step = ""; show(); if (now) set(); }; show(); b.Loaded += (s, e) => { Scene.Moved += show; show(); }; b.Unloaded += (s, e) => { Scene.Moved -= show; rest.Stop(); }; return b;
    }

    // opens every page once, for the self-test: how many opened
    internal static int TryAll() { var w = new ConfigWindow(); int n = 0; for (; n < w.sections.Count; n++) { w.Go(n); foreach (var x in Hands.All(w)) if (Hands.NameOf(x).Length == 0) throw new Exception("no name for the screen reader on " + w.sections[n].Title); } if (w.leave != null) w.leave(); w.leave = null; w.Close(); return n; }

    // every page, light and dark, as pictures (GermuNotch.exe --render <folder>)
    public static void Pictures(string dir, Action<Window, double, string> snap)
    {
        foreach (bool dark in new[] { false, true })
        {
            Skin.Force = dark;
            for (int i = 0; i < 11; i++) { var w = new ConfigWindow(); w.Go(i); w.page.BeginAnimation(OpacityProperty, null); w.page.RenderTransform = null; w.page.Margin = new Thickness(32, 26, 32, 32); ((Grid)w.Content).Background = Skin.Back; snap(w, 960, Path.Combine(dir, "settings-" + (dark ? "dark-" : "light-") + i.ToString("00") + ".png")); w.Close(); }
        }
        Skin.Force = null;
    }

    static bool Matches(Section sc, string q)
    {
        string all = (sc.Title + " " + sc.Sub + " " + sc.Words).ToLowerInvariant(); return q.Split(' ').All(w => all.Contains(w));
    }
    static void Open(string target) { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }

    // Windows' file picker on a thread of its own: shell add-ons (OneDrive, Google Drive) can keep it on "Working on it…"
    // for a long time, and on Germu's busy UI thread it could stall for good. The answer comes back on the UI thread.
    void Pick(string title, string filter, Action<string> done, string from = null)   // from: opens there, and gives a shortcut itself instead of what it points to
    {
        var t = new System.Threading.Thread(() =>
        {
            var d = new OpenFileDialog { Title = title, Filter = filter, InitialDirectory = from, DereferenceLinks = from == null };
            string file = d.ShowDialog() == true ? d.FileName : null;
            if (file != null) Dispatcher.BeginInvoke(new Action(() => done(file)));
        });
        t.SetApartmentState(System.Threading.ApartmentState.STA); t.IsBackground = true; t.Start();
    }

    void Keep_()
    {
        var t = new System.Threading.Thread(() =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = "Where should the copy go?", Filter = "G-Notch copy (*.zip)|*.zip", FileName = "G-Notch " + DateTime.Today.ToString("yyyy-MM-dd") + ".zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }; if (d.ShowDialog() != true) return; string bad = null; try { Backup.Save(d.FileName); } catch (Exception e) { bad = e.Message; App.Log("copy of the data: " + bad); }
            Dispatcher.BeginInvoke(new Action(() => Osd.Show(bad == null ? "\uE73E" : "\uE783", bad == null ? "Copy saved" : "The copy could not be saved", -1)));
        }); t.SetApartmentState(System.Threading.ApartmentState.STA); t.IsBackground = true; t.Start();
    }

    // ---- start with Windows (the same HKCU Run entry undo.ps1 removes) ----
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool StartsWithWindows
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("GermuNotch") != null; }
    }
    internal static void SetStartup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) k.SetValue("GermuNotch", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\" --startup");
            else k.DeleteValue("GermuNotch", false);
        }
        // the sign-in task is the reliable trigger (Windows sometimes skips Run entries)
        Process.Start(new ProcessStartInfo("schtasks.exe", "/Change /TN GermuNotch " + (on ? "/ENABLE" : "/DISABLE")) { CreateNoWindow = true, UseShellExecute = false });
    }

    // ---- pages ----
    void General(StackPanel p)
    {
        var c = Set.Card(p);
        Set.Row(c, App.FullName, "Notch, dock and shortcuts. Off, Windows' own taskbar and volume pop-up are back and the app waits in the tray.", Set.Switch(Settings.Enabled, App.SetEnabled));
        Set.Row(c, "Start when I sign in", null, Set.Switch(StartsWithWindows, SetStartup));
        Set.Row(c, "Keep everything running on battery", "Wallpaper, music and lyrics on the desktop go on when the charger is out. Uses a little more battery.", Set.Switch(Wallpaper.KeepsRunning(), Wallpaper.KeepRunning));
        Set.Row(c, "Standby by itself", "The full-screen clock, once nobody has touched the PC for this long. Not over a video, a call or a full-screen app.", Set.Choice(new[] { "Off", "3 min", "5", "10", "20" }, Math.Max(0, Array.IndexOf(AutoStandby.Minutes, Settings.Num("standby.after", 0))), n => Settings.Set("standby.after", AutoStandby.Minutes[n])));
        ScreenMap.Card(p);
        p.Children.Add(Set.Head("Help and data")); c = Set.Card(p);
        Set.Row(c, "Guide", "Every feature, explained.", Set.Button("Open", () => Open(Path.Combine(Wallpaper.Root, "README.md"))));
        var up = new Border(); var upRow = (DockPanel)Set.Row(c, "Check for updates", " ", up); var upSays = (TextBlock)((StackPanel)upRow.Children[1]).Children[1];
        // "Latest", plain, when there is nothing newer; "Check" in your colour when there is
        Action state = () => { bool more = !string.IsNullOrEmpty(Update.Newer), latest = Update.Newer == ""; up.Child = Set.Button(latest ? "Latest" : "Check", UpdateWindow.Open, more); ((Border)up.Child).Margin = new Thickness(0); upSays.Text = more ? Update.Newer + " is here. You have " + App.Version + "." : latest ? "You have the newest version, " + App.Version + "." : App.Name + " " + App.Version + ". See what changed, and get the newest version."; };
        state(); if (Skin.Force == null) Update.Know().ContinueWith(x => state(), System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        Set.Row(c, "Discover", "Everything " + App.Name + " can do, to look through and to try.", Set.Button("Open", () => App.Open(new DiscoverPanel())));
        Set.Row(c, "All changes", "Every version, by date.", Set.Button("Open", () => Open(Path.Combine(Wallpaper.Root, "CHANGELOG.md"))));
        Set.Row(c, "Your data", "Tasks, notes, reminders and settings, on this PC only.", Set.Button("Open folder", () => Open(Settings.DataDir)));
        Set.Row(c, "Copy of your data", "One file to keep, or to take to another PC. Voice notes are not in it.", Set.Side(Set.Button("Save a copy", () => Keep_()), Set.Button("Bring back", () => Pick("Choose a copy made by G-Notch", "G-Notch copy (*.zip)|*.zip", f =>
        {
            string no = Backup.Wrong(f); if (no != null) { MessageBox.Show(this, no, App.Name); return; } if (MessageBox.Show(this, "Your settings, notes and lists go back to how they are in this copy, and G-Notch starts again. What you have now is kept in data-before.zip in the app folder.", "Bring this copy back?", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK) Backup.Restart(f);
        }))));
        p.Children.Add(Set.Head("Danger zone")); c = Set.Card(p);
        Set.Row(c, "Terminate", "Deletes " + App.FullName + " and everything in it from this PC: the app, your settings, tasks, notes, wallpapers and the start-up entry. Windows gets back its own taskbar, wallpaper and colours. You are asked once more first.", Set.DangerButton("Terminate", () =>
        {
            if (MessageBox.Show(this, Remove.Says, "Delete " + App.FullName + " completely?", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes) Remove.Everything();
        }));
    }

    // Everything about colour in one place: your colour, then the notch's surface.
    void Appearance(StackPanel p)
    {
        p.Children.Add(Set.Head("Your colour"));
        var c = Set.Card(p);
        var wheel = new ColourWheel { Margin = new Thickness(0, 0, 26, 0) }; var name = Set.T("", 17, true, null); var hexLine = Set.T("", 12.5, false, Skin.Soft);
        var dots = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
        Func<string, Color> colour = h => h.Length == 0 ? Colors.White : (Color)ColorConverter.ConvertFromString(h); Func<Color, string> hexOf = col => string.Format("#{0:X2}{1:X2}{2:X2}", col.R, col.G, col.B);
        string picked = Settings.Get("accent.custom", "").Length == 7 ? Theme.DeskInk() : ""; Action<double> bright = null;
        string[] hexes = { "", "#FFFFFF", "#34C759", "#0A84FF", "#5E5CE6", "#BF5AF2", "#FF375F", "#FF9F0A", "#FFD60A", "#64D2FF", "#AC8E68" };
        string[] called = { "Automatic", "White", "Green", "Blue", "Indigo", "Purple", "Pink", "Orange", "Yellow", "Sky", "Sand" };
        Action<string> show = h =>
        {
            foreach (var d in dots) d.Value.BorderBrush = string.Equals(d.Key, h, StringComparison.OrdinalIgnoreCase) ? Skin.Text : (Brush)Brushes.Transparent;
            int k = Array.FindIndex(hexes, x => string.Equals(x, h, StringComparison.OrdinalIgnoreCase)); name.Text = k >= 0 ? called[k] : "Your own colour";
            hexLine.Text = h.Length == 0 ? Wallpaper.On ? "The notch follows your wallpaper, the desktop is white." : "The notch has Windows' accent colour." : h.ToUpperInvariant();
        };
        Action<string> keep = h => { picked = h; show(h); Theme.Keep(h); };
        var row = new WrapPanel { Margin = new Thickness(-3, 14, 0, 12) };
        for (int i = 0; i < hexes.Length; i++)
        {
            string h = hexes[i];
            var face = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Margin = new Thickness(3), BorderBrush = Skin.Track, BorderThickness = new Thickness(1) };
            face.Background = h.Length == 0 ? (Brush)new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(120, 200, 255), 0), new GradientStop(Color.FromRgb(230, 130, 220), .5), new GradientStop(Color.FromRgb(255, 190, 110), 1) }, 45) : new SolidColorBrush(colour(h));
            var ring = Set.Press(face, 17, () => { wheel.Colour = colour(h); keep(h); if (bright != null) bright(wheel.Bright); }, called[i]);
            ring.BorderThickness = new Thickness(2); ring.Margin = new Thickness(0, 0, 1, 3); dots[h] = ring; row.Children.Add(ring);
        }
        wheel.Colour = colour(picked); show(picked);
        wheel.Trying += col => { show(hexOf(col)); Theme.Try(hexOf(col)); }; wheel.Picked += col => keep(hexOf(col)); wheel.Left += () => { show(picked); Theme.Try(null); };
        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; right.Children.Add(name); right.Children.Add(hexLine); right.Children.Add(row);
        var slot = new ContentControl { Focusable = false }; bright = v => { slot.Content = Set.Slide(v, .1, 1, .01, x => Math.Round(x * 100) + "%", x => wheel.Bright = x, x => wheel.Keep()); Hands.Call(slot, "Brightness"); }; bright(wheel.Bright);
        right.Children.Add(Set.T("Brightness", 12.5, true, null)); right.Children.Add(slot);
        var area = new DockPanel { Margin = new Thickness(18) }; DockPanel.SetDock(wheel, System.Windows.Controls.Dock.Left); area.Children.Add(wheel); area.Children.Add(right); Set.Add(c, area);
        p.Children.Add(Set.Note("Move over the wheel to try a colour everywhere, click to keep it. It is used by the notch, dock, panels, desktop clock, music, lyrics, this window" + (Wallpaper.On ? " and Windows' accent colour." : ".")));

        p.Children.Add(Set.Head("Dark and light")); c = Set.Card(p);
        Set.Row(c, "Dark mode by itself", "From sunset to sunrise where your weather is, or from 7 PM to 7 AM. Change it by hand and it stays so until the next switch.", Set.Choice(new[] { "Off", "Sunset", "7 to 7" }, AutoDark.Mode, n => AutoDark.Mode = n));

        Set.Row(c, "Evening light", "Warmer after sunset, and darker than the screen can go by itself.", Set.Button("Choose", () => App.Open(new EveningPanel())));

        p.Children.Add(Set.Head("Movement")); c = Set.Card(p); Action<bool> sample; var tile = Motions.Sample(out sample);
        Set.Row(c, "How things move", Motions.Any ? "Full has springs. Calm has short, plain fades." : "Windows' animation effects are off, so nothing moves.", Set.Side(tile, Set.Choice(new[] { "Full", "Calm" }, Motions.Calm ? 1 : 0, n => { Settings.Set("motion.calm", n == 1); sample(n == 1); })));

        p.Children.Add(Set.Head("Notch surface"));
        c = Set.Card(p); double f = Settings.Num("notch.bright", 1); var fills = new List<Border>(); int cur = global::Notch.Surface();
        // a little screen with the notch as it will look
        var glyph = UI.Glyph("\uE8D6", 13, UI.White); var time = UI.Text(DateTime.Now.ToString("H:mm"), 13, UI.White, FontWeights.SemiBold);
        var island = new Border { Width = 232, Height = 40, CornerRadius = new CornerRadius(0, 0, 20, 20), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Child = new DockPanel { Margin = new Thickness(16, 0, 16, 0), LastChildFill = false, Children = { glyph, time } } };
        DockPanel.SetDock(time, System.Windows.Controls.Dock.Right);
        var stage = Set.Screen(island); stage.Height = 128; stage.SizeChanged += (s, e) => stage.Clip = new RectangleGeometry(new Rect(0, 0, stage.ActualWidth, stage.ActualHeight + 20), 14, 14); c.Children.Add(stage);
        Action look = () =>
        {
            island.Background = UI.B(global::Notch.Bright(global::Notch.SurfaceFill[cur], f)); var ink = global::Notch.SurfaceLight[cur] ? UI.B(0xFF1E1A22) : UI.White; glyph.Foreground = time.Foreground = ink;
            for (int i = 0; i < fills.Count; i++) fills[i].Background = UI.B(global::Notch.Bright(global::Notch.SurfaceFill[i], f));
        };
        Set.Row(c, "Brightness", "Drag to the middle for the surface's normal colour.", Set.Slide(f, .6, 1.4, .02, x => Math.Abs(x - 1) < .005 ? "Normal" : (x > 1 ? "+" : "\u2212") + Math.Round(Math.Abs(x - 1) * 250) + "%", x => { f = x; look(); }, x => Settings.Set("notch.bright", x)));
        Set.Gallery(p, 4, global::Notch.SurfaceNames, i =>
        {
            var b = new Border { Width = 78, Height = 22, CornerRadius = new CornerRadius(0, 0, 11, 11), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center }; fills.Add(b); return Set.Screen(b);
        }, cur, n => { cur = n; look(); Settings.Set("notch.surface", global::Notch.SurfaceNames[n]); }, .48);
        look(); p.Children.Add(Set.Note("Coloured surfaces, from Rosé to Candy glass, tint the dock and panels too. Light ones turn the notch's text dark."));
    }

    static readonly string[] TplNames = { "Off", "Orbit", "Edge glow", "Microdots", "Vinyl", "Cassette", "Half record", "Cascade", "Stage" };
    static readonly string[] StyleNames = { "Off", "Kinetic", "Fisheye", "Code", "Messages", "Constellation", "Clock line", "Highlighter", "Poster", "Barrel" };
    void MusicPage(StackPanel p)
    {
        if (!Wallpaper.On) p.Children.Add(Set.Note("Music and lyrics on the desktop need Wallpaper from G-Notch, on the page Wallpaper and clock."));
        p.Children.Add(Set.Head("On the desktop"));
        Set.Gallery(p, 3, TplNames, i => i == 0 ? Set.Off("Off") : Set.Thumb("music-" + Scene.Templates[i]), Math.Max(0, Array.IndexOf(Scene.Templates, Settings.Get("music.tpl", "off"))), n =>
        {
            Settings.Set("music.tpl", Scene.Templates[n]); if (Scene.OwnWords) Settings.Set("music.lyrics", true);
        });
        p.Children.Add(Set.Note("Half record, Cascade and Stage sing the words themselves, so the lyric style below steps aside while one of them is on. Stage shows the video when a YouTube, Spotify or Apple Music tab in Chrome is playing one; that needs the Chrome helper below."));
        p.Children.Add(Set.Head("Lyrics on the desktop, word by word"));
        Set.Gallery(p, 3, StyleNames, i => i == 0 ? Set.Off("Off") : Set.Thumb("lyric-" + Scene.Styles[i]), Math.Max(0, Array.IndexOf(Scene.Styles, Settings.Get("music.style", "off"))), n =>
        {
            Settings.Set("music.style", Scene.Styles[n]); if (n > 0) Settings.Set("music.lyrics", true);
        });
        LayoutRow(Set.Card(p));
        p.Children.Add(Set.Head("Player")); var pl = Set.Card(p); var ids = new List<string> { "" }; ids.AddRange(Media.Players()); string chosen = Media.Follow;
        Action<string> line = id => Set.Row(pl, id == "" ? "Whichever plays" : Sources.Name(id), id == "" ? "Windows picks the one you used last." : "The notch stays with it while it is open." , id == chosen ? (UIElement)Set.T("Followed", 12.5, true, Skin.Pick) : Set.Button("Follow", () => { Media.Choose(id); Again(); }));
        foreach (var id in ids) line(id); Sources.Row(pl, Again);
        p.Children.Add(Set.Head("In the notch")); var c = Set.Card(p);
        Set.SwitchRow(c, "Synced lyrics", "The notch widens to each line. Lyrics come from lrclib.net, which gets the song's title, artist and length. Ctrl + scroll shifts them.", "music.lyrics", Settings.Lyrics);
        var sv = Set.Input("http://192.168.1.5:4533", Settings.Get("music.server", ""), 230); sv.Margin = new Thickness(0, 0, 8, 0); TextBlock told = null;
        var sr = (DockPanel)Set.Row(c, "Your own music server", "Navidrome or Jellyfin. The open notch gets a button for it while nothing plays.", Set.Side(sv, Set.Button("Save", () => { string v = Set.Box(sv).Text.Trim(); bool ok = v.Length == 0 || global::Notch.Server(v) != null; told.Text = ok ? "Saved." : "That is not a web address. It starts with http:// or https://."; if (ok) Settings.Set("music.server", v); }))); told = (TextBlock)((StackPanel)sr.Children[1]).Children[1];
        p.Children.Add(Set.Head("Chrome helper")); var card = Set.Card(p); string was = null;
        Action fill = () =>
        {
            string v = Liked.Version; bool old = v.Length > 0 && v != Liked.Newest; string now = v + Liked.Live + old; if (now == was) return; was = now; card.Children.Clear();
            if (v.Length == 0) { Set.Row(card, "Not added yet", "Shows if the song or video is liked, and brings a playing video to the Stage scene. For Spotify, YouTube, YouTube Music, Apple Music and SoundCloud. Chrome only lets you add it yourself, once.", Set.Button("Add to Chrome", HelperSteps, true)); return; }
            var mark = UI.Glyph(old ? "\uE7BA" : "\uE73E", 13, Brushes.White); mark.HorizontalAlignment = HorizontalAlignment.Center; mark.VerticalAlignment = VerticalAlignment.Center;
            var round = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = UI.B(old ? 0xFFE08A00 : Liked.Live ? 0xFF1DB954 : 0xFF8A8A92), Child = mark, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            if (old) Set.Row(card, "Added, with an update ready", "Chrome has version " + v + ", " + Liked.Newest + " is here. On Chrome's Extensions page, click the round arrow on the G-Notch helper. From 1.1 on, updates load by themselves.", Set.Side(round, Set.Button("Open Extensions", () => Chrome("chrome://extensions"), true)));
            else Set.Row(card, Liked.Live ? "Added and live" : "Added", Liked.Live ? "The round mark next to the song is green when you have liked it; click it to like or unlike." : "It goes live when Chrome is open.", Set.Side(round, Set.Button("Add again", HelperSteps)));
        };
        fill(); var look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; look.Tick += (s, e) => fill(); look.Start(); var before = leave; leave = () => { look.Stop(); if (before != null) before(); };
    }
    static bool Chrome(string page) { try { Process.Start(new ProcessStartInfo("chrome.exe", page) { UseShellExecute = true }); return true; } catch (Exception) { return false; } }
    void LayoutRow(StackPanel c)
    {
        Set.Row(c, "Place and size", "Hold the clock, music or lyrics on your desktop and drag it. Ctrl + scroll changes its size.", Set.Side(Set.Button("Edit layout", LayoutEditor.Toggle), Set.Button("Reset", DeskLayout.Reset)));
    }
    // Chrome allows no program to add an extension by itself: open the right page and folder, and say the three clicks.
    void HelperSteps()
    {
        string dir = Path.Combine(Wallpaper.Root, "extension"); try { Clipboard.SetText(dir); } catch (Exception) { }
        bool chrome = Chrome("chrome://extensions");
        MessageBox.Show(this, chrome ? "In the Chrome page that opened:\n\n1. Turn on Developer mode (top right).\n2. Click Load unpacked.\n3. Paste the folder (it is copied already) and choose Select Folder.\n\nIf Chrome opened another page, type chrome://extensions in its address bar."
            : "Chrome was not found on this PC. In your browser, open its extensions page and load this folder:\n\n" + dir, App.Name, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    void PhonePage(StackPanel p)
    {
        var c = Set.Card(p);
        Set.Row(c, "Let my phone send files", "Only on your own Wi-Fi, and only a phone that scanned your code. Files land in Downloads, From phone.", Set.Switch(Phone.On, on => Settings.Set("phone.on", on)));
        var live = new StackPanel(); p.Children.Add(live); string was = null;
        Action fill = () =>
        {
            bool rule = Phone.Allowed_(), open_ = Phone.On && Phone.PublicNetwork(); var here = Phone.Devices; string now = Phone.On + "|" + Phone.Url + Phone.Problem + "|" + string.Join(",", here.Select(x => x.Pass + x.Here)) + rule + open_; if (now == was) return; was = now;
            live.Children.Clear(); if (!Phone.On) return;
            if (!rule || open_)
            {
                live.Children.Add(Set.Head("Before the first time")); var todo = Set.Card(live);
                if (!rule) Set.Row(todo, "Windows Firewall keeps phones out", "Lets phones on your own network reach " + App.Name + ", and nothing else. Windows asks you to confirm.", Set.Button("Let phones in", () => Phone.Allow(true), true));
                if (open_) Set.Row(todo, "Your Wi-Fi is set to Public", "If it is your home Wi-Fi, open it in Windows and choose Private network. Leave it Public in a café or hotel.", Set.Button("Open Wi-Fi settings", () => Open("ms-settings:network-wifi"), true));
            }
            live.Children.Add(Set.Head("Connect")); var card = Set.Card(live);
            if (Phone.Url.Length == 0) { Set.Row(card, "Not ready", Phone.Problem, null); return; }
            var qr = new Border { Width = 150, Height = 150, Background = Brushes.White, CornerRadius = new CornerRadius(14), Padding = new Thickness(4) }; global::Notch.Code(qr);
            var t = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(Set.T(Phone.Connected ? "Phone connected" : "Scan with your phone's camera", 16, true, null));
            var s = Set.T("Your phone must be on the same Wi-Fi. The page works on iPhone and Android with nothing to install.", 12.5, false, Skin.Soft); s.Margin = new Thickness(0, 4, 0, 12); t.Children.Add(s);
            t.Children.Add(Set.Side(Set.Button("New code", Phone.NewCode), Set.Button("Open folder", () => { Directory.CreateDirectory(Phone.Folder); Open(Phone.Folder); })));
            var d = new DockPanel { Margin = new Thickness(16) }; DockPanel.SetDock(qr, System.Windows.Controls.Dock.Left); d.Children.Add(qr); d.Children.Add(t); Set.Add(card, d);
            if (here.Length > 0)
            {
                live.Children.Add(Set.Head("Connected")); var list = Set.Card(live);
                foreach (var x in here) { var one = x; Set.Row(list, x.Name, x.Here ? "Its page is open now." : "Its page is asleep.", Set.Button("Disconnect", () => Phone.Disconnect(one))); }
            }
            live.Children.Add(Set.Note("Disconnect ends that phone's session and changes the code. New code shuts out every phone that scanned the old one. Files travel over your own Wi-Fi without encryption, so use it on a network you trust. Each file is checked by Microsoft Defender when it arrives."));
        };
        fill(); var look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; look.Tick += (s, e) => fill(); look.Start(); Phone.Changed += fill; leave = () => { look.Stop(); Phone.Changed -= fill; };

        c = Set.Card(p); Set.SwitchRow(c, "Use my phone as a remote", "Music buttons, trackpad and keyboard on the same page.", "phone.remote", Phone.RemoteOn);
        Set.SlideRow(c, "Send zone", "How close to the left edge of the phone you let go of a photo.", "phone.zone", Settings.Num("phone.zone", 60), 30, 140, 5, x => x < 50 ? "Small" : x < 95 ? "Medium" : "Large", null);
        p.Children.Add(Set.Head("Effect")); c = Set.Card(p);
        Set.SwitchRow(c, "Play an effect when something arrives", "On both screens. Rest the cursor on one to see it move.", "phone.fxon", Settings.Bool("phone.fxon", true));
        foreach (var g in PhoneFx.Groups)
        {
            var names = g.Item2; p.Children.Add(Set.Note(g.Item1 == "Germu" ? "With Germu" : g.Item1));
            Set.Gallery(p, names.Length == 3 ? 3 : 2, names.Select(n => n + ": " + PhoneFx.Says[Array.IndexOf(PhoneFx.Names, n)].ToLowerInvariant()).ToArray(), i => new FxPicture(names[i]), Array.IndexOf(names, PhoneFx.Chosen), i => { Settings.Set("phone.fx", names[i]); PhoneFx.Play(null); Again(); });
        }
    }

    void Notch(StackPanel p)
    {
        p.Children.Add(Set.Head("Style"));
        int now = Array.IndexOf(global::Notch.Styles, global::Notch.Style); Set.Gallery(p, 3, global::Notch.StyleNames, NotchPicture, now, n => { Settings.Set("notch.style", global::Notch.Styles[n]); Again(); }, .6);
        p.Children.Add(Set.Note(global::Notch.StyleSays[now] + (now > 0 ? " Scroll over the open notch to change page." : "")));
        var c = Set.Card(p);
        Set.Row(c, "Show it now", null, Set.Button("Open the notch", App.ShowNotch));
        Set.Row(c, "Size", null, Set.Choice(new[] { "Small", "Medium", "Large", "Extra large" }, Math.Max(0, Array.FindIndex(NotchSizes, x => Math.Abs(x - Settings.NotchSize) < .01)), n => Settings.Set("notch.size", NotchSizes[n])));
        bool thin = !global::Notch.Mini; int rest = Settings.Bool("notch.hide", false) ? 2 : thin && Settings.NotchMinimal ? 1 : 0, over = Settings.Bool("notch.fshide", true) ? 2 : Settings.Bool("notch.thin", false) ? 1 : 0;
        Set.Row(c, "At rest", "Thin and hidden come back when the cursor rests at the top edge.", Set.Choice(thin ? new[] { "Shown", "Thin line", "Hidden" } : new[] { "Shown", "Hidden" }, thin ? rest : rest / 2, n => { if (!thin) n *= 2; Settings.Set("notch.hide", n == 2); if (thin) Settings.Set("notch.minimal", n == 1); }));
        Set.Row(c, "Over full-screen apps", "The thin line is also there over maximized ones.", Set.Choice(new[] { "Shown", "Thin line", "Hidden" }, over, n => { Settings.Set("notch.thin", n == 1); Settings.Set("notch.fshide", n == 2); }));
        Set.SlideRow(c, "Opens after", "How long the cursor rests on the notch, or on the edge of a hidden dock.", "reveal.delay", Settings.RevealDelay, 0, 6, .5, x => x == 0 ? "At once" : x + " s", null);
        Set.Row(c, "Light", "Runs around the notch when something happens. For a message a wave of it goes down the screen.", Set.Choice(Halo.Styles, Math.Max(0, Array.IndexOf(Halo.Styles, Halo.Style)), v => { Settings.Set("halo.style", Halo.Styles[v]); if (v > 0) Halo.Flash(true); }));

        bool bar = global::Notch.Style == "horizon"; p.Children.Add(Set.Head("What shows where")); c = Set.Card(p); var hint = Set.Hint(bar ? "Tap to show or hide. Point at one to see what it is." : "Tap to show or hide. Only Horizon's dock has room for these as well.");
        Action<string, Func<Shown.Spot, bool>, Func<string, bool>, string> put = (lead, can, on, key) => Set.Chips(c, lead, hint, Shown.All.Where(can).Select(x => new Set.Chip { Glyph = x.Glyph, Name = x.Short ?? x.Name, Says = x.Name + (x.Says == null ? "" : ". " + x.Says), On = on(x.Id), Set = v => { Settings.Set(key + x.Id, v); App.PaintDock(); } }));
        put("Notch", x => x.CanTop, Shown.Top, "top."); if (bar) put("Dock", x => x.CanBar, Shown.Bar, "bar."); c.Children.Add(hint);

        p.Children.Add(Set.Head("Germu")); c = Set.Card(p);
        var acts = new StackPanel { Margin = new Thickness(16, 0, 16, 10), Visibility = Visibility.Collapsed };
        Border more = null; more = Set.Button("Her moods", () => { bool on = acts.Visibility != Visibility.Visible; if (on && acts.Children.Count == 0) Looks_(acts); acts.Visibility = on ? Visibility.Visible : Visibility.Collapsed; });
        more.Visibility = Settings.MascotOn ? Visibility.Visible : Visibility.Collapsed;
        Set.Row(c, "Show Germu", "A line of light with two ears. She blinks, follows your cursor, sleeps late at night and turns green while charging.", Set.Side(more, Set.Switch(Settings.MascotOn, on => { Settings.Set("mascot.on", on); more.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) acts.Visibility = Visibility.Collapsed; })));
        c.Children.Add(acts);

        p.Children.Add(Set.Head("Extras")); c = Set.Card(p); hint = Set.Hint("Tap to switch one on or off."); var chips = new List<Set.Chip> {
            Set.Tap("\uE9E9", "Arrange", "Drag a window up to the notch and it opens into layouts. Windows' own bar in that spot is off meanwhile.", "arrange.on", Settings.Bool("arrange.on", true)),
            Set.Tap("\uE7C4", "Switcher", "Alt+Tab shows live pictures of your windows under the notch, in place of Windows' own.", "switch.on", Settings.Bool("switch.on", true)),
            Set.Tap("\uE73F", "Park", "Put a window away in the notch: right-click it in the dock, or drag it up to the notch. It leaves the dock and Alt+Tab until you click its small picture. Off, they all come back.", "park.on", Settings.Bool("park.on", true)),
            Set.Tap("\uE753", "Sky", "Rain, snow, clouds, sun or stars move behind the closed notch, as it is outside. Rests on battery and in games.", "sky.on", Settings.Bool("sky.on", true)),
            Set.Tap("\uE706", "Morning", "Once in the morning: the weather, what is planned and your next big day on one card.", "morning.on", Settings.Bool("morning.on", true)),
            Set.Tap("\uE708", "Recap", "Once in the evening: your day's apps, songs, tasks and water on one card. On Sunday your week.", "recap.on", Settings.Bool("recap.on", true)),
            Set.Tap("\uED1A", "Private", "The notch, dock and their panels are left out of screen shares, screenshots and recordings. You still see them.", "share.hide", Settings.Bool("share.hide", false)),
            Set.Tap("\uE7B8", "Shake", "While you drag files, shake them from side to side and the shelf opens under the cursor.", "shelf.shake", Settings.Bool("shelf.shake", false)) };
        if (!global::Notch.Mini && Settings.MascotOn) chips.Add(Set.Tap("\uE91F", "Dot", "A dot in your colour next to Germu.", "notch.logo", Settings.LogoOn));
        if (global::Notch.Style != "droplet") chips.Add(Set.Tap("\uE737", "Floating", "The notch hangs a little below the top edge, as an island.", "notch.floating", Settings.NotchFloating));
        Set.Chips(c, null, hint, chips); c.Children.Add(hint);

        p.Children.Add(Set.Head("Alerts")); c = Set.Card(p); var tell = Set.Hint("Tap to switch one on or off. Point at one to see what it does."); chips = new List<Set.Chip> {
            Set.Tap("\uE767", "Volume", "Volume, brightness, battery and microphone, in place of Windows' own volume pop-up.", "notch.osd", Settings.Osd),
            Set.Tap("\uEA8F", "Messages", "Windows notifications. Do not disturb is on meanwhile, so nothing pops up twice; everything still waits in the notification centre (Win+N).", "notch.notify", Settings.NotifyOn),
            Set.Tap("\uE8C8", "Codes", "A one-time code in a notification gets a Copy button.", "notch.codes", Settings.Bool("notch.codes", true)),
            Set.Tap("\uE787", "Meetings", "A countdown from 30 minutes before, and a card one minute before. Your classes from Tools, Timetable too.", "meet.on", Settings.Bool("meet.on", true)),
            Set.Tap("\uE7B3", "Breaks", "After 20 minutes at the PC a look into the distance for 20 seconds, after an hour a moment on your feet. Never in full screen, games, calls, meetings, recordings or a focus round.", "breaks.on", Settings.Bool("breaks.on", false)),
            Set.Tap("\uE706", "Air", "Air quality and UV in the forecast, and a card in the morning when either is bad.", "air.on", Settings.Bool("air.on", true)),
            Set.Tap("\uE924", "Screenshots", "A small picture in the lower left corner after each one: pin it on the screen, read its text, keep it or drag it into an app.", "shot.on", Settings.Bool("shot.on", true)),
            Set.Tap("\uE8B9", "Shot line", "Screenshots you did nothing with hang on a cord at the right edge until you take them off: the last five.", "shot.line", ShotLine.On),
            Set.Tap("\uE8C8", "Copies", "What you just copied, in the notch for a moment. Passwords from a password manager are left out.", "copy.echo", Settings.Bool("copy.echo", false)),
            Set.Tap("\uE896", "Downloads", "How much has arrived, and a card when it is done.", "downloads.on", Settings.Bool("downloads.on", true)),
            Set.Tap("\uE7F6", "Earbuds", "The battery of Bluetooth headphones next to yours, and a card when they connect.", "earbuds.on", Settings.Bool("earbuds.on", true)),
            new Set.Chip { Glyph = "\uE88E", Name = "Devices", Says = "Caps Lock and Num Lock, typing language, energy saver, a low battery in your mouse, keyboard, controller or headphones, and a card with Open and Eject when you plug in a drive.", On = Settings.Bool("keys.on", true) || Settings.Bool("usb.on", true) || Settings.Bool("saver.on", true) || Settings.Bool("lang.on", true) || Settings.Bool("gear.on", true), Set = v => { foreach (var k in new[] { "keys.on", "usb.on", "saver.on", "lang.on", "gear.on" }) Settings.Set(k, v); } },
            Set.Tap("\uE701", "Network", "When the internet goes and comes back, and when a VPN connects.", "net.on", Settings.Bool("net.on", true)),
            Set.Tap("\uE7C4", "Desktops", "When you switch to another virtual desktop, they slide past in the notch.", "desktops.on", Settings.Bool("desktops.on", true)),
            Set.Tap("\uE756", "Scripts", "A script can show how far it is: GermuNotch.exe --show \"Backup\" --progress 60. Say --done instead when it has finished.", "show.on", Settings.Bool("show.on", true)),
            Set.Tap("\uE722", "Privacy", "A green dot while an app uses the camera, an orange one for the microphone.", "privacy.dot", Settings.Bool("privacy.dot", true)) };
        if (global::Notch.Mini)
        {
            chips.Add(Set.Tap("\uE717", "Calls", "Call time and a mute button while an app uses your microphone.", "call.on", Settings.Bool("call.on", true)));
            chips.Add(Set.Tap("\uE7FC", "Games", "Processor, graphics, memory and time in a full-screen game.", "game.strip", Settings.Bool("game.strip", true)));
            Func<string> state = () => "Frame rate in games. " + (!Fps.On ? "Off. When you turn it on, Windows asks you to confirm once: only administrators and the group Performance Log Users may read it."
                : Fps.Ready ? "On, for DirectX games." : Fps.Granted ? "Allowed. Sign out of Windows and in again once, and it shows." : "Not allowed yet. Turn it off and on to be asked again.");
            chips.Add(new Set.Chip { Glyph = "\uE9D9", Name = "FPS", Now = state, On = Fps.On, Set = Fps.Switch });
        }
        if (ClaudeCode.Installed || ClaudeCode.On) chips.Add(new Set.Chip { Glyph = "\uE943", Name = "Claude", Says = "Shows when Claude Code is working, is done or needs an answer. This adds a few lines (hooks) to your Claude settings file, and takes them out again when off. It works in sessions you start from then on.", On = ClaudeCode.On,
            Set = v => { if (!ClaudeCode.Switch(v)) MessageBox.Show("Claude Code's settings file could not be changed, so nothing was. The log says why.", App.Name); } });
        Set.Chips(c, null, tell, chips); c.Children.Add(tell);
        var hours = Set.Input("22:00-7:00", Quiet.Hours, 120); hours.Margin = new Thickness(0, 0, 10, 0); var hb = Set.Box(hours); TimeSpan qa, qb; hb.LostFocus += (s, e) => { if (Quiet.Read(hb.Text, out qa, out qb)) Settings.Set("quiet.hours", hb.Text.Trim()); else hb.Text = Quiet.Hours; }; Set.Row(c, "Quiet hours", "No cards between these hours; they wait in the notch's list. Alarms and what you planned still come.", Set.Side(hours, Set.Switch(Settings.Bool("quiet.on", false), v => Settings.Set("quiet.on", v))));
        double[] stays = { .6, 1, 2 }; Set.Row(c, "Messages stay", null, Set.Choice(new[] { "Short", "Normal", "Long" }, Math.Max(0, Array.IndexOf(stays, Settings.Num("note.stay", 1))), n => Settings.Set("note.stay", stays[n])));
        var ics = Set.Input("https://\u2026 .ics", Settings.Get("meet.ics", ""), 250); Border save = null; TextBlock done = null;
        save = Set.Button("Save", () =>
        {
            string v = Set.Box(ics).Text.Trim(); if (v.Length > 0 && !v.StartsWith("https://") && !v.StartsWith("webcal://")) { done.Text = "That is not a calendar address"; return; }   // only real web addresses
            Settings.Set("meet.ics", v); Meetings.Reset(); done.Text = "Saved";
        }); done = (TextBlock)save.Child; ics.Margin = new Thickness(0, 0, 8, 0); Set.Box(ics).TextChanged += (s, e) => done.Text = "Save";
        Set.Row(c, "Online calendar", "For meetings: the secret address (.ics) from Google or Outlook. It stays on this PC.", Set.Side(ics, save)); save.Margin = new Thickness(0); ics.Margin = new Thickness(0, 0, 8, 0);
    }
    static readonly double[] NotchSizes = { .85, 1, 1.15, 1.3 };
    static void Looks_(StackPanel to)
    {
        foreach (var part in new[] { Tuple.Create("By day", Mascot.DayActs), Tuple.Create("At night, 19:00 to 6:00", Mascot.NightActs) })
        {
            to.Children.Add(Set.Head(part.Item1)); var strip = new WrapPanel();
            foreach (var act in part.Item2.Distinct()) strip.Children.Add(new Border { Background = UI.B(0xFF1C1C21), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(4), ToolTip = act.ToString(), Child = new Image { Source = Mascot.Get(act, 0), Width = 48, Height = 40 } });
            to.Children.Add(strip);
        }
    }
    // the notch styles, each open over its own dock, drawn small
    internal static UIElement NotchPicture(int n)
    {
        Brush black = UI.B(0xFF0B0B0F), glass = UI.B(0x90101420); bool hz = n == 2; double w = new double[] { 128, 122, 158, 126, 168, 122 }[n], h = new double[] { 24, 50, 54, 48, 52, 44 }[n], r = new double[] { 12, 17, 14, 24, 17, 10 }[n];
        var inside = new Grid();
        if (n == 0)
        {
            var row = new DockPanel { LastChildFill = false, Margin = new Thickness(9, 0, 10, 0) }; var dog = new Image { Source = Mascot.Get(Mood.Idle, 0), Width = 22, Height = 18 }; var t = UI.Text("10:24", 10, UI.White, FontWeights.SemiBold); DockPanel.SetDock(t, System.Windows.Controls.Dock.Right); row.Children.Add(dog); row.Children.Add(t); inside.Children.Add(row);
        }
        else
        {
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = n == 4 ? HorizontalAlignment.Left : HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(n == 4 ? 9 : 0, hz ? 9 : 6, 0, 0) };
            foreach (var g in hz ? new[] { "\uE80F", "\uE8D6", "\uE916", "\uE713", "\uEA8F", "\uE717", "\uE8EA", "\uE77F", "\uE790" } : new[] { "\uE8D6", "\uE916", "\uE713", "\uEA8F", "\uE8EA" }) { var x = UI.Glyph(g, 7, UI.White); x.Margin = new Thickness(3.5, 0, 3.5, 0); x.Opacity = tabs.Children.Count == 0 ? 1 : .5; tabs.Children.Add(x); }
            inside.Children.Add(tabs);
            var art = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), Background = new LinearGradientBrush(Color.FromRgb(255, 190, 120), Color.FromRgb(210, 60, 130), 60), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(n == 3 ? 18 : 12, 0, 0, n == 3 ? 9 : 8) }; inside.Children.Add(art);
            var wave = new Polyline { Stroke = UI.Accent, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(n == 3 ? 46 : 40, 0, 0, 12) }; for (int i = 0; i <= 40; i++) wave.Points.Add(new Point(i * (n == 4 ? 1.1 : hz ? 2.4 : 1.6), 5 + Math.Sin(i * .8) * 4 * Math.Sin(i / 40.0 * Math.PI))); inside.Children.Add(wave);
            if (n == 4) inside.Children.Add(new Rectangle { Width = 58, Stroke = UI.B(0x66FFFFFF), StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 2 }, RadiusX = 9, RadiusY = 9, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 7, 8, 7) });
        }
        var notch = new Border { Width = w, Height = h, Background = hz ? glass : black, CornerRadius = n == 3 ? new CornerRadius(r) : new CornerRadius(0, 0, r, r), Margin = new Thickness(0, n == 3 ? 5 : 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Child = inside, BorderBrush = hz ? UI.B(0x66FFFFFF) : n == 5 ? UI.Accent : null, BorderThickness = new Thickness(hz || n == 5 ? 1 : 0, 0, hz || n == 5 ? 1 : 0, hz ? 1 : n == 5 ? 2 : 0) };
        if (hz) { notch.Child = null; notch.Child = new Grid { Children = { inside, new Border { Width = 26, Height = 5, CornerRadius = new CornerRadius(2.5), Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) } } }; }
        // the dock
        var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, hz ? 3 : 8) }; uint[] cols = { 0xFF4CC9FF, 0xFFFFB02E, 0xFFFF5C9A, 0xFF7BE39A, 0xFFB98CFF };
        for (int i = 0; i < 5; i++) { double s = n == 4 ? new double[] { 10, 13, 18, 13, 10 }[i] : 10; icons.Children.Add(new Border { Width = s, Height = s, CornerRadius = new CornerRadius(s * .28), Background = UI.B(cols[i]), Margin = new Thickness(2.5, 0, 2.5, n == 3 && i == 2 ? 8 : 0), VerticalAlignment = VerticalAlignment.Bottom }); }
        var bar = new Border { Height = hz ? 16 : 18, Width = hz ? double.NaN : n == 4 ? 102 : 88, Background = hz ? glass : n == 0 ? UI.B(0xB0F4F4F8) : black, CornerRadius = n == 4 ? new CornerRadius(7, 7, 0, 0) : new CornerRadius(hz ? 0 : n == 5 ? 3 : 6), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, hz || n == 4 ? 0 : 4) }; if (n == 4) bar.Height = 22;
        if (hz) bar.HorizontalAlignment = HorizontalAlignment.Stretch; else bar.HorizontalAlignment = HorizontalAlignment.Center; if (n == 5) { bar.BorderBrush = UI.Accent; bar.BorderThickness = new Thickness(1.2); }
        if (n == 1) { bar.Height = 4; bar.Width = 46; bar.CornerRadius = new CornerRadius(2); bar.Background = UI.B(0xE0FFFFFF); return Set.Screen(notch, bar); }
        if (n == 3)
        {
            var drops = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4) }; for (int i = 0; i < 5; i++) drops.Children.Add(new Ellipse { Width = 18, Height = 18, Fill = black, Margin = new Thickness(-1.5, 0, -1.5, 0) });
            return Set.Screen(notch, new Ellipse { Width = 30, Height = 26, Fill = black, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 5) }, drops, icons);
        }
        return Set.Screen(notch, bar, icons);
    }

    void Dock(StackPanel p)
    {
        Action after = App.RebuildDock;
        var c = Set.Card(p);
        Set.Row(c, "Show the dock", "Takes the place of the Windows taskbar.", Set.Switch(App.DockOn, App.SetDock));
        Set.Row(c, "Position", null, Set.Choice(new[] { "Bottom", "Left", "Right" }, Settings.DockSide, v => { Settings.Set("dock.side", v); after(); }));
        Set.Row(c, "Sound on the icons", "Small bars on an app that is playing. Scroll on its icon for its volume, middle click to mute it.", Set.Switch(Settings.Bool("dock.sound", true), v => { Settings.Set("dock.sound", v); after(); }));
        Set.Row(c, "Unread numbers on the icons", "How many new notifications an app has sent. The number goes when you look at the app.", Set.Switch(Settings.Bool("dock.badges", true), v => { Settings.Set("dock.badges", v); after(); }));
        Set.Row(c, "Hide it over full-screen and maximized apps", null, Set.Switch(Settings.DockAutoHide, v => { Settings.Set("dock.autohide", v); after(); }));
        if (global::Notch.Style == "horizon") Set.Row(c, "What shows in the bar", "Battery, Wi-Fi, volume, time, weather and more, here or in the notch.", Set.Button("Choose", () => OpenPage("Notch")));
        p.Children.Add(Set.Head("Look")); p.Children.Add(Set.Note("The dock follows the notch style: " + global::Notch.StyleNames[Array.IndexOf(global::Notch.Styles, global::Notch.Style)] + ".")); c = Set.Card(p);
        if (!global::Notch.Mini) Set.SwitchRow(c, "Liquid glass", "The glass swells and lights up under your cursor, and the icons ride the wave.", "dock.glass", Settings.Bool("dock.glass", true));
        Set.SlideRow(c, "Icon size", null, "dock.icon", Settings.DockIcon, 24, 44, 1, x => x.ToString("0"), after);
        if (!global::Notch.Mini || global::Notch.Style == "nook") Set.SlideRow(c, "Zoom under the cursor", null, "dock.zoom", Settings.DockZoom, 1, 2, .05, x => x < 1.01 ? "Off" : Math.Round(x * 100) + "%", after);
        p.Children.Add(Set.Head("Start and search")); c = Set.Card(p);
        Set.Row(c, "Start menu", "Groups with recent files, or a drawer with every app as a big icon.", Set.Choice(new[] { "Groups", "Drawer" }, Settings.Get("start.style", "groups") == "drawer" ? 1 : 0, n => Settings.Set("start.style", n == 1 ? "drawer" : "groups")));
        Set.Row(c, "Icons in the drawer", null, Set.Choice(new[] { "Small", "Medium", "Large" }, (int)Settings.Num("start.size", 1), n => Settings.Set("start.size", n)));
        Set.Row(c, "Search button", "A big search bar in the middle of the screen. Also with Ctrl+Alt+F.", Set.Switch(Settings.Bool("dock.search", true), v => { Settings.Set("dock.search", v); after(); }));
        p.Children.Add(Set.Head("Apps")); c = Set.Card(p);
        Set.Row(c, "Recycle Bin", "Drop files on it to throw them away. Emptying it always asks first.", Set.Switch(Settings.Bool("dock.bin", true), v => { Settings.Set("dock.bin", v); after(); }));
        Set.Row(c, "Folders", "Click one and its newest files come out of the icon, ready to open or drag into any app.", Set.Button("Add a folder", () =>
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Which folder goes in the dock?", ShowNewFolderButton = false }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { DockBar.SetFolders(DockBar.Folders().Concat(new[] { d.SelectedPath })); Again(); }
        }));
        foreach (var f in DockBar.Folders()) { var one = f; Set.Row(c, ShellIcon.Name(f), f.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "~"), Set.Button("Remove", () => { DockBar.SetFolders(DockBar.Folders().Where(x => x != one)); Again(); })); }
        Set.Row(c, "Your apps", "Any app, game or shortcut on your PC. Or click the Start tile and right-click an app there.", Set.Button("Add an app", () => Pick("Which app goes in the dock?", "Apps and shortcuts|*.exe;*.lnk;*.url", f => { DockBar.Pin(f); Again(); }, Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms))));
        foreach (var a in DockBar.Own()) { var one = a; Set.Row(c, AppId.IsKey(a) || a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? DockBar.NameOf(a) : Path.GetFileNameWithoutExtension(a), "Pinned by you.", Set.Button("Remove", () => { DockBar.Unpin(one); Again(); })); }
        Set.SlideRow(c, "Recent apps", "The first half shows what you pin, here or with Windows' Pin to taskbar. Open apps are always in the second half.", "dock.recent", Settings.DockRecent, 0, 10, 1, x => x.ToString("0"), after);
    }

    void ClocksPage(StackPanel p)
    {
        var live = new List<Action>(); var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; Func<Zones.Spot, double, TextBlock> time = (s, size) => { var t = Set.T("", size, true, null); t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 0); Action look = () => t.Text = s.At(DateTime.UtcNow).ToString("t"); look(); live.Add(look); return t; };
        tick.Tick += (s, e) => { foreach (var a in live) a(); }; tick.Start(); leave = tick.Stop;
        var c = Set.Card(p); var home = Zones.Home; Set.Row(c, home.Name == "Local" ? "Your time" : "Time in " + home.Name, "Shows on top of your clocks. " + TimeZoneInfo.Local.DisplayName, Set.Side(time(home, 18), Set.Switch(Zones.HomeOn, v => Settings.Set("clock.home", v))));
        Set.Row(c, "On your desktop", "All your clocks on a card under your apps.", Set.Button("Add widget", () => DeskWidgets.Add("clocks", "")));
        var mine = Zones.Mine; p.Children.Add(Set.Head("Add a clock")); c = Set.Card(p);
        if (mine.Count >= Zones.Most) Set.Row(c, "All " + Zones.Most + " places are taken", "Remove a clock to add another.", null);
        else
        {
            var g = Set.Input("City or country", "", 0); g.Margin = new Thickness(16, 13, 16, 13); c.Children.Add(g); var hits = new StackPanel(); c.Children.Add(hits); var box = Set.Box(g); Action fill = null;
            fill = () =>
            {
                hits.Children.Clear(); string q = box.Text.Trim(); if (q.Length < 2) return; var found = Zones.Search(q, fill); if (found.Count == 0) { Set.Row(hits, "Nothing found yet", "Try the English name of a city or country.", null); return; }
                foreach (var x in found) { var s = x; var t = s.At(DateTime.UtcNow); Set.Row(hits, s.Where, t.ToString("t") + " \u00B7 " + Zones.Gap(t, DateTime.Now), Set.Button("Add", () => { if (Zones.Add(s)) Again(); })); }
            };
            box.TextChanged += (s, e) => fill();
        }
        p.Children.Add(Set.Head("Your clocks")); c = Set.Card(p); if (mine.Count == 0) Set.Row(c, "No clocks yet", "Type a city or country above.", null);
        for (int i = 0; i < mine.Count; i++)
        {
            int n = i; var s = mine[i]; var up = Set.Button("\u2191", () => { var l = Zones.Mine; if (n >= l.Count) return; var x = l[n]; l.RemoveAt(n); l.Insert(n - 1, x); Zones.Keep(l); Again(); }); System.Windows.Automation.AutomationProperties.SetName(up, "Move " + s.Name + " up"); up.ToolTip = "Move up"; if (i == 0) up.Visibility = Visibility.Hidden;
            Set.Row(c, s.Name, (s.Country.Length > 0 ? s.Country + " \u00B7 " : "") + Zones.Gap(s.At(DateTime.UtcNow), DateTime.Now), Set.Side(time(s, 16), up, Set.Button("Remove", () => { var l = Zones.Mine; if (n < l.Count) l.RemoveAt(n); Zones.Keep(l); Again(); })));
        }
        p.Children.Add(Set.Note("They show in Widgets, from the notch. Drag the strip of sky there to see every clock at another hour. In the search bar, type time in Tokyo or 5 pm in London."));
    }

    void WidgetsPage(StackPanel p)
    {
        p.Children.Add(Set.Head("Add to your desktop"));
        string[] glyphs = { "\uE9D9", "\uE787", "\uE753", "\uE823", "\uE8D6", "\uE945", "\uE70B", "\uE83F", "\uE909", "\uE708", "\uE774", "\uEB50", "\uE73E", "\uE8BF", "\uE8B9", "\uE8BD", "\uEC4A", "\uE9D5", "\uE71D", "\uE82D", "\uEC0A", "\uE708", "\uE909" };
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(-5, 0, -5, 8) };
        for (int i = 0; i < DeskWidgets.Kinds.Length; i++)
        {
            string kind = DeskWidgets.Kinds[i];
            var col = new StackPanel { Margin = new Thickness(4, 18, 4, 16) }; var g = UI.Glyph(glyphs[i], 22, Skin.Pick); col.Children.Add(g);
            var t = Set.T(DeskWidgets.Names[i], 12.5, true, null); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 9, 0, 0); col.Children.Add(t);
            var tile = Set.Press(col, 15, () => DeskWidgets.Add(kind, ""), "Add " + DeskWidgets.Names[i]); tile.Background = Skin.Card; tile.BorderBrush = Skin.Line; tile.BorderThickness = new Thickness(1); tile.Margin = new Thickness(5);
            grid.Children.Add(tile);
        }
        p.Children.Add(grid); p.Children.Add(Set.Note("Each click adds one. Hold a widget and drag it anywhere. Drag the dot at its corner, or Ctrl + scroll, to change its size. Right-click it to remove it."));
        p.Children.Add(Set.Head("Weather and prayer times")); var wp = Set.Card(p);
        Action<string, string, string, string> field = (title, says, key, hint) => { var g = Set.Input(hint, Settings.Get(key, ""), 230); g.Margin = new Thickness(0, 0, 8, 0); Set.Row(wp, title, says, Set.Side(g, Set.Button("Save", () => { Settings.Set(key, Set.Box(g).Text.Trim()); Weather.RefreshIfOld(); }))); };
        field("Weather city", "Empty: the place you are.", "weather.city", "Paris"); field("World weather", "Up to six cities, with a comma between them.", "weather.cities", "Tokyo, London, Mecca");
        Set.Row(wp, "Prayer times", "Worked out on this PC, for the weather city.", Set.Button(Prayer.Methods[Prayer.Method], () => { Settings.Set("prayer.method", (Prayer.Method + 1) % Prayer.Methods.Length); Again(); }));
        Set.SwitchRow(wp, "Later Asr", "The Hanafi time.", "prayer.hanafi", Settings.Bool("prayer.hanafi", false));
        p.Children.Add(Set.Head("Your own")); var c = Set.Card(p); var url = Set.Input("https://example.com", "", 230); url.Margin = new Thickness(0, 0, 8, 0); var box = Set.Box(url);
        Action add = () => { if (box.Text.Trim().Length == 0) return; DeskWidgets.Add("web", box.Text.Trim()); box.Text = ""; };
        Set.Row(c, "Web page", "Uses Windows' older web engine, so very new sites may look wrong.", Set.Side(url, Set.Button("Add", add)));
        Set.Row(c, "HTML file", null, Set.Button("Choose", () => Pick("Choose an HTML widget", "Web page (*.html;*.htm)|*.html;*.htm", file => DeskWidgets.Add("web", file))));
        Set.Row(c, "Windows' own widgets", "News, stocks and sports only appear on Microsoft's board (Win+W).", Set.Button("Open board", DeskWidgets.OpenWindowsBoard));
    }

    // Photo, live video and text art are three answers to one question, so they are one choice.
    static bool AsciiOn { get { string f = Settings.Get("ascii.photo", ""); return Settings.Bool("ascii.on", false) && f.Length > 0 && File.Exists(f); } }
    void Looks(StackPanel p)
    {
        int now = AsciiOn ? 2 : Settings.Bool("live.on", false) ? 1 : 0; string own = Settings.Get("live.video", ""), photo = Settings.Get("ascii.photo", ""), cur = Wallpaper.Current();
        Action<string> useArt = file => { Settings.Set("ascii.photo", file, "ascii.on", true); Again(); };
        Action pickArt = () => Pick("Choose a photo to turn into text", "Pictures (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp", useArt);
        var mine = Set.Card(p); Set.Row(mine, "Wallpaper from G-Notch", "On the desktop and the lock screen, with the clock and music on it, and Windows' accent colour to match. Off, you get your own back.", Set.Switch(Wallpaper.On, on => { Wallpaper.Switch(on); Again(); }));
        if (!Wallpaper.On) return; p.Children.Add(Set.Head("Wallpaper")); Set.Row(Set.Card(p), "Browse wallpapers", "Anime, space, movies, games and more, as photos or live videos. Or search with your own words, or add your own file.", Set.Button("Browse", () => App.Open(new WallsPanel(now == 1, "")), true));
        Set.Gallery(p, 3, new[] { "Photo of the day", "Live video", "Text art" }, i => WallPicture(i, cur, photo), now, n =>
        {
            if (n == 2 && (photo.Length == 0 || !File.Exists(photo))) { Again(); pickArt(); return; }
            if (n == 2) Settings.Set("ascii.on", true); else Settings.Set("ascii.on", false, "live.on", n == 1); Again();
        });
        var c = Set.Card(p);
        if (now == 0)
        {
            Border next = null; next = Set.Button("Next photo", () => { ((TextBlock)next.Child).Text = "Loading\u2026"; App.NextWallpaper().ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { if (sections[shown].Build == Looks) Again(); }))); }, true);
            Set.Row(c, Settings.Bool("wallpaper.keep", false) ? "Your photo" : "A new photo at every sign-in", Settings.Bool("wallpaper.keep", false) ? "It stays until you choose another." : (Settings.Get("wallpaper.from", "").Length > 0 ? "From " + Settings.Get("wallpaper.from", "").TrimStart('?') + "." : "From Bing's daily images.") + " Each is checked by Microsoft Defender.", Set.Side(next, Set.Button("Open folder", () => Open(Wallpaper.Live))));
        }
        else if (now == 1)
        {
            Border next = own.Length > 0 ? Set.Button("Use a nature video", () => { Settings.Set("live.video", ""); Again(); }, true) : VideoButton(() => { if (IsLoaded && sections[shown].Build == Looks) Again(); }); StackPanel about = null;
            var line = (DockPanel)Set.Row(c, own.Length > 0 ? Path.GetFileName(own) : "Nature video", own.Length > 0 ? "Your own video. It pauses while windows cover the desktop." : NatureSays,
                Set.Side(next, Set.Button("Choose a video", () => Pick("Choose a video for your desktop", "Videos (*.mp4;*.webm;*.mov;*.mkv)|*.mp4;*.webm;*.mov;*.mkv", file => { Settings.Set("live.video", file); Again(); }))));
            Set.Row(c, "A new video every day", "Finds one on motionbgs.com by itself: space, cities, fantasy, nature, films, anime or abstract. Each is checked by Microsoft Defender.", Set.Side(Set.Button("Another now", async () => { Osd.Show("\uE91B", "Looking for a video\u2026", -1); string no = await Walls.Daily(true); Osd.Show("\uE91B", no ?? "A new one is on your desktop", -1); if (IsLoaded && sections[shown].Build == Looks) Again(); }), Set.Switch(Settings.Bool("live.daily", false), on => { Settings.Set("live.daily", on); if (on) Walls.Daily().ContinueWith(t => { }); })));
            Letters(c);
            about = (StackPanel)line.Children[1]; Action name = () => { if (own.Length == 0) ((TextBlock)about.Children[1]).Text = (Scene.VideoName.Length > 0 ? "On your desktop now: " + Scene.VideoName + ". " : "") + NatureSays; }; name(); line.Loaded += (s, e) => Scene.Moved += name; line.Unloaded += (s, e) => Scene.Moved -= name;
        }
        else
        {
            Set.Row(c, Path.GetFileName(photo), "Your photo, redrawn as moving text. Or drop another one on this card.", Set.Side(Set.Button("Use a video", () => { Settings.Set("ascii.on", false, "live.on", true, "live.letters", true); Again(); }), Set.Button("Choose a photo", pickArt, true)));
            Set.Row(c, "Colours", null, Set.Choice(new[] { "From the photo", "Your colour" }, Settings.Get("ascii.look", "photo") == "accent" ? 1 : 0, v => Settings.Set("ascii.look", v == 1 ? "accent" : "photo")));
            var box = (Border)c.Parent; box.AllowDrop = true; box.Drop += (s, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files == null) return;
                string pic = files.FirstOrDefault(x => Array.IndexOf(new[] { ".jpg", ".jpeg", ".png", ".bmp" }, Path.GetExtension(x).ToLowerInvariant()) >= 0); if (pic != null) useArt(pic);
            };
        }
        p.Children.Add(Set.Head("Date and time"));
        Set.Gallery(p, 4, new[] { "Crystal", "Flip cards", "Analog", "Stacked", "In words", "Seconds ring", "Neon outline", "Month card" }, i => Set.Thumb("clock-" + Scene.Clocks[i]), Math.Max(0, Array.IndexOf(Scene.Clocks, Settings.Get("clock.style", "glass"))), n => Settings.Set("clock.style", Scene.Clocks[n]));
        LayoutRow(Set.Card(p));
        p.Children.Add(Set.Note("The clock is white, or your colour once you pick one in Appearance."));
    }
    void Letters(StackPanel c)
    {
        bool on = Settings.Bool("live.letters", false); Set.Row(c, "Drawn in letters", "The video as moving text art, in its own colours. The graphics card does it.", Set.Switch(on, v => { Settings.Set("live.letters", v); Again(); })); if (!on) return;
        Set.Row(c, "Letters", null, Set.Choice(Walls.Sizes, Math.Max(0, Array.IndexOf(Walls.Sizes, Settings.Get("live.size", "Fine"))), v => Settings.Set("live.size", Walls.Sizes[v])));
        Set.Row(c, "Colours", null, Set.Choice(new[] { "From the video", "Your colour" }, Settings.Get("ascii.look", "photo") == "accent" ? 1 : 0, v => Settings.Set("ascii.look", v == 1 ? "accent" : "photo")));
    }
    static UIElement WallPicture(int i, string cur, string photo)
    {
        try
        {
            if (i == 0 && cur != null) return new Image { Source = Set.Load(cur, 420), Stretch = Stretch.UniformToFill };
            if (i == 2 && photo.Length > 0 && File.Exists(photo))
            {
                var art = new FormattedTextArt(photo); return art;
            }
        }
        catch (Exception) { }
        var play = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = UI.B(0x66000000), Child = UI.Glyph(i == 1 ? "\uE768" : i == 0 ? "\uE91B" : "\uE8D2", 16, UI.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        return Set.Screen(play);
    }

    void Focus(StackPanel p)
    {
        p.Children.Add(Set.Head("Reminders and daily tasks")); var c = Set.Card(p);
        foreach (var it in Routines.All.OrderBy(r => r.At).ToList())
        {
            var r = it;
            Set.Row(c, r.Text, Routines.Says(r), Set.Side(Set.Button("Edit", () => { editing = r; Again(); }), Set.Button("Delete", () => { Routines.All.Remove(r); Routines.Save(); if (editing == r) editing = null; Again(); }), Set.Switch(r.On, on => { r.On = on; Routines.Save(); })));
        }
        Editor(c);
        p.Children.Add(Set.Note("They appear in the notch with Done and In 10 min. One with a single time is also a daily task: tick it off in Tasks, and it is back the next day."));

        p.Children.Add(Set.Head("Focus timer")); c = Set.Card(p);
        Set.SlideRow(c, "Focus", null, "focus.work", Settings.PomodoroWork, 5, 60, 1, x => x + " min", null);
        Set.SlideRow(c, "Break", null, "focus.break", Settings.PomodoroBreak, 1, 30, 1, x => x + " min", null);
        Set.Row(c, "Start focusing", "A ring and the minutes show beside the battery.", Set.Button("Start", FocusTimer.StartPomodoro));
        Shield.Card(p, Again);
        p.Children.Add(Set.Head("Screen time")); c = Set.Card(p);
        Set.Row(c, "Count my screen time", "How long each app is in front of you. Only on this PC, deleted after two weeks.", Set.Side(Set.Button("Show", () => App.Open(new ScreenTimePanel())), Set.Button("Delete all", ScreenTime.Clear), Set.Switch(ScreenTime.On, on => Settings.Set("screentime.on", on))));
        p.Children.Add(Set.Head("Water")); c = Set.Card(p);
        Set.SlideRow(c, "Daily goal", null, "water.goal", Settings.WaterGoal, 4, 16, 1, x => x + " glasses", null);
        Set.SwitchRow(c, "Remind me when I fall behind", "Between 9:00 and 21:00.", "water.nudge", Settings.Bool("water.nudge", true));
    }
    Routines.Item editing;   // the one being changed, or null: the form makes a new one
    void Editor(StackPanel c)
    {
        var from = editing ?? new Routines.Item { At = 540, Every = 0, Until = 1080 }; bool again = from.Every > 0; int days = from.Days;
        var form = new StackPanel { Margin = new Thickness(16, 14, 16, 16) }; form.Children.Add(Set.T(editing == null ? "Add a reminder or daily task" : "Change this one", 14, true, null));
        var text = Set.Input("What should " + App.Name + " remind you of?", from.Text, 0); text.Margin = new Thickness(0, 10, 0, 10); Set.Box(text).MaxLength = 80; form.Children.Add(text);
        Func<int, Grid> clock = m => Set.Input("9:00", Routines.Time(m), 66); Func<string, TextBlock> word = s => { var t = Set.T(s, 13, false, Skin.Soft); t.Margin = new Thickness(10, 0, 10, 0); return t; };
        var at = clock(from.At); var every = Set.Input("45", (again ? from.Every : 60).ToString(), 52); var start = clock(from.At); var end = clock(again ? from.Until : 1080);
        var once = new StackPanel { Orientation = Orientation.Horizontal, Children = { word("at"), at } }; var often = new StackPanel { Orientation = Orientation.Horizontal, Children = { word("every"), every, word("minutes, from"), start, word("to"), end } };
        Action swap = () => { once.Visibility = again ? Visibility.Collapsed : Visibility.Visible; often.Visibility = again ? Visibility.Visible : Visibility.Collapsed; }; swap();
        var when = new WrapPanel(); when.Children.Add(Set.Choice(new[] { "Once a day", "Again and again" }, again ? 1 : 0, n => { again = n == 1; swap(); })); when.Children.Add(once); when.Children.Add(often); form.Children.Add(when);
        var week = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        for (int i = 0; i < 7; i++)
        {
            int bit = 1 << i; Border b = null; var t = Set.T(Routines.DayNames[i], 12, true, null); t.Margin = new Thickness(0, 6, 0, 7); t.HorizontalAlignment = HorizontalAlignment.Center;
            Action paint = () => { b.Background = (days & bit) != 0 ? Skin.Pick : Skin.Line; t.Foreground = (days & bit) != 0 ? Skin.OnPick : Skin.Text; };
            b = Set.Press(t, 9, () => { days ^= bit; paint(); }, null); b.Width = 46; b.Margin = new Thickness(0, 0, 6, 0); paint(); week.Children.Add(b);
        }
        form.Children.Add(week);
        var wrong = Set.T("", 12.5, true, Skin.Text); wrong.Margin = new Thickness(6, 0, 0, 0);
        var ok = Set.Button(editing == null ? "Add" : "Save", () =>
        {
            string what = Set.Box(text).Text.Trim(); int a = Routines.Minutes(Set.Box(again ? start : at).Text), u = Routines.Minutes(Set.Box(end).Text), n = 0; int.TryParse(Set.Box(every).Text, out n);
            string bad = what.Length == 0 ? "Write what it is first." : a < 0 ? "Write the time like 9:30." : again && (u <= a) ? "The second time must be later than the first." : again && (n < 5 || n > 720) ? "Choose 5 to 720 minutes." : days == 0 ? "Choose at least one day." : null;
            if (bad != null) { wrong.Text = bad; return; }
            var r = editing ?? new Routines.Item(); r.Text = what; r.At = a; r.Every = again ? n : 0; r.Until = u; r.Days = days; if (editing == null) Routines.All.Add(r);
            Routines.Save(); editing = null; Again();
        }, true);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) }; foot.Children.Add(ok); if (editing != null) foot.Children.Add(Set.Button("Cancel", () => { editing = null; Again(); })); foot.Children.Add(wrong); form.Children.Add(foot);
        Set.Add(c, form);
    }

    void Keys(StackPanel p)
    {
        var c = Set.Card(p); Set.SwitchRow(c, "Keyboard shortcuts", "Alt+Space, Ctrl+Alt+F, Ctrl+Alt+Shift+M and your own.", "hotkeys", Settings.Hotkeys);
        Set.SwitchRow(c, "Click the desktop to see it", "A click on an empty place of the desktop puts all windows away, another brings them back.", "desk.click", Settings.Bool("desk.click", false));
        Set.SwitchRow(c, "Glance at files with Space", "In Explorer and on the desktop: pictures, films, text, folders, zips. The arrows go on to the next.", "glance.on", Settings.Bool("glance.on", true));
        Set.SwitchRow(c, "Darken what is behind", "The window you work in stays bright, the rest steps back.", "haze.on", Haze.On);
        Set.SlideRow(c, "How dark", "For the windows behind.", "haze.deep", Haze.Deep, .1, .8, .05, x => Math.Round(x * 100) + "%", null);
        Set.SwitchRow(c, "New Year fireworks", "At midnight on 31 December, over the screen. Never over a full-screen app.", "party.newyear", Settings.Bool("party.newyear", true));
        Set.SwitchRow(c, "Find the cursor", "Tap Ctrl twice: the light goes down and rings run to where it is.", "cursor.find", Settings.Bool("cursor.find", true));
        Set.Row(c, "Ring", "Your favourite apps and tools in a ring around the cursor. Give it a shortcut below, or a corner of the screen.", Set.Button("Choose what is in it", () => App.Open(new RingEdit())));
        Set.SwitchRow(c, "Move windows with Alt", "Hold Alt and drag anywhere in a window, or with the right button to resize it. Apps then get no Alt+click.", "altdrag.on", Settings.Bool("altdrag.on", false));
        MyKeys.Card(p, (t, f, done) => Pick(t, f, done), Again);
        p.Children.Add(Set.Head("Hot corners")); c = Set.Card(p); Set.Row(c, "Rest the cursor in a corner of the screen", "Click a corner to choose what it does. Not in games or full screen.", null); c.Children.Add(Corners.Picture());
        p.Children.Add(Set.Head("Keys and mouse")); c = Set.Card(p);
        string[,] rows = {
            { "Alt+Space", "Open or close Control Center" }, { "Ctrl+Alt+F", "Search, or say what to do" }, { "Alt+Tab", "Switch windows, with live pictures" }, { "Ctrl+Alt+Shift+M", "Turn the microphone off or on" }, { "Volume keys", "Change the volume, shown in the notch" },
            { "Esc", "Close any panel or menu" }, { "Rest on the notch", "Open it" }, { "Rest on the dock's edge", "Bring back the hidden dock" },
            { "Right-click a dock app", "New window, file location, close" }, { "Right-click the Start tile", "Task Manager, Settings, Run, power" }, { "Ctrl+Shift+Esc", "Task Manager (Windows)" },
        };
        for (int i = 0; i < rows.GetLength(0); i++) Set.Row(c, rows[i, 1], null, new Border { Background = Skin.Line, CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 3, 9, 4), Child = Set.T(rows[i, 0], 12, true, null) });
    }

    void About(StackPanel p)
    {
        var c = Set.Card(p); var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18) };
        using (var b = Theme.DrawAppIcon(160, UI.Drawing(Theme.Accent))) row.Children.Add(new Image { Source = UI.ToSource(b), Width = 72, Height = 72 });
        var t = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(Set.T(App.FullName + " " + App.Version, 20, true, null));
        t.Children.Add(Set.T("Built " + File.GetLastWriteTime(Process.GetCurrentProcess().MainModule.FileName).ToString("d MMMM yyyy, HH:mm"), 12.5, false, Skin.Soft)); t.Children.Add(Set.T("Free notch, dock and desktop for Windows 11", 12.5, false, Skin.Soft)); row.Children.Add(t); c.Children.Add(row);
        c = Set.Card(p);
        Set.Row(c, "Online services", "Bing (photos), Wikimedia Commons (videos), Open-Meteo (weather, air quality), dictionaryapi.dev (a word, only when you look one up), bigdatacloud.net (the name of your district), opentdb.com (only when you play Trivia), the sites you watch, the news feeds you choose and Wikipedia (only while News is open), speed.cloudflare.com (only when you start a speed test), ipwho.is (your city, only if Windows location is off), mymemory.translated.net (translation, only when you press a language), the European Central Bank (exchange rates, only when you convert money), GitHub (new versions), lrclib.net (lyrics, only if on). No accounts, no ads, no tracking.", null);
        Set.Row(c, "Licence", "Free software under the GNU General Public License, version 3. It comes without a warranty.", Set.Button("Open", () => Open(Path.Combine(Wallpaper.Root, "LICENSE"))));
        Set.Row(c, "App folder", "To remove everything, use the Danger zone on the General page.", Set.Button("Open", () => Open(Wallpaper.Root)));
    }
}

// The text-art card: your photo in small letters, like the desktop shows it.
class FormattedTextArt : FrameworkElement
{
    readonly string cells; const int Cols = 44, Rows = 15;
    public FormattedTextArt(string photo) { cells = Scene.Sample(File.ReadAllBytes(photo), Cols, Rows); ClipToBounds = true; }
    protected override void OnRender(DrawingContext c)
    {
        double w = ActualWidth / Cols, h = ActualHeight / Rows; c.DrawRectangle(Brushes.Black, null, new Rect(RenderSize)); var face = new Typeface("Consolas"); const string marks = " .:-=+*#%@";
        for (int y = 0; y < Rows; y++) for (int x = 0; x < Cols; x++)
        {
            int v = Convert.ToInt32(cells.Substring((y * Cols + x) * 6, 6), 16), l = ((v >> 16) * 2 + (v >> 8 & 255) * 5 + (v & 255)) / 8; if (l < 20) continue;
            c.DrawText(new FormattedText(marks[Math.Min(9, l * 10 / 256)].ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, h * 1.05, UI.B(0xFF000000 | (uint)v)), new Point(x * w, y * h - h * .1));
        }
    }
}
