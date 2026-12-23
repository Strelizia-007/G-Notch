using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

// The best part of a video as a file of its own. The one you cut from is never changed. Windows' own encoder does it, in VideoOut's second process.
static class Trim
{
    internal static bool Film(string f) { return Regex.IsMatch(f, @"\.(mp4|m4v|mov|mkv|avi|wmv|webm)$", RegexOptions.IgnoreCase); }
    // in the second process
    internal static void Cut(string path, string to, double from, double end, bool small, bool mute)
    {
        File.Create(to).Dispose(); using (var ra = WinRt.Open(path, false).Result) using (var o = WinRt.Open(to, true).Result)
        {
            var was = WinRt.Run(MediaEncodingProfile.CreateFromStreamAsync(ra)).Result; ra.Seek(0); var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); if (was.Video != null && was.Video.Width > 0) { var s = Fit((int)was.Video.Width, (int)was.Video.Height, small ? 1280 : 3840); p.Video.Width = (uint)s.Item1; p.Video.Height = (uint)s.Item2; if (was.Video.FrameRate != null && was.Video.FrameRate.Denominator > 0 && was.Video.FrameRate.Numerator > 0) { p.Video.FrameRate.Numerator = was.Video.FrameRate.Numerator; p.Video.FrameRate.Denominator = was.Video.FrameRate.Denominator; } p.Video.Bitrate = Rate(was.Video.Bitrate, s.Item1 * s.Item2, small); } if (mute || was.Audio == null) p.Audio = null;
            Recorder.Encode(new MediaTranscoder { HardwareAccelerationEnabled = Recorder.Hard, TrimStartTime = TimeSpan.FromMilliseconds(from), TrimStopTime = TimeSpan.FromMilliseconds(end) }.PrepareStreamTranscodeAsync(ra, o, p)).Wait();
        }
    }
    // even numbers, never larger than it was
    internal static Tuple<int, int> Fit(int w, int h, int most) { double s = Math.Min(1, most / (double)Math.Max(w, h)); return Tuple.Create(Math.Max(2, (int)Math.Round(w * s) & ~1), Math.Max(2, (int)Math.Round(h * s) & ~1)); }
    internal static uint Rate(uint was, int pixels, bool small) { double good = Math.Max(1500000, Math.Min(24000000, pixels * (small ? 2.7 : 5.5))); return (uint)(was > 0 ? Math.Min(good, small ? Math.Max(150000, was * .6) : Math.Max(800000, was * 1.1)) : good); }
    // two ends, each inside the film and at least a quarter of a second apart
    internal static void Ends(ref double a, ref double b, double whole, bool moveA) { const double least = .25; a = Math.Max(0, a); b = Math.Min(whole, b); if (b - a >= least) return; if (moveA) a = Math.Max(0, b - least); else b = Math.Min(whole, a + least); }
    public static string Newest() { try { return Directory.Exists(Recorder.Folder) ? new DirectoryInfo(Recorder.Folder).GetFiles("*.mp4").Where(f => f.Length > 0).OrderByDescending(f => f.LastWriteTime).Select(f => f.FullName).FirstOrDefault() : null; } catch (IOException) { return null; } }
    public static string Clock(double s) { return (int)(s / 60) + ":" + (s % 60).ToString("00.0", CultureInfo.InvariantCulture); }
    public static IEnumerable<Orders.Order> Say(string q) { if (!Regex.IsMatch(q, "^(trim|cut|trim (a |the )?video|cut (a |the )?video|video trimmer|trimmer)$", RegexOptions.IgnoreCase)) yield break; string f = Newest(); yield return new Orders.Order { Glyph = "\uE8C6", Text = "Trim a video", Kind = f == null ? "Keep the best part" : "Your last recording", Act = () => App.Open(new TrimPanel(f)) }; }
}

