using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// ---- volume per app: every program that is playing or has played sound on the default speakers ----
static class AppVolume
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager { int a(); int b(); [PreserveSig] int GetSessionEnumerator(out IList list); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IList { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IControl { [PreserveSig] int GetState(out int state); int b(); int c(); int d(); int e(); int f(); int g(); int h(); int i(); int j(); int k(); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession(); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume { [PreserveSig] int SetMasterVolume(float v, ref Guid g); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { [PreserveSig] int GetPeakValue(out float v); }

    // One row: a program with all its sound streams (a browser has several).
    public class Item
    {
        public string Name, Path, Key; public bool Playing;   // Key: the way the dock and Start know the app
        internal readonly List<object> Streams = new List<object>();
        public double Volume { get { float v; ((IVolume)Streams[0]).GetMasterVolume(out v); return v; } set { var g = Guid.Empty; foreach (IVolume s in Streams) { s.SetMasterVolume((float)Math.Max(0, Math.Min(1, value)), ref g); s.SetMute(false, ref g); } } }
        // each stream's own volume, muted or not
        public float[] Levels { get { return Streams.Select(s => { float v; ((IVolume)s).GetMasterVolume(out v); return v; }).ToArray(); } set { var g = Guid.Empty; for (int i = 0; i < Streams.Count; i++) ((IVolume)Streams[i]).SetMasterVolume(value[i], ref g); } }
        public double Peak { get { double most = 0; foreach (var s in Streams) { float v; if (((IMeter)s).GetPeakValue(out v) == 0) most = Math.Max(most, v); } return most; } }
        public bool Muted { get { bool m; ((IVolume)Streams[0]).GetMute(out m); return m; } set { var g = Guid.Empty; foreach (IVolume s in Streams) s.SetMute(value, ref g); } }
    }
    // a program's key and name, looked up once: its name is read from its file. From the dock's thread and the screen's
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Tuple<string, string>> known = new System.Collections.Concurrent.ConcurrentDictionary<string, Tuple<string, string>>();
    static Tuple<string, string> Who(uint pid, string path)
    {
        if (path.Length == 0) return Tuple.Create("", "Windows sounds"); if (known.Count > 200) known.Clear();
        return known.GetOrAdd(pid + "|" + path, k => { string id = path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0 ? AppId.OfProcess(pid) : null; return Tuple.Create(id != null ? AppId.Key(id) : path, BgApps.Describe(path, null, System.IO.Path.GetFileName(path))); });
    }
    public static List<Item> Read()
    {
        var all = new List<Item>(); IList list; int n; var m = (IManager)Audio.Speakers(typeof(IManager).GUID); if (m == null || m.GetSessionEnumerator(out list) != 0 || list.GetCount(out n) != 0) return all;
        for (int i = 0; i < n; i++)
        {
            object o; int state; uint pid; if (list.GetSession(i, out o) != 0) continue; var c = (IControl)o; if (c.GetState(out state) != 0 || state == 2) continue;   // 2: that program has closed
            bool system = c.IsSystemSoundsSession() == 0; c.GetProcessId(out pid); string path = system ? "" : Native.ProcessPath(pid); if (!system && string.IsNullOrEmpty(path)) continue;
            var it = all.FirstOrDefault(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)); var who = Who(pid, path); if (it == null) all.Add(it = new Item { Path = path, Key = who.Item1, Name = who.Item2 });
            it.Streams.Add(o); if (state == 1) it.Playing = true;
        }
        return all.OrderByDescending(x => x.Playing).ThenBy(x => x.Path.Length == 0).ThenBy(x => x.Name).ToList();
    }
}

class MixerPanel : DropPanel
{
    public MixerPanel() : base(400)
    {
        Body.Children.Add(Kit.Title("App volume")); var list = new StackPanel(); List<AppVolume.Item> all;
        try { all = AppVolume.Read(); } catch (Exception e) { App.Log("app volume: " + e.Message); all = new List<AppVolume.Item>(); }
        if (all.Count == 0) Body.Children.Add(UI.Text("No app has played sound yet.", 12.5, UI.Grey, FontWeights.Normal));
        foreach (var x in all)
        {
            var it = x; var head = new DockPanel { Margin = new Thickness(2, 0, 2, 7) }; var pic = it.Path.Length == 0 ? null : ShellIcon.Get(it.Path, 40);
            UIElement ic = pic != null ? (UIElement)new Image { Source = pic, Width = 20, Height = 20 } : UI.Glyph("\uE7F4", 15, UI.White); DockPanel.SetDock(ic, Dock.Left); head.Children.Add(ic);
            var pct = UI.Text("", 12, UI.Grey, FontWeights.SemiBold); DockPanel.SetDock(pct, Dock.Right); head.Children.Add(pct);
            var name = UI.Text(it.Name, 13, UI.White, FontWeights.SemiBold); name.Margin = new Thickness(9, 0, 8, 0); name.TextTrimming = TextTrimming.CharacterEllipsis; head.Children.Add(name);
            var bar = new BarSlider("\uE767") { ToolTip = "Drag or scroll. Click the speaker to mute." }; System.Windows.Automation.AutomationProperties.SetName(bar, it.Name + ", volume"); Action show = () => { bool m = it.Muted; bar.Value = m ? 0 : it.Volume; bar.Icon = m ? "\uE74F" : "\uE767"; pct.Text = m ? "Muted" : Math.Round(it.Volume * 100) + "%"; };
            bar.Changed += v => { it.Volume = v; bar.Icon = "\uE767"; pct.Text = Math.Round(v * 100) + "%"; }; bar.IconClick = () => { it.Muted = !it.Muted; show(); }; show();
            list.Children.Add(Card(new StackPanel { Children = { head, bar } }));
        }
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 470, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden });
    }
}

