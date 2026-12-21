using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Wallpaper pack: pool\ holds unused photos (oldest shown first). Each sign-in shows the next one and deletes
// the one shown before ("delete previous used ones"); the pool is topped up from Bing's newest daily images.
static class Wallpaper
{
    public static readonly string Root = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
    public static readonly string Pool = Path.Combine(Root, "wallpapers", "pool");
    public static readonly string Live = Path.Combine(Root, "lively");          // the desktop page (shown by Desk) + the photo in use
    static readonly string SeenFile = Path.Combine(Root, "wallpapers", "seen.txt");
    const int MinPool = 4;

    public static string Current()
    {
        if (!Directory.Exists(Live)) return null;
        var f = Directory.GetFiles(Live, "wp-*.jpg").OrderByDescending(File.GetCreationTimeUtc).FirstOrDefault();
        return f;
    }

    public static async Task Next()
    {
        Directory.CreateDirectory(Pool);
        if (Directory.GetFiles(Pool, "*.jpg").Length == 0) { Scene.Status("Finding a new wallpaper…"); await Refill(); }
        var next = Directory.GetFiles(Pool, "*.jpg").OrderBy(File.GetCreationTimeUtc).FirstOrDefault();
        if (next == null) { Scene.Status("No new wallpaper found, try again later"); return; }
        if (next != null)
        {
            string previous = Current();
            string dest = Path.Combine(Live, "wp-" + DateTime.UtcNow.Ticks + ".jpg");
            File.Move(next, dest);
            File.SetCreationTimeUtc(dest, DateTime.UtcNow);
            Apply(dest);
            if (previous != null) try { File.Delete(previous); } catch (IOException) { }   // in use by the page for a moment: next run cleans it
            foreach (var old in Directory.GetFiles(Live, "wp-*.jpg")) if (old != dest) try { File.Delete(old); } catch (IOException) { }
        }
        if (Directory.GetFiles(Pool, "*.jpg").Length < MinPool) await Refill();
    }

    public static void Apply(string path)
    {
        Native.SystemParametersInfo(0x0014, 0, path, 3);   // SPI_SETDESKWALLPAPER: shown whenever the desktop page is closed
        File.WriteAllText(Path.Combine(Live, "version.js"), "window.GERMU_WP = \"" + Path.GetFileName(path) + "\";");
        Desk.PhotoChanged();
        SetLockScreen(path);
        Theme.FromWallpaper(path, true);
    }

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
        try
        {
            var file = await WinRt.Run(Windows.Storage.StorageFile.GetFileFromPathAsync(path));
            await WinRt.Run(Windows.System.UserProfile.LockScreen.SetImageFileAsync(file));
        }
        catch (Exception e) { App.Log("lock screen: " + e.Message); }
    }

    static int refilling;
    // Bing's archive holds 16 days per market (idx 0 and 8, 8 photos each), and the markets show different photos on
    // many days, so the pool keeps finding new ones long after one market's 16 are all seen.
    static readonly string[] Markets = { "en-US", "en-GB", "de-DE", "fr-FR", "ja-JP", "en-IN", "en-AU", "pt-BR", "zh-CN", "en-CA" };
    public static async Task<int> Refill()
    {
        if (System.Threading.Interlocked.Exchange(ref refilling, 1) == 1) return 0;   // already running (a second click): no double download
        int added = 0;
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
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

    // Microsoft Defender command-line scan; exit code 0 = no threat found.
    internal static bool Clean(string file)
    {
        string mp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe");
        if (!File.Exists(mp)) return true;   // Defender missing: JPEG check already passed
        var psi = new ProcessStartInfo(mp, "-Scan -ScanType 3 -File \"" + file + "\" -DisableRemediation") { CreateNoWindow = true, UseShellExecute = false };
        using (var p = Process.Start(psi)) { p.WaitForExit(120000); return p.HasExited && p.ExitCode == 0; }
    }
}
