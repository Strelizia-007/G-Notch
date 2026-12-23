using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using WF = System.Windows.Forms;

// Which monitor G-Notch lives on. Everything that needs "the screen" asks here: the notch, dock, panels, hot corners, pop-ups and the desktop page.
// The app is system DPI aware (app.manifest), so Windows speaks to it in one kind of pixel for all monitors and stretches our windows on a monitor of
// another scale: K is one number for the whole desktop. Only the mouse hook and window frames from DWM come in the monitors' real pixels: Ours() turns them round.
static class Scr
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public ushort Spec, Driver, Size, Extra; public uint Fields; public int X, Y; public uint Orientation, FixedOutput; public short Color, Duplex, YRes, TT, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public ushort LogPixels; public uint Bits, Width, Height, Flags, Hz, A, B, C, D, E, F, G, H;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public uint State; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint n, ref DISPLAY d, uint flags);

    public class Mon { public string Id = "", Name = ""; public Rectangle Px; public bool Main; public WF.Screen Is; }
    class State { public Mon Home; public Rectangle[] Real, Seen; public bool Mixed; }
    static volatile State now; static string wanted = ""; static DispatcherTimer settle;
    static State S { get { return now ?? (now = Look()); } }

    public const string Key = "screen.on";   // empty: the main screen, whichever that is
    public static event Action<bool> Moved;   // true: on to another monitor; false: the monitors changed, and what is placed may have to be placed again

    public static Rectangle Px { get { return S.Home.Px; } }
    public static Rectangle Area { get { return S.Home.Is.WorkingArea; } }   // without Windows' taskbar
    static double k; public static double K { get { if (k == 0) using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96; return k; } }   // pixels per WPF unit
    public static double L { get { return Px.Left / K; } } public static double T { get { return Px.Top / K; } } public static double R { get { return Px.Right / K; } } public static double B { get { return Px.Bottom / K; } }
    public static double W { get { return Px.Width / K; } } public static double H { get { return Px.Height / K; } } public static double Mid { get { return L + W / 2; } }
    public static bool Mixed { get { return S.Mixed; } }

    public static void Start()
    {
        wanted = Settings.Get(Key, ""); now = Look(); settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; settle.Tick += (s, e) => { settle.Stop(); Again(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => App.UI.BeginInvoke(new Action(() => { settle.Stop(); settle.Start(); }));   // several come in a row when a monitor is plugged in, and Windows moves windows about meanwhile
        Settings.Changed += () => { string w = Settings.Get(Key, ""); if (w == wanted) return; wanted = w; Again(); };
    }
    static void Again()
    {
        var was = now; State next; try { next = Look(); } catch (Exception e) { App.Log("screens: " + e.Message); return; }   // between two arrangements there can be a moment without any
        now = next; bool far = was == null || was.Home.Is.DeviceName != next.Home.Is.DeviceName;
        if (App.Tracing) App.Log("screen: " + (next.Home.Main ? "main " : "") + next.Home.Px + (next.Mixed ? ", mixed scales" : "")); if (Moved != null) Moved(far);
    }

    static State Look()
    {
        var all = WF.Screen.AllScreens; var st = new State { Real = all.Select(Real).ToArray(), Seen = all.Select(s => s.Bounds).ToArray() }; st.Mixed = !st.Real.SequenceEqual(st.Seen);
        string want = Settings.Get(Key, ""); int main = Math.Max(0, Array.FindIndex(all, s => s.Primary)), at = want.Length == 0 ? main : Pick(want, all.Select(s => Id(s.DeviceName)).ToArray(), main);
        st.Home = new Mon { Px = all[at].Bounds, Main = all[at].Primary, Is = all[at] }; return st;
    }
    static Rectangle Real(WF.Screen s) { var m = new DEVMODE { Size = (ushort)Marshal.SizeOf(typeof(DEVMODE)) }; return EnumDisplaySettings(s.DeviceName, -1, ref m) && m.Width > 0 ? new Rectangle(m.X, m.Y, (int)m.Width, (int)m.Height) : s.Bounds; }
    static string Id(string device) { var d = new DISPLAY { Size = Marshal.SizeOf(typeof(DISPLAY)) }; return EnumDisplayDevices(device, 0, ref d, 1) && !string.IsNullOrEmpty(d.Id) ? d.Id : device; }   // names the monitor and its socket; \\.\DISPLAY2 changes hands
    public static List<Mon> All()
    {
        return WF.Screen.AllScreens.Select((s, i) => { string id = Id(s.DeviceName); return new Mon { Id = id, Name = NameOf(id) ?? "Screen " + (i + 1), Px = s.Bounds, Main = s.Primary, Is = s }; }).ToList();
    }
    static string NameOf(string id)
    {
        var p = id.Split('#'); if (p.Length < 3) return null;
        try { using (var r = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + p[1] + "\\" + p[2] + @"\Device Parameters")) return r == null ? null : EdidName(r.GetValue("EDID") as byte[]); } catch (Exception) { return null; }
    }
    // the screen most of a window is on
    public static Rectangle Around(IntPtr w) { return WF.Screen.FromHandle(w).Bounds; }

    // ---- the numbers ----
    // the wanted monitor; the same model in another socket, if there is just one; the main one
    internal static int Pick(string want, string[] ids, int main)
    {
        int i = want.Length == 0 ? -1 : Array.FindIndex(ids, x => string.Equals(x, want, StringComparison.OrdinalIgnoreCase)); if (i >= 0) return i;
        Func<string, string> model = x => { var p = x.Split('#'); return p.Length > 1 ? p[1].ToUpperInvariant() : ""; }; string m = model(want); if (m.Length == 0 || ids.Count(x => model(x) == m) != 1) return main; return Array.FindIndex(ids, x => model(x) == m);
    }
    // a point in real pixels, on the desktop as Windows shows it to us. Just outside every monitor (the hook hears that) the nearest one counts
    internal static System.Drawing.Point Map(int x, int y, Rectangle[] real, Rectangle[] seen)
    {
        int best = 0; long near = long.MaxValue; for (int i = 0; i < real.Length; i++) { var q = real[i]; long dx = Math.Max(Math.Max(q.Left - x, 0), x - (q.Right - 1)), dy = Math.Max(Math.Max(q.Top - y, 0), y - (q.Bottom - 1)), d = dx * dx + dy * dy; if (d < near) { near = d; best = i; } }
        var a = real[best]; var b = seen[best]; return new System.Drawing.Point(b.X + (int)Math.Floor((x - a.X) * (double)b.Width / a.Width), b.Y + (int)Math.Floor((y - a.Y) * (double)b.Height / a.Height));
    }
    public static System.Drawing.Point Ours(int x, int y) { var s = S; return s.Mixed ? Map(x, y, s.Real, s.Seen) : new System.Drawing.Point(x, y); }
    public static Native.RECT Ours(Native.RECT r) { var s = S; return s.Mixed ? Map(r, s.Real, s.Seen) : r; }
    // a window's frame: all of it in the measure of the monitor its middle is on
    internal static Native.RECT Map(Native.RECT r, Rectangle[] real, Rectangle[] seen)
    {
        int cx = (r.Left + r.Right) / 2, cy = (r.Top + r.Bottom) / 2, n = Array.FindIndex(real, q => q.Contains(cx, cy)); if (n < 0) return r; var a = real[n]; var b = seen[n];
        Func<int, int> x = v => b.X + (int)Math.Round((v - a.X) * (double)b.Width / a.Width), y = v => b.Y + (int)Math.Round((v - a.Y) * (double)b.Height / a.Height); return new Native.RECT { Left = x(r.Left), Top = y(r.Top), Right = x(r.Right), Bottom = y(r.Bottom) };
    }
    // the monitors in a small picture, as they stand, in the middle of the room there is
    internal static Rect[] Small(Rectangle[] px, Size room, double gap)
    {
        if (px.Length == 0) return new Rect[0]; var all = px.Aggregate(Rectangle.Union); double f = Math.Min(room.Width / all.Width, room.Height / all.Height), ox = (room.Width - all.Width * f) / 2, oy = (room.Height - all.Height * f) / 2;
        return px.Select(p => new Rect(ox + (p.X - all.X) * f + gap / 2, oy + (p.Y - all.Y) * f + gap / 2, Math.Max(1, p.Width * f - gap), Math.Max(1, p.Height * f - gap))).ToArray();
    }
    // the monitor's own name out of what it tells the PC about itself, or null
    internal static string EdidName(byte[] e)
    {
        if (e == null || e.Length < 126) return null;
        for (int i = 54; i <= 108; i += 18) if (e[i] == 0 && e[i + 1] == 0 && e[i + 2] == 0 && e[i + 3] == 0xFC) { string s = new string(Encoding.ASCII.GetString(e, i + 5, 13).TakeWhile(c => c != '\n' && c != '\0').ToArray()).Trim(); return s.Length > 0 && s.All(c => c >= ' ' && c < 127) ? s : null; }
        return null;
    }

    internal static void Test(Action<string, bool> check)
    {
        Func<int, int, int, int, Rectangle> box = (x, y, w, h) => new Rectangle(x, y, w, h);
        check("screens: one unit for WPF and for us", Math.Abs(K - WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth) < .001);
        check("screens: with nothing chosen it is the main one", wanted.Length > 0 || Px == WF.Screen.PrimaryScreen.Bounds && Area == WF.Screen.PrimaryScreen.WorkingArea);
        const string A = @"\\?\DISPLAY#DELA0B1#5&2c0&0&UID4352#{e6f0}", A2 = @"\\?\DISPLAY#DELA0B1#5&2c0&0&UID4353#{e6f0}", C = @"\\?\DISPLAY#AUO21ED#4&1&0&UID8388688#{e6f0}";
        check("screens: the chosen one, gone: the main one, back: the chosen one", Pick(A, new[] { C, A }, 0) == 1 && Pick(A, new[] { C }, 0) == 0 && Pick(A.ToLowerInvariant(), new[] { A, C }, 1) == 0 && Pick("", new[] { C, A }, 1) == 1);
        check("screens: the same monitor in another socket is found, two alike are not guessed", Pick(A, new[] { C, A2 }, 0) == 1 && Pick(A, new[] { C, A2, A2 + "x" }, 0) == 0 && Pick("rubbish", new[] { "", "" }, 1) == 1);
        // main 1920x1080 at 125% (what the app counts in), a 4K at 150% on the left, a 1280x1024 at 100% above. Windows shows the others in the main one's measure
        Rectangle[] real = { box(0, 0, 1920, 1080), box(-3840, -200, 3840, 2160), box(300, -1024, 1280, 1024) }, seen = { box(0, 0, 1920, 1080), box(-3840, -200, 3200, 1800), box(300, -1024, 1600, 1280) };
        Func<int, int, string> to = (x, y) => { var p = Map(x, y, real, seen); return p.X + "," + p.Y; };
        check("screens: the cursor in real pixels, 100, 125 and 150 percent", to(100, 50) == "100,50" && to(0, 0) == "0,0" && to(1919, 1079) == "1919,1079" && to(-3840, -200) == "-3840,-200" && to(-1920, 880) == "-2240,700" && to(300, -1024) == "300,-1024" && to(940, -512) == "1100,-384");
        check("screens: every corner stays on its own monitor", Enumerable.Range(0, 3).All(i => { var r = real[i]; return new[] { new[] { r.Left, r.Top }, new[] { r.Right - 1, r.Top }, new[] { r.Left, r.Bottom - 1 }, new[] { r.Right - 1, r.Bottom - 1 } }.All(q => seen[i].Contains(Map(q[0], q[1], real, seen))); }));
        check("screens: just past an edge still counts as that monitor", to(1920, 500) == "1920,500" && to(500, 1081) == "500,1081" && to(-3841, 0) == "-3841,-34");
        var w1 = Map(new Native.RECT { Left = -2880, Top = 340, Right = -960, Bottom = 1420 }, real, seen);
        check("screens: a window's frame in the monitor's own measure", w1.Left == -3040 && w1.Top == 250 && w1.Right == -1440 && w1.Bottom == 1150 && Map(new Native.RECT { Left = 9000, Top = 9000, Right = 9010, Bottom = 9010 }, real, seen).Left == 9000);
        foreach (var layout in new[] { new[] { box(0, 0, 1920, 1080) }, new[] { box(0, 0, 1920, 1080), box(-1920, 0, 1920, 1080) }, new[] { box(0, 0, 1536, 864), box(-200, -1440, 2560, 1440) }, new[] { box(0, 0, 1920, 1080), box(1920, -420, 1080, 1920), box(-2560, 120, 2560, 1440) }, seen.Take(2).ToArray() })
        {
            var s = Small(layout, new Size(420, 190), 8); var room = new Rect(-.01, -.01, 420.02, 190.02);
            bool ok = s.All(room.Contains) && s.All(a => s.Count(b => a.IntersectsWith(b)) == 1); for (int i = 0; i < s.Length; i++) for (int j = 0; j < s.Length; j++) ok &= Math.Sign(layout[i].X - layout[j].X) == Math.Sign(Math.Round(s[i].X - s[j].X, 6)) && Math.Sign(layout[i].Y - layout[j].Y) == Math.Sign(Math.Round(s[i].Y - s[j].Y, 6));
            check("screens: the small picture keeps the arrangement of " + layout.Length + " from " + layout.Min(r => r.X) + "," + layout.Min(r => r.Y), ok);
        }
        check("screens: hot corners on a monitor left of the main one", Corners.Which(-1920, 0, box(-1920, 0, 1920, 1080)) == 0 && Corners.Which(-1, 1079, box(-1920, 0, 1920, 1080)) == 3 && Corners.Which(0, 0, box(-1920, 0, 1920, 1080)) != 0);
        var edid = new byte[128]; edid[54 + 18 + 3] = 0xFC; Encoding.ASCII.GetBytes("DELL U2720Q\n ").CopyTo(edid, 54 + 18 + 5); check("screens: a monitor's own name", EdidName(edid) == "DELL U2720Q" && EdidName(new byte[128]) == null && EdidName(null) == null);
    }
}

