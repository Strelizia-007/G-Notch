using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// A copied text in another shape. Only the shapes that would change it are offered.
static class PasteAs
{
    public class Way { public string Glyph, Name, Text; }
    static readonly Regex spy = new Regex(@"^(utm_\w+|fbclid|gclid|dclid|msclkid|igshid|igsh|mc_cid|mc_eid|yclid|_hsenc|_hsmi|si|ref_src|vero_id|oly_enc_id)$", RegexOptions.IgnoreCase);
    // a web address without the parts that only follow you around; everything else in it stays as it was
    internal static string Clean(string url)
    {
        url = url.Trim(); Uri u; if (Regex.IsMatch(url, @"\s") || !Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https") return null; int q = url.IndexOf('?'); if (q < 0) return url; int h = url.IndexOf('#', q); string tail = h < 0 ? "" : url.Substring(h), mid = h < 0 ? url.Substring(q + 1) : url.Substring(q + 1, h - q - 1); var keep = mid.Split('&').Where(p => !spy.IsMatch(p.Split('=')[0])).ToArray(); return url.Substring(0, q) + (keep.Length > 0 ? "?" + string.Join("&", keep) : "") + tail;
    }
    public static List<Way> Of(string s)
    {
        var l = new List<Way>(); Action<string, string, string> add = (g, n, t) => { if (t != null && t != s && t.Length > 0 && l.All(x => x.Text != t)) l.Add(new Way { Glyph = g, Name = n, Text = t }); }; if (s.Length > 500000) return l; string url = Clean(s); add("\uE71B", "Link without tracking", url); if (url != null) return l;
        add("\uE943", "Tidy JSON", DevTools.Tidy(s)); add("\uE75D", "On one line", Regex.Replace(s, @"\s*\r?\n\s*", " ").Trim()); add("\uE8E9", "CAPITALS", s.ToUpper()); add("\uE8D3", "small letters", s.ToLower()); add("\uE8D2", "Title Case", CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower())); add("\uE8FD", "As a list", s.Contains("\n") ? string.Join("\r\n", s.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Select(x => "- " + Regex.Replace(x, @"^([-*\u2022]|\d+[.)])\s+", ""))) : null); return l;
    }
    public static PopMenu Menu(Window of, string s)
    {
        var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true, Owner = of }.Header("Paste as"); foreach (var x in Of(s)) { var w = x; m.Item(w.Glyph, w.Name, () => { of.Close(); MyKeys.PasteText(w.Text); }); }
        m.Line(); string web = Regex.IsMatch(s.Trim(), @"\s") ? null : Clean(s); if (web != null) m.Item("\uE774", "Open the link", () => { of.Close(); AppId.Launch(web); }).Item("\uE8A4", "Read it later", () => { of.Close(); Later.Add(web); }); if (System.Text.Encoding.UTF8.GetByteCount(s.Trim()) <= 78) m.Item("\uED14", "Show as QR code", () => { of.Close(); App.Open(new QrPanel(s.Trim())); }); return m.Item("\uE8C1", "Edit or translate", () => { of.Close(); App.Open(new TextPanel(s)); });
    }
}

