using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Out = Sounds;

// Every key sounds like a good keyboard, left keys from the left. The sounds are made here, no recordings. It hears that a key went down and where it sits; it keeps nothing.
static class TypeSound
{
    public static readonly string[] Names = { "Thock", "Click", "Cream", "Typewriter", "Bubble", "Wood" }, Says = { "Deep and soft", "Sharp, with a snap", "Smooth and round", "Metal arms, and a bell at Enter", "Small drops", "Little blocks" };
    const int Rate = 44100, Block = 384, Parts = 4, Kinds = 3; static volatile int chosen; static double volume = .5; static readonly bool[] down = new bool[256]; static float[][] made; static int madeFor; public static bool Mute;   // Mute: while the piano is open
    internal class Voice { public float[] From; public double At, Step; public float L, R; public volatile bool Off; }   // Off: let go, it fades within a tenth of a second
    static readonly List<Voice> voices = new List<Voice>(); static readonly AutoResetEvent wake = new AutoResetEvent(false); static bool playing; static readonly Random rnd = new Random(); static int broken;
    public static int Chosen { get { return chosen; } }   // 0: off
    public static void Start() { Action read = () => { volume = Settings.Num("type.volume", .5, 0, 1); chosen = Settings.Enabled ? (int)Settings.Num("type.sound", 0, 0, Names.Length) : 0; }; read(); Settings.Changed += read; }
    public static void Pick(int n) { Settings.Set("type.sound", n); }

