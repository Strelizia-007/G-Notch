using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

// One hidden window that receives hotkeys and clipboard updates for the whole app.
static class Services
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    const int WM_HOTKEY = 0x312, WM_CLIPBOARDUPDATE = 0x31D;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;

    static HwndSource src;

    public static void Start()
    {
        src = new HwndSource(new HwndSourceParameters("GermuServices") { Width = 0, Height = 0, WindowStyle = 0 });
        src.AddHook(Hook);
        AddClipboardFormatListener(src.Handle);
        ApplyHotkeys();
        Settings.Changed += ApplyHotkeys;
        Osd.Start();
        VolumeKeys.Start();
        TypingLanguage.Start(src.Handle); MyKeys.Start(src.Handle); ClipPins.Start();
    }

    static void ApplyHotkeys()
    {
        UnregisterHotKey(src.Handle, 1); UnregisterHotKey(src.Handle, 2); UnregisterHotKey(src.Handle, 3);
        if (!Settings.Hotkeys || !Settings.Enabled) return;
        if (!RegisterHotKey(src.Handle, 1, MOD_ALT | MOD_NOREPEAT, 0x20)) App.Log("Alt+Space is taken by another app");            // Control Center
        if (!RegisterHotKey(src.Handle, 3, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x46)) App.Log("Ctrl+Alt+F is taken by another app");   // search
        if (!RegisterHotKey(src.Handle, 2, MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT, 0x4D)) App.Log("Ctrl+Alt+Shift+M is taken by another app"); // mic mute (Ctrl+Alt+M was already taken on this PC)
    }

    static IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            if ((int)w == 1) App.ShowControlCenter();
            if ((int)w == 2) Mic.Toggle();
            if ((int)w == 3) App.Open(new SearchPanel()); MyKeys.Heard((int)w);
            handled = true;
        }
        if (msg == TypingLanguage.Message) TypingLanguage.Heard((int)w);
        if (msg == 0x219) Drives.Heard(w, l);
        if (msg == WM_CLIPBOARDUPDATE) ClipHistory.Capture();
        return IntPtr.Zero;
    }
}

// Volume keys are handled here instead of by Windows, so only the notch shows (Windows' own pop-up never appears).
// Low-level hook: if Germu ever stalls, Windows passes the key through after its hook timeout, so keys keep working.
static class VolumeKeys
{
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
    const int VK_MUTE = 0xAD, VK_DOWN = 0xAE, VK_UP = 0xAF;
    static readonly Proc proc = Hook;   // kept in a field so the GC never frees the callback
    static IntPtr hook;

    public static void Start() { hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0); if (hook == IntPtr.Zero) App.Log("volume key hook failed"); }

    static IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        Untouched.Heard(); if (code >= 0 && Remap.Key(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN, (Marshal.ReadInt32(l, 8) & 0x10) != 0, Marshal.ReadInt64(l, 16) == 0x474E)) return (IntPtr)1; if (code >= 0) { if (Pulse.On) Pulse.Key(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN); FindCursor.Key(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN); TypeSound.Key(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN); } if (code >= 0 && MyKeys.Key(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN)) return (IntPtr)1;
        if (code >= 0 && Expander.Key(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN, l)) return (IntPtr)1;
        if (code >= 0 && Glance.Key_(Marshal.ReadInt32(l), (int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN)) return (IntPtr)1;
        if (code >= 0 && (int)w == WM_KEYDOWN && Settings.Enabled) { int k = Marshal.ReadInt32(l); if (k == 0x14 || k == 0x90) App.UI.BeginInvoke(new Action(() => LockKeys.Pressed(k))); }
        if (code >= 0) { int m = (int)w; if (Switcher.Key(Marshal.ReadInt32(l), m == WM_KEYDOWN || m == WM_SYSKEYDOWN, (Marshal.ReadInt32(l, 8) & 0x20) != 0)) return (IntPtr)1; }
        if (code >= 0 && Settings.Osd && Settings.Enabled)
        {
            int vk = Marshal.ReadInt32(l);
            if (vk == VK_MUTE || vk == VK_DOWN || vk == VK_UP)
            {
                if ((int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN)
                    App.UI.BeginInvoke(new Action(() => Press(vk)));   // do the audio call after the hook returns
                return (IntPtr)1;   // swallow down and up
            }
        }
        return CallNextHookEx(hook, code, w, l);
    }

    // Same 2% step Windows uses; the volume listener in Osd shows the result in the notch.
    public static void Press(int vk)
    {
        try
        {
            if (vk == VK_MUTE) Audio.Muted = !Audio.Muted;
            else Audio.Volume = Math.Round(Audio.Volume * 50 + (vk == VK_UP ? 1 : -1)) / 50;
        }
        catch (Exception e) { App.Log("volume key: " + e.Message); }
    }
}

