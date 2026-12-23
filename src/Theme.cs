using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Microsoft.Win32;
using WColor = System.Windows.Media.Color;

// The wallpaper decides the colours: notch accents, dock/widget tint, the app icon and the Windows accent.
static class Theme
{
    public static WColor Accent = LastAccent();
    // the accent Germu gave Windows last time, so the first picture already has the right colour
    static WColor LastAccent()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
        {
            object v = k == null ? null : k.GetValue("AccentColor");
            if (!(v is int)) return WColor.FromRgb(0x34, 0xC7, 0x59);
            var b = BitConverter.GetBytes((int)v); return WColor.FromRgb(b[0], b[1], b[2]);
        }
    }
    public static event Action Changed;

    static string lastPath;
    // Your own accent colour (Appearance page) wins over the wallpaper's; empty = follow the wallpaper.
    public static void Reapply() { string p = lastPath; if (p != null || !Wallpaper.On) System.Threading.Tasks.Task.Run(() => FromWallpaper(p, true)); }

    // The one colour of the desktop's clock, music and lyrics: your own accent colour, or white.
    public static string DeskInk() { string c = trial ?? Settings.Get("accent.custom", ""); return System.Text.RegularExpressions.Regex.IsMatch(c, "^#[0-9A-Fa-f]{6}$") ? c : "#FFFFFF"; }

    // ---- trying a colour: the notch, dock and desktop show it at once, nothing is saved ----
    // null goes back to the colour you had. The drawn icons (dock, tray, Germu herself) follow when the cursor rests.
    static string trial; static WColor before; static System.Windows.Threading.DispatcherTimer rested;
    public static bool Trying { get { return trial != null; } }
    public static void Try(string hex)
    {
        if (hex == trial) return;
        if (trial == null) before = Accent;
        trial = hex;
        Accent = hex == null ? before : (WColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        UI.Retint();
        Desk.Latest("ink", string.Format("window.germuInk&&germuInk('{0}','#{1:X2}{2:X2}{3:X2}')", DeskInk(), Accent.R, Accent.G, Accent.B));
        if (rested == null) { rested = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; rested.Tick += (s, e) => { rested.Stop(); if (Changed != null) Changed(); }; }
        rested.Stop(); rested.Start();
    }
    // Keep a colour ("" = automatic): saved, and the Windows accent and shortcuts follow.
    public static void Keep(string hex) { trial = null; if (rested != null) rested.Stop(); Settings.Set("accent.custom", hex); Reapply(); }

    public static void FromWallpaper(string path, bool setWindowsAccent)
    {
        lastPath = path;
        var own = Wallpaper.On ? default(WColor) : LastAccent();   // Windows keeps its own colour: then that is ours too
        Color c = !Wallpaper.On ? Color.FromArgb(own.R, own.G, own.B) : Dominant(Scene.ColourPhoto() ?? path);   // live video on: the colours of what you see, not the hidden photo
        string custom = Settings.Get("accent.custom", "");
        if (custom.Length == 7) try { c = ColorTranslator.FromHtml(custom); } catch (Exception) { }
        Accent = WColor.FromRgb(c.R, c.G, c.B);
        if (setWindowsAccent && Wallpaper.On) SetWindowsAccent(c);
        try { SaveIco(Path.Combine(Wallpaper.Root, "germu.ico"), c); } catch (IOException) { }   // shortcuts pick up the new colour
        // wallpaper work runs off the UI thread; listeners touch WPF objects
        if (Changed != null && App.UI != null) App.UI.BeginInvoke(new Action(() => Changed()));
    }

    // Most common vivid hue in a downscaled copy, pushed to a clear UI-friendly brightness.
    public static Color Dominant(string path) { using (var src = Image.FromFile(path)) return Dominant(src); }
    public static Color Dominant(Image src)
    {
        var buckets = new double[36]; var sumR = new double[36]; var sumG = new double[36]; var sumB = new double[36];
        using (var small = new Bitmap(src, 96, 54))
        {
            for (int y = 0; y < small.Height; y++)
                for (int x = 0; x < small.Width; x++)
                {
                    Color p = small.GetPixel(x, y);
                    float s = p.GetSaturation(), v = Math.Max(p.R, Math.Max(p.G, p.B)) / 255f;
                    if (s < 0.25f || v < 0.25f) continue;           // skip greys, near-black
                    int b = (int)(p.GetHue() / 10f) % 36;
                    double w = s * v;
                    buckets[b] += w; sumR[b] += p.R * w; sumG[b] += p.G * w; sumB[b] += p.B * w;
                }
        }
        int best = 0; for (int i = 1; i < 36; i++) if (buckets[i] > buckets[best]) best = i;
        if (buckets[best] < 1) return Color.FromArgb(0x4A, 0x9F, 0xE8);   // nearly monochrome wallpaper: calm blue
        Color avg = Color.FromArgb((int)(sumR[best] / buckets[best]), (int)(sumG[best] / buckets[best]), (int)(sumB[best] / buckets[best]));
        return FromHsv(avg.GetHue(), Math.Max(0.55, avg.GetSaturation()), 0.88);
    }

    public static Color FromHsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c, r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }

    // hue 0..360, saturation and brightness 0..1 (GetSaturation and GetBrightness of .NET are the HSL ones)
    public static void ToHsv(Color c, out double h, out double s, out double v)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
        h = c.GetHue(); s = max == 0 ? 0 : (max - min) / max; v = max / 255;
    }

    public static WColor Shade(WColor c, double t, byte alpha)
    {
        Func<byte, byte> f = v => (byte)(t >= 0 ? v + (255 - v) * t : v * (1 + t));
        return WColor.FromArgb(alpha, f(c.R), f(c.G), f(c.B));
    }

    // ---- Island G icon (pill + G + live dot), drawn in the accent colour ----
    public static Bitmap DrawIcon(int size, Color dot) { return DrawIcon(size, dot, false); }
    // bigG (app/dock icon): a taller pill (56 units instead of 40, 8 more above and below) with a bigger G and dot;
    // the accent tile still shows around it. The tray keeps the original proportions.
    public static Bitmap DrawIcon(int size, Color dot, bool bigG)
    {
        var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
            float k = size / 96f;
            using (var pill = new GraphicsPath())
            {
                float x = 4 * k, y = (bigG ? 20 : 28) * k, w = 88 * k, h = (bigG ? 56 : 40) * k, r = h;
                pill.AddArc(x, y, r, r, 90, 180); pill.AddArc(x + w - r, y, r, r, 270, 180); pill.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(0x0B, 0x0B, 0x0F))) g.FillPath(b, pill);
            }
            using (var pen = new Pen(Color.White, Math.Max(1.6f, (size <= 32 ? 5.5f : 4f) * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var gp = new GraphicsPath())
            {
                // the "G": arc from top-right round to the right, then a short bar inwards
                float gr = bigG ? 18 : 14, cx = bigG ? 34 : 32;   // G radius and centre x (centre y 48); the stroke clears the pill edge by 5 (big) / 4
                gp.AddArc((cx - gr) * k, (48 - gr) * k, gr * 2 * k, gr * 2 * k, -40, -290);
                if (bigG) gp.AddLine(49.6f * k, 57 * k, 38 * k, 57 * k);   // bar starts where the bigger arc ends (30 degrees)
                else gp.AddLine(44 * k, 54 * k, 36 * k, 54 * k);
                g.DrawPath(pen, gp);
            }
            float dr = (size <= 32 ? 7.5f : bigG ? 7f : 6f) * k, dx = (bigG ? 70 : 68) * k;
            var seen = Skin.Readable(WColor.FromRgb(dot.R, dot.G, dot.B), true, 150);   // the pill is black
            using (var b = new SolidBrush(Color.FromArgb(seen.R, seen.G, seen.B))) g.FillEllipse(b, dx - dr, 48 * k - dr, dr * 2, dr * 2);
        }
        return bmp;
    }

    // App icon for the exe, shortcuts and the dock: a rounded tile like other app icons (accent gradient, soft rim),
    // with the Island G pill sitting on it. The plain pill (DrawIcon) stays for the tray and the notch.
    public static Bitmap DrawAppIcon(int size, Color accent)
    {
        var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.Clear(Color.Transparent);
            float m = Math.Max(0.5f, size * 0.06f), s = size - 2 * m, r = s * 0.46f;
            using (var tile = new GraphicsPath())
            {
                tile.AddArc(m, m, r, r, 180, 90); tile.AddArc(m + s - r, m, r, r, 270, 90);
                tile.AddArc(m + s - r, m + s - r, r, r, 0, 90); tile.AddArc(m, m + s - r, r, r, 90, 90); tile.CloseFigure();
                using (var fill = new LinearGradientBrush(new RectangleF(m, m, s, s), Mix(accent, Color.White, 0.28f), Mix(accent, Color.Black, 0.22f), 90f))
                    g.FillPath(fill, tile);
                using (var rim = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, size / 64f))) g.DrawPath(rim, tile);
            }
            int inner = (int)Math.Round(s * 0.92);
            using (var pill = DrawIcon(Math.Max(16, inner * 2), accent, true))   // drawn large then scaled down: smoother edges
                g.DrawImage(pill, (size - inner) / 2f, (size - inner) / 2f, inner, inner);
        }
        return bmp;
    }

    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    public static Icon MakeIcon(Color dot)
    {
        using (var bmp = DrawIcon(32, dot))
        {
            IntPtr h = bmp.GetHicon();   // FromHandle never frees it: a copy that owns its handle goes out
            try { using (var i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    // Multi-size .ico (PNG entries) for the exe and shortcuts.
    public static void SaveIco(string path, Color dot)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 256 };
        var pngs = new List<byte[]>();
        foreach (int s in sizes) using (var b = DrawAppIcon(s, dot)) using (var ms = new MemoryStream()) { b.Save(ms, System.Drawing.Imaging.ImageFormat.Png); pngs.Add(ms.ToArray()); }
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int off = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32); w.Write(pngs[i].Length); w.Write(off); off += pngs[i].Length;
            }
            foreach (var p in pngs) w.Write(p);
        }
    }

    // ---- Windows accent (HKCU only), same palette recipe as the earlier set-accent.ps1 ----
    public static void SetWindowsAccent(Color c)
    {
        double[] t = { .6, .4, .2, 0, -.2, -.42, -.65 };
        var pal = new List<byte>();
        foreach (double s in t) { Color x = ShadeD(c, s); pal.AddRange(new byte[] { x.R, x.G, x.B, 0xFF }); }
        pal.AddRange(new byte[] { 0x69, 0x79, 0x7E, 0xFF });
        Color dark1 = ShadeD(c, -.2);
        int abgr = BitConverter.ToInt32(new byte[] { c.R, c.G, c.B, 0xFF }, 0);
        int abgrDark = BitConverter.ToInt32(new byte[] { dark1.R, dark1.G, dark1.B, 0xFF }, 0);
        int argb = BitConverter.ToInt32(new byte[] { c.B, c.G, c.R, 0xC4 }, 0);
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
        {
            k.SetValue("AccentPalette", pal.ToArray(), RegistryValueKind.Binary);
            k.SetValue("AccentColorMenu", abgr, RegistryValueKind.DWord);
            k.SetValue("StartColorMenu", abgrDark, RegistryValueKind.DWord);
        }
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\DWM"))
        {
            k.SetValue("AccentColor", abgr, RegistryValueKind.DWord);
            k.SetValue("ColorizationColor", argb, RegistryValueKind.DWord);
            k.SetValue("ColorizationAfterglow", argb, RegistryValueKind.DWord);
        }
        Native.BroadcastSettingChange("ImmersiveColorSet");
    }

    // Your own accent colour and Windows Spotlight, kept before the first photo changes them and put back when G-Notch is removed.
    const string Dwm = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", Menu = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    internal const string Spotlight = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    static readonly string[][] Yours = { new[] { Dwm, "AccentColor" }, new[] { Dwm, "ColorizationColor" }, new[] { Dwm, "ColorizationAfterglow" }, new[] { Menu, "AccentColorMenu" }, new[] { Menu, "StartColorMenu" }, new[] { Menu, "AccentPalette" } };
    public static void Remember()
    {
        if (Settings.Get("accent.before", "") != "") return;
        string all = string.Join(";", Array.ConvertAll(Yours, v => Text(Registry.GetValue(v[0], v[1], null)))), spot = Text(Registry.GetValue(Spotlight, "RotatingLockScreenEnabled", null));
        App.UI.BeginInvoke(new Action(() => Settings.Set("accent.before", all, "spotlight.before", spot)));
    }
    public static bool PutBack()
    {
        var all = Settings.Get("accent.before", "").Split(';'); if (all.Length != Yours.Length || !(Value(all[0]) is int)) return false;
        for (int i = 0; i < all.Length; i++) { object v = Value(all[i]); if (v != null) Registry.SetValue(Yours[i][0], Yours[i][1], v, v is int ? RegistryValueKind.DWord : RegistryValueKind.Binary); }
        Native.BroadcastSettingChange("ImmersiveColorSet"); return true;
    }
    internal static string Text(object v) { return v is int ? ((int)v).ToString(System.Globalization.CultureInfo.InvariantCulture) : v is byte[] ? "x" + BitConverter.ToString((byte[])v) : ""; }
    internal static object Value(string s)
    {
        int n; if (int.TryParse(s, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out n)) return n;
        if (s.Length < 3 || s[0] != 'x') return null; try { return Array.ConvertAll(s.Substring(1).Split('-'), h => Convert.ToByte(h, 16)); } catch (FormatException) { return null; }
    }

    static Color ShadeD(Color c, double t)
    {
        Func<int, int> f = v => (int)(t >= 0 ? v + (255 - v) * t : v * (1 + t));
        return Color.FromArgb(f(c.R), f(c.G), f(c.B));
    }
}
