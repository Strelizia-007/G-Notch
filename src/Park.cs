using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using D = System.Drawing;

// Park a window in the notch: it leaves the dock, the taskbar and Alt+Tab, and a small picture of it waits in the notch. One click brings it back.
// A parked window is only hidden, so Windows keeps its place, its size and whether it was maximized. Which ones are hidden is on the disk before they are,
// so a crash can't lose one: the next start shows them again.
static class Park
{
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint how); [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h); [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint how); [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int kind, out uint x, out uint y);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT v, int size);

    public class Kept { public IntPtr H; public uint Pid; public long Born; public string Class = "", Exe; public BitmapSource Big, Face; public bool Hidden, Leaving, Max /* it was maximized, and Windows made it small while it was dragged here */; public DateTime At; public string Title { get { var s = new StringBuilder(200); Native.GetWindowText(H, s, 200); return s.ToString(); } } }
    static List<Kept> all = new List<Kept>(); internal static List<Kept> Pretend; static readonly string File_ = Path.Combine(Settings.DataDir, "parked.txt"); const int Most = 6;
    public static event Action<bool> Changed;   // true: one just slipped in
    static void Tell(bool came) { if (Changed != null) Changed(came); }

    public static bool On { get { return Settings.Bool("park.on", true) && Settings.Enabled; } }
    public static List<Kept> Now { get { return Pretend ?? all.Where(k => !k.Leaving).ToList(); } }
    static bool on = true;
    static bool read;   // what the last run left has been looked at. Until then nothing is parked: the list on the disk would be written over
    static void Return(Kept k) { ShowWindowAsync(k.H, k.Max ? 3 : Native.SW_SHOWNA); }
    // Windows does not move hidden windows when a monitor goes: one that would come back where no screen is, comes to G-Notch's
    internal static bool Lost(Native.RECT r, IEnumerable<D.Rectangle> screens) { var at = D.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom); return !screens.Any(s => { var i = D.Rectangle.Intersect(s, at); return i.Width >= 40 && i.Height >= 20; }); }
    static void Land(IntPtr h)
    {
        Native.RECT r; if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.IsZoomed(h) || !Native.GetWindowRect(h, out r) || !Lost(r, System.Windows.Forms.Screen.AllScreens.Select(s => s.WorkingArea))) return;
        var a = App.Free; int w = Math.Min(r.Right - r.Left, a.Width), hi = Math.Min(r.Bottom - r.Top, a.Height); SetWindowPos(h, IntPtr.Zero, a.Left + (a.Width - w) / 2, a.Top + (a.Height - hi) / 2, w, hi, 0x4 | 0x10 | 0x4000);
    }
    static void Later(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }
    static void Last() { read = Found(File_) >= 0; if (!read) Later(5000, Last); }   // the file can be held by a virus scanner for a moment
    public static void Start() { Last(); on = On; Settings.Changed += () => { if (on == On) return; on = On; if (!on) AllBack(false); }; }

    // ---- on the disk ----
    internal static string Line(Kept k) { return string.Join("\t", k.H.ToInt64(), k.Pid, k.Born, k.Class) + (k.Max ? "\tmax" : ""); }
    internal static Kept Read(string line)
    {
        var p = line.Split('\t'); long h, born; uint pid; if (p.Length != 4 && !(p.Length == 5 && p[4] == "max") || !long.TryParse(p[0], out h) || h == 0 || !uint.TryParse(p[1], out pid) || !long.TryParse(p[2], out born) || p[3].Length == 0) return null;
        return new Kept { H = new IntPtr(h), Pid = pid, Born = born, Class = p[3], Max = p.Length == 5 };
    }
    static void Save(string file, List<Kept> what)
    {
        if (what.Count == 0) { File.Delete(file); return; } string t = file + ".new"; var b = Encoding.UTF8.GetBytes(string.Join("\n", what.Select(Line)));
        using (var f = new FileStream(t, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { f.Write(b, 0, b.Length); f.Flush(true); } if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file);
    }
    static void Save() { try { Save(File_, all); } catch (Exception e) { App.Log("park: " + e.Message); } }
    // numbers of windows and programs are used again: it has to be the same window of the same run of the same program
    static bool Same(Kept k) { uint pid; if (!IsWindow(k.H)) return false; Native.GetWindowThreadProcessId(k.H, out pid); return pid == k.Pid && ClassOf(k.H) == k.Class && Born(pid) == k.Born; }
    // what an earlier run left hidden
    internal static int Found(string file)
    {
        try
        {
            if (!File.Exists(file)) return 0; int n = 0; foreach (var k in File.ReadAllLines(file).Select(Read)) if (k != null && Same(k) && !Native.IsWindowVisible(k.H)) { var one = k; Return(one); Later(1500, () => Land(one.H)); n++; }
            File.Delete(file); if (n > 0) App.Log("park: " + n + " brought back from the last run"); return n;
        }
        catch (Exception e) { App.Log("park: " + e.Message); return -1; }
    }
    static string ClassOf(IntPtr h) { var s = new StringBuilder(256); Native.GetClassName(h, s, 256); return s.ToString().Replace('\t', ' '); }
    static long Born(uint pid) { try { using (var p = Process.GetProcessById((int)pid)) return p.StartTime.ToUniversalTime().Ticks; } catch (Exception) { return 0; } }

    // ---- may it? ----
    internal static string Why(IntPtr h)
    {
        uint pid; if (!IsWindow(h) || !Native.IsWindowVisible(h)) return "That window is gone"; Native.GetWindowThreadProcessId(h, out pid); string c = ClassOf(h);
        if (pid == (uint)Process.GetCurrentProcess().Id) return "G-Notch's own windows stay"; if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return "That can't be parked";
        if (c == "ApplicationFrameWindow") return "Store apps can't be parked";   // Windows puts them to sleep while hidden, and not all wake up as they were
        if (AltDrag.Above(pid) || Born(pid) == 0) return "It runs as administrator"; if (!IsWindowEnabled(h)) return "Close its open box first"; if (IsHungAppWindow(h)) return "That app doesn't answer now";
        Native.RECT r; if (Native.GetWindowRect(h, out r) && !Native.IsZoomed(h) && !Native.IsIconic(h)) { var s = Scr.Around(h); if (AltDrag.Covers(r, new Native.RECT { Left = s.Left, Top = s.Top, Right = s.Right, Bottom = s.Bottom })) return "Full-screen apps can't be parked"; }
        return Now.Count >= Most ? "The notch is full" : null;
    }
    public static bool Can(IntPtr h) { return On && Why(h) == null; }
    public static void Offer(PopMenu m, IntPtr h) { m.Item("\uE8A7", "Mini window", () => Tiny.Of(h));  if (Can(h)) m.Item("\uE73F", "Park in the notch", () => In(h)); }

    // ---- in ----
    // place: where it belongs, if it was dragged away from there to get here
    static bool busy;
    public static async void In(IntPtr h, Native.RECT? place = null, bool max = false)
    {
        try { if (!On || busy || all.Any(x => x.H == h)) return; if (!read) { Osd.Show("\uE7BA", "Couldn't park it", -1); return; } busy = true; await In_(h, place, max); } catch (Exception e) { App.Log("park: " + e.Message); } finally { busy = false; }
    }
    static async Task In_(IntPtr h, Native.RECT? place, bool max)
    {
        string why = Why(h); if (why != null) { Osd.Show("\uE7BA", why, -1); return; } bool small = Native.IsIconic(h);
        var k = new Kept { H = h, Class = ClassOf(h), At = DateTime.Now, Max = max }; Native.GetWindowThreadProcessId(h, out k.Pid); k.Born = Born(k.Pid); DockBar.OpenWindows().TryGetValue(h, out k.Exe);
        BitmapSource full = null; if (!small && !Private.Hidden(h)) { var shot = Task.Run(() => Shot(h)); if (await Task.WhenAny(shot, Task.Delay(900)) != shot) { Osd.Show("\uE7BA", "That app doesn't answer now", -1); return; } full = shot.Result; }
        if (!On) return; if (full != null) { k.Big = Smaller(full, 960); k.Face = Smaller(full, 320); }
        try { Save(File_, all.Concat(new[] { k }).ToList()); } catch (Exception e) { App.Log("park: " + e.Message); Osd.Show("\uE7BA", "Couldn't park it", -1); return; }   // not written down, not hidden
        Action hide = () =>
        {
            if (k.Leaving || !all.Contains(k)) return;   // called back while the show was being prepared: hidden now, nobody would remember it
            ShowWindowAsync(h, Native.SW_HIDE); if (place != null && !max) { var p = place.Value; SetWindowPos(h, IntPtr.Zero, p.Left, p.Top, p.Right - p.Left, p.Bottom - p.Top, 0x4 | 0x10 | 0x4000); }
        };
        Action seen = () => { Tell(true); if (App.Tracing) App.Log("park: in, " + Path.GetFileName(k.Exe ?? "") + ", picture " + (full != null)); };
        k.At = DateTime.Now; all.Add(k); Native.RECT from; DwmGetWindowAttribute(h, 9, out from, 16); from = Scr.Ours(from); Tell(false);   // the notch makes room while the window is on its way
        if (full == null || !Motions.Full || from.Right <= from.Left) { hide(); seen(); return; }
        var sheet = Sheet(full); bool drawn = await Drawn(sheet); if (!Native.IsWindowVisible(h)) { sheet.Close(); Look(); return; }   // it closed meanwhile
        if (!drawn || !Zoom.Fold(sheet, h, t => Slices(Px(from), Slot(), Going(t).X, Going(t).Y, Scr.K, Cut), InTime, hide, () => { sheet.Close(); seen(); }, false)) { sheet.Close(); hide(); seen(); }
    }
    static async Task<bool> Drawn(Window s) { var ready = new TaskCompletionSource<bool>(); s.ContentRendered += (o, e) => ready.TrySetResult(true); s.Show(); if (await Task.WhenAny(ready.Task, Task.Delay(800)) != ready.Task) return false; await Task.Delay(20); return true; }
    // ---- out ----
    public static async void Out(Kept k, bool show = true)
    {
        if (k.Leaving || !all.Contains(k)) return; k.Leaving = true; k.At = DateTime.Now; var slot = Slot(); Tell(false);
        Action bring = () => { Return(k); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; int n = 0; t.Tick += (s, e) => { if (!Native.IsWindowVisible(k.H) && ++n < 50) return; t.Stop(); Look(); if (Native.IsWindowVisible(k.H) && show) DockBar.Bring(k.H); }; t.Start(); };
        Native.RECT to; if (!show || k.Big == null || !Motions.Full || !Native.GetWindowRect(k.H, out to) || Native.IsIconic(k.H)) { bring(); return; }
        if (k.Max) { var f = System.Windows.Forms.Screen.FromHandle(k.H).WorkingArea; to = new Native.RECT { Left = f.Left, Top = f.Top, Right = f.Right, Bottom = f.Bottom }; } else if (!Native.IsZoomed(k.H)) { to.Left += 7; to.Right -= 7; to.Bottom -= 7; } else { var a = Scr.Around(k.H); to.Left = Math.Max(to.Left, a.Left); to.Top = Math.Max(to.Top, a.Top); to.Right = Math.Min(to.Right, a.Right); to.Bottom = Math.Min(to.Bottom, a.Bottom); }   // its invisible edge: Windows only tells it exactly for a window you can see
        Window sheet = null; try { sheet = Sheet(k.Big); if (await Drawn(sheet) && Zoom.Fold(sheet, k.H, t => Slices(Px(to), slot, Coming(t).X, Coming(t).Y, Scr.K, Cut), OutTime, null, bring, true)) return; sheet.Close(); } catch (Exception e) { App.Log("park: " + e.Message); } bring();   // whatever goes wrong with the show, the window comes
    }
    public static bool OutOf(string exe) { var k = exe == null ? null : all.LastOrDefault(x => !x.Leaving && string.Equals(x.Exe, exe, StringComparison.OrdinalIgnoreCase)); if (k == null) return false; Out(k); return true; }
    // all of them at once, without a show. leaving: G-Notch closes, so wait a moment to be sure
    public static void AllBack(bool leaving)
    {
        foreach (var k in all) { k.Leaving = true; k.At = DateTime.Now; Return(k); } if (all.Count > 0) Tell(false);
        if (leaving && all.Count > 0) { System.Threading.SpinWait.SpinUntil(() => all.All(k => !IsWindow(k.H) || Native.IsWindowVisible(k.H)), 800); Look(); }   // one that did not come stays written down for the next start
    }
    // once a second, only while something is parked: did it close, did its app show it again, did it come out?
    public static void Look()
    {
        if (all.Count == 0) return; int n = all.Count; bool back = false;
        foreach (var k in all.ToList())
        {
            bool sees = Native.IsWindowVisible(k.H); if (!sees) k.Hidden = true; double s = (DateTime.Now - k.At).TotalSeconds;
            if (!IsWindow(k.H) || sees && (k.Hidden || k.Leaving || s > 4)) { all.Remove(k); if (sees && !k.Hidden && !k.Leaving) { Return(k); Osd.Show("\uE7BA", "That app can't be parked", -1); } if (sees) Land(k.H); }   // the order to hide may still be waiting for a busy app: the order to show stands behind it
            else if (k.Leaving && s > 5) { k.Leaving = false; back = true; Osd.Show("\uE7BA", "That app doesn't answer now", -1); }
        }
        if (all.Count != n) Save(); if (all.Count != n || back) Tell(false);
    }

    // ---- its picture ----
    static BitmapSource Shot(IntPtr h)
    {
        var before = AltDrag.SetThreadDpiAwarenessContext(AltDrag.RealPixels);   // the window's own pixels, on whatever monitor it is
        try
        {
            Native.RECT r, f; if (!Native.GetWindowRect(h, out r) || r.Right - r.Left < 8 || r.Bottom - r.Top < 8) return null; if (DwmGetWindowAttribute(h, 9, out f, 16) != 0) f = r;
            using (var b = new D.Bitmap(r.Right - r.Left, r.Bottom - r.Top, D.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = D.Graphics.FromImage(b)) { var dc = g.GetHdc(); bool ok; try { ok = PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } if (!ok) return null; }   // PW_RENDERFULLCONTENT
                // an app that knows nothing of scaling draws itself small and Windows enlarges it: so does this picture
                uint mx, my; double k = GetDpiForMonitor(MonitorFromWindow(h, 2), 0, out mx, out my) == 0 && mx > 0 ? (double)GetDpiForWindow(h) / mx : 1;
                if (k > .3 && k < .99) using (var small = b.Clone(new D.Rectangle(0, 0, Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k))), b.PixelFormat)) using (var g = D.Graphics.FromImage(b)) { g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = D.Drawing2D.PixelOffsetMode.Half; g.DrawImage(small, new D.Rectangle(0, 0, b.Width, b.Height)); }
                var cut = D.Rectangle.Intersect(new D.Rectangle(0, 0, b.Width, b.Height), D.Rectangle.FromLTRB(f.Left - r.Left, f.Top - r.Top, f.Right - r.Left, f.Bottom - r.Top)); if (Native.IsZoomed(h)) { var s = System.Windows.Forms.Screen.FromHandle(h).Bounds; if (!Scr.Mixed) cut.Intersect(new D.Rectangle(s.Left - r.Left, s.Top - r.Top, s.Width, s.Height)); } if (cut.Width < 8 || cut.Height < 8) return null;
                var d = b.LockBits(cut, D.Imaging.ImageLockMode.ReadOnly, b.PixelFormat); try { var p = BitmapSource.Create(cut.Width, cut.Height, 96, 96, PixelFormats.Bgr32, null, d.Scan0, d.Stride * cut.Height, d.Stride); p.Freeze(); return p; } finally { b.UnlockBits(d); }
            }
        }
        catch (Exception e) { App.Log("park picture: " + e.Message); return null; }
        finally { AltDrag.SetThreadDpiAwarenessContext(before); }
    }
    static BitmapSource Smaller(BitmapSource s, int wide)
    {
        double f = Math.Min(1, (double)wide / s.PixelWidth); if (f == 1) return s; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.Fant); int w = wide, h = Math.Max(1, (int)(s.PixelHeight * f));
        using (var c = v.RenderOpen()) c.DrawImage(s, new Rect(0, 0, w, h)); var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r;
    }
    // the picture as a card, in a window nobody sees: Windows shows live copies of it, bent and moved by the graphics card
    internal static IntPtr sheet; static Window Sheet(BitmapSource pic)
    {
        double k = Scr.K, w = pic.PixelWidth / k, h = pic.PixelHeight / k, r = 9 * Math.Max(1, w / 1000); var b = new ImageBrush(pic); b.Freeze(); var s = new Window { Title = "G-Notch parked", Width = w, Height = h, Left = -30000, Top = -30000, IsHitTestVisible = false }; UI.Overlay(s, true); s.SourceInitialized += (a, e) => sheet = new WindowInteropHelper(s).Handle;
        s.Content = new Border { Background = b, CornerRadius = new CornerRadius(r), BorderThickness = new Thickness(Math.Max(1, w / 900)), BorderBrush = UI.B(0x70FFFFFF) }; return s;
    }

    // ---- the fold: numbers only, in pixels ----
    internal const double InTime = .43, OutTime = .62; internal const int Cut = 32;
    static Rect Px(Native.RECT r) { return new Rect(r.Left, r.Top, Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top)); }
    internal static Func<Point> Where; static Point Slot() { var p = Where == null ? new Point(double.NaN, 0) : Where(); return double.IsNaN(p.X) ? new Point(Scr.Px.Left + Scr.Px.Width / 2, Scr.Px.Top + 34 * Scr.K) : p; }   // where the sleeve opens: its middle, at the lower edge of the notch
    // X: how much of a card it is, Y: how far that card is in the sleeve
    internal static Point Going(double t) { double p = Math.Min(1, t / .3), q = Math.Max(0, Math.Min(1, (t - .23) / .2)); return new Point(p * p * (3 - 2 * p), q * q); }
    internal static Point Coming(double t)
    {
        double q = Math.Max(0, 1 - t / .17), u = Math.Max(0, t - .11), w = 17, z = .76, d = w * Math.Sqrt(1 - z * z), s = 1 - Math.Exp(-z * w * u) * (Math.Cos(d * u) + z * w / d * Math.Sin(d * u)); return new Point(t >= OutTime ? 0 : 1 - s, q * q);   // a spring: a little past its size, and back
    }
    internal struct Slice { public double X, Y, W, H, From, To; }   // From, To: which part of the picture's height
    internal static Slice[] Slices(Rect win, Point slot, double p, double q, double k, int n)
    {
        slot.Y = Math.Round(slot.Y); double f = Math.Min(1, Math.Min(230 * k / win.Width, 150 * k / win.Height)), cw = win.Width * f, ch = win.Height * f, gap = 12 * k, lead = p < 0 || p > 1 ? p : Math.Pow(p, .82);   // sideways it is a little ahead, so it swings in on a curve
        double w = win.Width + (cw - win.Width) * p, h = win.Height + (ch - win.Height) * p, x = win.X + win.Width / 2 + (slot.X - win.X - win.Width / 2) * lead, y = win.Y + (slot.Y + gap - win.Y) * p - q * (ch + gap), tilt = .2 * Math.Sin(Math.PI * Math.Max(0, Math.Min(1, p))) + .34 * q; bool sleeve = q > 0;
        var all = new Slice[n]; for (int i = 0; i < n; i++)
        {
            double a = (double)i / n, b = (i + 1.0) / n, top = Math.Round(y + h * a), low = Math.Round(y + h * b), wide = w * (1 - tilt * (1 - (a + b) / 2)); if (sleeve && low <= slot.Y) { all[i] = new Slice(); continue; }   // in the sleeve already
            if (sleeve && top < slot.Y) { a += (slot.Y - top) / (low - top) * (b - a); top = slot.Y; } double left = Math.Round(x - wide / 2); all[i] = new Slice { X = left, Y = top, W = Math.Round(x + wide / 2) - left, H = low - top, From = a, To = b };
        }
        return all;
    }

    // ---- tests, with a real window of another program, far outside the screen ----
    internal static void Test(Action<string, bool> check, string dir)
    {
        var k = new Kept { H = new IntPtr(0x1234), Pid = 77, Born = 638000000000000001, Class = "Chrome_WidgetWin_1" }; var z = Read(Line(k));
        check("park: what is written down reads back, rubbish doesn't", z != null && z.H == k.H && z.Pid == 77 && z.Born == k.Born && z.Class == k.Class && new[] { "", "a\tb\tc\td", "0\t1\t1\tX", "5\t1\t1", "5\t1\t1\t" }.All(x => Read(x) == null));
        foreach (var win in new[] { new Rect(0, 0, 1920, 1032), new Rect(-1500, 300, 700, 900), new Rect(2100, -800, 400, 300) }) foreach (double sc in new[] { 1, 1.25, 1.5 })
        {
            var slot = new Point(960, Math.Round(34 * sc)); var a = Slices(win, slot, 0, 0, sc, Cut); var mid = Slices(win, slot, 1, 0, sc, Cut); var end = Slices(win, slot, Going(InTime).X, Going(InTime).Y, sc, Cut); var home = Slices(win, slot, Coming(OutTime).X, Coming(OutTime).Y, sc, Cut); bool ok = true;
            for (double t = 0; t <= InTime; t += .01) { var s = Slices(win, slot, Going(t).X, Going(t).Y, sc, Cut).Where(x => x.W > 0).ToArray(); for (int i = 1; i < s.Length; i++) ok &= Math.Abs(s[i].Y - s[i - 1].Y - s[i - 1].H) < .001 && s[i].From >= s[i - 1].To - .0001; if (Going(t).Y > 0) ok &= s.All(x => x.Y >= slot.Y); }
            check("park: the window at " + win.X + "," + win.Y + ", scale " + sc + ", folds from its place into the sleeve and back, without a gap", ok && a[0].X == win.X && a[0].Y == win.Y && a[Cut - 1].Y + a[Cut - 1].H == win.Bottom && a.All(x => x.W == win.Width) && mid.All(x => x.W <= 231 * sc && x.Y > slot.Y) && end.All(x => x.W == 0) && home[0].X == win.X && home[Cut - 1].Y + home[Cut - 1].H == win.Bottom);
        }
        var y9 = Read(Line(new Kept { H = new IntPtr(9), Pid = 1, Born = 2, Class = "A", Max = true })); check("park: a maximized one is written down as such", y9 != null && y9.Max && Read("9\t1\t2\tA\tmin") == null && !Read("9\t1\t2\tA").Max);
        { var two = new[] { new D.Rectangle(0, 0, 1536, 824), new D.Rectangle(1536, 0, 1920, 1080) }; Func<int, int, Native.RECT> at9 = (px, py) => new Native.RECT { Left = px, Top = py, Right = px + 800, Bottom = py + 500 }; check("park: a window whose monitor is gone comes into view, others stay", !Lost(at9(1700, 100), two) && Lost(at9(1700, 100), two.Take(1)) && !Lost(at9(-700, 100), two.Take(1)) && Lost(at9(-790, 100), two.Take(1)) && Lost(at9(100, -495), two.Take(1))); }
        check("park: it comes out a little too big and settles", Enumerable.Range(0, 60).Min(i => Coming(i * .01).X) < -.005 && Enumerable.Range(0, 60).Min(i => Coming(i * .01).X) > -.06);
        bool ci = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"; string said = "no window"; bool real = false; Process other = null; string file = Path.Combine(dir, "parked.txt");
        try
        {
            other = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; $f=New-Object Windows.Forms.Form; $f.Text='gnotch-park-test'; $f.StartPosition='Manual'; $f.Left=-20000; $f.Top=-20000; $f.ShowInTaskbar=$false; $f.BackColor='Red'; [Windows.Forms.Application]::Run($f)\"") { UseShellExecute = false, CreateNoWindow = true });
            IntPtr h = IntPtr.Zero; for (int i = 0; i < 100 && h == IntPtr.Zero; i++) { System.Threading.Thread.Sleep(100); Native.EnumWindows((w, l) => { uint pid; Native.GetWindowThreadProcessId(w, out pid); if (pid == other.Id && Native.IsWindowVisible(w)) { var s = new StringBuilder(40); Native.GetWindowText(w, s, 40); if (s.ToString() == "gnotch-park-test") h = w; } return true; }, IntPtr.Zero); }
            if (h != IntPtr.Zero)
            {
                Func<bool, bool> see = want => System.Threading.SpinWait.SpinUntil(() => Native.IsWindowVisible(h) == want, 2000); System.Threading.Thread.Sleep(300);
                var c = new Kept { H = h, Pid = (uint)other.Id, Born = Born((uint)other.Id), Class = ClassOf(h) }; Native.RECT was, then; Native.GetWindowRect(h, out was); said = "refused: " + Why(h); bool may = Why(h) == null; var pic = Shot(h); var px = new byte[4]; if (pic != null) pic.CopyPixels(new Int32Rect(pic.PixelWidth / 2, pic.PixelHeight / 2, 1, 1), px, 4, 0);
                Save(file, new List<Kept> { c }); ShowWindowAsync(h, Native.SW_HIDE); bool gone = see(false) && !DockBar.OpenWindows().ContainsKey(h);
                File.WriteAllText(file + ".x", Line(new Kept { H = h, Pid = c.Pid, Born = c.Born + 1, Class = c.Class })); bool wrong = Found(file + ".x") == 0 && !Native.IsWindowVisible(h);   // the same numbers of another run
                bool back = Found(file) == 1 && see(true) && !File.Exists(file); Native.GetWindowRect(h, out then); real = may && pic != null && px[2] > 200 && px[1] < 60 && gone && wrong && back && was.Left == then.Left && was.Right == then.Right;
                said = "may " + may + ", picture " + (pic == null ? "none" : pic.PixelWidth + "x" + pic.PixelHeight + " " + px[2] + "/" + px[1]) + ", gone " + gone + ", stranger left alone " + wrong + ", back after a crash " + back;
            }
        }
        catch (Exception e) { said = e.Message; } finally { if (other != null) { try { if (!other.HasExited) other.Kill(); } catch (Exception) { } other.Dispose(); } }
        check("park: another program's window is hidden, and shown again after a crash (" + said + ")", real || ci);
        var own = new Window { Width = 40, Height = 40, Left = -4000, Top = 0 }; UI.Overlay(own, true); own.Show(); try { check("park: never our own windows, never the desktop", Why(new WindowInteropHelper(own).Handle) != null && Why(Native.FindWindow("Progman", null)) != null && Why(IntPtr.Zero) != null); } finally { own.Close(); }
    }

    // the window folding in, and springing out, for --render
    internal static Window Film(bool back)
    {
        const double W = 470, H = 264, k = .3; var sheet = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; var pic = Sample(960, 540, 0);
        foreach (double at in back ? new[] { .03, .1, .15, .2, .25, .3, .4, .62 } : new[] { 0, .08, .13, .18, .23, .3, .36, .41 })
        {
            var g = new Canvas { Width = W, Height = H, ClipToBounds = true, Background = App.Dusk_ }; var p = back ? Coming(at) : Going(at); var v = new DrawingVisual(); var slot = new Point(W / 2 + 26, 15);
            using (var c = v.RenderOpen()) foreach (var s in Slices(new Rect(24, 34, 360, 202), slot, p.X, p.Y, k * 1.35, Cut).Where(s => s.W > 0 && s.H > 0)) { c.PushClip(new RectangleGeometry(new Rect(s.X, s.Y, s.W, s.H + .4))); double h = s.H / (s.To - s.From); c.DrawImage(pic, new Rect(s.X, s.Y - h * s.From, s.W, h)); c.Pop(); }
            var img = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32); img.Render(v); g.Children.Add(new Image { Source = img, Width = W, Height = H });
            var pill = new Border { Width = 132, Height = 15, CornerRadius = new CornerRadius(0, 0, 7, 7), Background = UI.Black }; Canvas.SetLeft(pill, W / 2 - 66); g.Children.Add(pill); sheet.Children.Add(new Border { Child = g, Margin = new Thickness(3) });
        }
        return new Window { Content = sheet };
    }
    internal static BitmapSource Sample(int w, int h, int n)
    {
        var v = new DrawingVisual(); var tint = new[] { Color.FromRgb(38, 98, 217), Color.FromRgb(22, 132, 96), Color.FromRgb(196, 88, 40) }[n % 3]; using (var c = v.RenderOpen())
        {
            c.DrawRoundedRectangle(Brushes.White, null, new Rect(0, 0, w, h), 10, 10); c.DrawRoundedRectangle(new SolidColorBrush(tint), null, new Rect(0, 0, w, h * .13), 10, 10); c.DrawRectangle(new SolidColorBrush(Color.FromRgb(236, 239, 244)), null, new Rect(0, h * .13, w * .22, h * .87)); var line = new SolidColorBrush(Color.FromRgb(205, 211, 221));
            for (int i = 0; i < 9; i++) c.DrawRoundedRectangle(line, null, new Rect(w * .27, h * (.22 + i * .08), w * (i % 3 == 2 ? .4 : .64), h * .03), 4, 4); for (int i = 0; i < 5; i++) c.DrawRoundedRectangle(line, null, new Rect(w * .03, h * (.2 + i * .1), w * .15, h * .04), 4, 4); c.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(150, tint.R, tint.G, tint.B)), null, new Rect(w * .72, h * .72, w * .22, h * .2), 8, 8);
        }
        var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
}