// A year of focus, a tile a day: the brighter, the longer.
class FocusYear : DropPanel
{
    public FocusYear() : base(650)
    {
        Title = "A year of focus"; Body.Children.Add(Kit.Title(Title)); var all = Diary.All; var today = DateTime.Today; var map = new Map(all); Body.Children.Add(map); int min = 0, days = 0, best = 0, run = 0; for (var d = today.AddDays(-364); d <= today; d = d.AddDays(1)) { Diary.Day x; int m = all.TryGetValue(ScreenTime.Key(d), out x) ? x.Minutes : 0; min += m; if (m > 0) { days++; best = Math.Max(best, ++run); } else if (d < today) run = 0; }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 14, -8, 0) }; g.Children.Add(RecapPanel.Cell("\uE916", Week.Says(min), "in all")); g.Children.Add(RecapPanel.Cell("\uE787", days.ToString(), days == 1 ? "day with focus" : "days with focus")); g.Children.Add(RecapPanel.Cell("\uE734", best.ToString(), best == 1 ? "day, best streak" : "days, best streak")); g.Children.Add(RecapPanel.Cell("\uE945", run.ToString(), "in a row now")); Body.Children.Add(g); if (days == 0) { var t = UI.Text("Finish a focus round and the first tile lights up.", 13, UI.Grey, FontWeights.Normal); t.Margin = new Thickness(4, 2, 0, 0); Body.Children.Add(t); }
    }
    // the shade of a day: 0 none, then up to half an hour, an hour, two hours, more
    internal static int Shade(int min) { return min <= 0 ? 0 : min < 30 ? 1 : min < 60 ? 2 : min < 120 ? 3 : 4; }
    class Map : FrameworkElement
    {
        const double C = 11.4; readonly Dictionary<string, Diary.Day> all; readonly DateTime first; double t; readonly SpringRun run; int over = -1; readonly Brush[] ink;
        public Map(Dictionary<string, Diary.Day> all) { this.all = all; var today = DateTime.Today; first = today.AddDays(-((int)today.DayOfWeek + 6) % 7 - 52 * 7); Width = 53 * C; Height = 7 * C + 18; var a = Theme.Accent; ink = new[] { UI.B(0x1CFFFFFF) }.Concat(new[] { .32, .55, .78, 1.0 }.Select(k => (Brush)Mat.S(Color.FromArgb((byte)(255 * k), a.R, a.G, a.B)))).ToArray(); t = Motions.Full ? 0 : 3; run = new SpringRun(dt => { t += dt; InvalidateVisual(); return t < 1.4; }); Loaded += (s, e) => { if (t < 1) run.Go(); }; Unloaded += (s, e) => run.Stop(); MouseMove += (s, e) => { var p = e.GetPosition(this); int n = p.Y < 18 ? -1 : (int)(p.X / C) * 7 + (int)((p.Y - 18) / C); if (n < 0 || p.Y >= 18 + 7 * C || first.AddDays(n) > DateTime.Today) n = -1; if (n == over) return; over = n; Diary.Day d; ToolTip = n < 0 ? null : first.AddDays(n).ToString("ddd, d MMMM") + ": " + (all.TryGetValue(ScreenTime.Key(first.AddDays(n)), out d) && d.Minutes > 0 ? Week.Says(d.Minutes) + (d.Subjects.Count > 0 ? ", mostly " + Subjects.Main(d) : "") : "no focus rounds"); InvalidateVisual(); }; MouseLeave += (s, e) => { over = -1; InvalidateVisual(); }; }
        protected override void OnRender(DrawingContext c)
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); int month = -1; for (int n = 0; n < 53 * 7; n++)
            {
                var d = first.AddDays(n); if (d > DateTime.Today) break; int w = n / 7; if (n % 7 == 0 && d.Month != month) { month = d.Month; if (w < 51) c.DrawText(new FormattedText(d.ToString("MMM"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 10, UI.Grey, 1.25), new Point(w * C, 0)); }
                double p = Math.Max(0, Math.Min(1, (t - w * .014 - n % 7 * .02) / .34)); p = p >= 1 ? 1 : 1 - Math.Pow(1 - p, 3) * Math.Cos(p * 4); double s = Math.Max(0, (C - 2.4) * p); Diary.Day x; int k = all.TryGetValue(ScreenTime.Key(d), out x) ? Shade(x.Minutes) : 0; c.DrawRoundedRectangle(ink[k], n == over ? new Pen(Brushes.White, 1.2) : d == DateTime.Today ? new Pen(UI.Accent, 1) : null, new Rect(w * C + (C - s) / 2, 18 + n % 7 * C + (C - s) / 2, s, s), 2.6, 2.6);
            }
        }
    }
}
