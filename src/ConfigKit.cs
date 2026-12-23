using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

// Colours of the settings window: light or dark with Windows, tinted by your accent colour. The brushes stay the same
// objects and only change colour, so an open window follows at once without being rebuilt.
static class Skin
{
    public static bool Dark; public static bool? Force;   // Force: only for the pictures --render makes
    public static readonly SolidColorBrush Back = N(), Card = N(), Text = N(), Soft = N(), Line = N(), Hover = N(), Pick = N(), OnPick = N(), Glow1 = N(), Track = N();
    static SolidColorBrush N() { return new SolidColorBrush(); }
    public static event Action Changed;


    public static void Refresh()
    {
        Dark = Force ?? DarkMode.On; var a = Theme.Accent;
        Set(Back, Dark ? 0xFF17171B : 0xFFF7F7F9); Set(Card, Dark ? 0x12FFFFFFL : 0xE6FFFFFF); Set(Text, Dark ? 0xFFF3F3F5 : 0xFF17171B); Set(Soft, Dark ? 0xFFA1A1AA : 0xFF62626B);
        Set(Line, Dark ? 0x17FFFFFF : 0x14000000); Set(Hover, Dark ? 0x14FFFFFF : 0x0D000000); Set(Track, Dark ? 0x40FFFFFF : 0x2E000000);
        var p = Readable(a, Dark); Pick.Color = p; OnPick.Color = Light(p) > 140 ? Color.FromRgb(17, 17, 17) : Colors.White;
        Glow1.Color = a; if (Changed != null) Changed();
    }
    static void Set(SolidColorBrush b, long c) { b.Color = Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    internal static double Light(Color c) { return .2126 * c.R + .7152 * c.G + .0722 * c.B; }
    // your colour, dimmed on a light window (yellow on white can't be read) and lifted on a dark one
    internal static Color Readable(Color a, bool dark, double limit = -1)
    {
        double l = Light(a);
        if (!dark) { double k = Math.Min(1, (limit < 0 ? 125 : limit) / Math.Max(1, l)); return Color.FromRgb((byte)(a.R * k), (byte)(a.G * k), (byte)(a.B * k)); }
        double least = limit < 0 ? 125 : limit, m = l < least ? (least - l) / (255 - l) : 0; return Color.FromRgb((byte)(a.R + (255 - a.R) * m), (byte)(a.G + (255 - a.G) * m), (byte)(a.B + (255 - a.B) * m));
    }
}

// Building blocks of the settings window.
static class Set
{
    public static TextBlock T(string s, double size, bool bold, Brush b)
    {
        var t = UI.Text(s, size, b ?? Skin.Text, bold ? FontWeights.SemiBold : FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; return t;
    }
    public static TextBlock Head(string s) { var t = T(s, 12.5, true, Skin.Soft); t.Margin = new Thickness(4, 14, 0, 8); t.Uid = "head"; return t; } internal static bool IsHead(UIElement e) { return e.Uid == "head"; }
    public static TextBlock Note(string s) { var t = T(s, 12, false, Skin.Soft); t.Margin = new Thickness(4, 0, 4, 12); t.LineHeight = 17; return t; }

    // One card; rows inside it are split by thin lines.
    public static StackPanel Card(StackPanel page)
    {
        var body = new StackPanel();
        page.Children.Add(new Border { Background = Skin.Card, BorderBrush = Skin.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(15), Margin = new Thickness(0, 0, 0, 12), Child = body });
        return body;
    }
    public static FrameworkElement Row(StackPanel card, string title, string says, UIElement right)
    {
        var d = new DockPanel { Margin = new Thickness(16, 13, 16, 13), LastChildFill = true };
        if (right != null) { Hands.Call(right, title); ((FrameworkElement)right).Margin = new Thickness(0); ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); }
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        t.Children.Add(T(title, 14, true, null)); if (says != null) { var s = T(says, 12, false, Skin.Soft); s.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(s); }
        d.Children.Add(t); return Add(card, d);
    }
    public static FrameworkElement Add(StackPanel card, FrameworkElement el)
    {
        if (card.Children.Count > 0) card.Children.Add(new Border { Height = 1, Background = Skin.Line, Margin = new Thickness(16, 0, 0, 0) });
        card.Children.Add(el); return el;
    }

