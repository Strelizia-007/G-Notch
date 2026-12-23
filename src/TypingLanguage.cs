using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// Says which typing language is on when it changes. Windows' shell messages (another window in front, another language) say when to look; keys are never looked at.
// shortcut: two layouts of one language (US and Dvorak) show the same name; read the layout's own name from the registry if someone uses such a pair
static class TypingLanguage
{
    [StructLayout(LayoutKind.Sequential)] struct GUITHREAD { public int size, flags; public IntPtr active, focus, capture, menu, move, caret; public Native.RECT at; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREAD g);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, IntPtr[] list);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    static readonly DispatcherTimer soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };   // a window that just came to the front takes over the language a moment later
    static IntPtr window; static bool hears; static long last; public static int Message = -1;

    static bool On { get { return Settings.Enabled && Settings.Bool("lang.on", true); } }
    public static void Start(IntPtr w) { window = w; soon.Tick += (s, e) => { soon.Stop(); Look(); }; Sync(); Settings.Changed += Sync; }
    static void Sync()
    {
        if (On == hears) return; hears = On; last = 0; if (!hears) { soon.Stop(); DeregisterShellHookWindow(window); return; }
        Message = RegisterWindowMessage("SHELLHOOK"); if (!RegisterShellHookWindow(window)) App.Log("typing language: no shell messages"); Look();
    }
    public static void Heard(int what) { what &= 0x7FFF; if (hears && (what == 4 || what == 8)) { soon.Stop(); soon.Start(); } }   // HSHELL_WINDOWACTIVATED, HSHELL_LANGUAGE
    // Also once a second from the notch's own tick, for apps that change it without a message
    public static void Look()
    {
        if (!hears || GetKeyboardLayoutList(0, null) < 2) return; IntPtr w = Native.GetForegroundWindow(); if (w == IntPtr.Zero) return;
        var g = new GUITHREAD(); g.size = Marshal.SizeOf(typeof(GUITHREAD)); if (GetGUIThreadInfo(0, ref g) && g.focus != IntPtr.Zero) w = g.focus;   // a Store app types in a window inside its frame
        uint pid; long now = GetKeyboardLayout(Native.GetWindowThreadProcessId(w, out pid)).ToInt64(); if (now == 0 || now == last) return; bool first = last == 0; last = now; if (!first) Show(now); else { string s = Says((int)(now & 0xFFFF)); if (s != null) shown = s.Substring(0, s.IndexOf(' ')); }
    }
    internal static void Show(long layout) { string s = Says((int)(layout & 0xFFFF)); if (s == null) return; int cut = s.IndexOf(" \u00B7 "); string code = s.Substring(0, cut); Osd.Play(new LanguageKey(shown, code, s.Substring(cut + 3)), 2400); shown = code; }
    static string shown;   // the letters the key shows now
    internal static string Says(int language)
    {
        try { var c = CultureInfo.GetCultureInfo(language); return c.ThreeLetterISOLanguageName.ToUpperInvariant() + " \u00B7 " + c.DisplayName; } catch (ArgumentException) { return null; }   // a language Windows has no number for
    }
}
