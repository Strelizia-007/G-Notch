using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

// Rain, brown noise, a fan, waves, a fire or a summer night to work by, alone or up to three together. Worked out once as a loop of 16 seconds (2.7 MB, given back when it stops), then played round and round.
// Plain waveOut: Windows lists it under App volume, but not as a song, so it never becomes the notch's music card.
static class Sounds
{
    public static readonly string[] Ids = { "rain", "brown", "fan", "waves", "fire", "night" }, Names = { "Rain", "Brown noise", "Fan", "Waves", "Fire", "Summer night" }; public const int Most = 3;
    internal const int Rate = 44100, Frames = Rate * 16, Fade = Rate, Block = Rate / 8;   // Fade: how much of the end is melted into the start
    public static string Now { get; private set; }   // null: quiet; "rain+fire": both
    static bool Valid(string s) { var p = s.Split('+'); return p.Length <= Most && p.All(Ids.Contains) && p.Distinct().Count() == p.Length; }
    internal static string With(string now, string id) { var l = (now ?? "").Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries).ToList(); if (!l.Remove(id)) { if (l.Count >= Most) l.RemoveAt(0); l.Add(id); } return l.Count == 0 ? null : string.Join("+", l); }
    public static bool Has(string id) { return Now != null && Now.Split('+').Contains(id); }
    static void Mix(string id) { string n = With(Now, id); if (n == null) Stop(); else Play(n); }
    public static event Action Changed;
    static bool byFocus, round; static Player player;

    public static double Volume { get { return Settings.Num("sound.vol", .5); } }
    public static void Loud(double v) { if (player != null) player.Goal = Gain(v); }   // while the slider moves; the setting is written when it rests
    static double Gain(double v) { return v * v; }   // evenly spaced to the ear
    public static void Play(string id) { Begin(id); byFocus = false; if (Settings.Get("sound.last", "") != id) Settings.Set("sound.last", id); }
    static void Begin(string id) { if (player != null) player.End(); player = new Player(id, Gain(Volume)); Now = id; if (Changed != null) Changed(); }
    public static void Stop() { if (player != null) player.End(); player = null; Now = null; byFocus = false; if (Changed != null) Changed(); }

    public static void Start() { FocusTimer.Changed += Follow; }
    // with "Start with focus" on: from the start of a focus round to its end or a pause. A sound you started yourself is left alone.
    static void Follow()
    {
        bool now = FocusTimer.InRound; if (now == round) return; round = now;
        if (now && Now == null && Settings.Bool("sound.focus", false)) { string last = Settings.Get("sound.last", "rain"); Begin(Valid(last) ? last : "rain"); byFocus = true; } else if (!now && byFocus) Stop();
    }

    public static IEnumerable<Orders.Order> Read(string low)
    {
        if (low.Length < 3) yield break;
        string[] words = { "rain|rain sound", "brown noise|noise", "fan|fan sound", "waves|sea|ocean", "fire|fireplace|campfire", "night|crickets|summer night" }; var on = Enumerable.Range(0, Ids.Length).Where(i => Has(Ids[i])).ToList();
        if (on.Count > 0 && ("stop sound|stop noise|" + string.Join("|", on.Select(i => "stop " + words[i].Replace("|", "|stop ") + "|" + words[i]))).Split('|').Any(w => w.StartsWith(low))) yield return new Orders.Order { Glyph = "\uE71A", Text = "Stop the " + string.Join(" and ", on.Select(i => Names[i].ToLowerInvariant())), Kind = "Sound", Act = Stop };
        for (int i = 0; i < Ids.Length; i++) { string id = Ids[i]; if (!on.Contains(i) && words[i].Split('|').Any(w => w.StartsWith(low))) yield return new Orders.Order { Glyph = "\uE767", Text = "Play " + Names[i].ToLowerInvariant(), Kind = "Sound", Act = () => Play(id) }; }
    }

    // ---- the loop ----
    // Calls put(place, left, right) for every frame of the loop. The last second runs on past the end and is melted into the first, so the end flows straight into the start.
    internal static void Make(string id, Action<int, short, short> put)
    {
        var all = id.Split('+'); if (all.Length == 1) { One(id, (at, l, r) => put(at, Whole(l), Whole(r))); return; }
        var sum = new float[Frames * 2]; foreach (var x in all) One(x, (at, l, r) => { sum[at * 2] += (float)l; sum[at * 2 + 1] += (float)r; }); double k = all.Length == 2 ? .8 : .7; for (int i = 0; i < Frames; i++) put(i, Whole(sum[i * 2] * k), Whole(sum[i * 2 + 1] * k));
    }
    // two waves in a loop, one bigger: they roll up, break and run back over the sand. Starts and ends at the same height, so it needs no melting
    internal static double Swell(int at, int side) { double p = ((double)at / Frames * 2 + side * .012) % 2, big = p < 1 ? 1 : .74; p %= 1; double v = p < .34 ? Math.Pow(p / .34, 2.2) : Math.Exp(-(p - .34) * 4.4), end = p > .82 ? 1 - Math.Pow((p - .82) / .18, 2) * (3 - 2 * (p - .82) / .18) : 1; return .13 + .87 * v * big * end; }
    static void One(string id, Action<int, double, double> put)
    {
        var head = new float[Fade * 2]; var ch = new[] { new Voice(id, 7), new Voice(id, 1234567) };
        for (int i = -Rate / 2; i < Frames + Fade; i++)   // the filters settle in the first half second
        {
            double l = ch[0].Next(), r = ch[1].Next(); if (i < 0) continue;
            if (i < Fade) { head[i * 2] = (float)l; head[i * 2 + 1] = (float)r; continue; }
            int at = i;
            if (i >= Frames) { at = i - Frames; double a = at * Math.PI / 2 / Fade, up = Math.Sin(a), down = Math.Cos(a); l = head[at * 2] * up + l * down; r = head[at * 2 + 1] * up + r * down; }   // two different noises: equal power
            if (id == "fan") { double h = Hum(at); l += h; r += h; }
            if (id == "waves") { l *= Swell(at, 0); r *= Swell(at, 1); }
            put(at, l, r);
        }
    }
    static short Whole(double v) { return (short)(Math.Max(-.98, Math.Min(.98, v)) * 32767); }
    // the blades: whole turns per loop, so it needs no melting
    static double Hum(int at) { double t = 2 * Math.PI * at / Rate; return (.030 * Math.Sin(t * 94) + .016 * Math.Sin(t * 188 + 1) + .007 * Math.Sin(t * 282 + 2)) * (1 + .25 * Math.Sin(t * .25)); }

    class Voice
    {
        readonly string id; uint seed; double a, b, c, d, slow; readonly double[] amp = new double[6], turn = new double[6], step = new double[6], fade = new double[6];
        public Voice(string id, uint seed) { this.id = id; this.seed = seed; }
        double White() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 2147483648.0 - 1; }
        public double Next()
        {
            double w = White();
            if (id == "brown") { a += .0045 * (0 - a) + w * .0225; b += .003 * (a - b); return (a - b) * .92; }      // b: takes out what is too low to hear
            if (id == "fan") { a += .055 * (w - a); b += .055 * (a - b); c += .003 * (b - c); return (b - c) * 1.36; }
            if (id == "waves") { a += .32 * (w - a); b += .035 * (a - b); c += .004 * (b - c); return (a - b) * .42 + (b - c) * 2; }
            if (id == "fire")
            {
                a += .02 * (w - a); b += .004 * (a - b); slow += .00006 * (w - slow); d += .25 * (w - d); double v_ = (a - b) * 1.1 * (1 + Math.Max(-.4, Math.Min(.6, slow * 60))) + d * .012;   // the draught, and wood that crackles
                if (White() > 1 - 2 * 11.0 / Rate) { int k = 0; for (int i = 1; i < 6; i++) if (amp[i] < amp[k]) k = i; double p = (White() + 1) / 2; amp[k] = .06 + .62 * p * p * p * p; turn[k] = 0; step[k] = .25 + .5 * (White() + 1) / 2; fade[k] = 1 - 1 / (Rate * (.0012 + .005 * p)); }
                for (int i = 0; i < 6; i++) if (amp[i] > .0008) { turn[i] += step[i] * (White() - turn[i]); v_ += amp[i] * turn[i]; amp[i] *= fade[i]; } return v_ * 1.22;
            }
            if (id == "night")
            {
                a += .03 * (w - a); b += .004 * (a - b); double v_ = (a - b) * .16;   // a little wind, and three crickets, each with its own pitch and patience
                for (int i = 0; i < 3; i++) { if (amp[i] <= 0) { fade[i] -= 1.0 / Rate; if (fade[i] <= 0) { amp[i] = .13 + .04 * (White() + 1); fade[i] = .45 + i * .19 + .35 * (White() + 1); step[i] = 2 * Math.PI * (3900 + i * 460 + 60 * White()) / Rate; turn[i] = 0; } continue; } double s_ = turn[i] / Rate; if (s_ > .135) { amp[i] = 0; continue; } double puls = Math.Max(0, Math.Sin(s_ * 2 * Math.PI * 22.2)); v_ += amp[i] * puls * puls * Math.Sin(turn[i] * step[i]) * (i == 0 ? .5 : i == 1 ? .34 : .22); turn[i]++; } return v_ * 2.2;
            }
            // rain: a soft hiss with a little body, and drops that ring for a few thousandths of a second
            a += .45 * (w - a); b += .06 * (a - b); c += .012 * (a - c); slow += .00004 * (w - slow); double v = (a - b) * .24 + (b - c) * .42; v *= 1 + Math.Max(-.25, Math.Min(.25, slow * 45));
            if (White() > 1 - 2 * 55.0 / Rate) { int k = 0; for (int i = 1; i < 6; i++) if (amp[i] < amp[k]) k = i; double p = (White() + 1) / 2; amp[k] = .035 + .2 * p * p * p; turn[k] = 0; step[k] = 2 * Math.PI * (1400 + 1700 * (White() + 1)) / Rate; fade[k] = 1 - 1 / (Rate * (.002 + .0025 * (White() + 1))); }
            for (int i = 0; i < 6; i++) if (amp[i] > .0005) { v += amp[i] * Math.Sin(turn[i]); turn[i] += step[i]; amp[i] *= fade[i]; }
            d += .7 * (v - d); return d;
        }
    }

    // ---- playing it ----
    [StructLayout(LayoutKind.Sequential, Pack = 1)] internal struct Format { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, More; }
    [StructLayout(LayoutKind.Sequential)] internal struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
    [DllImport("winmm.dll")] internal static extern int waveOutOpen(out IntPtr h, int device, ref Format f, IntPtr call, IntPtr user, int flags);
    [DllImport("winmm.dll")] internal static extern int waveOutPrepareHeader(IntPtr h, IntPtr w, int size);
    [DllImport("winmm.dll")] internal static extern int waveOutUnprepareHeader(IntPtr h, IntPtr w, int size);
    [DllImport("winmm.dll")] internal static extern int waveOutWrite(IntPtr h, IntPtr w, int size);
    [DllImport("winmm.dll")] internal static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] internal static extern int waveOutClose(IntPtr h);

    // One sound, on a thread of its own that wakes eight times a second. The volume is worked in here: waveOutSetVolume would change G-Notch's volume in Windows, and Windows remembers that.
    class Player
    {
        readonly string id; volatile bool end; double goal; public double Goal { set { Interlocked.Exchange(ref goal, value); } }
        public Player(string id, double gain) { this.id = id; goal = gain; new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "sound" }.Start(); }
        public void End() { end = true; }
        void Run()
        {
            IntPtr h = IntPtr.Zero, loop = IntPtr.Zero, heads = IntPtr.Zero, parts = IntPtr.Zero; int size = Marshal.SizeOf(typeof(Header)), flagAt = (int)Marshal.OffsetOf(typeof(Header), "Flags"), n = 0; const int Parts = 3;
            using (var free = new AutoResetEvent(false))
                try
                {
                    loop = Marshal.AllocHGlobal(Frames * 4); IntPtr to = loop; Make(id, (at_, l, r) => Marshal.WriteInt32(to, at_ * 4, (ushort)l | r << 16)); if (end) return;
                    var f = new Format { Tag = 1, Channels = 2, Rate = Rate, Bytes = Rate * 4, Align = 4, Bits = 16 }; int bad = waveOutOpen(out h, -1, ref f, free.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);   // -1: the default output, also when it changes; 0x50000: the event says when a part is done
                    if (bad != 0) { h = IntPtr.Zero; throw new InvalidOperationException("no output " + bad); }
                    heads = Marshal.AllocHGlobal(size * Parts); parts = Marshal.AllocHGlobal(Block * 4 * Parts);
                    for (; n < Parts; n++) { Marshal.StructureToPtr(new Header { Data = parts + n * Block * 4, Length = Block * 4 }, heads + n * size, false); if (waveOutPrepareHeader(h, heads + n * size, size) != 0) throw new InvalidOperationException("prepare"); Marshal.WriteInt32(heads + n * size, flagAt, Marshal.ReadInt32(heads + n * size, flagAt) | 1); }
                    var x = new short[Block * 2]; int at = 0, part = 0, last = 0; double gain = 0; bool on = true;
                    while (on || last > 0)
                    {
                        while ((Marshal.ReadInt32(heads + part * size, flagAt) & 1) != 0)   // 1: played
                        {
                            if (!on) { if (--last <= 0) break; part = (part + 1) % Parts; continue; }
                            Fill(loop, x, ref at, ref gain, end ? 0 : Interlocked.CompareExchange(ref goal, 0, -1)); Marshal.Copy(x, 0, parts + part * Block * 4, x.Length);
                            int e = waveOutWrite(h, heads + part * size, size); if (e != 0) throw new InvalidOperationException("write " + e); part = (part + 1) % Parts; if (end && gain == 0) { on = false; last = Parts; }   // the parts under way hold the fade to nothing
                        }
                        if ((on || last > 0) && !free.WaitOne(3000)) throw new InvalidOperationException("the output stopped answering");
                    }
                }
                catch (Exception e) { App.Log("sound: " + e.Message); App.UI.BeginInvoke(new Action(() => { if (player == this) { Stop(); Osd.Show("\uE783", "The sound stopped", -1); } })); }
                finally
                {
                    if (h != IntPtr.Zero) { waveOutReset(h); for (int i = 0; i < n; i++) waveOutUnprepareHeader(h, heads + i * size, size); waveOutClose(h); }
                    Marshal.FreeHGlobal(parts); Marshal.FreeHGlobal(heads); Marshal.FreeHGlobal(loop);
                }
        }
    }
    // the next part of the loop, its volume sliding from where it was to the goal, so nothing ever clicks
    internal static void Fill(IntPtr loop, short[] x, ref int at, ref double gain, double goal)
    {
        int n = x.Length / 2, first = Math.Min(n, Frames - at); Marshal.Copy(loop + at * 4, x, 0, first * 2); if (first < n) Marshal.Copy(loop, x, first * 2, (n - first) * 2); at = (at + n) % Frames;
        double step = (goal - gain) / n; for (int i = 0; i < n; i++) { gain += step; x[i * 2] = (short)(x[i * 2] * gain); x[i * 2 + 1] = (short)(x[i * 2 + 1] * gain); } gain = goal;
    }

    // ---- in the focus panel ----
    public static UIElement Row(Window w)
    {
        var p = new StackPanel { Margin = new Thickness(0, 16, 0, 0) }; p.Children.Add(Kit.Title("Sound")); var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -5, 9) }; p.Children.Add(tiles); var row = new WrapPanel(); p.Children.Add(row);
        Action<Border, bool> mark = (b, on) => { b.Background = on ? (System.Windows.Media.Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; };
        var play = Ids.Select((id, i) => { var b = new SoundTile(id, Names[i], () => Mix(id)) { Margin = new Thickness(0, 0, 0, 5) }; b.ToolTip = "Click more than one to mix them, up to three"; tiles.Children.Add(b); return b; }).ToArray();
        Border with = null; with = Kit.Pill("Start with focus", () => { bool on = !Settings.Bool("sound.focus", false); Settings.Set("sound.focus", on); mark(with, on); }); with.ToolTip = "The last sound starts with each focus round and stops at the break"; mark(with, Settings.Bool("sound.focus", false)); row.Children.Add(with);
        var bar = new BarSlider("\uE767") { Value = Volume, Margin = new Thickness(0, 4, 0, 0) }; bool moved = false; bar.Changed += v => { Loud(v); moved = true; }; p.Children.Add(bar); Action keep = () => { if (moved) { moved = false; Settings.Set("sound.vol", Math.Round(bar.Value, 2)); } }; bar.MouseLeftButtonUp += (s, e) => keep();
        Action paint = () => { for (int i = 0; i < play.Length; i++) play[i].On = Has(Ids[i]); }; paint(); Changed += paint; w.Closed += (s, e) => { Changed -= paint; keep(); }; return p;
    }
}
