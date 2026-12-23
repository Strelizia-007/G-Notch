using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Where the sun shines now: the land as dots of two degrees, lit on the day side, with your cities on it.
static class DayMap
{
    public const int Wide = 180, High = 72; public const double North = 84;   // from 84 north to 60 south
    // drawn after "BlankMap-Equirectangular.svg" on Wikimedia Commons, CC0
    const string land = "AAAAAAAAHwAf/AAAAAAAAAAAAAAAAAAAAAAAA//////+AAAAADAADAAAAAAAAAAAAAJ/+////wAA/AAAAAB8AAAAAAAAAAA8Ev4f///4AAYAAAAAAPAAAAAAAAAAAfivwAf//4AAAAADgAf/4AHAAAAAAAH4n38AP//gAAAAAEBD///8DAAAADwAAfw3/gH//gAAA4AED///////wAAf////79n4H/+AAAP/gB//////////8P//////h+H/gAAAf/7///////////Mf//////n8D8A+AA+/f///////////AP/////4k8B4AAAH5/////////////Af/////gHgA4AAAP5///////////PwAHwH///gH0AAAAAH5/////////+GMAADAD///4D+AAAAGCx/////////8A8AAAAB////v/gAAAODj/////////4A4AAAAAf///v/wAAAbv///////////AwAAAAAP/////wAAAD////////////AAAAAAAH////8YAAAD///////////9AAAAAAAD////8IAAAB///////////5AAAAAAAD////+AAAAB//5ff//////xAAAAAAAD////gAAAAPxvwPP//////jAAAAAAAD////AAAAAPif//n/////+CAAAAAAAD///+AAAAAfADf/n////+MCAAAAAAAB///8AAAAAOCRf/n/////mGAAAAAAAA///8AAAAAH/AA///////E8AAAAAAAAf//wAAAAAP/gA///////hAAAAAAAAAP//gAAAAAf/7////////gAAAAAAAAAP/gwAAAAA/////f/////gAAAAAAAAAF+AQAAAAB///+/n/////AAAAAAAAAAC+AAAAAAD/////0H////AAAAAAAAAAAeAQAAAAD////f/D///8gAAAAAAAAAAeEEAAAAH////v/B/z/wAAAAAAAAAAAPMBgAAAD////v+A/h+gAAAAAAAAAAAD8AAAAAD////34AeB/AgAAAAAAAAAAAPAAAAAH////3gAcAfAgAAAAAAAAAAADAAAAAD////+AAcAfgwAAAAAAAAAAABBwAAAD////9wAMATAYAAAAAAAAAAAA//AAAB/////gAOAQAYAAAAAAAAAAAAH/gAAA/////gACAIAIAAAAAAAAAAAAH/8AAAfH///AAAAsGAAAAAAAAAAAAAH/+AAAAB//+AAAA8OAAAAAAAAAAAAAP/+AAAAB//8AAAAc+AAAAAAAAAAAAAP//gAAAD//4AAAAOehgAAAAAAAAAAAP//8AAAB//wAAAAGdg+AAAAAAAAAAAf///AAAA//wAAAACAQPkAAAAAAAAAAP///gAAA//wAAAAB4AHwAAAAAAAAAAH///AAAAf/wAAAAABIDYAAAAAAAAAAH///AAAAf/wAAAAAAAAAAAAAAAAAAAD//+AAAA//wgAAAAABxAAAAAAAAAAAD//+AAAA//wgAAAAAHxAAAAAAAAAAAA//+AAAA//zgAAAAAf/gAAAAAAAAAAAf/8AAAA//DgAAAAAf/wAAAAAAAAAAAf/8AAAAf/DAAAAAD//4AAAAAAAAAAAf/4AAAAf/DAAAAAH//8AAAAAAAAAAAf/AAAAAf+CAAAAAH//8AAAAAAAAAAA//AAAAAP+AAAAAAH//+AAAAAAAAAAA/+AAAAAP8AAAAAAH//+AAAAAAAAAAA/+AAAAAH4AAAAAAD//+AAAAAAAAAAA/8AAAAAHwAAAAAAD4f8AAAAAAAAAAA/4AAAAAAAAAAAAACAP4AAAAAAAAAAB/wAAAAAAAAAAAAAAAD4AEAAAAAAAAB/AAAAAAAAAAAAAAAAAAAGAAAAAAAAB+AAAAAAAAAAAAAAAAAQAMAAAAAAAAB8AAAAAAAAAAAAAAAAAQAYAAAAAAAAB4AAAAAAAAAAAAAAAAAAAwAAAAAAAAD4AAAAAAAAAAAAAAAAAAAAAAAAAAAAD4AAAAAAAAAAAAAAAAAAAAAAAAAAAADwAAAAAAAAAAAAAAAAAAAAAAAAAAAABwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"; static bool[] dots; public static bool[] Land { get { if (dots == null) { var b = Convert.FromBase64String(land); dots = Enumerable.Range(0, Wide * High).Select(i => (b[i / 8] >> (7 - i % 8) & 1) == 1).ToArray(); } return dots; } }
    // where the sun stands straight above: latitude and longitude
    public static Point Sun(DateTime utc) { double r = Math.PI / 180, d = (utc - new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays, l = Moon.Now(utc).Sun * r, e = (23.4393 - .00000036 * d) * r, dec = Math.Asin(Math.Sin(e) * Math.Sin(l)) / r, ra = Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l)) / r, lon = (ra - 280.46061837 - 360.98564736629 * d) % 360; return new Point(lon < -180 ? lon + 360 : lon > 180 ? lon - 360 : lon, dec); }   // X: longitude, Y: latitude
    // the sine of the sun's height at a place
    public static double Light(Point sun, double lat, double lon) { double r = Math.PI / 180; return Math.Sin(lat * r) * Math.Sin(sun.Y * r) + Math.Cos(lat * r) * Math.Cos(sun.Y * r) * Math.Cos((lon - sun.X) * r); }
    static readonly Dictionary<string, Point> known = Read("London 51.5 -.1|Paris 48.9 2.4|Berlin 52.5 13.4|Madrid 40.4 -3.7|Rome 41.9 12.5|Amsterdam 52.4 4.9|Brussels 50.8 4.4|Vienna 48.2 16.4|Zurich 47.4 8.5|Stockholm 59.3 18.1|Oslo 59.9 10.8|Copenhagen 55.7 12.6|Helsinki 60.2 24.9|Dublin 53.3 -6.3|Lisbon 38.7 -9.1|Athens 38 23.7|Istanbul 41 29|Moscow 55.8 37.6|Kyiv 50.5 30.5|Warsaw 52.2 21|Prague 50.1 14.4|Cairo 30 31.2|Lagos 6.5 3.4|Nairobi -1.3 36.8|Johannesburg -26.2 28|Cape Town -33.9 18.4|Casablanca 33.6 -7.6|Dubai 25.2 55.3|Abu Dhabi 24.5 54.4|Riyadh 24.7 46.7|Doha 25.3 51.5|Kuwait City 29.4 48|Muscat 23.6 58.4|Manama 26.2 50.6|Tehran 35.7 51.4|Jerusalem 31.8 35.2|Karachi 24.9 67|Kabul 34.5 69.2|Mumbai 19.1 72.9|New Delhi 28.6 77.2|Kolkata 22.6 88.4|Chennai 13.1 80.3|Kathmandu 27.7 85.3|Dhaka 23.8 90.4|Colombo 6.9 79.9|Yangon 16.8 96.2|Bangkok 13.8 100.5|Singapore 1.4 103.8|Kuala Lumpur 3.1 101.7|Jakarta -6.2 106.8|Manila 14.6 121|Hong Kong 22.3 114.2|Shanghai 31.2 121.5|Beijing 39.9 116.4|Taipei 25 121.6|Seoul 37.6 127|Tokyo 35.7 139.7|Perth -32 115.9|Adelaide -34.9 138.6|Brisbane -27.5 153|Sydney -33.9 151.2|Melbourne -37.8 145|Auckland -36.8 174.8|Honolulu 21.3 -157.9|Anchorage 61.2 -149.9|Vancouver 49.3 -123.1|Los Angeles 34.1 -118.2|San Francisco 37.8 -122.4|Seattle 47.6 -122.3|Denver 39.7 -105|Phoenix 33.4 -112.1|Chicago 41.9 -87.6|Houston 29.8 -95.4|Toronto 43.7 -79.4|New York 40.7 -74|Washington 38.9 -77|Miami 25.8 -80.2|Mexico City 19.4 -99.1|Bogota 4.7 -74.1|Lima -12 -77|Caracas 10.5 -66.9|Santiago -33.4 -70.7|Buenos Aires -34.6 -58.4|Sao Paulo -23.6 -46.6|Rio de Janeiro -22.9 -43.2|Reykjavik 64.1 -21.9");
    internal static Dictionary<string, Point> Read(string s) { var r = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase); foreach (Match m in Regex.Matches(s, @"([^|]+) (-?[\d.]+) (-?[\d.]+)(?=\||$)")) r[m.Groups[1].Value] = new Point(double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)); return r; }
    static readonly HashSet<string> asked = new HashSet<string>();
    // X: longitude, Y: latitude; null: not known yet, and asked for once by its name
    public static Point? Where(string city, Action found)
    {
        Point p; if (known.TryGetValue(city, out p) || Read(Settings.Get("map.places", "")).TryGetValue(city, out p)) return p; if (App.Shooting || !asked.Add(city)) return null; Ask(city, found); return null;
    }
    static async void Ask(string city, Action found) { try { using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) }) { var a = await World.Find(http, city); if (a == null) return; string was = Settings.Get("map.places", ""); Settings.Set("map.places", (was.Length > 0 ? was + "|" : "") + city.Replace('|', ' ') + " " + a.Lat.ToString("0.0", CultureInfo.InvariantCulture) + " " + a.Lon.ToString("0.0", CultureInfo.InvariantCulture)); found(); } } catch (Exception e) { App.Log("map: " + e.Message); } }
    public static string State { get { return "Noon at " + Math.Abs(Math.Round(Sun(DateTime.UtcNow).X)) + "\u00B0 " + (Sun(DateTime.UtcNow).X < 0 ? "west" : "east"); } }
}

