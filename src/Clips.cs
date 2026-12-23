using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// What you pinned in the clipboard history, encrypted by Windows for your account only (DPAPI): another user or another PC can't read it.
// Only pins are ever written. What password managers mark as private never gets into the history, so it can't be pinned either.
static class ClipPins
{
    public const int Most = 40; static readonly string File_ = Path.Combine(Settings.DataDir, "pins.dat"); static readonly byte[] salt = System.Text.Encoding.ASCII.GetBytes("G-Notch pins"); static readonly object gate = new object(); static int asked, written; static bool ready;

    public static void Start()
    {
        Task.Run(() =>
        {
            List<ClipHistory.Entry> had = null; bool busy = false;
            try { had = File.Exists(File_) ? Unpack(ProtectedData.Unprotect(File.ReadAllBytes(File_), salt, DataProtectionScope.CurrentUser)) : new List<ClipHistory.Entry>(); }
            catch (Exception e) { App.Log("pins: " + e.Message); busy = e is IOException && !(e is EndOfStreamException) || e is UnauthorizedAccessException; }   // busy: nothing is saved over it this time
            if (had == null && !busy) try { File.Copy(File_, File_ + ".old", true); had = new List<ClipHistory.Entry>(); } catch (Exception e) { App.Log("pins: " + e.Message); }   // unreadable, as after a new Windows: kept aside
            if (had != null) App.UI.BeginInvoke(new Action(() => { ClipHistory.Items.RemoveAll(x => x.Text != null && had.Any(h => h.Text == x.Text)); ClipHistory.Items.AddRange(had); ready = true; }));
        });
    }
    // null: done. Otherwise why not
    public static string Pin(ClipHistory.Entry e, bool on)
    {
        if (!ready) return "The pins can't be saved now"; if (on && ClipHistory.Items.Count(x => x.Pinned) >= Most) return Most + " pins is the most"; e.Pinned = on; Save(); return null;
    }
    public static void Save()
    {
        if (!ready) return; var all = ClipHistory.Items.Where(x => x.Pinned).ToList(); int mine = ++asked;
        Task.Run(() =>
        {
            lock (gate)
            {
                if (mine < written) return; written = mine;   // a newer one was quicker
                try { if (all.Count == 0) { File.Delete(File_); return; } File.WriteAllBytes(File_ + ".new", ProtectedData.Protect(Pack(all), salt, DataProtectionScope.CurrentUser)); File.Copy(File_ + ".new", File_, true); File.Delete(File_ + ".new"); }
                catch (Exception x) { App.Log("pins: " + x.Message); App.UI.BeginInvoke(new Action(() => Osd.Show("\uE783", "The pins could not be saved", -1))); }
            }
        });
    }
    internal static byte[] Pack(List<ClipHistory.Entry> all)
    {
        using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
        {
            w.Write(1); w.Write(all.Count);
            foreach (var e in all) { w.Write(e.At.Ticks); w.Write(e.Text != null); byte[] b; if (e.Text != null) b = System.Text.Encoding.UTF8.GetBytes(e.Text); else using (var p = new MemoryStream()) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(e.Image)); enc.Save(p); b = p.ToArray(); } w.Write(b.Length); w.Write(b); }
            w.Flush(); return m.ToArray();
        }
    }
    internal static List<ClipHistory.Entry> Unpack(byte[] data)
    {
        var all = new List<ClipHistory.Entry>();
        using (var r = new BinaryReader(new MemoryStream(data)))
        {
            if (r.ReadInt32() != 1) throw new InvalidDataException("another version"); int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                var e = new ClipHistory.Entry { At = new DateTime(r.ReadInt64()), Pinned = true }; bool text = r.ReadBoolean(); int size = r.ReadInt32(); byte[] b = r.ReadBytes(size); if (b.Length != size) throw new EndOfStreamException();
                if (text) e.Text = System.Text.Encoding.UTF8.GetString(b); else { var p = BitmapDecoder.Create(new MemoryStream(b), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; p.Freeze(); e.Image = p; e.Shrink(); } all.Add(e);
            }
        }
        return all;
    }
    // pinned ones first, then the newest; every word you typed has to be in it
    internal static List<ClipHistory.Entry> Find(IEnumerable<ClipHistory.Entry> all, string q)
    {
        var words = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return all.Where(e => words.All(w => (e.Text ?? "picture image screenshot").IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).OrderBy(e => !e.Pinned).ToList();
    }
}

