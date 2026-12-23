using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

// Plain key=value file in germu-notch\data\settings.txt; anything missing falls back to its default.
static class Settings
{
    public static readonly string DataDir = Path.Combine(Wallpaper.Root, "data");
    static readonly string File_ = Path.Combine(DataDir, "settings.txt");
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> values = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();   // read from every thread
    public static event Action Changed;

    static readonly HashSet<string> unread = new HashSet<string>();   // files that are there but could not be read: Write leaves them alone
    static Settings()
    {
        Directory.CreateDirectory(DataDir);
            foreach (var line in Lines(File_))
            {
                int i = line.IndexOf('=');
                if (i > 0) values[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
    }

    public static string Get(string key, string def) { string v; return values.TryGetValue(key, out v) ? v : def; }
    public static bool Bool(string key, bool def) { return Get(key, def ? "1" : "0") == "1"; }
    public static double Num(string key, double def)
    {
        double d; return double.TryParse(Get(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && Math.Abs(d) < 1e6 ? d : def;   // "NaN" and "Infinity" are numbers too, and no window takes them
    }

    public static double Num(string key, double def, double min, double max) { return Math.Max(min, Math.Min(max, Num(key, def))); }   // whatever someone wrote into the file

    internal static void Hold(string key, string value) { values[key] = value; }   // only for pictures: not saved
    // One or more key, value pairs: saved once, and everyone hears about it once.
    public static void Set(string key, object value, params object[] more)
    {
        Put(key, value); for (int i = 0; i + 1 < more.Length; i += 2) Put((string)more[i], more[i + 1]);
        lock (values) Write(File_, values.ToArray().OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
        if (Changed != null) Changed();
    }

    // Every line, none if there is no such file. Busy for a moment (OneDrive, a virus scanner): tries again; still busy: throws, and nothing is written over it until it was read.
    public static string[] Lines(string file) { return Read(file, File.ReadAllLines, new string[0]); }
    public static string Text(string file) { return Read(file, File.ReadAllText, ""); }
    static T Read<T>(string file, Func<string, T> read, T none)
    {
        for (int i = 0; ; i++)
            try { var r = File.Exists(file) ? read(file) : none; lock (unread) unread.Remove(file); return r; }
            catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; if (i < 4) { System.Threading.Thread.Sleep(40); continue; } lock (unread) unread.Add(file); throw; }
    }
    // For lists that are kept in memory: got hears the lines, and late is true if that took a while; what was added meanwhile then still has to be saved.
    public static void Load(string file, Action<string[], bool> got, bool late = false)
    {
        string[] l; try { l = Lines(file); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("busy: " + e.Message); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; t.Tick += (s, x) => { t.Stop(); Load(file, got, true); }; t.Start(); return; }
        got(l, late);
    }

    // Whole or not at all: if the PC goes off meanwhile, the file from before is still there.
    public static void Write(string file, IEnumerable<string> lines) { Write(file, string.Concat(lines.Select(l => l + Environment.NewLine))); }
    public static void Write(string file, string text)
    {
        if (App.Shooting) return;   // a second process that only takes pictures
        lock (unread) if (unread.Contains(file)) { App.Log("not saved, it could not be read: " + Path.GetFileName(file)); return; }
        string part = file + ".new"; var b = new System.Text.UTF8Encoding(false).GetBytes(text);
        for (int i = 0; ; i++)
            try { using (var f = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(b, 0, b.Length); f.Flush(true); } break; }
            catch (IOException) { if (i == 4) throw; System.Threading.Thread.Sleep(40); }   // the last one is still being scanned or uploaded
        if (!File.Exists(file)) { File.Move(part, file); return; }
        try { File.Replace(part, file, null); } catch (Exception) { File.Copy(part, file, true); File.Delete(part); }   // OneDrive or a virus scanner has the old one open
    }

    static void Put(string key, object value) { values[key] = value is bool ? ((bool)value ? "1" : "0") : Convert.ToString(value, CultureInfo.InvariantCulture); }

    // Names used across the app, with their defaults.
    internal static int Side_ = -1; internal static double Size_; internal static bool Floats_;   // only for pictures
    public static int DockSide { get { return Side_ >= 0 ? Side_ : (int)Num("dock.side", 0, 0, 2); } }   // 0 bottom, 1 left, 2 right
    public static double DockIcon { get { return Num("dock.icon", 30, 16, 96); } }
    public static double DockZoom { get { return Num("dock.zoom", 1.5, 1, 3); } }
    public static double DockRecent { get { return Num("dock.recent", 5, 0, 30); } }   // icons in the right half (open apps always show)
    public static bool DockAutoHide { get { return Bool("dock.autohide", true); } }
    public static bool NotchFloating { get { return Floats_ || Bool("notch.floating", false); } }
    public static bool Lyrics { get { return Bool("music.lyrics", false); } }      // off until you turn it on: sends title/artist to lrclib.net
    public static double PomodoroWork { get { return Num("focus.work", 25, 1, 600); } }
    public static double PomodoroBreak { get { return Num("focus.break", 5, 1, 600); } }
    public static double WaterGoal { get { return Num("water.goal", 8, 1, 99); } }
    public static bool Hotkeys { get { return Bool("hotkeys", true); } }
    // Seconds the cursor must rest on the notch / bottom edge before they open, so passing over them while selecting text does nothing.
    public static double RevealDelay { get { return Num("reveal.delay", 2, 0, 60); } }
    public static bool Osd { get { return Bool("notch.osd", true); } }
    public static bool Enabled { get { return Bool("germu.enabled", true); } }          // master switch in the settings window
    public static bool MascotOn { get { return Bool("mascot.on", true); } }
    public static bool LogoOn { get { return Bool("notch.logo", true); } }              // Island G logo (wallpaper colour) next to Germu in the collapsed notch
    public static double NotchSize { get { return Size_ > 0 ? Size_ : Num("notch.size", 1, .5, 2); } }            // 0.85 small, 1 medium, 1.15 large, 1.3 extra large
    public static bool NotchMinimal { get { return Bool("notch.minimal", false); } }    // thin pill until hovered
    public static string CcOrder { get { return Get("cc.order", ""); } }                // Control Center tile ids, in order
    public static string CcHidden { get { return Get("cc.hidden", ""); } }
    public static bool NotifyOn { get { return Bool("notch.notify", true); } }          // Windows notifications in the notch
    public static double CcGlass { get { return Num("cc.glass", 0.93, 0, 1); } }              // Control Center background opacity
}
