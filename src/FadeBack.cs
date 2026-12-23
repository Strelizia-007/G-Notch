using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

// Before a fade turns a player down, its real volume is written to data\fade.txt (player, tab, a number for each of its sounds), and taken out when it is back.
// A line still there was left by a crash. Everything here runs inside SleepTimer.Fader.One, so never in the middle of a fade.
static class FadeBack
{
    internal static string File_ = Path.Combine(Settings.DataDir, "fade.txt"); static string noted;

    public static Tuple<Func<float[]>, Action<float[]>> Open(string id, string called) { var it = SleepTimer.Find(AppVolume.Read(), id, called); return it == null ? null : Note(it.Key, () => it.Levels, v => it.Levels = v); }
    internal static Tuple<Func<float[]>, Action<float[]>> Note(string key, Func<float[]> get, Action<float[]> set)
    {
        try { Mend(key, get, set); noted = key; Settings.Write(File_, Settings.Lines(File_).Concat(new[] { Line(key, get()) })); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("volume note: " + e.Message); }
        return Tuple.Create(get, set);
    }
    public static void Drop() { if (noted == null) return; string key = noted; noted = null; try { Drop(key); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; App.Log("volume note: " + e.Message); } }
    static void Drop(string key) { var rest = Settings.Lines(File_).Where(l => Key(l) != key).ToArray(); if (rest.Length > 0) Settings.Write(File_, rest); else File.Delete(File_); }

    static string Key(string line) { return line.Split('\t')[0]; }
    static string Line(string key, float[] v) { return key + "\t" + string.Join("\t", v.Select(x => x.ToString("R", CultureInfo.InvariantCulture))); }
    internal static void Mend(string key, Func<float[]> get, Action<float[]> set)
    {
        string l = Settings.Lines(File_).FirstOrDefault(x => Key(x) == key); if (l == null) return; float f; var up = Raise(get(), l.Split('\t').Skip(1).Select(x => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : 0).ToArray());
        if (up != null) { set(up); App.Log("volume put back after a crash"); } Drop(key);
    }
    // never down; the player may have another number of sounds by now. null: nothing is lower
    internal static float[] Raise(float[] now, float[] was) { var to = now.Select((v, i) => Math.Max(v, now.Length == was.Length ? was[i] : was.DefaultIfEmpty(0).Max())).ToArray(); return to.Where((v, i) => v - now[i] > .004).Any() ? to : null; }

    // the player may start after G-Notch: looks every 5 seconds for 10 minutes, only when a crash left a line. After that the next fade or start puts it right
    public static void Start()
    {
        if (!File.Exists(File_)) return;
        new Thread(() =>
        {
            for (int i = 0; i < 120; i++)
            {
                try { lock (SleepTimer.Fader.One) { var left = Settings.Lines(File_).Select(Key).ToList(); if (left.Count == 0) return; foreach (var it in AppVolume.Read()) if (left.Contains(it.Key)) { var x = it; Mend(x.Key, () => x.Levels, v => x.Levels = v); } if (!File.Exists(File_)) return; } }
                catch (Exception e) { App.Log("volume back: " + e.Message); }
                Thread.Sleep(5000);
            }
        }) { IsBackground = true }.Start();
    }

    internal static void Test(Action<string, bool> check)
    {
        string real = File_; File_ = Path.Combine(Path.GetTempPath(), "germu-fade.txt"); File.Delete(File_);
        try
        {
            var lv = new[] { .37f, 1f }; Func<string, SleepTimer.Fader> fade = key => new SleepTimer.Fader(() => Note(key, () => lv.ToArray(), v => v.CopyTo(lv, 0))) { Gain = .25f };
            var a = fade("a.exe"); Thread.Sleep(250); string left = File.ReadAllText(File_); bool low = lv[1] == .25f; a.Stop(); a.Wait(); check("volume after a crash: noted while it is turned down, gone when it is back", low && left.StartsWith("a.exe\t") && lv[1] == 1 && !File.Exists(File_));
            File.WriteAllText(File_, left + "b.exe\t0.5\r\n"); lv = new[] { .1f, .25f }; a = fade("a.exe"); Thread.Sleep(250); a.Stop(); a.Wait(); check("volume after a crash: a new fade starts from the real volume, other players keep their line", lv[0] == .37f && lv[1] == 1 && File.ReadAllText(File_).Trim() == "b.exe\t0.5");
            lv = new[] { .2f }; Mend("b.exe", () => lv, v => lv = v); check("volume after a crash: put back once", lv[0] == .5f && !File.Exists(File_));
            check("volume after a crash: only ever up", Raise(new[] { .6f }, new[] { .5f }) == null && Raise(new[] { .2f, .9f, .2f }, new[] { .5f, .3f }).SequenceEqual(new[] { .5f, .9f, .5f }) && Raise(new float[0], new[] { .5f }) == null);
        }
        finally { File.Delete(File_); File_ = real; }
    }
}
