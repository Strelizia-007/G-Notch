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

// How each day was, from 1 to 5, with a line if you like: a year in colours. In data\moods.txt, on this PC only.
static class Moods
{
    public class Day { public int How; public string Note = ""; }
    public static readonly int[] Faces = { 0x1F622, 0x1F615, 0x1F610, 0x1F642, 0x1F929 }; public static readonly string[] Names = { "Awful", "Not good", "So-so", "Good", "Great" };
    public static readonly Color[] Tones = { Color.FromRgb(0x6E, 0x7F, 0xD6), Color.FromRgb(0x5E, 0xA8, 0xD8), Color.FromRgb(0xB9, 0xB0, 0x9A), Color.FromRgb(0x7F, 0xCB, 0x7A), Color.FromRgb(0xFF, 0xC8, 0x4A) };
    static readonly string File_ = Path.Combine(Settings.DataDir, "moods.txt"); static SortedDictionary<DateTime, Day> all; public static event Action Changed;
    public static SortedDictionary<DateTime, Day> All { get { return all ?? (all = Read(Settings.Lines(File_))); } }
    internal static SortedDictionary<DateTime, Day> Read(IEnumerable<string> lines) { var r = new SortedDictionary<DateTime, Day>(); foreach (var p in lines.Select(l => l.Split(new[] { '\t' }, 3))) { DateTime d; int n; if (p.Length > 1 && DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && int.TryParse(p[1], out n) && n >= 1 && n <= 5) r[d] = new Day { How = n, Note = p.Length > 2 ? p[2] : "" }; } return r; }
    internal static IEnumerable<string> Write(SortedDictionary<DateTime, Day> a) { return a.Select(x => x.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + x.Value.How + "\t" + Regex.Replace(x.Value.Note, @"[\t\r\n]", " ")); }
    public static void Set(DateTime d, int how, string note) { Day was; All.TryGetValue(d.Date, out was); if (how == 0) All.Remove(d.Date); else All[d.Date] = new Day { How = how, Note = note ?? (was == null ? "" : was.Note) }; Settings.Write(File_, Write(All)); if (Changed != null) Changed(); }
    internal static string Sum(IEnumerable<int> l) { var a = l.ToList(); if (a.Count < 3) return ""; double m = a.Average(); return a.Count + " days, mostly " + Names[(int)Math.Round(m) - 1].ToLower(); }
    public static IEnumerable<Orders.Order> Say(string low)
    {
        if (Regex.IsMatch(low, "^(mood|moods|how was (my|the) day|diary)$")) yield return new Orders.Order { Emoji = 0x1F642, Text = "How was your day?", Kind = "Your year in colours", Act = () => App.Open(new MoodPanel()) };
        var m = Regex.Match(low, @"^(?:mood|today was|feeling|i feel)\s+(awful|bad|sad|terrible|not good|meh|so-so|ok|okay|fine|good|happy|great|amazing|awesome)$"); if (!m.Success) yield break; string w = m.Groups[1].Value; int n = "awful sad terrible".Contains(w) ? 1 : w == "bad" || w == "not good" ? 2 : "meh so-so ok okay fine".Split(' ').Contains(w) ? 3 : w == "good" || w == "happy" ? 4 : 5; yield return new Orders.Order { Emoji = Faces[n - 1], Text = "Today was " + Names[n - 1].ToLower(), Kind = "Mood diary", Act = () => { Set(DateTime.Today, n, null); Osd.Show("\uE76E", "Noted", -1); } };
    }
}

