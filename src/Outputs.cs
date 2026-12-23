using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// Where the sound comes out: the devices that are there, and which one is used. Windows says when that changes, so nothing is polled.
// shortcut: Windows has no documented way to choose the device for everybody. IPolicyConfig is what every sound switcher uses; should an update move it, the switch says so and nothing else breaks
static class Outputs
{
    public class Device { public string Id, Name, More, Glyph, Words; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyClient { }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Id; public uint Pid; }
    [StructLayout(LayoutKind.Explicit)] struct Value { [FieldOffset(0)] public ushort Kind; [FieldOffset(8)] public IntPtr Text; [FieldOffset(8)] public uint Number; [FieldOffset(16)] public IntPtr More; }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out ICollection all); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice dev); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice dev);
        [PreserveSig] int RegisterEndpointNotificationCallback(IListener to);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice dev); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IStore store); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore { [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetAt(uint i, out Key k); [PreserveSig] int GetValue(ref Key k, out Value v); }
    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IListener
    {
        [PreserveSig] int OnDeviceStateChanged(IntPtr id, int state); [PreserveSig] int OnDeviceAdded(IntPtr id); [PreserveSig] int OnDeviceRemoved(IntPtr id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, IntPtr id); [PreserveSig] int OnPropertyValueChanged(IntPtr id, Key k);
    }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod(); void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();   // never called: they only keep the next one in its place
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value v);
    static Key friendly = new Key { Id = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Pid = 14 }, form = new Key { Id = new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), Pid = 0 };

    // calls arrive on a thread of Windows' sound system, several for one change: they only ring, and the look comes a moment later
    class Listener : IListener
    {
        public int OnDeviceStateChanged(IntPtr id, int state) { return Ring(); } public int OnDeviceAdded(IntPtr id) { return Ring(); } public int OnDeviceRemoved(IntPtr id) { return Ring(); }
        public int OnDefaultDeviceChanged(int flow, int role, IntPtr id) { return flow == 0 ? Ring() : 0; } public int OnPropertyValueChanged(IntPtr id, Key k) { return 0; }
    }
    // by its id, not by a class of our own: the volume code already holds this same object under another class, and the two can't be told to be each other
    static object Com(string id) { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id))); }
    static readonly Listener listener = new Listener(); static IEnumerator heard; static readonly object gate = new object(); static int rung;
    static int Ring() { if (Interlocked.Exchange(ref rung, 1) == 0) Task.Delay(90).ContinueWith(t => { Interlocked.Exchange(ref rung, 0); Look(); }); return 0; }

    // these two are only touched on the UI thread
    public static List<Device> Now = new List<Device>(); public static string Current = ""; static bool known;
    public static event Action Changed; public static event Action<Device, Device> Moved;   // from, to
    public static bool Listening { get; private set; } public static bool Moving { get; private set; }   // Moving: the volume that changes now is only another device's
    public static Device In(string id) { return Now.FirstOrDefault(d => d.Id == id); }

    public static void Start()
    {
        Task.Run(() =>
        {
            try { heard = (IEnumerator)Com("BCDE0395-E52F-467C-8E3D-C4579291692E"); Listening = heard.RegisterEndpointNotificationCallback(listener) == 0; if (!Listening) App.Log("sound outputs: Windows doesn't tell about changes"); } catch (Exception e) { App.Log("sound outputs: " + e.Message); }
            Look();
        });
    }
    static void Look()
    {
        try
        {
            lock (gate) { string id; var all = Read(out id); App.UI.BeginInvoke(new Action(() => Take(all, id))); }
        }
        catch (Exception e) { App.Log("sound outputs: " + e.Message); }
    }
    static void Take(List<Device> all, string id)
    {
        var from = In(Current); bool moved = known && id != Current; Now = all; Current = id; known = true; var to = In(id);
        if (moved) { Moving = true; try { Audio.WatchDefault(); } catch (Exception e) { App.Log("volume listener: " + e.Message); } finally { Moving = false; } }
        if (moved && to != null && Moved != null) Moved(from, to); if (Changed != null) Changed();
    }
    internal static List<Device> Read(out string current)
    {
        var res = new List<Device>(); current = ""; var en = (IEnumerator)Com("BCDE0395-E52F-467C-8E3D-C4579291692E"); ICollection all; int n; IDevice d;
        if (en.GetDefaultAudioEndpoint(0, 1, out d) == 0) d.GetId(out current); if (en.EnumAudioEndpoints(0, 1, out all) != 0 || all.GetCount(out n) != 0) return res;   // only what is plugged in and switched on
        for (int i = 0; i < n; i++)
        {
            IStore p; string id; if (all.Item(i, out d) != 0 || d.GetId(out id) != 0 || d.OpenPropertyStore(0, out p) != 0) continue; Value v; string name = ""; int kind = 1;
            if (p.GetValue(ref friendly, out v) == 0) { if (v.Kind == 31) name = Marshal.PtrToStringUni(v.Text); PropVariantClear(ref v); } if (p.GetValue(ref form, out v) == 0) { if (v.Kind == 19) kind = (int)v.Number; PropVariantClear(ref v); }
            res.Add(Say(id, name, kind));
        }
        foreach (var same in res.GroupBy(x => x.Name).Where(g => g.Count() > 1)) foreach (var x in same) if (x.More.Length > 0) { x.Name += " (" + x.More + ")"; x.More = ""; }
        return res.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();   // the same order every time, so that "next" goes round
    }
    // Windows says "Headphones (WH-1000XM4 Stereo)" or "Speakers (Realtek(R) Audio)": the part a person knows it by comes first. kind: Windows' EndpointFormFactor
    internal static Device Say(string id, string full, int kind)
    {
        full = (full ?? "").Trim(); string what = full, by = ""; int cut = full.IndexOf(" ("); if (cut > 0 && full.EndsWith(")")) { what = full.Substring(0, cut); by = full.Substring(cut + 2, full.Length - cut - 3); }
        foreach (var tail in new[] { " Hands-Free AG Audio", " Hands-Free", " Stereo" }) if (by.EndsWith(tail)) by = by.Substring(0, by.Length - tail.Length); if (by.Length > 2 && char.IsDigit(by[0]) && by.Contains("- ")) by = by.Substring(by.IndexOf("- ") + 2);   // "2- USB Audio": Windows' own count
        string low = full.ToLowerInvariant(); bool ear = kind == 3 || kind == 5 || kind == 6 || low.Contains("headphone") || low.Contains("headset") || low.Contains("earbuds"), mic = kind == 5 || low.Contains("headset"), screen = kind == 9 || low.Contains("hdmi");
        bool chip = by.Length == 0 || new[] { "audio", "realtek", "sound" }.Any(by.ToLowerInvariant().Contains); if (ear && !chip && new[] { "Headphones", "Headset", "Headset Earphone", "Speakers", "Speaker" }.Contains(what)) { by = what; what = full.Substring(cut + 2, full.Length - cut - 3).Replace(" Hands-Free AG Audio", "").Replace(" Stereo", ""); }
        return new Device { Id = id, Name = what.Length == 0 ? "Sound output" : what, More = by, Glyph = ear ? mic ? "\uE95B" : "\uE7F6" : screen ? "\uE7F4" : "\uE7F5", Words = ear ? "headphones|earphones|earbuds|headset" : screen ? "monitor|screen|display|tv|hdmi" : "speakers|loudspeakers" };
    }

    // ---- switching ----
    public static void Use(string id)
    {
        if (id == Current) return;
        Task.Run(() =>
        {
            int r = -1; try { var p = (IPolicyConfig)Com("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"); string calls = "", music = ""; IDevice at; var en = (IEnumerator)Com("BCDE0395-E52F-467C-8E3D-C4579291692E"); if (en.GetDefaultAudioEndpoint(0, 1, out at) == 0) at.GetId(out music); if (en.GetDefaultAudioEndpoint(0, 2, out at) == 0) at.GetId(out calls);
                for (int role = 0; role < (calls == music ? 3 : 2); role++) { int one = p.SetDefaultEndpoint(id, role); if (role == 1) r = one; } } catch (Exception e) { App.Log("sound output: " + e.Message); }   // programs, music, and calls unless those have a device of their own
            if (r != 0) { App.Log("sound output: Windows says 0x" + r.ToString("x")); App.UI.BeginInvoke(new Action(() => { Osd.Show("\uE783", "Windows didn't switch the sound", -1); if (Changed != null) Changed(); })); }
            else Ring();
        });
    }
    internal static Device After(List<Device> all, string id) { return all.Count < 2 ? null : all[(all.FindIndex(d => d.Id == id) + 1) % all.Count]; }
    public static void Next() { var d = After(Now, Current); if (d != null) Use(d.Id); else Osd.Show(Now.Count == 0 ? "\uE74F" : Now[0].Glyph, Now.Count == 0 ? "No sound output" : "Only " + Now[0].Name, -1); }

    // ---- command bar and dock menu ----
    public static IEnumerable<Orders.Order> Read(string low) { return Find(Now, Current, low).Select(d => new Orders.Order { Glyph = d.Glyph, Text = d.Id == Current ? "Sound plays on " + d.Name : "Play sound on " + d.Name, Kind = d.Id == Current ? "Now" : "Sound output", Act = () => { if (d.Id == Current) Osd.Show(d.Glyph, d.Name, -1); else Use(d.Id); } }); }
    // typed in full: only then it comes before the apps, or "out" and Enter would move the sound instead of opening Outlook
    internal static bool Meant(string low) { return new[] { "output", "outputs", "sound output", "audio output", "switch sound" }.Contains(low) || Now.Any(d => d.Words.Split('|').Contains(low) || string.Equals(d.Name, low, StringComparison.CurrentCultureIgnoreCase)); }
    internal static List<Device> Find(List<Device> all, string now, string low)
    {
        if (low.Length < 3) return new List<Device>(); bool any = new[] { "output", "sound output", "audio output", "switch sound" }.Any(w => w.StartsWith(low));
        return all.Where(d => any || d.Words.Split('|').Any(w => w.StartsWith(low)) || d.Name.IndexOf(low, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(d => d.Id == now).Take(5).ToList();   // the one in use last: Enter is for a change
    }
    public static PopMenu Fill(PopMenu m) { foreach (var d in Now) { string id = d.Id; m.Item(id == Current ? "\uE73E" : d.Glyph, d.Name, () => Use(id), d.More.Length > 0 ? d.Name + ", " + d.More : d.Name); } return Now.Count > 0 ? m.Line() : m; }

    // for --selftest: Windows takes the listener and has the switch. Neither is used
    internal static bool Ready() { var en = (IEnumerator)Com("BCDE0395-E52F-467C-8E3D-C4579291692E"); bool ok = en.RegisterEndpointNotificationCallback(listener) == 0; GC.KeepAlive(en); return ok && Com("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9") is IPolicyConfig; }
    internal static List<Device> Sample() { return new List<Device> { Say("a", "Headphones (WH-1000XM4 Stereo)", 3), Say("b", "LG ULTRAGEAR (NVIDIA High Definition Audio)", 9), Say("c", "Speakers (Realtek(R) Audio)", 1) }; }
}

// The outputs in Control Center: the glass puck slides to the one you tap.
class OutputList : StackPanel
{
    readonly GlideRows rows; readonly Dictionary<object, Action<bool>> paint = new Dictionary<object, Action<bool>>(); string on = ""; static readonly Brush Bright = UI.B(0xE6FFFFFF);
    // volume: glides to where the new device has it
    public OutputList(double wide, BarSlider volume = null)
    {
        if (volume != null) { double v = 0, goal = 0, set = 0; var glide = new SpringRun(dt => { double x = volume.Value; if (volume.IsMouseCaptured || Math.Abs(x - set) > .004) return false; Notch.Step(ref x, ref v, goal, dt, 170, 24); bool more = Math.Abs(goal - x) > .002 || Math.Abs(v) > .01; volume.Value = set = more ? x : goal; return more; });   // someone else moved it: that wins
            string of = Outputs.Current; Unloaded += (s, e) => glide.Stop();
            moved = () => { if (Outputs.Current == of) return; of = Outputs.Current; try { bool m = Audio.Muted; goal = m ? 0 : Audio.Volume; volume.Icon = m ? "\uE74F" : "\uE767"; v = 0; set = volume.Value; glide.Go(); } catch (Exception e) { App.Log("volume: " + e.Message); } }; }
        var glass = new LinearGradientBrush(Theme.Shade(Theme.Accent, .25, 0x8C), Theme.Shade(Theme.Accent, -.1, 0x50), 90); glass.Freeze(); var edge = new LinearGradientBrush(Color.FromArgb(0x8C, 255, 255, 255), Color.FromArgb(0x1A, 255, 255, 255), 90); edge.Freeze();
        rows = new GlideRows(wide, 2, new Border { CornerRadius = new CornerRadius(14), Background = glass, BorderBrush = edge, BorderThickness = new Thickness(1) }); Children.Add(rows); Fill();
        Loaded += (s, e) => { Outputs.Changed -= Fill; Outputs.Changed += Fill; }; Unloaded += (s, e) => Outputs.Changed -= Fill;
    }
    readonly Action moved;
    void Fill()
    {
        if (moved != null) moved(); rows.Fill(Outputs.Now.Count < 2 ? new object[0] : Outputs.Now.Select(d => (object)d.Id), k => Make(Outputs.In((string)k))); Mark(Outputs.Current); Margin = new Thickness(0, Outputs.Now.Count < 2 ? 0 : 10, 0, 0);
        if (!IsLoaded) rows.Settle();   // the panel springs in itself
    }
    void Mark(string id) { if (id != on) { Action<bool> a; if (paint.TryGetValue(on, out a)) a(false); if (paint.TryGetValue(id, out a)) a(true); on = id; } rows.Choose(id); }
    FrameworkElement Make(Outputs.Device d)
    {
        var g = UI.Glyph(d.Glyph, 14, UI.White); var c = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Child = g, Background = UI.Tile }; var name = UI.Text(d.Name, 12.5, UI.White, FontWeights.SemiBold); var more = UI.Text(d.More, 10.5, UI.Grey, FontWeights.Normal); var names = new StackPanel { Margin = new Thickness(10, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center, Children = { name } }; if (d.More.Length > 0) names.Children.Add(more);
        Action<bool> p = x => { more.Foreground = x ? Bright : UI.Grey; c.Background = x ? (Brush)UI.Accent : UI.Tile; g.Foreground = x ? UI.OnAccent : UI.White; if (x && IsLoaded) GlassRow.Land(g, -9, -24); }; paint[d.Id] = p; if (d.Id == on || on.Length == 0 && d.Id == Outputs.Current) { p(true); on = d.Id; }
        DockPanel.SetDock(c, System.Windows.Controls.Dock.Left); return new GlassRow(new DockPanel { Height = 42, Margin = new Thickness(6, 0, 10, 0), Children = { c, names } }, 14, false, () => { if (Outputs.Current == d.Id) return; Mark(d.Id); Outputs.Use(d.Id); }, "Play all sound here");
    }
    internal void Try(string id, double seconds) { Mark(id); for (double t = 0; t < seconds; t += .01) rows.Step(.01); }   // for the pictures
}

// The new device rolls into the notch as a glass ball and knocks the old one away. Then its name follows, and sound rings go out from it.
class OutputBalls : Grid
{
    const double D = 32, R = D / 2, Room = 58, Tall = 54;
    class Ball
    {
        public double X, V, S = 1, VS; public readonly Grid All = new Grid { Width = D, Height = D, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5) }; public readonly Ellipse Tint = new Ellipse(); public readonly TextBlock Mark = UI.Glyph("", 15, UI.White);
        public readonly RotateTransform Turn = new RotateTransform(); public readonly ScaleTransform Size = new ScaleTransform(); public readonly TranslateTransform At = new TranslateTransform();
        public Ball() { All.Children.Add(new Ellipse { Fill = Grey }); All.Children.Add(Tint); Mark.RenderTransformOrigin = new Point(.5, .5); Mark.RenderTransform = Turn; All.Children.Add(Mark); All.Children.Add(new Ellipse { Fill = Shine, Stroke = Rim, StrokeThickness = 1 }); All.RenderTransform = new TransformGroup { Children = { Size, At } }; }
        public void Look(string glyph) { Mark.Text = glyph; Mark.Foreground = UI.OnAccent; var b = new RadialGradientBrush(Theme.Shade(UI.Accent.Color, .22, 0xFF), Theme.Shade(UI.Accent.Color, -.32, 0xFF)) { GradientOrigin = new Point(.36, .24), Center = new Point(.5, .46), RadiusX = .62, RadiusY = .62 }; b.Freeze(); Tint.Fill = b; }
    }
    static readonly Brush Grey = Fz(new RadialGradientBrush(Color.FromRgb(0x6A, 0x6A, 0x74), Color.FromRgb(0x2A, 0x2A, 0x31)) { GradientOrigin = new Point(.36, .24) }), Rim = Fz(new LinearGradientBrush(Color.FromArgb(0x9C, 255, 255, 255), Color.FromArgb(0x16, 255, 255, 255), 90)),
        Shine = Fz(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x8C, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x20, 255, 255, 255), .55), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }) { Center = new Point(.4, .16), GradientOrigin = new Point(.38, .1), RadiusX = .5, RadiusY = .34 });
    static Geometry Fz_(Geometry g) { g.Freeze(); return g; }   // the balls come and go at the edge of the notch
    static Brush Fz(Brush b) { b.Freeze(); return b; }

    Ball now = new Ball(), old = new Ball(); readonly Ellipse[] rings = new Ellipse[2]; readonly ScaleTransform[] rs = new ScaleTransform[2]; readonly SpringRun run; double since = -1, open, vo, want, wx = 18, wv; bool leaving;
    readonly TextBlock name = UI.Text("", 13, UI.White, FontWeights.SemiBold), more = UI.Text("Sound plays here", 10.5, UI.Grey, FontWeights.Normal); readonly StackPanel words; readonly TranslateTransform wt = new TranslateTransform();
    public OutputBalls()
    {
        run = new SpringRun(Step); Visibility = Visibility.Collapsed; IsHitTestVisible = false; Height = Tall; HorizontalAlignment = HorizontalAlignment.Center; var stage = new Grid { Width = Room };
        for (int i = 0; i < 2; i++) { rs[i] = new ScaleTransform(); rings[i] = new Ellipse { Width = D, Height = D, Stroke = UI.Accent, StrokeThickness = 1.4, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(Home, 0, 0, 0), RenderTransformOrigin = new Point(.5, .5), RenderTransform = rs[i] }; stage.Children.Add(rings[i]); }
        name.MaxWidth = 300; words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, RenderTransform = wt, Margin = new Thickness(0, 0, 0, 2), Children = { name, more } }; Clip = Fz_(new RectangleGeometry(new Rect(-13, 0, 2000, Tall))); stage.Children.Add(old.All); stage.Children.Add(now.All); Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { stage, words } });
    }
    const double Home = 13;
    public double Wide { get { words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Room + words.DesiredSize.Width + 26; } }

    public void Go(Outputs.Device from, Outputs.Device to, bool fresh)
    {
        var b = old; old = now; now = b;   // again while it still rolls: the last one is knocked away from where it is
        if (fresh) { old.X = 0; old.V = 0; old.S = 1; old.VS = 0; open = .5; vo = 0; } if (from != null) old.Look(from.Glyph); old.All.Visibility = from == null ? Visibility.Collapsed : Visibility.Visible;
        now.X = -Room; now.V = 210; now.S = 1; now.VS = 0; now.Look(to.Glyph); name.Text = to.Name; since = -1; wx = 18; wv = 0; want = 1; leaving = false; Pose(); run.Go();
    }
    public void Gather() { if (want == 0) return; want = 0; run.Go(); }
    internal void Settle() { run.Stop(); for (int i = 0; i < 400 && Step(.02); i++) { } }

    internal bool Step(double time)
    {
        for (; time > 0; time -= .005)
        {
            double dt = Math.Min(.005, time); Notch.Step(ref now.X, ref now.V, 0, dt, 150, 18); Notch.Step(ref open, ref vo, want, dt, want == 0 ? 320 : 240, want == 0 ? 36 : 21);
            if (!leaving && now.X > -D && (since < 0)) { leaving = true; since = 0; old.V = Math.Max(old.V, now.V * 1.2); now.V *= .55; now.VS -= 5.5; old.VS -= 7; }   // they touch: most of the push goes over
            if (leaving) { old.V += 60 * dt; old.X += old.V * dt; if (old.X < now.X + D) old.X = now.X + D; since += dt; if (since > .12) Notch.Step(ref wx, ref wv, 0, dt, 210, 19); }
            Notch.Step(ref now.S, ref now.VS, 1, dt, 620, 20); Notch.Step(ref old.S, ref old.VS, 1, dt, 620, 20);
        }
        bool moving = since < .95 || Math.Abs(now.X) > .1 || Math.Abs(now.V) > 1 || Math.Abs(1 - now.S) > .003 || Math.Abs(now.VS) > .04 || Math.Abs(want - open) > .004 || Math.Abs(vo) > .02 || Math.Abs(wx) > .1 || Math.Abs(wv) > 1;
        if (!moving) { now.X = now.V = now.VS = vo = wx = wv = 0; now.S = 1; open = want; } Pose(); return moving;
    }
    static double In01(double x) { return Math.Max(0, Math.Min(1, x)); }
    void Pose()
    {
        double o = Math.Max(0, open);
        foreach (var b in new[] { now, old }) { b.At.X = Home + b.X; b.Turn.Angle = b.X / R * 57.3; b.Size.ScaleX = b.S * (.6 + .4 * o); b.Size.ScaleY = (2 - b.S) * (.6 + .4 * o); }
        double gone = leaving ? In01(old.X / 78) : 0; now.All.Opacity = In01((now.X + Room) / 12) * In01(o * 1.3); now.Tint.Opacity = 1; old.Tint.Opacity = 1 - In01(gone * 2.4); old.Mark.Foreground = gone > .2 ? UI.White : UI.OnAccent; old.All.Opacity = (1 - gone * gone) * In01(o * 1.3);
        wt.X = wx; words.Opacity = leaving ? In01((since - .15) / .16) * In01(o) : 0;
        for (int i = 0; i < 2; i++) { double t = In01((since - .16 - i * .17) / .55), e = 1 - (1 - t) * (1 - t); rs[i].ScaleX = rs[i].ScaleY = 1 + e * .62; rings[i].Opacity = t <= 0 || t >= 1 ? 0 : (1 - t) * .75 * In01(o); }
    }
    // eight moments, for --render
    internal static Window Film()
    {
        var all = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; var s = Outputs.Sample();
        foreach (double t in new[] { .04, .09, .13, .17, .23, .3, .42, .7, 1.2 })
        {
            var d = new OutputBalls { Visibility = Visibility.Visible }; d.Go(s[2], s[0], true); d.run.Stop(); if (!SystemParameters.ClientAreaAnimation) { d.now.X = -Room; d.now.V = 210; d.since = -1; d.leaving = false; d.old.X = d.old.V = 0; d.open = .5; d.wx = 18; } for (double x = 0; x < t; x += .005) { if (x >= 1.16) d.want = 0; d.Step(.005); }
            all.Children.Add(new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(0, 0, 27, 27), Margin = new Thickness(6), Width = d.Wide, Height = Tall, Child = d });
        }
        return new Window { Content = all };
    }
}

partial class Notch
{
    readonly OutputBalls balls = new OutputBalls(); bool ballsOn;
    void HearOutputs() { osd.Children.Add(balls); Outputs.Moved += ShowOutput; Closed += (s, e) => Outputs.Moved -= ShowOutput; }
    internal void ShowOutput(Outputs.Device from, Outputs.Device to)
    {
        if (expanded || !Settings.Enabled || !Settings.Osd) return; bool fresh = !ballsOn || DateTime.Now >= osdUntil; NoAct(); ballsOn = true; deskOn = false; osdUntil = DateTime.Now.AddMilliseconds(2100); balls.Go(from, to, fresh); Layout();
    }
    internal void TryOutput() { var s = Outputs.Sample(); int i = DateTime.Now.Second % 3; ShowOutput(s[i], s[(i + 1) % 3]); }   // only the picture, nothing is switched
}
