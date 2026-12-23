using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using D = System.Drawing;
using WF = System.Windows.Forms;

// Drag a rectangle over the screen, or click for the whole screen. Esc cancels. Gives real pixels.
static class Area
{
    public static void Pick(string hint, Action<D.Rectangle> done, FrameworkElement more = null)
    {
        var box = new Rectangle { Stroke = UI.Accent, StrokeThickness = 2, Fill = UI.B(0x18FFFFFF), RadiusX = 6, RadiusY = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
        var tip = Tip(hint, more);
        var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = UI.B(0x55000000), Topmost = true, ShowInTaskbar = false, Cursor = Cursors.Cross, Title = "Choose an area",
                             Left = Scr.L, Top = Scr.T, Width = Scr.W, Height = Scr.H, Content = new Grid { Children = { box, tip } } };
        var from = new System.Windows.Point(); var px = new D.Point(); bool down = false;
        w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); }; w.MouseRightButtonUp += (s, e) => { e.Handled = true; w.Close(); };
        w.MouseLeftButtonDown += (s, e) => { from = e.GetPosition(w); px = WF.Control.MousePosition; down = true; tip.IsHitTestVisible = false; UI.Animate(tip, UIElement.OpacityProperty, 0, 130); w.CaptureMouse(); };
        w.MouseMove += (s, e) => { if (!down) return; var p = e.GetPosition(w); box.Visibility = Visibility.Visible; box.Margin = new Thickness(Math.Min(p.X, from.X), Math.Min(p.Y, from.Y), 0, 0); box.Width = Math.Abs(p.X - from.X); box.Height = Math.Abs(p.Y - from.Y); };
        w.MouseLeftButtonUp += (s, e) =>
        {
            if (!down) return; var to = WF.Control.MousePosition; w.Close(); var all = Scr.Px;
            var r = D.Rectangle.FromLTRB(Math.Min(px.X, to.X), Math.Min(px.Y, to.Y), Math.Max(px.X, to.X), Math.Max(px.Y, to.Y)); if (r.Width < 24 || r.Height < 16) r = all; r.Intersect(all);
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; wait.Tick += (a, b) => { wait.Stop(); done(r); }; wait.Start();   // the shade is off the screen by then
        };
        w.Show(); w.Activate();
    }
    static Border Tip(string hint, FrameworkElement more)
    {
        var says = UI.Text(hint, 14, Brushes.White, FontWeights.SemiBold);
        var tip = new Border { Background = UI.B(0xE6101014), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 10, 18, 10), Child = says, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; if (more != null) { says.HorizontalAlignment = HorizontalAlignment.Center; tip.Child = null; tip.Child = new StackPanel { Children = { says, more } }; tip.CornerRadius = new CornerRadius(22); tip.Padding = new Thickness(18, 16, 18, 14); Glassy(tip); } return tip;
    }
    internal static Window Picture() { var t = Tip("Video: drag over an area, or click for the whole screen", RecordShow.Choices()); t.RenderTransform = null; t.Opacity = 1; return new Window { Content = t }; }
    // lit from above, and it springs up when the panel comes
    static void Glassy(Border tip)
    {
        var glass = new LinearGradientBrush(Theme.Shade(Theme.Accent, -.7, 0xF2), Theme.Shade(Theme.Accent, -.86, 0xF6), 90); glass.Freeze(); var edge = new LinearGradientBrush(Color.FromArgb(0x5A, 255, 255, 255), Color.FromArgb(0x12, 255, 255, 255), 90); edge.Freeze(); tip.Background = glass; tip.BorderBrush = edge; tip.BorderThickness = new Thickness(1);
        KeyCaps.Spring size = new KeyCaps.Spring(.82, 380, 24) { To = 1 }, y = new KeyCaps.Spring(26, 380, 24) { To = 0 }; var s = new ScaleTransform(.82, .82); var t = new TranslateTransform(0, 26); tip.RenderTransform = new TransformGroup { Children = { s, t } }; tip.RenderTransformOrigin = new System.Windows.Point(.5, .5);
        var run = new SpringRun(dt => { for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); size.Step(d); y.Step(d); } bool rests = size.Rests && y.Rests; if (rests) { size.Land(); y.Land(); } s.ScaleX = s.ScaleY = size.Is; t.Y = y.Is; return !rests; });
        tip.Opacity = 0; tip.Loaded += (a, b) => { UI.Animate(tip, UIElement.OpacityProperty, 1, 150); run.Go(); }; tip.Unloaded += (a, b) => run.Stop();
    }
}

