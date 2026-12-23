using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

// Keeps every window of G-Notch out of screen shares, screenshots and recordings; on this screen nothing changes. Off by default.
static class Private
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint how);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint what);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr w, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    static readonly HashSet<IntPtr> ours = new HashSet<IntPtr>(); static readonly HashSet<string> told = new HashSet<string>();   // ours: the teleprompter and the recorder's bar hide themselves, and stay hidden
    static readonly WinEventProc proc = (hook_, ev, w, obj, child, th, t) => { if (obj == 0 && child == 0 && GetAncestor(w, 2) == w) Hide(w); }; static IntPtr hook;

    public static bool On { get { return Settings.Bool("share.hide", false); } set { Settings.Set("share.hide", value); Osd.Show(value ? "\uED1A" : "\uE7B3", value ? "Hidden from screen shares" : "Seen in screen shares", -1); } }
    public static void Start() { Turn(On); Settings.Changed += () => Turn(On); }
    // from the UI thread: Windows tells it about every window of this app that appears later
    internal static void Turn(bool on)
    {
        if (on == (hook != IntPtr.Zero)) return;
        if (!on) { UnhookWinEvent(hook); hook = IntPtr.Zero; foreach (var w in ours) if (IsWindow(w)) SetWindowDisplayAffinity(w, 0); ours.Clear(); return; }
        hook = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, proc, me, 0, 0); if (hook == IntPtr.Zero) { App.Log("private: no window events"); return; }   // a window of ours is shown
        Native.EnumWindows((w, l) => { uint pid; Native.GetWindowThreadProcessId(w, out pid); if (pid == me) Hide(w); return true; }, IntPtr.Zero);
    }
    static void Hide(IntPtr w)
    {
        if (w == Zoom.ov || w == Sketch.Layer || w == Park.sheet || RecordShow.Seen(w) || Hidden(w)) return;   // the zoom window only shows pictures of other windows, and takes a still of itself
        if (SetWindowDisplayAffinity(w, 0x11)) { ours.RemoveWhere(x => !IsWindow(x)); ours.Add(w); return; }
        int e = Marshal.GetLastWin32Error(); var c = new StringBuilder(80); Native.GetClassName(w, c, 80); if (told.Add(c.ToString())) App.Log("private: a " + c + " window stays visible: " + new Win32Exception(e).Message);
    }
    internal static bool Hidden(IntPtr w) { uint a; return GetWindowDisplayAffinity(w, out a) && a != 0; }

    internal static bool Test()
    {
        var a = new System.Windows.Window { Width = 40, Height = 40, Left = -4000, Top = 0 }; UI.Overlay(a, true); a.Show(); var b = new System.Windows.Window { Width = 40, Height = 40, Left = -4000, Top = 60 }; UI.Overlay(b, true);
        Func<System.Windows.Window, bool> hid = w => Hidden(new System.Windows.Interop.WindowInteropHelper(w).Handle);
        try { Turn(true); bool one = hid(a); b.Show(); System.Windows.Forms.Application.DoEvents(); bool two = hid(b); Turn(false); return one && two && !hid(a) && !hid(b); } finally { Turn(false); a.Close(); b.Close(); }
    }
}
