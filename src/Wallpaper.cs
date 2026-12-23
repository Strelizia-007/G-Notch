using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Wallpaper pack: pool\ holds unused photos (oldest shown first). Each sign-in shows the next one and deletes
// the one shown before ("delete previous used ones"); the pool is topped up from Bing's newest daily images.
static class Wallpaper
{
    public static readonly string Root = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
    // the photos that wait their turn; each kind you choose has a place of its own
    public static string Pool { get { string from = Settings.Get("wallpaper.from", ""), at = Path.Combine(Root, "wallpapers", "pool"); return from.Length == 0 ? at : Path.Combine(at, Walls.Slug(from)); } }
    public static readonly string Live = Path.Combine(Root, "lively");          // the desktop page (shown by Desk) + the photo in use
    static readonly string SeenFile = Path.Combine(Root, "wallpapers", "seen.txt");
    const int MinPool = 4;

    public static string Current()
    {
        if (!Directory.Exists(Live)) return null;
        var f = Directory.GetFiles(Live, "wp-*.jpg").OrderByDescending(File.GetCreationTimeUtc).FirstOrDefault();
        return f;
    }

    // no photo at all yet and no internet: tried again when the network changes
    // May G-Notch change the wallpaper, the lock screen and Windows' accent colour? Asked in the welcome window; on for everyone who had G-Notch before that.
    public static bool On { get { return Settings.Bool("wallpaper.on", true); } }
    public static void Switch(bool on)
    {
        if (on) { Settings.Set("wallpaper.on", true, "accent.before", ""); Theme.Remember(); Remember(true); App.NextWallpaper(); }
        else { Settings.Set("wallpaper.on", false); PutBack((what, f) => { try { f(); } catch (Exception e) { App.Log("give back: " + what + ": " + e.Message); } }); Theme.Reapply(); }
    }
    // Windows' own lock screen, and the colours and wallpaper from before G-Notch
    internal static void PutBack(Action<string, Action> step)
    {
        if (Current() == null) return;   // never had a photo of ours: there is nothing to undo
        step("lock screen", () => { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", true)) if (k != null) k.SetValue("RotatingLockScreenEnabled", Settings.Get("spotlight.before", "1") == "0" ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord); });
        step("colour", () => { if (!Theme.PutBack()) Theme.SetWindowsAccent(System.Drawing.Color.FromArgb(0, 120, 212)); });
        if (Settings.Get("spotlight.before", "1") == "0" && File.Exists(LockBefore)) step("lock screen picture", () => Task.Run(() => LockScreen_(LockBefore)).Wait(5000));   // waits: removing ends the program
        string at = Shown, was = Settings.Get("wallpaper.before", ""); if (at == "" || at != null && Yours(at, Root) && File.Exists(at)) return;   // you chose another one meanwhile: it stays
        step("wallpaper", () => Native.SystemParametersInfo(0x0014, 0, was == None ? "" : File.Exists(was) ? was : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows\img0.jpg"), 3));
    }

    // ---- your own wallpaper and lock screen, for when G-Notch is switched off or removed ----
    const string None = "none"; static readonly string Before = Path.Combine(Settings.DataDir, "wallpaper-before.jpg"), LockBefore = Path.Combine(Settings.DataDir, "lock-before.jpg");
    static string Shown { get { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string; } }
    // What to keep of the wallpaper that is on: none is a plain colour, null is nothing new. sure: ours can't be on yet, so Windows' own copy is yours too
    internal static string Keep(string shown, string root, bool sure) { return shown == "" ? None : shown != null && (Yours(shown, root) || sure && Copy(shown)) ? shown : null; }
    static bool Copy(string path) { return path.EndsWith("\\TranscodedWallpaper", StringComparison.OrdinalIgnoreCase); }
    // shortcut: a slideshow or Spotlight comes back as the picture it showed last, use IDesktopWallpaper if somebody misses it
    static void Remember(bool sure)
    {
        string yours = Keep(Shown, Root, sure); if (yours == null || yours != None && !File.Exists(yours)) return;
        try { if (yours.IndexOf("\\AppData\\", StringComparison.OrdinalIgnoreCase) > 0) { File.Copy(yours, Before, true); yours = Before; } } catch (Exception e) { App.Log("your wallpaper: " + e.Message); }   // Windows and other apps clear their pictures there away
        if (yours != Settings.Get("wallpaper.before", "")) App.UI.BeginInvoke(new Action(() => Settings.Set("wallpaper.before", yours)));
        if (!sure) return;
        try { Task.Run(async () => { using (var from = Windows.System.UserProfile.LockScreen.GetImageStream()) File.WriteAllBytes(LockBefore, await WinRt.ReadAll(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(from))); }).Wait(5000); } catch (Exception e) { App.Log("your lock screen: " + e.GetBaseException().Message); }
    }

    static int waiting;
    static async void Online(object s, EventArgs e) { NetworkChange.NetworkAddressChanged -= Online; await Task.Delay(5000); waiting = 0; await App.NextWallpaper(); }
    public static async Task Next()
    {
        if (!On) return;
        Directory.CreateDirectory(Pool);
        if (Directory.GetFiles(Pool, "*.jpg").Length == 0) { Scene.Status("Finding a new wallpaper…"); await Refill(); }
        var next = Directory.GetFiles(Pool, "*.jpg").OrderBy(File.GetCreationTimeUtc).FirstOrDefault();
        if (next == null && Current() == null && System.Threading.Interlocked.Exchange(ref waiting, 1) == 0) NetworkChange.NetworkAddressChanged += Online;
        if (next == null) { Scene.Status("No new wallpaper found, try again later"); return; }
        if (On)   // not switched off meanwhile
        {
            string previous = Current();
            string dest = Path.Combine(Live, "wp-" + DateTime.UtcNow.Ticks + ".jpg");
            File.Move(next, dest);
            File.SetCreationTimeUtc(dest, DateTime.UtcNow);
            if (previous == null) { Theme.Remember(); Remember(true); }   // the first photo ever: the colours are still yours
            Apply(dest);
            if (previous != null) try { File.Delete(previous); } catch (IOException) { }   // in use by the page for a moment: next run cleans it
            foreach (var old in Directory.GetFiles(Live, "wp-*.jpg")) if (old != dest) try { File.Delete(old); } catch (IOException) { }
        }
        if (Directory.GetFiles(Pool, "*.jpg").Length < MinPool) await Refill();
    }

    public static void Apply(string path)
    {
        Remember(false);
        Native.SystemParametersInfo(0x0014, 0, path, 3);   // SPI_SETDESKWALLPAPER: shown whenever the desktop page is closed
        File.WriteAllText(Path.Combine(Live, "version.js"), "window.GERMU_WP = \"" + Path.GetFileName(path) + "\";");
        Desk.PhotoChanged();
        SetLockScreen(path);
        Theme.FromWallpaper(path, true);
    }

    // not one of ours, and not Windows' own copy: that one changes with every wallpaper
    internal static bool Yours(string path, string root) { return path.Length > 0 && !path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) && !Copy(path); }

    // Where the desktop clock sits, as fractions of the screen (centre x, top of the digits). The page reads layout.js.
    public static void ResetClock() { DeskLayout.Set("clock", 0.5, 0.205, 1); }
    public static void SetClock(double x, double y)
    {
        DeskLayout.Set("clock", x, y, DeskLayout.S("clock"));
    }

    // On battery or in energy saver the desktop page rests unless this is on (Desk checks it).
    public static bool KeepsRunning() { return Settings.Bool("desk.keep", true); }
    public static void KeepRunning(bool keep) { Settings.Set("desk.keep", keep); }
    // Same photo on the lock screen (Windows keeps its own copy, so deleting ours later is fine). Replaces Windows Spotlight.
    public static async void SetLockScreen(string path)
    {
        try { await LockScreen_(path); } catch (Exception e) { App.Log("lock screen: " + e.Message); }
    }
    static async Task LockScreen_(string path) { await WinRt.Run(Windows.System.UserProfile.LockScreen.SetImageFileAsync(await WinRt.Run(Windows.Storage.StorageFile.GetFileFromPathAsync(path)))); }

    static int refilling;
    // Bing's archive holds 16 days per market (idx 0 and 8, 8 photos each), and the markets show different photos on
    // many days, so the pool keeps finding new ones long after one market's 16 are all seen.
    static readonly string[] Markets = { "en-US", "en-GB", "de-DE", "fr-FR", "ja-JP", "en-IN", "en-AU", "pt-BR", "zh-CN", "en-CA" };
    public static async Task<int> Refill()
    {
        string from = Settings.Get("wallpaper.from", ""); if (from.Length > 0) { if (System.Threading.Interlocked.Exchange(ref refilling, 1) == 1) return 0; try { return await Walls.Refill(from); } finally { refilling = 0; } }
        if (System.Threading.Interlocked.Exchange(ref refilling, 1) == 1) return 0;   // already running (a second click): no double download
        int added = 0;
        try
        {
            var seen = new HashSet<string>(File.Exists(SeenFile) ? File.ReadAllLines(SeenFile) : new string[0]);
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
            {
                foreach (var mkt in Markets)
                    foreach (int idx in new[] { 0, 8 })
                    {
                        if (added >= 6) break;   // enough for a while
                        string json = await http.GetStringAsync("https://www.bing.com/HPImageArchive.aspx?format=js&idx=" + idx + "&n=8&mkt=" + mkt);
                        var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                        foreach (Dictionary<string, object> img in (System.Collections.ArrayList)root["images"])
                        {
                            if (added >= 6) break;
                            string urlbase = img["urlbase"] as string;
                            if (string.IsNullOrEmpty(urlbase) || !urlbase.StartsWith("/th?id=") || seen.Contains(urlbase)) continue;
                            seen.Add(urlbase);   // seen even if it fails below, so a bad photo isn't fetched again and again
                            byte[] data = await http.GetByteArrayAsync("https://www.bing.com" + urlbase + "_1920x1080.jpg");
                            if (data.Length < 3 || data[0] != 0xFF || data[1] != 0xD8 || data[2] != 0xFF) continue;   // not a JPEG: drop
                            string file = Path.Combine(Pool, "bing-" + (img["startdate"] as string ?? "") + "-" + mkt + ".jpg");
                            File.WriteAllBytes(file, data);
                            if (!Clean(file)) { File.Delete(file); App.Log("wallpaper: Defender flagged " + urlbase + ", deleted"); continue; }
                            added++;
                        }
                    }
            }
            File.WriteAllLines(SeenFile, seen.Skip(Math.Max(0, seen.Count - 600)));
        }
        catch (Exception e) { App.Log("refill failed: " + e.Message); }   // offline: keep using what's in the pool
        finally { refilling = 0; }
        return added;
    }

    // A picture from a file into the row that waits: checked, as a JPEG of at most 3840 wide. When: its place in the row, the oldest goes first
    internal static bool Put(string file, string name, DateTime when)
    {
        if (!Clean(file)) return false; Directory.CreateDirectory(Pool); string to = Path.Combine(Pool, name + ".jpg"); System.Windows.Media.Imaging.BitmapSource b; using (var s = File.OpenRead(file)) b = System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); double k = 3840.0 / Math.Max(b.PixelWidth, b.PixelHeight); if (k < 1) b = new System.Windows.Media.Imaging.TransformedBitmap(b, new System.Windows.Media.ScaleTransform(k, k)); var e = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 94 }; e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using (var s = File.Create(to)) e.Save(s); File.SetCreationTimeUtc(to, when); return true;
    }

    // Microsoft Defender command-line scan; exit code 0 = no threat found.
    internal static bool Clean(string file)
    {
        string mp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe");
        if (!File.Exists(mp)) return true;   // Defender missing: JPEG check already passed
        var psi = new ProcessStartInfo(mp, "-Scan -ScanType 3 -File \"" + file + "\" -DisableRemediation") { CreateNoWindow = true, UseShellExecute = false };
        using (var p = Process.Start(psi)) { p.WaitForExit(120000); return p.HasExited && p.ExitCode == 0; }
    }
}
