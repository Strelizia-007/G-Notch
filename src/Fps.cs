using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

// Frames per second of the game in front. Windows itself announces every picture a DirectX game finishes; reading that needs
// membership of Windows' "Performance Log Users" group, which G-Notch asks for once. Nothing is put into the game.
// shortcut: DirectX 9 to 12 only; Vulkan and OpenGL games show a dash. Reading those needs the graphics kernel's events, which are far more work to follow.
static class Fps
{
    const string Group = "S-1-5-32-559";
    static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), D3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    // ---- permission ----
    public static bool Ready { get { using (var me = WindowsIdentity.GetCurrent()) { foreach (var g in me.Groups) if (g.Value == Group) return true; return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator); } } }
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserGetLocalGroups(string server, string user, int level, int flags, out IntPtr buf, int max, out int read, out int total);
    [DllImport("netapi32.dll")] static extern int NetApiBufferFree(IntPtr b);
    // added to the group; Windows only hands it out at the next sign-in
    public static bool Granted
    {
        get
        {
            IntPtr b; int n, all; string who, want;
            try { using (var me = WindowsIdentity.GetCurrent()) who = me.Name; want = ((NTAccount)new SecurityIdentifier(Group).Translate(typeof(NTAccount))).Value; } catch (Exception) { return false; }
            want = want.Substring(want.LastIndexOf('\\') + 1);
            if (NetUserGetLocalGroups(null, who, 0, 0, out b, -1, out n, out all) != 0) return false;
            try { for (int i = 0; i < n; i++) if (Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * IntPtr.Size)) == want) return true; return false; } finally { NetApiBufferFree(b); }
        }
    }
    internal static string Command(bool on) { using (var me = WindowsIdentity.GetCurrent()) return (on ? "Add" : "Remove") + "-LocalGroupMember -SID '" + Group + "' -Member '" + me.User.Value + "' -ErrorAction SilentlyContinue;"; }
    public static bool On { get { return Settings.Bool("fps.on", false); } }
    // Off until you say yes, in the notch (asked when a game opens) or in the settings. Windows then asks once itself.
    public static void Switch(bool on) { Settings.Set("fps.on", on); if (!on) { Stop(); return; } if (!Ready && !Granted) Admin.Run(Command(true)); }
    static bool asked;
    static void Offer()
    {
        if (asked || Settings.Get("fps.on", "").Length > 0) return; asked = true;
        Notify.Own("germu.fps", "Count this game's frames per second?", "Only reads what Windows reports", Tuple.Create<string, Action>("Allow", () => { Switch(true); if (!Ready) Notify.Own("germu.fps", "Sign out and in again once", "Then the frame rate shows in games"); }), Tuple.Create<string, Action>("No", () => Switch(false)));
    }

    // ---- counting ----
    static int pid; static Etw live; static readonly object gate = new object(); static int count; static long first, last; static bool failed;

    // called every 2 s while a game is in front; "" when it is off or not allowed yet
    public static string Of(int game)
    {
        if (!On) { Offer(); return ""; }
        if (!Ready) return "";
        if (game != pid) { Stop(); if (game != 0) try { Start(game); } catch (Exception e) { failed = true; App.Log("fps: " + e.Message); } }
        if (failed || pid == 0) return "\u2013";
        int n; long a, z; lock (gate) { n = count; a = first; z = last; count = 0; }
        return Rate(n, a, z);
    }
    internal static string Rate(int n, long first, long last) { return n < 3 || last <= first ? "\u2013" : Math.Round((n - 1) * 1e7 / (last - first)).ToString("0"); }

    static void Start(int game)
    {
        failed = false; pid = game; count = 0; first = last = 0; live = new Etw("G-Notch FPS", Got); live.Add(Dxgi, game, 42); live.Add(D3d9, game, 1); live.Run();
    }
    static void Got(IntPtr e)
    {
        short id = Marshal.ReadInt16(e, 40); if (Marshal.ReadInt32(e, 12) != pid || id != 42 && id != 1) return;
        long at = Marshal.ReadInt64(e, 16); lock (gate) { if (count++ == 0) first = at; last = at; }
    }
    public static void Stop() { if (live != null) live.Dispose(); live = null; pid = 0; failed = false; }
}

// How much each program sends and receives, from Windows' own network events. Same permission as the frame rate; runs only while the Network page is open.
static class NetApps
{
    static Etw live; static readonly Dictionary<int, long> bytes = new Dictionary<int, long>(); static bool failed;
    public static void Start()
    {
        if (live != null || failed || !Fps.Ready) return; lock (bytes) bytes.Clear();
        try { live = new Etw("G-Notch network", Got); live.Add(new Guid("7DD42A49-5329-4832-8DFD-43D979153A88"), 0, 10, 11, 26, 27, 42, 43, 58, 59); live.Run(); }   // sent and received: TCP and UDP, IPv4 and IPv6
        catch (Exception e) { failed = true; Stop(); App.Log("network per app: " + e.Message); }
    }
    static void Got(IntPtr e)
    {
        if (Marshal.ReadInt16(e, 86) < 8) return; IntPtr data = Marshal.ReadIntPtr(e, 96); int pid = Marshal.ReadInt32(data, 0), size = Marshal.ReadInt32(data, 4);   // who, how many bytes
        long had; lock (bytes) { bytes.TryGetValue(pid, out had); bytes[pid] = had + size; }
    }
    // every program's bytes since Start
    public static Dictionary<int, long> Now() { lock (bytes) return new Dictionary<int, long>(bytes); }
    public static bool Failed { get { return failed; } }
    public static void Stop() { if (live != null) live.Dispose(); live = null; }
}

