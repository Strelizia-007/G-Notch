using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The very first start, before anything else runs: pick a look, say what G-Notch may change in Windows, and three things worth knowing.
// Nothing is changed, hooked or fetched until it is finished; closing it means no to every change.
class Welcome : Window
{
    static bool seen;
    // Only where G-Notch never ran: no settings and nothing else it writes once it is running. The profile of a start that ended here doesn't count.
    public static bool Wanted(string root)
    {
        string data = Path.Combine(root, "data");
        return !File.Exists(Path.Combine(root, "dock.off")) && !Directory.Exists(Path.Combine(root, "wallpapers"))
            && (!Directory.Exists(data) || Directory.GetFileSystemEntries(data).All(f => Path.GetFileName(f) == "startup.profile"));
    }
    public static bool First(Action go) { if (seen || !Wanted(Wallpaper.Root)) return false; seen = true; new Welcome(go).Show(); return true; }

    // what is asked, what it says, and the settings behind it: off unless you say yes
    class Ask { public string Title, Says; public string[] Keys; public Action<bool> Do; public bool Yes; }
    readonly Ask[] asks =
    {
        new Ask { Title = "Dock in place of the taskbar", Says = "Your pinned and open apps on glass. Off, the Windows taskbar stays.", Keys = new string[0], Do = on => { if (!on) App.SetDock(false); } },
        new Ask { Title = "A new wallpaper at every sign-in", Says = "Also on the lock screen, with Windows' accent colour to match. You can have your own back at any time.", Keys = new[] { "wallpaper.on" } },
        new Ask { Title = "Messages, volume and Alt+Tab in the notch", Says = "In place of Windows' own, and snapping too. Do not disturb is on meanwhile, so nothing shows twice.", Keys = new[] { "notch.notify", "notch.osd", "switch.on", "arrange.on" } },
        new Ask { Title = "Start when I sign in", Says = null, Keys = new string[0], Do = on => { if (on) ConfigWindow.SetStartup(true); } }
    };
    // one save, so there are either no settings or all of them
    static object[] Answers(string style, IEnumerable<Ask> asks) { return new object[] { "notch.style", style }.Concat(asks.SelectMany(a => a.Keys.SelectMany(k => new object[] { k, a.Yes }))).ToArray(); }

    readonly StackPanel page = new StackPanel(); readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly Tap back, next; readonly Grid all = new Grid();
    readonly Action go; int step = -1; string style = "classic"; bool done; Grid island;