class MoodPanel : DropPanel
{
    DateTime day = DateTime.Today; int year = DateTime.Today.Year; readonly TextBlock name = UI.Text("", 16, UI.White, FontWeights.SemiBold), sum = UI.Text("", 12, UI.Grey, FontWeights.Normal), title = UI.Text("", 13, UI.White, FontWeights.SemiBold); readonly List<ScaleTransform> sizes = new List<ScaleTransform>(); readonly List<Image> faces = new List<Image>(); readonly TextBox note = Kit.Input("A line about the day"); readonly Year map; bool filling;
    public MoodPanel() : base(452)
    {
        Title = "Mood diary"; name.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(name); var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(6, 12, 6, 6) };
        for (int i = 0; i < 5; i++) { int n = i + 1; var pic = Emoji.Picture(Moods.Faces[i], 44); var z = new ScaleTransform(1, 1); pic.RenderTransform = z; pic.RenderTransformOrigin = new Point(.5, .6); pic.Margin = new Thickness(0, 9, 0, 5); sizes.Add(z); faces.Add(pic); var t = UI.Text(Moods.Names[i], 11, UI.Grey, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 7); var b = UI.Clickable(new StackPanel { Children = { pic, t } }, 18, () => { Moods.Day d; bool off = Moods.All.TryGetValue(day, out d) && d.How == n; Moods.Set(day, off ? 0 : n, null); if (!off) Hop(n - 1); }, null); System.Windows.Automation.AutomationProperties.SetName(b, Moods.Names[i]); row.Children.Add(b); } Body.Children.Add(row);
        Body.Children.Add(note); note.LostFocus += (s, e) => Keep(); note.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Keep(); } }; var head = new DockPanel { Margin = new Thickness(4, 16, 0, 8) }; var b2 = new StackPanel { Orientation = Orientation.Horizontal }; b2.Children.Add(UI.IconButton("\uE76B", 11, () => { year--; Fill(); }, "Year before")); b2.Children.Add(UI.IconButton("\uE76C", 11, () => { if (year < DateTime.Today.Year) year++; Fill(); }, "Next year")); DockPanel.SetDock(b2, Dock.Right); head.Children.Add(b2); DockPanel.SetDock(sum, Dock.Right); sum.VerticalAlignment = title.VerticalAlignment = VerticalAlignment.Center; sum.Margin = new Thickness(0, 0, 8, 0); head.Children.Add(sum); head.Children.Add(title); Body.Children.Add(head);
        map = new Year(d => { Keep(); day = d; Fill(); }); Body.Children.Add(map); Moods.Changed += Fill; Closed += (s, e) => { Moods.Changed -= Fill; Keep(); }; Fill();
    }
    void Keep() { Moods.Day d; if (filling || !Moods.All.TryGetValue(day, out d) || d.Note == note.Text.Trim()) return; Moods.Set(day, d.How, note.Text.Trim()); }
    void Hop(int i) { if (!Motions.Any) return; var a = new DoubleAnimation(.55, sizes[i].ScaleX, TimeSpan.FromMilliseconds(620)) { EasingFunction = Motions.Ease(new ElasticEase { Oscillations = 2, Springiness = 4.5, EasingMode = EasingMode.EaseOut }), FillBehavior = FillBehavior.Stop }; sizes[i].BeginAnimation(ScaleTransform.ScaleXProperty, a); sizes[i].BeginAnimation(ScaleTransform.ScaleYProperty, a); }
    void Fill()
    {
        filling = true; Moods.Day d; Moods.All.TryGetValue(day, out d); name.Text = day == DateTime.Today ? "How was your day?" : day == DateTime.Today.AddDays(-1) ? "How was yesterday?" : day.ToString("dddd, d MMMM"); for (int i = 0; i < 5; i++) { bool on = d != null && d.How == i + 1; faces[i].Opacity = d == null || on ? 1 : .38; sizes[i].ScaleX = sizes[i].ScaleY = on ? 1.16 : .92; } if (d == null) note.Text = ""; else if (note.Text != d.Note && !note.IsKeyboardFocused) note.Text = d.Note; note.IsEnabled = d != null; note.Opacity = d == null ? .5 : 1; title.Text = year.ToString(); sum.Text = Moods.Sum(Moods.All.Where(x => x.Key.Year == year).Select(x => x.Value.How)); map.Show(year, day); filling = false;
    }
    // twelve columns of days as small glass tiles, coloured by how they were
    class Year : FrameworkElement
    {
        const double W = 33, H = 11.5, Top = 17; int year; DateTime chosen; int over = -1; readonly Action<DateTime> pick; double t; readonly SpringRun run; static readonly Brush[] inks = Moods.Tones.Select(c => Mat.Down(Theme.Shade(c, .25, 255), c)).ToArray(); static readonly Brush none = UI.B(0x1CFFFFFF);
        public Year(Action<DateTime> pick) { this.pick = pick; Width = 12 * W; Height = Top + 31 * H; Cursor = Cursors.Hand; t = Motions.Full ? 0 : 2; run = new SpringRun(dt => { t += dt; InvalidateVisual(); return t < 1.2; }); Loaded += (s, e) => { if (t < 1) run.Go(); }; Unloaded += (s, e) => run.Stop(); MouseMove += (s, e) => { DateTime d; int n = At(e.GetPosition(this), out d); if (n == over) return; over = n; Moods.Day m = null; if (n >= 0) Moods.All.TryGetValue(d, out m); ToolTip = n < 0 ? null : d.ToString("ddd, d MMMM") + (m == null ? "" : "\n" + Moods.Names[m.How - 1] + (m.Note.Length > 0 ? ": " + m.Note : "")); InvalidateVisual(); }; MouseLeave += (s, e) => { over = -1; InvalidateVisual(); }; MouseLeftButtonUp += (s, e) => { DateTime d; if (At(e.GetPosition(this), out d) >= 0) pick(d); }; }
        public void Show(int y, DateTime d) { year = y; chosen = d; InvalidateVisual(); }
        int At(Point p, out DateTime d) { d = DateTime.MinValue; int m = (int)(p.X / W), k = (int)((p.Y - Top) / H); if (p.X < 0 || p.Y < Top || m > 11 || k > 30 || k >= DateTime.DaysInMonth(year, m + 1)) return -1; d = new DateTime(year, m + 1, k + 1); return d > DateTime.Today ? -1 : m * 31 + k; }
        protected override void OnRender(DrawingContext c)
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); for (int m = 0; m < 12; m++)
            {
                var f = new FormattedText(CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames[m].Substring(0, 1), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 10.5, UI.Grey, 1.25); c.DrawText(f, new Point(m * W + W / 2 - f.Width / 2, 0));
                for (int k = 0; k < DateTime.DaysInMonth(year, m + 1); k++) { var d = new DateTime(year, m + 1, k + 1); double p = Math.Max(0, Math.Min(1, (t - m * .03 - k * .008) / .3)), w = (W - 5) * p; Moods.Day x; bool on = Moods.All.TryGetValue(d, out x); var r = new Rect(m * W + (W - w) / 2, Top + k * H + 1, w, H - 2.5); c.PushOpacity(d > DateTime.Today ? .35 : 1); c.DrawRoundedRectangle(on ? inks[x.How - 1] : none, d == chosen ? new Pen(Brushes.White, 1.4) : m * 31 + k == over ? new Pen(UI.B(0xA0FFFFFF), 1) : null, r, 3.5, 3.5); c.Pop(); }
            }
        }
    }
}