// Clipboard history, kept in memory only (gone when Germu quits), except what you pin: see ClipPins.
static class ClipHistory
{
    public class Entry
    {
        public string Text; public DateTime At; public bool Pinned; volatile BitmapSource image, face; volatile byte[] png;
        public BitmapSource Image { get { var i = image; return i != null || png == null ? i : BitmapDecoder.Create(new System.IO.MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; } set { image = value; } }
        public BitmapSource Face { get { var i = image; return face ?? i; } }   // for the list, where it is 62 high
        // A copied screenshot takes 8 MB as it comes and a tenth of that as PNG, which loses nothing: packed away from the UI thread, opened again when it is pasted
        internal System.Threading.Tasks.Task Shrink()
        {
            var i = image; if (i == null || (long)i.PixelWidth * i.PixelHeight < 1 << 18) return System.Threading.Tasks.Task.FromResult(0);
            return System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    double k = Math.Min(1, 186.0 / i.PixelHeight); var s = new FormatConvertedBitmap(new TransformedBitmap(i, new System.Windows.Media.ScaleTransform(k, k)), System.Windows.Media.PixelFormats.Pbgra32, null, 0);
                    var px = new byte[s.PixelWidth * s.PixelHeight * 4]; s.CopyPixels(px, s.PixelWidth * 4, 0); var small = BitmapSource.Create(s.PixelWidth, s.PixelHeight, 96, 96, s.Format, null, px, s.PixelWidth * 4); small.Freeze();
                    using (var m = new System.IO.MemoryStream()) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(i)); enc.Save(m); png = m.ToArray(); } face = small; image = null;
                }
                catch (Exception e) { App.Log("clipboard picture: " + e.Message); }   // stays as it came
            });
        }
    }
    public static readonly List<Entry> Items = new List<Entry>();
    // around every copy this app makes itself: true before, false after
    public static bool Ignore { set { if (!value) own = GetClipboardSequenceNumber(); } }
    static uint own; [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();   // own: what this app put there itself; the news of it comes a moment later

    public static void Capture()
    {
        if (MyKeys.Quiet || GetClipboardSequenceNumber() == own) return;
        try
        {
            Entry e = null; if (Secret(Clipboard.GetDataObject())) return;
            if (Clipboard.ContainsText()) { string t = Clipboard.GetText(); if (t.Trim().Length > 0) e = new Entry { Text = t }; }
            else if (Clipboard.ContainsImage()) { var img = Clipboard.GetImage(); if (img != null) { img.Freeze(); e = new Entry { Image = img }; e.Shrink(); Shots.Came(img, Clipboard.GetDataObject()); } }
            if (e == null) return;
            e.At = DateTime.Now;
            if (e.Text != null) { e.Pinned = Items.Any(x => x.Pinned && x.Text == e.Text); Items.RemoveAll(x => x.Text == e.Text); }
            Items.Insert(0, e); if (Settings.Bool("copy.echo", false)) Osd.Show("\uE8C8", Echo(e.Text), -1);
            if (Items.Count(x => !x.Pinned) > 30) Items.RemoveAt(Items.FindLastIndex(x => !x.Pinned));
        }
        catch (Exception) { }   // clipboard busy in another app: skip this one
    }

    // what the notch says when you copied something; null text is a picture
    internal static string Echo(string t) { if (t == null) return "Picture copied"; t = string.Join(" ", t.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)); return t.Length > 26 ? t.Substring(0, 25).TrimEnd() + "\u2026" : t; }
    // password managers mark what they copy: https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats
    internal static bool Secret(IDataObject d)
    {
        if (d == null) return false; if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return true;
        var may = d.GetDataPresent("CanIncludeInClipboardHistory") ? d.GetData("CanIncludeInClipboardHistory") as System.IO.Stream : null; return may != null && may.ReadByte() == 0;
    }
    public static void Restore(Entry e)
    {
        try { if (e.Text != null) Clipboard.SetText(e.Text); else Clipboard.SetImage(e.Image); own = GetClipboardSequenceNumber(); e.At = DateTime.Now; }
        catch (Exception) { }
        Items.Remove(e); Items.Insert(0, e);
    }
}

// Default microphone mute (Ctrl+Alt+Shift+M). Same Core Audio interface as volume, capture side.
static class Mic
{
    public static bool Muted { get { return Audio.CaptureMuted; } }
    public static void Toggle()
    {
        bool m = !Audio.CaptureMuted;
        Audio.CaptureMuted = m;
        Osd.Show(m ? "\uF781" : "\uE720", m ? "Microphone off" : "Microphone on", -1);
    }
}