// ---- network speed: what came in and went out since the last look, on every connection that leads outside ----
class NetSpeed
{
    long down, up; DateTime at;
    public string Down = "\u2013", Up = "\u2013";
    public void Look()
    {
        long d = 0, u = 0;
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.GetIPProperties().GatewayAddresses.Count == 0) continue;
                var s = n.GetIPStatistics(); d += s.BytesReceived; u += s.BytesSent;
            }
        }
        catch (NetworkInformationException) { return; }
        var now = DateTime.UtcNow; double sec = (now - at).TotalSeconds; if (at != default(DateTime) && sec > .2 && d >= down && u >= up) { Down = Says((d - down) / sec); Up = Says((u - up) / sec); }
        down = d; up = u; at = now;
    }
    internal static string Says(double perSecond) { return perSecond >= 1048576 ? (perSecond / 1048576).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s" : Math.Round(perSecond / 1024) + " KB/s"; }
}

// ---- screen time: off until you turn it on; which app was in front, in a file on this PC, for two weeks ----
static class ScreenTime
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "screentime.txt"); const int Step = 5, Keep = 14;
    static readonly Dictionary<string, Dictionary<string, int>> days = new Dictionary<string, Dictionary<string, int>>(); static int unsaved;   // day, then app, then seconds
    static readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Step) };
    public static bool On { get { return Settings.Bool("screentime.on", false); } }
    public static string Key(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

    public static void Start()
    {
        if (File.Exists(File_)) Load(File.ReadAllLines(File_)); t.Tick += (s, e) => Look();
        Action sync = () => { if (On == t.IsEnabled) return; if (On) t.Start(); else { t.Stop(); Save(); } }; sync(); Settings.Changed += sync; Application.Current.Exit += (s, e) => Save();
    }
    static void Look()
    {
        if (!Settings.Enabled || Native.IdleSeconds() > 120 && !(Media.Playing && Native.ForegroundIsFullscreen())) return;   // away from the PC; a film in full screen still counts
        uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); string path = Native.ProcessPath(pid); if (string.IsNullOrEmpty(path)) return;
        string exe = Path.GetFileName(path).ToLowerInvariant(); if (exe == "lockapp.exe" || exe == "logonui.exe" || exe == "germunotch.exe") return;
        string app = BgApps.Describe(path, null, Path.GetFileName(path)); int was; Day(DateTime.Now).TryGetValue(app, out was); Add(days, Key(DateTime.Now), app, Step); Limits.Look(app, was, was + Step); if (++unsaved >= 12) Save();
    }
    internal static void Add(Dictionary<string, Dictionary<string, int>> to, string day, string app, int sec) { Dictionary<string, int> d; if (!to.TryGetValue(day, out d)) to[day] = d = new Dictionary<string, int>(); int n; d.TryGetValue(app, out n); d[app] = n + sec; }
    static void Load(string[] lines) { foreach (var l in lines) { var p = l.Split('\t'); int n; if (p.Length == 3 && int.TryParse(p[2], out n)) Add(days, p[0], p[1], n); } }
    static void Save()
    {
        if (unsaved == 0) return; unsaved = 0; string old = Key(DateTime.Now.AddDays(-Keep)); foreach (var k in days.Keys.Where(k => string.CompareOrdinal(k, old) < 0).ToList()) days.Remove(k);
        Settings.Write(File_, days.OrderBy(d => d.Key).SelectMany(d => d.Value.Select(a => d.Key + "\t" + a.Key.Replace("\t", " ") + "\t" + a.Value)));
    }
    internal static void Demo() { if (!App.Shooting) return; days.Clear(); var r = new Random(4); var l = new[] { "Google Chrome", "Visual Studio Code", "Steam", "Telegram", "File Explorer" }; for (int i = 0; i < 7; i++) for (int k = 0; k < 5; k++) Add(days, Key(DateTime.Now.AddDays(-i)), l[k], i == 0 ? new[] { 5400, 4200, 3900, 1500, 420 }[k] : r.Next(300, 8000)); }   // only for pictures
    public static void Clear() { days.Clear(); unsaved = 0; if (File.Exists(File_)) File.Delete(File_); }
    public static Dictionary<string, int> Day(DateTime d) { Dictionary<string, int> r; return days.TryGetValue(Key(d), out r) ? r : new Dictionary<string, int>(); }
    internal static string Says(int sec) { int m = sec / 60; return m < 60 ? m + " min" : m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : ""); }
}