// Between two hours the notch keeps notifications to itself; they wait in its list. Alarms and what you planned still come.
static class Quiet
{
    internal static bool Read(string s, out TimeSpan from, out TimeSpan to) { from = to = TimeSpan.Zero; var p = Regex.Split((s ?? "").Trim(), @"\s*(?:-|\u2013|to)\s*"); Func<string, TimeSpan?> at = x => { var m = Regex.Match(x, @"^(\d{1,2})(?:[:.](\d\d))?\s*(am|pm)?$", RegexOptions.IgnoreCase); TimeSpan t; return m.Success && Zones.Hour(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value.ToLowerInvariant(), out t) ? t : (TimeSpan?)null; }; if (p.Length != 2) return false; var a = at(p[0]); var b = at(p[1]); if (a == null || b == null || a == b) return false; from = a.Value; to = b.Value; return true; }
    internal static bool In(TimeSpan now, TimeSpan from, TimeSpan to) { return from < to ? now >= from && now < to : now >= from || now < to; }
    public static string Hours { get { return Settings.Get("quiet.hours", "22:00-7:00"); } }
    public static bool Now { get { TimeSpan a, b; return Settings.Bool("quiet.on", false) && Read(Hours, out a, out b) && In(DateTime.Now.TimeOfDay, a, b); } }
    static readonly string[] still = { "germu.alarm", "germu.event", "germu.meet", "germu.phone", "germu.site", "germu.phone.on", "germu.removed", "germu.rename" };
    public static bool Holds(Notify.Item it) { if (Tour.On) return true; return Now && !still.Contains(it.AppId); }
}

// A click on the empty desktop puts all windows away, the next one brings them back.
static class DeskClick
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t); [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int flags, int ms, out IntPtr got);
    public static bool On { get { return Settings.Bool("desk.click", false); } } static bool away; static DateTime last;
    static IntPtr Icons() { IntPtr v = FindWindowEx(FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null); for (IntPtr w = IntPtr.Zero; v == IntPtr.Zero && (w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero; ) v = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null); return v == IntPtr.Zero ? v : FindWindowEx(v, IntPtr.Zero, "SysListView32", null); }
    // after a click on the desktop: a click on an icon has chosen it by now, one beside them has chosen nothing
    public static async void Clicked()
    {
        if (DateTime.Now - last < TimeSpan.FromMilliseconds(700)) return; last = DateTime.Now; await System.Threading.Tasks.Task.Delay(160); IntPtr n = IntPtr.Zero, l = Icons(); if (l != IntPtr.Zero && (SendMessageTimeout(l, 0x1032, IntPtr.Zero, IntPtr.Zero, 2, 300, out n) == IntPtr.Zero || n != IntPtr.Zero)) return;
        bool any = WinTools.Loose().Count > 0; if (any) { WinTools.Desktop(); away = true; } else if (away) { WinTools.Desktop(); away = false; }
    }
}
