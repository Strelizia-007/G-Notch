using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Everything behind the window you work in gets darker. One plain black window that Windows itself blends, put right behind the one in front: while nothing changes it costs nothing.
static class Haze
{
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint kind);
    class Shade : System.Windows.Forms.Form
    {
        public Shade() { FormBorderStyle = System.Windows.Forms.FormBorderStyle.None; ShowInTaskbar = false; StartPosition = System.Windows.Forms.FormStartPosition.Manual; BackColor = Color.Black; Opacity = 0; Bounds = System.Windows.Forms.SystemInformation.VirtualScreen; Text = "Haze"; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override System.Windows.Forms.CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000; return p; } }   // blended, clicks go through, not in Alt+Tab, never in front
    }
    static Shade shade; static IntPtr hook; static readonly Shield.WinEventProc proc = (h, e, w, o, c, t, m) => App.UI.BeginInvoke(new Action(Look)); static double at, to; static SpringRun run;
    public static bool On { get { return Settings.Bool("haze.on", false); } set { Settings.Set("haze.on", value); } } public static double Deep { get { return Settings.Num("haze.deep", .35, .1, .8); } }
    public static void Start() { Action sync = () => { bool want = On && Settings.Enabled && !App.Shooting; if (want && hook == IntPtr.Zero) { hook = Shield.SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0); Microsoft.Win32.SystemEvents.DisplaySettingsChanged += Size; } else if (!want && hook != IntPtr.Zero) { Shield.UnhookWinEvent(hook); hook = IntPtr.Zero; Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= Size; } if (want || shade != null) Look(); }; sync(); Settings.Changed += sync; System.Windows.Application.Current.Exit += (s, e) => { if (shade != null) shade.Close(); }; }
    static void Size(object s, EventArgs e) { App.UI.BeginInvoke(new Action(() => { if (shade != null) shade.Bounds = System.Windows.Forms.SystemInformation.VirtualScreen; })); }
    // 1: darken behind it, 0: no shade, -1: leave it as it is (a menu, or a panel of ours that will be gone in a moment)
    internal static int Way(string cls, bool own, bool full) { return cls == "Progman" || cls == "WorkerW" || cls == "" ? 0 : own || cls == "#32768" || cls == "Shell_TrayWnd" || cls == "XamlExplorerHostIslandWindow" || cls == "ForegroundStaging" ? -1 : full ? 0 : 1; }
    static void Look()
    {
        bool want = hook != IntPtr.Zero; IntPtr f = Native.GetForegroundWindow(); int way = 0; if (want) { var c = new StringBuilder(64); if (f != IntPtr.Zero) Native.GetClassName(f, c, 64); uint pid; Native.GetWindowThreadProcessId(f, out pid); way = Way(c.ToString(), pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id, Native.ForegroundIsFullscreen()); }
        if (way < 0) { if (shade != null && to > 0) Go(Deep); return; } if (way == 0) { Go(0); return; } if (shade == null) { shade = new Shade(); shade.Show(); }
        // behind the window that owns it, so a dialog does not darken its own app. A window that floats above all others: the shade goes on top of the normal ones
        IntPtr owner = GetAncestor(f, 3); if (owner == IntPtr.Zero) owner = f; bool floats = (Native.GetWindowLong(owner, Native.GWL_EXSTYLE) & 8) != 0; AltDrag.SetWindowPos(shade.Handle, floats ? (IntPtr)(-2) : owner, 0, 0, 0, 0, 0x13); Go(Deep);
    }
    static void Go(double v)
    {
        to = v; if (shade == null) return; if (!Motions.Any) { at = to; Put(); return; } if (run == null) run = new SpringRun(dt => { at += (to - at) * Math.Min(1, dt * 9); if (Math.Abs(to - at) < .004) at = to; Put(); return at != to; }); run.Go();
    }
    static void Put() { if (shade == null) return; if (at == 0 && to == 0) { shade.Close(); shade = null; return; } shade.Opacity = at; }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^(?:haze|dim (?:the )?(?:others|rest|background|windows)|focus on this window)( off| on)?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; bool on = m.Groups[1].Success ? m.Groups[1].Value.Trim().ToLower() == "on" : !On; yield return new Orders.Order { Glyph = "\uE727", Text = on ? "Darken the windows behind" : "Stop darkening the windows behind", Kind = On ? "Now on" : "Now off", Act = () => { On = on; Osd.Show("\uE727", on ? "The rest gets darker" : "All as bright again", -1); } }; }
}