class ScreenTimePanel : DropPanel
{
    readonly StackPanel page = new StackPanel(); static readonly Brush hot = Mat.S(Color.FromRgb(0xF4, 0x7A, 0x5A));
    public ScreenTimePanel() : base(400) { Body.Children.Add(Kit.Title("Screen time")); Body.Children.Add(page); Show(DateTime.Today); }
    void Show(DateTime day)
    {
        page.Children.Clear();
        if (!ScreenTime.On)
        {
            var t = UI.Text("Counts how long each app is in front of you. It stays on this PC and is deleted after two weeks.", 12.5, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, 0, 0, 12); page.Children.Add(t);
            page.Children.Add(new WrapPanel { Children = { Kit.Pill("Turn on", () => { Settings.Set("screentime.on", true); Show(day); }) } }); return;
        }
        var apps = ScreenTime.Day(day).OrderByDescending(a => a.Value).Where(a => a.Value >= 60).Take(6).ToList(); int total = ScreenTime.Day(day).Values.Sum();
        page.Children.Add(UI.Text(ScreenTime.Says(total), 30, UI.White, FontWeights.Light)); page.Children.Add(UI.Text(day == DateTime.Today ? "Today" : day.ToString("dddd, d MMMM"), 12.5, UI.Grey, FontWeights.Normal));
        // the last seven days; click one to see it
        var week = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-3, 14, -3, 12) }; int most = Math.Max(3600, Enumerable.Range(0, 7).Max(i => ScreenTime.Day(DateTime.Today.AddDays(-i)).Values.Sum()));
        for (int i = 6; i >= 0; i--)
        {
            var d = DateTime.Today.AddDays(-i); int s = ScreenTime.Day(d).Values.Sum(); var col = new StackPanel { Width = 40 };
            col.Children.Add(new Grid { Height = 74, Children = { new Border { Background = UI.Tile, CornerRadius = new CornerRadius(8) }, new Border { Background = d == day ? UI.Accent : UI.B(0x55FFFFFF), CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Bottom, Height = s == 0 ? 0 : Math.Max(6, 74.0 * s / most) } } });
            var l = UI.Text(d.ToString("ddd"), 11, d == day ? UI.White : UI.Grey, FontWeights.Normal); l.HorizontalAlignment = HorizontalAlignment.Center; l.Margin = new Thickness(0, 4, 0, 0); col.Children.Add(l);
            week.Children.Add(UI.Clickable(col, 10, () => Show(d), ScreenTime.Says(s)));
        }
        page.Children.Add(week); int top = apps.Count > 0 ? apps[0].Value : 1;
        foreach (var a in apps)
        {
            var line = new DockPanel { Margin = new Thickness(2, 5, 2, 4) }; string app = a.Key; int max = Limits.Of(app) * 60; bool over = max > 0 && a.Value >= max; var v = UI.Text(ScreenTime.Says(a.Value) + (max > 0 ? " of " + ScreenTime.Says(max) : ""), 12, over ? hot : UI.Grey, FontWeights.Normal); DockPanel.SetDock(v, Dock.Right); line.Children.Add(v); var n = UI.Text(a.Key, 13, UI.White, FontWeights.SemiBold); n.TextTrimming = TextTrimming.CharacterEllipsis; line.Children.Add(n); var card = new StackPanel(); card.Children.Add(line);
            card.Children.Add(new Grid { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 0, 0, 5), Children = { new Border { Height = 5, Width = max > 0 ? 344 : 0, CornerRadius = new CornerRadius(2.5), Background = UI.Tile, HorizontalAlignment = HorizontalAlignment.Left }, new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = over ? hot : UI.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(5, 344.0 * Math.Min(1, a.Value / (double)(max > 0 ? max : top))) } } }); page.Children.Add(UI.Clickable(card, 9, () => { Limits.Set_(app, Limits.After(Limits.Of(app))); Show(day); }, max > 0 ? "Click for a longer limit, or none" : "Click for a daily limit"));
        }
        if (apps.Count > 0) { var tip = UI.Text("Click an app to give it a daily limit. You are told, nothing is closed.", 11.5, UI.Grey, FontWeights.Normal); tip.Margin = new Thickness(2, 6, 0, 0); page.Children.Add(tip); } else page.Children.Add(UI.Text("Nothing counted yet. Apps show here after a minute.", 12.5, UI.Grey, FontWeights.Normal));
    }
}
