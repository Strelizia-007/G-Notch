using System;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.Devices.Radios;

// System switches behind the Control Center: volume (Core Audio), brightness (WMI), Wi-Fi/Bluetooth radios, dark mode.
static class Audio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { int EnumAudioEndpoints(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr props);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolumeCallback { [PreserveSig] int OnNotify(IntPtr data); }
    class Callback : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr data) { var h = Changed; if (h != null) App.UI.BeginInvoke(h); return 0; }   // arrives on an audio thread
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IAudioEndpointVolumeCallback cb); int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback cb); int GetChannelCount(out uint c);
        int SetMasterVolumeLevel(float l, ref Guid g); int SetMasterVolumeLevelScalar(float l, ref Guid g);
        int GetMasterVolumeLevel(out float l); int GetMasterVolumeLevelScalar(out float l);
        int SetChannelVolumeLevel(uint c, float l, ref Guid g); int SetChannelVolumeLevelScalar(uint c, float l, ref Guid g);
        int GetChannelVolumeLevel(uint c, out float l); int GetChannelVolumeLevelScalar(uint c, out float l);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    // Raised (on the UI thread) whenever volume or mute changes on the default speakers, from any app or key.
    public static event Action Changed;
    static readonly Callback callback = new Callback();
    static IAudioEndpointVolume cached; static string cachedId;

    static IAudioEndpointVolume Endpoint() { if (cached == null) WatchDefault(); return cached; }

    // speakers just unplugged answer with an error until WatchDefault has seen it: that must not keep the notch from opening
    static void Ask(Action<IAudioEndpointVolume> what) { var e = Endpoint(); if (e != null) try { what(e); } catch (COMException) { cached = null; } }

    // Call every few seconds: if the default output changed (headphones plugged in), move the change listener to it.
    public static void WatchDefault()
    {
        string id; var ep = Open(0, 1, out id);   // eRender, eMultimedia
        if (id == cachedId && (cached != null || ep == null)) return;   // still no speakers: telling the listeners would make them ask again, without end
        if (cached != null) try { cached.UnregisterControlChangeNotify(callback); } catch (Exception) { }
        cached = ep; cachedId = id;
        if (cached != null) try { cached.RegisterControlChangeNotify(callback); } catch (Exception e) { App.Log("volume listener: " + e.Message); }
        if (Changed != null) Changed();
    }

    // the default speakers as another audio interface (Beat's loopback capture), or null
    internal static object Speakers(Guid iid) { return Point(0, iid); }
    internal static object Point(int flow, Guid iid)   // 0: what is played, 1: the microphone
    {
        IMMDevice dev; object o;
        return ((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(flow, 1, out dev) == 0 && dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? o : null;
    }

    static IAudioEndpointVolume Open(int flow, int role) { string id; return Open(flow, role, out id); }
    static IAudioEndpointVolume Open(int flow, int role, out string id)
    {
        id = null;
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice dev;
        if (en.GetDefaultAudioEndpoint(flow, role, out dev) != 0) return null;
        dev.GetId(out id);
        var iid = typeof(IAudioEndpointVolume).GUID; object o;
        return dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? (IAudioEndpointVolume)o : null;
    }

    public static bool CaptureMuted   // default microphone (eCapture, eCommunications)
    {
        get { var e = Open(1, 2); bool m = false; if (e != null) e.GetMute(out m); return m; }
        set { var e = Open(1, 2); var g = Guid.Empty; if (e != null) e.SetMute(value, ref g); }
    }

    public static double Volume
    {
        get { float v = 0; Ask(e => e.GetMasterVolumeLevelScalar(out v)); return v; }
        set { var g = Guid.Empty; Ask(e => { e.SetMasterVolumeLevelScalar((float)Math.Max(0, Math.Min(1, value)), ref g); e.SetMute(false, ref g); }); }
    }

    public static bool Muted
    {
        get { bool m = false; Ask(e => e.GetMute(out m)); return m; }
        set { var g = Guid.Empty; Ask(e => e.SetMute(value, ref g)); }
    }
}

static class Brightness
{
    // Laptop panels only; external monitors don't expose WmiMonitorBrightness (returns -1 then).
    public static int Get()
    {
        try
        {
            using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (ManagementObject o in s.Get()) return (byte)o["CurrentBrightness"];
        }
        catch (Exception) { }
        return -1;
    }

    public static void Set(int percent)
    {
        try
        {
            using (var c = new ManagementClass(@"root\WMI", "WmiMonitorBrightnessMethods", null))
                foreach (ManagementObject o in c.GetInstances()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(0, Math.Min(100, percent)) });
        }
        catch (Exception e) { App.Log("brightness: " + e.Message); }
    }
}

static class Radios
{
    public static async Task<Radio> Find(RadioKind kind)
    {
        try
        {
            await WinRt.Run(Radio.RequestAccessAsync());
            var all = await WinRt.Run(Radio.GetRadiosAsync());
            return all.FirstOrDefault(r => r.Kind == kind);
        }
        catch (Exception e) { App.Log("radios: " + e.Message); return null; }
    }

    public static async Task<bool> Set(Radio r, bool on)
    {
        if (r == null) return false;
        var res = await WinRt.Run(r.SetStateAsync(on ? RadioState.On : RadioState.Off));
        return res == RadioAccessStatus.Allowed;
    }
}

// Windows power mode (Settings > System > Power): the same overlay schemes the Settings slider uses.
static class PowerMode
{
    [DllImport("powrprof.dll")] static extern uint PowerGetActualOverlayScheme(out Guid g);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid g);
    static readonly Guid[] Modes = { new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new Guid("ded574b5-45a0-4f42-8737-46345c09c238") };
    static readonly string[] Names = { "Efficiency", "Balanced", "Performance" };

    public static int Current { get { Guid g; try { if (PowerGetActualOverlayScheme(out g) == 0) { int i = Array.IndexOf(Modes, g); return i < 0 ? 1 : i; } } catch (Exception) { } return 1; } }
    public static string Name(int i) { return Names[i]; }
    public static int Next()
    {
        int n = (Current + 1) % Modes.Length;
        try { PowerSetActiveOverlayScheme(Modes[n]); } catch (Exception e) { App.Log("power mode: " + e.Message); }
        return Current;
    }
}

static class SessionCmd
{
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    public static void Lock() { LockWorkStation(); }
    public static void Sleep() { System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false); }
}

static class DarkMode
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static bool On
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && Convert.ToInt32(k.GetValue("AppsUseLightTheme", 1)) == 0; }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                k.SetValue("AppsUseLightTheme", value ? 0 : 1, RegistryValueKind.DWord);
                k.SetValue("SystemUsesLightTheme", value ? 0 : 1, RegistryValueKind.DWord);
            }
            Native.BroadcastSettingChange("ImmersiveColorSet");
        }
    }
}
