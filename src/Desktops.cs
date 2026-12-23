using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

// Another virtual desktop: the desktops slide past in the notch. Windows keeps their order, names and wallpapers in the registry and says when that changes, so nothing is polled.
// shortcut: Windows does not document these values; should an update move them, this stays silent
static class Desktops
{
    [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool below, int what, SafeWaitHandle bell, bool async);
    const string Place = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
    static readonly object gate = new object(); static RegistryKey key; static AutoResetEvent bell; static RegisteredWaitHandle wait; static string last;
    static readonly Dictionary<string, ImageSource> pictures = new Dictionary<string, ImageSource>();   // small ones, for the cards
    public static event Action<Card> Moved;
    public class Card { public int From, To; public string Name; public ImageSource[] Pictures; }

    public static void Start() { Sync(); Settings.Changed += Sync; }
    static void Sync()
    {
        bool on = Settings.Enabled && Settings.Bool("desktops.on", true);
        lock (gate)
        {
            if (on == (key != null)) return;
            if (!on) { wait.Unregister(null); key.Dispose(); key = null; bell.Dispose(); return; }
            key = Registry.CurrentUser.OpenSubKey(Place); if (key == null) return;
            bell = new AutoResetEvent(false); last = Id(key.GetValue("CurrentVirtualDesktop") as byte[]); if (!Listen()) { App.Log("desktops: no registry events"); }
            wait = ThreadPool.RegisterWaitForSingleObject(bell, (s, late) => Look(), null, -1, false);
        }
    }
    static bool Listen() { return RegNotifyChangeKeyValue(key.Handle, false, 4 | 0x10000000, bell.SafeWaitHandle, true) == 0; }   // a value changed; stays when the thread that asked ends

    // on a pool thread
    static void Look()
    {
        try
        {
            Card c;
            lock (gate)
            {
                if (key == null) return; Listen();   // before reading: a change right after it rings again
                byte[] all = key.GetValue("VirtualDesktopIDs") as byte[], now = key.GetValue("CurrentVirtualDesktop") as byte[]; string id = Id(now); if (id == null || id == last) return;
                int to = Index(all, now), from = Index(all, last == null ? null : new Guid(last).ToByteArray()); if (to < 0) return; last = id; int n = all.Length / 16; if (n < 2) return;
                string name; var pics = new ImageSource[n]; for (int i = 0; i < n; i++) using (var k = key.OpenSubKey("Desktops\\" + Id(all.Skip(i * 16).Take(16).ToArray()))) pics[i] = Picture(k == null ? null : k.GetValue("Wallpaper") as string);
                using (var k = key.OpenSubKey("Desktops\\" + id)) name = k == null ? null : k.GetValue("Name") as string;
                c = new Card { From = from < 0 ? to : from, To = to, Name = name, Pictures = pics };   // the one you came from was closed
            }
            App.UI.BeginInvoke(new Action(() => Show(c)));
        }
        catch (Exception e) { App.Log("desktops: " + e.Message); }
    }
    internal static void Show(Card c) { if (Moved != null) Moved(c); }

    internal static string Id(byte[] b) { return b == null || b.Length != 16 ? null : new Guid(b).ToString("B").ToUpperInvariant(); }
    // which of the desktops, 16 bytes each and one after the other, this one is; -1: none
    internal static int Index(byte[] all, byte[] one)
    {
        if (all == null || one == null || one.Length != 16 || all.Length % 16 != 0) return -1; for (int i = 0; i < all.Length; i += 16) if (all.Skip(i).Take(16).SequenceEqual(one)) return i / 16; return -1;
    }
    internal static string Says(string name, int n) { name = (name ?? "").Trim(); return name.Length == 0 ? "Desktop " + (n + 1) : name.Length > 26 ? name.Substring(0, 25) + "\u2026" : name; }

    static ImageSource Picture(string file)
    {
        if (string.IsNullOrEmpty(file)) return null; ImageSource have; if (pictures.TryGetValue(file, out have)) return have; if (pictures.Count > 40) pictures.Clear();
        try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 120; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); have = b; } catch (Exception) { }   // gone, or not a picture: a plain card
        return pictures[file] = have;
    }
}

