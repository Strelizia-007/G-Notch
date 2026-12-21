using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

// Camera / microphone in use: Windows records every app's use in the privacy "consent store"; an entry whose
// LastUsedTimeStop is 0 is using it right now. Read every 2 s (a few small registry keys).
static class Privacy
{
    public static bool Camera, Mic;
    const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    public static bool Refresh()
    {
        bool cam = InUse("webcam"), mic = InUse("microphone"), changed = cam != Camera || mic != Mic;
        Camera = cam; Mic = mic; return changed;
    }

    static bool InUse(string what)
    {
        try { using (var k = Registry.CurrentUser.OpenSubKey(Store + what)) return k != null && Any(k, 0); }
        catch (Exception) { return false; }
    }

    // apps sit directly under the key; desktop apps one level down under NonPackaged
    static bool Any(RegistryKey k, int depth)
    {
        foreach (var name in k.GetSubKeyNames())
            using (var s = k.OpenSubKey(name))
            {
                if (s == null) continue;
                object start = s.GetValue("LastUsedTimeStart"), stop = s.GetValue("LastUsedTimeStop");
                if (start != null && Convert.ToInt64(start) > 0 && stop != null && Convert.ToInt64(stop) == 0) return true;
                if (depth == 0 && Any(s, 1)) return true;
            }
        return false;
    }
}

// Next meeting: from Windows' calendar (accounts added in Windows) and, if you paste one in the settings, a calendar
// address (.ics, the "secret address" Google Calendar and Outlook give). Read every 10 minutes.
static class Meetings
{
    public class Event { public string Title; public DateTime Start; }
    public static Event Next;   // the next one starting within the next 12 hours, or null
    static DateTime lastRead = DateTime.MinValue;

    public static async Task RefreshIfOld()
    {
        if (DateTime.Now - lastRead < TimeSpan.FromMinutes(10)) return;
        lastRead = DateTime.Now;
        var all = new List<Event>();
        try
        {
            var store = await WinRt.Run(Windows.ApplicationModel.Appointments.AppointmentManager.RequestStoreAsync(Windows.ApplicationModel.Appointments.AppointmentStoreAccessType.AllCalendarsReadOnly));
            var list = await WinRt.Run(store.FindAppointmentsAsync(DateTimeOffset.Now.AddMinutes(-10), TimeSpan.FromHours(12)));
            foreach (var a in list) if (!a.AllDay) all.Add(new Event { Title = a.Subject, Start = a.StartTime.LocalDateTime });
        }
        catch (Exception e) { App.Log("calendar: " + e.Message); }
        string ics = Settings.Get("meet.ics", "").Trim();
        if (ics.StartsWith("webcal://")) ics = "https://" + ics.Substring(9);
        if (ics.StartsWith("https://"))
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }) all.AddRange(ParseIcs(await http.GetStringAsync(ics)));
            }
            catch (Exception e) { App.Log("calendar link: " + e.Message); }
        var now = DateTime.Now;
        Next = all.Where(e => e.Start > now.AddMinutes(-5) && e.Start < now.AddHours(12)).OrderBy(e => e.Start).FirstOrDefault();
    }

    public static void Reset() { lastRead = DateTime.MinValue; }

    // Timed events only (DTSTART with a time). UTC ("...Z") is converted; other times are taken as local.
    // shortcut: repeating events (RRULE) count only on their first date, and TZID zones are read as local time; use a full iCal library if that matters
    internal static List<Event> ParseIcs(string text)
    {
        var res = new List<Event>();
        var lines = text.Replace("\r\n ", "").Replace("\n ", "").Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);   // unfold long lines
        string title = null, start = null;
        foreach (var l in lines)
        {
            if (l == "BEGIN:VEVENT") { title = null; start = null; }
            else if (l.StartsWith("SUMMARY")) title = l.Substring(l.IndexOf(':') + 1).Replace("\\,", ",").Replace("\\;", ";");
            else if (l.StartsWith("DTSTART")) start = l.Substring(l.IndexOf(':') + 1);
            else if (l == "END:VEVENT" && start != null && start.Length >= 15)
            {
                DateTime t;
                bool utc = start.EndsWith("Z");
                if (DateTime.TryParseExact(start.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
                    res.Add(new Event { Title = title ?? "Meeting", Start = utc ? DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime() : t });
            }
        }
        return res;
    }
}

