using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;

// The phone effects drawn by the graphics card: effects\index.html in a see-through window over the whole screen that clicks go through.
// The web engine (WebView2) opens when a phone connects, so the first photo doesn't wait for it, and closes when it wasn't needed for a while.
// It has its own thread, like Desk, so opening it can't hold up the notch.
static class PhoneShow
{
    public static readonly string[] Names = { "Portal", "Volcano", "Goal", "Meteor", "Wave", "Plane", "Fireworks", "Genie", "Balloons", "Saucer", "Polaroid", "Blind", "Bungee", "Trapdoor", "Bubble" };
    public static string Said = "";                       // how smooth the last one was, for --bench
    const int NapAfter = 120, Patience = 9, Longest = 12;   // seconds: unused before it closes; to open; for one effect

    class Glass : Form
    {
        public Glass() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x08000000 | 0x00200000; return p; } }   // layered, clicks go through, no Alt+Tab, on top, never active, see-through
    }
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);

    static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    static Control post; static Glass form; static CoreWebView2Controller view; static System.Windows.Forms.Timer look;
    static bool opening, open, playing; static string want, wantPhoto, germu; static Action<bool> over; static DateTime used, began;

    static void On(Action a)   // on this class's own thread, which starts with its first job
    {
        if (post == null)
        {
            var up = new ManualResetEventSlim();
            var t = new Thread(() =>
            {
                post = new Control(); var h = post.Handle; look = new System.Windows.Forms.Timer { Interval = 1000 }; look.Tick += (s, e) => Look();
                up.Set(); Application.Run();
            }) { IsBackground = true, Name = "phone effects" };
            t.SetApartmentState(ApartmentState.STA); t.Start(); up.Wait();
        }
        post.BeginInvoke(new Action(() => { try { a(); } catch (Exception e) { Fail(e.Message); } }));
    }

    // All called on the app's own thread. done: true when it played, false when this PC can't (the caller then draws a simpler one).
    public static void Warm(string name) { Germu(); On(() => { used = DateTime.UtcNow; if (open) { if (!playing) Js("ready(" + json.Serialize(name) + ")"); } else Open(name); }); }
    public static void Play(string name, ImageSource photo, Action<bool> done)
    {
        Germu(); string p = Uri(photo as BitmapSource, false);
        On(() => { if (want != null || playing) { done(true); return; } want = name; wantPhoto = p; over = done; began = used = DateTime.UtcNow; look.Start(); if (open) Go(); else Open(name); });
    }
    public static void Photo(ImageSource photo) { string p = Uri(photo as BitmapSource, false); if (p != null) On(() => { if (want != null) wantPhoto = wantPhoto ?? p; else if (playing) Js("land(" + json.Serialize(p) + ")"); }); }

    static void Germu()   // her happy and her loving face, for Balloons and Saucer
    {
        if (germu != null) return;
        germu = json.Serialize(new[] { Mood.Happy, Mood.Love }.Select(m =>
        {
            var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawImage(Mascot.Get(m, 0), new System.Windows.Rect(0, 0, 640, 528));
            var b = new RenderTargetBitmap(640, 528, 96, 96, PixelFormats.Pbgra32); b.Render(v); return Uri(b, true);
        }).ToArray());
    }
    internal static string Uri(BitmapSource b, bool clear)
    {
        if (b == null) return null;
        BitmapEncoder e = clear ? (BitmapEncoder)new PngBitmapEncoder() : new JpegBitmapEncoder { QualityLevel = 90 }; e.Frames.Add(BitmapFrame.Create(b));
        using (var m = new MemoryStream()) { e.Save(m); return "data:image/" + (clear ? "png" : "jpeg") + ";base64," + Convert.ToBase64String(m.ToArray()); }
    }

    static async void Open(string name)
    {
        if (opening || open) return;
        opening = true; look.Start(); Glass f = null; CoreWebView2Controller v = null;
        try
        {
            f = new Glass { Bounds = Scr.Px }; SetLayeredWindowAttributes(f.Handle, 0, 255, 2); form = f;
            // its own folder: two sets of options can't share one. The fast graphics card, on laptops with two
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.DataDir, "webview-effects"), new CoreWebView2EnvironmentOptions("--force_high_performance_gpu"));
            v = await env.CreateCoreWebView2ControllerAsync(f.Handle);
            v.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0, 0, 0, 0); v.Bounds = new Rectangle(Point.Empty, f.Size);
            var c = v.CoreWebView2; c.Settings.AreDevToolsEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsStatusBarEnabled = c.Settings.AreHostObjectsAllowed = false;
            string page = new System.Uri(Path.Combine(Wallpaper.Root, "effects", "index.html")).AbsoluteUri;   // ours only: nothing may take it anywhere else
            c.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(page, StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
            c.NewWindowRequested += (s, e) => e.Handled = true;
            c.ProcessFailed += (s, e) => { if (view == v) On(() => Fail("the web engine stopped (" + e.ProcessFailedKind + ")")); };
            var ready = new TaskCompletionSource<bool>();
            c.WebMessageReceived += (s, e) =>
            {
                string m = e.TryGetWebMessageAsString();
                if (m == "ready") ready.TrySetResult(true);
                else if (m.StartsWith("done ")) { Said = m.Substring(5); End(true); }
                else if (m.StartsWith("fail ")) { if (!ready.TrySetException(new Exception(m.Substring(5)))) On(() => Fail(m.Substring(5))); }
            };
            view = v; c.Navigate(page);
            if (await Task.WhenAny(ready.Task, Task.Delay(Patience * 1000)) != ready.Task) throw new TimeoutException("the page did not open"); await ready.Task;
            if (view != v) return;
            open = true; Js("meet(" + germu + ")");
            if (want != null) Go(); else { Js("ready(" + json.Serialize(name) + ")"); v.IsVisible = false; }
        }
        catch (Exception e) { Fail(e.Message); if (v != null && view != v) try { v.Close(); } catch (Exception) { } }
        finally { opening = false; }
    }

    static void Go()
    {
        string n = want, p = wantPhoto; want = wantPhoto = null; playing = true; began = DateTime.UtcNow;
        var b = Scr.Px; if (form.Bounds != b) { form.Bounds = b; view.Bounds = new Rectangle(Point.Empty, b.Size); }
        form.Show(); SetWindowPos(form.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); view.IsVisible = true;   // on top, without taking the keyboard
        Js("go(" + json.Serialize(n) + "," + json.Serialize(p) + ")");
    }
    static async void Js(string js) { try { if (view != null) await view.CoreWebView2.ExecuteScriptAsync(js); } catch (Exception e) { Fail(e.Message); } }

    static void End(bool ok)
    {
        bool had = playing || want != null; playing = false; want = wantPhoto = null; used = DateTime.UtcNow;
        if (view != null) view.IsVisible = false; if (form != null) form.Hide();
        var o = over; over = null; if (had && o != null) o(ok);
    }
    static void Fail(string why)
    {
        App.Log("phone effect: " + why); End(false); Close();
    }
    static void Close()
    {
        open = false; look.Stop(); var v = view; var f = form; view = null; form = null;
        if (v != null) try { v.Close(); } catch (Exception) { }
        if (f != null) f.Dispose();
    }
    static void Look()
    {
        double wait = (DateTime.UtcNow - began).TotalSeconds;
        if (playing ? wait > Longest : want != null && wait > Patience + 2) Fail("took too long");
        else if (open && !playing && want == null && (DateTime.UtcNow - used).TotalSeconds > NapAfter) Close();
    }
}
