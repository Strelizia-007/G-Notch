using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

// Whatever Windows says is playing (Spotify, Chrome/Edge tabs, Media Player...). Events arrive on WinRT threads,
// so every update is marshalled to the UI dispatcher before Changed fires.
static class Media
{
    public static string Title = "", Artist = "", App = "";
    public static BitmapImage Art;
    public static byte[] ArtBytes;   // the cover as Windows gave it, for the desktop music page
    public static bool Playing, HasSession;
    public static TimeSpan Position, Duration;
    public static event Action Changed;

    static GlobalSystemMediaTransportControlsSessionManager mgr;
    static Session session;
    static Dispatcher ui;
    static DateTimeOffset posStamp;

    public static async Task Start(Dispatcher dispatcher)
    {
        ui = dispatcher;
        try
        {
            mgr = await WinRt.Run(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            mgr.CurrentSessionChanged += (s, e) => ui.BeginInvoke(new Action(Attach)); mgr.SessionsChanged += (s, e) => ui.BeginInvoke(new Action(() => { if (Follow.Length > 0 || Sources.Hidden.Count > 0) Attach(); }));
            Attach();
        }
        catch (Exception e) { global::App.Log("media unavailable: " + e.Message); }
    }

    // Windows' media objects are only touched from the UI thread, one read at a time. A song change raises several events
    // at once; each used to start its own read on its own thread, and listeners of earlier players were never removed.
    // On 2026-12-21 Germu crashed inside Windows.Media.MediaControl.dll while such an object was being cleaned up.
    static bool reading, again, newSong; static int turn;

    public static string Follow { get { return Settings.Get("media.follow", ""); } }
    public static void Choose(string app) { Settings.Set("media.follow", app); Look(); }
    public static void Look() { if (mgr != null) Attach(); }
    // every player that is open now, and the chosen one even when it is closed
    public static List<string> Players()
    {
        var l = new List<string>(); try { if (mgr != null) l = mgr.GetSessions().Select(x => x.SourceAppUserModelId ?? "").Where(x => x.Length > 0).Distinct().ToList(); } catch (Exception) { }
        if (Follow.Length > 0 && !l.Contains(Follow)) l.Add(Follow); var hidden = Sources.Hidden; l.RemoveAll(hidden.Contains); return l;
    }
    // "Spotify.exe", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "MSEdge" -> a short name
    public static string Short(string id)
    {
        string s = id.Contains("!") ? id.Substring(0, id.IndexOf('_') > 0 ? id.IndexOf('_') : id.IndexOf('!')) : id; if (s.Contains("!") || id.Contains("_")) s = s.Substring(s.LastIndexOf('.') + 1); s = s.Substring(s.LastIndexOf('\\') + 1);
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4); return s.Length == 0 ? id : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
    static void Attach()
    {
        Session s = mgr.GetCurrentSession(); var hidden = Sources.Hidden;
        if (Follow.Length > 0 || hidden.Count > 0)   // the player you chose, while it is open, and never one you left out
            try
            {
                var open = mgr.GetSessions(); string cur = s == null ? null : s.SourceAppUserModelId, id = Sources.Pick(Follow, cur, open.Select(x => x.SourceAppUserModelId ?? "").ToList(), hidden, a => open.Any(x => x.SourceAppUserModelId == a && x.GetPlaybackInfo().PlaybackStatus == Status.Playing));
                if (id != cur) s = open.FirstOrDefault(x => x.SourceAppUserModelId == id);
            }
            catch (Exception) { s = null; }   // one closed meanwhile: Windows tells about that, and this runs again
        if (session != null)
            try { session.MediaPropertiesChanged -= OnSong; session.PlaybackInfoChanged -= OnPlayback; session.TimelinePropertiesChanged -= OnTimeline; }
            catch (Exception) { }   // that player has closed
        session = s;
        if (s != null) { s.MediaPropertiesChanged += OnSong; s.PlaybackInfoChanged += OnPlayback; s.TimelinePropertiesChanged += OnTimeline; }
        newSong = true; Refresh();
    }
    static void OnSong(Session s, MediaPropertiesChangedEventArgs e) { ui.BeginInvoke(new Action(() => { newSong = true; Refresh(); })); }
    static void OnPlayback(Session s, PlaybackInfoChangedEventArgs e) { ui.BeginInvoke(new Action(Refresh)); }
    static void OnTimeline(Session s, TimelinePropertiesChangedEventArgs e) { ui.BeginInvoke(new Action(Refresh)); }

    static async void Refresh()
    {
        if (reading) { again = true; return; }   // the running read goes round once more
        reading = true;
        try
        {
            do
            {
                again = false;
                var read = Read();
                if (await Task.WhenAny(read, Task.Delay(5000)) != read) { newSong = true; global::App.Log("media: no answer from the player"); }   // don't wait forever
            } while (again);
        }
        finally { reading = false; }
    }

    static async Task Read()
    {
        int me = ++turn; var s = session; bool song = newSong; newSong = false;
        string title = song ? "" : Title, artist = song ? "" : Artist, app = song ? "" : App; byte[] art = song ? null : ArtBytes; bool playing = false;
        TimeSpan pos = TimeSpan.Zero, dur = TimeSpan.Zero; DateTimeOffset stamp = DateTimeOffset.Now;
        if (s != null)
        {
            try
            {
                if (song)   // title and cover are only read again when the song changed
                {
                    var p = await WinRt.Run(s.TryGetMediaPropertiesAsync());
                    title = p.Title ?? ""; artist = p.Artist ?? ""; app = s.SourceAppUserModelId ?? "";
                    art = Clean(await WinRt.ReadAll(p.Thumbnail), app);
                }
                playing = s.GetPlaybackInfo().PlaybackStatus == Status.Playing;
                var t = s.GetTimelineProperties();
                pos = t.Position; dur = t.EndTime - t.StartTime; stamp = t.LastUpdatedTime;
            }
            catch (Exception) { newSong = true; }   // session closed mid-read: treat as nothing playing, and read everything next time
        }
        if (me != turn) return;   // it answered after a newer read began
        if (s != session) { again = true; return; }   // another player took over meanwhile
        HasSession = s != null && title.Length > 0;
        if (dur <= TimeSpan.Zero) { pos = title == Title && artist == Artist ? LivePosition() : TimeSpan.Zero; stamp = DateTimeOffset.Now; }   // a player without a clock: counted from when its song came
        Title = title; Artist = artist; App = app; Playing = playing; Duration = dur; Position = pos; posStamp = stamp;
        if (art != ArtBytes || art == null) { Art = Decode(art); ArtBytes = art; }
        if (Changed != null) Changed();
    }
    // Position moves on its own while playing; Windows only stamps it when something changes.
    public static TimeSpan LivePosition()
    {
        if (!Playing) return Position;
        var p = Position + (DateTimeOffset.Now - posStamp);
        return p > Duration && Duration > TimeSpan.Zero ? Duration : p;
    }

    // Only the cover itself: Spotify's app puts it on a bigger card with its logo below, YouTube's pictures can have black bars
    internal static byte[] Clean(byte[] data, string app)
    {
        if (data == null || data.Length == 0) return data;
        try
        {
            using (var b = new System.Drawing.Bitmap(new MemoryStream(data)))
            {
                int w = b.Width, h = b.Height; var r = new System.Drawing.Rectangle(0, 0, w, h);
                if (app.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0 && w == 300 && h == 300 && b.GetPixel(4, 150).A < 40) r = new System.Drawing.Rectangle(33, 0, 234, 234);
                else
                {
                    int top = 0, left = 0; while (top < h / 4 && Bar(b, top, true) && Bar(b, h - 1 - top, true)) top++; while (left < w / 3 && Bar(b, left, false) && Bar(b, w - 1 - left, false)) left++;
                    if (top == h / 4) top = 0; if (left == w / 3) left = 0;   // a dark picture, not bars
                    if (top < h / 50 + 1) top = 0; if (left < w / 50 + 1) left = 0; r = new System.Drawing.Rectangle(left, top, w - 2 * left, h - 2 * top);
                }
                if (r.Width == w && r.Height == h) return data;
                using (var cut = b.Clone(r, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) using (var m = new MemoryStream()) { cut.Save(m, System.Drawing.Imaging.ImageFormat.Png); return m.ToArray(); }
            }
        }
        catch (Exception) { return data; }   // a kind of picture this can't open: as it came
    }
    static bool Bar(System.Drawing.Bitmap b, int at, bool row)
    {
        int n = row ? b.Width : b.Height; for (int i = 0; i < n; i += 2) { var c = row ? b.GetPixel(i, at) : b.GetPixel(at, i); if (c.A > 20 && Math.Max(c.R, Math.Max(c.G, c.B)) > 18) return false; } return true;
    }

    static BitmapImage Decode(byte[] data)
    {
        if (data == null || data.Length == 0) return null;
        try
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 160; b.StreamSource = new MemoryStream(data); b.EndInit(); b.Freeze();
            return b;
        }
        catch (Exception) { return null; }
    }

    public static void PlayPause() { if (session != null) session.TryTogglePlayPauseAsync(); }
    public static void Pause() { if (session != null) session.TryPauseAsync(); }
    public static void Next() { if (session != null) session.TrySkipNextAsync(); }
    public static void Previous() { if (session != null) session.TrySkipPreviousAsync(); }
    public static void Seek(TimeSpan to) { if (session != null) session.TryChangePlaybackPositionAsync(to.Ticks); }
}
