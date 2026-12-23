using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using D = System.Drawing;

// Videos are made in a second process of this exe: Intel's encoder now and then crashes while it starts, and nothing in the same process can catch that.
// The graphics card goes first, and when that fails the processor does the work. If G-Notch itself goes, the second process still finishes the file.
static class VideoOut
{
    [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
    [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint level, uint flags);
    static readonly string Exe = System.Reflection.Assembly.GetExecutingAssembly().Location;

    public static void Record(D.Rectangle r, string file, Func<bool> done, string hears, Action begun = null) { Run("record \"" + file + "\" " + r.X + " " + r.Y + " " + r.Width + " " + r.Height + " -" + hears, done, Recorder.Hard, begun); }
    public static void Shrink(string from, string to) { Run("shrink \"" + to + "\" \"" + from + "\"", null, Recorder.Hard); }

    public static void Cut(string from, string to, double a, double b, bool small, bool mute) { Run("trim \"" + to + "\" \"" + from + "\" " + (long)a + " " + (long)b + (small ? " 1" : " 0") + (mute ? " 1" : " 0"), null, Recorder.Hard); }

    // done: null when the work ends by itself
    static void Run(string work, Func<bool> done, bool hard, Action begun = null)
    {
        var ran = Stopwatch.StartNew();
        using (var p = Process.Start(new ProcessStartInfo(Exe, "--video " + (hard ? "hard " : "soft ") + work) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true }))
        {
            p.OutputDataReceived += (s, e) => { if (e.Data == "begun" && begun != null) begun(); }; p.BeginOutputReadLine(); bool told = false; while (!p.WaitForExit(50)) if (!told && done != null && done()) { told = true; p.StandardInput.Close(); }
            if (p.ExitCode == 0) return;
            string why = p.ExitCode == 3 || p.ExitCode == Full ? p.StandardError.ReadToEnd().Trim() : "the encoder crashed, 0x" + p.ExitCode.ToString("x8");
            if (!hard || told || p.ExitCode == Full) throw new InvalidOperationException(why);
            App.Log("video: " + why + " after " + ran.ElapsedMilliseconds + " ms, now without the graphics card");
            if (done != null && ran.ElapsedMilliseconds > 3000) App.UI.BeginInvoke(new Action(() => Osd.Show("\uE783", "Recording had to start again", -1)));   // what came before is lost
        }
        Run(work, done, false, begun);
    }

    const int Full = 4;   // the disk: starting again would only fill it once more
    static bool IsFull(Exception e) { return (e.HResult & 0xFFFF) == 112 || (e.HResult & 0xFFFF) == 39; }

    // the second process: --video hard|soft record|shrink|trim|test file ...
    internal static int Second(string[] a)
    {
        SetErrorMode(3); SetProcessShutdownParameters(0x100, 0); Native.FullSpeed();   // a crash ends it at once, without Windows' report; signing out ends it after G-Notch, which first tells it to finish
        try
        {
            Recorder.Hard = a[1] == "hard"; string file = a[3];
            if (a[2] == "shrink") ShelfWork.Shrink(a[4], file);
            else if (a[2] == "trim") Trim.Cut(a[4], file, long.Parse(a[5]), long.Parse(a[6]), a[7] == "1", a[8] == "1");
            else if (a[2] == "test") { if (Recorder.Hard) return unchecked((int)0xC0000005); File.WriteAllText(file, "soft"); }
            else
            {
                bool stop = false; var ear = new Thread(() => { try { var pipe = Console.OpenStandardInput(); while (pipe.ReadByte() >= 0) { } } catch (IOException) { } Volatile.Write(ref stop, true); Thread.Sleep(120000); Process.GetCurrentProcess().Kill(); }) { IsBackground = true }; ear.Start();   // G-Notch closes the pipe to stop, and Windows does when G-Notch is gone. Where Windows uses UTF-8 everywhere, .NET first sends a byte order mark. An encoder that hangs is not waited for longer than two minutes
                Recorder.Begun = () => { Console.Out.WriteLine("begun"); Console.Out.Flush(); }; Task.Run(() => Recorder.Video(new D.Rectangle(int.Parse(a[4]), int.Parse(a[5]), int.Parse(a[6]), int.Parse(a[7])), file, () => Volatile.Read(ref stop), 30, a.Length > 8 ? a[8] : "")).Wait();
            }
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e.GetBaseException().Message); return IsFull(e.GetBaseException()) ? Full : 3; }
    }

    internal static void Test(Action<string, bool> check)
    {
        string f = Path.GetTempFileName(); Run("test \"" + f + "\"", null, true); bool second = File.ReadAllText(f) == "soft"; File.Delete(f);
        bool says = false; try { Run("shrink \"" + f + "\" \"" + f + ".none\"", null, false); } catch (InvalidOperationException e) { says = e.Message.Length > 0 && !e.Message.Contains("crashed"); } File.Delete(f);
        check("video: a crash of the encoder stays outside and the processor takes over", second); check("video: an ordinary failure is told", says); check("video: a full disk is known", IsFull(new IOException("", unchecked((int)0x80070070))) && !IsFull(new IOException()));
    }
}
