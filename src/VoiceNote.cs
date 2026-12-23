using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

// Records the microphone to an .m4a, with Windows' own encoder. We read the microphone ourselves instead of leaving it to MediaCapture:
// when it is unplugged or the disk fills up, the sound simply ends there and the file still gets its proper end.
static class VoiceNote
{
    const int Rate = 48000, Bytes = Rate * 2, Chunk = Bytes / 20;   // 16 bit, one channel, in pieces of 50 ms
    const long Spare = 100L << 20;
    static volatile bool stop, paused; static bool on; static long heard; static Task making = Task.FromResult(0); static volatile float level; static AutoResetEvent wake = new AutoResetEvent(false);
    public static bool On { get { return on; } } public static bool Paused { get { return paused; } } public static float Level { get { return paused ? 0 : level; } }
    public static TimeSpan Length { get { return TimeSpan.FromSeconds(Interlocked.Read(ref heard) / (double)Bytes); } }
    public static string Folder { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "G-Notch"); } }

    public static void Toggle() { if (on) Stop(); else Begin(null); }
    public static void Pause() { paused = !paused; wake.Set(); }
    public static void Stop() { stop = true; wake.Set(); }
    // G-Notch closes: the file gets its end first. None of this needs the UI thread
    public static void Finish(int ms) { Stop(); try { if (!making.Wait(ms)) App.Log("voice note: not finished in time"); } catch (AggregateException) { } }

    // pretend: made-up sound for live tests, the microphone stays shut
    static async void Begin(Func<Action<byte[]>, string> pretend)
    {
        if (on || !Settings.Enabled) return; if (pretend == null && Denied) { Notify.Own("germu.voice", "Windows keeps the microphone closed", "Allow it for desktop apps.", Tuple.Create<string, Action>("Open settings", () => WinTools.Page("privacy-microphone"))); return; }
        if (ReadAloud.On) ReadAloud.End(null); on = true; stop = paused = false; heard = 0; level = 0; string file = null, why = null, wrong = null; var now = DateTime.Now;
        try
        {
            if (pretend == null && await Task.Run(() => Mic.Muted)) wrong = "Your microphone is muted";
            else
            {
                Directory.CreateDirectory(Folder); var c = Timetable.Events(now).FirstOrDefault(x => x.Start <= now && x.End > now); file = System.IO.Path.Combine(Folder, Name(now, c == null ? "" : c.Title, n => File.Exists(System.IO.Path.Combine(Folder, n)) || File.Exists(Raw(n))));
                if (Math.Min(Free(file), Free(Safe)) < Spare) wrong = "The disk is full"; else { Osd.Play(new WaveView(), 86400000); var work = Task.Run(() => Record(file, Raw(System.IO.Path.GetFileName(file)), pretend ?? Listen)); making = work; why = await work; }
            }
        }
        catch (Exception e) { App.Log("voice note: " + e); wrong = file != null && File.Exists(Raw(System.IO.Path.GetFileName(file))) ? "Not finished yet, the next start tries again" : "The voice note failed"; }
        on = false; bool any = file != null && heard > 0 && File.Exists(file) && new FileInfo(file).Length > 0;
        if (!any) { if (wrong == null) wrong = why ?? "Nothing was recorded"; try { if (file != null) File.Delete(file); } catch (IOException) { } }
        if (wrong != null) { Osd.Show("\uE783", wrong, -1); return; }   // after a failure the file stays where it is: part of it may still play
        Card(why ?? "Voice note saved", file, Length);
    }
    static void Card(string title, string file, TimeSpan long_)
    {
        Notify.Own("germu.voice", title, System.IO.Path.GetFileNameWithoutExtension(file) + ", " + Clock(long_), Tuple.Create<string, Action>("Play", () => AppId.Launch(file)), Tuple.Create<string, Action>("Open folder", () => System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + file + "\"")), Tuple.Create<string, Action>("Undo", () => Undo(file)));
    }
    static void Undo(string file)
    {
        try { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); shell.NameSpace(10).MoveHere(file); Osd.Show("\uE74D", "In the Recycle Bin", -1); }
        catch (Exception e) { App.Log("voice note: " + e.Message); Osd.Show("\uE783", "Could not remove it", -1); }
    }
    internal static string Clock(TimeSpan t) { return (t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") : t.Minutes.ToString()) + ":" + t.Seconds.ToString("00"); }
    internal static string Name(DateTime at, string lesson, Func<string, bool> taken)
    {
        string s = string.Join(" ", new string(lesson.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c).ToArray()).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); if (s.Length > 60) s = s.Substring(0, 60); s = s.TrimEnd('.', ' ');
        string first = at.ToString("yyyy-MM-dd HH.mm", System.Globalization.CultureInfo.InvariantCulture) + " " + (s.Length > 0 ? s : "Voice note"), n = first + ".m4a"; for (int i = 2; taken(n); i++) n = first + " (" + i + ").m4a"; return n;
    }
    static long Free(string file) { try { return new DriveInfo(System.IO.Path.GetPathRoot(file)).AvailableFreeSpace; } catch (Exception) { return long.MaxValue; } }   // a network folder doesn't say
    // Windows' switches for the microphone: for everybody, for you, and for desktop apps
    static bool Denied
    {
        get
        {
            const string at = @"\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
            try { return new[] { "HKEY_LOCAL_MACHINE" + at, "HKEY_CURRENT_USER" + at, "HKEY_CURRENT_USER" + at + @"\NonPackaged" }.Any(k => Microsoft.Win32.Registry.GetValue(k, "Value", null) as string == "Deny"); } catch (Exception) { return false; }
        }
    }

    // listens and writes at the same time; ends when the listening ends. Says why, if it was not you.
    // The sound also goes to the disk as it is, every five seconds: an .m4a without its end can't be played, this can always be made into one
    static string Record(string file, string raw, Func<Action<byte[]>, string> listen)
    {
        var sound = new BlockingCollection<byte[]>(); string why = null; long looked = 0; bool full = false; var part = new MemoryStream(); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(raw)); var disk = new FileStream(raw, FileMode.CreateNew, FileAccess.Write, FileShare.Read); var safe = Task.FromResult(0);
        Action save = () => { var b = part.ToArray(); part.SetLength(0); safe = safe.ContinueWith(t => { t.Wait(); disk.Write(b, 0, b.Length); disk.Flush(true); return 0; }); };   // beside the microphone: a slow disk must not cost sound. After a failure nothing more is added, so there is never a gap
        var ears = new Thread(() =>
        {
            try
            {
                why = listen(b =>
                {
                    sound.Add(b); float most = 0; for (int i = 0; i + 1 < b.Length; i += 8) most = Math.Max(most, Math.Abs((int)BitConverter.ToInt16(b, i)) / 32768f); level = most; part.Write(b, 0, b.Length); if (part.Length >= 5 * Bytes) save();
                    if (Interlocked.Add(ref heard, b.Length) - looked > 2 * Bytes) { looked = heard; if (Math.Min(Free(file), Free(raw)) < Spare) { full = true; stop = true; } }
                });
                if (full) why = "The disk is full, this much is kept";
            }
            catch (Exception e) { why = "The microphone stopped, this much is kept"; App.Log("voice note: " + e); } finally { save(); sound.CompleteAdding(); level = 0; }
        }) { IsBackground = true, Name = "voice-note" };
        ears.Start(); byte[] first; bool any = sound.TryTake(out first, -1);   // no sound at all: no file
        try { if (any) Write(file, () => { byte[] b = first; first = null; return b != null || sound.TryTake(out b, -1) ? b : null; }).Wait(); } catch (Exception e) { App.Log("voice note: " + e); }   // the safe copy has it
        foreach (var nothing in sound.GetConsumingEnumerable()) { }   // the writing broke off: go on listening until you stop, the safe copy has it all
        try { safe.Wait(); } catch (AggregateException e) { App.Log("voice note, safe copy: " + e.GetBaseException().Message); } disk.Dispose(); Settle(raw, file); ears.Join(3000); return why;
    }
    // makes sure of the .m4a, from the raw sound if need be. The raw sound goes only once the .m4a is there and opens
    internal static void Settle(string raw, string file)
    {
        long n = new FileInfo(raw).Length; if (n < 2) { File.Delete(raw); return; } double sec = n / (double)Bytes;
        if (!Opens(file, sec))
        {
            string made = raw + ".m4a"; using (var from = new FileStream(raw, FileMode.Open, FileAccess.Read, FileShare.None)) Write(made, () => { var b = new byte[Chunk]; int got = from.Read(b, 0, Chunk) & ~1; if (got == 0) return null; Array.Resize(ref b, got); return b; }).Wait();   // cut off in the middle of a sample: half of one is no sound
            if (!Opens(made, sec)) throw new IOException("the finished file does not open"); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)); if (File.Exists(file)) File.Delete(file); File.Move(made, file); if (!Opens(file, sec)) throw new IOException("the moved file does not open");
        }
        using (var f = new FileStream(file, FileMode.Open, FileAccess.ReadWrite)) f.Flush(true);   // really on the disk, not only in Windows' memory
        File.Delete(raw);
    }
    static bool Opens(string file, double sec)
    {
        if (!File.Exists(file)) return false;
        try { return Lasts(file) > sec - 1 && Lasts(file) > 0; } catch (Exception) { return false; }
    }
    static double Lasts(string file) { return Task.Run(async () => { var f = await WinRt.Run(Windows.Storage.StorageFile.GetFileFromPathAsync(file)); return (await WinRt.Run(f.Properties.GetMusicPropertiesAsync())).Duration.TotalSeconds; }).Result; }

    static readonly string Safe = System.IO.Path.Combine(Settings.DataDir, "voice"); static string Raw(string name) { return System.IO.Path.Combine(Safe, name + ".pcm"); }
    // what an earlier run could not finish: a crash, a power cut
    public static void Start()
    {
        Task.Run(() =>
        {
            if (!Directory.Exists(Safe)) return;
            foreach (var raw in Directory.GetFiles(Safe, "*.pcm"))
            {
                string file = System.IO.Path.Combine(Folder, System.IO.Path.GetFileNameWithoutExtension(raw));
                try { using (new FileStream(raw, FileMode.Open, FileAccess.Read, FileShare.None)) { } } catch (IOException) { continue; }   // being recorded right now
                try { long n = new FileInfo(raw).Length; Settle(raw, file); if (n > 1) App.UI.BeginInvoke(new Action(() => Card("A recording was saved after G-Notch stopped", file, TimeSpan.FromSeconds(n / (double)Bytes)))); }
                catch (Exception e) { App.Log("voice note: " + e); App.UI.BeginInvoke(new Action(() => Notify.Own("germu.voice", "A recording is not finished yet", "Its sound is safe. The next start tries again."))); }
            }
        });
    }
    // next: the sound piece by piece, then null
    internal static async Task Write(string file, Func<byte[]> more)
    {
        File.Create(file).Dispose(); using (var to = await WinRt.Open(file, true))
        {
            var src = new MediaStreamSource(new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(Rate, 1, 16))) { BufferTime = TimeSpan.Zero, IsLive = true }; long at = 0; object one = new object();
            src.Starting += (s, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
            src.SampleRequested += (s, e) =>
            {
                lock (one)
                {
                    var b = more(); if (b == null) { if (at >= Bytes / 2) { e.Request.Sample = null; return; } b = new byte[Chunk]; }   // at least half a second: the encoder refuses less
                    var x = MediaStreamSample.CreateFromBuffer(Buffer_(b), TimeSpan.FromSeconds(at / (double)Bytes)); x.Duration = TimeSpan.FromSeconds(b.Length / (double)Bytes); at += b.Length; e.Request.Sample = x;
                }
            };
            var kind = MediaEncodingProfile.CreateM4a(AudioEncodingQuality.Medium); kind.Audio = AudioEncodingProperties.CreateAac(Rate, 1, 96000);
            await Recorder.Encode(new MediaTranscoder().PrepareMediaStreamSourceTranscodeAsync(src, to, kind));
        }
    }
    static Windows.Storage.Streams.Buffer Buffer_(byte[] b) { var to = new Windows.Storage.Streams.Buffer((uint)b.Length); WinRt.Fill(to, b); return to; }

    // ---- the microphone ----
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct FORMAT { public ushort Tag, Channels; public uint Rate, PerSecond; public ushort Block, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)] struct HEADER { public IntPtr Data; public int Size, Got; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int device, ref FORMAT f, IntPtr told, IntPtr user, int flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr head, int size);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr head, int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr head, int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInStop(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
    static string Listen(Action<byte[]> put)
    {
        const int N = 20; int size = Marshal.SizeOf(typeof(HEADER)), next = 0, quiet = 0; IntPtr mic; var f = new FORMAT { Tag = 1, Channels = 1, Rate = Rate, PerSecond = Bytes, Block = 2, Bits = 16 };
        int bad = waveInOpen(out mic, -1, ref f, wake.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000 /* tell by event */); if (bad != 0) { App.Log("voice note: microphone " + bad); return Denied ? "Windows keeps the microphone closed" : "No microphone found"; }
        SetThreadExecutionState(0x80000001);   // the PC doesn't fall asleep in a lecture; ends with this thread
        var mem = Marshal.AllocHGlobal(N * (size + Chunk)); Func<int, IntPtr> head = i => mem + i * size; bool gone = false, still = false;
        // true while the microphone still takes them
        Func<bool, bool> empty = again =>
        {
            for (int k = 0; k < N; k++)
            {
                var h = (HEADER)Marshal.PtrToStructure(head(next), typeof(HEADER)); if ((h.Flags & 1) == 0) return true;   // not full yet
                if (h.Got > 0) { var b = new byte[h.Got & ~1]; Marshal.Copy(h.Data, b, 0, b.Length); put(b); quiet = 0; }
                Marshal.WriteInt32(head(next), Marshal.OffsetOf(typeof(HEADER), "Flags").ToInt32(), h.Flags & ~1); if (again && waveInAddBuffer(mic, head(next), size) != 0) return false; next = (next + 1) % N;
            }
            return true;
        };
        try
        {
            for (int i = 0; i < N; i++) { Marshal.StructureToPtr(new HEADER { Data = mem + N * size + i * Chunk, Size = Chunk }, head(i), false); waveInPrepareHeader(mic, head(i), size); waveInAddBuffer(mic, head(i), size); }
            if (waveInStart(mic) != 0) return "No microphone found"; var clock = System.Diagnostics.Stopwatch.StartNew(); long last = 0;
            while (!stop && !gone)
            {
                wake.WaitOne(500); if (paused != still) { still = paused; if (still) waveInStop(mic); else waveInStart(mic); } gone = !empty(true);
                if (!still && clock.ElapsedMilliseconds - last > 450) { last = clock.ElapsedMilliseconds; if (++quiet > 6) gone = true; }   // three seconds without a sound, not even silence: it is unplugged
            }
            waveInReset(mic); empty(false); return gone && !stop ? "The microphone was unplugged, this much is kept" : null;
        }
        finally { waveInReset(mic); for (int i = 0; i < N; i++) waveInUnprepareHeader(mic, head(i), size); waveInClose(mic); Marshal.FreeHGlobal(mem); }
    }

    public static IEnumerable<Orders.Order> Say(string low)
    {
        if (low.Length < 3) yield break; Func<string, bool> any = l => l.Split('|').Any(w => w.StartsWith(low));
        if (on ? any("stop recording|stop the note|record a note|voice note") : any("record a note|voice note|record voice")) yield return new Orders.Order { Glyph = on ? "\uE71A" : "\uE720", Text = on ? "Stop the voice note" : "Record a voice note", Kind = "Voice note", Act = Toggle };
    }

    // made-up sound at the speed of a real microphone
    static string Fake(Action<byte[]> put) { long n = 0; var c = System.Diagnostics.Stopwatch.StartNew(); while (!stop) { Thread.Sleep(50); if (paused) continue; put(Tone(n++)); } return null; }
    static byte[] Tone(long n) { var b = new byte[Chunk]; for (int i = 0; i < Chunk / 2; i++) { double t = (n * Chunk / 2 + i) / (double)Rate; short v = (short)(9000 * Math.Pow(Math.Sin(t * 2.4), 2) * (.6 + .4 * Math.Sin(t * 13)) * Math.Sin(t * 1400)); b[i * 2] = (byte)v; b[i * 2 + 1] = (byte)(v >> 8); } return b; }
    internal static void Try(string what) { if (what == "test") Begin(Fake); else if (what == "pause") Pause(); else Stop(); App.Log("voice note: on " + on + ", paused " + paused + ", " + Clock(Length)); }   // voice test | pause | off: made-up sound, the microphone stays shut

    internal static void Test(Action<string, bool> check, string dir)
    {
        var at = new DateTime(2026, 3, 4, 9, 5, 0); check("voice note: names by date and class, safe and never over another", Name(at, "", n => false) == "2026-03-04 09.05 Voice note.m4a" && Name(at, "Maths: A/B?", n => false) == "2026-03-04 09.05 Maths A B.m4a" && Name(at, "Art", n => n == "2026-03-04 09.05 Art.m4a") == "2026-03-04 09.05 Art (2).m4a" && Clock(TimeSpan.FromSeconds(3725)) == "1:02:05" && Clock(TimeSpan.FromSeconds(65)) == "1:05");
        // the made-up microphone is unplugged after two seconds, with a silence of over a second (a pause) in between
        string file = System.IO.Path.Combine(dir, "voice.m4a"), raw = file + ".pcm", why = null; double sec = 0;
        try
        {
            stop = false; heard = 0; var t = Task.Run(() => Record(file, raw, put => { for (int i = 0; i < 40; i++) { if (i == 20) Thread.Sleep(1300); put(Tone(i)); } throw new IOException("unplugged"); })); if (t.Wait(20000)) why = t.Result;
            sec = Lasts(file);
        }
        catch (Exception e) { why = e.ToString(); }
        check("voice note: an unplugged microphone leaves a whole file, without the pause (" + sec.ToString("0.0") + " s)", why != null && why.StartsWith("The microphone stopped") && sec > 1.8 && sec < 2.4 && !File.Exists(raw));
        stop = false; making = Task.Run(() => { Record(file, raw, Fake); }); Thread.Sleep(700); Finish(5000); check("voice note: quitting finishes the file", making.IsCompleted && System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(file)).Contains("moov")); making = Task.FromResult(0);
        // the power goes after eight seconds: what is on the disk then, cut in the middle of a sample, beside an .m4a without its end
        string cut = System.IO.Path.Combine(dir, "cut.m4a"), left = cut + ".pcm"; long kept = 0; bool whole = false, waits = false; stop = false;
        try
        {
            Record(file, raw, put => { for (int i = 0; i < 160; i++) put(Tone(i)); for (int i = 0; i < 100 && kept == 0; i++) { Thread.Sleep(30); kept = new FileInfo(raw).Length; } using (var f = new FileStream(raw, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var to = File.Create(left)) f.CopyTo(to); return null; });
            using (var f = new FileStream(left, FileMode.Open)) f.SetLength(f.Length - 4321); File.WriteAllBytes(cut, File.ReadAllBytes(file).Take(3000).ToArray());
            try { Settle(left, System.IO.Path.Combine(file, "no folder", "x.m4a")); } catch (Exception) { waits = File.Exists(left); } Settle(left, cut); sec = Lasts(cut); whole = sec > 4.7 && sec < 5.3 && !File.Exists(left);
        }
        catch (Exception e) { App.Log("voice note test: " + e); }
        check("voice note: cut off by a crash, it is made whole from the raw sound (" + sec.ToString("0.0") + " s)", kept == 5 * Bytes && whole); check("voice note: the raw sound stays until the finished file is there", waits); heard = 0;
    }
}

