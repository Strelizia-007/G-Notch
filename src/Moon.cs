using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Where the moon is and how much of it is lit, worked out on this PC from the largest terms of Meeus' tables: phases are right to some minutes. All times in and out are UTC.
static class Moon
{
    static double Sin(double d) { return Math.Sin(d * Math.PI / 180); } static double Cos(double d) { return Math.Cos(d * Math.PI / 180); } static double Turn(double d) { d %= 360; return d < 0 ? d + 360 : d; }
    public class At { public double Lon, Lat, Far, Sun; public double Phase { get { return Turn(Lon - Sun); } } public double Lit { get { return (1 - Cos(Phase)) / 2; } } }   // Phase: 0 new, 90 first quarter, 180 full; Far in km
    public static At Now(DateTime utc)
    {
        double t = ((utc - new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays + 70 / 86400.0) / 36525, l = 218.3164477 + 481267.88123421 * t, d = Turn(297.8501921 + 445267.1114034 * t), m = Turn(357.5291092 + 35999.0502909 * t), n = Turn(134.9633964 + 477198.8675055 * t), f = Turn(93.2720950 + 483202.0175233 * t);
        double lon = l + 6.288774 * Sin(n) + 1.274027 * Sin(2 * d - n) + .658314 * Sin(2 * d) + .213618 * Sin(2 * n) - .185116 * Sin(m) - .114332 * Sin(2 * f) + .058793 * Sin(2 * d - 2 * n) + .057066 * Sin(2 * d - m - n) + .053322 * Sin(2 * d + n) + .045758 * Sin(2 * d - m) - .040923 * Sin(m - n) - .034720 * Sin(d) - .030383 * Sin(m + n) + .015327 * Sin(2 * d - 2 * f) + .010980 * Sin(n - 2 * f) + .010675 * Sin(4 * d - n) + .010034 * Sin(3 * n);
        double lat = 5.128122 * Sin(f) + .280602 * Sin(n + f) + .277693 * Sin(n - f) + .173237 * Sin(2 * d - f) + .055413 * Sin(2 * d - n + f) + .046271 * Sin(2 * d - n - f), far = 385000.56 - 20905.355 * Cos(n) - 3699.111 * Cos(2 * d - n) - 2955.968 * Cos(2 * d) - 569.925 * Cos(2 * n) + 48.888 * Cos(m) + 246.158 * Cos(2 * d - 2 * n) - 152.138 * Cos(2 * d - m - n) - 170.733 * Cos(2 * d + n);
        return new At { Lon = Turn(lon), Lat = lat, Far = far, Sun = Turn(280.46646 + 36000.76983 * t + 1.914602 * Sin(m) + .019993 * Sin(2 * m) - .00569) };
    }
    // the next time the phase is this many degrees
    public static DateTime Next(DateTime utc, double phase) { Func<DateTime, double> off = d => { double x = Turn(Now(d).Phase - phase); return x > 180 ? x - 360 : x; }; var a = utc; double was = off(a); for (int i = 0; i < 70; i++) { var b = a.AddHours(12); double v = off(b); if (was < 0 && v >= 0 && v - was < 90) { for (int k = 0; k < 30; k++) { var mid = a.AddTicks((b - a).Ticks / 2); if (off(mid) < 0) a = mid; else b = mid; } return b; } a = b; was = v; } return utc; }
    static double High(DateTime utc, double lat, double lon) { var p = Now(utc); double d = (utc - new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays, e = 23.4393 - .00000036 * d, ra = Math.Atan2(Sin(p.Lon) * Cos(e) - Math.Tan(p.Lat * Math.PI / 180) * Sin(e), Cos(p.Lon)) * 180 / Math.PI, dec = Math.Asin(Sin(p.Lat) * Cos(e) + Cos(p.Lat) * Sin(e) * Sin(p.Lon)) * 180 / Math.PI, h = 280.46061837 + 360.98564736629 * d + lon - ra; return Math.Asin(Sin(lat) * Sin(dec) + Cos(lat) * Cos(dec) * Cos(h)) * 180 / Math.PI - (.7275 * Math.Asin(6378.14 / p.Far) * 180 / Math.PI - .5667); }
    // when it rises and sets within the 24 hours from this moment; null: it doesn't
    public static DateTime?[] Rises(DateTime utc, double lat, double lon) { var r = new DateTime?[2]; double was = High(utc, lat, lon); for (int i = 1; i <= 144; i++) { var at = utc.AddMinutes(i * 10); double v = High(at, lat, lon); int k = was < 0 && v >= 0 ? 0 : was >= 0 && v < 0 ? 1 : -1; if (k >= 0 && r[k] == null) r[k] = at.AddMinutes(-10 * v / (v - was)); was = v; } return r; }
    public static string Name(double p) { return p < 6 || p > 354 ? "New moon" : p < 84 ? "Waxing crescent" : p <= 96 ? "First quarter" : p < 174 ? "Waxing gibbous" : p <= 186 ? "Full moon" : p < 264 ? "Waning gibbous" : p <= 276 ? "Last quarter" : "Waning crescent"; }
    // the night of the peak, and how many an hour under a perfect sky. The same nights every year, give or take one
    public static readonly Tuple<string, int, int, int>[] Showers = { Tuple.Create("Quadrantids", 1, 3, 110), Tuple.Create("Lyrids", 4, 22, 18), Tuple.Create("Eta Aquariids", 5, 6, 50), Tuple.Create("Delta Aquariids", 7, 30, 25), Tuple.Create("Perseids", 8, 12, 100), Tuple.Create("Orionids", 10, 21, 20), Tuple.Create("Leonids", 11, 17, 15), Tuple.Create("Geminids", 12, 14, 150), Tuple.Create("Ursids", 12, 22, 10) };
    public static List<Tuple<string, DateTime, int>> Coming(DateTime today, int n) { return Showers.SelectMany(s => new[] { 0, 1 }.Select(y => Tuple.Create(s.Item1, new DateTime(today.Year + y, s.Item2, s.Item3), s.Item4))).Where(s => s.Item2 >= today.Date).OrderBy(s => s.Item2).Take(n).ToList(); }
    public static string State { get { var m = Now(DateTime.UtcNow); return Name(m.Phase) + ", " + Math.Round(m.Lit * 100) + "%"; } }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(moon|full moon|new moon|moon phase|moonrise|meteors?|meteor showers?|night sky)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE708", Text = "The moon: " + Name(Now(DateTime.UtcNow).Phase).ToLower(), Kind = "Full on " + Next(DateTime.UtcNow, 180).ToLocalTime().ToString("ddd, d MMM"), Act = () => App.Open(new MoonPanel()) }; }
}

// The face of the moon as a ball: its seas and bright craters are laid once, then lit from where the sun stands.
class MoonView : Image
{
    static readonly double[][] seas = { new[] { -.27, .50, .27, .25 }, new[] { .27, .45, .17, .15 }, new[] { .46, .15, .21, .16 }, new[] { .79, .29, .07, .10 }, new[] { .71, -.08, .12, .17 }, new[] { .53, -.27, .09, .09 }, new[] { -.05, .81, .38, .045 }, new[] { -.63, .22, .20, .36 }, new[] { -.45, -.12, .20, .14 }, new[] { -.25, -.34, .18, .14 }, new[] { -.61, -.40, .10, .10 }, new[] { .05, .22, .09, .07 } }, spots = { new[] { -.14, -.68, .045, .9 }, new[] { -.33, .17, .035, .5 }, new[] { -.61, .14, .025, .4 }, new[] { -.67, .40, .022, .5 } };
    readonly int n; readonly float[] face; readonly byte[] px; readonly WriteableBitmap bmp; double at = -1, v, want; readonly SpringRun run;
    public MoonView(double size)
    {
        Width = Height = size; n = (int)Math.Round(size * Scr.K); face = new float[n * n]; px = new byte[n * n * 4]; bmp = new WriteableBitmap(n, n, 96 * Scr.K, 96 * Scr.K, PixelFormats.Pbgra32, null); Source = bmp;
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                double x = (i + .5) * 2 / n - 1, y = 1 - (j + .5) * 2 / n; if (x * x + y * y > 1) continue; double rough = Noise(x * 5 + 9, y * 5 + 3) * .6 + Noise(x * 11, y * 11 + 7) * .3 + Noise(x * 26 + 2, y * 26) * .16 - .53, sea = 0; foreach (var s in seas) { double a = (x - s[0]) / s[2], b = (y - s[1]) / s[3], r = a * a + b * b; sea += Math.Exp(-r * .95); } sea = Math.Max(0, Math.Min(1, (sea + rough * .55 - .22) / .62)); sea = sea * sea * (3 - 2 * sea);
                double c = .88 + rough * .22 - sea * (.37 - rough * .3); foreach (var s in spots) { double a = x - s[0], b = y - s[1], r = Math.Sqrt(a * a + b * b); c += Math.Exp(-r * r / (s[2] * s[2])) * .28; double way = Math.Atan2(b, a), ray = Math.Pow(Math.Abs(Math.Sin(way * 4.5 + Math.Sin(way * 3) * 1.6)), 14); c += ray * Math.Exp(-r / (s[2] * 6)) * .2 * s[3] * (r > s[2] ? 1 : 0); } face[j * n + i] = (float)Math.Max(.2, Math.Min(1.05, c));
            }
        run = new SpringRun(dt => { v += ((want - at) * 95 - v * 17) * dt; at += v * dt; bool on = Math.Abs(want - at) + Math.Abs(v) > .05; if (!on) { at = want; v = 0; } Light(at); return on; }); Unloaded += (s, e) => run.Stop();
    }
    static double Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0; } }
    static double Noise(double x, double y) { int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double a = x - i, b = y - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); return (Hash(i, j) * (1 - a) + Hash(i + 1, j) * a) * (1 - b) + (Hash(i, j + 1) * (1 - a) + Hash(i + 1, j + 1) * a) * b; }
    // the short way round, so that from 350 to 10 it does not run through the full moon
    public void Show(double phase) { if (at < 0 || !Motions.Any) { at = want = phase; Light(phase); return; } double d = (phase - want) % 360; if (d > 180) d -= 360; if (d < -180) d += 360; want += d; run.Go(); }
    void Light(double phase)
    {
        double e = phase * Math.PI / 180, lx = Math.Sin(e) * (Weather.Lat < 0 ? -1 : 1), lz = -Math.Cos(e), soft = 2.0 / n; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                double x = (i + .5) * 2 / n - 1, y = 1 - (j + .5) * 2 / n, r = Math.Sqrt(x * x + y * y); int k = (j * n + i) * 4; double alpha = Math.Max(0, Math.Min(1, (1 - r) / soft + .5)); if (alpha <= 0) { px[k] = px[k + 1] = px[k + 2] = px[k + 3] = 0; continue; }
                double z = Math.Sqrt(Math.Max(0, 1 - r * r)), f = face[j * n + i]; if (f == 0) f = .8; double sun = x * lx + z * lz, b = f * (sun > 0 ? Math.Pow(sun, .5) : 0), g = .045 * f; px[k] = (byte)(Math.Min(1, b * .93 + g * 1.5) * alpha * 255); px[k + 1] = (byte)(Math.Min(1, b * .97 + g * 1.15) * alpha * 255); px[k + 2] = (byte)(Math.Min(1, b + g) * alpha * 255); px[k + 3] = (byte)(alpha * 255);
            }
        bmp.WritePixels(new Int32Rect(0, 0, n, n), px, n * 4, 0);
    }
}

