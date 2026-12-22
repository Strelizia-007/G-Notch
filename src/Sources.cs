using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WF = System.Windows.Forms;

// Which player the notch shows when several are open. Windows names the current one; you can follow another, and leave some out for good.
static class Sources
{
    public static List<string> Hidden { get { return Settings.Get("media.hidden", "").Split('|').Where(x => x.Length > 0).ToList(); } }

    // follow: the player you chose; current: the one Windows names; null: nothing to show
    internal static string Pick(string follow, string current, IList<string> open, ICollection<string> hidden, Func<string, bool> playing)
    {
        if (follow.Length > 0 && open.Contains(follow) && !hidden.Contains(follow)) return follow;
        if (current == null || !hidden.Contains(current)) return current;
        var rest = open.Where(x => x.Length > 0 && !hidden.Contains(x)).ToList(); return rest.FirstOrDefault(playing) ?? rest.FirstOrDefault();
    }

    // Windows' own name for an app whose id says nothing: Firefox is a number, a web app is Chrome plus a code
    static readonly Dictionary<string, string> names = new Dictionary<string, string>();
    internal static bool Odd(string id) { return id.Contains("_crx_") || Regex.IsMatch(id, "^[0-9A-Fa-f]{12,}$"); }
    public static string Name(string id)
    {
        string n; if (names.TryGetValue(id, out n)) return n; n = Media.Short(id);
        if (Odd(id)) { string key = AppId.Key(id), says = ShellIcon.Name(key); n = says != key ? says : id.Contains("_crx_") ? "Web app" : "Browser"; }
        if (n.Length > 24) n = n.Substring(0, 23) + "\u2026"; return names[id] = n;
    }

    public static void Hide(string id)
    {
        var l = Hidden; if (!l.Contains(id)) l.Add(id); Settings.Set("media.hidden", string.Join("|", l), "media.follow", Media.Follow == id ? "" : Media.Follow); Media.Look();
    }
    public static void PutBack(string id) { Settings.Set("media.hidden", string.Join("|", Hidden.Where(x => x != id))); Media.Look(); }

    public static PopMenu Fill(PopMenu m)
    {
        string now = Media.App;
        foreach (var x in Media.Players()) { string id = x; if (id != now) m.Item("\uE8AB", "Switch to " + Name(id), () => Media.Choose(id)); }
        if (Media.Follow.Length > 0) m.Item("\uE8D6", "Whichever plays", () => Media.Choose(""));
        if (now.Length > 0) m.Item("\uED1A", "Never show " + Name(now), () => Hide(now)).Note("You can put it back in Settings, Music."); return m;
    }
    public static PopMenu Menu()
    {
        double k = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; var p = WF.Control.MousePosition;
        return Fill(new PopMenu(p.X / k, p.Y / k + 8) { Down = true }.Header(Media.App.Length > 0 ? "Playing from " + Name(Media.App) : "Nothing playing"));
    }

    // the settings row
    public static void Row(StackPanel card, Action again)
    {
        var l = Hidden; if (l.Count == 0) { Set.Row(card, "Hidden players", "None. Right-click the player in the open notch to leave one out.", null); return; }
        Set.Row(card, "Hidden players", string.Join(", ", l.Select(Name)) + ". The notch leaves " + (l.Count == 1 ? "it" : "them") + " out.", Set.Button("Put back", () =>
        {
            if (l.Count == 1) { PutBack(l[0]); again(); return; }
            double k = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; var p = WF.Control.MousePosition; var m = new PopMenu(p.X / k, p.Y / k + 6) { Down = true }.Header("Put back");
            foreach (var x in l) { string id = x; m.Item("\uE7B3", Name(id), () => { PutBack(id); again(); }); } m.Show();
        }));
    }
}

