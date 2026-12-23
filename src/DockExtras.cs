using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Two things the icons of the dock can do besides opening apps: show and change an app's sound, and stand together in a group.
partial class DockBar
{
    // ---- sound: an app that is playing has small moving bars on its icon; scroll there for its volume, middle click mutes it (Mouse_ in DockMarks.cs) ----
    static bool SoundOn { get { return Settings.Bool("dock.sound", true); } }
    volatile bool hearing; readonly Dictionary<string, double> heard = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    class Bars { public Border View; public Border[] Bar = new Border[3]; public TextBlock Mute; public double Level; }
    readonly Dictionary<Item, Bars> bars = new Dictionary<Item, Bars>();

    void Sound(Item it)
    {
        it.View.MouseWheel += (s, e) => { if (it.Exe == null || !SoundOn) return; e.Handled = true; int way = Math.Sign(e.Delta); ChangeSound(it, a => { a.Volume = Math.Round(a.Volume * 25 + way) / 25; }); };
    }
    void ChangeSound(Item it, Action<AppVolume.Item> go)
    {
        try
        {
            var a = AppVolume.Read().FirstOrDefault(x => string.Equals(x.Key, it.Exe, StringComparison.OrdinalIgnoreCase)); if (a == null) { Osd.Show("\uE74F", it.Name + " has no sound", -1); return; }
            go(a); bool m = a.Muted; Osd.Show(Shown.SoundGlyph(a.Volume, m), m ? it.Name + " muted" : it.Name, m ? 0 : a.Volume); Hear();
        }
        catch (Exception e) { App.Log("app volume: " + e.Message); }
    }
    // Who is playing is looked up every second and a half, away from the screen's thread; how loud, eight times a second while someone is.
    void Hear()
    {
        if (hearing || !active || tucked || !SoundOn) { if (!SoundOn && bars.Count > 0) Quiet(); return; } hearing = true; foreach (var gone in bars.Keys.Except(items).ToList()) bars.Remove(gone); var mine = items.Where(i => i.Exe != null || i.Members != null).ToList(); bool none = bars.Count == 0;
        Task.Run(() =>
        {
            var all = AppVolume.Read(); var until = DateTime.UtcNow.AddSeconds(1.4); bool first = true;
            do
            {
                var now = all.Where(a => a.Path.Length > 0).Select(a => new { a.Key, Level = a.Playing && (Sounds.Now != null || !string.Equals(a.Key, SelfExe, StringComparison.OrdinalIgnoreCase)) ? a.Peak : 0, Muted = a.Muted }).ToList(); if (!first && now.All(x => x.Level < .001)) break;
                if (!none || now.Any(x => x.Level >= .001 || x.Muted))   // else there is nothing to draw: the screen's thread sleeps on
                    Dispatcher.BeginInvoke(new Action(() => { foreach (var it in mine) { var x = now.Where(n => Has(it, n.Key)).OrderByDescending(n => n.Level).FirstOrDefault(); Draw(it, x == null ? 0 : x.Level, x != null && x.Muted); } })); first = false; Thread.Sleep(125);
            } while (DateTime.UtcNow < until);
        }).ContinueWith(t => { hearing = false; if (t.Exception != null) App.Log("sound on icons: " + t.Exception.InnerException.Message); });
    }
    void Quiet() { foreach (var b in bars.Values) b.View.Visibility = Visibility.Collapsed; }
    static bool Has(Item it, string exe) { return it.Members != null ? it.Members.Contains(exe, StringComparer.OrdinalIgnoreCase) : string.Equals(it.Exe, exe, StringComparison.OrdinalIgnoreCase); }
    void Draw(Item it, double level, bool muted)
    {
        Bars b; double last; string key = it.Exe ?? it.Name; heard.TryGetValue(key, out last); double now = Environment.TickCount / 1000.0; if (level >= .001) heard[key] = last = now; bool on = muted || last > 0 && now - last < 2 && now >= last;
        if (!bars.TryGetValue(it, out b))
        {
            if (!on) return; b = new Bars(); var row_ = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 3; i++) row_.Children.Add(b.Bar[i] = new Border { Width = 2.2, Height = 3, CornerRadius = new CornerRadius(1.1), Background = UI.Exact, Margin = new Thickness(.8, 0, .8, 0), VerticalAlignment = VerticalAlignment.Center });
            b.Mute = UI.Glyph("\uE74F", 9, UI.Exact); b.Mute.HorizontalAlignment = HorizontalAlignment.Center; b.View = new Border { Width = 20, Height = 17, CornerRadius = new CornerRadius(8.5), Background = UI.Badge, BorderBrush = UI.BadgeEdge, BorderThickness = new Thickness(1), IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Child = new Grid { Children = { row_, b.Mute } } };
            Corners(it).Children.Add(b.View); bars[it] = b;
        }
        b.View.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return; bool left = Counted(it); b.View.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right; b.View.Margin = left ? new Thickness(-5, -4, 0, 0) : new Thickness(0, -3, -4, 0); b.Mute.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
        b.Level += (Math.Min(1, Math.Sqrt(level) * 1.25) - b.Level) * .6; double t = Environment.TickCount / 1000.0; for (int i = 0; i < 3; i++) { b.Bar[i].Visibility = muted ? Visibility.Collapsed : Visibility.Visible; b.Bar[i].Height = Math.Round(2.5 + 8 * b.Level * (.55 + .45 * Math.Sin(t * (9 + i * 2.3) + i * 2)), 1); }
    }

    // ---- groups: drop one app on another and they share a place; a click fans them out ----
    public class Group { public string Name; public List<string> Apps; }
    internal static List<Group> ReadGroups(string s) { return s.Split(new[] { "||" }, StringSplitOptions.RemoveEmptyEntries).Select(g => g.Split('|')).Where(p => p.Length >= 3).Select(p => new Group { Name = p[0], Apps = p.Skip(1).ToList() }).ToList(); }
    internal static string WriteGroups(List<Group> g) { return string.Join("||", g.Where(x => x.Apps.Count > 1).Select(x => x.Name.Replace("|", " ") + "|" + string.Join("|", x.Apps))); }   // one app alone is no group
    internal static List<Group> Groups() { return ReadGroups(Settings.Get("dock.groups", "")); }
    static void Keep(List<Group> g) { Settings.Set("dock.groups", WriteGroups(g)); App.RebuildDock(); }
    // app joins the group or app it was dropped on
    internal static List<Group> Join(List<Group> all, string app, string onApp, string onGroup)
    {
        if (string.Equals(app, onApp, StringComparison.OrdinalIgnoreCase)) return all; foreach (var g in all) g.Apps.RemoveAll(a => string.Equals(a, app, StringComparison.OrdinalIgnoreCase)); var to = onGroup == null ? null : all.FirstOrDefault(g => g.Name == onGroup);
        if (to != null) to.Apps.Add(app); else if (onApp != null) { int n = 1; string name = "Group"; while (all.Any(g => g.Name == name)) name = "Group " + ++n; all.Add(new Group { Name = name, Apps = new List<string> { onApp, app } }); } return all.Where(g => g.Apps.Count > 1).ToList();
    }
    internal static void TakeOut(string group, string app) { var all = Groups(); var g = all.FirstOrDefault(x => x.Name == group); if (g != null) g.Apps.RemoveAll(a => string.Equals(a, app, StringComparison.OrdinalIgnoreCase)); Keep(all); }
    internal static bool Rename(string from, string to) { to = to.Replace("|", " ").Trim(); var all = Groups(); var g = all.FirstOrDefault(x => x.Name == from); if (g == null || to.Length == 0 || all.Any(x => x != g && x.Name == to)) return false; g.Name = to; Keep(all); return true; }
    internal static void Ungroup(string name) { Keep(Groups().Where(g => g.Name != name).ToList()); }
    // Apps you pinned here yourself (Start menu, Settings > Dock): programs, app IDs or shortcuts, after the pins of Windows' taskbar.
    static List<string> taskbarPins = new List<string>();   // of the last LoadPins, removed ones too
    internal static List<string> Own() { return Settings.Get("dock.apps", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList(); }
    internal static bool Has(IEnumerable<string> all, string app) { return all.Any(a => SameApp(a, app)); }
    internal static List<string> Without(IEnumerable<string> all, params string[] apps) { return all.Where(a => !Has(apps.Where(x => x != null), a)).ToList(); }
    static bool IsLink(string app) { return app.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || app.EndsWith(".url", StringComparison.OrdinalIgnoreCase); }
    static string LinkTo(string lnk) { return Shortcut.Target(lnk) ?? AppId.KeyOfLink(lnk); }
    internal static List<string> Pins() { return taskbarPins.Concat(Own()).Where(a => !Gone(a) && (AppId.Exists(a) || IsLink(a) && System.IO.File.Exists(a))).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }
    internal static bool OnDock(string app) { return !Gone(app) && (Has(taskbarPins, app) || Has(Own(), app)) || Grouped(app); }
    internal static void Pin(string app)
    {
        Settings.Set("dock.removed", string.Join("|", Without(Removed(), app, IsLink(app) ? LinkTo(app) : null)));
        if (!Has(taskbarPins, app) && !Has(Own(), app)) Settings.Set("dock.apps", string.Join("|", Own().Concat(new[] { app }))); App.RebuildDock();
    }
    internal static void Unpin(string app)
    {
        Settings.Set("dock.apps", string.Join("|", Without(Own(), app))); if (Has(taskbarPins, app)) TakeOff(app);
        var g = Groups().FirstOrDefault(x => Has(x.Apps, app)); if (g != null) TakeOut(g.Name, app); else App.RebuildDock();
    }
    static bool Grouped(string exe) { return exe != null && Groups().Any(g => g.Apps.Contains(exe, StringComparer.OrdinalIgnoreCase)); }

    const string AppData = "germu.app";
    void Dragging(Item it)
    {
        Point from = new Point(); bool armed = false; Border halo = null; Action off = () => { if (halo != null) it.View.Children.Remove(halo); halo = null; };
        bool app = it.Exe != null && !string.Equals(it.Exe, SelfExe, StringComparison.OrdinalIgnoreCase) && it.Place == null; if (!app && it.Members == null) return;
        if (app)
        {
            it.View.PreviewMouseLeftButtonDown += (s, e) => { from = e.GetPosition(row); armed = true; };
            it.View.PreviewMouseMove += (s, e) => { if (!armed || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(row) - from).Length < 9) return; armed = false; preview.Hide(); it.View.Opacity = .45; try { DragDrop.DoDragDrop(it.View, new DataObject(AppData, it.Exe), DragDropEffects.Move); } finally { it.View.Opacity = 1; mouseX = double.NaN; StartAnimating(); } };
        }
        it.View.AllowDrop = true; Func<DragEventArgs, string> what = e => { var x = e.Data.GetDataPresent(AppData) ? e.Data.GetData(AppData) as string : null; return x == null || string.Equals(x, it.Exe, StringComparison.OrdinalIgnoreCase) || it.Members != null && it.Members.Contains(x, StringComparer.OrdinalIgnoreCase) ? null : x; };
        DragEventHandler over = (s, e) => { if (!e.Data.GetDataPresent(AppData)) return; e.Handled = true; bool ok = what(e) != null; e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None; if (ok && halo == null) it.View.Children.Insert(0, halo = new Border { Width = IconSize + 12, Height = IconSize + 12, CornerRadius = new CornerRadius(15), BorderBrush = UI.Accent, BorderThickness = new Thickness(2), Background = UI.B(0x33FFFFFF), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }); };
        it.View.PreviewDragEnter += over; it.View.PreviewDragOver += over; it.View.DragLeave += (s, e) => off();
        it.View.PreviewDrop += (s, e) => { off(); if (!e.Data.GetDataPresent(AppData)) return; e.Handled = true; string x = what(e); if (x == null) return; string on = it.Exe, name = it.Members != null ? it.Name : null; Dispatcher.BeginInvoke(new Action(() => Keep(Join(Groups(), x, on, name)))); };   // after the drag itself is over: the dock is built anew
    }
    // up to four of its apps, small, on one tile
    static BitmapSource GroupIcon(IEnumerable<string> apps, int px)
    {
        var v = new DrawingVisual(); using (var c = v.RenderOpen())
        {
            c.DrawRoundedRectangle(UI.B(0x4DFFFFFF), new Pen(UI.B(0x40FFFFFF), px * .015), new Rect(px * .03, px * .03, px * .94, px * .94), px * .24, px * .24); int i = 0; bool two = apps.Count() == 2; double s = px * (two ? .40 : .36);
            foreach (var a in apps.Take(4)) { var pic = ShellIcon.Get(a, px); if (pic != null) c.DrawImage(pic, new Rect(px * (two ? .08 : .115) + i % 2 * px * (two ? .44 : .41), two ? px * .3 : px * .115 + i / 2 * px * .41, s, s)); i++; }
        }
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
    void GroupClick(Item it) { double cx, top; Anchor(it.View, out cx, out top); App.Open(new GroupPop(it.Name, it.Members, cx, top)); }
    void GroupMenu(Item it)
    {
        double cx, top; Anchor(it.View, out cx, out top); string name = it.Name; var apps = it.Members;
        new PopMenu(cx, top).Header(name).Item("\uE8A7", "Open all " + apps.Length, () => { foreach (var a in apps) AppId.Launch(a); }).Item("\uE8AC", "Rename", () => { double x, y; Anchor(it.View, out x, out y); App.Open(new GroupPop(name, apps, x, y, true)); }).Line().Item("\uE738", "Ungroup", () => Ungroup(name)).Item("\uE74D", "Remove from dock", () => { Ungroup(name); foreach (var a in apps) TakeOff(a); App.RebuildDock(); }).Show();
    }
    internal static string NameOf(string exe)
    {
        if (exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return "File Explorer"; string n = null; if (AppId.IsKey(exe)) n = ShellIcon.Name(exe); else try { n = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch (Exception) { } return string.IsNullOrWhiteSpace(n) ? System.IO.Path.GetFileNameWithoutExtension(exe) : n;
    }
    // to an app: its next window, or a new start
    internal static void Go(string exe)
    {
        var w = OpenWindows().Where(p => string.Equals(p.Value, exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToList(); if (w.Count == 0) { AppId.Launch(exe); return; } App.Bring(w[(w.IndexOf(Native.GetForegroundWindow()) + 1) % w.Count]);
    }
}

class GroupPop : DockPop
{
    const double W = 86;
    public GroupPop(string group, string[] apps, double cx, double bottom, bool rename = false) : base(Math.Max(3, Math.Min(4, apps.Length)) * W + 50, cx, bottom)
    {
        Tag = "group " + group; var name = new TextBox { Text = group, FontFamily = UI.Font, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = UI.White, CaretBrush = UI.White, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(4, 0, 4, 4), ToolTip = "Click to rename", MaxLength = 30 };
        Action keep = () => { if (name.Text.Trim() != group && DockBar.Rename(group, name.Text)) group = name.Text.Trim(); }; name.KeyDown += (s, e) => { if (e.Key == Key.Enter) { keep(); Close(); } }; Closing += (s, e) => keep(); Body.Children.Add(name);
        var open = new HashSet<string>(DockBar.OpenWindows().Values, StringComparer.OrdinalIgnoreCase); var grid = new WrapPanel(); Body.Children.Add(grid);
        foreach (var a in apps)
        {
            string exe = a, n = DockBar.NameOf(exe); var t = Tile(new Image { Source = ShellIcon.Get(exe, 60), Width = 40, Height = 40 }, n, null, W); t.ToolTip = n; t.Children.Add(new Border { Width = 12, Height = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 4, 0, 0), Background = open.Contains(exe) ? UI.Accent : Brushes.Transparent }); Parts.Add(t); grid.Children.Add(t);
            t.MouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); DockBar.Go(exe); };
            t.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuHere().Header(n).Item("\uE8A7", "Open", () => DockBar.Go(exe)).Item("\uE738", "Take out of the group", () => DockBar.TakeOut(group, exe)).Show(); };
        }
        if (rename) Loaded += (s, e) => { name.Focus(); name.SelectAll(); };
    }
}