static partial class Zoom
{
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    // A picture (a window nobody sees) shown in strips, each at its own width: that bends it. DWM draws, so it costs next to nothing.
    // covered: the first picture lies over the real thing. done: the last one stands. linger: it stays a moment longer and melts, while the app draws itself.
    internal static bool Fold(Window sheet, IntPtr w, Func<double, Park.Slice[]> pose, double seconds, Action covered, Action done, bool linger)
    {
        if (Busy) return false; Ensure(); var s = Screen = System.Drawing.Rectangle.Union(Scr.Px, Scr.Around(w)); var from = new WindowInteropHelper(sheet).Handle; var strips = new IntPtr[Park.Cut]; Native.RECT size; if (!Native.GetWindowRect(from, out size)) return false; int wide = size.Right - size.Left, high = size.Bottom - size.Top;
        for (int i = 0; i < strips.Length; i++) if (DwmRegisterThumbnail(ov, from, out strips[i]) != 0) { for (int j = 0; j < i; j++) DwmUnregisterThumbnail(strips[j]); return false; }
        bool first = true; var seen = new bool[strips.Length]; Action<double, byte> put = (t, o) =>
        {
            var p = pose(t); for (int i = 0; i < strips.Length; i++)
            {
                var c = p[i]; bool see = c.W > 0 && c.H > 0; if (!see && !first && !seen[i]) continue; seen[i] = see; var q = new THUMBPROPS { dwFlags = (first || c.W > 0 && c.H > 0 ? 0x2u | 0x1 : 0) | 0x4 | 0x8, opacity = o, fVisible = c.W > 0 && c.H > 0, rcSource = new RECT { Left = 0, Right = wide, Top = (int)Math.Round(high * c.From), Bottom = Math.Max((int)Math.Round(high * c.From) + 1, (int)Math.Round(high * c.To)) }, rcDestination = new RECT { Left = (int)c.X - s.Left, Top = (int)c.Y - s.Top, Right = (int)(c.X + c.W) - s.Left, Bottom = (int)(c.Y + c.H) - s.Top } };
                DwmUpdateThumbnailProperties(strips[i], ref q);
            }
            first = false;
        };
        busy = true; Transitions(w, false); put(0, 255); SetWindowPos(ov, new IntPtr(-1), s.Left, s.Top, s.Width, s.Height, 0x10 | 0x40); DwmFlush(); if (covered != null) covered();
        var clock = Stopwatch.StartNew(); bool told = false; double last = -1; EventHandler tick = null; tick = (o, e) =>
        {
            double t = clock.Elapsed.TotalSeconds; if (t - last < .011) return; last = t; if (t < seconds) { put(t, 255); return; }
            if (!told) { told = true; put(seconds, 255); if (linger) { done(); return; } }
            double after = t - seconds - .22; if (linger && after < .14) { if (after > 0) put(seconds, (byte)(255 * (1 - after / .14))); return; }
            CompositionTarget.Rendering -= tick; foreach (var x in strips) DwmUnregisterThumbnail(x); HideOverlay(); busy = false; Transitions(w, true); if (linger) sheet.Close(); else done();
        };
        CompositionTarget.Rendering += tick; return true;
    }
}