    Welcome(Action go)
    {
        this.go = go; Skin.Refresh(); Title = "Welcome to " + App.Name; Width = 640; Height = 552; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Skin.Back; Foreground = Skin.Text; FontFamily = UI.Font;
        try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(Path.Combine(Wallpaper.Root, "germu.ico"))); } catch (Exception) { }
        SourceInitialized += (s, e) => ConfigWindow.TitleBar(this);
        all.RowDefinitions.Add(new RowDefinition()); all.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); all.Margin = new Thickness(32, 24, 32, 22);
        back = (Tap)Set.Button("Back", () => Go(step - 1)); next = (Tap)Set.Button("Next", () => { if (step < 2) Go(step + 1); else Finish(true); }, true);
        for (int i = 0; i < 3; i++) dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(0, 0, 7, 0) });
        var foot = new DockPanel { LastChildFill = false, Children = { dots } }; var both = Set.Side(back, next); DockPanel.SetDock(both, Dock.Right); foot.Children.Add(both); Grid.SetRow(foot, 1); all.Children.Add(page); all.Children.Add(foot);
        Content = all; Loaded += (s, e) => next.Focus();
        KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        Closing += (s, e) => { if (!done) Finish(false); }; if (Application.Current != null) Application.Current.SessionEnding += (s, e) => done = true;   // signing out is not an answer: asked again next time
        Go(0);
    }

    void Go(int n)
    {
        bool on = n > step; step = n; page.Children.Clear(); string[] heads = { "Welcome to " + App.Name, "What may it change?", "Three things to know" }, subs = { "How should your notch look?", "Nothing has been changed so far. Say yes to what you like; you find all of it in Settings later.", "That is all you need. The rest is in Settings." };
        page.Children.Add(Set.T(heads[n], 25, true, null)); var sub = Set.T(subs[n], 13, false, Skin.Soft); sub.Margin = new Thickness(0, 3, 0, 16); page.Children.Add(sub);
        if (n == 0) Set.Gallery(page, 3, Notch.StyleNames, ConfigWindow.NotchPicture, Array.IndexOf(Notch.Styles, style), i => style = Notch.Styles[i], .6);
        else if (n == 1)
        {
            var c = Set.Card(page); foreach (var one in asks) { var a = one; Set.Row(c, a.Title, a.Says, Set.Switch(a.Yes, v => a.Yes = v)); }
            page.Children.Add(Set.Note("Online, it looks up the weather where you are. Everything else that goes online is in the guide, under Privacy."));
        }
        else
        {
            island = Island(); island.VerticalAlignment = VerticalAlignment.Center; island.HorizontalAlignment = HorizontalAlignment.Center; var scene = Set.Screen(island); scene.Height = 118; scene.Margin = new Thickness(0, 0, 0, 14); scene.SizeChanged += (s, e) => scene.Clip = new RectangleGeometry(new Rect(scene.RenderSize), 15, 15); page.Children.Add(scene);
            var c = Set.Card(page); foreach (var t in new[] { "\uE7C9|Rest the cursor on the notch|It opens after two seconds, or at once with a click.", "\uE721|Press Ctrl+Alt+F|Find an app or file, or say what to do: tea 5 min.", "\uE713|Right-click|The notch and the icon beside the clock have a menu. Settings is in the second." })
            {
                var w = t.Split('|'); var g = UI.Glyph(w[0], 18, Skin.Pick); Set.Row(c, w[1], w[2], null); var row = (DockPanel)c.Children[c.Children.Count - 1]; g.Width = 24; g.Margin = new Thickness(0, 0, 14, 0); DockPanel.SetDock(g, Dock.Left); row.Children.Insert(0, g);
            }
        }
        back.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible; ((TextBlock)next.Child).Text = n == 2 ? "Start" : "Next"; for (int i = 0; i < 3; i++) ((Border)dots.Children[i]).Background = i == n ? Skin.Pick : Skin.Track;
        System.Windows.Automation.AutomationProperties.SetHelpText(next, heads[n] + ". " + subs[n]); if (IsLoaded) next.Focus(); if (!Motions.Full || !IsLoaded) return;
        int k = 0; foreach (FrameworkElement el in page.Children) { var at = new TranslateTransform(on ? 26 : -26, 0); el.RenderTransform = at; at.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(340)) { BeginTime = TimeSpan.FromMilliseconds(35 * k), EasingFunction = new BackEase { Amplitude = .3, EasingMode = EasingMode.EaseOut } }); el.Opacity = 0; el.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { BeginTime = TimeSpan.FromMilliseconds(35 * k++) }); }
    }

    void Finish(bool yes)
    {
        if (done) return; done = true; if (!yes) foreach (var a in asks) a.Yes = false;
        try { var v = Answers(style, asks); Settings.Set((string)v[0], v[1], v.Skip(2).ToArray()); foreach (var a in asks) if (a.Do != null) a.Do(a.Yes); } catch (Exception e) { App.Log("welcome: " + e.Message); }
        if (!yes || !Motions.Full) { if (yes) Close(); Dispatcher.BeginInvoke(go); return; }
        double k = Scr.K; var p = island.PointToScreen(new Point(IslandW / 2, IslandH / 2)); new Rise(new Point(p.X / k, p.Y / k), go).Show(); island.Opacity = 0;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); fade.Completed += (s, e) => Close(); all.BeginAnimation(OpacityProperty, fade);
    }

    // ---- the notch on the last page, and its way up ----
    internal const double IslandW = 150, IslandH = 34;
    // neck: square corners at the top, once it hangs on the edge of the screen
    internal static Grid Island()
    {
        var row = new DockPanel { LastChildFill = false, Margin = new Thickness(12, 0, 14, 0), Children = { new Image { Source = Mascot.Get(Mood.Idle, 0), Width = 32, Height = 26 } } };
        var t = UI.Text(DateTime.Now.ToString("H:mm"), 13, UI.White, FontWeights.SemiBold); DockPanel.SetDock(t, Dock.Right); row.Children.Add(t);
        return new Grid { Width = IslandW, Height = IslandH, Children = { new Border { Background = UI.Black, Height = IslandH / 2, VerticalAlignment = VerticalAlignment.Top, Opacity = 0 }, new Border { Background = UI.Black, CornerRadius = new CornerRadius(IslandH / 2), Child = row } } };
    }

    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 8 };
        foreach (double at in new[] { 0, .07, .12, .17, .23, .3, .4, .8 })
        {
            var f = new Flight(300, 0); for (double t = 0; t < at; t += .004) f.Step(.004); var i = Island(); f.Pose(i, new Point(90, f.Y)); i.HorizontalAlignment = HorizontalAlignment.Left; i.VerticalAlignment = VerticalAlignment.Top;
            g.Children.Add(new Border { Width = 180, Height = 350, Margin = new Thickness(0, 0, 3, 0), ClipToBounds = true, Background = App.Dusk_, Child = i });
        }
        return new Window { Content = g };
    }
    internal static void Pictures(string dir, Action<Window, double, string> snap)
    {
        foreach (bool dark in new[] { false, true }) { Skin.Force = dark; for (int i = 0; i < 3; i++) { var w = new Welcome(() => { }) { done = true }; w.Go(i); w.all.Background = Skin.Back; snap(w, 562, Path.Combine(dir, "welcome-" + (dark ? "dark-" : "light-") + i + ".png")); w.Close(); } }
        var ring = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(12), Children = { Set.Switch(true, x => { }), new Control { Style = Hands.Ring(13, Skin.Pick.Color) } } }; snap(new Window { Content = new Grid { Background = Skin.Back, Children = { ring } } }, 90, Path.Combine(dir, "focus-ring.png"));
        Skin.Force = null; snap(Film(), 8 * 183, Path.Combine(dir, "film-welcome.png"));
    }
    internal static void Test(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "germu-first-" + System.Diagnostics.Process.GetCurrentProcess().Id), data = Path.Combine(dir, "data"); Directory.CreateDirectory(dir);
        Func<string, bool, bool> with = (name, folder) => { string f = Path.Combine(dir, name); if (folder) Directory.CreateDirectory(f); else { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, ""); } bool w = Wanted(dir); if (folder) Directory.Delete(f, true); else File.Delete(f); return w; };
        try
        {
            check("welcome: only for a fresh folder", Wanted(dir) && with("data", true) && with(@"data\startup.profile", false) && with("germu.log", false));
            check("welcome: never for someone who has settings, or ever ran G-Notch", !with(@"data\settings.txt", false) && !with(@"data\settings.txt.new", false) && !with(@"data\tasks.txt", false) && !with(@"data\webview", true) && !with("dock.off", false) && !with("wallpapers", true) && Wanted(dir));
        }
        finally { Directory.Delete(dir, true); }
        var win = new Welcome(() => { }) { done = true }; var v = Answers(win.style, win.asks); string bad = ""; int n = 0;
        for (int i = 0; i < 3; i++) { win.Go(i); foreach (var x in Hands.All(win)) { n++; if (Hands.NameOf(x).Length == 0) bad += " " + i; } } win.Close();
        check("welcome: closing it says no to every change, and everything has a name" + bad, bad == "" && n > 12 && v.Length == 12 && v.Where((x, i) => i > 1 && i % 2 == 1).All(x => false.Equals(x)));
        var fl = new Flight(500, 8); int s = 0; while (fl.Step(.004) && s < 1000) s++; check("welcome: the notch arrives in its place within a second and rests", s < 250 && fl.Y == 8 && fl.Tall == 1);
    }
}