// Volume / brightness / battery moments shown in the notch instead of a separate pop-up.
static class Osd
{
    public static event Action<string, string, double> Shown;   // glyph, label, level 0..1 (-1 = none)
    public static event Action<OsdAct, int> Acted; public static void Play(OsdAct a, int ms) { if (Acted != null) Acted(a, ms); }
    static double lastVol = -1; static bool lastMute; static bool lastPlugged; static bool lowWarned;
    static readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

    public static void Show(string glyph, string label, double level) { if (Shown != null) Shown(glyph, label, level); }

    public static void Start()
    {
        lastPlugged = WF.SystemInformation.PowerStatus.PowerLineStatus == WF.PowerLineStatus.Online;
        Audio.Changed += VolumeChanged;
        Audio.WatchDefault();
        Outputs.Start(); poll.Tick += (s, e) => { if (!Outputs.Listening) Audio.WatchDefault(); Battery(); }; poll.Start();
        try
        {
            var w = new ManagementEventWatcher(new ManagementScope(@"root\WMI"), new EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
            w.EventArrived += (s, e) =>
            {
                int b = Convert.ToInt32(e.NewEvent["Brightness"]);
                App.UI.BeginInvoke(new Action(() => { if (Settings.Osd) Show("\uE706", "Brightness", b / 100.0); }));
            };
            w.Start();
        }
        catch (Exception) { }   // desktop monitor without WMI brightness
    }

    static void VolumeChanged()
    {
        double v; bool m;
        try { v = Math.Round(Audio.Volume, 2); m = Audio.Muted; } catch (Exception) { return; }
        if (lastVol >= 0 && (v != lastVol || m != lastMute) && Settings.Osd && !Outputs.Moving)
            Show(m ? "\uE74F" : v < 0.34 ? "\uE993" : v < 0.67 ? "\uE994" : "\uE995", m ? "Muted" : "Volume", m ? 0 : v);
        lastVol = v; lastMute = m;
    }

    [StructLayout(LayoutKind.Sequential)] struct Power { public byte Line, Flag, Percent, Saver; public int Left, Full; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power p);
    // Windows 11 can save energy on the charger too, and then the old question above still answers "off". This signal knows; Windows calls it once straight away.
    delegate uint SaverSays(IntPtr context, uint type, IntPtr setting); [StructLayout(LayoutKind.Sequential)] struct Subscribe { public SaverSays Call; public IntPtr Context; }
    [DllImport("powrprof.dll")] static extern uint PowerSettingRegisterNotification(ref Guid setting, uint flags, ref Subscribe to, out IntPtr handle);
    static volatile int saverNow; static SaverSays saverSays; static IntPtr saverHandle;
    public static bool Saver { get { WatchSaver(); Power p; return saverNow > 0 || GetSystemPowerStatus(out p) && p.Saver == 1; } }
    static void WatchSaver()
    {
        if (saverSays != null) return; saverSays = (c, t, d) => { if (d != IntPtr.Zero) saverNow = Marshal.ReadInt32(d, 20); return 0; };   // the value sits after the 16-byte id and its length
        try { var id = new Guid("550E8400-E29B-41D4-A716-446655440000"); var to = new Subscribe { Call = saverSays }; PowerSettingRegisterNotification(ref id, 2, ref to, out saverHandle); } catch (EntryPointNotFoundException) { }
    }
    static bool? lastSaver;
    static void Battery()
    {
        var ps = WF.SystemInformation.PowerStatus;
        if (ps.BatteryChargeStatus.HasFlag(WF.BatteryChargeStatus.NoSystemBattery)) return;
        bool plugged = ps.PowerLineStatus == WF.PowerLineStatus.Online;
        int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
        if (plugged != lastPlugged) { Show(plugged ? "\uEBB5" : "\uEBA7", (plugged ? "Charging · " : "On battery · ") + pct + "%", ps.BatteryLifePercent); lastPlugged = plugged; }
        if (!plugged && pct <= 15 && !lowWarned) { lowWarned = true; Show("\uEBA0", "Low battery · " + pct + "%", ps.BatteryLifePercent); System.Media.SystemSounds.Exclamation.Play(); }
        if (plugged || pct > 20) lowWarned = false;
        bool saver = Saver; if (lastSaver != null && lastSaver != saver && Settings.Bool("saver.on", true)) Show("\uEC0A", saver ? "Energy saver on" : "Energy saver off", -1); lastSaver = saver;
    }
}