class DayMapView : Grid
{
    const int Pitch = 4; readonly WriteableBitmap front = new WriteableBitmap(DayMap.Wide * Pitch, DayMap.High * Pitch, 96, 96, PixelFormats.Pbgra32, null), sea = new WriteableBitmap(DayMap.Wide, DayMap.High, 96, 96, PixelFormats.Pbgra32, null); readonly byte[] a = new byte[DayMap.Wide * Pitch * DayMap.High * Pitch * 4], b = new byte[DayMap.Wide * DayMap.High * 4]; readonly Marks marks; readonly double w, h; public DateTime At = DateTime.UtcNow;
    public DayMapView(double wide, bool names) { w = wide; h = wide * DayMap.High / DayMap.Wide; Width = w; Height = h; Clip = new RectangleGeometry(new Rect(0, 0, w, h), 18, 18); Children.Add(new Image { Source = sea, Stretch = Stretch.Fill }); var i = new Image { Source = front, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); Children.Add(i); Children.Add(marks = new Marks(this, names)); }
    static byte Mix(double x, double y, double k) { return (byte)(x + (y - x) * k); }
    public void Show(DateTime utc)
    {
        At = utc; var sun = DayMap.Sun(utc); var land = DayMap.Land; Array.Clear(a, 0, a.Length); int row = DayMap.Wide * Pitch * 4; for (int y = 0; y < DayMap.High; y++) for (int x = 0; x < DayMap.Wide; x++)
            {
                double s = DayMap.Light(sun, DayMap.North - y * 2 - 1, x * 2 - 179), day = Math.Max(0, Math.Min(1, (s + .2) / .3)), dusk = Math.Exp(-Math.Pow((s + .03) / .09, 2)); day = day * day * (3 - 2 * day); int i = (y * DayMap.Wide + x) * 4; b[i] = Mix(38, 118, day); b[i + 1] = Mix(16, 72, day); b[i + 2] = (byte)(Mix(12, 34, day) + dusk * 40); b[i + 3] = 255; if (!land[y * DayMap.Wide + x]) continue;
                byte cb = Mix(Mix(126, 176, day), 92, dusk * .7), cg = Mix(Mix(86, 236, day), 158, dusk * .7), cr = Mix(Mix(74, 255, day), 255, dusk * .7); for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) { double z = j != 1 && k != 1 ? .55 : 1; int p = (y * Pitch + j) * row + (x * Pitch + k) * 4; a[p] = (byte)(cb * z); a[p + 1] = (byte)(cg * z); a[p + 2] = (byte)(cr * z); a[p + 3] = (byte)(255 * z); }
            }
        front.WritePixels(new Int32Rect(0, 0, DayMap.Wide * Pitch, DayMap.High * Pitch), a, row, 0); sea.WritePixels(new Int32Rect(0, 0, DayMap.Wide, DayMap.High), b, DayMap.Wide * 4, 0); marks.InvalidateVisual();
    }
    Point To(Point p) { return new Point((p.X + 180) / 360 * w, (DayMap.North - p.Y) / (DayMap.High * 2.0) * h); }
    // the sun, and a pin with the time for each of your cities; names that would run into each other stay dots
    class Marks : FrameworkElement
    {
        readonly DayMapView v; readonly bool names; static readonly Brush plate = Mat.S(Color.FromArgb(0xB0, 12, 14, 24)); public Marks(DayMapView v, bool names) { this.v = v; this.names = names; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext d)
        {
            var sun = v.To(DayMap.Sun(v.At)); d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xB0, 0xFF, 0xDC, 0x80), Color.FromArgb(0, 0xFF, 0xC8, 0x50)), null, sun, v.w * .07, v.w * .07); d.DrawEllipse(Mat.S(Color.FromRgb(0xFF, 0xEE, 0xB8)), null, sun, 6, 6);
            var taken = new List<Rect>(); var l = Zones.Mine.Take(12).Select(z => new { Name = z.Name, Id = z.Id, P = DayMap.Where(z.Name, () => App.UI.BeginInvoke(new Action(InvalidateVisual))), Me = false }).ToList(); if (!double.IsNaN(Weather.Lat)) l.Insert(0, new { Name = Weather.City.Length > 0 ? Weather.City : "Here", Id = TimeZoneInfo.Local.Id, P = (Point?)new Point(Weather.Lon, Weather.Lat), Me = true });
            foreach (var c in l) if (c.P != null) { var p = v.To(c.P.Value); taken.Add(new Rect(p.X - 5, p.Y - 5, 10, 10)); } foreach (var c in l)
            {
                if (c.P == null) continue; var p = v.To(c.P.Value); var tone = c.Me ? UI.Accent : Brushes.White; d.DrawEllipse(Mat.S(Color.FromArgb(0x50, 0, 0, 0)), null, p, 6, 6); d.DrawEllipse(tone, new Pen(c.Me ? Brushes.White : plate, 1.5), p, 4, 4); if (!names) continue; string time; try { time = TimeZoneInfo.ConvertTimeFromUtc(v.At, TimeZoneInfo.FindSystemTimeZoneById(c.Id)).ToString("t"); } catch (Exception) { continue; }
                var f = new FormattedText(c.Name + "  " + time, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 10.5, Brushes.White); double bw = f.Width + 12, bh = 18; foreach (var at in new[] { new Point(p.X - bw / 2, p.Y - bh - 7), new Point(p.X - bw / 2, p.Y + 7), new Point(p.X + 8, p.Y - bh / 2), new Point(p.X - bw - 8, p.Y - bh / 2) }) { var r = new Rect(Math.Max(4, Math.Min(v.w - bw - 4, at.X)), at.Y, bw, bh); if (r.Y < 3 || r.Bottom > v.h - 3 || taken.Any(k => k.IntersectsWith(r) && !k.Contains(p))) continue; taken.Add(r); d.DrawRoundedRectangle(plate, null, r, 9, 9); d.DrawText(f, new Point(r.X + 6, r.Y + (bh - f.Height) / 2)); break; }
            }
        }
    }
}

