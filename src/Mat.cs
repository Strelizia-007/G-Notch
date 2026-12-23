using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

// What the physical things in the panels are made of: paper with a grain, soft shadows drawn once, and thin solids that can really turn over.
static class Mat
{
    public static readonly Color Ink = Color.FromRgb(0x24, 0x25, 0x2B), InkSoft = Color.FromRgb(0x77, 0x76, 0x7C), Light = Color.FromRgb(0xFC, 0xFB, 0xF7), Dim = Color.FromRgb(0xE9, 0xE6, 0xDD);
    public static T F<T>(T f) where T : Freezable { f.Freeze(); return f; }
    public static double In(double x) { return Math.Max(0, Math.Min(1, x)); }
    public static double Ease(double a, double b, double t) { t = In((t - a) / (b - a)); return t * t * (3 - 2 * t); }
    public static Color Mix(Color a, Color b, double t) { return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    public static Color A(Color c, double a) { return Color.FromArgb((byte)(255 * In(a)), c.R, c.G, c.B); }
    public static Brush S(Color c) { return F(new SolidColorBrush(c)); }
    public static Brush Down(Color a, Color b, double angle = 90) { return F(new LinearGradientBrush(a, b, angle)); }
    public static Brush Ball(Color a, Color b) { return F(new RadialGradientBrush(a, b)); }
    // a colour that stays a colour: your accent, or a warm red where the accent is white, grey or black
    public static Color Hue { get { var a = Theme.Accent; double h, s, v; Theme.ToHsv(System.Drawing.Color.FromArgb(a.R, a.G, a.B), out h, out s, out v); if (s < .22 || v < .25) return Color.FromRgb(0xE2, 0x55, 0x4B); var c = Theme.FromHsv(h, Math.Max(.5, s), Math.Max(.55, Math.Min(.88, v))); return Color.FromRgb(c.R, c.G, c.B); } }

    static ImageBrush grain;
    // fibres and specks, the same small tile everywhere
    public static Brush Grain
    {
        get
        {
            if (grain != null) return grain; const int n = 128; var px = new byte[n * n * 4]; var r = new Random(5); Action<int, int, int> put = (x, y, a) => { int i = ((y + n) % n * n + (x + n) % n) * 4; if (px[i + 3] < a) px[i + 3] = (byte)a; };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) put(x, y, r.Next(11));
            for (int k = 0; k < 60; k++) { double x = r.Next(n), y = r.Next(n), a = r.NextDouble() * 6.3; int len = 4 + r.Next(9), dark = 5 + r.Next(9); for (int i = 0; i < len; i++) { put((int)x, (int)y, dark); x += Math.Cos(a); y += Math.Sin(a); a += (r.NextDouble() - .5) * .5; } }
            grain = F(new ImageBrush(F(BitmapSource.Create(n, n, 120, 120, PixelFormats.Bgra32, null, px, n * 4))) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, n * .8, n * .8), Opacity = .8 }); return grain;
        }
    }
    // a sheet of it; the light falls from above
    public static Border Paper(double radius, UIElement on, double shade = 0)
    {
        var g = new Grid(); g.Children.Add(new Border { CornerRadius = new CornerRadius(radius), Background = Down(Mix(Light, Colors.Black, shade), Mix(Dim, Colors.Black, shade), 80) }); g.Children.Add(new Border { CornerRadius = new CornerRadius(radius), Background = Grain }); if (on != null) g.Children.Add(on);
        g.Children.Add(new Border { CornerRadius = new CornerRadius(radius), BorderThickness = new Thickness(1), BorderBrush = Down(Color.FromArgb(0xFF, 255, 255, 255), Color.FromArgb(0x38, 0x50, 0x48, 0x38)), IsHitTestVisible = false }); return new Border { Child = g };
    }
    static readonly Dictionary<string, BitmapSource> shadows = new Dictionary<string, BitmapSource>();
    // blurred once, then only a picture. It is 2 * soft larger on every side
    public static Image Shadow(double w, double h, double radius, double soft, double dark)
    {
        string key = (int)w + "|" + (int)h + "|" + radius + "|" + soft; BitmapSource b; double m = 2 * soft;
        if (!shadows.TryGetValue(key, out b))
        {
            var e = new Border { Width = w, Height = h, Margin = new Thickness(m), CornerRadius = new CornerRadius(radius), Background = Brushes.Black, Effect = new BlurEffect { Radius = soft * 2, RenderingBias = RenderingBias.Quality } }; if (shadows.Count > 24) shadows.Clear(); shadows[key] = b = Picture(e, w + 2 * m, h + 2 * m, 1);
        }
        return new Image { Source = b, Width = w + 2 * m, Height = h + 2 * m, Margin = new Thickness(-m), Opacity = dark, Stretch = Stretch.Fill, IsHitTestVisible = false };
    }
    // something that is not on screen, as a picture
    public static BitmapSource Picture(FrameworkElement e, double w, double h, double k)
    {
        e.Measure(new Size(w, h)); e.Arrange(new Rect(0, 0, w, h)); e.UpdateLayout(); var r = new RenderTargetBitmap((int)Math.Ceiling(w * k), (int)Math.Ceiling(h * k), 96 * k, 96 * k, PixelFormats.Pbgra32); r.Render(e); r.Freeze(); return r;
    }
    public static TextBlock Words(string s, double size, Color c, FontWeight weight) { return new TextBlock { Text = s, FontSize = size, Foreground = S(c), FontWeight = weight, FontFamily = UI.Font, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }

    // comes up from below with a little spring
    public static void Pop(FrameworkElement e, int wait)
    {
        var t = new TranslateTransform(0, 9); e.RenderTransform = t; e.Opacity = 0; var at = TimeSpan.FromMilliseconds(wait); t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(320)) { BeginTime = at, EasingFunction = new BackEase { Amplitude = .7, EasingMode = EasingMode.EaseOut } }); e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)) { BeginTime = at });
    }

    // ---- solids ----
    // the outline of a rounded card round its middle, y up
    static List<Point> Outline(double w, double h, double r)
    {
        var l = new List<Point>(); for (int q = 0; q < 4; q++) { double cx = (q == 0 || q == 3 ? 1 : -1) * (w / 2 - r), cy = (q < 2 ? 1 : -1) * (h / 2 - r); for (int i = 0; i <= 8; i++) { double a = (q + i / 8.0) * Math.PI / 2; l.Add(new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a))); } } return l;
    }
    public static MeshGeometry3D Face(double w, double h, double r, double z, bool back)
    {
        var m = new MeshGeometry3D(); var o = Outline(w, h, r); var n = new Vector3D(0, 0, back ? -1 : 1); m.Positions.Add(new Point3D(0, 0, z)); m.Normals.Add(n); m.TextureCoordinates.Add(new Point(.5, .5));
        foreach (var p in o) { m.Positions.Add(new Point3D(p.X, p.Y, z)); m.Normals.Add(n); double u = p.X / w + .5; m.TextureCoordinates.Add(new Point(back ? 1 - u : u, .5 - p.Y / h)); }
        for (int i = 0; i < o.Count; i++) { int a = i + 1, b = (i + 1) % o.Count + 1; m.TriangleIndices.Add(0); m.TriangleIndices.Add(back ? b : a); m.TriangleIndices.Add(back ? a : b); } return F(m);
    }
    public static MeshGeometry3D Side(double w, double h, double r, double thick)
    {
        var m = new MeshGeometry3D(); var o = Outline(w, h, r); int n = o.Count;
        for (int i = 0; i < n; i++) { double a = (i / 9 + i % 9 / 8.0) * Math.PI / 2; foreach (double z in new[] { thick / 2, -thick / 2 }) { m.Positions.Add(new Point3D(o[i].X, o[i].Y, z)); m.Normals.Add(new Vector3D(Math.Cos(a), Math.Sin(a), 0)); } }
        for (int i = 0; i < n; i++) { int a = i * 2, b = (i + 1) % n * 2; foreach (int k in new[] { a, a + 1, b, b, a + 1, b + 1 }) m.TriangleIndices.Add(k); } return F(m);
    }
}

