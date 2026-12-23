using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// Small code-built WPF helpers (no XAML: the built-in compiler can't compile it).
static class UI
{
    public static readonly SolidColorBrush Accent = new SolidColorBrush(Skin.Readable(Theme.Accent, true, 150));   // on dark glass: a black or navy one is lifted until it can be seen
    // behind marks in your exact colour: dark glass, or light glass when the colour itself is dark, each with an edge that stands out
    public static readonly SolidColorBrush Badge = new SolidColorBrush(), BadgeEdge = new SolidColorBrush(), Exact = new SolidColorBrush();
    public static readonly SolidColorBrush OnAccent = new SolidColorBrush(Ink(Skin.Readable(Theme.Accent, true, 150)));   // text on the accent: dark on a pale one
    static Color Ink(Color c) { return Skin.Light(c) > 140 ? Color.FromRgb(17, 17, 17) : Colors.White; }
    public static readonly SolidColorBrush AccentInk = new SolidColorBrush(Skin.Readable(Theme.Accent, false, 100));   // on a light surface: a white or yellow one is dimmed until it can be read
    public static readonly SolidColorBrush AccentSoft = new SolidColorBrush(Theme.Shade(Theme.Accent, 0, 0x55));
    public static readonly SolidColorBrush Glass = new SolidColorBrush(Theme.Shade(Theme.Accent, 0.6, 0x8C));      // dock: light tinted glass
    public static readonly SolidColorBrush Panel = new SolidColorBrush(Theme.Shade(Theme.Accent, -0.82, 0xEE));    // CC / widgets: dark tinted glass
    public static readonly Brush Black = B(0xFF0B0B0F), White = Brushes.White, Grey = B(0xFFA1A1AA), Tile = B(0x26FFFFFF), Hover = B(0x22FFFFFF);
    public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Display, Segoe UI");
    public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

    static UI()
    {
        Badges();
        Theme.Changed += Retint;
        Settings.Changed += Retint;
    }