class DayMapPanel : DropPanel
{
    readonly DayMapView map = new DayMapView(690, true); readonly TextBlock says = UI.Text("", 12.5, UI.Grey, FontWeights.SemiBold); double off, v, to, from, shown = 1e9; bool held; readonly SpringRun run; readonly System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };   // off: hours away from now
    public DayMapPanel() : base(738)
    {
        Title = "Day and night"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; var clocks = Kit.Pill("Your cities", () => { Close(); ConfigWindow.OpenPage("World clock"); }); DockPanel.SetDock(clocks, Dock.Right); head.Children.Add(clocks); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(map); says.Margin = new Thickness(4, 11, 0, 0); Body.Children.Add(says); map.Cursor = Cursors.SizeWE;
        run = new SpringRun(dt => { v += ((to - off) * (held ? 500 : 60) - v * (held ? 40 : 14)) * dt; off += v * dt; bool on = Math.Abs(to - off) + Math.Abs(v) > .01; if (!on) { off = to; v = 0; } if (Math.Abs(off - shown) > .015 || !on) Draw(); return on; });
        map.MouseLeftButtonDown += (s, e) => { held = true; from = e.GetPosition(map).X + to / 24 * map.Width; map.CaptureMouse(); e.Handled = true; }; map.MouseMove += (s, e) => { if (!held) return; to = Math.Max(-24, Math.Min(24, (from - e.GetPosition(map).X) / map.Width * 24)); if (Motions.Any) run.Go(); else { off = to; Draw(); } }; map.LostMouseCapture += (s, e) => { held = false; to = 0; if (Motions.Any) run.Go(); else { off = 0; Draw(); } }; map.MouseLeftButtonUp += (s, e) => map.ReleaseMouseCapture(); t.Tick += (s, e) => { if (!held && off == 0) Draw(); }; Loaded += (s, e) => { t.Start(); if (Motions.Any && !App.Shooting) { off = -7; run.Go(); } }; Closed += (s, e) => { t.Stop(); run.Stop(); }; Draw();
    }
    void Draw() { shown = off; var at = DateTime.UtcNow.AddHours(off); map.Show(at); says.Text = Math.Abs(off) < .05 ? "Drag sideways to see it earlier or later." : at.ToLocalTime().ToString("dddd") + ", " + at.ToLocalTime().ToString("t") + ", " + (off > 0 ? "in " : "") + Math.Abs(off).ToString("0.0") + " hours" + (off < 0 ? " ago" : ""); }
}