// Downloads: browsers write a download to Downloads\name.crdownload (Chrome, Edge) or name.part (Firefox) and rename it
// when done. A watcher on the folder sees both; while one is running the notch shows its name and size so far.
// shortcut: browsers don't say a download's total size to other apps, so there is no percentage, only MB so far; a browser extension would be needed for that
static class Downloads
{
    public static string Active;      // file being downloaded (without .crdownload / .part), or null
    public static long Bytes;
    public static event Action<string> Finished;
    static FileSystemWatcher watcher;
    static string activePath;
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    static bool Partial(string p) { return p.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".part", StringComparison.OrdinalIgnoreCase); }
    static string Clean(string p) { return Path.GetFileName(p.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ? p.Substring(0, p.Length - 5) : p.Substring(0, p.Length - 11)); }

    public static void Start()
    {
        if (!Directory.Exists(Dir)) return;
        watcher = new FileSystemWatcher(Dir) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.FileName };
        watcher.Created += (s, e) => { if (Partial(e.FullPath)) activePath = e.FullPath; };
        watcher.Renamed += (s, e) =>
        {
            if (Partial(e.FullPath)) { activePath = e.FullPath; return; }
            if (Partial(e.OldFullPath) && !e.Name.StartsWith("Unconfirmed", StringComparison.OrdinalIgnoreCase))
            {
                if (e.OldFullPath == activePath) activePath = null;
                var f = Finished; if (f != null) App.UI.BeginInvoke(new Action(() => f(e.Name)));
            }
        };
        watcher.Deleted += (s, e) => { if (e.FullPath == activePath) activePath = null; };   // cancelled
        watcher.EnableRaisingEvents = true;
    }

    // called once a second by the notch
    public static void Poll()
    {
        string p = activePath;
        if (p == null || !File.Exists(p)) { Active = null; Bytes = 0; return; }
        Active = Clean(p);
        try { Bytes = new FileInfo(p).Length; } catch (IOException) { }
    }
}

// Bluetooth headphones and earbuds: Windows keeps each hands-free device's battery level and whether it is
// connected as device properties. Read every 20 s off the UI thread through the SetupAPI (no extra permissions).
static class Earbuds
{
    public class Device { public string Name; public int Battery; public bool Connected; }
    public static List<Device> Now = new List<Device>();

    [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(IntPtr cls, string enumerator, IntPtr parent, uint flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint i, ref SP_DEVINFO_DATA d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA d, ref DEVPROPKEY key, out uint type, byte[] buf, int size, out int need, uint flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    static DEVPROPKEY Key(string g, uint pid) { return new DEVPROPKEY { fmtid = new Guid(g), pid = pid }; }
    static readonly DEVPROPKEY BatteryKey = Key("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
    static readonly DEVPROPKEY ConnectedKey = Key("83DA6326-97A6-4088-9453-A1923F573B29", 15);
    static readonly DEVPROPKEY NameKey = Key("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);   // DEVPKEY_Device_FriendlyName

    public static List<Device> Read()
    {
        var res = new List<Device>();
        IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, "BTHENUM", IntPtr.Zero, 0x2 | 0x4);   // DIGCF_PRESENT | DIGCF_ALLCLASSES
        if (set == new IntPtr(-1)) return res;
        try
        {
            var d = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
            {
                byte[] b = Prop(set, ref d, BatteryKey);
                if (b == null || b.Length < 1) continue;
                byte[] c = Prop(set, ref d, ConnectedKey), n = Prop(set, ref d, NameKey);
                string name = n == null ? "Headphones" : Encoding.Unicode.GetString(n).TrimEnd('\0');
                foreach (var tail in new[] { " Hands-Free AG", " Hands-Free", " Stereo" }) if (name.EndsWith(tail)) name = name.Substring(0, name.Length - tail.Length);
                res.Add(new Device { Name = name, Battery = b[0], Connected = c != null && c.Length > 0 && c[0] != 0 });
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return res;
    }

    static byte[] Prop(IntPtr set, ref SP_DEVINFO_DATA d, DEVPROPKEY k)
    {
        uint type; int need;
        var buf = new byte[512];
        return SetupDiGetDevicePropertyW(set, ref d, ref k, out type, buf, buf.Length, out need, 0) ? buf.Take(need).ToArray() : null;
    }
}
