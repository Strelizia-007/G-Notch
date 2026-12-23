using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// A small living copy of a window that stays on top: a film, a call or a long job, while you work on something else. Windows itself draws it, nothing is captured, and it costs next to nothing.
class Tiny : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size); [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb); [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb); [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref PROPS p); [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out PSIZE s); [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct PSIZE { public int x, y; } [StructLayout(LayoutKind.Sequential)] struct PROPS { public int dwFlags; public Native.RECT rcDestination, rcSource; public byte opacity; public bool fVisible, fSourceClientAreaOnly; }
    static readonly List<Tiny> all = new List<Tiny>(); public static int Count { get { return all.Count; } } const double Bar = 28;

    // ---- which window ----
    internal static IntPtr Pick(Dictionary<IntPtr, string> windows, Func<IntPtr, string> title, string word) { string w = word.ToLowerInvariant(); var l = windows.Where(p => title(p.Key).Length > 0).ToList(); return l.Where(p => title(p.Key).ToLowerInvariant().StartsWith(w)).Concat(l.Where(p => title(p.Key).ToLowerInvariant().Contains(w))).Concat(l.Where(p => System.IO.Path.GetFileNameWithoutExtension(p.Value).ToLowerInvariant().Contains(w))).Select(p => p.Key).FirstOrDefault(); }
    static string Name(IntPtr w) { var s = new StringBuilder(160); Native.GetWindowText(w, s, 160); return s.ToString(); }
    public static void Of(IntPtr w) { if (w == IntPtr.Zero || !IsWindow(w)) { Osd.Show("\uE783", "Click into the window first", -1); return; } var t = all.FirstOrDefault(x => x.from == w); if (t != null) { t.Leave(); return; } if (Native.IsIconic(w)) Native.Restore(w); var n = new Tiny(w); n.Show(); if (n.thumb == IntPtr.Zero) { n.Close(); Osd.Show("\uE783", "Windows can't show this one", -1); } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, "^(?:mini|mini window|mini view|picture in picture|pip|float)(?: (.+))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string w = m.Groups[1].Value.Trim(); if (all.Count > 0 && (w.Length == 0 || w == "off")) yield return new Orders.Order { Glyph = "\uE711", Text = all.Count == 1 ? "Close the mini window" : "Close the mini windows", Kind = "Mini", Act = () => { foreach (var t in all.ToList()) t.Leave(); } }; if (w == "off") yield break;
        IntPtr h = w.Length == 0 ? DropPanel.Before : Pick(DockBar.OpenWindows(), Name, w); if (h == IntPtr.Zero || w.Length == 0 && !DockBar.OpenWindows().ContainsKey(h)) { if (w.Length == 0) yield return new Orders.Order { Glyph = "\uE8A7", Text = "Mini window", Kind = "Type mini and a window's name", Act = null }; yield break; } string n = Name(h); yield return new Orders.Order { Glyph = "\uE8A7", Text = "Mini window of " + (n.Length > 44 ? n.Substring(0, 43) + "\u2026" : n), Kind = "Stays on top", Act = () => Of(h) };
    }

    // ---- the window ----
    readonly IntPtr from; IntPtr me, thumb; readonly Canvas room = new Canvas { Background = Mat.S(Color.FromRgb(0x10, 0x11, 0x15)) }; readonly DockPanel bar = new DockPanel { Height = Bar, Opacity = 0 }; readonly TextBlock name = UI.Text("", 12, UI.White, FontWeights.SemiBold); readonly System.Windows.Shapes.Rectangle frame = new System.Windows.Shapes.Rectangle { StrokeThickness = 3, RadiusX = 5, RadiusY = 5, Visibility = Visibility.Collapsed }; readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; readonly SpringRun run;
    double wide = 360, w, v, down, seen, glass = 1; bool gone, picking, dragged; Rect? part; Point first; double shape = .5625;   // wide: the width it goes to; down: how far the bar is out; seen: how much of it has come up; part: only this piece of the window, as shares of it
    Tiny(IntPtr h)
    {
        from = h; Title = "Mini window"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false; ShowActivated = false; Background = Brushes.Black; Content = room; WindowStartupLocation = WindowStartupLocation.Manual; Width = 200; Height = 120; Left = Scr.R - 240; Top = Scr.B - 260; frame.Stroke = UI.Accent; room.Children.Add(frame);   // not layered: Windows draws thumbnails only on ordinary windows
        var x = UI.IconButton("\uE711", 9, Leave, "Close"); DockPanel.SetDock(x, Dock.Right); bar.Children.Add(x); var go = UI.IconButton("\uE8A7", 11, () => { DockBar.Bring(from); }, "Go to the window"); DockPanel.SetDock(go, Dock.Right); bar.Children.Add(go); name.TextTrimming = TextTrimming.CharacterEllipsis; name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(11, 0, 4, 0); bar.Children.Add(name); room.Children.Add(bar);
        SourceInitialized += (s, e) => { me = new WindowInteropHelper(this).Handle; Native.MakeToolWindow(me, true); int round = 2; DwmSetWindowAttribute(me, 33, ref round, 4); if (DwmRegisterThumbnail(me, from, out thumb) != 0) { thumb = IntPtr.Zero; return; } Shape(); w = Motions.Any ? wide * .6 : wide; seen = Motions.Any ? 0 : 1; Put(true); };
        run = new SpringRun(dt => { v += ((wide - w) * 240 - v * 25) * dt; w += v * dt; double bd = IsMouseOver && !picking && !gone ? 1 : 0; down += (bd - down) * Math.Min(1, dt * 14); seen += ((gone ? 0 : 1) - seen) * Math.Min(1, dt * (gone ? 16 : 10)); bool on = Math.Abs(wide - w) + Math.Abs(v) * .02 > .2 || Math.Abs(bd - down) > .01 || Math.Abs((gone ? 0 : 1) - seen) > .01; if (!on) { w = wide; v = 0; down = bd; seen = gone ? 0 : 1; } Put(false); if (gone && seen < .04) { Close(); return false; } return on; });
        Loaded += (s, e) => { Left = Scr.R - wide - 18; Top = Scr.B - wide * shape - 96 - all.Take(all.IndexOf(this)).Sum(t => t.wide * t.shape + 14); if (Top < Scr.T + 20) Top = Scr.T + 60; Go(); }; MouseEnter += (s, e) => Go(); MouseLeave += (s, e) => Go(); look.Tick += (s, e) => { if (!IsWindow(from)) { Leave(); return; } string n = Name(from); if (name.Text != n) name.Text = n; if (Shape()) Go(); }; look.Start(); name.Text = Name(from); all.Add(this); Closed += (s, e) => { look.Stop(); run.Stop(); all.Remove(this); if (thumb != IntPtr.Zero) DwmUnregisterThumbnail(thumb); thumb = IntPtr.Zero; };
        MouseWheel += (s, e) => { e.Handled = true; bool up = e.Delta > 0; if (System.Windows.Forms.Control.ModifierKeys == System.Windows.Forms.Keys.Control) { glass = Math.Max(.2, Math.Min(1, glass + (up ? .1 : -.1))); Put(false); return; } double was = wide; wide = Math.Max(140, Math.Min(Scr.W * .8, wide * (up ? 1.12 : 1 / 1.12))); keep = new Point(Left + Width, Top + Height); hold = Left + Width / 2 > Scr.Mid; low = Top + Height / 2 > Scr.T + Scr.H / 2; Go(); };
        MouseLeftButtonDown += (s, e) => { if (picking) { first = e.GetPosition(room); dragged = true; CaptureMouse(); return; } if (e.ClickCount == 2) { DockBar.Bring(from); return; } hold = low = false; DragMove(); }; MouseMove += (s, e) => { if (!picking || !dragged) return; var r = new Rect(first, e.GetPosition(room)); Canvas.SetLeft(frame, r.X); Canvas.SetTop(frame, r.Y); frame.Width = r.Width; frame.Height = r.Height; frame.Visibility = Visibility.Visible; }; MouseLeftButtonUp += (s, e) => { if (!picking || !dragged) return; dragged = false; ReleaseMouseCapture(); picking = false; frame.Visibility = Visibility.Collapsed; Cursor = null; var r = new Rect(first, e.GetPosition(room)); r.Intersect(new Rect(0, 0, w, w * shape)); if (!r.IsEmpty && r.Width > 24 && r.Height > 18) { part = new Rect(r.X / w, r.Y / (w * shape), r.Width / w, r.Height / (w * shape)); Shape(); } Go(); };
        MouseRightButtonUp += (s, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true }.Header(name.Text.Length > 32 ? name.Text.Substring(0, 31) + "\u2026" : name.Text).Item("\uE8A7", "Go to the window", () => DockBar.Bring(from)); if (part == null) m.Item("\uE7A8", "Only a part of it", () => { picking = true; Cursor = Cursors.Cross; Osd.Show("\uE7A8", "Drag over the part to keep", -1); Go(); }); else m.Item("\uE740", "The whole window", () => { part = null; Shape(); Go(); }); m.Item("\uE7B3", glass < .95 ? "Solid again" : "See through it", () => { glass = glass < .95 ? 1 : .55; Put(false); }).Item("\uE711", "Close", Leave); App.Open(m); };
        System.Windows.Automation.AutomationProperties.SetName(this, "Mini window");
    }
    Point keep; bool hold, low;   // resized by the wheel, the edge nearer to the screen's edge stays where it is
    void Go() { if (Motions.Any) run.Go(); else { w = wide; seen = gone ? 0 : 1; down = IsMouseOver && !picking ? 1 : 0; Put(false); if (gone) Close(); } }
    void Leave() { if (gone) return; gone = true; look.Stop(); Go(); }
    // the window's own shape, or its part's; true when it changed
    PSIZE size; bool Shape() { PSIZE s; if (DwmQueryThumbnailSourceSize(thumb, out s) != 0 || s.x < 1 || s.y < 1) return false; size = s; double n = Math.Max(.12, Math.Min(4, s.y * (part == null ? 1 : part.Value.Height) / (s.x * (part == null ? 1 : part.Value.Width)))); if (Math.Abs(n - shape) < .002) return false; shape = n; return true; }
    void Put(bool start)
    {
        double h = w * shape, b = Bar * down; Width = Math.Max(60, w); Height = Math.Max(30, h + b); if (hold && !start) Left = keep.X - Width; if (low && !start) Top = keep.Y - Height; bar.Width = w; bar.Opacity = down; if (thumb == IntPtr.Zero) return; double k = Scr.K; int a = (int)(b * k); var p = new PROPS { dwFlags = 0x1 | 0x2 | 0x4 | 0x8 | 0x10, opacity = (byte)(255 * Math.Max(0, Math.Min(1, seen * (picking ? .5 : 1)))), fVisible = true, rcDestination = new Native.RECT { Left = 0, Top = a, Right = (int)Math.Round(w * k), Bottom = a + (int)Math.Round(h * k) } }; { var r = part ?? new Rect(0, 0, 1, 1); p.rcSource = new Native.RECT { Left = (int)(r.X * size.x), Top = (int)(r.Y * size.y), Right = (int)(r.Right * size.x), Bottom = (int)(r.Bottom * size.y) }; } DwmUpdateThumbnailProperties(thumb, ref p); Glass();
    }
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags); double glassed = 1; void Glass() { double g = IsMouseOver ? Math.Max(glass, .9) : glass; if (Math.Abs(g - glassed) < .01) return; if (glassed >= 1) Native.SetWindowLong(me, Native.GWL_EXSTYLE, Native.GetWindowLong(me, Native.GWL_EXSTYLE) | 0x80000); glassed = g; SetLayeredWindowAttributes(me, 0, (byte)(255 * g), 2); }
}