// Two covers on one place, like cards in a hand: the new one swings in over the old one, which slips away beneath it, and the new cover's own colour washes out from behind.
class CoverSwap : Grid
{
    readonly Border cover, old, shade; readonly Ellipse wash = new Ellipse { IsHitTestVisible = false }; readonly FrameworkElement names; readonly double size; readonly SpringRun run;
    readonly ScaleTransform cs = new ScaleTransform(), os = new ScaleTransform(), ws = new ScaleTransform(); readonly RotateTransform cr = new RotateTransform(), or = new RotateTransform(); readonly TranslateTransform ct = new TranslateTransform(), ot = new TranslateTransform(), st = new TranslateTransform(), nt = new TranslateTransform();
    double p = 1, vp, q = 1, vq, n = 1, vn, t;

    public CoverSwap(Border cover, FrameworkElement names)
    {
        this.cover = cover; this.names = names; size = cover.Width; run = new SpringRun(Step); var mid = new Point(.5, .5); VerticalAlignment = VerticalAlignment.Center;
        old = new Border { Width = size, Height = size, CornerRadius = cover.CornerRadius, Tag = "own", BorderBrush = UI.B(0x40FFFFFF), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed, RenderTransformOrigin = new Point(.5, .9), RenderTransform = new TransformGroup { Children = { os, or, ot } } };
        shade = new Border { Width = size + 8, Height = size + 8, Margin = new Thickness(-4), CornerRadius = new CornerRadius(cover.CornerRadius.TopLeft + 4), Tag = "own", Background = UI.B(0x40000000), Opacity = 0, IsHitTestVisible = false, RenderTransformOrigin = mid, RenderTransform = new TransformGroup { Children = { cs, cr, st } } };
        wash.Width = wash.Height = size * 2.6; wash.Margin = new Thickness(-size * .8); wash.Opacity = 0; wash.RenderTransformOrigin = mid; wash.RenderTransform = ws;
        cover.RenderTransformOrigin = new Point(.5, .9); cover.RenderTransform = new TransformGroup { Children = { cs, cr, ct } }; if (names != null) names.RenderTransform = nt;
        Children.Add(wash); Children.Add(old); Children.Add(shade); Children.Add(cover); Pose();
    }
    public void Go(Brush before, Color c)
    {
        old.Background = before; var g = new RadialGradientBrush(Color.FromArgb(0xC0, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)); g.Freeze(); wash.Fill = g;
        p = q = n = t = 0; vp = vq = vn = 0; old.Visibility = Visibility.Visible; Pose(); run.Go();
    }
    internal bool Step(double dt)
    {
        t += dt; Notch.Step(ref p, ref vp, 1, dt, 190, 18); if (t > .04) Notch.Step(ref q, ref vq, 1, dt, 150, 20); if (t > .09) Notch.Step(ref n, ref vn, 1, dt, 230, 21);
        bool moving = t < 1 && (t < .3 || Math.Abs(1 - p) + Math.Abs(1 - q) + Math.Abs(1 - n) > .004 || Math.Abs(vp) + Math.Abs(vq) + Math.Abs(vn) > .02); if (!moving) { p = q = n = 1; t = 1; old.Visibility = Visibility.Collapsed; old.Background = null; }
        Pose(); return moving;
    }
    void Pose()
    {
        double lift = Math.Sin(Math.PI * Math.Max(0, Math.Min(1, p))), far = size * .92;
        cs.ScaleX = cs.ScaleY = .8 + .2 * p + .12 * lift; cr.Angle = (1 - p) * 20; ct.X = (1 - p) * far; ct.Y = -5 * lift; cover.Opacity = Math.Min(1, p * 5); st.X = ct.X + 2 * lift; st.Y = ct.Y + 6 * lift; shade.Opacity = lift;
        os.ScaleX = os.ScaleY = 1 - .26 * q; or.Angle = -16 * q; ot.X = -size * .42 * q; ot.Y = 3 * q; old.Opacity = Math.Max(0, 1 - q * q);
        double w = Math.Min(1, t / .75); ws.ScaleX = ws.ScaleY = .35 + .75 * (1 - (1 - w) * (1 - w)); wash.Opacity = w >= 1 ? 0 : Math.Min(1, w * 5) * (1 - w);
        if (names != null) { nt.X = (1 - n) * 22; names.Opacity = Math.Max(0, Math.Min(1, n)); }
    }