// What you copied: search as you type, pin, paste as plain text, or let one go through the shredder.
class ClipboardPanel : DropPanel
{
    const double Wide = 362; readonly GlideRows rows = new GlideRows(Wide, 6); readonly TextBox box; readonly ScrollViewer view; readonly Canvas falling = new Canvas { IsHitTestVisible = false }; readonly TextBlock none = UI.Text("", 12.5, UI.Grey, FontWeights.Normal);
    readonly Dictionary<object, Action<bool>> tools = new Dictionary<object, Action<bool>>(); readonly Dictionary<object, GlassRow> glass = new Dictionary<object, GlassRow>(); List<ClipHistory.Entry> shown; ClipHistory.Entry at;
    public ClipboardPanel() : base(412)
    {
        var head = new DockPanel(); var clear = Kit.Pill("Clear", Clear); clear.ToolTip = "Pinned ones stay"; clear.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(clear, System.Windows.Controls.Dock.Right); head.Children.Add(clear); head.Children.Add(Kit.Title("Clipboard")); Body.Children.Add(head);
        box = new TextBox { Background = Brushes.Transparent, Foreground = UI.White, CaretBrush = UI.White, BorderThickness = new Thickness(0), FontFamily = UI.Font, FontSize = 13.5, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 200 }; System.Windows.Automation.AutomationProperties.SetName(box, "Search what you copied"); var hint = UI.Text("Search what you copied", 13.5, UI.Grey, FontWeights.Normal); hint.Margin = new Thickness(3, 0, 0, 1); hint.IsHitTestVisible = false;
        var g = UI.Glyph("\uE721", 13, UI.Accent); g.Margin = new Thickness(14, 0, 10, 0); DockPanel.SetDock(g, System.Windows.Controls.Dock.Left); Body.Children.Add(new Border { Height = 36, CornerRadius = new CornerRadius(18), Background = UI.Tile, Margin = new Thickness(0, 0, 0, 10), Child = new DockPanel { Children = { g, new Grid { Children = { hint, box }, Margin = new Thickness(0, 0, 14, 0) } } } });
        none.TextWrapping = TextWrapping.Wrap; none.TextAlignment = TextAlignment.Center; none.HorizontalAlignment = HorizontalAlignment.Center; none.MaxWidth = 280; none.IsHitTestVisible = false;
        view = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden }; Body.Children.Add(new Grid { Children = { view, none, falling } });
        var foot = UI.Text("Enter pastes plain  \u00B7  Right-click: paste as\u2026  \u00B7  Ctrl+P pins  \u00B7  Del deletes", 11, UI.Grey, FontWeights.Normal); foot.HorizontalAlignment = HorizontalAlignment.Center; foot.Margin = new Thickness(0, 10, 0, 0); Body.Children.Add(foot);
        Fill(); rows.Settle(); view.Height = Math.Max(92, Math.Min(430, rows.Height)); if (ClipHistory.Items.Count == 0) { foot.Visibility = Visibility.Collapsed; clear.Visibility = Visibility.Hidden; }   // stays this high while you search: the panel doesn't jump
        box.TextChanged += (s, e) => { hint.Visibility = box.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; at = null; Fill(); view.ScrollToTop(); };
        PreviewKeyDown += Keys; Loaded += (s, e) => { Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); box.Focus(); };
    }
    void Fill()
    {
        shown = ClipPins.Find(ClipHistory.Items, box.Text); rows.Fill(shown, k => Make((ClipHistory.Entry)k)); if (at == null || !shown.Contains(at)) at = box.Text.Length > 0 ? shown.FirstOrDefault() : null; Mark();
        string says = shown.Count > 0 ? "" : ClipHistory.Items.Count == 0 ? "Copy something and it shows up here. Only what you pin is saved, encrypted for your Windows account." : "Nothing like that"; if (says.Length > 0) none.Text = says; UI.Animate(none, OpacityProperty, says.Length > 0 ? 1 : 0, 160);
    }
    void Mark() { foreach (var g in glass) g.Value.Marked = g.Key == at; foreach (var t in tools) t.Value(t.Key == at); }

    void Keys(object s, KeyEventArgs e)
    {
        int i = at == null ? -1 : shown.IndexOf(at); bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if ((e.Key == Key.Down || e.Key == Key.Up) && shown.Count > 0)
        {
            i = e.Key == Key.Down ? Math.Min(shown.Count - 1, i + 1) : Math.Max(0, i - 1); at = shown[i]; Mark(); double top = rows.Top_(at), end = top + glass[at].DesiredSize.Height;
            if (top < view.VerticalOffset) view.ScrollToVerticalOffset(top); else if (end > view.VerticalOffset + view.ViewportHeight) view.ScrollToVerticalOffset(end - view.ViewportHeight);
        }
        else if (at == null || Hands.Has(e)) return; else if (e.Key == Key.Enter) Paste(at); else if (e.Key == Key.P && ctrl) Pin(at); else if (e.Key == Key.Delete && box.CaretIndex == box.Text.Length && box.SelectionLength == 0) Delete(at); else return; e.Handled = true;
    }

    FrameworkElement Make(ClipHistory.Entry e)
    {
        UIElement view = e.Text == null ? (UIElement)new Border { CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left, Height = 62, Width = Math.Min(230, 62.0 * e.Face.PixelWidth / Math.Max(1, e.Face.PixelHeight)), Background = Picture(e.Face) }
            : new TextBlock { Text = Line(e.Text), Foreground = UI.White, FontFamily = UI.Font, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 36, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var pin = UI.Glyph("\uE718", 12, UI.Accent); pin.Margin = new Thickness(0, 1, 9, 0); pin.Visibility = e.Pinned ? Visibility.Visible : Visibility.Collapsed; DockPanel.SetDock(pin, System.Windows.Controls.Dock.Left);
        TextBlock pg = null; var line = new StackPanel { Orientation = Orientation.Horizontal }; if (e.Text != null) line.Children.Add(Tool("\uE77F", "Paste plain", () => Paste(e), "Into the app you were in, without colours and fonts", out pg)); line.Children.Add(Tool(e.Pinned ? "\uE77A" : "\uE718", null, () => Pin(e), "Pin it, or let it go", out pg)); TextBlock x; line.Children.Add(Tool("\uE74D", null, () => Delete(e), "Delete", out x));
        var move = new TranslateTransform(12, 0); var bar = new Border { Child = line, CornerRadius = new CornerRadius(11), Background = Bar, BorderBrush = UI.B(0x3CFFFFFF), BorderThickness = new Thickness(1), Padding = new Thickness(3), Margin = new Thickness(0, 0, 6, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, IsHitTestVisible = false, RenderTransform = move };
        var row = new GlassRow(new Grid { MinHeight = 40, Children = { new DockPanel { Margin = new Thickness(13, 9, 13, 10), Children = { pin, view } }, bar } }, 13, true, () => { ClipHistory.Restore(e); Osd.Show("\uE8C8", "Copied", -1); Close(); }, null); bool open = false;
        Action<bool> show = marked => { bool on = marked || row.IsMouseOver; if (on == open) return; open = on; bar.IsHitTestVisible = on; UI.Animate(bar, OpacityProperty, on ? 1 : 0, on ? 130 : 160); if (!SystemParameters.ClientAreaAnimation) { move.X = 0; return; } move.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(on ? 0 : 12, TimeSpan.FromMilliseconds(on ? 320 : 160)) { EasingFunction = new System.Windows.Media.Animation.BackEase { Amplitude = on ? .8 : 0, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } }); };
        if (e.Text != null) row.MouseRightButtonUp += (s, a) => { a.Handled = true; Hold = true; var m = PasteAs.Menu(this, e.Text); m.Closed += (x1, x2) => { Hold = false; Dispatcher.BeginInvoke(new Action(() => { if (!IsLoaded) return; if (Ours(Native.GetForegroundWindow())) Activate(); else Leave(); }), DispatcherPriority.Background); }; m.Show(); };
        row.MouseEnter += (s, a) => show(at == e); row.MouseLeave += (s, a) => show(at == e); tools[e] = show; glass[e] = row;
        pins[e] = on => { pin.Visibility = on ? Visibility.Visible : Visibility.Collapsed; pg.Text = on ? "\uE77A" : "\uE718"; if (on) GlassRow.Land(pin, -26, -50); }; return row;
    }
    readonly Dictionary<object, Action<bool>> pins = new Dictionary<object, Action<bool>>();
    static readonly Brush Bar = UI.B(0xF02B2A33);
    static Brush Picture(BitmapSource p) { var b = new ImageBrush(p) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); b.Freeze(); return b; }
    static string Line(string s) { if (s.Length > 400) s = s.Substring(0, 400); return s.Trim().Replace("\r", "").Replace("\n", " \u23CE "); }
    static Border Tool(string glyph, string label, Action click, string tip, out TextBlock g)
    {
        g = UI.Glyph(glyph, 12, UI.White); var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6), Children = { g } }; if (label != null) { var t = UI.Text(label, 11.5, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(6, 0, 0, 1); line.Children.Add(t); } return UI.Clickable(line, 8, click, tip);
    }

    // ---- what a row can do ----
    void Paste(ClipHistory.Entry e)
    {
        if (e.Text == null) { ClipHistory.Restore(e); Osd.Show("\uE8C8", "Copied", -1); Close(); return; }   // a picture has no plain form
        Close(); MyKeys.PasteText(e.Text);
    }
    void Pin(ClipHistory.Entry e)
    {
        bool on = !e.Pinned; string no = ClipPins.Pin(e, on); if (no != null) { Osd.Show("\uE783", no, -1); return; } pins[e](on); rows.Lift(e); Fill(); if (on) Glide_(0);
    }
    void Glide_(double to) { if (view.VerticalOffset > to) view.ScrollToVerticalOffset(to); }
    void Delete(ClipHistory.Entry e)
    {
        int i = shown.IndexOf(e); if (i < 0) return; Shred(e); ClipHistory.Items.Remove(e); if (e.Pinned) ClipPins.Save(); Forget(e); bool next = at == e; Fill(); if (next && shown.Count > 0) { at = shown[Math.Min(i, shown.Count - 1)]; Mark(); }
    }
    void Clear()
    {
        var gone = ClipHistory.Items.Where(x => !x.Pinned).ToList(); foreach (var e in gone) { if (shown.Contains(e)) Shred(e); Forget(e); } ClipHistory.Items.RemoveAll(x => !x.Pinned); at = null; Fill();
        if (ClipHistory.Items.Count == 0) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 380 : 1) }; t.Tick += (s, a) => { t.Stop(); if (IsLoaded) Leave(); }; t.Start(); }
    }
    void Forget(ClipHistory.Entry e) { rows.Drop(e); tools.Remove(e); glass.Remove(e); pins.Remove(e); }
    void Shred(ClipHistory.Entry e)
    {
        GlassRow g; if (!SystemParameters.ClientAreaAnimation || !glass.TryGetValue(e, out g) || !g.IsVisible) return; double y = g.TranslatePoint(new Point(0, 0), falling).Y; if (y < -g.ActualHeight || y > view.ActualHeight) return;
        var s = new Shreds(g); Canvas.SetTop(s, y); falling.Children.Add(s); s.Fall(() => falling.Children.Remove(s));
    }
    internal void Search(string q) { box.Text = q; }
    internal void TryShred() { if (shown.Count > 0) Shred(shown[0]); }   // only the picture, nothing is deleted
    internal void Try(string q, int mark) { box.Text = q; rows.Settle(); if (mark >= 0) { at = shown[mark]; Mark(); } foreach (var g in glass.Values) foreach (var b in ((Grid)g.Children[2]).Children.OfType<Border>().ToList()) { b.BeginAnimation(OpacityProperty, null); b.Opacity = g == (at == null ? null : glass[at]) ? 1 : 0; ((TranslateTransform)b.RenderTransform).BeginAnimation(TranslateTransform.XProperty, null); ((TranslateTransform)b.RenderTransform).X = 0; } none.BeginAnimation(OpacityProperty, null); none.Opacity = shown.Count == 0 ? 1 : 0; }   // for the pictures
}

