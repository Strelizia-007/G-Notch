using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using D = System.Drawing;

// What the shelf can do with a file. The original is never changed: the result is a new file beside it, and joins the shelf.
static class ShelfWork
{
    static readonly string[] Pictures = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic" }, Videos = { ".mp4", ".mov", ".mkv", ".avi", ".wmv", ".m4v" };
    static string Ext(string p) { return Path.GetExtension(p).ToLowerInvariant(); }

    public static void Menu(string path, Action gone)
    {
        var at = System.Windows.Forms.Control.MousePosition; double k = 1 / Scr.K;
        var m = new PopMenu(at.X * k + 90, at.Y * k + 4) { Down = true }; m.Header(Path.GetFileName(path));
        m.Item("\uE8E5", "Open", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true })); m.Item("\uE838", "Show in folder", () => System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"")); if (File.Exists(path)) m.Item("\uE716", "Who is using it?", () => App.Open(new WhoPanel(path))); m.Item("\uE8AC", "New name\u2026", () => App.Open(new RenamePanel(new List<string> { path }))); m.Item("\uE8C8", "Copy its path", () => Quick.Copy(path, false)); m.Line();
        if (Pictures.Contains(Ext(path))) { m.Item("\uE73F", "Make smaller", () => Do("Making it smaller", () => Picture(path, "jpg", 1920, 80))); if (Ext(path) != ".png") m.Item("\uE91B", "Convert to PNG", () => Do("Converting", () => Picture(path, "png", 0, 0))); if (Ext(path) != ".jpg" && Ext(path) != ".jpeg") m.Item("\uE91B", "Convert to JPG", () => Do("Converting", () => Picture(path, "jpg", 0, 92))); }
        if (IsPicture(path)) { m.Item("\uE7B3", "Copy without hidden info", () => Do("Taking out place, camera and time", () => Picture(path, Ext(path) == ".png" ? "png" : "jpg", 0, 95, " clean", true))); m.Item("\uEA90", "To PDF", () => Do("Making a PDF", () => FileTools.Pdf(new[] { path }))); }
        if (Videos.Contains(Ext(path))) m.Item("\uE73F", "Make smaller (720p MP4)", () => Do("Making the video smaller", () => Video(path)));
        m.Item("\uE7B8", "Zip", () => Do("Zipping", () => Zip(new[] { path }))); 
        m.Line(); m.Item("\uE711", "Take off the shelf", () => { Shelf.Remove(path); if (gone != null) gone(); }); m.Show();
    }
    public static async void Do(string says, Func<string> work)
    {
        Osd.Show("\uE895", says + "...", -1);
        try { string made = await Task.Run(work); Shelf.Add(new[] { made }); Osd.Show("\uE73E", Path.GetFileName(made) + "  " + Size(new FileInfo(made).Length), -1); }
        catch (Exception e) { App.Log("shelf: " + e.Message); Osd.Show("\uE783", "That file can't be done", -1); }
    }
    static string Size(long b) { return b > 1 << 20 ? (b / 1048576.0).ToString("0.0") + " MB" : Math.Max(1, b >> 10) + " KB"; }
    // a free name beside the file, or in Downloads when that folder can't be written to
    internal static string Free(string beside, string name, string ext)
    {
        string dir = Path.GetDirectoryName(beside); try { using (File.Create(Path.Combine(dir, Path.GetRandomFileName()), 1, FileOptions.DeleteOnClose)) { } } catch (Exception) { dir = Native.Downloads; }
        string p = Path.Combine(dir, name + "." + ext); for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, name + " (" + i + ")." + ext); return p;
    }
    internal static string Zip(string[] paths)
    {
        string to = Free(paths[0], paths.Length == 1 ? Path.GetFileNameWithoutExtension(paths[0]) : "Shelf", "zip"); var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using (var z = System.IO.Compression.ZipFile.Open(to, System.IO.Compression.ZipArchiveMode.Create)) foreach (var p in paths)
            {
                string name = Path.GetFileName(p); for (int i = 2; !used.Add(name); i++) name = Path.GetFileNameWithoutExtension(p) + " (" + i + ")" + Path.GetExtension(p);
                if (Directory.Exists(p)) foreach (var f in Directory.GetFiles(p, "*", SearchOption.AllDirectories)) System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(z, f, name + f.Substring(p.TrimEnd('\\').Length).Replace('\\', '/')); else System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(z, p, name);
            }
        }
        catch (Exception) { File.Delete(to); throw; }   // half a zip is worse than none; "to" is a name we just made
        return to;
    }
    internal static bool IsPicture(string path) { return Pictures.Contains(Ext(path)); }
    static BitmapSource Load(string path, int max)
    {
        BitmapSource b; using (var f = File.OpenRead(path)) { var frame = BitmapDecoder.Create(f, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0]; b = frame; bool mirror = false; double turn = 0, s = max == 0 ? 1 : Math.Min(1, (double)max / Math.Max(b.PixelWidth, b.PixelHeight)); try { var o = ((BitmapMetadata)frame.Metadata).GetQuery("/app1/ifd/{ushort=274}"); int v = o == null ? 1 : Convert.ToInt32(o); turn = v == 3 || v == 4 ? 180 : v == 6 || v == 5 ? 90 : v == 8 || v == 7 ? 270 : 0; mirror = v == 2 || v == 4 || v == 5 || v == 7; } catch (Exception) { }   // phones store a photo lying down and say how to turn it
            if (s < 1 || turn != 0 || mirror) b = new CachedBitmap(new TransformedBitmap(b, new TransformGroup { Children = { new ScaleTransform(s, s), new RotateTransform(turn), new ScaleTransform(mirror ? -1 : 1, 1) } }), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
        return b;
    }
    internal static BitmapSource Small(string path, int max) { if ((File.GetAttributes(path) & (FileAttributes)0x400000) != 0) return null; var b = Load(path, max); if (b.CanFreeze) b.Freeze(); return b; }   // not one that would first have to be downloaded
    static BitmapEncoder Encoder(BitmapSource b, string ext, int quality, bool clean)
    {
        BitmapEncoder enc; if (ext == "png") enc = new PngBitmapEncoder(); else { enc = new JpegBitmapEncoder { QualityLevel = quality }; if (b.Format != PixelFormats.Bgr24) { var v = new DrawingVisual(); using (var c = v.RenderOpen()) { var all = new Rect(0, 0, b.PixelWidth, b.PixelHeight); c.DrawRectangle(Brushes.White, null, all); c.DrawImage(b, all); } var r = new RenderTargetBitmap(b.PixelWidth, b.PixelHeight, 96, 96, PixelFormats.Pbgra32); r.Render(v); b = r; } }   // JPG has no see-through: white behind it
        var of = b as BitmapFrame; enc.Frames.Add(clean ? BitmapFrame.Create(b, null, null, of == null ? null : of.ColorContexts) : BitmapFrame.Create(b)); return enc;   // Create(b) alone takes place, camera and time along
    }
    internal static string Picture(string path, string ext, int max, int quality, string more = null, bool clean = false)
    {
        var enc = Encoder(Load(path, max), ext, quality, clean); string to = Free(path, Path.GetFileNameWithoutExtension(path) + (more ?? (max > 0 ? " small" : "")), ext); using (var f = File.Create(to)) enc.Save(f); return to;
    }
    internal static byte[] Jpeg(string path, int max, int quality, out int w, out int h) { var b = Load(path, max); w = b.PixelWidth; h = b.PixelHeight; using (var m = new MemoryStream()) { Encoder(b, "jpg", quality, true).Save(m); return m.ToArray(); } }
    internal static string Video(string path)
    {
        string to = Free(path, Path.GetFileNameWithoutExtension(path) + " small", "mp4"); File.Create(to).Dispose();   // the name is taken at once
        try { VideoOut.Shrink(path, to); }
        catch (Exception) { File.Delete(to); throw; }
        return to;
    }
    // in VideoOut's second process
    internal static void Shrink(string path, string to)
    {
        File.Create(to).Dispose(); using (var ra = WinRt.Open(path, false).Result) using (var o = WinRt.Open(to, true).Result)
        {
            var was = WinRt.Run(MediaEncodingProfile.CreateFromStreamAsync(ra)).Result; ra.Seek(0); var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
            if (was.Video != null && was.Video.Width > 0) { double s = Math.Min(1, 1280.0 / Math.Max(was.Video.Width, was.Video.Height)); p.Video.Width = (uint)(was.Video.Width * s) & ~1u; p.Video.Height = (uint)(was.Video.Height * s) & ~1u; } p.Video.Bitrate = 2500000; if (was.Audio == null) p.Audio = null;
            Recorder.Encode(new MediaTranscoder { HardwareAccelerationEnabled = Recorder.Hard }.PrepareStreamTranscodeAsync(ra, o, p)).Wait();
        }
    }
}

// Mouse, keyboard and controller batteries: what Windows knows about Bluetooth devices, and Xbox controllers.
static class Gear
{
    [StructLayout(LayoutKind.Sequential)] struct XB { public byte Type, Level; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(uint user, byte dev, out XB b);
    public static List<Earbuds.Device> Now = new List<Earbuds.Device>(); static readonly Dictionary<string, int> low = new Dictionary<string, int>(); static bool reading;
    static readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
    public static void Start() { t.Tick += (s, e) => Look(null); t.Start(); Look(null); }
    public static void Look(Action then)
    {
        if (reading) return; reading = true;
        Task.Run(() => Read()).ContinueWith(x => App.UI.BeginInvoke(new Action(() =>
        {
            reading = false; if (x.Exception != null) return; Now = x.Result;
            foreach (var d in Now) Low(d);
            if (then != null) then();
        })));
    }
    // one card at 20% and one more at 10%, and again only after a charge
    internal static int Step(int was, int battery) { return battery > 30 ? 0 : battery <= 10 ? 10 : battery <= 20 && was != 10 ? 20 : was; }
    internal static void Low(Earbuds.Device d)
    {
        int was; low.TryGetValue(d.Name, out was); int now = Step(was, d.Battery); if (now == was) return; low[d.Name] = now;
        if (now > 0 && Settings.Enabled && Settings.Bool("gear.on", true)) Notify.Show(() => new LowCell(d.Battery), "germu.gear", d.Name + " battery low", d.Battery + "% left");
    }
    internal static List<Earbuds.Device> Read()
    {
        var l = Earbuds.Read("BTHLE").Concat(Earbuds.Read("BTHENUM")).Where(d => d.Connected && d.Battery <= 100).GroupBy(d => d.Name).Select(g => g.OrderBy(d => d.Battery).First()).ToList();
        try { for (uint i = 0; i < 4; i++) { XB b; if (XInputGetBatteryInformation(i, 0, out b) == 0 && b.Type >= 2 && b.Type <= 3) l.Add(new Earbuds.Device { Name = "Controller" + (i > 0 ? " " + (i + 1) : ""), Battery = new[] { 5, 25, 60, 100 }[Math.Min(3, (int)b.Level)], Connected = true }); } } catch (DllNotFoundException) { }   // Xbox controllers only say empty, low, medium or full
        return l;
    }
}

// Reads the text in a part of the screen, on this PC. Goes online only when you press a language.
static class ReadText
{
    public static void Pick() { Area.Pick("Drag over the text you want", async r => { try { string t = await Read(r); if (t.Length == 0) Osd.Show("\uE8D2", "No text found there", -1); else App.Open(new TextPanel(t)); } catch (Exception e) { App.Log("read text: " + e.Message); Osd.Show("\uE783", "Reading text failed", -1); } }); }
    static Task<string> Read(D.Rectangle r) { var px = new byte[r.Width * r.Height * 4]; using (var g = new ScreenGrab(r)) g.Take(px, false); return From(BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Bgr32, null, px, r.Width * 4)); }
    internal static async Task<string> From(BitmapSource b)
    {
        double s = b.PixelWidth < 1400 ? 2 : 1; var big = new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(s, s)), PixelFormats.Pbgra32, null, 0); var px = new byte[big.PixelWidth * big.PixelHeight * 4]; big.CopyPixels(px, big.PixelWidth * 4, 0);   // small letters are read better at twice the size
        var eng = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (eng == null) throw new InvalidOperationException("Windows has no text reader for your languages");
        var mem = new Windows.Storage.Streams.Buffer((uint)px.Length); WinRt.Fill(mem, px); var got = await WinRt.Run(eng.RecognizeAsync(Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(mem, Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, big.PixelWidth, big.PixelHeight, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied)));
        return string.Join("\n", got.Lines.Select(l => l.Text));
    }

    public static readonly string[] Names = { "English", "Hindi", "Malayalam", "Tamil", "Arabic", "Spanish", "French", "German", "Japanese", "Chinese" }, Codes = { "en", "hi", "ml", "ta", "ar", "es", "fr", "de", "ja", "zh-CN" };
    // mymemory.translated.net, free and without an account, takes 500 bytes at a time
    internal static List<string> Pieces(string text, int bytes)
    {
        var l = new List<string>(); string now = "";
        foreach (Match w in Regex.Matches(text, @"\S+\s*|\s+")) { string x = w.Value; while (Encoding.UTF8.GetByteCount(x) > bytes) { l.Add(now); now = ""; int n = bytes / 4; l.Add(x.Substring(0, n)); x = x.Substring(n); } if (Encoding.UTF8.GetByteCount(now + x) > bytes) { l.Add(now); now = x; } else now += x; }
        l.Add(now); return l.Where(x => x.Trim().Length > 0).ToList();
    }
    public static async Task<string> Translate(string text, string to)
    {
        var res = new List<string>();
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) }) foreach (var p in Pieces(text, 450).Take(8))
        {
            var o = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(await http.GetStringAsync("https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(p.Trim()) + "&langpair=Autodetect%7C" + to));
            if (Convert.ToString(o["responseStatus"]) != "200") throw new InvalidOperationException(Convert.ToString(o["responseDetails"])); res.Add(System.Net.WebUtility.HtmlDecode((string)((Dictionary<string, object>)o["responseData"])["translatedText"]));
        }
        return string.Join(" ", res);
    }
}

