using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

// More of what the search bar does by itself: emoji, passwords, codes, luck, text tools, web shortcuts, and the window and apps in front of you.
static class Quick
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static readonly Dictionary<string, string[]> sites = new Dictionary<string, string[]>
    {
        { "yt", new[] { "YouTube", "https://www.youtube.com/results?search_query=" } }, { "g", new[] { "Google", "https://www.google.com/search?q=" } }, { "img", new[] { "Google Images", "https://www.google.com/search?tbm=isch&q=" } }, { "maps", new[] { "Google Maps", "https://www.google.com/maps/search/" } },
        { "wiki", new[] { "Wikipedia", "https://en.wikipedia.org/w/index.php?search=" } }, { "gh", new[] { "GitHub", "https://github.com/search?q=" } }, { "reddit", new[] { "Reddit", "https://www.reddit.com/search/?q=" } }, { "ddg", new[] { "DuckDuckGo", "https://duckduckgo.com/?q=" } }, { "amazon", new[] { "Amazon", "https://www.amazon.com/s?k=" } }, { "spotify", new[] { "Spotify", "https://open.spotify.com/search/" } }, { "so", new[] { "Stack Overflow", "https://stackoverflow.com/search?q=" } }
    };
    static readonly RNGCryptoServiceProvider dice = new RNGCryptoServiceProvider();
    // evenly spread: what would favour small numbers is thrown again
    public static int Any(int n) { var b = new byte[4]; uint top = uint.MaxValue - uint.MaxValue % (uint)n, v; do { dice.GetBytes(b); v = BitConverter.ToUInt32(b, 0); } while (v >= top); return (int)(v % (uint)n); }

    // Every kind of sign at least once, and none that look alike (l 1 I, O 0).
    internal static string Password(int n)
    {
        string[] kinds = { "abcdefghijkmnpqrstuvwxyz", "ABCDEFGHJKLMNPQRSTUVWXYZ", "23456789", "!#%+-=?@_*" }; string all = string.Concat(kinds);
        var c = Enumerable.Range(0, n).Select(i => i < kinds.Length ? kinds[i][Any(kinds[i].Length)] : all[Any(all.Length)]).ToArray(); for (int i = n - 1; i > 0; i--) { int j = Any(i + 1); char x = c[i]; c[i] = c[j]; c[j] = x; } return new string(c);
    }

    public static List<Orders.Order> Read(string q, string low)
    {
        var to = new List<Orders.Order>(); Action<string, string, string, Action> add = (g, t, k, a) => to.Add(new Orders.Order { Glyph = g, Text = t, Kind = k, Act = a }); Action<string, string> copy = (what, s) => add("\uE8C8", what + s, "Enter copies it", () => Copy(s, false));
        var m = Regex.Match(low, @"^(?::|emoji\s+)([a-z][a-z ]*)$"); if (m.Success) foreach (var e in Emoji.Find(m.Groups[1].Value, 6)) { var x = e; to.Add(new Orders.Order { Glyph = "\uE76E", Emoji = x.Code, Text = x.Name, Kind = "Enter pastes it", Act = () => Emoji.Paste(x) }); }
        if (low == ":" || low == "emoji" || low == "emojis") add("\uE76E", "Emoji", "Pick one", () => App.Open(new EmojiPanel()));

        m = Regex.Match(low, @"^(?:new )?password(?:\s+(\d{1,3}))?$"); if (m.Success) { int n = m.Groups[1].Success ? Math.Max(6, Math.Min(64, int.Parse(m.Groups[1].Value))) : 16; string p = Password(n); add("\uE8D7", p, "New password, Enter copies it", () => Copy(p, true)); }
        if (low == "uuid" || low == "guid") copy("", Guid.NewGuid().ToString());
        m = Regex.Match(q, @"^qr\s+(.+)$", RegexOptions.IgnoreCase); if (m.Success) { string s = m.Groups[1].Value; bool fits = Encoding.UTF8.GetByteCount(s) <= Qr.Most; add("\uED14", fits ? "QR code for \u201C" + MyKeys.Short(s) + "\u201D" : "Too long for a QR code", "Any phone reads it", fits ? (Action)(() => App.Open(new QrPanel(s))) : null); }

        if (Regex.IsMatch(low, @"^(flip|toss)( a)?( coin)?$|^coin( flip)?$|^heads or tails$")) add("\uE8D4", "Flip a coin", "Heads or tails", () => App.Open(new LuckPanel(0)));
        m = Regex.Match(low, @"^(?:roll|dice|roll (?:a )?(?:die|dice)|throw (?:a )?dice)(?:\s+([1-5]))?$"); if (m.Success) { int n = m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : 1; add("\uE8D4", n == 1 ? "Roll a die" : "Roll " + n + " dice", "Luck", () => App.Open(new LuckPanel(n))); }
        m = Regex.Match(q, @"^(?:pick|choose|decide)\s+(.+)$", RegexOptions.IgnoreCase); if (m.Success) { var l = Regex.Split(m.Groups[1].Value, @"\s*,\s*|\s+or\s+", RegexOptions.IgnoreCase).Where(x => x.Trim().Length > 0).ToArray(); if (l.Length > 1) add("\uE8D4", "Pick one of " + l.Length, "Luck", () => { string won = l[Any(l.Length)].Trim(); Osd.Show("\uE8D4", MyKeys.Short(won), -1); }); }
        m = Regex.Match(low, @"^random\s+(\d{1,8})\s*(?:-|to)\s*(\d{1,8})$"); if (m.Success) { int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value); if (b > a) copy("", (a + Any(b - a + 1)).ToString()); }

        m = Regex.Match(q, @"^(upper|lower|title|count|base64|unbase64|sha256|slug)\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (m.Success) { string r = Text(m.Groups[1].Value.ToLowerInvariant(), m.Groups[2].Value); if (r != null) copy("", r); }
        if (low == "timestamp" || low == "unix time") copy("", ((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds).ToString());
        m = Regex.Match(low, @"^(?:unix |timestamp )?(\d{10})$"); if (m.Success) copy(q + " = ", new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(long.Parse(m.Groups[1].Value)).ToLocalTime().ToString("f"));
        if (low == "uptime") { var up = TimeSpan.FromMilliseconds(GetTickCount64()); add("\uE7F4", "On for " + (up.Days > 0 ? up.Days + (up.Days == 1 ? " day " : " days ") : "") + up.Hours + " h " + up.Minutes + " min", "This PC", null); }
        if (low == "ip" || low == "my ip") foreach (var a in Addresses()) copy(a.Key + "  ", a.Value);

        m = Regex.Match(q, @"^([a-z]+)\s+(.+)$", RegexOptions.IgnoreCase); string[] site; if (m.Success && sites.TryGetValue(m.Groups[1].Value.ToLowerInvariant(), out site)) { string s = m.Groups[2].Value; add("\uE774", site[0] + ": " + s, "Search there", () => AppId.Launch(site[1] + Uri.EscapeDataString(s))); }
        if (Regex.IsMatch(low, @"^(https?://)?([a-z0-9-]+\.)+(com|org|net|edu|gov|io|dev|app|in|co|uk|de|fr|jp|ai|me|tv|xyz|info)(/\S*)?$")) { string w = MyKeys.Web(q); if (w != null) add("\uE774", "Open " + q, "Web page", () => AppId.Launch(w)); }

        Windows_(low, add); return to;
    }

    static string Text(string how, string s)
    {
        switch (how)
        {
            case "upper": return s.ToUpper(); case "lower": return s.ToLower(); case "title": return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower());
            case "slug": return Regex.Replace(Regex.Replace(s.ToLowerInvariant().Normalize(NormalizationForm.FormD), @"\p{Mn}", ""), @"[^\p{L}\p{N}]+", "-").Trim('-');
            case "count": int w = Regex.Matches(s, @"\S+").Count; return s.Length + (s.Length == 1 ? " letter, " : " letters, ") + w + (w == 1 ? " word" : " words");
            case "base64": return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); case "unbase64": try { return Encoding.UTF8.GetString(Convert.FromBase64String(s.Trim())); } catch (FormatException) { return null; }
            default: using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s)).Select(b => b.ToString("x2")));
        }
    }
    internal static string TryText(string how, string s) { return Text(how, s); }

    static IEnumerable<KeyValuePair<string, string>> Addresses()
    {
        foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Count > 0))
            foreach (var a in n.GetIPProperties().UnicastAddresses.Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)) yield return new KeyValuePair<string, string>(n.Name, a.Address.ToString());
    }

    // "left half", "maximize", "close spotify", "end spotify"
    static readonly Dictionary<string, Rect> parts = new Dictionary<string, Rect> { { "left half", new Rect(0, 0, .5, 1) }, { "right half", new Rect(.5, 0, .5, 1) }, { "top half", new Rect(0, 0, 1, .5) }, { "bottom half", new Rect(0, .5, 1, .5) }, { "left third", new Rect(0, 0, 1 / 3.0, 1) }, { "middle third", new Rect(1 / 3.0, 0, 1 / 3.0, 1) }, { "right third", new Rect(2 / 3.0, 0, 1 / 3.0, 1) }, { "center window", new Rect(.15, .1, .7, .8) }, { "fill the screen", new Rect(0, 0, 1, 1) } };
    static void Windows_(string low, Action<string, string, string, Action> add)
    {
        if (low.Length >= 4) foreach (var p in parts.Where(p => p.Key.StartsWith(low)).Take(3)) { var to = p.Value; var w = DropPanel.Before; if (w != IntPtr.Zero && DockBar.OpenWindows().ContainsKey(w)) add("\uE7C4", char.ToUpper(p.Key[0]) + p.Key.Substring(1), "The window you were in", () => { if (Native.IsZoomed(w)) Native.Restore(w); Tiler.Fly(w, Tiler.Place(to, App.Free)); Native.Front(w); }); }
        var m = Regex.Match(low, @"^(close|quit|end|kill)\s+(.{2,})$"); if (!m.Success) return; bool end = m.Groups[1].Value == "end" || m.Groups[1].Value == "kill"; string me = Process.GetCurrentProcess().MainModule.FileName;
        foreach (var app in DockBar.OpenWindows().GroupBy(x => x.Value, StringComparer.OrdinalIgnoreCase).Where(g => !string.Equals(g.Key, me, StringComparison.OrdinalIgnoreCase)))
        {
            string name = DockBar.NameOf(app.Key); if (name.IndexOf(m.Groups[2].Value, StringComparison.CurrentCultureIgnoreCase) < 0) continue; var wins = app.Select(x => x.Key).ToList();
            if (!end) add("\uE711", "Close " + name, wins.Count == 1 ? "It can still ask to save" : wins.Count + " windows", () => { foreach (var w in wins) DockBar.CloseWindow(w); });
            else if (!app.Key.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) add("\uE74D", "End " + name + " now", "What you did not save is lost", () => End(name, wins));
        }
    }
    static void End(string name, List<IntPtr> wins)
    {
        bool ok = true; foreach (var id in wins.Select(w => { uint pid; Native.GetWindowThreadProcessId(w, out pid); return (int)pid; }).Distinct()) try { using (var p = Process.GetProcessById(id)) p.Kill(); } catch (ArgumentException) { } catch (Exception e) { ok = false; App.Log("end " + name + ": " + e.Message); }
        Osd.Show(ok ? "\uE74D" : "\uE783", ok ? name + " ended" : "Windows won't let " + name + " be ended", -1);
    }

    public static void Copy(string s, bool secret)
    {
        try { if (secret) ClipHistory.Ignore = true; try { Clipboard.SetText(s); } finally { if (secret) ClipHistory.Ignore = false; } Osd.Show("\uE8C8", secret ? "Password copied" : "Copied " + MyKeys.Short(s), -1); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy, try again", -1); }
    }
}