// The desktops as small glass cards on a rail. The rail runs to the new one with a little weight, the cards lean into it, and the name comes along.
class DeskCards : Grid
{
    const double W = 54, H = 34, Gap = 60, View = 176, Tall = 54;
    readonly Canvas rail = new Canvas { Width = View, Height = Tall }; readonly List<Border> cards = new List<Border>(); readonly List<Border> rings = new List<Border>();
    readonly TextBlock name = UI.Text("", 13, UI.White, FontWeights.SemiBold), count = UI.Text("", 10.5, UI.Grey, FontWeights.Normal); readonly StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; readonly TranslateTransform wt = new TranslateTransform();
    readonly SpringRun run; double at, v, open, vo, want; int to;
    static readonly Brush Shine = Frozen(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x78, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x1C, 255, 255, 255), .46), new GradientStop(Color.FromArgb(0, 255, 255, 255), .48), new GradientStop(Color.FromArgb(0x30, 0, 0, 0), 1) }, 72));
    static Brush Frozen(Brush b) { b.Freeze(); return b; }

    public DeskCards()
    {
        run = new SpringRun(Step); Visibility = Visibility.Collapsed; IsHitTestVisible = false; Height = Tall; HorizontalAlignment = HorizontalAlignment.Center; words.Children.Add(name); words.Children.Add(count); words.RenderTransform = wt; words.Margin = new Thickness(4, 0, 0, 2);
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { rail, words } });
    }
    public double Wide { get { words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return View + words.DesiredSize.Width + 26; } }

    public void Go(Desktops.Card c, bool fresh)
    {
        if (fresh) { at = c.From; v = 0; open = .3; vo = 0; } to = c.To; want = 1; name.Text = Desktops.Says(c.Name, c.To); count.Text = (c.To + 1) + " of " + c.Pictures.Length; Fill(c.Pictures); Pose(); run.Go();
    }
    internal void Settle() { run.Stop(); for (int i = 0; i < 400 && Step(.02); i++) { } }
    public void Gather() { if (want == 0) return; want = 0; run.Go(); }

    void Fill(ImageSource[] pics)
    {
        rail.Children.Clear(); cards.Clear(); rings.Clear(); var a = Theme.Accent; Brush plain = Frozen(new LinearGradientBrush(Theme.Shade(a, .1, 0xFF), Theme.Shade(a, -.65, 0xFF), 60)); var r = new CornerRadius(9);
        foreach (var p in pics)
        {
            var ring = new Border { Width = W + 6, Height = H + 6, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2), BorderBrush = UI.Accent, Margin = new Thickness(-3) };
            var g = new Grid { Children = { new Border { CornerRadius = r, Background = p == null ? plain : Frozen(new ImageBrush(p) { Stretch = Stretch.UniformToFill }) }, new Border { CornerRadius = r, Background = Shine, BorderBrush = UI.B(0x66FFFFFF), BorderThickness = new Thickness(1) }, ring } };
            var c = new Border { Width = W, Height = H, Child = g, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new SkewTransform(), new TranslateTransform() } } }; Canvas.SetTop(c, (Tall - H) / 2); Canvas.SetLeft(c, (View - W) / 2); rail.Children.Add(c); cards.Add(c); rings.Add(ring);
        }
    }
    bool Step(double dt)
    {
        Notch.Step(ref at, ref v, to, dt, 150, 17); Notch.Step(ref open, ref vo, want, dt, want == 0 ? 320 : 220, want == 0 ? 36 : 19);
        bool moving = Math.Abs(to - at) > .002 || Math.Abs(v) > .02 || Math.Abs(want - open) > .004 || Math.Abs(vo) > .02; if (!moving) { at = to; v = vo = 0; open = want; } Pose(); return moving;
    }
    void Pose()
    {
        double lean = Math.Max(-13, Math.Min(13, -v * 1.7)), stretch = Math.Min(.1, Math.Abs(v) * .012);
        for (int i = 0; i < cards.Count; i++)
        {
            double d = i - at, far = Math.Abs(d), s = (1 - .22 * Math.Min(1.4, far)) * (.7 + .3 * open); var g = ((TransformGroup)cards[i].RenderTransform).Children;
            ((ScaleTransform)g[0]).ScaleX = s * (1 + stretch); ((ScaleTransform)g[0]).ScaleY = s * (1 - stretch); ((SkewTransform)g[1]).AngleX = lean; ((TranslateTransform)g[2]).X = d * Gap * open; ((TranslateTransform)g[2]).Y = 1.5 * Math.Min(1.5, far);
            cards[i].Opacity = Math.Max(0, Math.Min(1, (1.75 - far) * 1.33)) * Math.Max(0, Math.Min(1, open * 1.4)) * (1 - .35 * Math.Min(1, far)); rings[i].Opacity = Math.Max(0, 1 - far * 1.8); Panel.SetZIndex(cards[i], 100 - (int)(far * 10));
        }
        double off = to - at; wt.X = Math.Max(-18, Math.Min(18, off * 30)); words.Opacity = Math.Max(0, 1 - Math.Abs(off) * 1.3) * Math.Max(0, Math.Min(1, open));
    }

    internal static Desktops.Card Try(int from, int to, int n)
    {
        var pics = new ImageSource[n]; string dir = System.IO.Path.Combine(Wallpaper.Root, "thumbs"); var files = System.IO.Directory.Exists(dir) ? System.IO.Directory.GetFiles(dir, "bg-*.jpg").Concat(System.IO.Directory.GetFiles(dir, "*.jpg")).ToArray() : new string[0]; for (int i = 0; i < Math.Min(n - 1, files.Length); i++) pics[i] = Set.Load(files[i * 5 % files.Length], 120);
        return new Desktops.Card { From = from, To = to, Name = to == 2 ? "Work" : null, Pictures = pics };
    }
    // eight moments of a switch from the first to the third, one below the other in two columns, for --render
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (double t in new[] { 0, .06, .12, .2, .28, .38, .55, 1, 1.05, 1.1 })
        {
            var d = new DeskCards { Visibility = Visibility.Visible }; d.Go(Try(0, 2, 4), true); d.run.Stop(); if (!SystemParameters.ClientAreaAnimation) { d.at = 0; d.open = .3; } for (double x = 0; x < t; x += .01) { if (x >= 1) d.want = 0; d.Step(.01); }
            all.Children.Add(new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(0, 0, 27, 27), Margin = new Thickness(6), Width = d.Wide, Height = Tall, Child = d });
        }
        return new Window { Content = all };
    }
}

