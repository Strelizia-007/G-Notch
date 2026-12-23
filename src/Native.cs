using System;
using System.Runtime.InteropServices;
using System.Text;

static class Native
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000, WS_EX_APPWINDOW = 0x40000;
    public const int SW_HIDE = 0, SW_SHOW = 5, SW_RESTORE = 9, SW_MINIMIZE = 6, SW_SHOWNA = 8;
    public const uint WM_CLOSE = 0x10;

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool altTab);
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
    // In front, or the box it has open ("Save as"): a window with such a box can't take the keyboard itself
    public static void Front(IntPtr h) {
        var p = GetLastActivePopup(h); if (SetForegroundWindow(p) && GetForegroundWindow() == p || Soak.On) return;
        // Windows only lets an app hand over the front if it had the last key press, or while Alt is down. The key without a meaning keeps that Alt from opening a menu.
        keybd_event(0x12, 0, 0, UIntPtr.Zero); keybd_event(0xE8, 0, 0, UIntPtr.Zero); keybd_event(0xE8, 0, 2, UIntPtr.Zero); SetForegroundWindow(p); keybd_event(0x12, 0, 2, UIntPtr.Zero);
    }
    // Apps running as administrator (Task Manager) ignore ShowWindow from a normal app, but not the message their own title bar buttons send.
    static void Show(IntPtr h, int cmd, int sys, Func<bool> done) { if (done()) return; ShowWindow(h, cmd); if (!done()) PostMessage(h, 0x112, (IntPtr)sys, IntPtr.Zero); }
    public static void Minimize(IntPtr h) { Show(h, SW_MINIMIZE, 0xF020, () => IsIconic(h)); }
    public static void Restore(IntPtr h) { bool min = IsIconic(h); Show(h, SW_RESTORE, 0xF120, () => min ? !IsIconic(h) : !IsZoomed(h)); }   // out of the dock, or out of maximized
    public static void Maximize(IntPtr h) { Show(h, 3, 0xF030, () => IsZoomed(h) && !IsIconic(h)); }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, UIntPtr w, string l, uint flags, uint timeout, out UIntPtr r);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int n);

    // ---- app bar (reserves screen space for the dock so maximized windows stop above it) ----
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }
    [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
    public const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABM_GETSTATE = 4, ABM_SETSTATE = 10, ABE_BOTTOM = 3;
    public const int ABS_AUTOHIDE = 1, ABS_ALWAYSONTOP = 2;

    // The mouse passes straight through (for outlines drawn over things you are dragging).
    public static void MakeClickThrough(IntPtr h) { SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | 0x20 | 0x80000); }   // WS_EX_TRANSPARENT | WS_EX_LAYERED

    public static void MakeToolWindow(IntPtr h, bool noActivate)
    {
        int ex = GetWindowLong(h, GWL_EXSTYLE);
        ex = (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        if (noActivate) ex |= WS_EX_NOACTIVATE;
        SetWindowLong(h, GWL_EXSTYLE, ex);
    }

    // Clicks pass through the whole window to whatever is underneath (on), or the window takes them again (off).
    public static void SetClickThrough(IntPtr h, bool on)
    {
        int ex = GetWindowLong(h, GWL_EXSTYLE);
        ex = on ? ex | 0x20 | 0x80000 : ex & ~0x20;   // WS_EX_TRANSPARENT (keep WS_EX_LAYERED: WPF needs it)
        SetWindowLong(h, GWL_EXSTYLE, ex);
    }

    public static string ProcessPath(uint pid)
    {
        IntPtr ph = OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION
        if (ph == IntPtr.Zero) return null;
        try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(ph, 0, sb, ref n) ? sb.ToString() : null; }
        finally { CloseHandle(ph); }
    }

    // A game or video filling its monitor (not the desktop): Germu hides so it never sits on top of it.
    // The notch and dock both ask several times a second; the answer only changes when a window moves or focus changes.
    static DateTime fgAt; static bool fgFull, fgCovers, fgApp;
    static readonly uint MyPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    static void RefreshForeground()
    {
        if (DateTime.Now - fgAt < TimeSpan.FromMilliseconds(400)) return;
        fgAt = DateTime.Now; fgFull = IsFullscreenNow(); fgCovers = CoversScreenNow(); fgApp = AppInFrontNow();
    }
    public static bool ForegroundIsFullscreen() { RefreshForeground(); return fgFull; }
    public static bool ForegroundCoversScreen() { RefreshForeground(); return fgCovers; }
    public static bool ForegroundIsApp() { RefreshForeground(); return fgApp; }

    // Any app window in front (a browser, Explorer...), not the desktop, the taskbar, a pop-up menu or Germu itself.
    static bool AppInFrontNow()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        uint pid; GetWindowThreadProcessId(fg, out pid);
        if (pid == MyPid) return false;
        var cls = new StringBuilder(64); GetClassName(fg, cls, 64);
        string n = cls.ToString();
        return n != "Progman" && n != "WorkerW" && n != "Shell_TrayWnd" && n != "Shell_SecondaryTrayWnd" && n != "#32768" && n != "XamlExplorerHostIslandWindow";
    }

    static bool IsFullscreenNow()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        var cls = new StringBuilder(64); GetClassName(fg, cls, 64);
        string n = cls.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || IsZoomed(fg)) return false;   // maximized is not fullscreen
        RECT r; if (!GetWindowRect(fg, out r)) return false;
        var mon = System.Windows.Forms.Screen.FromHandle(fg).Bounds;
        return r.Left <= mon.Left && r.Top <= mon.Top && r.Right >= mon.Right && r.Bottom >= mon.Bottom;
    }

    // Maximized or fullscreen window in front on the screen G-Notch is on (not the desktop, not Germu's own panels).
    static bool CoversScreenNow()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        uint pid; GetWindowThreadProcessId(fg, out pid);
        if (pid == MyPid) return false;
        var cls = new StringBuilder(64); GetClassName(fg, cls, 64);
        string n = cls.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd") return false;
        if (Scr.Around(fg) != Scr.Px) return false;
        return IsZoomed(fg) || IsFullscreenNow();
    }

    public static void BroadcastSettingChange(string area)
    {
        UIntPtr r;
        SendMessageTimeout((IntPtr)0xffff, 0x1A, UIntPtr.Zero, area, 2, 3000, out r);   // WM_SETTINGCHANGE, SMTO_ABORTIFHUNG
    }

    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    // Windows' sign-in task starts programs at background speed: below-normal processor, low disk and memory priority
    // (the last two are not reset by the priority class). Put Germu back to normal, or it loads behind every other startup app.
    [DllImport("ntdll.dll")] static extern int NtSetInformationProcess(IntPtr h, int what, ref int value, int size);
    public static void FullSpeed()
    {
        try
        {
            var me = System.Diagnostics.Process.GetCurrentProcess();
            me.PriorityClass = System.Diagnostics.ProcessPriorityClass.Normal;
            int io = 2, page = 5; NtSetInformationProcess(me.Handle, 33, ref io, 4); NtSetInformationProcess(me.Handle, 39, ref page, 4);   // ProcessIoPriority, ProcessPagePriority: normal
        }
        catch (Exception) { }
    }

    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr user, out IntPtr path);
    // where Downloads really is: people move it to another drive
    public static string Downloads
    {
        get
        {
            IntPtr p; int bad = SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0x4000 /* also when it is missing */, IntPtr.Zero, out p);
            try { return bad == 0 ? Marshal.PtrToStringUni(p) : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); } finally { Marshal.FreeCoTaskMem(p); }
        }
    }

    public static double IdleSeconds()
    {
        var i = new LASTINPUTINFO { cbSize = 8 };
        return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0 : 0;
    }

    // Press keys together, then let go in reverse (e.g. Win+N)
    public static void PressKeys(params byte[] keys)
    {
        if (Soak.On) return; foreach (var k in keys) keybd_event(k, 0, 0, UIntPtr.Zero);
        for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, UIntPtr.Zero);
    }

    public static void PressWinKey()
    {
        keybd_event(0x5B, 0, 0, UIntPtr.Zero); keybd_event(0x5B, 0, 2, UIntPtr.Zero);
    }
}