    public static Tap Press(UIElement content, double radius, Action click, string tip)
    {
        var b = new Tap { Child = content, CornerRadius = new CornerRadius(radius), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = tip, BorderThickness = new Thickness(0) };
        Keys(b, radius, click);
        b.MouseEnter += (s, e) => { if (b.Background == Brushes.Transparent) b.Background = Skin.Hover; };
        b.MouseLeave += (s, e) => { if (b.Background == Skin.Hover) b.Background = Brushes.Transparent; };
        return b;
    }
    // click, or Tab to it and press Space or Enter
    static void Keys(Tap b, double radius, Action click, Func<bool> on = null)
    {
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
        b.Hands.Press = click; b.Hands.On = on; b.Hands.Give(b, radius, Skin.Pick);
    }
    public static Border Button(string text, Action click, bool main = false)
    {
        var t = T(text, 12.5, true, main ? Skin.OnPick : Skin.Text); t.TextWrapping = TextWrapping.NoWrap; t.Margin = new Thickness(14, 7, 14, 7);
        var b = Press(t, 10, click, null); b.Background = main ? Skin.Pick : Skin.Line; b.Margin = new Thickness(0, 0, 8, 0);
        return b;
    }
    public static Border DangerButton(string text, Action click) { var b = Button(text, click); b.Background = UI.B(0xFFD13438); ((TextBlock)b.Child).Foreground = Brushes.White; return b; }
    public static StackPanel Side(params UIElement[] e) { var s = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in e) s.Children.Add(x); if (e.Length > 0) ((FrameworkElement)e[e.Length - 1]).Margin = new Thickness(0); return s; }