partial class Notch
{
    readonly DeskCards desks = new DeskCards(); bool deskOn;
    void HearDesktops() { osd.Children.Add(desks); Desktops.Moved += ShowDesks; Closed += (s, e) => Desktops.Moved -= ShowDesks; }
    void ShowDesks(Desktops.Card c)
    {
        if (expanded || !Settings.Enabled) return; bool fresh = !deskOn || DateTime.Now >= osdUntil; NoAct(); deskOn = true; ballsOn = false; osdUntil = DateTime.Now.AddMilliseconds(1700); desks.Go(c, fresh); Recolor(desks, fg, fg2, fgA, tileB); Layout();
    }
    internal static void DeskPicture(string dir, Action<Window, double, string> snap)
    {
        foreach (var s in new[] { "classic", "horizon" })
        {
            Force = s; var n = new Notch(); n.ShowDesks(DeskCards.Try(0, 1, 4)); if (n.springing) { CompositionTarget.Rendering -= n.Spring; n.springing = false; } n.desks.Settle();
            n.pill.BeginAnimation(WidthProperty, null); n.pill.BeginAnimation(HeightProperty, null); n.pill.Width = n.goalW; n.pill.Height = n.goalH; foreach (var e in new UIElement[] { n.collapsed, n.open, n.osd, n.note, n.strip, n.expandedMedia, n.expandedIdle }) { e.BeginAnimation(OpacityProperty, null); e.Opacity = e == n.osd ? 1 : 0; }
            ((Grid)n.Content).Height = 80; snap(n, 640, System.IO.Path.Combine(dir, "desktops-" + s + ".png")); n.clock.Stop(); n.Close();
        }
        Force = null;
    }
    // the small pill shows either its usual line or the desktops
    void DeskOrLine(bool shown)
    {
        bool on = deskOn && !dragOver, roll = ballsOn && !dragOver; Show(desks, on); Show(balls, roll); Show(osd.Children[0], !on && !roll && live == null); if (!shown) { if (live != null) { live.Gather(); osdUntil = DateTime.MinValue; } desks.Gather(); balls.Gather(); }
    }
}
