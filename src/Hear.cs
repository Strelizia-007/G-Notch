using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// What the speakers play, or what the microphone hears, on one time line for a recording: 48,000 pairs a second from the moment Zero is called. Where nothing was heard there is silence, so sound and picture stay together.
class Hear : IDisposable
{
    public const int Rate = 48000; const int Keep = Rate * 12; readonly float[] ring = new float[Keep * 2]; long written; readonly Stopwatch clock = new Stopwatch(); volatile bool end; readonly bool mic; readonly object one = new object(); public string Wrong = ""; readonly Thread work;
    public Hear(bool mic) { this.mic = mic; work = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "hear" }; work.SetApartmentState(ApartmentState.MTA); work.Start(); }
    public void Zero() { lock (one) { written = 0; clock.Restart(); } } public void Dispose() { end = true; work.Join(1000); }
    void Run() { while (!end) { try { Listen(); } catch (Exception e) { Wrong = e.Message; } for (int i = 0; i < 10 && !end; i++) Thread.Sleep(50); } }   // another output was chosen, or none is there: tries again
    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    void Listen()
    {
        var client = (Beat.IAudioClient)Audio.Point(mic ? 1 : 0, typeof(Beat.IAudioClient).GUID); if (client == null) throw new InvalidOperationException(mic ? "no microphone" : "no speakers"); IntPtr fmt; Check(client.GetMixFormat(out fmt)); try
        {
            int ch = Marshal.ReadInt16(fmt, 2), rate = Marshal.ReadInt32(fmt, 4), bits = Marshal.ReadInt16(fmt, 14); if (bits != 32) throw new InvalidOperationException("sound format is " + bits + "-bit"); Check(client.Initialize(0, mic ? 0u : 0x20000u, 2000000, 0, fmt, IntPtr.Zero)); object o; var iid = typeof(Beat.IAudioCaptureClient).GUID; Check(client.GetService(ref iid, out o)); var cap = (Beat.IAudioCaptureClient)o; Check(client.Start()); var block = new float[0]; double at = 0; float l0 = 0, r0 = 0; Wrong = "";
            while (!end)
            {
                Thread.Sleep(10); uint n; Check(cap.GetNextPacketSize(out n)); while (n > 0)
                {
                    IntPtr data; uint flags; Check(cap.GetBuffer(out data, out n, out flags, IntPtr.Zero, IntPtr.Zero)); int len = (int)n * ch; if (block.Length < len) block = new float[len]; if ((flags & 2) != 0) Array.Clear(block, 0, len); else Marshal.Copy(data, block, 0, len); Check(cap.ReleaseBuffer(n)); double step = rate / (double)Rate; var to = new float[((int)(n / step) + 2) * 2]; int k = 0;
                    for (; at < n; at += step) { int i = (int)at; float f = (float)(at - i), l1 = block[i * ch], r1 = ch > 1 ? block[i * ch + 1] : l1, la = i > 0 ? block[(i - 1) * ch] : l0, ra = i > 0 ? (ch > 1 ? block[(i - 1) * ch + 1] : la) : r0; if (k + 1 >= to.Length) break; to[k++] = la + (l1 - la) * f; to[k++] = ra + (r1 - ra) * f; } at -= n; if (at < 0) at = 0; l0 = block[(int)(n - 1) * ch]; r0 = ch > 1 ? block[(int)(n - 1) * ch + 1] : l0; Put(to, k / 2); Check(cap.GetNextPacketSize(out n));
                }
            }
        }
        finally { Marshal.FreeCoTaskMem(fmt); client.Stop(); Marshal.ReleaseComObject(client); }
    }
    void Put(float[] x, int n) { lock (one) { if (!clock.IsRunning) return; Add(x, n, (long)(clock.Elapsed.TotalSeconds * Rate)); } }
    // now: where the clock is. Windows sends nothing while nothing plays, so what comes after a pause goes where it belongs
    internal void Add(float[] x, int n, long now) { long start = written; if (start + n < now - Rate / 10) { start = now - n - Rate / 100; for (long i = Math.Max(written, start - Keep); i < start; i++) { int q = (int)(i % Keep) * 2; ring[q] = ring[q + 1] = 0; } } else if (start > now + Rate / 5) return; for (int i = 0; i < n; i++) { int q = (int)((start + i) % Keep) * 2; ring[q] = x[i * 2]; ring[q + 1] = x[i * 2 + 1]; } written = start + n; }
    // adds the pairs from this place on to what is there already
    public void Mix(long from, float[] to) { lock (one) for (int i = 0; i < to.Length / 2; i++) { long p = from + i; if (p < 0 || p >= written || p < written - Keep) continue; int q = (int)(p % Keep) * 2; to[i * 2] += ring[q]; to[i * 2 + 1] += ring[q + 1]; } }
    internal Hear() { }   // for the tests: only the time line
}