    // eight moments side by side, for --render
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; Func<uint, uint, Brush> b = (x, y) => { var g = new LinearGradientBrush(((SolidColorBrush)UI.B(x)).Color, ((SolidColorBrush)UI.B(y)).Color, 60); g.Freeze(); return g; };
        foreach (double at in new[] { 0, .06, .12, .18, .25, .34, .5, .9 })
        {
            var c = new Border { Width = 62, Height = 62, CornerRadius = new CornerRadius(16), Background = b(0xFFFF7A59, 0xFF7A1F5C) }; var title = new StackPanel { Children = { UI.Text("Harbour", 15, UI.White, FontWeights.SemiBold), UI.Text("The Tides", 12, UI.Grey, FontWeights.Normal) }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(13, 0, 0, 0) };
            var s = new CoverSwap(c, title); s.Go(b(0xFF2FD37A, 0xFF0C4A3A), Color.FromRgb(0xFF, 0x7A, 0x59)); s.run.Stop(); s.old.Visibility = Visibility.Visible; if (at == 0) { s.p = s.q = s.n = s.t = s.vp = s.vq = s.vn = 0; s.Pose(); } for (double x = 0; x < at; x += .01) s.Step(.01);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(26, 20, 10, 20) }; row.Children.Add(s); row.Children.Add(title); all.Children.Add(new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(26), Margin = new Thickness(3), Width = 206, ClipToBounds = true, Child = row });
        }
        return new Window { Content = all };
    }
}

partial class Notch
{
    CoverSwap swapWide, swapMini; string playedBy = "";
    // the cover with room for the old one beside it, and the menu of players on a right-click anywhere in the player
    CoverSwap Deck(Border cover, FrameworkElement names, Panel player)
    {
        if (player.Background == null) player.Background = Brushes.Transparent;
        player.MouseRightButtonUp += (s, e) => { if (Media.App.Length == 0 && Media.Players().Count == 0) return; e.Handled = true; openTimer.Stop(); OpenSources(); };
        return new CoverSwap(cover, names);
    }
    void OpenSources()
    {
        keepOpenUntil = DateTime.Now.AddMinutes(1); var m = Sources.Menu(); m.Closed += (s, e) => { keepOpenUntil = DateTime.Now.AddSeconds(2.5); collapseTimer.Start(); }; App.Open(m); if (!m.IsVisible) keepOpenUntil = DateTime.Now.AddSeconds(2.5);   // the notch stays while you choose, and a moment longer to show the switch
    }
    // before the new cover is painted: another app took over
    void PassCovers()
    {
        string now = Media.App, was = playedBy; playedBy = now; if (now == was || now.Length == 0 || was.Length == 0 || !expanded || !SystemParameters.ClientAreaAnimation) return;
        var c = UI.Accent.Color; try { if (Media.ArtBytes != null) using (var b = new System.Drawing.Bitmap(new System.IO.MemoryStream(Media.ArtBytes))) { var d = Theme.Dominant(b); c = Color.FromRgb(d.R, d.G, d.B); } } catch (ArgumentException) { }   // a kind of picture this can't open
        if (Mini) { swapMini.Go(cArt.Background, c); tint.BeginAnimation(OpacityProperty, null); tint.Opacity = 0; } else swapWide.Go(art.Background, c);   // the cover's colours behind the page come up anew (Layout)
    }
    internal void TrySources() { Open(); App.Log("sources: " + Media.Players().Count + " open, " + Sources.Hidden.Count + " hidden, showing " + (Media.App.Length == 0 ? "none" : Sources.Name(Media.App))); OpenSources(); }
    internal void TrySwap() { Open(); if (Mini) swapMini.Go(cArt.Background, UI.Accent.Color); else swapWide.Go(art.Background, UI.Accent.Color); }
}
