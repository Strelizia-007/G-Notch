using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Alarms: once, or on the days you pick. They ring in a card of their own under the notch, with Snooze and Stop, and never take the keyboard.
static class Alarms
{
    public const int Snooze = 9, Most = 20;
    public class Item
    {
        public TimeSpan At; public int Days; public DateTime Date; public bool On = true; public string Name = "";   // Days: one bit a weekday, Sunday first; 0: once, on Date
        public DateTime Next(DateTime after)
        {
            if (Days == 0) return Date + At > after ? Date + At : DateTime.MaxValue;
            for (int i = 0; i < 8; i++) { var d = after.Date.AddDays(i) + At; if (d > after && (Days >> (int)d.DayOfWeek & 1) == 1) return d; } return DateTime.MaxValue;
        }
        public string Says { get { return Days == 127 ? "Every day" : Days == 62 ? "Weekdays" : Days == 65 ? "Weekends" : Days == 0 ? Date == DateTime.Today ? "Today" : Date == DateTime.Today.AddDays(1) ? "Tomorrow" : "Once" : string.Join(" ", new[] { 1, 2, 3, 4, 5, 6, 0 }.Where(d => (Days >> d & 1) == 1).Select(d => ((DayOfWeek)d).ToString().Substring(0, 3))); } }
        public string Clock { get { return (DateTime.Today + At).ToString("t"); } }
    }
    static List<Item> all; public static event Action Changed;
    public static List<Item> All { get { return all ?? (all = Read(Settings.Get("alarms", ""))); } }
    internal static string Write(IEnumerable<Item> l) { return string.Join(";", l.Select(a => a.At.ToString(@"hh\:mm") + "|" + a.Days + "|" + a.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + (a.On ? 1 : 0) + "|" + Regex.Replace(a.Name, @"[;|\r\n]", " "))); }
    internal static List<Item> Read(string s)
    {
        var l = new List<Item>(); foreach (var p in s.Split(';').Select(x => x.Split('|')).Where(p => p.Length == 5)) { TimeSpan t; int d; DateTime on; if (TimeSpan.TryParseExact(p[0], @"hh\:mm", CultureInfo.InvariantCulture, out t) && int.TryParse(p[1], out d) && DateTime.TryParseExact(p[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out on)) l.Add(new Item { At = t, Days = d & 127, Date = on, On = p[3] == "1", Name = p[4] }); } return l;
    }
    public static void Keep() { Settings.Set("alarms", Write(All)); Wake(); if (Changed != null) Changed(); }
    public static void Turn(Item a, bool on) { a.On = on; if (on && a.Days == 0) a.Date = Soon(a.At, DateTime.Now); Keep(); }
    static DateTime Soon(TimeSpan at, DateTime now) { return now.Date + at > now ? now.Date : now.Date.AddDays(1); }

    // "7:30", "7 am weekdays gym", "18:15 mon wed Physics"
    static readonly string[] week = { "sun", "mon", "tue", "wed", "thu", "fri", "sat" };
    internal static Item Parse(string s, DateTime now)
    {
        var m = Regex.Match(s.Trim(), @"^(\d{1,2})(?:[:.](\d\d))?\s*(am|pm)?(?:\s+(.*))?$", RegexOptions.IgnoreCase); TimeSpan at; if (!m.Success || !Zones.Hour(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value.ToLowerInvariant(), out at)) return null;
        var words = m.Groups[4].Value.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); int days = 0; bool tomorrow = false;
        while (words.Count > 0)
        {
            string w = words[0].ToLowerInvariant(); int n = Array.FindIndex(week, d => w == d || w == d + "s" || w == d + "day" || w == d + "days" || w == ((DayOfWeek)Array.IndexOf(week, d)).ToString().ToLowerInvariant());
            if (w == "on" || w == "and" || w == "for") { } else if (w == "tomorrow") tomorrow = true; else if (w == "today") { } else if (w == "daily" || w == "everyday") days = 127; else if (w == "every" && words.Count > 1 && words[1].ToLowerInvariant() == "day") { days = 127; words.RemoveAt(0); } else if (w == "every") { } else if (w == "weekdays") days |= 62; else if (w == "weekends") days |= 65; else if (n >= 0) days |= 1 << n; else break; words.RemoveAt(0);
        }
        return new Item { At = at, Days = days, Date = tomorrow ? now.Date.AddDays(1) : Soon(at, now), Name = string.Join(" ", words) };
    }
    public static bool Add(Item a) { if (All.Count >= Most) { Osd.Show("\uE783", "Up to " + Most + " alarms", -1); return false; } All.Add(a); Keep(); Osd.Show("\uEA8F", a.Clock + " \u00B7 " + In(a.Next(DateTime.Now) - DateTime.Now), -1); return true; }
    public static string In(TimeSpan t) { int m = (int)Math.Ceiling(t.TotalMinutes); return m < 60 ? "in " + m + " min" : m < 1440 ? "in " + m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : "") : "in " + m / 1440 + (m < 2880 ? " day" : " days"); }
    public static string State { get { var n = All.Where(a => a.On).Select(a => a.Next(DateTime.Now)).DefaultIfEmpty(DateTime.MaxValue).Min(); return n == DateTime.MaxValue ? "None set" : "Next " + In(n - DateTime.Now); } }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, @"^(?:alarm|wake me(?: up)?)(?:\s+(?:at|for))?(?:\s+(.+))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; var a = m.Groups[1].Success ? Parse(m.Groups[1].Value, DateTime.Now) : null;
        if (a != null) yield return new Orders.Order { Glyph = "\uEA8F", Text = "Alarm at " + a.Clock + (a.Name.Length > 0 ? ", " + a.Name : ""), Kind = a.Says, Act = () => Add(a) };
        yield return new Orders.Order { Glyph = "\uEA8F", Text = "Alarms", Kind = State, Act = () => App.Open(new AlarmPanel()) };
    }

    // ---- the watch ----
    static DateTime last; static readonly List<KeyValuePair<DateTime, Item>> later = new List<KeyValuePair<DateTime, Item>>(); static AlarmRing ring;
    public static void Start()
    {
        last = DateTime.Now; foreach (var a in All.Where(a => a.On && a.Days == 0 && a.Date + a.At <= last).ToList()) { Missed(a); a.On = false; Settings.Set("alarms", Write(All)); }
        Wake(); global::Notch.Second += () => { var now = DateTime.Now; if (now.Minute == last.Minute && now - last < TimeSpan.FromMinutes(1) && now >= last) return; Look(now); };
    }
    static void Look(DateTime now)
    {
        var from = last; last = now; if (now < from) return;   // the clock was set back
        bool kept = false; foreach (var a in All.Where(a => a.On).ToList()) { var at = a.Next(from); if (at > now) continue; if (a.Days == 0) { a.On = false; kept = true; } if (now - at > TimeSpan.FromMinutes(10)) Missed(a); else Ring(a); }
        foreach (var l in later.Where(l => l.Key <= now).ToList()) { later.Remove(l); Ring(l.Value); } if (kept) Keep(); else Wake();
    }
    static void Missed(Item a) { Notify.Own("germu.alarm", "Missed alarm at " + a.Clock, a.Name.Length > 0 ? a.Name : "The PC was asleep or off."); }
    internal static void Ring(Item a, bool quiet = false) { if (ring != null) ring.End(); ring = new AlarmRing(a, quiet); ring.Closed += (s, e) => { if (ring == s) ring = null; }; ring.Show(); }
    internal static void Again(Item a) { var t = DateTime.Now; later.Add(new KeyValuePair<DateTime, Item>(new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0).AddMinutes(Snooze), a)); Wake(); Osd.Show("\uEA8F", "Again in " + Snooze + " min", -1); }

    // Asks Windows to wake the PC for the next one. Whether it may is Windows' own setting (Allow wake timers), usually only while plugged in.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWaitableTimer(IntPtr sec, bool manual, string name);
    [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr done, IntPtr arg, bool resume);
    [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(IntPtr h);
    static IntPtr timer;
    static void Wake()
    {
        var now = DateTime.Now; var next = All.Where(a => a.On).Select(a => a.Next(now)).Concat(later.Select(l => l.Key)).DefaultIfEmpty(DateTime.MaxValue).Min();
        if (timer == IntPtr.Zero) { if (next == DateTime.MaxValue) return; timer = CreateWaitableTimer(IntPtr.Zero, true, null); if (timer == IntPtr.Zero) return; }
        if (next == DateTime.MaxValue) { CancelWaitableTimer(timer); return; } long due = next.AddSeconds(-20).ToFileTime(); if (next.AddSeconds(-20) > now) SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, true);
    }
    internal static readonly string Tune = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Media\Alarm");
    public static string File_ { get { return Tune + ((int)Settings.Num("alarm.tune", 1)).ToString("00") + ".wav"; } }
}