// Windows' live event stream (ETW): a session of our own that hears only the events asked for.
class Etw : IDisposable
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int StartTraceW(out ulong h, string name, IntPtr props);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int ControlTraceW(ulong h, string name, IntPtr props, uint code);
    [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong h, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr prm);
    [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr logfile);
    [DllImport("advapi32.dll")] static extern int ProcessTrace(ulong[] h, uint n, IntPtr from, IntPtr to);
    [DllImport("advapi32.dll")] static extern int CloseTrace(ulong h);
    delegate void OnEvent(IntPtr record);
    static readonly List<object> kept = new List<object>();   // the reading thread may be on its last event when a session ends: its callback stays
    readonly string name; readonly OnEvent got; ulong session, reader; IntPtr props;

    static IntPtr Zeroed(int size) { var p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i++) Marshal.WriteByte(p, i, 0); return p; }
    public Etw(string name, Action<IntPtr> got)
    {
        this.name = name; this.got = new OnEvent(got); kept.Add(this.got);
        const int size = 120 + 256;   // EVENT_TRACE_PROPERTIES and room for the name
        props = Zeroed(size); Marshal.WriteInt32(props, 0, size); Marshal.WriteInt32(props, 40, 1); Marshal.WriteInt32(props, 44, 0x20000); Marshal.WriteInt32(props, 64, 0x100); Marshal.WriteInt32(props, 68, 1); Marshal.WriteInt32(props, 116, 120);
        int r = StartTraceW(out session, name, props);
        if (r == 183) { ControlTraceW(0, name, props, 1); Marshal.WriteInt32(props, 0, size); r = StartTraceW(out session, name, props); }   // left over from a crash
        if (r != 0) { session = 0; throw new System.ComponentModel.Win32Exception(r); }
    }
    // Windows itself drops everything but these events (of this one program, if pid isn't 0), so it costs next to nothing
    public void Add(Guid provider, int pid, params short[] events)
    {
        IntPtr ids = Zeroed(4 + 2 * events.Length), pids = Zeroed(4), f = Zeroed(32), p = Zeroed(48);
        try
        {
            Marshal.WriteByte(ids, 0, 1); Marshal.WriteInt16(ids, 2, (short)events.Length); for (int i = 0; i < events.Length; i++) Marshal.WriteInt16(ids, 4 + 2 * i, events[i]); Marshal.WriteInt32(pids, 0, pid);
            Marshal.WriteInt64(f, 0, ids.ToInt64()); Marshal.WriteInt32(f, 8, 4 + 2 * events.Length); Marshal.WriteInt32(f, 12, unchecked((int)0x80000200));     // only these events
            Marshal.WriteInt64(f, 16, pids.ToInt64()); Marshal.WriteInt32(f, 24, 4); Marshal.WriteInt32(f, 28, unchecked((int)0x80000004));   // only this program
            Marshal.WriteInt32(p, 0, 2); Marshal.WriteInt64(p, 32, f.ToInt64()); Marshal.WriteInt32(p, 40, pid == 0 ? 1 : 2);
            int r = EnableTraceEx2(session, ref provider, 1, 5, 0, 0, 0, p); if (r != 0) throw new System.ComponentModel.Win32Exception(r);
        }
        catch (Exception) { Dispose(); throw; }
        finally { foreach (var x in new[] { ids, pids, f, p }) Marshal.FreeHGlobal(x); }
    }
    public void Run()
    {
        // EVENT_TRACE_LOGFILE: name of the session, live, one call per event
        var log = Zeroed(448); Marshal.WriteIntPtr(log, 8, Marshal.StringToHGlobalUni(name)); Marshal.WriteInt32(log, 28, 0x100 | 0x10000000); Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(got));
        reader = OpenTraceW(log); if (reader == ulong.MaxValue) { int e = Marshal.GetLastWin32Error(); reader = 0; Dispose(); throw new System.ComponentModel.Win32Exception(e); }
        ulong h = reader; new Thread(() => ProcessTrace(new[] { h }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true, Name = name }.Start();
    }
    public void Dispose()
    {
        if (reader != 0) CloseTrace(reader); reader = 0;
        if (session != 0) ControlTraceW(session, null, props, 1); session = 0;
        if (props != IntPtr.Zero) Marshal.FreeHGlobal(props); props = IntPtr.Zero;
    }
}

// One PowerShell line as administrator: Windows asks you first, in its own window.
static class Admin
{
    public static bool Run(string command, bool wait = false)
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            if (wait && p != null) p.WaitForExit(30000); return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }   // you said no
    }
}
