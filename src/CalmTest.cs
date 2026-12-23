using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// What the app does at rest, timed: --selftest writes it into its report when a file germu-bench.txt lies in the temp folder.
static class CalmTest
{
    [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr p, out ulong cycles);
    static readonly double perMs = Speed();   // Windows' own processor times come in steps of 15 ms: too coarse here
    static ulong Cycles() { ulong c; QueryProcessCycleTime((IntPtr)(-1), out c); return c; }
    static double Speed() { var w = Stopwatch.StartNew(); ulong c = Cycles(); while (w.ElapsedMilliseconds < 200) { } return (Cycles() - c) / w.Elapsed.TotalMilliseconds; }
    static double Cpu() { return Cycles() / perMs; }   // ms, all threads

    // the processor time of one go, on every thread of this program, and what it leaves for the garbage collector
    internal static void Time(Action<string> note, string name, int times, Action one)
    {
        one(); GC.Collect(); GC.WaitForPendingFinalizers(); AppDomain.MonitoringIsEnabled = true; long made = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize; double c = Cpu(); var w = Stopwatch.StartNew();
        for (int i = 0; i < times; i++) one();
        w.Stop(); note(string.Format("bench {0}: {1:0.0} us, {2:0.0} us on the processor, {3:0} bytes", name, w.Elapsed.TotalMilliseconds * 1000 / times, (Cpu() - c) * 1000 / times, (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - made) / (double)times));
    }
    // lets the windows live for a while: ms of processor time in one second
    internal static double Live(double seconds) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; double c = Cpu(); var w = Stopwatch.StartNew(); t.Start(); Dispatcher.PushFrame(f); return (Cpu() - c) / w.Elapsed.TotalSeconds; }

    public static void Run(Action<string> note)
    {
        if (!System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "germu-bench.txt"))) return;
        Action<string, int, Action> time = (n, k, a) => { try { Time(note, n, k, a); } catch (Exception e) { note("bench " + n + ": " + e.GetType().Name + " " + e.Message); } };
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;   // as the app runs
        foreach (var k in new[] { Sky.Kind.Clouds, Sky.Kind.Fog, Sky.Kind.Sun, Sky.Kind.Stars }) note("bench picture to picture, " + k + ": 100 ms " + Sky.Jump(k, .1) + ", 200 ms " + Sky.Jump(k, .2));
        ClockDrag.Bench(time); Desk.Bench(time);
        note("bench privacy hears changes: " + Privacy.Hears); time("privacy", 300, () => Privacy.Refresh()); time("bluetooth", 5, () => Earbuds.Read()); time("app volumes", 60, () => AppVolume.Read()); time("music file", 1000, Scene.BenchMusic); time("bin", 20, () => { var n = Bin.Count; }); time("bin, seen", 100, () => Bin.Seen());
        time("speakers", 200, Audio.WatchDefault); time("typing language", 1000, TypingLanguage.Look); time("memory of this program", 200, () => Ram.Private(Process.GetCurrentProcess().Id));
        global::Notch.Force = "classic";
        try { DockBar.Bench(time); global::Notch.Bench(time, note); } finally { global::Notch.Force = null; }
    }
}
