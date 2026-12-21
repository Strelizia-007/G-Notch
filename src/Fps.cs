using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

// Frames per second of the game in front. Windows itself announces every picture a DirectX game finishes; reading that needs
// membership of Windows' "Performance Log Users" group, which G-Notch asks for once. Nothing is put into the game.
// shortcut: DirectX 9 to 12 only; Vulkan and OpenGL games show a dash. Reading those needs the graphics kernel's events, which are far more work to follow.
static class Fps
{
    const string Session = "G-Notch FPS", Group = "S-1-5-32-559";
    static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), D3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int StartTraceW(out ulong h, string name, IntPtr props);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int ControlTraceW(ulong h, string name, IntPtr props, uint code);
    [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong h, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr prm);
    [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr logfile);
    [DllImport("advapi32.dll")] static extern int ProcessTrace(ulong[] h, uint n, IntPtr from, IntPtr to);
    [DllImport("advapi32.dll")] static extern int CloseTrace(ulong h);
    delegate void OnEvent(IntPtr record);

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
    static int pid; static ulong session, reader; static IntPtr props, log; static OnEvent keep; static int count; static long first, last; static bool failed;

    // called every 2 s while a game is in front; "" when it is off or not allowed yet
    public static string Of(int game)
    {
        if (!On) { Offer(); return ""; }
        if (!Ready) return "";
        if (game != pid) { Stop(); if (game != 0) try { Start(game); } catch (Exception e) { failed = true; App.Log("fps: " + e.Message); } }
        if (failed || pid == 0) return "\u2013";
        int n; long a, z; lock (Session) { n = count; a = first; z = last; count = 0; }
        return Rate(n, a, z);
    }
    internal static string Rate(int n, long first, long last) { return n < 3 || last <= first ? "\u2013" : Math.Round((n - 1) * 1e7 / (last - first)).ToString("0"); }

    static IntPtr Zeroed(int size) { var p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i++) Marshal.WriteByte(p, i, 0); return p; }
    static void Start(int game)
    {
        failed = false; pid = game; count = 0; first = last = 0;
        const int size = 120 + 256;   // EVENT_TRACE_PROPERTIES and room for the name
        props = Zeroed(size); Marshal.WriteInt32(props, 0, size); Marshal.WriteInt32(props, 40, 1); Marshal.WriteInt32(props, 44, 0x20000); Marshal.WriteInt32(props, 64, 0x100); Marshal.WriteInt32(props, 68, 1); Marshal.WriteInt32(props, 116, 120);
        int r = StartTraceW(out session, Session, props);
        if (r == 183) { ControlTraceW(0, Session, props, 1); Marshal.WriteInt32(props, 0, size); r = StartTraceW(out session, Session, props); }   // left over from a crash
        if (r != 0) { session = 0; throw new System.ComponentModel.Win32Exception(r); }
        Listen(Dxgi, 42, game); Listen(D3d9, 1, game);
        // EVENT_TRACE_LOGFILE: name of the session, live, one call per event
        log = Zeroed(448); Marshal.WriteIntPtr(log, 8, Marshal.StringToHGlobalUni(Session)); Marshal.WriteInt32(log, 28, 0x100 | 0x10000000); keep = Got; Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(keep));
        reader = OpenTraceW(log); if (reader == ulong.MaxValue) { int e = Marshal.GetLastWin32Error(); reader = 0; throw new System.ComponentModel.Win32Exception(e); }
        ulong h = reader; new Thread(() => ProcessTrace(new[] { h }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true, Name = "fps" }.Start();
    }
    // Windows itself drops everything but this one event of this one game, so it costs next to nothing
    static void Listen(Guid provider, short id, int game)
    {
        IntPtr ids = Zeroed(8), pids = Zeroed(4), f = Zeroed(32), p = Zeroed(48);
        try
        {
            Marshal.WriteByte(ids, 0, 1); Marshal.WriteInt16(ids, 2, 1); Marshal.WriteInt16(ids, 4, id); Marshal.WriteInt32(pids, 0, game);
            Marshal.WriteInt64(f, 0, ids.ToInt64()); Marshal.WriteInt32(f, 8, 6); Marshal.WriteInt32(f, 12, unchecked((int)0x80000200));     // only this event
            Marshal.WriteInt64(f, 16, pids.ToInt64()); Marshal.WriteInt32(f, 24, 4); Marshal.WriteInt32(f, 28, unchecked((int)0x80000004));   // only this program
            Marshal.WriteInt32(p, 0, 2); Marshal.WriteInt64(p, 32, f.ToInt64()); Marshal.WriteInt32(p, 40, 2);
            int r = EnableTraceEx2(session, ref provider, 1, 5, 0, 0, 0, p); if (r != 0) throw new System.ComponentModel.Win32Exception(r);
        }
        finally { foreach (var x in new[] { ids, pids, f, p }) Marshal.FreeHGlobal(x); }
    }
    static void Got(IntPtr e)
    {
        short id = Marshal.ReadInt16(e, 40); if (Marshal.ReadInt32(e, 12) != pid || id != 42 && id != 1) return;
        long at = Marshal.ReadInt64(e, 16); lock (Session) { if (count++ == 0) first = at; last = at; }
    }
    public static void Stop()
    {
        if (reader != 0) CloseTrace(reader); reader = 0;
        if (session != 0) ControlTraceW(session, null, props, 1); session = 0; pid = 0; failed = false;
        if (props != IntPtr.Zero) Marshal.FreeHGlobal(props); props = IntPtr.Zero;   // log and the callback stay: the reading thread may be on its last event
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
