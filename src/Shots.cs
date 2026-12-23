using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// A screenshot you just took waits as a small picture in the lower left corner: pin it on the screen, read its text, keep it on the shelf, or drag it into any app.
static class Shots
{
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    static ShotCard open;
    public static bool On { get { return Settings.Bool("shot.on", true); } }
    // Only what a screenshot tool put there: pictures copied from pages and documents come with more than the picture.
    internal static bool FromTool(string owner, string[] formats) { return !formats.Any(f => f == "HTML Format" || f == "FileDrop" || f == "Rich Text Format" || f == "Text" || f == "UnicodeText") && (owner == "" || new[] { "screenclippinghost", "snippingtool", "sharex", "greenshot", "lightshot", "flameshot", "explorer" }.Contains(owner.ToLowerInvariant())); }
    public static void Came(BitmapSource pic, IDataObject data)
    {
        if (!On || !Settings.Enabled || pic == null || pic.PixelWidth < 12 || pic.PixelHeight < 12) return; string owner = ""; uint pid = 0; var w = GetClipboardOwner(); if (w != IntPtr.Zero) Native.GetWindowThreadProcessId(w, out pid); if (pid != 0) { string p = Native.ProcessPath(pid); owner = p == null ? "?" : Path.GetFileNameWithoutExtension(p); }
        if (!FromTool(owner, data.GetFormats(false)) || Native.ForegroundIsFullscreen() && owner == "") return; Show(pic);
    }
    internal static void Show(BitmapSource pic) { if (open != null) { open.Keep(); open.Close(); } open = new ShotCard(pic); var me = open; me.Closed += (s, e) => { if (open == me) open = null; }; me.Show(); }
    public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "G-Notch"); } }
    // a file only once somebody wants one
    public static string Save(BitmapSource pic) { Directory.CreateDirectory(Folder); string p = Path.Combine(Folder, "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png"); for (int i = 2; File.Exists(p); i++) p = Path.Combine(Folder, "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + " (" + i + ").png"); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(pic)); using (var f = File.Create(p)) e.Save(f); return p; }
    public static async void Read(BitmapSource pic) { try { string t = await ReadText.From(pic); if (t.Trim().Length == 0) Osd.Show("\uE8D2", "No text in it", -1); else App.Open(new TextPanel(t)); } catch (Exception e) { App.Log("text of a screenshot: " + e.Message); Osd.Show("\uE783", "The text could not be read", -1); } }
    internal static void Try(Action a) { try { a(); } catch (Exception e) { App.Log("screenshot: " + e.Message); Osd.Show("\uE783", "That did not work", -1); } }
}

class ShotCard : Window
{
    readonly BitmapSource pic; readonly DispatcherTimer until = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; readonly TranslateTransform at = new TranslateTransform(); readonly ScaleTransform size = new ScaleTransform(1, 1); bool leaving; string file; Point from; bool armed;
    public ShotCard(BitmapSource pic)
    {
        this.pic = pic; UI.Overlay(this, true); Title = "Screenshot"; SizeToContent = SizeToContent.WidthAndHeight; double k = Math.Min(1, Math.Min(250.0 / pic.PixelWidth, 160.0 / pic.PixelHeight)); double w = Math.Max(150, pic.PixelWidth * k), h = Math.Max(54, pic.PixelHeight * k);
        var img = new Image { Source = pic, Width = pic.PixelWidth * k, Height = pic.PixelHeight * k, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); var face = new Grid { Width = w, Height = h, Background = UI.B(0xFF16161A), Clip = new RectangleGeometry(new Rect(0, 0, w, h), 13, 13), Cursor = Cursors.Hand, Children = { img } }; face.ToolTip = "Click to pin it on the screen, or drag it into an app";
        face.MouseLeftButtonDown += (s, e) => { from = e.GetPosition(this); armed = true; }; face.MouseLeftButtonUp += (s, e) => { if (armed) Pin(); armed = false; }; face.MouseMove += (s, e) => { if (!armed || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - from).Length < 7) return; armed = false; Shots.Try(() => { if (file == null) file = Shots.Save(pic); until.Stop(); var got = DragDrop.DoDragDrop(face, new DataObject(DataFormats.FileDrop, new[] { file }), DragDropEffects.Copy); if (got != DragDropEffects.None) Leave(); else until.Start(); }); };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) }; Action<string, string, Action> b = (g, tip, a) => row.Children.Add(UI.IconButton(g, 13, a, tip)); b("\uE718", "Pin it on the screen", Pin); b("\uE790", "Put it on a nice ground", () => { Leave(); App.Open(new FramerPanel(pic)); }); b("\uE8D2", "Copy or translate its text", () => { Leave(); Shots.Read(pic); }); b("\uE7B8", "Keep it on the shelf", () => { Leave(); Shots.Try(() => Shelf.Add(new[] { file ?? Shots.Save(pic) })); }); b("\uE74E", "Save it in Pictures", () => { Leave(); Shots.Try(() => { Shots.Save(pic); Osd.Show("\uE73E", "Saved in Pictures, G-Notch", -1); }); }); b("\uE711", "Close", Leave);
        Content = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(20), Padding = new Thickness(8, 8, 8, 6), Margin = new Thickness(10), BorderBrush = Mat.Down(Color.FromArgb(0x66, 255, 255, 255), Color.FromArgb(0x14, 255, 255, 255)), BorderThickness = new Thickness(1), Child = new StackPanel { Children = { face, row } }, RenderTransformOrigin = new Point(0, 1), RenderTransform = new TransformGroup { Children = { size, at } } };
        SizeChanged += (s, e) => Place(); Loaded += (s, e) => { Place(); if (!Motions.Any) return; var ease = Motions.Ease(new BackEase { Amplitude = .45, EasingMode = EasingMode.EaseOut }); Go(at, TranslateTransform.XProperty, -330, 0, 460, ease); Go(size, ScaleTransform.ScaleXProperty, .7, 1, 460, ease); Go(size, ScaleTransform.ScaleYProperty, .7, 1, 460, ease); }; until.Tick += (s, e) => { Keep(); Leave(); }; until.Start(); MouseEnter += (s, e) => until.Stop(); MouseLeave += (s, e) => { if (!leaving) until.Start(); }; Closed += (s, e) => until.Stop();
    }
    internal void Keep() { if (!leaving) Shots.Try(() => ShotLine.Hang(pic, file)); }   // nothing was done with it: onto the line
    void Place() { Left = Scr.L + 8; Top = Scr.B - ActualHeight - 10; }
    static void Go(Animatable o, DependencyProperty p, double a, double b, int ms, IEasingFunction ease, Action then = null) { var x = new DoubleAnimation(a, b, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease }; if (then != null) x.Completed += (s, e) => then(); o.BeginAnimation(p, x); }
    void Pin() { var p = new PinnedShot(pic, Left + 18, Top - 6); p.Show(); Leave(); }
    void Leave() { if (leaving) return; leaving = true; until.Stop(); IsHitTestVisible = false; if (!Motions.Any) { Close(); return; } Go(at, TranslateTransform.XProperty, at.X, -340, 260, new CubicEase { EasingMode = EasingMode.EaseIn }, Close); }
}