// The sleeve in the closed notch: the parked windows look out over a glass lip.
class Sleeve : FrameworkElement
{
    const double High = 26, CardW = 29, CardH = 18, Lip = 11; static T Ice<T>(T f) where T : Freezable { f.Freeze(); return f; }
    static readonly Pen Edge = Ice(new Pen(UI.B(0xA8FFFFFF), .8)); static readonly Brush Glass = Ice(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xE0, 0x8A, 0x8C, 0x98), 0), new GradientStop(Color.FromArgb(0xEE, 0x3C, 0x3D, 0x46), .3), new GradientStop(Color.FromArgb(0xF4, 0x24, 0x25, 0x2B), 1) }, 90));
    readonly VisualCollection kids; readonly List<DrawingVisual> cards = new List<DrawingVisual>(); readonly DrawingVisual lip = new DrawingVisual(); readonly SpringRun run; KeyCaps.Spring rise = new KeyCaps.Spring(0, 420, 15), lift = new KeyCaps.Spring(0, 380, 20), mouth = new KeyCaps.Spring(1, 520, 14); List<Park.Kept> shown = new List<Park.Kept>(); double wide;
    public Sleeve()
    {
        kids = new VisualCollection(this); kids.Add(lip); Height = High; Cursor = System.Windows.Input.Cursors.Hand; VerticalAlignment = VerticalAlignment.Center; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop();
        MouseEnter += (s, e) => { lift.To = 1; run.Go(); }; MouseLeave += (s, e) => { lift.To = 0; run.Go(); };
    }
    protected override int VisualChildrenCount { get { return kids.Count; } } protected override Visual GetVisualChild(int i) { return kids[i]; }
    protected override Size MeasureOverride(Size s) { return new Size(wide, High); }
    protected override void OnRender(DrawingContext c) { c.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); }   // all of it can be clicked
    // coming: the newest is still on its way, so its place is there but empty
    public void Fill(List<Park.Kept> now, bool came, bool coming)
    {
        shown = now.Skip(Math.Max(0, now.Count - 3)).ToList(); kids.Clear(); cards.Clear(); int n = shown.Count; wide = n == 0 ? 0 : CardW + 8 + (n - 1) * 9;
        for (int i = 0; i < n; i++)
        {
            var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); var k = shown[i]; bool last = i == n - 1; using (var c = v.RenderOpen())
            {
                if (last && coming) { } else
                {
                    var r = new Rect(4 + i * 9, 2, CardW, CardH + 4); var icon = k.Exe == null ? null : ShellIcon.Get(k.Exe, 32); c.PushClip(new RectangleGeometry(r, 3.5, 3.5)); c.DrawRectangle(UI.B(0xFF2E3038), null, r);
                    if (k.Face != null) c.DrawImage(k.Face, Cover(k.Face, r)); else if (icon != null) c.DrawImage(icon, new Rect(r.X + r.Width / 2 - 6, r.Y + 1.5, 12, 12)); c.Pop(); c.DrawRoundedRectangle(null, Edge, r, 3.5, 3.5);
                }
            }
            cards.Add(v); kids.Add(v);
        }
        using (var c = lip.RenderOpen()) if (n > 0) { var r = new Rect(1, High - Lip - 1, wide - 2, Lip); c.DrawRoundedRectangle(Glass, Edge, r, 4.5, 4.5); var icon = coming || shown[n - 1].Exe == null || shown[n - 1].Face == null ? null : ShellIcon.Get(shown[n - 1].Exe, 32); if (icon != null) c.DrawImage(icon, new Rect(r.X + r.Width / 2 - 4.5, r.Y + 1, 9, 9)); }
        kids.Add(lip); if (came && Motions.Full) { rise.Is = 15; rise.V = -120; rise.To = 0; mouth.Is = .8; mouth.V = 4; mouth.To = 1; run.Go(); } Clip = Ice(new RectangleGeometry(new Rect(-8, -8, wide + 16, High + 7))); InvalidateMeasure(); Pose();   // nothing looks out under the lip
    }
    static Rect Cover(ImageSource s, Rect r) { double f = Math.Max(r.Width / s.Width, r.Height / s.Height); return new Rect(r.X + (r.Width - s.Width * f) / 2, r.Y, s.Width * f, s.Height * f); }
    internal bool Step(double dt) { for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); rise.Step(d); lift.Step(d); mouth.Step(d); } bool rest = rise.Rests && lift.Rests && mouth.Rests; if (rest) { rise.Land(); lift.Land(); mouth.Land(); } Pose(); return !rest; }
    void Pose()
    {
        for (int i = 0; i < cards.Count; i++) { bool last = i == cards.Count - 1; double mid = 4 + i * 9 + CardW / 2; var g = new TransformGroup(); g.Children.Add(new RotateTransform((i - (cards.Count - 1) / 2.0) * (5 + 4 * lift.Is), mid, High)); g.Children.Add(new TranslateTransform(0, (last ? rise.Is : 0) - lift.Is * 1.6)); cards[i].Transform = g; }
        lip.Transform = new ScaleTransform(2 - mouth.Is, mouth.Is, wide / 2, High);
    }
}