// Crouches for a moment, springs up drawn long by its own speed, dives a little into the edge of the screen and hangs there.
class Flight
{
    double v, wait = .09; public readonly double To; public double Y, Tall = 1;
    public Flight(double from, double to) { Y = from; To = to; }
    public bool Step(double dt)
    {
        if (wait > 0) { wait -= dt; Tall = 1 - .22 * Math.Sin(Math.PI / 2 * Math.Min(1, 1 - wait / .09)); return true; }
        v += (-230 * (Y - To) - 21 * v) * dt; Y += v * dt; double goal = 1 + Math.Min(.7, Math.Abs(v) / 3200); Tall += (goal - Tall) * Math.Min(1, dt * 38);
        if (Math.Abs(v) > 4 || Math.Abs(Y - To) > .3 || Math.Abs(Tall - 1) > .004) return true; Y = To; Tall = 1; return false;
    }
    public void Pose(Grid i, Point at)
    {
        i.RenderTransformOrigin = new Point(.5, 0); i.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1 / Math.Sqrt(Tall), Tall), new TranslateTransform(at.X - Welcome.IslandW / 2, at.Y + (Tall < 1 ? Welcome.IslandH * (1 - Tall) : 0)) } };
        i.Children[0].Opacity = To > 0 ? 0 : Y > 1 ? 0 : 1;
        var face = ((Border)i.Children[1]).Child; face.RenderTransformOrigin = new Point(.5, .5); face.RenderTransform = new ScaleTransform(1, Math.Pow(Tall, -1.5));   // only the glass stretches, not she
    }
}
class Rise : Window
{
    internal Rise(Point centre, Action go)
    {
        UI.Overlay(this, true); double top = centre.Y - Welcome.IslandH / 2, mid = Scr.Mid, half = Math.Abs(centre.X - mid) + Welcome.IslandW; IsHitTestVisible = false; Title = App.Name;
        Left = mid - half; Top = Scr.T; Width = half * 2; Height = Math.Max(60, centre.Y - Scr.T + 60); var i = Welcome.Island(); i.HorizontalAlignment = HorizontalAlignment.Left; i.VerticalAlignment = VerticalAlignment.Top; Content = i;
        double y0 = top - Scr.T, x0 = centre.X - mid; var f = new Flight(y0, Notch.Floats ? 8 : 0); Action pose = () => f.Pose(i, new Point(half + x0 * Math.Max(0, Math.Min(1, (f.Y - f.To) / Math.Max(1, y0))), f.Y)); pose();
        var run = new SpringRun(dt => { bool more = true; for (double left = dt; left > 0 && more; left -= .004) more = f.Step(Math.Min(.004, left)); pose(); if (!more) Dispatcher.BeginInvoke(new Action(() => Land(go))); return more; });
        ContentRendered += (s, e) => run.Go();
    }
    // the real notch takes its place underneath, then this one goes
    void Land(Action go) { try { go(); } finally { var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)) { BeginTime = TimeSpan.FromMilliseconds(120) }; a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); } }
}
