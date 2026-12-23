using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Emoji by name, in colour. The names come from Windows (icu.dll), the pictures from the colour layers of its own font (COLR/CPAL), which WPF cannot draw by itself.
static class Emoji
{
    public class One { public int Code; public string Name; public string Text { get { return char.ConvertFromUtf32(Code) + (Code < 0x10000 ? "\uFE0F" : ""); } } }
    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] static extern int u_charName(int code, int kind, [Out] byte[] name, int max, out int err);
    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)] static extern sbyte u_hasBinaryProperty(int code, int which);

    static List<One> all;
    public static List<One> All
    {
        get
        {
            if (all != null) return all; var l = new List<One>(); var b = new byte[128];
            try { foreach (var c in Enumerable.Range(0x2600, 0x200).Concat(Enumerable.Range(0x1F300, 0x800))) { int err; if (u_hasBinaryProperty(c, 57) == 0 || c >= 0x1F3FB && c <= 0x1F3FF) continue; int n = u_charName(c, 0, b, b.Length, out err); if (n > 0 && err <= 0 && Look.Knows(c)) l.Add(new One { Code = c, Name = Encoding.ASCII.GetString(b, 0, n).ToLowerInvariant() }); } }
            catch (Exception e) { App.Log("emoji names: " + e.Message); }
            return all = l;
        }
    }
    static readonly Dictionary<string, string> said = new Dictionary<string, string> { { "lol", "tears of joy" }, { "haha", "tears of joy" }, { "laugh", "laughing" }, { "love", "heart" }, { "sad", "pensive" }, { "cry", "crying" }, { "yes", "thumbs up" }, { "like", "thumbs up" }, { "no", "thumbs down" }, { "thanks", "folded hands" }, { "please", "folded hands" }, { "pray", "folded hands" }, { "clap", "clapping" }, { "cool", "sunglasses" }, { "angry", "angry face" }, { "wow", "astonished" }, { "100", "hundred points" }, { "bye", "waving hand" }, { "hi", "waving hand" }, { "birthday", "birthday cake" }, { "congrats", "party popper" }, { "think", "thinking" }, { "sleep", "sleeping" }, { "phone", "mobile phone" }, { "car", "automobile" }, { "exam", "memo" } };
    public static List<One> Find(string q, int most)
    {
        q = q.Trim().ToLowerInvariant(); string w; if (said.TryGetValue(q, out w)) q = w; if (q.Length == 0) return new List<One>();
        string stem = q.Length > 4 ? System.Text.RegularExpressions.Regex.Replace(q, "(ing|e|s|y)$", "") : q;   // smile finds smiling
        return All.Where(e => (" " + e.Name).Contains(" " + stem)).OrderBy(e => (" " + e.Name).Contains(" " + q) ? 0 : 1).ThenBy(e => e.Name == q ? 0 : e.Name.StartsWith(q) ? 1 : 2).ThenBy(e => e.Name.Length).Take(most).ToList();
    }

    // ---- the ones you used last ----
    public static List<One> Recent { get { return Settings.Get("emoji.last", "").Split(' ').Select(x => { int c; return int.TryParse(x, System.Globalization.NumberStyles.HexNumber, null, out c) ? All.FirstOrDefault(e => e.Code == c) : null; }).Where(e => e != null).ToList(); } }
    public static void Paste(One e) { Settings.Set("emoji.last", string.Join(" ", new[] { e }.Concat(Recent.Where(x => x.Code != e.Code)).Take(27).Select(x => x.Code.ToString("X")))); MyKeys.PasteText(e.Text); }

    // Emoji as a picture made of its coloured layers.
    public static class Look
    {
        static byte[] font; static GlyphTypeface face; static int colr, cpal, bases, layers, count, colours; static readonly Dictionary<int, Drawing> done = new Dictionary<int, Drawing>();
        static int U16(int at) { return font[at] << 8 | font[at + 1]; }
        static int U32(int at) { return U16(at) << 16 | U16(at + 2); }
        static bool Ready()
        {
            if (face != null) return true; if (font != null) return false;
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf"); font = File.ReadAllBytes(path);
                for (int i = 0; i < U16(4); i++) { int r = 12 + i * 16; string tag = Encoding.ASCII.GetString(font, r, 4); if (tag == "COLR") colr = U32(r + 8); if (tag == "CPAL") cpal = U32(r + 8); }
                if (colr == 0 || cpal == 0) return false; count = U16(colr + 2); bases = colr + U32(colr + 4); layers = colr + U32(colr + 8); colours = cpal + U32(cpal + 8);
                // only these three tables are needed, a few hundred KB of the font's 12 MB
                int a = count * 6, l = U16(colr + 12) * 4, c = U16(cpal + 6) * 4; var keep = new byte[a + l + c]; Buffer.BlockCopy(font, bases, keep, 0, a); Buffer.BlockCopy(font, layers, keep, a, l); Buffer.BlockCopy(font, colours, keep, a + l, c); font = keep; bases = 0; layers = a; colours = a + l; face = new GlyphTypeface(new Uri(path)); return true;
            }
            catch (Exception e) { font = font ?? new byte[0]; App.Log("emoji font: " + e.Message); return false; }
        }
        static int Record(int glyph) { int a = 0, b = count - 1; while (a <= b) { int m = (a + b) / 2, g = U16(bases + m * 6); if (g == glyph) return bases + m * 6; if (g < glyph) a = m + 1; else b = m - 1; } return -1; }
        public static bool Knows(int code) { ushort g; return Ready() && face.CharacterToGlyphMap.TryGetValue(code, out g) && Record(g) >= 0; }
        public static Drawing Of(int code)
        {
            Drawing d; if (done.TryGetValue(code, out d)) return d; ushort g; if (!Ready() || !face.CharacterToGlyphMap.TryGetValue(code, out g)) return null; int r = Record(g); if (r < 0) return null;
            var all_ = new DrawingGroup(); int first = U16(r + 2), n = U16(r + 4);
            for (int i = first; i < first + n; i++) { int l = layers + i * 4, c = U16(l + 2); var ink = c == 0xFFFF ? Colors.Black : Color.FromArgb(font[colours + c * 4 + 3], font[colours + c * 4 + 2], font[colours + c * 4 + 1], font[colours + c * 4]); all_.Children.Add(new GeometryDrawing(new SolidColorBrush(ink), null, face.GetGlyphOutline((ushort)U16(l), 100, 100))); }
            all_.Freeze(); return done[code] = all_;
        }
    }
    public static Image Picture(int code, double size) { var d = Look.Of(code); return new Image { Width = size, Height = size, Source = d == null ? null : new DrawingImage(d), Stretch = Stretch.Uniform }; }
}

