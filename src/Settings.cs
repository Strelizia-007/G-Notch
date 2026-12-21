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
    static readonly Dictionary<string, string> values = new Dictionary<string, string>();
    public static event Action Changed;

    static Settings()
    {
        Directory.CreateDirectory(DataDir);
        if (File.Exists(File_))
            foreach (var line in File.ReadAllLines(File_))
            {
                int i = line.IndexOf('=');
                if (i > 0) values[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
    }

    public static string Get(string key, string def) { string v; return values.TryGetValue(key, out v) ? v : def; }
    public static bool Bool(string key, bool def) { return Get(key, def ? "1" : "0") == "1"; }
    public static double Num(string key, double def)
    {
        double d; return double.TryParse(Get(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : def;
    }

    // One or more key, value pairs: saved once, and everyone hears about it once.
    public static void Set(string key, object value, params object[] more)
    {
        Put(key, value); for (int i = 0; i + 1 < more.Length; i += 2) Put((string)more[i], more[i + 1]);
        File.WriteAllLines(File_, values.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
        if (Changed != null) Changed();
    }

    static void Put(string key, object value) { values[key] = value is bool ? ((bool)value ? "1" : "0") : Convert.ToString(value, CultureInfo.InvariantCulture); }

    // Names used across the app, with their defaults.
    public static int DockSide { get { return (int)Num("dock.side", 0); } }   // 0 bottom, 1 left, 2 right
    public static double DockIcon { get { return Num("dock.icon", 30); } }
    public static double DockZoom { get { return Num("dock.zoom", 1.5); } }
    public static double DockRecent { get { return Num("dock.recent", 5); } }   // icons in the right half (open apps always show)
    public static bool DockAutoHide { get { return Bool("dock.autohide", true); } }
    public static bool NotchFloating { get { return Bool("notch.floating", false); } }
    public static bool Lyrics { get { return Bool("music.lyrics", false); } }      // off until you turn it on: sends title/artist to lrclib.net
    public static double PomodoroWork { get { return Num("focus.work", 25); } }
    public static double PomodoroBreak { get { return Num("focus.break", 5); } }
    public static double WaterGoal { get { return Num("water.goal", 8); } }
    public static bool Hotkeys { get { return Bool("hotkeys", true); } }
    // Seconds the cursor must rest on the notch / bottom edge before they open, so passing over them while selecting text does nothing.
    public static double RevealDelay { get { return Num("reveal.delay", 2); } }
    public static bool Osd { get { return Bool("notch.osd", true); } }
    public static bool Enabled { get { return Bool("germu.enabled", true); } }          // master switch in the settings window
    public static bool MascotOn { get { return Bool("mascot.on", true); } }
    public static string MascotStyle { get { return Get("mascot.style", "A"); } }       // A-L, see Mascot.Styles
    public static bool LogoOn { get { return Bool("notch.logo", true); } }              // Island G logo (wallpaper colour) next to Germu in the collapsed notch
    public static double NotchSize { get { return Num("notch.size", 1); } }            // 0.85 small, 1 medium, 1.15 large, 1.3 extra large
    public static bool NotchMinimal { get { return Bool("notch.minimal", false); } }    // thin pill until hovered
    public static string CcOrder { get { return Get("cc.order", ""); } }                // Control Center tile ids, in order
    public static string CcHidden { get { return Get("cc.hidden", ""); } }
    public static bool NotifyOn { get { return Bool("notch.notify", true); } }          // Windows notifications in the notch
    public static double CcGlass { get { return Num("cc.glass", 0.93); } }              // Control Center background opacity
}