// A row that was deleted, as paper that goes through a shredder: one picture of it cut into strips, and each strip falls, turns and fades by itself.
class Shreds : FrameworkElement
{
    const double W = 17; class Strip { public double Y, VY, X, VX, A, VA, Wait, O = 1; public readonly TranslateTransform At = new TranslateTransform(); public readonly RotateTransform Turn = new RotateTransform(); public DrawingVisual See; }
    readonly List<Strip> strips = new List<Strip>(); readonly VisualCollection kids; readonly SpringRun run; Action done;
    public Shreds(FrameworkElement of) : this(Shot(of), of.ActualWidth, of.ActualHeight, Environment.TickCount) { }
    internal Shreds(ImageSource pic, double w, double h, int seed)
    {
        kids = new VisualCollection(this); IsHitTestVisible = false; Width = w; Height = h; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); var dice = new Random(seed); int n = (int)Math.Ceiling(w / W);
        for (int i = 0; i < n; i++)
        {
            var s = new Strip { See = new DrawingVisual(), Wait = .16 * i / n + dice.NextDouble() * .03, VY = -30 - dice.NextDouble() * 50, VX = (dice.NextDouble() - .5) * 60, VA = (dice.NextDouble() - .5) * 420 }; var cut = new RectangleGeometry(new Rect(i * W, 0, Math.Min(W - .6, w - i * W), h)); cut.Freeze();
            using (var d = s.See.RenderOpen()) { d.PushClip(cut); d.DrawImage(pic, new Rect(0, 0, w, h)); d.Pop(); } s.Turn.CenterX = i * W + W / 2; s.Turn.CenterY = h / 2; s.See.Transform = new TransformGroup { Children = { s.Turn, s.At } }; strips.Add(s); kids.Add(s.See);
        }
    }
    static ImageSource Shot(FrameworkElement e)
    {
        double k = VisualTreeHelper.GetDpi(e).DpiScaleX; var v = new DrawingVisual(); using (var d = v.RenderOpen()) d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));   // wherever it stands in the list now
        var b = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * k), (int)Math.Ceiling(e.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
    public void Fall(Action then) { done = then; run.Go(); }
    internal bool Step(double dt)
    {
        bool any = false; foreach (var s in strips)
        {
            if (s.Wait > 0) { s.Wait -= dt; any = true; continue; } if (s.O <= 0) continue; any = true; s.VY += 1500 * dt; s.VA += (s.A > 0 ? 1 : -1) * 120 * dt; s.Y += s.VY * dt; s.X += s.VX * dt; s.A += s.VA * dt; s.O = Math.Max(0, 1 - Math.Max(0, s.Y - 8) / 78);
            s.At.X = s.X; s.At.Y = s.Y; s.Turn.Angle = s.A; s.See.Opacity = s.O;
        }
        if (!any && done != null) { var d = done; done = null; d(); } return any;
    }
    protected override int VisualChildrenCount { get { return kids == null ? 0 : kids.Count; } } protected override Visual GetVisualChild(int i) { return kids[i]; }
}