    static Brush Knob(bool on) { return on && Skin.Light(Skin.Pick.Color) > 225 ? Skin.OnPick : Brushes.White; }   // white on a white accent can't be seen
    public static Border Switch(bool on, Action<bool> changed)
    {
        var knob = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Knob(on), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(on ? 21 : 3, 3, 0, 3) };
        var b = new Tap { Width = 44, Height = 26, CornerRadius = new CornerRadius(13), Background = on ? Skin.Pick : Skin.Track, Child = knob, Cursor = Cursors.Hand };
        bool state = on;
        Keys(b, 13, () =>
        {
            state = !state; b.Background = state ? Skin.Pick : Skin.Track; knob.Background = Knob(state);
            knob.BeginAnimation(FrameworkElement.MarginProperty, new ThicknessAnimation(new Thickness(state ? 21 : 3, 3, 0, 3), TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 220 : 0)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut }) });
            changed(state);
        }, () => state);
        return b;
    }
    public static FrameworkElement SwitchRow(StackPanel card, string title, string says, string key, bool on) { return Row(card, title, says, Switch(on, v => Settings.Set(key, v))); }

    // Joined buttons, one of them chosen.
    public static Border Choice(string[] names, int current, Action<int> pick)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }; var all = new List<Border>();
        Action<int> paint = n => { for (int k = 0; k < all.Count; k++) { all[k].Background = k == n ? Skin.Pick : Brushes.Transparent; ((TextBlock)all[k].Child).Foreground = k == n ? Skin.OnPick : Skin.Text; } };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i; var t = T(names[i], 12.5, true, null); t.TextWrapping = TextWrapping.NoWrap; t.Margin = new Thickness(12, 5, 12, 6);
            var b = Press(t, 8, () => { current = n; paint(n); pick(n); }, null); b.Hands.On = () => current == n; all.Add(b); row.Children.Add(b);
        }
        paint(current); return new Border { Background = Skin.Line, CornerRadius = new CornerRadius(10), Padding = new Thickness(2), Child = row, HorizontalAlignment = HorizontalAlignment.Left };
    }

    // A block of small tiles you tap on or off. What the one under the cursor does is said once, in the line below them.
    public class Chip { public string Glyph, Name, Says; public Func<string> Now; public bool On; public Action<bool> Set; }   // Now: a line that changes, instead of Says
    public static Chip Tap(string glyph, string name, string says, string key, bool on) { return new Chip { Glyph = glyph, Name = name, Says = says, On = on, Set = v => Settings.Set(key, v) }; }
    public static TextBlock Hint(string rest) { var t = T(rest, 12, false, Skin.Soft); t.Tag = rest; t.MinHeight = 34; t.Margin = new Thickness(18, 4, 18, 10); return t; }
    public static void Chips(StackPanel card, string lead, TextBlock hint, IEnumerable<Chip> chips)
    {
        var wrap = new WrapPanel(); var d = new DockPanel { Margin = new Thickness(16, card.Children.Count == 0 ? 14 : 4, 10, 4) };
        if (lead != null) { var l = T(lead, 13, true, null); l.Width = 50; l.VerticalAlignment = VerticalAlignment.Center; l.Margin = new Thickness(0, 0, 0, 6); DockPanel.SetDock(l, Dock.Left); d.Children.Add(l); }
        foreach (var one in chips)
        {
            var c = one; var g = UI.Glyph(c.Glyph, 16, null); g.HorizontalAlignment = HorizontalAlignment.Center; var t = T(c.Name, 10.5, false, null); t.TextWrapping = TextWrapping.NoWrap; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 5, 0, 0);
            Tap b = null; Action paint = () => { b.Background = c.On ? Skin.Pick : Skin.Line; g.Foreground = t.Foreground = c.On ? Skin.OnPick : Skin.Soft; System.Windows.Automation.AutomationProperties.SetName(b, c.Name); };
            Action say = () => hint.Text = c.Now != null ? c.Now() : c.Says;
            b = Press(new StackPanel { Children = { g, t }, VerticalAlignment = VerticalAlignment.Center }, 12, () => { c.On = !c.On; paint(); c.Set(c.On); say(); }, null);
            b.Hands.On = () => c.On; b.Width = 58; b.Height = 52; b.Margin = new Thickness(0, 0, 6, 6); b.MouseEnter += (s, e) => { say(); b.Opacity = .85; }; b.MouseLeave += (s, e) => { hint.Text = (string)hint.Tag; b.Opacity = 1; }; b.GotKeyboardFocus += (s, e) => say(); paint(); wrap.Children.Add(b);
        }
        d.Children.Add(wrap); card.Children.Add(d);
    }

    // A thin line with a round knob, and its value beside it. Drag, click, scroll or use the arrow keys; kept 0.3 s after the last move.
    public static UIElement Slide(double value, double min, double max, double step, Func<double, string> says, Action<double> live, Action<double> keep)
    {
        value = Math.Max(min, Math.Min(max, value)); const double W = 190; var c = new Canvas(); var g = new Tap { Width = W, Height = 26, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = c };
        var line = new Border { Width = W, Height = 4, CornerRadius = new CornerRadius(2), Background = Skin.Track }; Canvas.SetTop(line, 11);
        var fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Skin.Pick }; Canvas.SetTop(fill, 11);
        var knob = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White, BorderBrush = Skin.Pick, BorderThickness = new Thickness(4) }; Canvas.SetTop(knob, 4);
        c.Children.Add(line); c.Children.Add(fill); c.Children.Add(knob);
        var val = T(says(value), 12.5, true, Skin.Soft); val.Width = 62; val.TextAlignment = TextAlignment.Right; val.VerticalAlignment = VerticalAlignment.Center;
        Action place = () => { double f = (value - min) / (max - min); Canvas.SetLeft(knob, f * (W - 18)); fill.Width = 9 + f * (W - 18); val.Text = says(value); };
        var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; later.Tick += (s, e) => { later.Stop(); keep(value); };
        Action<double> to = v => { v = Math.Max(min, Math.Min(max, min + Math.Round((v - min) / step) * step)); if (Math.Abs(v - value) < 1e-9) return; value = Math.Round(v, 3); place(); if (live != null) live(value); later.Stop(); later.Start(); };
        Action<MouseEventArgs> from = e => to(min + (e.GetPosition(g).X - 9) / (W - 18) * (max - min));
        g.MouseLeftButtonDown += (s, e) => { g.Focus(); g.CaptureMouse(); from(e); e.Handled = true; };
        g.MouseMove += (s, e) => { if (g.IsMouseCaptured) from(e); };
        g.MouseLeftButtonUp += (s, e) => g.ReleaseMouseCapture();
        g.MouseWheel += (s, e) => { if (!g.IsKeyboardFocused) return; to(value + Math.Sign(e.Delta) * step); e.Handled = true; };   // only once clicked, so scrolling the page never changes a setting
        var h = g.Hands; h.Value = () => value; h.To = to; h.Min = min; h.Max = max; h.Step = step; h.Give(g, 9, Skin.Pick);
        place(); return Side(g, val);
    }
    public static FrameworkElement SlideRow(StackPanel card, string title, string says, string key, double value, double min, double max, double step, Func<double, string> text, Action after)
    {
        return Row(card, title, says, Slide(value, min, max, step, text, null, v => { Settings.Set(key, v); if (after != null) after(); }));
    }

    public static Grid Input(string hint, string text, double width)
    {
        var box = new TextBox { Text = text, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Skin.Text, CaretBrush = Skin.Text, SelectionBrush = Skin.Pick, FontFamily = UI.Font, FontSize = 13, Padding = new Thickness(9, 6, 9, 7), VerticalContentAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(box, hint);
        var h = T(hint, 13, false, Skin.Soft); h.TextWrapping = TextWrapping.NoWrap; h.Margin = new Thickness(12, 0, 0, 1); h.IsHitTestVisible = false; h.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        box.TextChanged += (s, e) => h.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var g = new Grid { Children = { new Border { Background = Skin.Line, CornerRadius = new CornerRadius(10) }, h, box }, Tag = box }; if (width > 0) g.Width = width; return g;
    }
    public static TextBox Box(Grid input) { return (TextBox)input.Tag; }

    // ---- picture cards: the chosen one has your colour around it and a tick ----
    public static Grid Gallery(StackPanel page, int columns, string[] names, Func<int, UIElement> picture, int current, Action<int> pick, double ratio = 9 / 16.0)
    {
        var grid = new Grid { Margin = new Thickness(-6, 0, -6, 8) }; for (int c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (int r = 0; r <= (names.Length - 1) / columns; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var frames = new List<Border>(); var ticks = new List<UIElement>(); var labels = new List<TextBlock>();
        Action<int> paint = n => { for (int i = 0; i < frames.Count; i++) { frames[i].BorderBrush = i == n ? Skin.Pick : Brushes.Transparent; ticks[i].Visibility = i == n ? Visibility.Visible : Visibility.Hidden; labels[i].Foreground = i == n ? Skin.Text : Skin.Soft; } };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i; var pic = new Border { CornerRadius = new CornerRadius(11), Background = Skin.Card, Child = picture(i) };
            pic.SizeChanged += (s, e) => pic.Clip = new RectangleGeometry(new Rect(0, 0, pic.ActualWidth, pic.ActualHeight), 11, 11);
            var mark = T("\uE73E", 10, true, Skin.OnPick); mark.FontFamily = UI.Icons; mark.HorizontalAlignment = HorizontalAlignment.Center;
            var tick = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Skin.Pick, Child = mark, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 7, 7, 0) }; ticks.Add(tick);
            var frame = new Border { BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(16), Padding = new Thickness(2.5), Child = new Framed { Ratio = ratio, Child = new Grid { Children = { pic, tick } } } }; frames.Add(frame);
            var lb = T(names[i], 12.5, true, null); lb.HorizontalAlignment = HorizontalAlignment.Center; lb.Margin = new Thickness(0, 5, 0, 8); labels.Add(lb);
            var cell = new Tap { Margin = new Thickness(6, 0, 6, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = new StackPanel { Children = { frame, lb } } };
            Keys(cell, 13, () => { current = n; paint(n); pick(n); }, () => current == n); System.Windows.Automation.AutomationProperties.SetName(cell, names[n]);
            var grow = new ScaleTransform(1, 1); frame.RenderTransform = grow; frame.RenderTransformOrigin = new Point(.5, .5);
            Action<double> size = k => { if (!Motions.Full) return; var a = new DoubleAnimation(k, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; grow.BeginAnimation(ScaleTransform.ScaleXProperty, a); grow.BeginAnimation(ScaleTransform.ScaleYProperty, a); };
            cell.MouseEnter += (s, e) => size(1.02); cell.MouseLeave += (s, e) => size(1);
            Grid.SetColumn(cell, i % columns); Grid.SetRow(cell, i / columns); grid.Children.Add(cell);
        }
        paint(current); page.Children.Add(grid); return grid;
    }
    static readonly string Thumbs = Path.Combine(Wallpaper.Root, "thumbs");
    public static UIElement Thumb(string name)
    {
        string f = Path.Combine(Thumbs, name + ".jpg"); if (!File.Exists(f)) return Off(name);
        return new Image { Source = Load(f, 360), Stretch = Stretch.UniformToFill };
    }
    public static UIElement Off(string text) { var g = UI.Glyph("\uE711", 18, Skin.Soft); return new Grid { Background = Skin.Line, Children = { g }, ToolTip = text }; }
    public static BitmapImage Load(string file, int width)
    {
        var img = new BitmapImage(); img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.DecodePixelWidth = width; img.UriSource = new Uri(file); img.EndInit(); img.Freeze(); return img;
    }
    // a small screen in dusk colours, for pictures drawn here
    public static Grid Screen(params UIElement[] on)
    {
        var g = new Grid { Background = Dusk }; foreach (var e in on) g.Children.Add(e); return g;
    }
    static readonly Brush Dusk = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(40, 42, 102), 0), new GradientStop(Color.FromRgb(150, 82, 142), .55), new GradientStop(Color.FromRgb(244, 164, 128), 1) }, 12);
}

