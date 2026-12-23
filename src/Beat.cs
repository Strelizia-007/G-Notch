using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// The music's beat for the desktop page and the notch's four bars. Germu listens to the speakers' output itself (WASAPI loopback: a copy of what is being played, nothing
// is recorded or stored), measures 20 frequency bands 40 times a second and streams just those 20 numbers to the page
// over a connection that only this PC can open. It listens only while music plays and the page or the bars are on screen.
static class Beat
{
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioClient
    {
        [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint n);
        [PreserveSig] int GetStreamLatency(out long t);
        [PreserveSig] int GetCurrentPadding(out uint n);
        [PreserveSig] int IsFormatSupported(int share, IntPtr format, IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long def, out long min);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, IntPtr pos, IntPtr qpc);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }

    public const int Bands = 20;
    const int N = 2048;                       // samples per look: 43 ms at 48 kHz
    static readonly string token = Guid.NewGuid().ToString("N");   // only the page knows the address
    static readonly List<NetworkStream> pages = new List<NetworkStream>();
    static readonly AutoResetEvent wake = new AutoResetEvent(false);
    public static string Url = "";            // for scene.js

    public static void Start()
    {
        try
        {
            var srv = new TcpListener(IPAddress.Loopback, 0); srv.Start();
            Url = "http://127.0.0.1:" + ((IPEndPoint)srv.LocalEndpoint).Port + "/" + token;
            new Thread(() => { while (true) try { Accept(srv.AcceptTcpClient()); } catch (Exception) { Thread.Sleep(200); } }) { IsBackground = true, Name = "beat-server" }.Start();
            new Thread(Listen) { IsBackground = true, Name = "beat" }.Start();
            Media.Changed += () => wake.Set();
        }
        catch (Exception e) { App.Log("beat: " + e.Message); }   // the page falls back to a steady beat
    }

    static void Accept(TcpClient c)
    {
        c.NoDelay = true;
        var s = c.GetStream(); s.ReadTimeout = 1000; s.WriteTimeout = 500;
        var buf = new byte[2048]; int n = s.Read(buf, 0, buf.Length);
        if (!Encoding.ASCII.GetString(buf, 0, n).StartsWith("GET /" + token + " ")) { c.Close(); return; }
        var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\n\r\n: hi\n\n");
        s.Write(head, 0, head.Length);
        lock (pages) pages.Add(s);
        wake.Set();
    }

    static void Listen()
    {
        while (true)
        {
            wake.WaitOne();
            while (Wanted())
            {
                try { Capture(); }
                catch (Exception e) { App.Log("beat: " + e.Message); }
                if (Wanted()) Thread.Sleep(1000);   // the output device changed: open the new one
            }
        }
    }
    static int watchers; static volatile int[] latest; static volatile int latestAt;
    // for widgets that show all twenty bands: +1 when one begins to look, -1 when it stops
    public static void Watch(int by) { if (Interlocked.Add(ref watchers, by) > 0) wake.Set(); }
    public static bool Hear(int[] to) { var l = latest; if (l == null || Environment.TickCount - latestAt > 500) return false; Array.Copy(l, to, Math.Min(l.Length, to.Length)); return true; }
    static bool Wanted() { return Media.Playing && (notch || watchers > 0 || Page()); }
    static bool Page() { lock (pages) if (pages.Count == 0) return false; return Settings.Get("music.tpl", "off") != "off"; }

    // ---- the notch's bars: bass on the left, high notes on the right ----
    static volatile bool notch;
    static readonly Meter meter = new Meter();
    static int heardAt;
    public static bool Notch { set { if (value == notch) return; notch = value; if (value) wake.Set(); } }
    // Moves the bars (0..1) to the sound since the last look; false when there is no sound to follow.
    public static bool Bars(double[] bars) { if (Environment.TickCount - heardAt > 500) return false; meter.Take(bars); return true; }

    // Each quarter of the notes is stretched over its own recent range, so a quiet song and a loud one both fill the bars.
    internal class Meter
    {
        readonly double[] lo = { 99, 99, 99, 99 }, hi = new double[4], top = new double[4];
        public void Hear(int[] v, double seconds)
        {
            lock (top)
                for (int i = 0; i < 4; i++)
                {
                    double x = 0; for (int b = i * 5; b < i * 5 + 5; b++) x += v[b] / 5.0;
                    lo[i] = Math.Min(x, lo[i] + 8 * seconds); hi[i] = Math.Max(x, hi[i] - 8 * seconds);
                    top[i] = Math.Max(top[i], Math.Pow(Math.Max(0, (x - lo[i]) / Math.Max(12, hi[i] - lo[i])), 1.5));
                }
        }
        // up at once, down softly: a beat between two looks is never missed
        public void Take(double[] bars) { lock (top) for (int i = 0; i < 4; i++) { bars[i] = Math.Max(top[i], bars[i] * 0.62); top[i] = 0; } }
    }

    static void Capture()
    {
        var client = (IAudioClient)Audio.Speakers(typeof(IAudioClient).GUID);
        if (client == null) return;
        IntPtr fmt; Check(client.GetMixFormat(out fmt));
        int channels = Marshal.ReadInt16(fmt, 2), rate = Marshal.ReadInt32(fmt, 4), bits = Marshal.ReadInt16(fmt, 14);
        try
        {
            if (bits != 32) throw new InvalidOperationException("sound format is " + bits + "-bit");   // Windows mixes in 32-bit float
            Check(client.Initialize(0, 0x20000, 2000000, 0, fmt, IntPtr.Zero));   // shared, LOOPBACK, 200 ms
            object o; var iid = typeof(IAudioCaptureClient).GUID; Check(client.GetService(ref iid, out o));
            var cap = (IAudioCaptureClient)o;
            Check(client.Start());
            var ring = new float[N]; int at = 0; var block = new float[0]; int quiet = 0;
            while (Wanted())
            {
                int step = Page() ? 25 : 40; Thread.Sleep(step);   // the bars alone need less
                uint frames; bool any = false; Check(cap.GetNextPacketSize(out frames));
                while (frames > 0)
                {
                    IntPtr data; uint flags; Check(cap.GetBuffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero));
                    int len = (int)frames * channels; if (block.Length < len) block = new float[len];
                    if ((flags & 2) != 0) Array.Clear(block, 0, len); else { Marshal.Copy(data, block, 0, len); any = true; }   // 2 = silent
                    for (int i = 0; i < len; i += channels) { ring[at] = channels > 1 ? (block[i] + block[i + 1]) / 2 : block[i]; at = (at + 1) % N; }
                    Check(cap.ReleaseBuffer(frames)); Check(cap.GetNextPacketSize(out frames));
                }
                quiet = any ? 0 : quiet + 1;
                if (quiet == 1) Array.Clear(ring, 0, N);
                if (quiet > 3000 / step) return;                   // 3 s without sound while a song plays: it may be on another output now
                if (quiet > 1) continue;
                var x = new double[N]; for (int i = 0; i < N; i++) x[i] = ring[(at + i) % N];
                var now = Levels(x, rate);
                if (watchers > 0) { latest = now; latestAt = Environment.TickCount; }
                if (notch) { meter.Hear(now, step / 1000.0); heardAt = Environment.TickCount; }
                Send(now);
            }
        }
        finally { Marshal.FreeCoTaskMem(fmt); client.Stop(); Marshal.ReleaseComObject(client); }
    }
    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    // 0..99 for each of 20 bands, evenly spaced to the ear from 40 Hz to 10 kHz
    internal static int[] Levels(double[] x, int rate)
    {
        int n = x.Length; var re = new double[n]; var im = new double[n];
        int bitsN = (int)Math.Round(Math.Log(n, 2));
        for (int i = 0; i < n; i++)
        {
            int r = 0; for (int b = 0; b < bitsN; b++) if ((i >> b & 1) != 0) r |= 1 << (bitsN - 1 - b);
            re[r] = x[i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1)));   // Hann window
        }
        for (int size = 2; size <= n; size *= 2)
        {
            double a = -2 * Math.PI / size, wr = Math.Cos(a), wi = Math.Sin(a);
            for (int s = 0; s < n; s += size)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < size / 2; k++)
                {
                    int p = s + k, q = p + size / 2;
                    double tr = re[q] * cr - im[q] * ci, ti = re[q] * ci + im[q] * cr;
                    re[q] = re[p] - tr; im[q] = im[p] - ti; re[p] += tr; im[p] += ti;
                    double c2 = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = c2;
                }
            }
        }
        var res = new int[Bands];
        for (int b = 0; b < Bands; b++)
        {
            int lo = Math.Max(1, (int)(40 * Math.Pow(250, b / (double)Bands) * n / rate)), hi = Math.Max(lo + 1, (int)(40 * Math.Pow(250, (b + 1) / (double)Bands) * n / rate));
            double peak = 0; for (int k = lo; k < hi && k < n / 2; k++) peak = Math.Max(peak, Math.Sqrt(re[k] * re[k] + im[k] * im[k]) * 4 / n);
            double db = 20 * Math.Log10(peak + 1e-9) + b * 0.9;            // music gets quieter toward the high notes: lift them
            res[b] = (int)Math.Max(0, Math.Min(99, (db + 50) / 50 * 99));   // -50 dB .. 0 dB
        }
        return res;
    }

    static void Send(int[] v)
    {
        var b = Encoding.ASCII.GetBytes("data: [" + string.Join(",", v) + "]\n\n");
        lock (pages)
            foreach (var s in pages.ToList())
                try { s.Write(b, 0, b.Length); } catch (Exception) { pages.Remove(s); s.Close(); }   // page reloaded or closed
    }
}