// Moving house: up into the edge of the one screen, and out of the edge of the other.
partial class Notch
{
    readonly TranslateTransform house = new TranslateTransform(); readonly ScaleTransform stretch = new ScaleTransform(1, 1);
    void HearScreens() { ((FrameworkElement)Content).RenderTransform = new TransformGroup { Children = { stretch, house } }; Action<bool> to = far => Rehome(far); Scr.Moved += to; Closed += (s, e) => Scr.Moved -= to; }
    internal void Rehome(bool far)
    {
        if (far && expanded) Expand(false); Action place = () => { Left = Scr.Mid - WinW / 2; Top = Scr.T + (Floats ? 8 : 0); }; if (!far || !Motions.Full || !IsVisible) { place(); return; }
        var up = new DoubleAnimation(-70, TimeSpan.FromMilliseconds(190)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseIn } };
        up.Completed += (s, e) => { place(); house.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-70, 0, TimeSpan.FromMilliseconds(260)) { BeginTime = TimeSpan.FromMilliseconds(120), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            stretch.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.72, 1, TimeSpan.FromMilliseconds(620)) { BeginTime = TimeSpan.FromMilliseconds(120), EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 4, EasingMode = EasingMode.EaseOut } });   // it hangs from the edge, so it stretches and never lets go of it
         };
        house.BeginAnimation(TranslateTransform.YProperty, up);
    }
}
partial class DockBar
{
    void HearScreens() { Action<bool> to = far => Rehome(far); Scr.Moved += to; Closed += (s, e) => Scr.Moved -= to; }
    internal void Rehome(bool far)
    {
        preview.Hide(); Action place = () => { Sizes(); Fit(); if (active) TaskbarAsync(true); }; if (!far || !Motions.Full || !IsVisible || tucked) { place(); return; }
        var down = new DoubleAnimation(Base + 14, TimeSpan.FromMilliseconds(190)) { EasingFunction = new BackEase { Amplitude = .3, EasingMode = EasingMode.EaseIn } };
        down.Completed += (s, e) => { place(); slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Base + 14, tucked ? Base + 14 : 0, TimeSpan.FromMilliseconds(480)) { BeginTime = TimeSpan.FromMilliseconds(170), EasingFunction = new BackEase { Amplitude = look == "horizon" || look == "nook" ? 0 : .4, EasingMode = EasingMode.EaseOut } }); };
        slide.BeginAnimation(TranslateTransform.YProperty, down);
    }
    // Windows can show a taskbar on every monitor: the one on the dock's monitor goes, the others stay
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    static IEnumerable<IntPtr> Others() { for (var h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_SecondaryTrayWnd", null); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) yield return h; }
    static bool Under(IntPtr bar) { return System.Windows.Forms.Screen.AllScreens.Length < 2 || Scr.Around(bar) == Scr.Px; }
    static void Second(bool hide) { foreach (var h in Others()) Native.ShowWindow(h, hide && Under(h) ? Native.SW_HIDE : Native.SW_SHOWNA); }
    static bool Wrong() { return Others().Any(h => Native.IsWindowVisible(h) && Under(h)); }
}

// The monitors as they stand on the desk. Click one: the little notch and dock let go of the old one and leap across.
class ScreenMap : Canvas
{
    const double High = 214, Gap = 10; static T Ice<T>(T f) where T : Freezable { f.Freeze(); return f; }
    readonly List<Scr.Mon> all; readonly List<Border> tiles = new List<Border>(), rings = new List<Border>(); Rect[] at = new Rect[0]; int home; readonly SpringRun run; double air = 1;
    readonly Border pill = new Border { Background = UI.Black, IsHitTestVisible = false, BorderBrush = UI.B(0x48FFFFFF), BorderThickness = new Thickness(.8) }, bar = new Border { IsHitTestVisible = false, BorderThickness = new Thickness(1), BorderBrush = UI.B(0x66FFFFFF), CornerRadius = new CornerRadius(4) };
    KeyCaps.Spring px = new KeyCaps.Spring(0, 210, 21), py = new KeyCaps.Spring(0, 210, 21), pw = new KeyCaps.Spring(0, 330, 18), bx = new KeyCaps.Spring(0, 170, 19), by = new KeyCaps.Spring(0, 170, 19), bw = new KeyCaps.Spring(0, 260, 17);

    public static void Card(StackPanel page)
    {
        if (WF.Screen.AllScreens.Length < 2) return; page.Children.Add(Set.Head("Screen")); var c = Set.Card(page);
        Set.Row(c, "Where G-Notch lives", "Click a screen: the notch, dock, panels and hot corners move there. When it is unplugged they wait on the main one.", null);
        c.Children.Add(new ScreenMap(Scr.All(), Scr.Px) { Margin = new Thickness(16, 2, 16, 18) });
    }
    public ScreenMap(List<Scr.Mon> all, Rectangle now)
    {
        this.all = all; Height = High; home = Math.Max(0, all.FindIndex(m => m.Px == now)); run = new SpringRun(Step); Unloaded += (s, e) => run.Stop();
        for (int i = 0; i < all.Count; i++)
        {
            int n = i; var m = all[i]; var name = UI.Text(m.Name, 12.5, Brushes.White, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis; name.HorizontalAlignment = HorizontalAlignment.Center; var says = UI.Text(m.Main ? "Main screen" : m.Px.Width + " \u00D7 " + m.Px.Height, 10.5, UI.B(0xCCFFFFFF), FontWeights.Normal); says.HorizontalAlignment = HorizontalAlignment.Center;
            var shine = new Border { CornerRadius = new CornerRadius(10), IsHitTestVisible = false, Background = Ice(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x4A, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x10, 255, 255, 255), .42), new GradientStop(Color.FromArgb(0, 255, 255, 255), .43) }, 62)) };
            var ring = new Border { CornerRadius = new CornerRadius(12), BorderBrush = Skin.Pick, BorderThickness = new Thickness(2), Margin = new Thickness(-3), IsHitTestVisible = false, Opacity = i == home ? 1 : 0 }; rings.Add(ring);
            var t = new Tap { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), BorderBrush = Ice(new LinearGradientBrush(Color.FromArgb(0x90, 255, 255, 255), Color.FromArgb(0x20, 255, 255, 255), 90)), Background = Set.Screen().Background, Cursor = System.Windows.Input.Cursors.Hand,
                Child = new Grid { Children = { shine, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), Children = { name, says } }, ring } } };
            System.Windows.Automation.AutomationProperties.SetName(t, m.Name + (m.Main ? ", main screen" : "")); var grow = new ScaleTransform(1, 1); t.RenderTransform = grow; t.RenderTransformOrigin = new Point(.5, .5);
            Action<double> size = to => { if (!Motions.Full) return; var an = new DoubleAnimation(to, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut } }; grow.BeginAnimation(ScaleTransform.ScaleXProperty, an); grow.BeginAnimation(ScaleTransform.ScaleYProperty, an); };
            t.MouseEnter += (s, e) => size(1.025); t.MouseLeave += (s, e) => size(1); t.GotKeyboardFocus += (s, e) => size(1.025); t.LostKeyboardFocus += (s, e) => size(1);
            t.MouseLeftButtonUp += (s, e) => { e.Handled = true; Choose(n); }; t.Hands.Press = () => Choose(n); t.Hands.On = () => home == n; t.Hands.Give(t, 10, Skin.Pick);
            tiles.Add(t); Children.Add(t);
        }
        bar.Background = Ice(new LinearGradientBrush(Color.FromArgb(0xC8, 255, 255, 255), Color.FromArgb(0x70, 255, 255, 255), 90)); Children.Add(bar); Children.Add(pill); SizeChanged += (s, e) => Lay(ActualWidth);
    }
    double laid; void Lay(double wide)
    {
        if (wide == laid) return; laid = wide;
        at = Scr.Small(all.Select(m => m.Px).ToArray(), new Size(Math.Max(60, wide - 12), High - 12), Gap); for (int i = 0; i < at.Length; i++) { at[i].Offset(6, 6); SetLeft(tiles[i], at[i].X); SetTop(tiles[i], at[i].Y); tiles[i].Width = at[i].Width; tiles[i].Height = at[i].Height; }
        Aim(); px.Land(); py.Land(); pw.Land(); bx.Land(); by.Land(); bw.Land(); Pose();
    }
    void Aim() { if (at.Length == 0) return; var r = at[home]; px.To = bx.To = r.X + r.Width / 2; py.To = r.Y + 1; pw.To = Math.Min(44, r.Width * .3); by.To = r.Bottom - 5; bw.To = Math.Min(74, r.Width * .5); }
    void Choose(int n)
    {
        if (n == home) return; Leap(n); if (Motions.Full) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) }; t.Tick += (s, e) => { t.Stop(); Settings.Set(Scr.Key, all[n].Main ? "" : all[n].Id); }; t.Start(); } else Settings.Set(Scr.Key, all[n].Main ? "" : all[n].Id);
    }
    void Leap(int n) { for (int i = 0; i < rings.Count; i++) UI.Animate(rings[i], OpacityProperty, i == n ? 1 : 0, 220); home = n; air = 0; Aim(); pw.V = -160; bw.V = -260; run.Go(); }
    bool Step(double dt)
    {
        for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); air = Math.Min(1, air + d / .34); px.Step(d); py.Step(d); pw.Step(d); if (air > .16) { bx.Step(d); by.Step(d); } bw.Step(d); }   // the dock follows a moment later
        bool rest = air >= 1 && px.Rests && py.Rests && pw.Rests && bx.Rests && by.Rests && bw.Rests; if (rest) { px.Land(); py.Land(); pw.Land(); bx.Land(); by.Land(); bw.Land(); } Pose(); return !rest;
    }
    void Pose()
    {
        double hop = -Math.Sin(Math.PI * air) * 16, fast = Math.Min(1, Math.Abs(px.V) / 900), w = Math.Max(9, pw.Is) + fast * 12, h = 9 - fast * 2; pill.Width = w; pill.Height = h; pill.CornerRadius = air < 1 ? new CornerRadius(h / 2) : new CornerRadius(0, 0, 4.5, 4.5); SetLeft(pill, px.Is - w / 2); SetTop(pill, py.Is + hop);
        double f2 = Math.Min(1, Math.Abs(bx.V) / 900), w2 = Math.Max(12, bw.Is) + f2 * 14; bar.Width = w2; bar.Height = 8 - f2 * 2; SetLeft(bar, bx.Is - w2 / 2); SetTop(bar, by.Is - 6 + hop * .5);
    }

    // the leap from one monitor to the other, moment by moment, for --render
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Background = Skin.Back }; var desk = new List<Scr.Mon> { new Scr.Mon { Name = "Built-in", Main = true, Px = new Rectangle(0, 0, 1920, 1080) }, new Scr.Mon { Name = "DELL U2720Q", Px = new Rectangle(1920, -500, 2560, 1440) }, new Scr.Mon { Name = "Upright", Px = new Rectangle(-1080, -400, 1080, 1920) } };
        foreach (double t in new[] { 0, .05, .11, .17, .24, .32, .45, 1.6 }) { var m = new ScreenMap(desk, desk[0].Px) { Width = 330 }; m.Lay(330); if (t > 0) { m.home = 1; m.air = 0; m.Aim(); m.pw.V = -160; m.bw.V = -260; m.rings[0].Opacity = 1 - Math.Min(1, t * 5); m.rings[1].Opacity = Math.Min(1, t * 5); for (double x = 0; x < t; x += .01) m.Step(.01); } all.Children.Add(m); }
        return new Window { Content = all };
    }
}