// A picture that stays on top of everything. Drag it, scroll for its size, Ctrl + scroll to see through it, double-click to close.
class PinnedShot : Window
{
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);   // this window never has the keyboard, so WPF does not know
    static readonly List<PinnedShot> all = new List<PinnedShot>(); readonly Image img; readonly BitmapSource pic; double k; readonly double full;
    public PinnedShot(BitmapSource pic, double x, double y)
    {
        this.pic = pic; UI.Overlay(this, true); Title = "Pinned picture"; full = 1 / Scr.K; k = Math.Min(1, Math.Min(Scr.W * .5 / (pic.PixelWidth * full), Scr.H * .6 / (pic.PixelHeight * full))); img = new Image { Source = pic, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); SizeToContent = SizeToContent.WidthAndHeight; Size_();
        var card = new Border { Margin = new Thickness(9), BorderBrush = UI.B(0x80FFFFFF), BorderThickness = new Thickness(1), Child = img, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = .5 }, ToolTip = "Scroll: size. Ctrl + scroll: see through. Double-click: close. Right-click: more", Cursor = Cursors.SizeAll }; Content = card; Left = x; Top = Math.Max(Scr.T, y - pic.PixelHeight * full * k);
        MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Leave(); else DragMove(); }; MouseWheel += (s, e) => { e.Handled = true; bool up = e.Delta > 0; if ((GetKeyState(0x11) & 0x8000) != 0) { Opacity = Math.Max(.2, Math.Min(1, Opacity + (up ? .1 : -.1))); return; } double was = k; k = Math.Max(.1, Math.Min(4, k * (up ? 1.1 : 1 / 1.1))); var m = e.GetPosition(this); double f = k / was; Size_(); Left -= m.X * (f - 1); Top -= m.Y * (f - 1); };
        MouseRightButtonUp += (s, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true }.Header(pic.PixelWidth + " \u00D7 " + pic.PixelHeight).Item("\uE8C8", "Copy", () => Shots.Try(() => { ClipHistory.Ignore = true; Clipboard.SetImage(pic); ClipHistory.Ignore = false; Osd.Show("\uE8C8", "Copied", -1); })).Item("\uE74E", "Save in Pictures", () => Shots.Try(() => { Shots.Save(pic); Osd.Show("\uE73E", "Saved in Pictures, G-Notch", -1); })).Item("\uE8D2", "Read its text", () => Shots.Read(pic)).Item("\uE740", "Real size", () => { k = 1; Size_(); Opacity = 1; }).Line().Item("\uE711", "Close", Leave).Item("\uE74D", "Close all pinned", () => { foreach (var a in all.ToList()) a.Close(); }).Show(); };
        all.Add(this); Closed += (s, e) => all.Remove(this); Loaded += (s, e) => { if (Motions.Any) Mat.Pop(card, 0); };
    }
    void Size_() { img.Width = pic.PixelWidth * full * k; img.Height = pic.PixelHeight * full * k; }
    void Leave() { if (!Motions.Any) { Close(); return; } var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(140)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }
}