    // Dock and panels follow the accent; a coloured notch surface (Rosé, Lavender, Peach, Sakura, Candy glass) tints them instead.
    static void Badges() { bool dark = Skin.Light(Theme.Accent) < 90; Exact.Color = Theme.Accent; Badge.Color = dark ? Color.FromArgb(0xF2, 0xF6, 0xF6, 0xF9) : Color.FromArgb(0xE6, 0x10, 0x10, 0x14); BadgeEdge.Color = dark ? Color.FromArgb(0x8C, 0x10, 0x10, 0x14) : Color.FromArgb(0x73, 0xFF, 0xFF, 0xFF); }
    internal static void Retint()
    {
        Badges(); Accent.Color = Skin.Readable(Theme.Accent, true, 150); OnAccent.Color = Ink(Accent.Color); AccentInk.Color = Skin.Readable(Theme.Accent, false, 100);
        AccentSoft.Color = Theme.Shade(Theme.Accent, 0, 0x55);
        int i = Notch.Surface();
        Color tint = Theme.Accent;
        if (i >= 6) { uint c = Notch.Fill(i); tint = Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        Glass.Color = Theme.Shade(tint, 0.6, 0x8C);
        Panel.Color = Theme.Shade(tint, -0.82, 0xEE);
    }

    public static SolidColorBrush B(uint argb)
    {
        var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)); b.Freeze(); return b;
    }

    public static TextBlock Text(string s, double size, Brush fg, FontWeight weight)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = fg, FontWeight = weight, FontFamily = Font, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    }

    public static TextBlock Glyph(string glyph, double size, Brush fg)
    {
        return new TextBlock { Text = glyph, FontSize = size, Foreground = fg, FontFamily = Icons, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    }

    // A clickable area with a soft hover highlight; a Border is lighter than restyling WPF's Button.
    public static Border Clickable(UIElement content, double radius, Action click, string tip)
    {
        var b = new Tap { Child = content, CornerRadius = new CornerRadius(radius), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = tip }; b.Hands.Press = click; b.Hands.Give(b, radius, Accent);
        Brush rest = Brushes.Transparent;
        b.MouseEnter += (s, e) => { rest = b.Background; if (rest == Brushes.Transparent) b.Background = Hover; };
        b.MouseLeave += (s, e) => { if (b.Background == Hover) b.Background = Brushes.Transparent; };
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
        return b;
    }

    public static System.Windows.Media.Imaging.BitmapSource ToSource(System.Drawing.Bitmap bmp)
    {
        using (var ms = new System.IO.MemoryStream())
        {
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); ms.Position = 0;
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit(); img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; img.StreamSource = ms; img.EndInit(); img.Freeze();
            return img;
        }
    }

    public static System.Drawing.Color Drawing(System.Windows.Media.Color c) { return System.Drawing.Color.FromArgb(c.R, c.G, c.B); }

    public static Border IconButton(string glyph, double size, Action click, string tip)
    {
        var g = Glyph(glyph, size, White);
        return Clickable(new Grid { Width = size * 2, Height = size * 2, Children = { g } }, size, click, tip);
    }

    public static void Animate(FrameworkElement el, DependencyProperty p, double to, int ms)
    {
        if (!SystemParameters.ClientAreaAnimation) ms = 0;   // Windows "Animation effects" off
        el.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    // Germu's Island G (black pill, white G, accent dot) in "Prism" glass: rainbow light slowly turning inside the pill.
    // Drawn in the logo's own 88x40 units (same shape as Theme.DrawIcon), scaled to the given width.
    public static FrameworkElement PrismLogo(double width)
    {
        var pill = new Border { Width = 88, Height = 40, CornerRadius = new CornerRadius(20), Background = B(0xFF0C0C14) };
        var light = new Canvas { Width = 88, Height = 40 };
        var spin = new RotateTransform(0, 44, 20);
        var lights = new Canvas { Width = 88, Height = 40, RenderTransform = spin };   // soft edges come from the gradients: a live blur effect cost ~20% of a core
        uint[] cols = { 0x885EE7FF, 0x88FF6EC7, 0x88FFB86B };
        for (int i = 0; i < 3; i++)
        {
            double a = i * Math.PI * 2 / 3;
            var c = Color.FromArgb((byte)(cols[i] >> 24), (byte)(cols[i] >> 16), (byte)(cols[i] >> 8), (byte)cols[i]);
            var glow = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)); glow.Freeze();
            var e = new System.Windows.Shapes.Ellipse { Width = 64, Height = 38, Fill = glow };
            Canvas.SetLeft(e, 44 + Math.Cos(a) * 30 - 32); Canvas.SetTop(e, 20 + Math.Sin(a) * 18 - 19);
            lights.Children.Add(e);
        }
        light.Children.Add(lights);
        var anim = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(10)) { RepeatBehavior = RepeatBehavior.Forever };
        // shortcut: each frame redraws the notch's whole transparent window, so the light turns at 8 fps (4.5 degrees a step, soft enough to look smooth); a separate small window for the logo would allow more
        Timeline.SetDesiredFrameRate(anim, 8);
        // only turns while on screen: a forever animation would otherwise keep WPF redrawing when hidden
        pill.IsVisibleChanged += (s, e) => spin.BeginAnimation(RotateTransform.AngleProperty, pill.IsVisible ? anim : null);
        var g = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M38.72 11 A14 14 0 1 0 40.12 27 L40 26 L32 26"),   // the logo's G, moved by (-4,-28) into the pill
            Stroke = Brushes.White, StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
        };
        var dot = new System.Windows.Shapes.Ellipse { Width = 12, Height = 12, Fill = Accent };
        Canvas.SetLeft(dot, 58); Canvas.SetTop(dot, 14);
        var rim = new Border { CornerRadius = new CornerRadius(20), BorderBrush = B(0x2EFFFFFF), BorderThickness = new Thickness(1) };
        var inner = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, 88, 40), 20, 20) };   // rounded clip: the blurred light stays inside the pill
        inner.Children.Add(light);
        var marks = new Canvas(); marks.Children.Add(g); marks.Children.Add(dot); inner.Children.Add(marks); inner.Children.Add(rim);
        pill.Child = inner;
        return new Viewbox { Width = width, Child = pill, VerticalAlignment = VerticalAlignment.Center };
    }

    // Transparent, borderless, topmost tool window: the shared base for notch, dock and panels.
    public static void Overlay(Window w, bool noActivate)
    {
        w.WindowStyle = WindowStyle.None; w.AllowsTransparency = true; w.Background = Brushes.Transparent;
        w.Topmost = true; w.ShowInTaskbar = false; w.ResizeMode = ResizeMode.NoResize; w.ShowActivated = !noActivate;
        w.SourceInitialized += (s, e) => Native.MakeToolWindow(new System.Windows.Interop.WindowInteropHelper(w).Handle, noActivate);
    }
}