// A card with a thickness, turned over in space: its edge comes past you, it lifts towards you on the way, and light runs over the face that shows.
class CardSolid : Grid
{
    const double Room = 70, Far = 1000; readonly Viewport3D view = new Viewport3D { IsHitTestVisible = false }; readonly AxisAngleRotation3D turn = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0), lean = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 0); readonly TranslateTransform3D at = new TranslateTransform3D(); readonly TranslateTransform[] light = { new TranslateTransform(), new TranslateTransform() };
    public CardSolid(double w, double h, double r, double thick, ImageSource front, ImageSource back)
    {
        Width = w + 2 * Room; Height = h + 2 * Room; Margin = new Thickness(-Room); IsHitTestVisible = false; Children.Add(view); view.Camera = new PerspectiveCamera(new Point3D(0, 0, Far), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 2 * Math.Atan((w / 2 + Room) / Far) * 180 / Math.PI);
        var g = new Model3DGroup(); g.Children.Add(new AmbientLight(Color.FromRgb(0x86, 0x86, 0x8A))); g.Children.Add(new DirectionalLight(Color.FromRgb(0x79, 0x79, 0x75), new Vector3D(0, 0, -1)));
        var card = new Model3DGroup(); card.Children.Add(new GeometryModel3D(Mat.Side(w, h, r, thick), new DiffuseMaterial(Mat.S(Color.FromRgb(0xE4, 0xDF, 0xD2)))));
        for (int i = 0; i < 2; i++)
        {
            var white = Color.FromArgb(0, 255, 255, 255); var band = new LinearGradientBrush(new GradientStopCollection { new GradientStop(white, 0), new GradientStop(Color.FromArgb(0xB0, 255, 255, 255), .5), new GradientStop(white, 1) }, new Point(-.35, 0), new Point(.15, .12)) { RelativeTransform = light[i] };
            card.Children.Add(new GeometryModel3D(Mat.Face(w, h, r, (i == 0 ? 1 : -1) * thick / 2, i == 1), new MaterialGroup { Children = { new DiffuseMaterial(Mat.F(new ImageBrush(i == 0 ? front : back) { ViewportUnits = BrushMappingMode.RelativeToBoundingBox })), new DiffuseMaterial(band) } }));
        }
        card.Transform = new Transform3DGroup { Children = { new RotateTransform3D(turn), new RotateTransform3D(lean), at } }; g.Children.Add(card); view.Children.Add(new ModelVisual3D { Content = g }); this.thick = thick; Pose(0);
    }
    readonly double thick;
    // 0: the front, 1: the back; a spring may go a little past either
    public void Pose(double f) { double up = Math.Sin(Math.PI * Mat.In(f)); turn.Angle = f * 180; lean.Angle = 9 * up; at.OffsetZ = 95 * up - thick / 2; light[0].X = -.2 + f * 2.9; light[1].X = -.6 + (f - .5) * 3.6; }
}
