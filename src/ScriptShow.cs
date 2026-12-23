using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// Any script can show how far it is: GermuNotch.exe --show "Backup" --progress 60 [--text "42 of 70 files"] [--done]
// The words go to the running app through a pipe only this Windows user can open. They are plain text: nothing in them is ever opened or run.
static class ScriptShow
{
    public class Item { public string Name, Text; public int Percent = -1; public bool Done; public DateTime Heard; }   // Percent -1, Text null: not said
    const int Most = 3; static readonly TimeSpan Quiet = TimeSpan.FromMinutes(10);
    public static readonly List<Item> Now = new List<Item>(); public static event Action Changed;
    static Pipe pipe;

    // the same on both ends: the app checks what arrives as if nobody had checked it before
    internal static Item Parse(IList<string> a)
    {
        var it = new Item();
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] == "--done") { it.Done = true; continue; } if (i + 1 >= a.Count) return null; string v = a[++i]; double n;
            if (a[i - 1] == "--show") it.Name = Clean(v, 40); else if (a[i - 1] == "--text") it.Text = Clean(v, 60);
            else if (a[i - 1] == "--progress" && double.TryParse(v.Trim().TrimEnd('%'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) && !double.IsNaN(n)) it.Percent = (int)Math.Max(0, Math.Min(100, n)); else return null;
        }
        return string.IsNullOrEmpty(it.Name) ? null : it;
    }
    // no line breaks, control characters or marks that turn the writing direction
    static string Clean(string s, int most)
    {
        s = new string(s.Take(400).Select(c => { var k = char.GetUnicodeCategory(c); return k == UnicodeCategory.Control || k == UnicodeCategory.Format || k == UnicodeCategory.LineSeparator || k == UnicodeCategory.ParagraphSeparator || k == UnicodeCategory.PrivateUse ? ' ' : c; }).ToArray()).Trim();
        if (s.Length > most) s = s.Substring(0, char.IsHighSurrogate(s[most - 1]) ? most - 1 : most).Trim(); return s;
    }
    internal static bool Take(List<Item> all, Item it, DateTime at)
    {
        Old(all, at); var was = all.FirstOrDefault(x => x.Name == it.Name); if (it.Done) { all.Remove(was); return true; }
        if (was == null) { if (all.Count >= Most) return false; all.Add(was = it); } if (it.Percent >= 0) was.Percent = it.Percent; if (it.Text != null) was.Text = it.Text; was.Heard = at; return true;
    }
    internal static bool Old(List<Item> all, DateTime at) { return all.Count > 0 && all.RemoveAll(x => at - x.Heard >= Quiet) > 0; }

    // ---- in the app ----
    public static void Start() { Sync(); Settings.Changed += Sync; }
    static void Sync()
    {
        bool on = Settings.Enabled && Settings.Bool("show.on", true); if (on == (pipe != null)) return;
        if (on) { pipe = new Pipe(Name, it => App.UI.InvokeAsync(() => Heard(it)).Task); return; } pipe.Dispose(); pipe = null; Now.Clear(); if (Changed != null) Changed();
    }
    internal static bool Heard(Item it)
    {
        var was = Now.FirstOrDefault(x => x.Name == it.Name); bool there = was != null, ok = Take(Now, it, DateTime.Now); if (ok && Changed != null) Changed(); if (it.Done && there) Osd.Play(new TubeDone(was.Percent / 100.0, it.Name, it.Text), 2600); return ok;
    }
    public static void Tick(DateTime at) { if (Old(Now, at) && Changed != null) Changed(); }

    // ---- the pipe ----
    static SecurityIdentifier Me { get { using (var id = WindowsIdentity.GetCurrent()) return id.User; } }
    static string Name { get { return "GermuNotch.Show." + Me.Value; } }
    const int Longest = 2000;
    static async Task<bool> Fill(Stream s, byte[] b, int n) { int have = 0; while (have < n) { int got = await s.ReadAsync(b, have, n - have); if (got == 0) return false; have += got; } return true; }

    internal class Pipe : IDisposable
    {
        readonly string name; readonly Func<Item, Task<bool>> take; volatile bool closed; volatile NamedPipeServerStream now;
        public Pipe(string name, Func<Item, Task<bool>> take) { this.name = name; this.take = take; Task.Run(() => Listen()); }
        public void Dispose() { closed = true; var p = now; if (p != null) p.Dispose(); }
        async Task Listen()
        {
            bool told = false;
            while (!closed)
            {
                try
                {
                    var who = new PipeSecurity(); who.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny)); who.AddAccessRule(new PipeAccessRule(Me, PipeAccessRights.FullControl, AccessControlType.Allow));
                    using (var p = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, who))
                    {
                        now = p; if (closed) return;
                        while (true)
                        {
                            await Task.Factory.FromAsync(p.BeginWaitForConnection, p.EndWaitForConnection, null);
                            var one = One(p); if (await Task.WhenAny(one, Task.Delay(2000)) != one) break; await one;   // too slow: hang up, and start afresh
                            p.Disconnect(); await Task.Delay(100);   // at most ten a second; the next one waits in line
                        }
                    }
                }
                catch (Exception e) { if (closed) return; if (!(e is IOException) || !told) { told = true; App.Log("scripts: " + e.GetType().Name + " " + e.Message); } }
                if (!closed) await Task.Delay(1000);
            }
        }
        async Task One(Stream p)
        {
            var b = new byte[Longest]; if (!await Fill(p, b, 2)) return; int n = b[0] | b[1] << 8; Item it = null;
            if (n > 0 && n <= Longest && await Fill(p, b, n)) it = Parse(Encoding.UTF8.GetString(b, 0, n).Split('\0'));
            b[0] = (byte)(it != null && await take(it) ? 1 : 0); await p.WriteAsync(b, 0, 1); await p.ReadAsync(b, 0, 1);   // the last read ends when the other side has its answer and leaves
        }
    }

    // ---- the command: 0 shown, 1 not (the app isn't running, is switched off, or shows three already), 2 not understood ----
    public static int Send(string[] args) { return Send(args, Name); }
    internal static int Send(string[] args, string to)
    {
        if (Parse(args) == null) return 2; var b = Encoding.UTF8.GetBytes(string.Join("\0", args)); if (b.Length > Longest) return 2;
        try
        {
            using (var p = new NamedPipeClientStream(".", to, PipeDirection.InOut, PipeOptions.Asynchronous))
            {
                p.Connect(1000); var all = new byte[b.Length + 2]; all[0] = (byte)b.Length; all[1] = (byte)(b.Length >> 8); b.CopyTo(all, 2); p.Write(all, 0, all.Length);
                var answer = new byte[1]; return p.ReadAsync(answer, 0, 1).Wait(3000) && answer[0] == 1 ? 0 : 1;
            }
        }
        catch (Exception) { return 1; }
    }
    internal static bool Test()
    {
        string to = "GermuNotch.Test." + System.Diagnostics.Process.GetCurrentProcess().Id; var all = new List<Item>(); if (Send(new[] { "--show", "x" }, to) != 1) return false;
        using (new Pipe(to, it => Task.FromResult(Take(all, it, DateTime.Now))))
        {
            Func<string, int> go = s => Send(s.Split('|'), to);
            return go("--show|Backup|--progress|60|--text|42 of 70") == 0 && all.Count == 1 && all[0].Percent == 60 && all[0].Text == "42 of 70" && go("--show|b") == 0 && go("--show|c") == 0 && go("--show|d") == 1 && go("--show") == 2 && go("--show|Backup|--done") == 0 && go("--show|d") == 0 && all.Count == 3 && all.All(x => x.Name != "Backup");
        }
    }
}

