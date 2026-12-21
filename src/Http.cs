using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// A very small web server for the two things that talk to G-Notch: your phone (Phone.cs) and the Chrome helper (Liked.cs).
// One thread per connection, a few connections at most. Windows' own web server (http.sys) would need administrator rights.
class Http
{
    public class Req
    {
        public string Method, Path = "", Query = ""; public Stream In; public long Length;
        public readonly Dictionary<string, string> Head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Q(string key) { foreach (var p in Query.Split('&')) { int i = p.IndexOf('='); if (i > 0 && p.Substring(0, i) == key) return Uri.UnescapeDataString(p.Substring(i + 1).Replace('+', ' ')); } return ""; }
        // the whole body as text; anything longer than a small message is refused
        public string Text(int max = 16384)
        {
            if (Length > max) throw new IOException("message too long");
            var b = new byte[Length]; int n = 0; while (n < b.Length) { int k = In.Read(b, n, b.Length - n); if (k <= 0) throw new IOException("cut off"); n += k; }
            Length = 0; return Encoding.UTF8.GetString(b);
        }
    }
    public class Res
    {
        public int Code = 200; public string Type = "text/plain; charset=utf-8"; public byte[] Body = new byte[0]; public string Extra = "";
        public static Res Of(string text, string type) { return new Res { Body = Encoding.UTF8.GetBytes(text), Type = type }; }
        public static Res No(int code) { return new Res { Code = code }; }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetHandleInformation(IntPtr h, int mask, int flags);
    readonly TcpListener srv; readonly Func<Req, IPAddress, Res> answer; readonly string name; int open; volatile bool stopped;
    const int Most = 24;   // connections at once

    public Http(IPAddress at, int port, string name, Func<Req, IPAddress, Res> answer)
    {
        this.name = name; this.answer = answer;
        srv = new TcpListener(at, port); SetHandleInformation(srv.Server.Handle, 1, 0); srv.Start();   // not passed on to programs G-Notch starts: they would keep the port after it closes
        new Thread(Loop) { IsBackground = true, Name = name }.Start();
    }
    public void Stop() { stopped = true; srv.Stop(); }

    void Loop()
    {
        while (!stopped)
            try
            {
                var c = srv.AcceptTcpClient();
                if (Interlocked.Increment(ref open) > Most) { Interlocked.Decrement(ref open); c.Close(); continue; }
                new Thread(() => { try { Serve(c); } catch (Exception) { } finally { c.Close(); Interlocked.Decrement(ref open); } }) { IsBackground = true, Name = name }.Start();
            }
            catch (Exception) { if (!stopped) Thread.Sleep(200); }
    }

    // keeps answering on the same connection until the other side closes it or says nothing for 30 s
    void Serve(TcpClient c)
    {
        c.NoDelay = true; var s = new BufferedStream(c.GetStream(), 16384); c.ReceiveTimeout = 30000; c.SendTimeout = 10000;
        var from = ((IPEndPoint)c.Client.RemoteEndPoint).Address;
        while (!stopped)
        {
            var q = Read(s); if (q == null) return;
            Res r;
            try { r = answer(q, from); }
            catch (Exception e) { App.Log(name + ": " + e.Message); r = Res.No(500); }
            bool close = q.Length > 0;   // a body nobody read: the connection can't be reused
            var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + r.Code + (r.Code == 200 ? " OK" : " No") + "\r\nContent-Type: " + r.Type + "\r\nContent-Length: " + r.Body.Length
                + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n" + r.Extra + (close ? "Connection: close\r\n" : "") + "\r\n");
            var net = c.GetStream(); net.Write(h, 0, h.Length); net.Write(r.Body, 0, r.Body.Length);
            if (close) return;
        }
    }

    internal static Req Read(Stream s)
    {
        var sb = new StringBuilder(); int b;
        while ((b = s.ReadByte()) >= 0) { sb.Append((char)b); if (sb.Length > 16384) return null; if (b == '\n' && sb.Length >= 4 && sb[sb.Length - 3] == '\n') break; }
        if (b < 0) return null;
        var lines = sb.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None); var first = lines[0].Split(' '); if (first.Length < 3) return null;
        var q = new Req { Method = first[0], In = s }; int m = first[1].IndexOf('?'); q.Path = m < 0 ? first[1] : first[1].Substring(0, m); if (m >= 0) q.Query = first[1].Substring(m + 1);
        for (int i = 1; i < lines.Length; i++) { int k = lines[i].IndexOf(':'); if (k > 0) q.Head[lines[i].Substring(0, k).Trim()] = lines[i].Substring(k + 1).Trim(); }
        string len; if (q.Head.TryGetValue("Content-Length", out len)) { if (!long.TryParse(len, out q.Length) || q.Length < 0) return null; }
        else if (q.Head.ContainsKey("Transfer-Encoding")) return null;   // no chunked bodies: phones and Chrome always send the length
        return q;
    }

    // compares two secrets without showing through timing how much of them matched
    public static bool Same(string a, string b) { if (a == null || a.Length != b.Length) return false; int d = 0; for (int i = 0; i < b.Length; i++) d |= a[i] ^ b[i]; return d == 0; }
    public static string Secret() { var b = new byte[10]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b); return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
}