// One picture of a part of the screen, over and over, with the cursor in it. Not for use from two threads at once.
class ScreenGrab : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int cb, flags; public IntPtr h; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool icon; public int x, y; public IntPtr mask, color; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO c);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out ICONINFO i);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr h, int w, int hh, int step, IntPtr brush, int flags);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

    readonly D.Rectangle at; readonly D.Bitmap bmp; readonly D.Graphics g; public readonly int Size;
    public ScreenGrab(D.Rectangle at) { this.at = at; bmp = new D.Bitmap(at.Width, at.Height, D.Imaging.PixelFormat.Format32bppRgb); g = D.Graphics.FromImage(bmp); Size = at.Width * at.Height * 4; }
    public void Take(byte[] into, bool cursor)
    {
        g.CopyFromScreen(at.Location, D.Point.Empty, at.Size); if (cursor) Cursor();
        var b = bmp.LockBits(new D.Rectangle(0, 0, at.Width, at.Height), D.Imaging.ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppRgb);
        try { Marshal.Copy(b.Scan0, into, 0, Size); } finally { bmp.UnlockBits(b); }   // 4 bytes a pixel: no gaps between the rows
    }
    void Cursor()
    {
        var c = new CURSORINFO { cb = Marshal.SizeOf(typeof(CURSORINFO)) }; ICONINFO i; if (!GetCursorInfo(ref c) || c.flags != 1 || !GetIconInfo(c.h, out i)) return;
        if (i.mask != IntPtr.Zero) DeleteObject(i.mask); if (i.color != IntPtr.Zero) DeleteObject(i.color);
        IntPtr dc = g.GetHdc(); try { DrawIconEx(dc, c.x - i.x - at.X, c.y - i.y - at.Y, c.h, 0, 0, 0, IntPtr.Zero, 3); } finally { g.ReleaseHdc(dc); }
    }
    public void Dispose() { g.Dispose(); bmp.Dispose(); }
}