// As wide as there is room, and that times Ratio high, whatever is inside.
class Framed : Decorator
{
    public double Ratio;
    protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? 200 : s.Width; var r = new Size(w, w * Ratio); Child.Measure(r); return r; }
    protected override Size ArrangeOverride(Size s) { Child.Arrange(new Rect(s)); return s; }
}

// A phone effect as a moving picture: still until the cursor is on it. The ones PhoneShow plays come from a sheet of 40 pictures, open only while it moves.
class FxPicture : FrameworkElement
{
    readonly string name; readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch(); readonly DispatcherTimer run = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    static readonly Brush Desk = new LinearGradientBrush(Color.FromRgb(11, 47, 99), Color.FromRgb(47, 127, 196), 45);
    const int Across = 5, Down = 8, Rate = 10; BitmapSource sheet, still;
    internal static string Sheet(string name) { return System.IO.Path.Combine(Wallpaper.Root, "thumbs", "fx-" + name.ToLowerInvariant() + ".jpg"); }
    static BitmapSource Open(string name) { try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(Sheet(name)); b.EndInit(); b.Freeze(); return b; } catch (Exception) { return null; } }
    static BitmapSource One(BitmapSource s, int n) { int w = s.PixelWidth / Across, h = s.PixelHeight / Down; return new CroppedBitmap(s, new Int32Rect(n % Across * w, n / Across * h, w, h)); }
    public FxPicture(string name)
    {
        this.name = name; ClipToBounds = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); bool played = PhoneShow.Names.Contains(name); run.Tick += (s, e) => InvalidateVisual();
        if (played) { var all = Open(name); if (all != null) { still = new WriteableBitmap(One(all, 17)); still.Freeze(); } }
        MouseEnter += (s, e) => { if (!SystemParameters.ClientAreaAnimation) return; if (played) sheet = Open(name); clock.Restart(); run.Start(); }; MouseLeave += (s, e) => { run.Stop(); clock.Reset(); sheet = null; InvalidateVisual(); }; Unloaded += (s, e) => { run.Stop(); sheet = null; };
    }
    protected override void OnRender(DrawingContext c)
    {
        double t = clock.ElapsedMilliseconds; c.DrawRectangle(Desk, null, new Rect(RenderSize)); var pic = sheet != null ? One(sheet, (int)(t * Rate / 1000) % (Across * Down)) : still;
        if (pic != null) c.DrawImage(pic, new Rect(RenderSize)); else PhoneFx.Draw(name, c, ActualWidth, ActualHeight, clock.IsRunning ? t % 3000 / 2600 : .42, t, null);
    }
}
