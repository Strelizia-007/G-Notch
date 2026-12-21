using System;
using System.IO;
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
            mgr.CurrentSessionChanged += (s, e) => ui.BeginInvoke(new Action(Attach));
            Attach();
        }
        catch (Exception e) { global::App.Log("media unavailable: " + e.Message); }
    }

    // Windows' media objects are only touched from the UI thread, one read at a time. A song change raises several events
    // at once; each used to start its own read on its own thread, and listeners of earlier players were never removed.
    // On 2026-12-21 Germu crashed inside Windows.Media.MediaControl.dll while such an object was being cleaned up.
    static bool reading, again, newSong;
    static void Attach()
    {
        var s = mgr.GetCurrentSession();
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
                if (await Task.WhenAny(read, Task.Delay(5000)) != read) global::App.Log("media: no answer from the player");   // don't wait forever
            } while (again);
        }
        finally { reading = false; }
    }

    static async Task Read()
    {
        var s = session; bool song = newSong; newSong = false;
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
                    art = await WinRt.ReadAll(p.Thumbnail);
                }
                playing = s.GetPlaybackInfo().PlaybackStatus == Status.Playing;
                var t = s.GetTimelineProperties();
                pos = t.Position; dur = t.EndTime - t.StartTime; stamp = t.LastUpdatedTime;
            }
            catch (Exception) { newSong = true; }   // session closed mid-read: treat as nothing playing, and read everything next time
        }
        if (s != session) { again = true; return; }   // another player took over meanwhile
        HasSession = s != null && title.Length > 0;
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
    public static void Next() { if (session != null) session.TrySkipNextAsync(); }
    public static void Previous() { if (session != null) session.TrySkipPreviousAsync(); }
    public static void Seek(TimeSpan to) { if (session != null) session.TryChangePlaybackPositionAsync(to.Ticks); }
}