    // where a key sits, 0 left to 1 right, and how large it is: 0 letters, 1 space and the like, 2 Enter
    internal static double Place(int vk) { foreach (string row in new[] { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" }) { int i = row.IndexOf((char)vk); if (i >= 0) return (i + .5 + (row.Length == 9 ? .3 : row.Length == 7 ? .8 : 0)) / 11.5; } return vk == 0x20 ? .45 : vk == 0x09 || vk == 0x14 || vk == 0xA0 || vk == 0xA2 || vk == 0x1B || vk == 0x5B ? .02 : vk == 0x0D || vk == 0x08 || vk == 0xA1 || vk == 0xA3 || vk >= 0x21 && vk <= 0x2E ? .95 : .8; }
    internal static int Size(int vk) { return vk == 0x0D ? 2 : vk == 0x20 || vk == 0x08 || vk == 0x09 || vk == 0x14 || vk == 0xA0 || vk == 0xA1 ? 1 : 0; }
    // from the keyboard hook, for every key: only queues
    public static void Key(int vk, bool press) { int kind = chosen; if (vk < 0 || vk > 255 || vk >= 0xAD && vk <= 0xB7) return; if (kind == 0 || Mute) { down[vk] = false; return; } if (press == down[vk]) return; down[vk] = press; Play(kind, vk, press); }   // a held key repeats, and is silent
    // a longer sound of someone else, at this pitch; the same output, the same thread
    public static Voice Note(float[] wave, double step, double loud, double x) { if (Environment.TickCount - broken < 0) return null; var v = new Voice { From = wave, Step = step, L = (float)(loud * Math.Sqrt(1 - x * .6)), R = (float)(loud * Math.Sqrt(.4 + x * .6)) }; lock (voices) { if (voices.Count > 22) voices.RemoveAt(0); voices.Add(v); Wake(); } wake.Set(); return v; }
    // opens the output ahead of the first note: that takes a moment. It stays open while Mute is on
    public static void Ready() { lock (voices) Wake(); wake.Set(); }
    static void Wake() { if (playing) return; playing = true; new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "typing" }.Start(); }
    public static void Play(int kind, int vk, bool press)
    {
        if (Environment.TickCount - broken < 0) return; double x = Place(vk), v = volume * volume * (press ? 1 : .42);
        lock (voices) { if (made == null || madeFor != kind) { made = null; madeFor = kind; } if (voices.Count > 14) voices.RemoveAt(0); voices.Add(new Voice { At = Size(vk) + (press ? 0 : Kinds), Step = .94 + rnd.NextDouble() * .12, L = (float)(v * Math.Sqrt(1 - x * .7)), R = (float)(v * Math.Sqrt(.3 + x * .7)) }); Wake(); } wake.Set();
    }

    // ---- making them ----
    internal static float[] Make(int kind, int size, bool press)
    {
        var r = new Random(kind * 31 + size * 7 + (press ? 1 : 0)); int n = (int)(Rate * (kind == 4 && size == 2 && press ? 1.1 : press ? .14 : .07)); var b = new double[n]; double big = size == 0 ? 1 : size == 1 ? .74 : .82;
        Action<double, double, double, double> ring = (hz, loud, ms, late) => { int from = (int)(late * Rate / 1000); double p = r.NextDouble() * .6; for (int i = from; i < n; i++) { double t = (i - from) / (double)Rate; b[i] += loud * Math.Exp(-t * 1000 / ms) * Math.Sin(2 * Math.PI * hz * t + p) * Math.Min(1, t * 2600); } };
        Action<double, double, double, double> hiss = (soft, loud, ms, late) => { int from = (int)(late * Rate / 1000); double a = 0, c = 0; for (int i = from; i < n; i++) { double t = (i - from) / (double)Rate, w = r.NextDouble() * 2 - 1; a += soft * (w - a); c += soft * .12 * (a - c); b[i] += loud * (a - c) * Math.Exp(-t * 1000 / ms) * Math.Min(1, t * 5000); } };
        double q = press ? 1 : 1.25; switch (kind)
        {
            case 1: ring(148 * big * q, .8, 26, 0); ring(262 * big * q, .5, 17, 0); ring(610 * big * q, .16, 8, 0); hiss(.16, 1.1, 7, 0); break;
            case 2: hiss(.85, 1.1, 1.6, 0); ring(3650 * q, .3, 4, 0); ring(2380 * q, .22, 6, 0); ring(330 * big, .34, 13, 3); if (press) hiss(.7, .7, 2.4, 9); break;
            case 3: ring(208 * big * q, .62, 20, 0); ring(415 * big * q, .4, 14, 0); ring(905 * big * q, .1, 6, 0); hiss(.24, .55, 5, 0); break;
            case 4: hiss(.7, 1.3, 6, 0); ring(1240 * big, .3, 13, 0); ring(2790, .15, 9, 1); ring(176, .5, 18, 1); if (press) hiss(.5, .6, 9, 16); if (size == 2 && press) { ring(2093, .3, 260, 90); ring(4210, .1, 170, 90); } break;
            case 5: { double ph = 0; for (int i = 0; i < n; i++) { double t = i / (double)Rate, hz = (press ? 430 : 700) * big * (1 + t * (press ? 15 : 24)); ph += 2 * Math.PI * hz / Rate; b[i] = .8 * Math.Sin(ph) * Math.Exp(-t * 1000 / (press ? 24 : 11)) * Math.Min(1, t * 900); } break; }
            default: ring(520 * big * q, .6, 17, 0); ring(1370 * big * q, .32, 9, 0); ring(2240 * big * q, .14, 5, 0); hiss(.4, .5, 2.6, 0); break;
        }
        double most = b.Max(v => Math.Abs(v)); var f = new float[n]; int fade = Rate / 200; for (int i = 0; i < n; i++) f[i] = (float)(b[i] / most * .8 * Math.Min(1, (n - i) / (double)fade)); return f;
    }
    // adds what sounds now into one part; false when nothing sounds any more
    static bool Mix(short[] x)
    {
        int kind; lock (voices) kind = made == null && voices.Any(v => v.From == null) ? madeFor : 0; if (kind > 0) { var fresh = Enumerable.Range(0, Kinds * 2).Select(i => Make(kind, i % Kinds, i < Kinds)).ToArray(); lock (voices) if (madeFor == kind) made = fresh; }   // outside the lock: the keyboard must never wait for it
        var sum = new float[x.Length]; bool any; lock (voices)
        {
            if (made == null && voices.Any(v => v.From == null)) return true;   // another kind was picked just now: the next part has it
            for (int k = voices.Count - 1; k >= 0; k--) { var v = voices[k]; if (v.From == null) { v.From = made[(int)v.At]; v.At = 0; } for (int i = 0; i < x.Length; i += 2) { int j = (int)v.At; if (j + 1 >= v.From.Length) { voices.RemoveAt(k); break; } float a = (float)(v.At - j), s = v.From[j] * (1 - a) + v.From[j + 1] * a; sum[i] += s * v.L; sum[i + 1] += s * v.R; v.At += v.Step; if (v.Off) { v.L *= .9991f; v.R *= .9991f; } } } any = voices.Count > 0;
        }
        for (int i = 0; i < x.Length; i++) x[i] = (short)(Math.Tanh(sum[i]) * 32000); return any;
    }
    // the output is open only while you type: eight quiet seconds, and it is closed
    static void Run()
    {
        IntPtr h = IntPtr.Zero, heads = IntPtr.Zero, parts = IntPtr.Zero; int size = Marshal.SizeOf(typeof(Out.Header)), flagAt = (int)Marshal.OffsetOf(typeof(Out.Header), "Flags"), n = 0;
        using (var free = new AutoResetEvent(false))
            try
            {
                var f = new Out.Format { Tag = 1, Channels = 2, Rate = Rate, Bytes = Rate * 4, Align = 4, Bits = 16 }; if (Out.waveOutOpen(out h, -1, ref f, free.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) { h = IntPtr.Zero; throw new InvalidOperationException("no output"); }
                heads = Marshal.AllocHGlobal(size * Parts); parts = Marshal.AllocHGlobal(Block * 4 * Parts); for (; n < Parts; n++) { Marshal.StructureToPtr(new Out.Header { Data = parts + n * Block * 4, Length = Block * 4 }, heads + n * size, false); if (Out.waveOutPrepareHeader(h, heads + n * size, size) != 0) throw new InvalidOperationException("prepare"); Marshal.WriteInt32(heads + n * size, flagAt, Marshal.ReadInt32(heads + n * size, flagAt) | 1); }
                var x = new short[Block * 2]; int part = 0; while (true)
                {
                    bool any = true; while (any && (Marshal.ReadInt32(heads + part * size, flagAt) & 1) != 0) { any = Mix(x); Marshal.Copy(x, 0, parts + part * Block * 4, x.Length); int e = Out.waveOutWrite(h, heads + part * size, size); if (e != 0) throw new InvalidOperationException("write " + e); part = (part + 1) % Parts; }
                    if (any) { if (!free.WaitOne(3000)) throw new InvalidOperationException("the output stopped answering"); continue; }
                    if (wake.WaitOne(8000) || Mute) continue; lock (voices) if (voices.Count == 0) { playing = false; return; }   // asleep between keys, no work at all
                }
            }
            catch (Exception e) { App.Log("typing sound: " + e.Message); lock (voices) { voices.Clear(); playing = false; } broken = Environment.TickCount + 10000; }   // no speakers: tries again after ten seconds
            finally { if (h != IntPtr.Zero) { Out.waveOutReset(h); for (int i = 0; i < n; i++) Out.waveOutUnprepareHeader(h, heads + i * size, size); Out.waveOutClose(h); } Marshal.FreeHGlobal(parts); Marshal.FreeHGlobal(heads); }
    }
    public static string State { get { return Chosen == 0 ? "Off" : Names[Chosen - 1]; } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, "^(?:typing sounds?|keyboard sounds?|key sounds?|mechanical keyboard|klack|thock)( off| on)?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string w = m.Groups[1].Value.Trim().ToLowerInvariant();
        if (w.Length > 0) yield return new Orders.Order { Glyph = "\uE765", Text = "Typing sounds " + w, Kind = "Now " + State.ToLower(), Act = () => { Pick(w == "off" ? 0 : Math.Max(1, (int)Settings.Num("type.last", 1, 1, Names.Length))); Osd.Show("\uE765", "Typing sounds " + w, -1); } }; else yield return new Orders.Order { Glyph = "\uE765", Text = "Typing sounds", Kind = State, Act = () => App.Open(new TypeSoundPanel()) };
    }
}

class TypeSoundPanel : DropPanel
{
    static readonly int[] tones = { 0x4B5A78, 0x3E7FD0, 0xE3D3B8, 0x3A3A40, 0x47B5C6, 0xB07A4C }; readonly List<Cap> caps = new List<Cap>();
    public TypeSoundPanel() : base(470)
    {
        Title = "Typing sounds"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; var stop = Kit.Pill("Off", () => { TypeSound.Pick(0); Mark(); }); DockPanel.SetDock(stop, Dock.Right); head.Children.Add(stop); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        for (int i = 0; i < TypeSound.Names.Length; i++) { int n = i + 1; var cap = new Cap(tones[i]); caps.Add(cap); var s = new StackPanel { Margin = new Thickness(4, 12, 4, 11) }; s.Children.Add(cap); var t = UI.Text(TypeSound.Names[i], 13, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(t); var d = UI.Text(TypeSound.Says[i], 10.5, UI.Grey, FontWeights.Normal); d.TextAlignment = TextAlignment.Center; d.TextWrapping = TextWrapping.Wrap; d.Height = 28; s.Children.Add(d); var b = UI.Clickable(s, 17, () => { }, null); System.Windows.Automation.AutomationProperties.SetName(b, TypeSound.Names[i]); b.Background = UI.Tile; b.Margin = new Thickness(3); b.PreviewMouseLeftButtonDown += (o, e) => { cap.Press(true); TypeSound.Play(n, 0x47, true); }; b.PreviewMouseLeftButtonUp += (o, e) => { cap.Press(false); TypeSound.Play(n, 0x47, false); Settings.Set("type.last", n); TypeSound.Pick(n); Mark(); }; b.MouseLeave += (o, e) => cap.Press(false); g.Children.Add(b); if (Motions.Any) Mat.Pop(b, 40 + i * 45); }
        Body.Children.Add(g); var h = UI.Text("Volume", 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(4, 12, 0, 6); Body.Children.Add(h); var v = new BarSlider("\uE767") { Value = Settings.Num("type.volume", .5, 0, 1) }; System.Windows.Automation.AutomationProperties.SetName(v, "Volume of the typing sounds"); v.Changed += x => { Settings.Set("type.volume", Math.Round(x, 2)); TypeSound.Play(Math.Max(1, TypeSound.Chosen), 0x47, true); }; Body.Children.Add(v);
        var tip = UI.Text("Click one and type. The sounds are made on your PC, and nothing you type is kept.", 11.5, UI.Grey, FontWeights.Normal); tip.TextWrapping = TextWrapping.Wrap; tip.Margin = new Thickness(4, 10, 0, 0); Body.Children.Add(tip); Mark();
    }
    void Mark() { for (int i = 0; i < caps.Count; i++) caps[i].On = TypeSound.Chosen == i + 1; }
    // a keycap seen from above and a little in front; it goes down under the finger and springs back
    class Cap : FrameworkElement
    {
        readonly Color c; double at, v, to; bool on; readonly SpringRun run; public bool On { set { on = value; InvalidateVisual(); } }
        public Cap(int rgb) { c = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); Width = 62; Height = 56; HorizontalAlignment = HorizontalAlignment.Center; run = new SpringRun(dt => { v += ((to - at) * 900 - v * 24) * dt; at += v * dt; InvalidateVisual(); return Math.Abs(to - at) + Math.Abs(v) * .02 > .003; }); }
        public void Press(bool down) { double w = down ? 1 : 0; if (w == to) return; to = w; if (Motions.Any) run.Go(); else { at = to; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext d)
        {
            double y = at * 5; d.DrawRoundedRectangle(Mat.S(Color.FromArgb(0x55, 0, 0, 0)), null, new Rect(3, 8, 56, 47), 13, 13); d.DrawRoundedRectangle(Mat.Down(Theme.Shade(c, -.25, 255), Theme.Shade(c, -.5, 255)), null, new Rect(4, 3 + y, 54, 50 - y), 12, 12); d.DrawRoundedRectangle(Mat.Down(Theme.Shade(c, .22, 255), c), new Pen(Mat.S(Color.FromArgb(0x55, 255, 255, 255)), 1), new Rect(9, 3 + y, 44, 38), 10, 10); d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(0x3C, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), null, new Rect(12, 5 + y, 38, 15), 8, 8);
            if (on) { d.DrawEllipse(Mat.S(Color.FromArgb(0x55, UI.Accent.Color.R, UI.Accent.Color.G, UI.Accent.Color.B)), null, new Point(31, 22 + y), 9, 9); d.DrawEllipse(UI.Accent, new Pen(Brushes.White, 1.4), new Point(31, 22 + y), 4.6, 4.6); }
        }
    }
}