// Your settings, notes, tasks and lists in one zip, and back again. Recorded voice notes and web caches are left out.
static class Backup
{
    static readonly string[] Not = { "webview", "webview-effects", "voice", "startup.profile", "phone-in" };
    internal static bool Goes(string rel) { return !Not.Contains(rel.Split('\\', '/')[0], StringComparer.OrdinalIgnoreCase); }
    public static void Save(string to) { string tmp = to + ".part"; File.Delete(tmp); try { using (var z = System.IO.Compression.ZipFile.Open(tmp, System.IO.Compression.ZipArchiveMode.Create)) foreach (var f in Directory.GetFiles(Settings.DataDir, "*", SearchOption.AllDirectories)) { string rel = f.Substring(Settings.DataDir.Length + 1); if (!Goes(rel) || rel.EndsWith(".new")) continue; using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var o = z.CreateEntry(rel.Replace('\\', '/')).Open()) s.CopyTo(o); } File.Delete(to); File.Move(tmp, to); } catch (Exception) { File.Delete(tmp); throw; } }
    // why a file can't be used, or null
    internal static string Wrong(string zip) { try { using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) { if (z.GetEntry("settings.txt") == null) return "This is no copy made by G-Notch."; if (z.Entries.Any(e => e.FullName.Contains("..") || e.FullName.Contains(":") || e.FullName.StartsWith("/") || e.FullName.StartsWith("\\"))) return "This file is not safe to use."; if (z.Entries.Sum(e => e.Length) > 200000000) return "This file is too big."; return null; } } catch (Exception) { return "This file can't be read."; } }
    internal static void Bring(string zip, string dir)
    {
        using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) foreach (var e in z.Entries.Where(e => e.Name.Length > 0 && Goes(e.FullName))) { string to = Path.GetFullPath(Path.Combine(dir, e.FullName)); if (!to.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)) continue; Directory.CreateDirectory(Path.GetDirectoryName(to)); System.IO.Compression.ZipFileExtensions.ExtractToFile(e, to, true); }
    }
    // The running app would write its own state over what comes back, so a second start does it once this one is gone.
    public static void Restart(string zip) { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName, "--bring-back " + System.Diagnostics.Process.GetCurrentProcess().Id + " \"" + zip + "\"") { UseShellExecute = false }); Application.Current.Shutdown(); }
    public static int Second(int old, string zip)
    {
        try { using (var p = System.Diagnostics.Process.GetProcessById(old)) if (!p.WaitForExit(15000)) return 1; } catch (ArgumentException) { }
        try { if (Wrong(zip) == null) { Save(Path.Combine(Wallpaper.Root, "data-before.zip")); Bring(zip, Settings.DataDir); } } catch (Exception e) { App.Log("bring back: " + e); }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName, "--quiet") { UseShellExecute = false }); return 0;
    }
}