// A text as a QR code on a white card that swings in.
class QrPanel : DropPanel
{
    public QrPanel(string text) : base(Encoding.UTF8.GetByteCount(text) > 200 ? 420 : 300)
    {
        Title = "QR code"; Body.Children.Add(Kit.Title("QR code")); var code = Qr.Picture(text); double side = Encoding.UTF8.GetByteCount(text) > 200 ? 344 : 224; side = Math.Max(1, Math.Floor(side * Scr.K / code.Width)) * code.Width / Scr.K;   /* whole pixels for each dot, or a phone reads a large one badly */ var img = new Image { Source = code, Width = side, Height = side, SnapsToDevicePixels = true }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        var card = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(20), Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Center, Child = img }; Body.Children.Add(card); Mat.Pop(card, 90);
        var t = UI.Text(text, 12.5, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.MaxHeight = 54; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 12, 0, 0); Body.Children.Add(t);
    }
}

// Dice that really tumble, and a coin that spins. The result is known before they fly; the flight only ends on it.
class LuckPanel : DropPanel
{
    class Die { public Transform3DGroup Move; public QuaternionRotation3D Turn = new QuaternionRotation3D(); public TranslateTransform3D At = new TranslateTransform3D(); public Vector3D Axis; public double Spins, Wait, X; public int Face; public System.Windows.Shapes.Ellipse Shade; }
    const double W = 330, H = 190; readonly List<Die> all = new List<Die>(); readonly SpringRun run; readonly TextBlock says = UI.Text("", 24, UI.White, FontWeights.SemiBold); readonly int count; double t; CardSolid coin; int side; TranslateTransform fly;
    public LuckPanel(int dice) : base(370)
    {
        count = dice; Title = dice == 0 ? "Coin" : "Dice"; run = new SpringRun(Step); var stage = new Canvas { Width = W, Height = H, Margin = new Thickness(0, 4, 0, 0) }; Body.Children.Add(Kit.Title(Title)); Body.Children.Add(stage);
        says.HorizontalAlignment = HorizontalAlignment.Center; says.Opacity = 0; Body.Children.Add(says); var again = Kit.Pill(dice == 0 ? "Flip again" : "Roll again", Throw); again.HorizontalAlignment = HorizontalAlignment.Center; again.Margin = new Thickness(0, 12, 0, 0); Body.Children.Add(again);
        if (dice == 0) { coin = new CardSolid(124, 124, 62, 11, Mat.Picture(Coin("G", "HEADS"), 124, 124, 2.5), Mat.Picture(Coin("\u2605", "TAILS"), 124, 124, 2.5)); fly = new TranslateTransform(); coin.RenderTransform = fly; Canvas.SetLeft(coin, W / 2 - 62); Canvas.SetTop(coin, H / 2 - 56); stage.Children.Add(coin); }
        else
        {
            var view = new Viewport3D { Width = W, Height = H, IsHitTestVisible = false, Camera = new PerspectiveCamera(new Point3D(0, 0, 900), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 2 * Math.Atan(W / 2 / 900) * 180 / Math.PI) }; var g = new Model3DGroup(); g.Children.Add(new AmbientLight(Color.FromRgb(0x70, 0x70, 0x78))); g.Children.Add(new DirectionalLight(Color.FromRgb(0xA0, 0xA0, 0x9A), new Vector3D(-.35, -.6, -1)));
            double size = dice == 1 ? 78 : dice == 2 ? 64 : dice == 3 ? 52 : dice == 4 ? 44 : 36, step = W / dice;
            for (int i = 0; i < dice; i++)
            {
                var d = new Die { X = (i + .5) * step - W / 2 }; d.Move = new Transform3DGroup { Children = { new ScaleTransform3D(size / 100, size / 100, size / 100), new RotateTransform3D(d.Turn), d.At } }; var solid = Solid(); solid.Transform = d.Move; g.Children.Add(solid); all.Add(d);
                var dark = new RadialGradientBrush(Color.FromArgb(0x90, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)); dark.Freeze(); d.Shade = new System.Windows.Shapes.Ellipse { Width = size * 1.7, Height = size * .42, Fill = dark }; Canvas.SetLeft(d.Shade, W / 2 + d.X - size * .85); Canvas.SetTop(d.Shade, H / 2 + size * .52); stage.Children.Add(d.Shade);
            }
            view.Children.Add(new ModelVisual3D { Content = g }); stage.Children.Add(view);
        }
        Loaded += (s, e) => Throw(); Closed += (s, e) => run.Stop();
    }
    static Grid Coin(string mark, string word)
    {
        var gold = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xFF, 0xF1, 0xB8), 0), new GradientStop(Color.FromRgb(0xE9, 0xB9, 0x4A), .6), new GradientStop(Color.FromRgb(0xA8, 0x72, 0x1C), 1) }) { GradientOrigin = new Point(.32, .25) }; var ink = UI.B(0xFF7A4E0E);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var a = UI.Text(mark, 46, ink, FontWeights.Black); a.HorizontalAlignment = HorizontalAlignment.Center; var b = UI.Text(word, 11, ink, FontWeights.Bold); b.HorizontalAlignment = HorizontalAlignment.Center; words.Children.Add(a); words.Children.Add(b);
        return new Grid { Background = gold, Children = { new System.Windows.Shapes.Ellipse { Margin = new Thickness(7), Stroke = ink, StrokeThickness = 1.6, StrokeDashArray = new DoubleCollection { 1, 2 }, Opacity = .8 }, words } };
    }

    static readonly Vector3D X_ = new Vector3D(1, 0, 0), Y_ = new Vector3D(0, 1, 0);
    // what turns face n (1 front, 6 back, 2 right, 5 left, 3 top, 4 bottom) towards you
    internal static Quaternion To(int n) { return n == 6 ? new Quaternion(Y_, 180) : n == 2 ? new Quaternion(Y_, -90) : n == 5 ? new Quaternion(Y_, 90) : n == 3 ? new Quaternion(X_, 90) : n == 4 ? new Quaternion(X_, -90) : Quaternion.Identity; }
    static Quaternion Where(int n) { var q = To(n); q.Conjugate(); return q; }
    static Model3DGroup solid_;
    static Model3DGroup Solid()
    {
        if (solid_ == null)
        {
            var g = new Model3DGroup(); var ivory = new DiffuseMaterial(Mat.S(Color.FromRgb(0xD9, 0xD4, 0xC6)));
            for (int n = 1; n <= 6; n++)
            {
                var turn = new RotateTransform3D(new QuaternionRotation3D(Where(n))); var b = new DrawingBrush(Pips(n)) { ViewportUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect(0, 0, 100, 100), ViewboxUnits = BrushMappingMode.Absolute };
                g.Children.Add(new GeometryModel3D(Mat.Face(98.5, 98.5, 2, 49.2, false), ivory) { Transform = turn }); g.Children.Add(new GeometryModel3D(Mat.Face(100, 100, 17, 50, false), new MaterialGroup { Children = { new DiffuseMaterial(b), new SpecularMaterial(UI.B(0x60FFFFFF), 40) } }) { Transform = turn });
            }
            g.Freeze(); solid_ = g;
        }
        return new Model3DGroup { Children = { solid_ } };
    }
    static Drawing Pips(int n)
    {
        var g = new DrawingGroup(); var face = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFC), Color.FromRgb(0xE8, 0xE3, 0xD6), 60); g.Children.Add(new GeometryDrawing(face, null, new RectangleGeometry(new Rect(0, 0, 100, 100)))); Action<double, double> dot = (x, y) => { double r = n == 1 ? 13 : 9.5; g.Children.Add(new GeometryDrawing(new RadialGradientBrush(n == 1 ? Color.FromRgb(0xE8, 0x4A, 0x4A) : Color.FromRgb(0x3A, 0x3A, 0x44), n == 1 ? Color.FromRgb(0xA8, 0x1C, 0x24) : Color.FromRgb(0x12, 0x12, 0x18)) { GradientOrigin = new Point(.6, .75) }, new Pen(UI.B(0x30FFFFFF), 1.4), new EllipseGeometry(new Point(x, y), r, r))); };
        if (n % 2 == 1) dot(50, 50); if (n > 1) { dot(26, 26); dot(74, 74); } if (n > 3) { dot(74, 26); dot(26, 74); } if (n == 6) { dot(26, 50); dot(74, 50); } g.Freeze(); return g;
    }

    void Throw()
    {
        t = 0; says.BeginAnimation(OpacityProperty, null); says.Opacity = 0; if (count == 0) side = Quick.Any(2);
        foreach (var d in all) { d.Face = 1 + Quick.Any(6); d.Axis = new Vector3D(Quick.Any(200) - 100 + .5, Quick.Any(200) - 100, Quick.Any(120) - 60); d.Axis.Normalize(); d.Spins = 2 + Quick.Any(100) / 100.0; d.Wait = Quick.Any(100) / 700.0; }
        if (Motions.Any) run.Go(); else { t = 9; Step(0); }
    }
    // three bounces, each lower than the last
    internal static double Bounce(double x) { if (x >= 1 || x < 0) return 0; double[] at = { 0, .5, .8, 1 }; double[] high = { 1, .3, .08 }; for (int i = 0; i < 3; i++) if (x < at[i + 1]) { double u = (x - at[i]) / (at[i + 1] - at[i]); return 4 * u * (1 - u) * high[i]; } return 0; }
    bool Step(double dt)
    {
        t += dt; bool more = false;
        if (coin != null) { double x = Math.Min(1, t / 1.5), e = 1 - Math.Pow(1 - x, 2.4); coin.Pose((Motions.Full ? 8 : 0) * e + side * e); fly.Y = -54 * Bounce(x) + 8; more = x < 1; }
        foreach (var d in all)
        {
            double x = Math.Max(0, Math.Min(1, (t - d.Wait) / 1.45)), e = 1 - Math.Pow(1 - x, 2.6), up = Bounce(x); if (x < 1) more = true; double calm = Motions.Full ? 1 : 0;
            d.Turn.Quaternion = new Quaternion(X_, 20) * new Quaternion(Y_, -24) * To(d.Face) * new Quaternion(d.Axis, d.Spins * 360 * (1 - e) * calm); d.At.OffsetX = d.X; d.At.OffsetY = up * 62 * calm; d.At.OffsetZ = (1 - e) * -160 * calm; d.Shade.Opacity = 1 - up * .75;
        }
        if (!more) { says.Text = count == 0 ? side == 0 ? "Heads" : "Tails" : count == 1 ? all[0].Face.ToString() : string.Join(" + ", all.Select(d => d.Face)) + " = " + all.Sum(d => d.Face); says.Opacity = 1; if (Motions.Any) Mat.Pop(says, 0); }
        return more;
    }
}