partial class Notch
{
    readonly Sleeve sleeve = new Sleeve { Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed }; int had;
    void BuildPark()
    {
        rightBox.Children.Insert(0, sleeve); sleeve.ToolTip = "Parked windows"; System.Windows.Automation.AutomationProperties.SetName(sleeve, "Parked windows");
        sleeve.MouseLeftButtonUp += (s, e) => { e.Handled = true; openTimer.Stop(); var now = Park.Now; if (now.Count == 1) Park.Out(now[0]); else if (now.Count > 1) App.Open(new ParkPanel()); };
        sleeve.MouseRightButtonUp += (s, e) => { e.Handled = true; openTimer.Stop(); App.Open(new ParkPanel()); };
        Park.Changed += PaintPark; Closed += (s, e) => { Park.Changed -= PaintPark; if (Park.Where == SlotAt) Park.Where = null; }; Park.Where = SlotAt; had = Park.Now.Count; PaintPark(false);
    }
    // the middle of the sleeve on the notch's lower edge, in pixels
    Point SlotAt()
    {
        if (!IsVisible || pill.ActualHeight < 1) return new Point(double.NaN, 0); double low = pill.PointToScreen(new Point(0, pill.ActualHeight)).Y;
        return new Point(sleeve.IsVisible && sleeve.ActualWidth > 0 && !expanded ? sleeve.PointToScreen(new Point(sleeve.ActualWidth / 2, 0)).X : pill.PointToScreen(new Point(pill.ActualWidth / 2, 0)).X, low);
    }
    void PaintPark(bool came)
    {
        var now = Park.Now; sleeve.Fill(now, came, !came && now.Count > had && Motions.Full); had = now.Count; if (Show(sleeve, now.Count > 0)) Layout(); else Refit(); if (!came || !Motions.Full) return;
        stretch.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.16, 1, TimeSpan.FromMilliseconds(520)) { EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 4, EasingMode = EasingMode.EaseOut } });   // it swallows
    }
}