class TrimPanel : DropPanel
{
    const double W = 552, H = 310; readonly Grid stage = new Grid { Width = W, Height = H, HorizontalAlignment = HorizontalAlignment.Left, Clip = new RectangleGeometry(new Rect(0, 0, W, H), 20, 20), Background = Mat.S(Color.FromRgb(0x0C, 0x0D, 0x11)) }; readonly Strip strip = new Strip(W); readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.SemiBold); readonly Border small, mute, save; readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; MediaElement film; string path; double whole; bool plays, busy, asSmall, asMute; int turn;
    public TrimPanel(string f) : base(600)
    {
        Title = "Trim a video"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; var other = Kit.Pill("Another video", Pick); DockPanel.SetDock(other, Dock.Right); head.Children.Add(other); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(stage); strip.Margin = new Thickness(0, 12, 0, 0); Body.Children.Add(strip); stage.Cursor = Cursors.Hand; stage.MouseLeftButtonUp += (s, e) => Turn(); strip.Moved += x => { if (film == null) return; plays = false; film.Pause(); film.Position = TimeSpan.FromSeconds(x); Look(); };
        var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; var ways = new StackPanel { Orientation = Orientation.Horizontal }; small = Kit.Pill("Smaller file", () => { asSmall = !asSmall; Mark(); }); mute = Kit.Pill("No sound", () => { asMute = !asMute; if (film != null) film.Volume = asMute ? 0 : .6; Mark(); }); ways.Children.Add(small); ways.Children.Add(mute); foot.Children.Add(ways); save = Kit.Pill("Save this part", Save); save.Margin = new Thickness(0); DockPanel.SetDock(save, Dock.Right); foot.Children.Add(save); says.HorizontalAlignment = HorizontalAlignment.Center; says.VerticalAlignment = VerticalAlignment.Center; foot.Children.Add(says); Body.Children.Add(foot); Mark();
        AllowDrop = true; Drop += (s, e) => { var d = e.Data.GetData(DataFormats.FileDrop) as string[]; if (d != null && Trim.Film(d[0])) Take(d[0]); }; Focusable = true; Loaded += (s, e) => Focus(); PreviewKeyDown += (s, e) => { if (e.Key == Key.Space) Turn(); else if (e.Key == Key.Left || e.Key == Key.Right) { if (film != null) { plays = false; film.Pause(); double x = Math.Max(0, Math.Min(whole, film.Position.TotalSeconds + (e.Key == Key.Left ? -.1 : .1))); film.Position = TimeSpan.FromSeconds(x); strip.At = x; } } else if (e.Key == Key.I && film != null) strip.Set(film.Position.TotalSeconds, strip.B, true); else if (e.Key == Key.O && film != null) strip.Set(strip.A, film.Position.TotalSeconds, false); else return; e.Handled = true; Look(); };
        t.Tick += (s, e) => { if (film == null || !plays) return; double x = film.Position.TotalSeconds; if (x >= strip.B - .03) film.Position = TimeSpan.FromSeconds(strip.A); strip.At = x; }; t.Start(); Closed += (s, e) => { t.Stop(); Quiet(); }; Take(f);
    }
    void Quiet() { if (film == null) return; film.Stop(); film.Close(); film = null; }
    void Mark() { foreach (var x in new[] { Tuple.Create(small, asSmall), Tuple.Create(mute, asMute), Tuple.Create(save, true) }) { x.Item1.Background = x.Item2 ? (Brush)UI.Accent : UI.Tile; ((TextBlock)x.Item1.Child).Foreground = x.Item2 ? UI.OnAccent : UI.White; } }
    void Look() { says.Text = whole <= 0 ? "" : Trim.Clock(strip.B - strip.A) + " of " + Trim.Clock(whole); }
    async void Take(string f)
    {
        int my = ++turn; Quiet(); path = f; whole = 0; plays = false; stage.Children.Clear(); strip.Clear(); if (f == null || App.Shooting || !File.Exists(f)) { path = null; var n = UI.Text("Drop a video here, or pick one", 14, UI.Grey, FontWeights.SemiBold); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; stage.Children.Add(n); says.Text = ""; return; }
        var m = film = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, ScrubbingEnabled = true, Volume = asMute ? 0 : .6, Stretch = Stretch.Uniform, Source = new Uri(f) }; m.MediaOpened += (s, e) => { if (m != film || !m.NaturalDuration.HasTimeSpan) return; whole = m.NaturalDuration.TimeSpan.TotalSeconds; strip.Whole(whole); Look(); }; m.MediaFailed += (s, e) => { if (m == film) { says.Text = "Windows can't open this video"; App.Log("trim: " + e.ErrorException.Message); } }; m.MediaEnded += (s, e) => { if (m == film) m.Position = TimeSpan.FromSeconds(strip.A); }; stage.Children.Add(m); m.Play(); m.Pause();
        try { var l = await Task.Run(() => Frames(f)); if (my != turn) return; strip.Pictures(l); } catch (Exception e) { App.Log("trim frames: " + e.GetBaseException().Message); }
    }
    static async Task<List<BitmapSource>> Frames(string f)
    {
        var clip = await WinRt.Run(Windows.Media.Editing.MediaClip.CreateFromFileAsync(await WinRt.Run(Windows.Storage.StorageFile.GetFileFromPathAsync(f)))); var all = new Windows.Media.Editing.MediaComposition(); all.Clips.Add(clip); double n = clip.OriginalDuration.TotalSeconds; var l = new List<BitmapSource>(); for (int i = 0; i < 10; i++) using (var s = await WinRt.Run(all.GetThumbnailAsync(TimeSpan.FromSeconds(n * (i + .5) / 10), 0, 96, Windows.Media.Editing.VideoFramePrecision.NearestKeyFrame))) { var raw = await WinRt.ReadAll(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(s)); var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(raw); b.EndInit(); b.Freeze(); l.Add(b); } return l;
    }
    void Turn() { if (film == null || whole <= 0) { if (path == null) Pick(); return; } plays = !plays; if (plays) { if (film.Position.TotalSeconds < strip.A || film.Position.TotalSeconds > strip.B - .1) film.Position = TimeSpan.FromSeconds(strip.A); film.Play(); } else film.Pause(); }
    void Pick() { Hold = true; var d = new Microsoft.Win32.OpenFileDialog { Filter = "Videos|*.mp4;*.m4v;*.mov;*.mkv;*.avi;*.wmv;*.webm", InitialDirectory = Directory.Exists(Recorder.Folder) ? Recorder.Folder : "" }; bool ok = d.ShowDialog(this) == true; Hold = false; if (ok) Take(d.FileName); }
    async void Save()
    {
        if (busy || path == null || whole <= 0) return; busy = true; plays = false; film.Pause(); var word = (TextBlock)save.Child; word.Text = "Cutting\u2026"; string f = path, to = null; double a = strip.A * 1000, b = strip.B * 1000; bool s = asSmall, m = asMute; try { to = await Task.Run(() => { string x = ShelfWork.Free(f, Path.GetFileNameWithoutExtension(f) + " cut", "mp4"); File.Create(x).Dispose(); try { VideoOut.Cut(f, x, a, b, s, m); } catch (Exception) { File.Delete(x); throw; } return x; }); Shelf.Add(new[] { to }); Osd.Show("\uE8C6", "Saved beside the video, and on your shelf", -1); says.Text = Space.Says(new FileInfo(to).Length); } catch (Exception e) { App.Log("trim: " + e.GetBaseException().Message); Osd.Show("\uE783", "The video could not be cut", -1); } word.Text = "Save this part"; busy = false;
    }
    internal async Task<string> Try(string f, double a, double b) { Take(f); for (int i = 0; i < 40 && (whole <= 0 || !strip.Has); i++) await Task.Delay(250); strip.Set(a, b, true); film.Position = TimeSpan.FromSeconds(a); Look(); return Trim.Clock(whole) + (strip.Has ? " with frames" : " without frames"); }   // from the trace commands

    // ten frames of the film, two ends to drag, and a line where it is now
    class Strip : FrameworkElement
    {
        const double High = 58, Grip = 13; readonly double w; double whole, at; List<BitmapSource> pics; int held; double shown; readonly SpringRun run; public double A, B; public bool Has { get { return pics != null; } } public double At { set { at = value; InvalidateVisual(); } } public event Action<double> Moved;
        public Strip(double w)
        {
            this.w = w; Width = w; Height = High; HorizontalAlignment = HorizontalAlignment.Left; run = new SpringRun(dt => { shown = Math.Min(1, shown + dt / .8); InvalidateVisual(); return shown < 1; }); Unloaded += (s, e) => run.Stop(); MouseLeftButtonDown += (s, e) => { if (whole <= 0) return; double x = e.GetPosition(this).X, a = X(A), b = X(B); held = Math.Abs(x - a) < 16 && (Math.Abs(x - a) <= Math.Abs(x - b) || x < a) ? 1 : Math.Abs(x - b) < 16 ? 2 : 3; CaptureMouse(); Drag(x); e.Handled = true; }; MouseMove += (s, e) => { double x = e.GetPosition(this).X; if (held > 0) Drag(x); else Cursor = whole > 0 && (Math.Abs(x - X(A)) < 14 || Math.Abs(x - X(B)) < 14) ? Cursors.SizeWE : Cursors.Hand; }; MouseLeftButtonUp += (s, e) => ReleaseMouseCapture(); LostMouseCapture += (s, e) => { held = 0; InvalidateVisual(); };
        }
        double X(double t) { return Grip + (whole <= 0 ? 0 : t / whole) * (w - 2 * Grip); } double T(double x) { return Math.Max(0, Math.Min(whole, (x - Grip) / (w - 2 * Grip) * whole)); }
        void Drag(double x) { double t = T(x); if (held == 1) Set(t, B, true); else if (held == 2) Set(A, t, false); at = held == 1 ? A : held == 2 ? B : t; InvalidateVisual(); if (Moved != null) Moved(at); }
        public void Set(double a, double b, bool moveA) { Trim.Ends(ref a, ref b, whole, moveA); A = a; B = b; InvalidateVisual(); } public void Clear() { whole = at = A = B = 0; pics = null; shown = 0; InvalidateVisual(); } public void Whole(double n) { whole = n; A = 0; B = n; InvalidateVisual(); } public void Pictures(List<BitmapSource> l) { pics = l; if (Motions.Any) run.Go(); else { shown = 1; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(UI.Tile, null, new Rect(0, 0, w, High), 14, 14); if (whole <= 0) return; d.PushClip(new RectangleGeometry(new Rect(Grip, 4, w - 2 * Grip, High - 8), 6, 6)); if (pics != null) { double each = (w - 2 * Grip) / pics.Count; for (int i = 0; i < pics.Count; i++) { double o = Math.Max(0, Math.Min(1, shown * 2.2 - i * .12)); if (o <= 0) continue; var p = pics[i]; double k = Math.Max(each / p.Width, (High - 8) / p.Height), pw = p.Width * k, ph = p.Height * k; d.PushOpacity(o); d.PushClip(new RectangleGeometry(new Rect(Grip + i * each, 4, each + .5, High - 8))); d.DrawImage(p, new Rect(Grip + i * each + (each - pw) / 2, 4 + (High - 8 - ph) / 2, pw, ph)); d.Pop(); d.Pop(); } } double a = X(A), b = X(B); var dim = Mat.S(Color.FromArgb(0xB4, 12, 13, 18)); d.DrawRectangle(dim, null, new Rect(0, 0, a, High)); d.DrawRectangle(dim, null, new Rect(b, 0, Math.Max(0, w - b), High)); d.Pop();
            d.DrawRoundedRectangle(null, new Pen(UI.Accent, 3), new Rect(a - 1.5, 1.5, Math.Max(3, b - a + 3), High - 3), 6, 6); foreach (var g in new[] { new Rect(a - Grip, 0, Grip, High), new Rect(b, 0, Grip, High) }) { d.DrawRoundedRectangle(UI.Accent, null, g, 6, 6); d.DrawRoundedRectangle(UI.OnAccent, null, new Rect(g.X + 5.5, High / 2 - 8, 2, 16), 1, 1); } double n = X(at); d.DrawRoundedRectangle(Brushes.White, new Pen(Mat.S(Color.FromArgb(0x70, 0, 0, 0)), 1), new Rect(n - 1.5, -1, 3, High + 2), 1.5, 1.5);
        }
    }
}