// Records a part of the screen to an MP4 (Windows' own video encoder) or a GIF. The little bar with the time and Stop is left out of the recording.
// shortcut: main screen only.
static class Recorder
{
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    const int GifSeconds = 60;
    static volatile bool stop; static bool busy; static Task making = Task.FromResult(0);
    public static bool On { get { return busy; } } public static bool Rolling { get { return busy && began <= DateTime.Now; } }   // the first picture is taken
    public static string Folder { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "G-Notch"); } }

    public static void Begin(bool gif)
    {
        if (busy) { stop = true; return; }
        Area.Pick((gif ? "GIF: " : "Video: ") + "drag over an area, or click for the whole screen", r => Take(r, gif), RecordShow.Choices(!gif));
    }
    // the shape of a phone around the notch, for Reels, Shorts and TikTok
    public static void Reel() { if (busy) stop = true; else Take(Tall(Scr.Px), false); }
    internal static D.Rectangle Tall(D.Rectangle s) { int w = Math.Min(s.Width, (int)Math.Round(s.Height * 9 / 16.0) + 1 & ~1); return new D.Rectangle(s.X + (s.Width - w) / 2, s.Y, w, s.Height & ~1); }
    public static IEnumerable<Orders.Order> Say(string q) { if (System.Text.RegularExpressions.Regex.IsMatch(q, "^(?:record (?:a )?)?(?:reel|short|tiktok|vertical video)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE714", Text = busy ? "Stop recording" : "Record a reel", Kind = "The strip around the notch, 1080 \u00D7 1920", Act = Reel }; }
    // a phone-shaped strip becomes the full size such a video should have
    internal static D.Size Out(D.Rectangle r) { return r.Height > r.Width && Math.Abs(r.Width * 16 - r.Height * 9) <= 48 && r.Height < 1920 ? new D.Size(1080, 1920) : r.Size; }
    static async void Take(D.Rectangle r, bool gif)
    {
        {
            if (busy) return; busy = true; stop = false; var ran = Stopwatch.StartNew(); began = gif ? DateTime.Now : DateTime.MaxValue; var bar = Bar(gif); RecordShow.Start(r, bar); string file = null, wrong = null;
            try { Directory.CreateDirectory(Folder); file = System.IO.Path.Combine(Folder, "Recording " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + (gif ? ".gif" : ".mp4")); await (making = gif ? Task.Run(() => Gif(r, file, () => stop)) : Task.Run(() => VideoOut.Record(r, file, () => stop, Hears, () => { began = DateTime.Now; App.Log("recording: the first picture after " + (int)ran.ElapsedMilliseconds + " ms"); }))); }
            catch (Exception e) { wrong = e.Message; App.Log("recording: " + e); }
            busy = false; RecordShow.Stop(); bar.Close();
            if (wrong == null) { Shelf.Add(new[] { file }); Osd.Show("\uE714", "Recording saved, on your shelf", -1); } else { Osd.Show("\uE783", "Recording failed", -1); try { if (file != null && File.Exists(file)) File.Delete(file); } catch (IOException) { } }
        }
    }

    // G-Notch closes: the video gets its end, or no player can open it. The work never needs the UI thread, so that may wait here
    public static void Finish(int ms) { stop = true; try { if (!making.Wait(ms)) App.Log("recording: not finished in time"); } catch (AggregateException) { } }
    internal static void Test(Action<string, bool> check)
    {
        bool saved = false; stop = false; making = Task.Run(() => { while (!stop) Thread.Sleep(5); Thread.Sleep(60); saved = true; }); Finish(5000); var clock = Stopwatch.StartNew(); making = Task.Delay(8000); Finish(50);
        check("recording: closing finishes the file first, but not for ever", saved && clock.ElapsedMilliseconds < 4000); making = Task.FromResult(0);
    }

    static Window Bar(bool gif)
    {
        var time = UI.Text("0:00", 13, UI.White, FontWeights.SemiBold); time.Width = 44; var dot = new Ellipse { Width = 9, Height = 9, Fill = UI.B(0xFFFF453A), Margin = new Thickness(14, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center }; time.VerticalAlignment = VerticalAlignment.Center;
        var end = Kit.Pill("Stop", () => stop = true); end.Margin = new Thickness(6);
        var w = new Window { SizeToContent = SizeToContent.WidthAndHeight, Title = "Recording" }; UI.Overlay(w, false);
        w.Content = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(20), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, time, end } } };
        w.SourceInitialized += (s, e) => SetWindowDisplayAffinity(new WindowInteropHelper(w).Handle, 0x11);
        w.Loaded += (s, e) => { w.Left = Scr.Mid - w.ActualWidth / 2; w.Top = Scr.B - w.ActualHeight - 90; };
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; if (began == DateTime.MaxValue) { time.Text = "Get ready"; time.Width = 74; dot.Fill = UI.Grey; }
        t.Tick += (s, e) => { if (began == DateTime.MaxValue) return; if (time.Width > 50) { time.Width = 44; dot.Fill = UI.B(0xFFFF453A); } t.Interval = TimeSpan.FromMilliseconds(500); var d = DateTime.Now - began; time.Text = (int)d.TotalMinutes + ":" + d.Seconds.ToString("00"); dot.Opacity = dot.Opacity > .5 ? .35 : 1; }; t.Start(); w.Closed += (s, e) => t.Stop(); w.Show(); return w;
    }

    // ---- MP4 ----
    // s: what the PC plays, m: the microphone
    internal static string Hears { get { return (Settings.Bool("record.sound", false) ? "s" : "") + (Settings.Bool("record.voice", false) ? "m" : ""); } }
    internal static Action Begun;   // the first picture is taken now: the graphics card needs a second or two before it
    static DateTime began;
    internal static async Task Video(D.Rectangle r, string file, Func<bool> done, int fps = 30, string hears = "")
    {
        r.Width &= ~1; r.Height &= ~1;   // video needs even sizes
        File.Create(file).Dispose(); using (var grab = new ScreenGrab(r)) using (var to = await WinRt.Open(file, true))
        {
            var raw = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)r.Width, (uint)r.Height); raw.FrameRate.Numerator = (uint)fps; raw.FrameRate.Denominator = 1; raw.Properties[new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6")] = (uint)r.Width * 4;   // MF_MT_DEFAULT_STRIDE: the first row is the top one. Without it Windows takes the picture as bottom-up
            var ears = new List<Hear>(); if (hears.Contains("s")) ears.Add(new Hear(false)); if (hears.Contains("m")) ears.Add(new Hear(true)); var film = new VideoStreamDescriptor(raw); var src = ears.Count == 0 ? new MediaStreamSource(film) : new MediaStreamSource(film, new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(Hear.Rate, 2, 16))); src.BufferTime = TimeSpan.Zero; src.IsLive = true; long part = 0; double last = double.MaxValue; const int Piece = Hear.Rate / 50;
            var free = new ConcurrentBag<Windows.Storage.Streams.Buffer>(); var px = new byte[grab.Size]; var clock = new Stopwatch(); long n = 0; object one = new object(); bool over = false;
            src.Starting += (s, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
            src.SampleRequested += (s, e) =>
            {
                if (e.Request.StreamDescriptor is AudioStreamDescriptor)
                {
                    // the next fiftieth of a second, a little after it was heard. On a thread of its own: the picture must not wait for it
                    var hold = e.Request.GetDeferral(); long k = part++; var ask = e.Request; Task.Run(() => { try { double from = k / 50.0; while (Volatile.Read(ref last) > from && (!clock.IsRunning || clock.Elapsed.TotalSeconds < from + .15)) Thread.Sleep(5); if (Volatile.Read(ref last) <= from) ask.Sample = null; else { var mix = new float[Piece * 2]; foreach (var h in ears) h.Mix(k * Piece, mix); var b = new byte[Piece * 4]; for (int i = 0; i < mix.Length; i++) { short v_ = (short)(Math.Tanh(mix[i]) * 32600); b[i * 2] = (byte)v_; b[i * 2 + 1] = (byte)(v_ >> 8); } var q = new Windows.Storage.Streams.Buffer((uint)b.Length); WinRt.Fill(q, b); var x = MediaStreamSample.CreateFromBuffer(q, TimeSpan.FromSeconds(from)); x.Duration = TimeSpan.FromSeconds(.02); ask.Sample = x; } } finally { hold.Complete(); } }); return;
                }
                lock (one)
                {
                    if (over || done() && n > fps / 2) { e.Request.Sample = null; Volatile.Write(ref last, (double)n / fps); return; }   // at least half a second: the encoder refuses less
                    if (!clock.IsRunning) { clock.Start(); foreach (var h in ears) h.Zero(); if (Begun != null) Begun(); } double wait = n * 1000.0 / fps - clock.Elapsed.TotalMilliseconds; if (wait > 1) Thread.Sleep((int)wait); else n = (long)(clock.Elapsed.TotalSeconds * fps);
                    Windows.Storage.Streams.Buffer b; if (!free.TryTake(out b)) b = new Windows.Storage.Streams.Buffer((uint)grab.Size);
                    try { grab.Take(px, true); } catch (Exception) { }   // the lock screen can't be read: the last picture stays
                    WinRt.Fill(b, px);
                    var x = MediaStreamSample.CreateFromBuffer(b, TimeSpan.FromSeconds((double)n / fps)); x.Duration = TimeSpan.FromSeconds(1.0 / fps); x.Processed += (q, z) => free.Add(b); e.Request.Sample = x; n++;
                }
            };
            var kind = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); if (ears.Count == 0) kind.Audio = null; else kind.Audio = AudioEncodingProperties.CreateAac(Hear.Rate, 2, 160000); var v = kind.Video; var big = Out(r); v.Width = (uint)big.Width; v.Height = (uint)big.Height; v.FrameRate.Numerator = (uint)fps; v.FrameRate.Denominator = 1; v.Bitrate = (uint)Math.Max(1500000, Math.Min(16000000, (double)big.Width * big.Height * fps * .13));
            try { await Encode(new MediaTranscoder { HardwareAccelerationEnabled = Recorder.Hard }.PrepareMediaStreamSourceTranscodeAsync(src, to, kind)); } finally { lock (one) over = true; Volatile.Write(ref last, 0); foreach (var h in ears) h.Dispose(); }   // a picture still being taken ends before its bitmap goes
        }
    }
    internal static bool Hard = true;   // the graphics card's encoder; only VideoOut's second process uses it, because Intel's can crash. Without it a recording costs twice the processor
    internal static async Task Encode(IAsyncOperation<PrepareTranscodeResult> op)
    {
        var p = await WinRt.Run(op); if (!p.CanTranscode) throw new InvalidOperationException("Windows can't make this video: " + p.FailureReason);
        var t = new TaskCompletionSource<bool>(); var run = p.TranscodeAsync(); run.Completed = (o, s) => { if (s == AsyncStatus.Completed) t.TrySetResult(true); else t.TrySetException(o.ErrorCode ?? new OperationCanceledException()); }; await t.Task;
    }

    // ---- GIF: ten pictures a second, at most 800 wide, each with its own 256 colours ----
    internal static void Gif(D.Rectangle r, string file, Func<bool> done)
    {
        using (var grab = new ScreenGrab(r)) using (var to = new FileStream(file, FileMode.Create))
        {
            var clock = Stopwatch.StartNew(); double shrink = Math.Min(1, 800.0 / r.Width); var px = new byte[grab.Size]; long at = 0;
            for (int n = 0; !done() && clock.Elapsed.TotalSeconds < GifSeconds || n == 0; n++)
            {
                try { grab.Take(px, true); } catch (Exception) { }   // the lock screen or an administrator question: the last picture stays
                BitmapSource b = BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Bgr32, null, px, r.Width * 4); if (shrink < 1) { b = new TransformedBitmap(b, new ScaleTransform(shrink, shrink)); b = new CachedBitmap(b, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
                double next = Math.Max((n + 1) * 100, clock.Elapsed.TotalMilliseconds); int wait = (int)(next - clock.Elapsed.TotalMilliseconds); if (wait > 0) Thread.Sleep(wait);
                long now = clock.ElapsedMilliseconds / 10; AddFrame(to, b, (int)Math.Max(2, now - at), n == 0); at = now;
            }
            to.WriteByte(0x3B);
        }
    }
    // Windows writes one-picture GIFs only: take the picture out of each and string them together, with a time for each and a loop
    internal static void AddFrame(Stream to, BitmapSource b, int hundredths, bool first)
    {
        var enc = new GifBitmapEncoder(); var few = new FormatConvertedBitmap(b, PixelFormats.Indexed8, new BitmapPalette(b, 256), 0); enc.Frames.Add(BitmapFrame.Create(few)); byte[] g; using (var m = new MemoryStream()) { enc.Save(m); g = m.ToArray(); }
        int p = 13, bits = g[10] & 7, colours = (g[10] & 0x80) != 0 ? 3 * (2 << bits) : 0; var table = new byte[colours]; Array.Copy(g, 13, table, 0, colours); p += colours;
        while (g[p] == 0x21) { p += 2; while (g[p] != 0) p += g[p] + 1; p++; }   // skip what comes before the picture
        if (first) { to.Write(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, g[6], g[7], g[8], g[9], 0x70, 0, 0, 0x21, 0xFF, 11 }, 0, 16); var loop = System.Text.Encoding.ASCII.GetBytes("NETSCAPE2.0"); to.Write(loop, 0, 11); to.Write(new byte[] { 3, 1, 0, 0, 0 }, 0, 5); }
        to.Write(new byte[] { 0x21, 0xF9, 4, 4, (byte)hundredths, (byte)(hundredths >> 8), 0, 0 }, 0, 8);
        to.Write(g, p, 9); byte own = g[p + 9]; p += 10;
        if ((own & 0x80) != 0) { to.WriteByte(own); } else { to.WriteByte((byte)(own & 0x40 | 0x80 | bits)); to.Write(table, 0, colours); }
        to.Write(g, p, g.Length - p - 1);   // all but the end mark
    }
}
