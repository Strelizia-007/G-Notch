using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// "Edit desktop layout": a see-through layer over the whole screen with a frame on each desktop piece (clock,
// music template, lyrics). Drag a frame to move it, drag its corner dot to resize; each change is saved and the
// wallpaper follows at once. Done (or Esc) closes it. Opened from the config's Wallpaper page and the tray menu.
class LayoutEditor : Window
{
    static LayoutEditor open;
    public static bool IsOpen { get { return open != null; } }
    public static void Toggle() { if (open != null) open.Close(); else { open = new LayoutEditor(); open.Closed += (s, e) => { open = null; DeskLayout.Write(); }; open.Show(); open.Activate(); DeskLayout.Write(); } }   // the page follows the mouse closely while this is open

    readonly Canvas canvas = new Canvas();
    readonly double k = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth;   // pixels per DIP
    readonly double W = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width, H = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height;
    static readonly Dictionary<string, string> Label = new Dictionary<string, string> { { "clock", "Clock and date" }, { "music", "Music template" }, { "lyric", "Word-by-word lyrics" },
        { "st.clock", "Clock and date" }, { "st.words", "Words" }, { "st.list", "Played recently" }, { "st.cover", "Covers" }, { "st.bar", "Player" } };

    public LayoutEditor()
    {
        UI.Overlay(this, false);   // takes focus, so Esc closes it
        Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = SystemParameters.PrimaryScreenHeight;
        Background = UI.B(0x40000000);
        Topmost = true; ShowActivated = true; Focusable = true;
        var root = new Grid { Height = SystemParameters.PrimaryScreenHeight }; root.Children.Add(canvas);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 70, 0, 0) };
        var card = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 10, 10, 10), Child = bar, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 90) };
        var hint = UI.Text("Drag a frame to move it, its corner to resize. Ctrl + scroll works on the desktop too.", 13, UI.White, FontWeights.Normal);
        hint.VerticalAlignment = VerticalAlignment.Center; hint.Margin = new Thickness(0, 0, 14, 0);
        bar.Children.Add(hint);
        bar.Children.Add(Kit.Pill("Reset", () => { DeskLayout.Reset(); Build(); }));
        bar.Children.Add(Kit.Pill("Done", Close));
        bar.Margin = new Thickness(0);
        root.Children.Add(card);
        Content = root;

        KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        Closed += (s, e) => open = null;
        Build();
    }

    void Build()
    {
        canvas.Children.Clear();
        foreach (var p in DeskLayout.Pieces.Reverse()) if (DeskLayout.Used(p)) canvas.Children.Add(Frame(p));
    }

    UIElement Frame(string piece)
    {
        var r = DeskLayout.Box(piece, W, H);
        var g = new Grid { Width = r.Width / k, Height = r.Height / k, Cursor = Cursors.SizeAll };
        g.Children.Add(new Rectangle { Stroke = UI.Accent, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 5, 3 }, RadiusX = 14, RadiusY = 14, Fill = UI.B(0x22FFFFFF) });
        var tag = new Border { Background = UI.Accent, CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 2, 8, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, -12, 0, 0), Child = UI.Text(Label[piece], 12, Brushes.White, FontWeights.SemiBold) };
        g.Children.Add(tag);
        var handle = new Thumb { Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -11, -11), Cursor = Cursors.SizeNWSE };
        var dot = new FrameworkElementFactory(typeof(Ellipse));   // set up before it goes in the template: it is sealed once used
        dot.SetValue(Shape.FillProperty, Brushes.White);
        dot.SetValue(Shape.StrokeProperty, UI.Accent);
        dot.SetValue(Shape.StrokeThicknessProperty, 3.0);
        handle.Template = new ControlTemplate(typeof(Thumb)) { VisualTree = dot };
        g.Children.Add(handle);
        Canvas.SetLeft(g, r.X / k); Canvas.SetTop(g, r.Y / k);

        // move: the whole frame
        Point grab = new Point(); bool moving = false; double x0 = 0, y0 = 0, s0 = 1;
        g.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource is Ellipse) return; grab = e.GetPosition(canvas); x0 = DeskLayout.X(piece); y0 = DeskLayout.Y(piece); moving = true; g.CaptureMouse(); e.Handled = true; };
        g.MouseMove += (s, e) =>
        {
            if (!moving) return;
            var now = e.GetPosition(canvas);
            Canvas.SetLeft(g, r.X / k + now.X - grab.X); Canvas.SetTop(g, r.Y / k + now.Y - grab.Y);
            DeskLayout.Preview(piece, x0 + (now.X - grab.X) * k / W, y0 + (now.Y - grab.Y) * k / H, DeskLayout.S(piece));   // the desktop follows as you drag
        };
        g.MouseLeftButtonUp += (s, e) =>
        {
            if (!moving) return;
            moving = false; g.ReleaseMouseCapture();
            var now = e.GetPosition(canvas);
            double dx = (now.X - grab.X) * k, dy = (now.Y - grab.Y) * k;
            DeskLayout.Preview(piece, x0 + dx / W, y0 + dy / H, DeskLayout.S(piece)); DeskLayout.Commit(piece);
            Build();
        };

        // resize: the corner dot scales the piece, keeping its shape
        double w0 = 0;
        handle.DragStarted += (s, e) => { w0 = g.Width; s0 = DeskLayout.S(piece); };
        handle.DragDelta += (s, e) =>
        {
            double f = Math.Max(0.3, (g.Width + e.HorizontalChange) / Math.Max(1, g.Width));
            g.Width *= f; g.Height *= f;
            DeskLayout.Preview(piece, DeskLayout.X(piece), DeskLayout.Y(piece), s0 * g.Width / Math.Max(1, w0));
        };
        handle.DragCompleted += (s, e) =>
        {
            double f = g.Width / Math.Max(1, w0);
            // the clock and lyrics grow around their centre line; the music box grows from its top-left corner
            DeskLayout.Preview(piece, DeskLayout.X(piece), DeskLayout.Y(piece), s0 * f); DeskLayout.Commit(piece);
            Build();
        };
        return g;
    }
}
