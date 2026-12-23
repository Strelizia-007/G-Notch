using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

// Phone sharing: your phone opens a page from this PC over your own Wi-Fi (scan the code in the notch), sends photos and
// files to Downloads\From phone, and, if you allow it, controls music, the cursor and typing.
// Safety: off until you turn it on; listens on the Wi-Fi address only; answers only devices on the same network that know
// the secret in the code; takes only ordinary file types; every file is checked by Microsoft Defender before it appears.
// shortcut: plain http, so someone already on your Wi-Fi with special tools could read what is sent; needs a certificate every phone accepts to do better.
static class Phone
{
    public const int Port = 47616;
    public const string RuleName = "G-Notch phone sharing";
    static readonly string[] Allowed = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".heic", ".heif", ".bmp", ".mp4", ".mov", ".m4v", ".webm", ".mkv", ".3gp", ".mp3", ".m4a", ".wav", ".pdf", ".txt", ".docx", ".xlsx", ".pptx", ".csv", ".zip" };
    const long Biggest = 4L << 30;
    public static readonly string Folder = Path.Combine(Native.Downloads, "From phone");

    public static bool On { get { return Settings.Bool("phone.on", false); } }
    public static bool RemoteOn { get { return Settings.Bool("phone.remote", false); } }
    public static string Url = "", Problem = "";
    // Every phone that opened the page with the right code gets a pass of its own (a cookie), so one can be sent away while the others stay.
    public class Device { public string Pass, Name; public DateTime Seen; public bool Here { get { return DateTime.UtcNow - Seen < TimeSpan.FromSeconds(12); } } }
    static readonly List<Device> devices = new List<Device>();
    public static Device[] Devices { get { if (!On) return new Device[0]; lock (devices) return devices.Where(d => DateTime.UtcNow - d.Seen < TimeSpan.FromMinutes(10)).OrderByDescending(d => d.Here).ToArray(); } }
    public static bool Connected { get { return Devices.Any(d => d.Here); } }
    // The phone's pass ends at once, and the code changes: the page it still has open can't get back in without scanning the new one.
    public static void Disconnect(Device d) { lock (devices) devices.Remove(d); Settings.Set("phone.token", Http.Secret()); if (Changed != null) Changed(); }
    internal static string Kind(string agent) { agent = agent ?? ""; return agent.Contains("iPhone") ? "iPhone" : agent.Contains("iPad") ? "iPad" : agent.Contains("Android") ? "Android phone" : agent.Contains("Windows") || agent.Contains("Macintosh") ? "Computer" : "Device"; }
    static Device Known(Http.Req q)
    {
        string c; if (!q.Head.TryGetValue("Cookie", out c)) return null;
        var m = System.Text.RegularExpressions.Regex.Match(c, "(?:^|; )gn=([0-9a-f]{20})(?:;|$)"); if (!m.Success) return null;
        lock (devices) return devices.FirstOrDefault(d => Http.Same(d.Pass, m.Groups[1].Value));
    }
    static Device Welcome(Http.Req q)
    {
        string agent; q.Head.TryGetValue("User-Agent", out agent); string kind = Kind(agent), name = kind; Device d;
        lock (devices)
        {
            devices.RemoveAll(x => DateTime.UtcNow - x.Seen > TimeSpan.FromHours(12)); if (devices.Count >= 20) devices.RemoveAt(0);
            for (int i = 2; devices.Any(x => x.Name == name && DateTime.UtcNow - x.Seen < TimeSpan.FromMinutes(10)); i++) name = kind + " " + i;
            devices.Add(d = new Device { Pass = Http.Secret(), Name = name, Seen = DateTime.UtcNow });
        }
        App.UI.BeginInvoke(new Action(() => Notify.Own("germu.phone.on", name + " connected", "", Tuple.Create<string, Action>("Disconnect", () => Disconnect(d)))));
        return d;
    }
    public static event Action Changed;

    static Http srv; static IPAddress me, mask; static string token = "";
    static readonly object gate = new object();

    public static void Start()
    {
        Settings.Changed += Sync;
        NetworkChange.NetworkAddressChanged += (s, e) => App.UI.BeginInvoke(new Action(Sync));   // another Wi-Fi: a new address, so a new code
        Sync();
    }

    static void Sync()
    {
        lock (gate)
        {
            IPAddress at = null, m = null; if (On) Address(out at, out m);
            if (On && Settings.Get("phone.token", "").Length != 20) { Settings.Set("phone.token", Http.Secret()); return; }   // saving calls Sync again
            string t = Settings.Get("phone.token", "");
            if (Equals(at, me) && t == token && (srv != null) == (at != null)) return;
            if (srv != null) { srv.Stop(); srv = null; }
            me = at; mask = m; token = t; Url = ""; Problem = "";
            if (On && at == null) Problem = "This PC isn't connected to Wi-Fi";
            if (at != null)
                try { srv = new Http(at, Port, "phone", Answer); Url = "http://" + at + ":" + Port + "/" + token + "/"; }
                catch (SocketException e) { Problem = "Couldn't start: " + e.Message; App.Log("phone: " + e.Message); }
        }
        if (Changed != null) Changed();
    }
    public static void NewCode() { lock (devices) devices.Clear(); Settings.Set("phone.token", Http.Secret()); }

    // the address of the network this PC reaches the internet through (skips virtual adapters: they have no way out)
    static void Address(out IPAddress at, out IPAddress mask)
    {
        at = mask = null;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up).OrderBy(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1))
        {
            var p = n.GetIPProperties(); if (!p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
            var a = p.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork); if (a == null) continue;
            at = a.Address; mask = a.IPv4Mask; return;
        }
    }
    internal static bool SameNetwork(IPAddress a, IPAddress b, IPAddress mask)
    {
        byte[] x = a.GetAddressBytes(), y = b.GetAddressBytes(), m = mask.GetAddressBytes(); if (x.Length != 4 || y.Length != 4) return false;
        for (int i = 0; i < 4; i++) if ((x[i] & m[i]) != (y[i] & m[i])) return false; return true;
    }

    // ---- the page's requests (each on its own thread) ----
    static Http.Res Answer(Http.Req q, IPAddress from)
    {
        if (!SameNetwork(from, me, mask)) return Http.Res.No(403);
        var part = q.Path.Split(new[] { '/' }, 3); if (part.Length < 3) return Http.Res.No(404);
        var who = Known(q); bool fresh = who == null; if (fresh) { if (!Http.Same(part[1], token)) return Http.Res.No(404); who = Welcome(q); }
        bool first = fresh || !who.Here; who.Seen = DateTime.UtcNow; if (first) App.UI.BeginInvoke(new Action(() => { if (Changed != null) Changed(); }));
        var r = Reply(q, part[2], who); if (fresh) r.Extra += "Set-Cookie: gn=" + who.Pass + "; HttpOnly; SameSite=Lax; Path=/; Max-Age=43200\r\n"; return r;
    }
    static Http.Res Reply(Http.Req q, string what, Device who)
    {
        switch (q.Method + " " + what)
        {
            case "GET ": return new Http.Res { Body = File.ReadAllBytes(Path.Combine(Wallpaper.Root, "phone", "index.html")), Type = "text/html; charset=utf-8",
                Extra = "Content-Security-Policy: default-src 'self' 'unsafe-inline' data: blob:; frame-ancestors 'none'\r\n" };
            case "GET state": return Http.Res.Of(State(), "application/json");
            case "GET art": var art = Media.ArtBytes; return art == null ? Http.Res.No(404) : new Http.Res { Body = art, Type = "image/jpeg" };
            case "GET card": var pic = card; return pic == null ? Http.Res.No(404) : new Http.Res { Body = pic, Type = "image/png" };
            case "POST begin": App.UI.BeginInvoke(new Action(() => PhoneFx.Play(null))); return new Http.Res();
            case "POST up": return Take(q, who);
            case "POST do": return RemoteOn ? Do(q.Text()) : Http.Res.No(403);
        }
        return Http.Res.No(404);
    }

    // A picture for the phone: its page finds it the next time it asks, and it is forgotten after ten minutes.
    static volatile byte[] card; static long cardAt;
    public static void Give(byte[] png) { card = png; cardAt = DateTime.UtcNow.Ticks; var mine = png; System.Threading.Tasks.Task.Delay(TimeSpan.FromMinutes(10)).ContinueWith(t => { if (card == mine) card = null; }); }
    static string State()
    {
        double vol = 0; try { vol = Audio.Volume; } catch (Exception) { }
        var art = Media.ArtBytes;
        return new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
            { "on", Media.HasSession }, { "title", Media.Title }, { "artist", Media.Artist }, { "playing", Media.Playing }, { "art", art == null ? 0 : art.Length }, { "vol", vol }, { "card", card == null ? "" : cardAt.ToString() },
            { "remote", RemoteOn }, { "fx", PhoneFx.Chosen }, { "zone", Settings.Num("phone.zone", 60) }, { "color", Hex(Theme.Accent) } });
    }
    static string Hex(System.Windows.Media.Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

    static Http.Res Take(Http.Req q, Device who)
    {
        string name = CleanName(q.Q("name")); int left = 0; int.TryParse(q.Q("left"), out left);
        if (name == null) return Http.Res.No(415);
        if (q.Length <= 0 || q.Length > Biggest) return Http.Res.No(413);
        Directory.CreateDirectory(Folder);
        if (new DriveInfo(Path.GetPathRoot(Folder)).AvailableFreeSpace < q.Length + (1L << 30)) return Http.Res.No(507);   // never fills the disk
        string part = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".gnotch-part");
        try
        {
            using (var f = File.Create(part))
            {
                var buf = new byte[81920]; long need = q.Length;
                while (need > 0) { int n = q.In.Read(buf, 0, (int)Math.Min(buf.Length, need)); if (n <= 0) throw new IOException("the phone stopped sending"); f.Write(buf, 0, n); need -= n; who.Seen = DateTime.UtcNow; lock (devices) if (!devices.Contains(who)) throw new IOException("this phone was disconnected"); }
            }
            q.Length = 0;
            if (!Wallpaper.Clean(part)) { File.Delete(part); App.UI.BeginInvoke(new Action(() => Osd.Show("\uE7BA", "Blocked by Defender: " + name, -1))); return Http.Res.No(422); }
            string to; lock (gate) { to = Free(Path.Combine(Folder, name)); File.Move(part, to); }
            var pic = Thumb(to);
            App.UI.BeginInvoke(new Action(() => { PhoneFx.Land(pic, Path.GetFileName(to), left); Shelf.Put(to); }));
            return new Http.Res();
        }
        catch (Exception) { try { File.Delete(part); } catch (IOException) { } throw; }
    }

    // A name Windows accepts and that can't leave the folder; null when it isn't an ordinary file type.
    internal static string CleanName(string n)
    {
        n = new string((n ?? "").Select(c => c < 32 || Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
        string ext = n.Contains('.') ? n.Substring(n.LastIndexOf('.')).ToLowerInvariant() : ""; if (!Allowed.Contains(ext)) return null;
        string stem = n.Substring(0, n.Length - ext.Length).Trim(' ', '.'); if (stem.Length > 100) stem = stem.Substring(0, 100);
        if (stem.Length == 0 || System.Text.RegularExpressions.Regex.IsMatch(stem, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) stem = "Phone " + stem;
        return stem + ext;
    }
    internal static string Free(string p) { string d = Path.GetDirectoryName(p), s = Path.GetFileNameWithoutExtension(p), e = Path.GetExtension(p); for (int i = 2; File.Exists(p); i++) p = Path.Combine(d, s + " (" + i + ")" + e); return p; }
    static BitmapSource Thumb(string f)
    {
        try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 900; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); return b; }
        catch (Exception) { return null; }   // a video, a document, or a picture type Windows can't open: the effect draws a plain card
    }

    // ---- remote ----
    [StructLayout(LayoutKind.Sequential)] struct KEY { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSE { public int dx, dy; public int data; public uint flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct IN { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEY k; [FieldOffset(8)] public MOUSE m; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] a, int size);
    static void Mouse(uint flags, int dx, int dy, int data) { SendInput(1, new[] { new IN { type = 0, m = new MOUSE { flags = flags, dx = dx, dy = dy, data = data } } }, Marshal.SizeOf(typeof(IN))); }
    static void Key(ushort vk, char ch)
    {
        var a = new IN { type = 1, k = new KEY { vk = vk, scan = vk == 0 ? (ushort)ch : (ushort)0, flags = vk == 0 ? 4u : 0u } }; var b = a; b.k.flags |= 2;   // 4: a character rather than a key, 2: let go
        SendInput(2, new[] { a, b }, Marshal.SizeOf(typeof(IN)));
    }
    static readonly Dictionary<string, ushort> Keys = new Dictionary<string, ushort> { { "Enter", 13 }, { "Backspace", 8 }, { "Escape", 27 }, { "Tab", 9 }, { "ArrowLeft", 37 }, { "ArrowUp", 38 }, { "ArrowRight", 39 }, { "ArrowDown", 40 } };

    // "play", "next", "prev", "vol 0.4", "move 3 -5", "click", "rclick", "scroll -40", "text hello", "key Enter"
    static Http.Res Do(string cmd)
    {
        int i = cmd.IndexOf(' '); string what = i < 0 ? cmd : cmd.Substring(0, i), arg = i < 0 ? "" : cmd.Substring(i + 1);
        Func<string, double> num = s => { double d; return double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) && Math.Abs(d) < 4000 ? d : 0; };
        ushort vk;
        switch (what)
        {
            case "play": App.UI.BeginInvoke(new Action(Media.PlayPause)); break;
            case "next": App.UI.BeginInvoke(new Action(Media.Next)); break;
            case "prev": App.UI.BeginInvoke(new Action(Media.Previous)); break;
            case "vol": App.UI.BeginInvoke(new Action(() => Audio.Volume = num(arg))); break;
            case "move": var xy = arg.Split(' '); if (xy.Length == 2) Mouse(1, (int)num(xy[0]), (int)num(xy[1]), 0); break;
            case "click": Mouse(2, 0, 0, 0); Mouse(4, 0, 0, 0); break;
            case "rclick": Mouse(8, 0, 0, 0); Mouse(16, 0, 0, 0); break;
            case "scroll": Mouse(0x800, 0, 0, (int)num(arg)); break;
            case "text": foreach (char c in arg.Length > 500 ? arg.Substring(0, 500) : arg) if (c >= 32) Key(0, c); break;
            case "key": if (Keys.TryGetValue(arg, out vk)) Key(vk, '\0'); break;
            default: return Http.Res.No(400);
        }
        return new Http.Res();
    }

    // ---- Windows Firewall: one rule, only for G-Notch, only on private networks, only from the same network ----
    public static bool Allowed_()
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules"))
                return k != null && k.GetValueNames().Any(n => { var v = k.GetValue(n) as string; return v != null && v.Contains("Name=" + RuleName + "|") && v.Contains("Active=TRUE"); });
        }
        catch (Exception) { return false; }
    }
    // Windows asks you for permission in its own window
    public static void Allow(bool on)
    {
        string exe = Process.GetCurrentProcess().MainModule.FileName.Replace("'", "''");
        string cmd = "Get-NetFirewallRule -DisplayName '" + RuleName + "' -ErrorAction SilentlyContinue | Remove-NetFirewallRule;"
            + (on ? "New-NetFirewallRule -DisplayName '" + RuleName + "' -Direction Inbound -Action Allow -Program '" + exe + "' -Protocol TCP -LocalPort " + Port + " -Profile Private -RemoteAddress LocalSubnet" : "");
        Admin.Run(cmd);
    }
    // Has Windows marked this Wi-Fi as Public? Then its firewall keeps phones out whatever the rule says.
    public static bool PublicNetwork()
    {
        try
        {
            var mgr = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
            var nets = (System.Collections.IEnumerable)mgr.GetType().InvokeMember("GetNetworks", System.Reflection.BindingFlags.InvokeMethod, null, mgr, new object[] { 1 });
            foreach (var n in nets) { if (!(bool)n.GetType().InvokeMember("IsConnectedToInternet", System.Reflection.BindingFlags.GetProperty, null, n, null)) continue; return (int)Convert.ToInt32(n.GetType().InvokeMember("GetCategory", System.Reflection.BindingFlags.InvokeMethod, null, n, null)) == 0; }
        }
        catch (Exception e) { App.Log("phone: network kind: " + e.Message); }
        return false;
    }
}