class TextPanel : DropPanel
{
    public TextPanel(string text) : base(460)
    {
        var box = Kit.Input("The text"); box.Text = text; box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.MaxHeight = 300; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; string first = text;
        var head = new DockPanel(); var copy = Kit.Pill("Copy", () => { try { Clipboard.SetText(box.Text); Osd.Show("\uE8C8", "Copied", -1); Close(); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy", -1); } }); DockPanel.SetDock(copy, System.Windows.Controls.Dock.Right); head.Children.Add(copy); var aloud = Kit.Pill("Read aloud", () => ReadAloud.Start(box.SelectionLength > 0 ? box.SelectedText : box.Text)); DockPanel.SetDock(aloud, System.Windows.Controls.Dock.Right); head.Children.Add(aloud); head.Children.Add(Kit.Title("Text")); Body.Children.Add(head); Body.Children.Add(box);
        var says = UI.Text("Translate to (sends this text to mymemory.translated.net)", 12, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(2, 12, 0, 8); Body.Children.Add(says); var row = new WrapPanel(); Body.Children.Add(row); int turn = 0;
        box.TextChanged += (s, e) => { if (box.IsKeyboardFocused) first = box.Text; };
        for (int i = 0; i < ReadText.Codes.Length; i++) { string code = ReadText.Codes[i], name = ReadText.Names[i]; row.Children.Add(Kit.Pill(name, async () => { int mine = ++turn; says.Text = "Translating..."; try { string t = await ReadText.Translate(first, code); if (mine == turn) { box.Text = t; says.Text = "In " + name; } } catch (Exception e) { App.Log("translate: " + e.Message); if (mine == turn) says.Text = "Could not translate. Check your connection, or try again later."; } })); }
    }
}

// "5 km in miles", "72 f", "100 usd inr". Units on this PC; money with the European Central Bank's rates, fetched once a day when you ask.
static class Units
{
    static readonly Dictionary<string, Tuple<string, double>> All = new Dictionary<string, Tuple<string, double>>(); static readonly Dictionary<string, string> Name = new Dictionary<string, string>(), Money = new Dictionary<string, string>();
    public static Dictionary<string, double> Rates = new Dictionary<string, double>(); public static string Day = ""; static readonly string Saved = Path.Combine(Settings.DataDir, "rates.txt"); static DateTime asked;
    static void U(string kind, double f, string names) { var n = names.Split(' '); foreach (var a in n) { All[a] = Tuple.Create(kind, f); Name[a] = n[0]; } }
    static Units()
    {
        U("length", 1, "m metre metres meter meters"); U("length", 1000, "km kilometre kilometres kilometer kilometers kms"); U("length", .01, "cm centimetre centimetres centimeter centimeters"); U("length", .001, "mm millimetre millimetres millimeter millimeters"); U("length", 1609.344, "mi mile miles"); U("length", .9144, "yd yard yards"); U("length", .3048, "ft foot feet '"); U("length", .0254, "in inch inches \"");
        U("weight", 1, "kg kilo kilos kilogram kilograms kgs"); U("weight", .001, "g gram grams"); U("weight", 1e-6, "mg milligram milligrams"); U("weight", 1000, "t tonne tonnes"); U("weight", .45359237, "lb lbs pound pounds"); U("weight", .028349523125, "oz ounce ounces");
        U("volume", 1, "l litre litres liter liters"); U("volume", .001, "ml millilitre millilitres milliliter milliliters"); U("volume", 3.785411784, "gal gallon gallons"); U("volume", .2365882365, "cup cups"); U("volume", .0295735295625, "floz");
        U("speed", 1, "km/h kmh kph"); U("speed", 1.609344, "mph"); U("speed", 3.6, "m/s"); U("speed", 1.852, "kn knot knots");
        U("data", 1, "MB mb megabyte megabytes"); U("data", 1024, "GB gb gigabyte gigabytes"); U("data", 1048576, "TB tb terabyte terabytes"); U("data", 1 / 1024.0, "KB kb kilobyte kilobytes");
        U("time", 1, "s sec second seconds"); U("time", 60, "min mins minute minutes"); U("time", 3600, "h hr hrs hour hours"); U("time", 86400, "days day d"); U("time", 604800, "weeks week");
        U("area", 1, "m2 sqm"); U("area", .09290304, "ft2 sqft"); U("area", 4046.8564224, "acres acre"); U("area", 10000, "ha hectare hectares"); U("area", 40.468564224, "cents cent");
        U("temp", 0, "°C c celsius"); U("temp", 1, "°F f fahrenheit"); U("temp", 2, "K k kelvin");
        foreach (var x in "$ USD,dollar USD,dollars USD,€ EUR,euro EUR,euros EUR,£ GBP,₹ INR,rs INR,rupee INR,rupees INR,¥ JPY,yen JPY".Split(',')) { var p = x.Split(' '); Money[p[0]] = p[1]; }
        try { if (File.Exists(Saved)) Parse(File.ReadAllText(Saved)); } catch (IOException) { }
    }
    internal static bool Parse(string xml) { var d = Regex.Match(xml, @"time=['""]([\d-]+)"); var r = Regex.Matches(xml, @"currency=['""]([A-Z]{3})['""]\s+rate=['""]([\d.]+)").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)); if (!d.Success || r.Count < 5) return false; r["EUR"] = 1; Rates = r; Day = d.Groups[1].Value; return true; }
    static string Coin(string s) { string c; if (Money.TryGetValue(s.ToLowerInvariant(), out c)) return c; s = s.ToUpperInvariant(); return Rates.ContainsKey(s) || Regex.IsMatch(s, "^(USD|EUR|GBP|INR|JPY|AUD|CAD|CHF|CNY|SGD)$") ? s : null; }
    static string Unit(string s) { s = s.Trim(); if (All.ContainsKey(s)) return s; s = s.ToLowerInvariant().Replace("°", "").Replace("²", "2"); return All.ContainsKey(s) ? s : null; }
    static string N(double v) { double a = Math.Abs(v); return v.ToString(a >= 1000 ? "#,0.##" : a >= 1 ? "0.###" : a == 0 ? "0" : "0.######", CultureInfo.InvariantCulture); }

    // the answer, or null when it isn't a conversion. wantsRates: it is about money and there are no rates of the last day
    public static string Answer(string q, out bool wantsRates)
    {
        wantsRates = false; q = Regex.Replace(q.Trim(), @"^([$€£₹¥])\s*([\d.,]+)", "$2 $1"); var m = Regex.Match(q, @"^(-?[\d,]*\.?\d+)\s*([^\s\d]\S*(?:\s?\d)?)(?:\s+(?:(?:in|to|as|into|=)\s+)?(\S+))?\s*$", RegexOptions.IgnoreCase); double v;
        if (!m.Success || !double.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return null; string a = m.Groups[2].Value, b = m.Groups[3].Success ? m.Groups[3].Value : null, ua = Unit(a), ub = b == null ? null : Unit(b);
        if (ua != null && (b == null || ub != null))
        {
            var from = All[ua]; if (b == null) { ub = from.Item1 == "temp" ? (from.Item2 == 1 ? "c" : "f") : Other[Name[ua]]; } var to = All[ub]; if (to.Item1 != from.Item1) return null; double r;
            if (from.Item1 == "temp") { double c = from.Item2 == 1 ? (v - 32) / 1.8 : from.Item2 == 2 ? v - 273.15 : v; r = to.Item2 == 1 ? c * 1.8 + 32 : to.Item2 == 2 ? c + 273.15 : c; } else r = v * from.Item2 / to.Item2;
            return N(r) + " " + Name[ub];
        }
        string ca = Coin(a); if (ca == null) return null; string cb; if (b != null) cb = Coin(b); else { try { cb = RegionInfo.CurrentRegion.ISOCurrencySymbol; } catch (Exception) { cb = "EUR"; } if (cb == ca) cb = ca == "USD" ? "EUR" : "USD"; } if (cb == null) return null;
        DateTime day; wantsRates = !DateTime.TryParse(Day, CultureInfo.InvariantCulture, DateTimeStyles.None, out day) || (DateTime.Now - asked).TotalHours > 12 && day.Date < DateTime.Today; double x, y; if (!Rates.TryGetValue(ca, out x) || !Rates.TryGetValue(cb, out y)) return wantsRates ? "" : null; return (v / x * y).ToString("#,0.00", CultureInfo.InvariantCulture) + " " + cb;
    }
    static readonly Dictionary<string, string> Other = new Dictionary<string, string> { { "m", "ft" }, { "km", "mi" }, { "cm", "in" }, { "mm", "in" }, { "mi", "km" }, { "yd", "m" }, { "ft", "m" }, { "in", "cm" }, { "kg", "lb" }, { "g", "oz" }, { "mg", "g" }, { "t", "kg" }, { "lb", "kg" }, { "oz", "g" }, { "l", "gal" }, { "ml", "floz" }, { "gal", "l" }, { "cup", "ml" }, { "floz", "ml" }, { "km/h", "mph" }, { "mph", "km/h" }, { "m/s", "km/h" }, { "kn", "km/h" }, { "MB", "GB" }, { "GB", "MB" }, { "TB", "GB" }, { "KB", "MB" }, { "s", "min" }, { "min", "h" }, { "h", "min" }, { "days", "h" }, { "weeks", "days" }, { "m2", "ft2" }, { "ft2", "m2" }, { "acres", "m2" }, { "ha", "acres" }, { "cents", "ft2" } };
    internal static bool Whole() { return Name.Values.Distinct().Where(n => All[n].Item1 != "temp").All(Other.ContainsKey); }
    public static async Task Fetch() { asked = DateTime.Now; using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) }) { string x = await http.GetStringAsync("https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml"); if (Parse(x)) File.WriteAllText(Saved, x); } }
}