// All parked windows, as cards you can read. Click one and it goes back to where it was.
class ParkPanel : DropPanel
{
    public ParkPanel() : base(424)
    {
        var top = new DockPanel { LastChildFill = false }; var name = Kit.Title("Parked windows"); top.Children.Add(name); if (Park.Now.Count > 1) { var every = Kit.Pill("Bring all back", () => { Close(); Park.AllBack(false); }); DockPanel.SetDock(every, Dock.Right); top.Children.Add(every); } Body.Children.Add(top); var row = new WrapPanel { Margin = new Thickness(-5, 8, -5, -5) }; Body.Children.Add(row);
        if (Park.Now.Count == 0) { var t = UI.Text("Nothing is parked. Right-click an app in the dock, or drag its window up to the notch.", 13, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; Body.Children.Add(t); }
        foreach (var one in Park.Now)
        {
            var k = one; string title = k.Title.Length > 0 ? k.Title : "Window"; const double W = 182, H = 108; UIElement pic = k.Face != null ? (UIElement)new Border { CornerRadius = new CornerRadius(10), Background = new ImageBrush(k.Face) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } } : new Border { CornerRadius = new CornerRadius(10), Background = UI.Tile, Child = new Image { Source = k.Exe == null ? null : ShellIcon.Get(k.Exe, 64), Width = 44, Height = 44 } };
            var shine = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), BorderBrush = new LinearGradientBrush(Color.FromArgb(0xA0, 255, 255, 255), Color.FromArgb(0x20, 255, 255, 255), 90), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x38, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x08, 255, 255, 255), .4), new GradientStop(Color.FromArgb(0, 255, 255, 255), .41) }, 60) };
            var line = new DockPanel { Margin = new Thickness(2, 7, 2, 0) }; if (k.Exe != null) line.Children.Add(new Image { Source = ShellIcon.Get(k.Exe, 32), Width = 16, Height = 16, Margin = new Thickness(0, 0, 7, 0) }); var says = UI.Text(title, 12.5, UI.White, FontWeights.SemiBold); says.TextTrimming = TextTrimming.CharacterEllipsis; line.Children.Add(says);
            var card = new Tap { Width = W + 14, Padding = new Thickness(7), Margin = new Thickness(1), CornerRadius = new CornerRadius(15), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Child = new StackPanel { Children = { new Grid { Width = W, Height = H, Children = { pic, shine } }, line } } }; System.Windows.Automation.AutomationProperties.SetName(card, "Bring back " + title);
            var up = new TranslateTransform(); var big = new ScaleTransform(1, 1); card.RenderTransformOrigin = new Point(.5, .5); card.RenderTransform = new TransformGroup { Children = { big, up } };
            Action<bool> lift = hot => { card.Background = hot ? UI.Hover : Brushes.Transparent; if (!Motions.Full) return; var ease = new BackEase { Amplitude = .9, EasingMode = EasingMode.EaseOut }; var t = TimeSpan.FromMilliseconds(300); up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(hot ? -4 : 0, t) { EasingFunction = ease }); foreach (var d in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) big.BeginAnimation(d, new DoubleAnimation(hot ? 1.03 : 1, t) { EasingFunction = ease }); };
            Action go = () => { Close(); Park.Out(k); }; card.MouseEnter += (s, e) => lift(true); card.MouseLeave += (s, e) => lift(false); card.GotKeyboardFocus += (s, e) => lift(true); card.LostKeyboardFocus += (s, e) => lift(false); card.MouseLeftButtonUp += (s, e) => { e.Handled = true; go(); }; card.Hands.Press = go; card.Hands.Give(card, 15, UI.Accent); row.Children.Add(card);
        }
    }
    // the sleeve while a window slips in, and with one, two and three in it, for --render
    internal static Window Film()
    {
        var all = new WrapPanel { Background = App.Dusk_ }; Func<int, List<Park.Kept>> some = n => Enumerable.Range(0, n).Select(i => new Park.Kept { Face = Park.Sample(320, 180, i), Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), i == 1 ? "notepad.exe" : "explorer.exe") }).ToList();
        Action<int, double> add = (n, t) => { var s = new Sleeve(); s.Fill(some(n), t >= 0, false); if (t >= 0) { s.Fill(some(n), true, false); for (double x = 0; x < t; x += .01) s.Step(.01); } all.Children.Add(new Border { Background = UI.Black, CornerRadius = new CornerRadius(0, 0, 17, 17), Width = 74, Height = 36, Margin = new Thickness(8), Child = s, LayoutTransform = new ScaleTransform(2.6, 2.6) }); };
        foreach (double t in new[] { 0, .04, .08, .13, .2, .5 }) add(1, t); foreach (int n in new[] { 1, 2, 3 }) add(n, -1); return new Window { Content = all };
    }
}