// The sound as it comes in, in the notch. It starts like a string that is plucked, paused it lies down flat, and at the end it runs together into one drop.
class WaveView : OsdAct
{
    const int N = 34; const double Pitch = 4.4, V = N * Pitch, H = 44, Beat = .075; readonly ScaleTransform[] size = new ScaleTransform[N]; readonly TranslateTransform[] place = new TranslateTransform[N]; readonly double[] loud = new double[N + 1], y = new double[N], v = new double[N];
    readonly TextBlock time = UI.Text("0:00", 13, UI.White, FontWeights.SemiBold), go; readonly System.Windows.Threading.DispatcherTimer tick = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    double age, since, end = -1, dim = 1; readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch(); readonly Canvas wave = new Canvas { Width = V, Height = H, VerticalAlignment = VerticalAlignment.Center };
    public WaveView()
    {
        Height = H; time.Width = 50; time.TextAlignment = TextAlignment.Right; time.VerticalAlignment = VerticalAlignment.Center; var hot = Mat.S(Color.FromRgb(0xFF, 0x45, 0x3A));
        for (int i = 0; i < N; i++) { size[i] = new ScaleTransform(1, .1); place[i] = new TranslateTransform(); var b = new Rectangle { Width = 2.6, Height = 30, RadiusX = 1.3, RadiusY = 1.3, Fill = i == N - 1 ? hot : UI.Accent, Opacity = .3 + .7 * i / (N - 1), RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { size[i], place[i] } } }; Canvas.SetLeft(b, i * Pitch); Canvas.SetTop(b, (H - 30) / 2); wave.Children.Add(b); }
        var pause = UI.IconButton("\uE769", 13, () => { VoiceNote.Pause(); tick.Start(); Paint(); }, "Pause or go on"); go = (TextBlock)((Grid)pause.Child).Children[0];
        var end_ = UI.IconButton("\uE71A", 13, VoiceNote.Stop, "Stop and keep it"); Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { wave, time, new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Children = { pause, end_ } } } });
        tick.Tick += (s, e) => { double dt = Math.Min(.1, clock.Elapsed.TotalSeconds); clock.Restart(); if (!Step(dt)) tick.Stop(); Paint(); }; Unloaded += (s, e) => tick.Stop(); Loaded += (s, e) => { clock.Restart(); tick.Start(); };
    }
    public override double Wide { get { return V + 126; } }
    public override double Tall { get { return H; } }
    public override void Go() { clock.Restart(); tick.Start(); Paint(); }
    public override void Gather() { end = age; tick.Start(); }
    void Paint() { go.Text = VoiceNote.Paused ? "\uE768" : "\uE769"; string s = VoiceNote.Clock(VoiceNote.Length); if (time.Text != s) time.Text = s; }
    bool Step(double dt) { return Step(dt, VoiceNote.Level, VoiceNote.Paused); }
    internal bool Step(double time, float level, bool paused)
    {
        if (!Motions.Any) time = Math.Min(time, .1); bool moves = !paused;
        for (; time > 0; time -= .004)
        {
            double dt = Math.Min(.004, time); age += dt; if (!paused) { loud[N] = Math.Max(loud[N], Math.Min(1, Math.Sqrt(level) * 1.35)); since += dt; if (since >= Beat) { since -= Beat; Array.Copy(loud, 1, loud, 0, N); loud[N] = 0; } }
            for (int i = 0; i < N; i++)
            {
                double pluck = Motions.Full && age < 1.1 ? .95 * Math.Sin(Math.PI * (i + .5) / N) * Math.Abs(Math.Cos(age * 21)) * Math.Exp(-age * 4.2) : 0, to = end >= 0 ? .1 : paused ? .07 : Math.Max(.09, Math.Max(loud[i], pluck));
                Notch.Step(ref y[i], ref v[i], to, dt, 420, Motions.Brake(420, 27)); if (Math.Abs(to - y[i]) > .01 || Math.Abs(v[i]) > .05) moves = true;
            }
            dim += ((paused ? .5 : 1) - dim) * Math.Min(1, dt * 9);
        }
        for (int i = 0; i < N; i++)
        {
            double k = end < 0 ? 0 : Mat.Ease(0, .2, age - end - .0035 * Math.Abs(i - N / 2)), open = Motions.Full ? Mat.Ease(0, .2, age - .005 * Math.Abs(i - N / 2)) : 1;   // out of one point at the start, into one at the end
            place[i].X = (N / 2 - i) * Pitch * Math.Max(k, 1 - open); size[i].ScaleY = Math.Max(.087, y[i]) * (1 + .9 * k * (1 - k) * 4 * (i == N / 2 ? 1 : 0)); size[i].ScaleX = 1 + k * (i == N / 2 ? 1.4 : 0);
        }
        wave.Opacity = dim; if (end >= 0) return age - end < .6; return moves || Math.Abs((paused ? .5 : 1) - dim) > .01;
    }
    // plucked, listening, paused, and gathered at the end
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (double at in new[] { .06, .16, .3, 3, 3.6, 4.6, 4.74, 4.9 })
        {
            var w = new WaveView(); for (double t = 0; t < at; t += .004) { if (t >= 4.6 && w.end < 0) w.end = w.age; double s = Math.Sin(t * 2.6), x = Math.Sin(t * 17); w.Step(.004, (float)(.5 * s * s * (.35 + .65 * x * x) + .004), t > 3.2 && t < 3.7); }
            w.time.Text = at < 1 ? "0:00" : "12:0" + (int)at; w.go.Text = at == 3.6 ? "\uE768" : "\uE769"; g.Children.Add(Polished.Pill(w, w.Wide + 36));
        }
        return new Window { Content = g };
    }
    internal static void Make(string dir, Action<Window, double, string> snap) { snap(Film(), 2 * 330, System.IO.Path.Combine(dir, "film-voice.png")); }
}

partial class Notch
{
    bool Taping { get { return VoiceNote.On && live is WaveView; } }
    // it comes back to the small notch when that is free again; the recording itself never depends on it
    void Tape(DateTime now)
    {
        if (VoiceNote.On && now >= osdUntil && !NoteShowing && !expanded && !dragOver && Settings.Enabled) ShowAct(new WaveView(), 86400000); else if (!VoiceNote.On && live is WaveView && osdUntil > now.AddSeconds(1)) osdUntil = now;
    }
}