class MoonPanel : DropPanel
{
    readonly MoonView moon = new MoonView(196); readonly TextBlock name = UI.Text("", 21, UI.White, FontWeights.Bold), says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); readonly StackPanel days = new StackPanel { Orientation = Orientation.Horizontal }; readonly DateTime now = DateTime.UtcNow;
    // a small moon for the strip: the lit part as one shape
    internal static FrameworkElement Small(double phase, double size) { double r = size / 2, e = phase * Math.PI / 180, k = Math.Cos(e); bool south = Weather.Lat < 0, right = phase < 180 != south; var g = new Grid { Width = size, Height = size }; g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = Mat.S(Color.FromArgb(0x2C, 255, 255, 255)) }); var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(r, 0), true, true); c.ArcTo(new Point(r, size), new Size(r, r), 0, false, right ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, false, false); c.ArcTo(new Point(r, 0), new Size(Math.Max(.01, Math.Abs(k) * r), r), 0, false, (k > 0) == right ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, false, false); } s.Freeze(); g.Children.Add(new System.Windows.Shapes.Path { Data = s, Fill = Mat.Down(Color.FromRgb(0xFF, 0xFA, 0xEA), Color.FromRgb(0xD8, 0xD2, 0xC4)) }); return g; }
    public MoonPanel() : base(560)
    {
        Title = "The moon"; Body.Children.Add(Kit.Title(Title)); var sky = new Grid { Height = 236, Margin = new Thickness(0, 4, 0, 10), ClipToBounds = true }; sky.Children.Add(new Border { CornerRadius = new CornerRadius(20), BorderBrush = Mat.S(Color.FromArgb(0x2A, 255, 255, 255)), BorderThickness = new Thickness(1), Background = new LinearGradientBrush(Color.FromRgb(0x0B, 0x10, 0x24), Color.FromRgb(0x1E, 0x22, 0x40), 65) }); var stars = new DrawingGroup(); var r = new Random(8); using (var d = stars.Open()) { d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 516, 236)); for (int i = 0; i < 110; i++) { double z = .4 + r.NextDouble() * r.NextDouble() * 1.3; d.DrawEllipse(Mat.S(Color.FromArgb((byte)(60 + r.Next(150)), 255, 255, 255)), null, new Point(6 + r.NextDouble() * 504, 6 + r.NextDouble() * 224), z, z); } } stars.Freeze(); sky.Children.Add(new Image { Source = new DrawingImage(stars), Stretch = Stretch.None });
        var glow = new System.Windows.Shapes.Ellipse { Width = 300, Height = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-32, -32, 0, -32), Fill = new RadialGradientBrush(Color.FromArgb(0x4A, 0xBC, 0xCC, 0xFF), Color.FromArgb(0, 0xBC, 0xCC, 0xFF)) }; sky.Children.Add(glow); moon.HorizontalAlignment = HorizontalAlignment.Left; moon.Margin = new Thickness(20, 0, 0, 0); sky.Children.Add(moon); if (Motions.Any) Mat.Pop(moon, 60); says.LineHeight = 20; says.TextWrapping = TextWrapping.Wrap; var words = new StackPanel { Margin = new Thickness(238, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Children = { name, says } }; sky.Children.Add(words); Body.Children.Add(sky);
        for (int i = 0; i < 15; i++) { var at = now.AddDays(i * 2); var p = Moon.Now(at); var col = new StackPanel(); var s = Small(p.Phase, 21); s.HorizontalAlignment = HorizontalAlignment.Center; col.Children.Add(s); var t = UI.Text(i == 0 ? "now" : at.ToLocalTime().Day.ToString(), 10, UI.Grey, FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0); col.Children.Add(t); var b = UI.Clickable(new Border { Padding = new Thickness(0, 6, 0, 5), Child = col }, 11, () => Show(at), at.ToLocalTime().ToString("ddd, d MMMM")); b.Width = 34.4; b.MouseEnter += (o, a) => Show(at); days.Children.Add(b); } days.MouseLeave += (o, a) => Show(now); Body.Children.Add(days);
        var h = UI.Text("Meteor showers", 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(4, 12, 0, 6); Body.Children.Add(h); var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; foreach (var x in Moon.Coming(DateTime.Today, 3)) { double lit = Moon.Now(x.Item2.AddHours(23).ToUniversalTime()).Lit; var n = UI.Text(x.Item1, 13, UI.White, FontWeights.SemiBold); var c = new StackPanel { Children = { n, UI.Text(x.Item2.ToString("d MMM") + ", up to " + x.Item3 + " an hour", 11, UI.Grey, FontWeights.Normal), UI.Text(lit < .35 ? "Dark sky" : lit < .7 ? "Some moonlight" : "Bright moon", 11, lit < .35 ? UI.White : UI.Grey, FontWeights.Normal) } }; row.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(15), Padding = new Thickness(12, 9, 8, 10), Margin = new Thickness(0, 0, 7, 0), Child = c }); } Body.Children.Add(row); Show(now);
    }
    void Show(DateTime utc)
    {
        var p = Moon.Now(utc); moon.Show(p.Phase); name.Text = Moon.Name(p.Phase); Func<DateTime, string> when = d => d.ToLocalTime().ToString("ddd, d MMM") + " at " + d.ToLocalTime().ToString("t"); var full = Moon.Next(now, 180); double far = Moon.Now(full).Far; string s = (utc == now ? "" : utc.ToLocalTime().ToString("dddd, d MMMM") + "\n") + Math.Round(p.Lit * 100) + "% lit, " + (Math.Round(p.Far / 1000) * 1000).ToString("#,0") + " km away";
        if (utc == now) { if (!double.IsNaN(Weather.Lat)) { var r = Moon.Rises(now, Weather.Lat, Weather.Lon); Func<DateTime?, string> t = d => d == null ? "\u2013" : d.Value.AddHours(Weather.Utc).ToString("t"); s += "\nRises " + t(r[0]) + ", sets " + t(r[1]); } s += "\nFull " + when(full) + (far < 360000 ? "\nA supermoon: closer and larger" : "") + "\nNew " + when(Moon.Next(now, 0)); } says.Text = s;
    }
}
