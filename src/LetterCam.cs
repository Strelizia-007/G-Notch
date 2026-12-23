using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

// A mirror made of letters: the camera over the whole screen as moving text art, and a button that keeps the picture. The camera is on only while it is open.
class LetterCam : Big
{
    public static readonly string[] Looks = { "Colour", "Accent", "Matrix", "Dots", "Blocks" }; const string Ramp = " .'`:-~=+*cox%#&@", Kana = " .:-=+*01789ZXVNM"; const int CW = 8, CH = 15, W = 1920, H = 1080; const int Cols = W / CW, Rows = H / CH;
    readonly WriteableBitmap page = new WriteableBitmap(W, H, 96, 96, PixelFormats.Bgr32, null); readonly int[] dots = new int[W * H]; readonly byte[][] fonts = new byte[Looks.Length][]; readonly TextBlock says = new TextBlock { FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Text = "Starting the camera\u2026", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center }; readonly StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal }; readonly Border flash = new Border { Background = Brushes.White, Opacity = 0, IsHitTestVisible = false }, foot; Eye eye; int look; bool busy; double lo = 0, hi = 1; int tick;

    public static void Start() { App.Open(new LetterCam()); }
    public LetterCam() : base("Letters mirror")
    {
        look = Math.Max(0, Array.IndexOf(Looks, Settings.Get("lettercam.look", "Colour"))); Room.Children.Add(new Image { Source = page, Stretch = Stretch.UniformToFill }); Room.Children.Add(says); Room.Children.Add(flash);
        for (int i = 0; i < Looks.Length; i++) { int n = i; bar.Children.Add(Kit.Pill(Looks[i], () => Look(n))); } var take = Kit.Pill("Keep this picture", Keep); take.Background = UI.Accent; ((TextBlock)take.Child).Foreground = UI.OnAccent; take.Margin = new Thickness(12, 0, 0, 6); bar.Children.Add(take);
        foot = new Border { Child = bar, CornerRadius = new CornerRadius(20), Padding = new Thickness(10, 9, 5, 3), Background = Mat.S(Color.FromArgb(0x90, 14, 15, 19)), BorderBrush = Mat.S(Color.FromArgb(0x30, 255, 255, 255)), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 34) }; Room.Children.Add(foot); if (Motions.Any) Mat.Pop(foot, 3); Look(look);
        KeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Enter) Keep(); else if (e.Key >= Key.D1 && e.Key < Key.D1 + Looks.Length) Look(e.Key - Key.D1); else if (e.Key == Key.Tab) { e.Handled = true; Look((look + 1) % Looks.Length); } };
        Loaded += async (s, e) => { if (App.Shooting) { Demo(); return; } var mine = eye = new Eye(Came, 50); try { await mine.Open(); } catch (Exception x) { App.Log("camera: " + x.Message); says.Text = x is UnauthorizedAccessException ? "Windows doesn't let apps use the camera.\nTurn it on in Settings > Privacy > Camera." : x is InvalidOperationException ? x.Message : "The camera didn't start. Another app may be using it."; } };
    }
    protected override void Leaving() { if (eye != null) eye.Dispose(); } protected override void OnClosed(EventArgs e) { Leaving(); base.OnClosed(e); }
    void Look(int n) { look = n; Settings.Set("lettercam.look", Looks[n]); for (int i = 0; i < Looks.Length; i++) { var b = (Border)bar.Children[i]; b.Background = i == n ? Mat.S(Color.FromArgb(0x60, 255, 255, 255)) : (Brush)Brushes.Transparent; } }

    // the letters of a look as one strip, how much ink each dot has
    internal static byte[] Font(int look)
    {
        string set = look == 2 ? Kana : Ramp; int n = Ramp.Length, wide = n * CW; var v = new DrawingVisual(); using (var g = v.RenderOpen()) for (int i = 0; i < n; i++)
        {
            double x = i * CW, k = (double)i / (n - 1); if (look == 3) { if (i > 0) g.DrawEllipse(Brushes.White, null, new Point(x + CW / 2.0, CH / 2.0), .6 + 3.4 * k, .8 + 5.2 * k); continue; } if (look == 4) { double s = Math.Sqrt(k); if (i > 0) g.DrawRectangle(Brushes.White, null, new Rect(x + CW * (1 - s) / 2, CH * (1 - s) / 2, CW * s, CH * s)); continue; }
            var t = new FormattedText(set[i].ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 14, Brushes.White, 1); g.PushClip(new RectangleGeometry(new Rect(x, 0, CW, CH))); g.DrawText(t, new Point(x + (CW - t.Width) / 2, (CH - t.Height) / 2)); g.Pop();
        }
        var r = new RenderTargetBitmap(wide, CH, 96, 96, PixelFormats.Pbgra32); r.Render(v); var px = new byte[wide * CH * 4]; r.CopyPixels(px, wide * 4, 0); var a = new byte[wide * CH]; for (int i = 0; i < a.Length; i++) a[i] = px[i * 4 + 3]; return a;
    }
    // one picture: every cell takes the colour of its piece of the camera (mirrored) and a letter as bright as that piece
    internal static void Draw(byte[] cam, int w, int h, int[] to, byte[] font, int look, Color tint, double lo, double hi, int tick)
    {
        double k = Math.Min((double)w / W, (double)h / H), x0 = (w - W * k) / 2, y0 = (h - H * k) / 2; int n = Ramp.Length, wide = n * CW; double span = Math.Max(.12, hi - lo);
        Parallel.For(0, Rows, cy =>
        {
            for (int cx = 0; cx < Cols; cx++)
            {
                double r = 0, g = 0, b = 0; for (int s = 0; s < 4; s++) { int sx = Math.Min(w - 1, (int)(x0 + ((Cols - 1 - cx) + .25 + .5 * (s & 1)) * CW * k)), sy = Math.Min(h - 1, (int)(y0 + (cy + .25 + .5 * (s >> 1)) * CH * k)), i = (sy * w + sx) * 4; b += cam[i]; g += cam[i + 1]; r += cam[i + 2]; } r /= 4; g /= 4; b /= 4;
                double l = Math.Max(0, Math.Min(1, ((.2126 * r + .7152 * g + .0722 * b) / 255 - lo) / span)); int at = (int)(Math.Pow(l, .65) * (n - .01)); if (look == 2 && at > 1 && (cx * 7 + cy * 13 + tick / 3) % 11 == 0) at = 2 + (at + tick / 3 + cx) % (n - 2);
                double glow = look == 2 ? .55 + .45 * Math.Max(0, 1 - ((cy - (tick * (.5 + (cx * 37 % 11) * .07) + cx * 53 % Rows)) % Rows + Rows) % Rows / (double)Rows) : 1, up = 255 / Math.Max(60, Math.Max(r, Math.Max(g, b))), own = .55 + .45 * l; if (look == 1) { r = tint.R * (.25 + .85 * l); g = tint.G * (.25 + .85 * l); b = tint.B * (.25 + .85 * l); } else if (look == 2) { r = 60 * l * glow + (l > .85 ? 120 : 0); g = (70 + 200 * l) * glow; b = 90 * l * glow + (l > .85 ? 80 : 0); } else { r *= up * own; g *= up * own; b *= up * own; }
                double back = look == 0 || look > 2 ? .16 : .07; int fr = (int)Math.Min(255, r), fg = (int)Math.Min(255, g), fb = (int)Math.Min(255, b), br = (int)(fr * back * l), bg = (int)(fg * back * l), bb = (int)(fb * back * l);
                for (int y = 0; y < CH; y++) { int o = (cy * CH + y) * W + cx * CW, f = y * wide + at * CW; for (int x = 0; x < CW; x++) { int a = font[f + x]; to[o + x] = (br + (fr - br) * a / 255) << 16 | (bg + (fg - bg) * a / 255) << 8 | (bb + (fb - bb) * a / 255); } }
            }
        });
    }
    // the darkest and brightest there is, so a dim room gives a clear picture too
    internal static void Range(byte[] p, out double lo, out double hi) { var c = new int[256]; int all = 0; for (int i = 0; i + 3 < p.Length; i += 4 * 97) { c[(int)(.2126 * p[i + 2] + .7152 * p[i + 1] + .0722 * p[i])]++; all++; } int a = 0, x = 0, y = 255; while (x < 255 && (a += c[x]) < all * .04) x++; a = 0; while (y > 0 && (a += c[y]) < all * .02) y--; lo = x / 255.0; hi = Math.Max(y, x + 1) / 255.0; }
    void Came(BitmapSource b, Color c)
    {
        if (busy || Going) return; busy = true; int w = b.PixelWidth, h = b.PixelHeight; var cam = new byte[w * h * 4]; b.CopyPixels(cam, w * 4, 0); Show(cam, w, h);
    }
    async void Show(byte[] cam, int w, int h)
    {
        try { double a, z; Range(cam, out a, out z); lo += (a - lo) * .15; hi += (z - hi) * .15; if (fonts[look] == null) fonts[look] = Font(look); int l = look, t = tick++; var font = fonts[l]; var tint = Theme.Accent; await Task.Run(() => Draw(cam, w, h, dots, font, l, tint, lo, hi, t)); page.WritePixels(new Int32Rect(0, 0, W, H), dots, W * 4, 0); if (says.Text.Length > 0) says.Text = ""; } catch (Exception e) { App.Log("letters mirror: " + e.Message); } finally { busy = false; }
    }
    void Demo() { var p = HoldUp.Paint(Color.FromRgb(200, 90, 120), 640, 360); var cam = new byte[640 * 360 * 4]; p.CopyPixels(cam, 640 * 4, 0); if (fonts[look] == null) fonts[look] = Font(look); Draw(cam, 640, 360, dots, fonts[look], look, Theme.Accent, 0, 1, 0); page.WritePixels(new Int32Rect(0, 0, W, H), dots, W * 4, 0); says.Text = ""; }
    void Keep()
    {
        if (tick == 0 || Going) return; var pic = new WriteableBitmap(page); pic.Freeze(); flash.BeginAnimation(OpacityProperty, new DoubleAnimation(Motions.Any ? .85 : .3, 0, TimeSpan.FromMilliseconds(420))); Shots.Try(() => { string f = Shots.Save(pic); ShotLine.Hang(pic, f); Osd.Show("\uE73E", "Saved in Pictures, G-Notch", -1); });
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, @"^(letters? mirror|ascii( (cam|camera|mirror|me|selfie))?|text mirror)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE722", Text = "Letters mirror", Kind = "Your camera as moving text art", Act = Start }; }
}