// Mac-style thick slider: a rounded bar that fills with white, icon at the left. Value 0..1.
class BarSlider : Grid
{
    readonly Border fill = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(16), HorizontalAlignment = HorizontalAlignment.Left };
    readonly TextBlock icon;
    double value;
    public event Action<double> Changed;
    public Action IconClick;
    readonly Hands hands = new Hands();
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new HandsPeer(this, hands); }

    public BarSlider(string glyph)
    {
        Height = 34;
        Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(17) });
        Children.Add(fill);
        icon = UI.Glyph(glyph, 15, UI.B(0xFF3A3A40));
        icon.HorizontalAlignment = HorizontalAlignment.Left; icon.Margin = new Thickness(11, 0, 0, 0);
        Children.Add(icon);
        Background = Brushes.Transparent; Cursor = Cursors.Hand;
        hands.Value = () => value; hands.To = v => { Value = v; if (Changed != null) Changed(value); }; hands.Give(this, 17, UI.Accent);
        System.Windows.Automation.AutomationProperties.SetName(this, glyph == "\uE706" ? "Brightness" : glyph == "\uE790" ? "Transparency" : "Volume");
        SizeChanged += (s, e) => Layout();
        MouseLeftButtonDown += (s, e) =>
        {
            if (e.GetPosition(this).X < 34 && IconClick != null) { IconClick(); return; }
            CaptureMouse(); FromMouse(e);
        };
        MouseMove += (s, e) => { if (IsMouseCaptured) FromMouse(e); };
        MouseLeftButtonUp += (s, e) => ReleaseMouseCapture();
        MouseWheel += (s, e) => { Value = value + e.Delta / 120.0 * 0.05; if (Changed != null) Changed(value); e.Handled = true; };   // scroll: 5% a notch
    }

    public string Icon { set { icon.Text = value; } }
    public double Value { get { return value; } set { this.value = Math.Max(0, Math.Min(1, value)); Layout(); } }

    void Layout() { fill.Width = Math.Max(34, 34 + (ActualWidth - 34) * value); }
    void FromMouse(MouseEventArgs e)
    {
        Value = (e.GetPosition(this).X - 17) / Math.Max(1, ActualWidth - 34);
        if (Changed != null) Changed(value);
    }
}