class ConvertPanel : DropPanel
{
    public ConvertPanel() : base(380)
    {
        const string Hint = "Try 5 km in miles, 72 f or 100 usd in inr. Enter copies the answer."; Body.Children.Add(Kit.Title("Convert")); var box = Kit.Input("What to convert"); box.FontSize = 16; Body.Children.Add(box); var big = UI.Text("", 30, UI.White, FontWeights.SemiBold); big.Margin = new Thickness(4, 12, 0, 0); big.TextWrapping = TextWrapping.Wrap; var says = UI.Text(Hint, 12, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(4, 6, 0, 0); says.TextWrapping = TextWrapping.Wrap; Body.Children.Add(big); Body.Children.Add(says); bool asking = false;
        Action show = null; show = async () =>
        {
            bool want; string a = Units.Answer(box.Text, out want); big.Text = a ?? ""; bool money = a != null && Regex.IsMatch(a, " [A-Z]{3}$"); says.Text = a == null ? Hint : money ? "European Central Bank rate of " + Units.Day : want ? "Getting today's rates..." : "Enter copies it";
            if (!want || asking) return; asking = true; bool ok = true; try { await Units.Fetch(); } catch (Exception e) { App.Log("rates: " + e.Message); ok = false; } asking = false;
            if (ok) { a = Units.Answer(box.Text, out want); big.Text = a ?? ""; if (!string.IsNullOrEmpty(a) && Regex.IsMatch(a, " [A-Z]{3}$")) says.Text = "European Central Bank rate of " + Units.Day; } else if (big.Text.Length == 0) says.Text = "No rates: check your connection.";
        };
        box.TextChanged += (s, e) => show(); Loaded += (s, e) => box.Focus();
        box.KeyDown += (s, e) => { if (e.Key != System.Windows.Input.Key.Enter || big.Text.Length == 0) return; try { Clipboard.SetText(big.Text); Osd.Show("\uE8C8", "Copied", -1); Close(); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy", -1); } };
    }
}