// A twin-bell clock in glass and brass. Angle rocks it, and the hammer strikes from side to side.
class BellClock : FrameworkElement
{
    readonly double k; public DateTime At; double angle, hammer;
    static Brush Metal(Color a, Color b, Color c) { var g = new LinearGradientBrush(new GradientStopCollection { new GradientStop(a, 0), new GradientStop(b, .45), new GradientStop(c, 1) }, 60); g.Freeze(); return g; }
    static readonly Brush brass = Metal(Color.FromRgb(0xFF, 0xF2, 0xC2), Color.FromRgb(0xE3, 0xB2, 0x4B), Color.FromRgb(0x8E, 0x5E, 0x14)), face = Metal(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF3, 0xF4, 0xF8), Color.FromRgb(0xC9, 0xCD, 0xD8)), steel = Metal(Color.FromRgb(0xF2, 0xF4, 0xF8), Color.FromRgb(0x9A, 0xA1, 0xB0), Color.FromRgb(0x4B, 0x50, 0x5E));
    public BellClock(double size) { Width = Height = size; k = size / 120; IsHitTestVisible = false; }
    public void Pose(double angle, double hammer) { this.angle = angle; this.hammer = hammer; InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        d.PushTransform(new ScaleTransform(k, k)); d.PushTransform(new RotateTransform(angle, 60, 108)); var c = new Point(60, 68); Func<double, uint, Pen> pen = (w, col) => new Pen(UI.B(col), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        d.DrawLine(new Pen(steel, 6) { EndLineCap = PenLineCap.Round }, new Point(38, 98), new Point(29, 111)); d.DrawLine(new Pen(steel, 6) { EndLineCap = PenLineCap.Round }, new Point(82, 98), new Point(91, 111));
        for (int s = -1; s <= 1; s += 2) { d.PushTransform(new RotateTransform(s * 38, 60, 68)); var dome = new StreamGeometry(); using (var g = dome.Open()) { g.BeginFigure(new Point(43, 25), true, true); g.ArcTo(new Point(77, 25), new Size(17, 17), 0, false, SweepDirection.Clockwise, true, true); } dome.Freeze(); d.DrawGeometry(brass, pen(1, 0x60FFFFFF), dome); d.DrawEllipse(brass, null, new Point(60, 7), 2.6, 2.6); d.Pop(); }
        d.PushTransform(new RotateTransform(hammer, 60, 34)); d.DrawLine(new Pen(steel, 3), new Point(60, 34), new Point(60, 14)); d.DrawRoundedRectangle(steel, null, new Rect(52, 9, 16, 7), 3, 3); d.Pop();
        d.DrawEllipse(UI.Accent, null, c, 41, 41); d.DrawEllipse(null, new Pen(steel, 5), c, 39, 39); d.DrawEllipse(face, null, c, 34, 34);
        for (int i = 0; i < 12; i++) { d.PushTransform(new RotateTransform(i * 30, 60, 68)); d.DrawLine(pen(i % 3 == 0 ? 2.6 : 1.3, 0xFF3A3D48), new Point(60, 38), new Point(60, i % 3 == 0 ? 43 : 41)); d.Pop(); }
        double h = At.TimeOfDay.TotalHours; Action<double, double, double, uint> hand = (turn, len, w, col) => { d.PushTransform(new RotateTransform(turn * 360, 60, 68)); d.DrawLine(pen(w, col), new Point(60, 68), new Point(60, 68 - len)); d.Pop(); };
        hand(h / 12 % 1, 17, 4, 0xFF23252E); hand(h % 1, 25, 2.8, 0xFF23252E); d.DrawEllipse(UI.B(0xFFE0483E), null, c, 3, 3); d.DrawEllipse(UI.B(0x38FFFFFF), null, new Point(52, 54), 20, 12); d.Pop(); d.Pop();
    }
}