// All of them, in groups, with a search box. Click pastes into the app you were in; Shift + click keeps the panel open and only copies.
class EmojiPanel : DropPanel
{
    static readonly string[] Names = { "Faces", "People", "Nature", "Food", "Places", "Things", "Signs" };
    static int Group(int c)
    {
        if (c >= 0x1F600 && c <= 0x1F644 || c >= 0x1F910 && c <= 0x1F917 || c >= 0x1F920 && c <= 0x1F92F || c >= 0x1F970 && c <= 0x1F97A || c == 0x1F9D0 || c >= 0x1FAE0 && c <= 0x1FAE9 || c == 0x2639 || c == 0x263A) return 0;
        if (c >= 0x1F442 && c <= 0x1F487 || c >= 0x1F645 && c <= 0x1F64F || c >= 0x1F90C && c <= 0x1F93E || c >= 0x1F9B0 && c <= 0x1F9DF || c >= 0x1FAF0 && c <= 0x1FAF8 || c >= 0x270A && c <= 0x270D || c >= 0x1F590 && c <= 0x1F596) return 1;
        if (c >= 0x1F400 && c <= 0x1F43F || c >= 0x1F980 && c <= 0x1F9AE || c >= 0x1F300 && c <= 0x1F320 || c >= 0x1F324 && c <= 0x1F32C || c >= 0x1F330 && c <= 0x1F344 || c >= 0x2600 && c <= 0x2604 || c == 0x26C4 || c == 0x26C5 || c == 0x2744) return 2;
        if (c >= 0x1F32D && c <= 0x1F32F || c >= 0x1F345 && c <= 0x1F37F || c >= 0x1F950 && c <= 0x1F96F || c >= 0x1F9C0 && c <= 0x1F9CB || c >= 0x1FAD0 && c <= 0x1FADB) return 3;
        if (c >= 0x1F680 && c <= 0x1F6FF || c >= 0x1F3D4 && c <= 0x1F3F0 || c >= 0x1F3A0 && c <= 0x1F3A2) return 4;
        return c >= 0x1F380 && c <= 0x1F6FF || c >= 0x1F93F && c <= 0x1F94F || c >= 0x1F9E0 && c <= 0x1FACF ? 5 : 6;
    }
    readonly WrapPanel grid = new WrapPanel(); readonly StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 4) }; readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.Normal); readonly TextBox find; int tab; List<Emoji.One> shown = new List<Emoji.One>();
    public EmojiPanel() : base(478)
    {
        Title = "Emoji"; ConfigWindow.ThinBars(this); tab = Emoji.Recent.Count > 0 ? -1 : 0; find = Kit.Input("Find an emoji"); Body.Children.Add(find); find.TextChanged += (s, e) => Fill();
        find.KeyDown += (s, e) => { if (e.Key == Key.Enter && shown.Count > 0) { e.Handled = true; Take(shown[0]); } };
        for (int i = -1; i < Names.Length; i++) { int n = i; var b = Kit.Pill(i < 0 ? "Last" : Names[i], () => { tab = n; find.Text = ""; Fill(); }); ((FrameworkElement)b.Child).Margin = new Thickness(8, 5, 8, 5); b.Margin = new Thickness(0, 0, 3, 0); tabs.Children.Add(b); }
        Body.Children.Add(tabs); Body.Children.Add(new ScrollViewer { Content = grid, Height = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); says.Margin = new Thickness(4, 8, 0, 0); says.TextTrimming = TextTrimming.CharacterEllipsis; Body.Children.Add(says);
        Loaded += (s, e) => find.Focus(); Fill();
    }
    const string Hint = "Click pastes it. Shift + click copies it and stays here.";
    void Take(Emoji.One e) { if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) { try { Clipboard.SetText(e.Text); says.Text = "Copied"; } catch (Exception) { says.Text = "The clipboard is busy, try again"; } return; } Close(); Emoji.Paste(e); }
    void Fill()
    {
        string q = find.Text.Trim(); shown = q.Length > 0 ? Emoji.Find(q, 90) : tab < 0 ? Emoji.Recent : Emoji.All.Where(e => Group(e.Code) == tab).OrderBy(e => e.Code < 0x3000 ? 1 : 0).ToList(); grid.Children.Clear(); says.Text = shown.Count > 0 ? Hint : q.Length > 0 ? "None with this name" : "The ones you use come here";
        for (int i = 0; i < tabs.Children.Count; i++) { var b = (Border)tabs.Children[i]; bool on = q.Length == 0 && i - 1 == tab; b.Background = on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; }
        int k = 0; foreach (var x in shown)
        {
            var e = x; var pic = Emoji.Picture(e.Code, 27); var size = new ScaleTransform(1, 1); pic.RenderTransform = size; pic.RenderTransformOrigin = new Point(.5, .6); pic.Margin = new Thickness(9);
            var b = UI.Clickable(pic, 13, () => Take(e), null); System.Windows.Automation.AutomationProperties.SetName(b, e.Name); grid.Children.Add(b);
            Action<double, int> go = (to, ms) => { var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = 1.1, EasingMode = EasingMode.EaseOut }) }; size.BeginAnimation(ScaleTransform.ScaleXProperty, a); size.BeginAnimation(ScaleTransform.ScaleYProperty, a); };
            b.MouseEnter += (s, a) => { says.Text = e.Name; if (Motions.Any) go(1.42, 260); }; b.MouseLeave += (s, a) => { says.Text = Hint; if (Motions.Any) go(1, 200); };
            if (Motions.Full && k < 54) { size.ScaleX = size.ScaleY = 0; var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = TimeSpan.FromMilliseconds(k % 9 * 16 + k / 9 * 26), EasingFunction = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut } }; size.BeginAnimation(ScaleTransform.ScaleXProperty, a); size.BeginAnimation(ScaleTransform.ScaleYProperty, a); } k++;
        }
    }
    internal void Try(string q) { find.Text = q; }
}