// The closed notch: a glass tube and the words of the first script, and only a short tube for each other one.
partial class Notch
{
    readonly StackPanel scripts = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    // the closed notch as it is now, in Classic and one more style, as pictures (--render)
    internal static void Closed_(string dir, string name, Action<Window, double, string> snap)
    {
        foreach (var s in new[] { "classic", "horizon" })
        {
            Force = s; var n = new Notch(); n.Meet(DateTime.Now); if (n.classLine != null) n.classLine.Run(3); n.Moon(); n.Layout(); ((Grid)n.Content).Measure(new Size(720, 70)); n.Refit(); if (n.springing) { System.Windows.Media.CompositionTarget.Rendering -= n.Spring; n.springing = false; }
            n.pill.BeginAnimation(WidthProperty, null); n.pill.BeginAnimation(HeightProperty, null); n.pill.Width = n.goalW; n.pill.Height = n.goalH; n.collapsed.BeginAnimation(OpacityProperty, null); n.collapsed.Opacity = 1; foreach (var e in new UIElement[] { n.open, n.osd, n.note, n.strip, n.expandedMedia, n.expandedIdle }) { e.BeginAnimation(OpacityProperty, null); e.Opacity = 0; }
            foreach (var g in n.tubes.Values) g.Run(3); ((Grid)n.Content).Height = 70; snap(n, 720, System.IO.Path.Combine(dir, name + "-" + s + ".png")); n.clock.Stop(); n.Close();
        }
        Force = null;
    }
    void BuildScripts() { scripts.VerticalAlignment = VerticalAlignment.Center; ScriptShow.Changed += PaintScripts; Closed += (s, e) => ScriptShow.Changed -= PaintScripts; PaintScripts(); }
    readonly Dictionary<ScriptShow.Item, GlassTube> tubes = new Dictionary<ScriptShow.Item, GlassTube>();
    void PaintScripts()
    {
        scripts.Children.Clear(); bool first = true; foreach (var gone in tubes.Keys.Except(ScriptShow.Now).ToList()) tubes.Remove(gone);
        foreach (var it in ScriptShow.Now)
        {
            GlassTube g; double wide = first ? 46 : 22; if (!tubes.TryGetValue(it, out g) || g.Width != wide) { double from = g == null ? 0 : g.Shown; tubes[it] = g = new GlassTube(wide, first ? 11 : 9, fgA); if (it.Percent >= 0) g.To(from, true); }   // one that moved up starts where it was
            g.To(it.Percent / 100.0); g.Margin = new Thickness(first ? 4 : 0, 0, first ? 8 : 7, 0); scripts.Children.Add(g); if (!first) continue; first = false;
            string more = !string.IsNullOrEmpty(it.Text) ? it.Text : it.Percent >= 0 ? it.Percent + "%" : ""; var n = UI.Text(it.Name, 12.5, fg, FontWeights.SemiBold); var t = UI.Text(more, 12.5, fg2, FontWeights.Normal); n.Margin = new Thickness(0, 0, 6, 0); t.Margin = new Thickness(0, 0, more.Length > 0 ? 8 : 2, 0);
            foreach (var x in new[] { n, t }) { x.MaxWidth = 130; x.TextTrimming = TextTrimming.CharacterEllipsis; x.VerticalAlignment = VerticalAlignment.Center; scripts.Children.Add(x); }
        }
        if (Show(scripts, !first)) Layout(); else Refit();
    }
}