// Every colour in one circle: hue around it, white in the middle. Moving over it tries the colour under the cursor (Trying);
// a click or the end of a drag keeps it (Picked), leaving the circle goes back to the kept one (Left). Scroll walks around the hues.
class ColourWheel : Grid
{
    const int D = 190, Px = 380;
    static ImageSource disc;
    readonly System.Windows.Shapes.Ellipse knob = new System.Windows.Shapes.Ellipse { Width = 20, Height = 20, Stroke = Brushes.White, StrokeThickness = 3, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.7 } };
    double hue, sat, bright = 1, keptHue, keptSat; bool trying;
    public event Action<Color> Trying, Picked; public event Action Left;

    public ColourWheel()
    {
        Width = Height = D; Cursor = Cursors.Cross; Background = Brushes.Transparent; Focusable = false;
        Children.Add(new Image { Source = disc ?? (disc = Disc()), Width = D, Height = D }); Children.Add(knob);
        MouseLeftButtonDown += (s, e) => { if (Inside(e.GetPosition(this))) { CaptureMouse(); From(e.GetPosition(this)); } };
        MouseMove += (s, e) => { var p = e.GetPosition(this); if (IsMouseCaptured || Inside(p)) From(p); else Leave(); };
        MouseLeftButtonUp += (s, e) => { if (!IsMouseCaptured) return; Keep(); ReleaseMouseCapture(); };
        MouseLeave += (s, e) => { if (!IsMouseCaptured) Leave(); };
        LostMouseCapture += (s, e) => { if (!IsMouseOver) Leave(); };
        Unloaded += (s, e) => Leave();   // the window closed under the cursor
        MouseWheel += (s, e) => { hue = (hue + e.Delta / 120.0 * 5 + 360) % 360; if (sat < 0.15) sat = 0.8; Tell(); Keep(); e.Handled = true; };
        Place();
    }

    public double Bright { get { return bright; } set { bright = Math.Max(0.1, Math.Min(1, value)); Tell(); } }   // the slider keeps it when it comes to rest
    static bool Inside(Point p) { double x = p.X - D / 2.0, y = p.Y - D / 2.0; return x * x + y * y <= D * D / 4.0; }
    public void Keep() { trying = false; keptHue = hue; keptSat = sat; if (Picked != null) Picked(Colour); }
    void Leave() { if (!trying) return; trying = false; hue = keptHue; sat = keptSat; Place(); if (Left != null) Left(); }
    public Color Colour
    {
        get { var c = Theme.FromHsv(hue, sat, bright); return Color.FromRgb(c.R, c.G, c.B); }
        set { double h, s, v; Theme.ToHsv(UI.Drawing(value), out h, out s, out v); hue = keptHue = h; sat = keptSat = s; trying = false; bright = Math.Max(0.1, v); Place(); }
    }

    // where a point of the wheel (from its centre, radius 1) sits: hue in degrees and saturation
    internal static void At(double x, double y, out double hue, out double sat) { hue = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360; sat = Math.Min(1, Math.Sqrt(x * x + y * y)); }
    void From(Point p) { At((p.X - D / 2.0) / (D / 2.0 - 4), (p.Y - D / 2.0) / (D / 2.0 - 4), out hue, out sat); if (sat < 0.05) sat = 0; Tell(); }
    void Tell() { trying = true; Place(); if (Trying != null) Trying(Colour); }
    void Place()
    {
        double a = hue * Math.PI / 180, r = sat * (D / 2.0 - 4);
        knob.Margin = new Thickness(D / 2.0 + Math.Cos(a) * r - 10, D / 2.0 + Math.Sin(a) * r - 10, 0, 0);
        knob.Fill = new SolidColorBrush(Colour);
    }

    static ImageSource Disc()
    {
        var px = new byte[Px * Px * 4]; double c = Px / 2.0, R = c - 2;
        for (int y = 0; y < Px; y++) for (int x = 0; x < Px; x++)
        {
            double dx = x + 0.5 - c, dy = y + 0.5 - c, r = Math.Sqrt(dx * dx + dy * dy), a = Math.Max(0, Math.Min(1, R - r)); if (a == 0) continue;
            double h, s; At(dx / (R - 6), dy / (R - 6), out h, out s);
            var k = Theme.FromHsv(h, s, 1); int i = (y * Px + x) * 4;
            px[i] = (byte)(k.B * a); px[i + 1] = (byte)(k.G * a); px[i + 2] = (byte)(k.R * a); px[i + 3] = (byte)(255 * a);
        }
        var b = System.Windows.Media.Imaging.BitmapSource.Create(Px, Px, 192, 192, PixelFormats.Pbgra32, null, px, Px * 4); b.Freeze(); return b;
    }
}