class AlarmRing : Window
{
    readonly SpringRun run; readonly BellClock clock = new BellClock(112); readonly TranslateTransform at = new TranslateTransform(0, -260); readonly ScaleTransform size = new ScaleTransform(.7, .7); readonly System.Media.SoundPlayer player; readonly System.Windows.Shapes.Ellipse[] waves = new System.Windows.Shapes.Ellipse[2]; readonly DispatcherTimer enough = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
    double t, y = -260, v, goal; bool leaving; readonly Alarms.Item item;
    public AlarmRing(Alarms.Item a, bool quiet)
    {
        item = a; UI.Overlay(this, true); Title = "Alarm"; SizeToContent = SizeToContent.Height; Width = 320; Left = Scr.Mid - 160; Top = Scr.T + 40; clock.At = DateTime.Today + a.At;
        var stage = new Grid { Height = 136 }; for (int i = 0; i < 2; i++) { waves[i] = new System.Windows.Shapes.Ellipse { Width = 96, Height = 96, Stroke = UI.Accent, StrokeThickness = 2, Opacity = 0, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1), IsHitTestVisible = false }; stage.Children.Add(waves[i]); } stage.Children.Add(clock);
        var time = UI.Text(a.Clock, 38, UI.White, FontWeights.Light); time.HorizontalAlignment = HorizontalAlignment.Center; var name = UI.Text(a.Name.Length > 0 ? a.Name : "Alarm", 14, UI.Grey, FontWeights.SemiBold); name.HorizontalAlignment = HorizontalAlignment.Center; name.MaxWidth = 260; name.TextTrimming = TextTrimming.CharacterEllipsis;
        Func<string, Brush, Brush, Action, Border> button = (s, back, ink, go) => { var x = UI.Text(s, 14, ink, FontWeights.SemiBold); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 11, 0, 11); var b = UI.Clickable(x, 20, go, null); b.Background = back; b.Margin = new Thickness(5, 0, 5, 0); return b; };
        var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-5, 16, -5, 0) }; row.Children.Add(button("Snooze " + Alarms.Snooze + " min", UI.Tile, UI.White, () => { Alarms.Again(item); End(); })); row.Children.Add(button("Stop", UI.Accent, UI.OnAccent, End));
        var card = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(30), BorderBrush = Mat.Down(Color.FromArgb(0x66, 255, 255, 255), Color.FromArgb(0x14, 255, 255, 255)), BorderThickness = new Thickness(1), Padding = new Thickness(20, 14, 20, 18), Margin = new Thickness(6), Child = new StackPanel { Children = { stage, time, name, row } }, RenderTransformOrigin = new Point(.5, 0), RenderTransform = new TransformGroup { Children = { size, at } } }; Content = card;
        run = new SpringRun(Step); Loaded += (s, e) => { if (Motions.Any) run.Go(); else { at.Y = 0; size.ScaleX = size.ScaleY = 1; } }; enough.Tick += (s, e) => { End(); Notify.Own("germu.alarm", "Alarm at " + item.Clock, "It rang for three minutes."); }; enough.Start();
        if (!quiet) try { player = new System.Media.SoundPlayer(Alarms.File_); player.PlayLooping(); } catch (Exception e) { App.Log("alarm sound: " + e.Message); System.Media.SystemSounds.Exclamation.Play(); }
        Closed += (s, e) => { run.Stop(); enough.Stop(); if (player != null) { player.Stop(); player.Dispose(); } };
    }
    public void End() { if (leaving) return; leaving = true; if (player != null) player.Stop(); enough.Stop(); IsHitTestVisible = false; if (!Motions.Any) { Close(); return; } goal = -300; run.Go(); }
    bool Step(double dt)
    {
        t += dt; v += ((goal - y) * 150 - v * Motions.Brake(150, 15)) * dt; y += v * dt; at.Y = y; double s = Math.Max(.7, Math.Min(1.04, 1 + y / 900)); size.ScaleX = s; size.ScaleY = Math.Max(.7, Math.Min(1.12, s + (Motions.Full ? Math.Abs(v) / 9000 : 0)));
        if (leaving && y < -285) { Dispatcher.BeginInvoke(new Action(Close)); return false; }
        double beat = t % 1.6, loud = beat < 1 ? Math.Min(1, beat * 8) * Math.Min(1, (1 - beat) * 8) : 0; if (leaving) loud = 0; if (Motions.Calm) loud *= .25;
        clock.Pose(Math.Sin(t * 62) * 6.5 * loud, Math.Sin(t * 62 + 1) * 17 * loud);
        for (int i = 0; i < 2; i++) { double p = (beat - i * .22) / 1.1; var w = (ScaleTransform)waves[i].RenderTransform; if (p < 0 || p > 1 || leaving) { waves[i].Opacity = 0; continue; } w.ScaleX = w.ScaleY = 1 + p * 1.25; waves[i].Opacity = .55 * (1 - p); }
        return true;
    }
}

class AlarmPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly TextBlock next = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    public AlarmPanel() : base(400)
    {
        Title = "Alarms"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("Alarms")); var box = Kit.Input("New alarm, like 7:30 weekdays Gym"); Body.Children.Add(box); next.Margin = new Thickness(4, 8, 0, 6); Body.Children.Add(next);
        box.TextChanged += (s, e) => { var a = Alarms.Parse(box.Text, DateTime.Now); next.Text = box.Text.Length == 0 ? Alarms.State : a == null ? "Write a time first, like 7:30 or 7 am" : "Enter sets it: " + a.Clock + ", " + a.Says.ToLower() + (a.Name.Length > 0 ? ", " + a.Name : ""); };
        box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var a = Alarms.Parse(box.Text, DateTime.Now); if (a != null && Alarms.Add(a)) box.Text = ""; };
        Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); var foot = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; System.Media.SoundPlayer try_ = null;
        TextBlock tune = null; var pill = Kit.Pill("Sound " + Settings.Num("alarm.tune", 1), () => { int n = (int)Settings.Num("alarm.tune", 1) % 10 + 1; Settings.Set("alarm.tune", n); tune.Text = "Sound " + n; try { if (try_ != null) try_.Dispose(); try_ = new System.Media.SoundPlayer(Alarms.File_); try_.Play(); } catch (Exception e) { App.Log("alarm sound: " + e.Message); } }); tune = (TextBlock)pill.Child; pill.ToolTip = "Next sound"; foot.Children.Add(pill); foot.Children.Add(Kit.Pill("Try it", () => { Close(); Alarms.Ring(new Alarms.Item { At = new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0), Name = "This is how it rings" }); })); Body.Children.Add(foot);
        var says = UI.Text("Rings while the PC is on. Windows may let it wake the PC when it is plugged in.", 11.5, UI.Grey, FontWeights.Normal); says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(4, 4, 0, 0); Body.Children.Add(says);
        Alarms.Changed += Fill; Closed += (s, e) => { Alarms.Changed -= Fill; if (try_ != null) { try_.Stop(); try_.Dispose(); } }; Loaded += (s, e) => box.Focus(); Fill();
    }
    void Fill()
    {
        next.Text = Alarms.State; list.Children.Clear();
        foreach (var x in Alarms.All.OrderBy(a => a.At))
        {
            var a = x; var ink = a.On ? UI.White : UI.Grey; var d = new DockPanel { Margin = new Thickness(12, 9, 8, 9) }; var off = UI.IconButton("\uE74D", 13, () => { Alarms.All.Remove(a); Alarms.Keep(); }, "Delete"); DockPanel.SetDock(off, Dock.Right); d.Children.Add(off);
            var knob = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = a.On ? UI.OnAccent : UI.White, HorizontalAlignment = a.On ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(3) }; var sw = UI.Clickable(knob, 12, () => Alarms.Turn(a, !a.On), a.On ? "Turn off" : "Turn on"); sw.Width = 42; sw.Height = 24; sw.Background = a.On ? (Brush)UI.Accent : UI.Tile; sw.VerticalAlignment = VerticalAlignment.Center; sw.Margin = new Thickness(0, 0, 6, 0); DockPanel.SetDock(sw, Dock.Right); d.Children.Add(sw);
            var info = new StackPanel(); info.Children.Add(UI.Text(a.Clock, 24, ink, FontWeights.Light)); var n = UI.Text(a.Says + (a.Name.Length > 0 ? " \u00B7 " + a.Name : ""), 12, UI.Grey, FontWeights.Normal); n.TextTrimming = TextTrimming.CharacterEllipsis; info.Children.Add(n);
            var days = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-2, 5, 0, 0) }; foreach (int i in new[] { 1, 2, 3, 4, 5, 6, 0 }) { int day = i; bool on = (a.Days >> day & 1) == 1; var c = UI.Text("SMTWTFS"[day].ToString(), 10.5, on ? UI.OnAccent : UI.Grey, FontWeights.SemiBold); c.HorizontalAlignment = HorizontalAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center; var b = UI.Clickable(c, 10, () => { a.Days ^= 1 << day; Alarms.Turn(a, true); }, ((DayOfWeek)day).ToString()); b.Width = b.Height = 20; b.Margin = new Thickness(2, 0, 2, 0); b.Background = on ? (Brush)UI.Accent : UI.Tile; days.Children.Add(b); } info.Children.Add(days); d.Children.Add(info);
            list.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Margin = new Thickness(0, 0, 6, 7), Child = d });
        }
    }
}
