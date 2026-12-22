using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Smooth scrolling for every scrolling list in G-Notch. Windows' own way jumps a fixed step per wheel click; here the
// wheel only moves a goal, and the page glides to it. It gives a little at both ends. Nothing runs while nothing moves.
class Glide
{
    static readonly ConditionalWeakTable<ScrollViewer, Glide> all = new ConditionalWeakTable<ScrollViewer, Glide>();
    readonly ScrollViewer view; readonly TranslateTransform give = new TranslateTransform();
    double at, goal, pull; bool moving; TimeSpan last;
    Glide(ScrollViewer v)
    {
        view = v; if (v.Background == null) v.Background = Brushes.Transparent;   // the wheel must still land here while the page is out of reach of the cursor
        v.PreviewMouseLeftButtonDown += (s, e) => Stop(); v.Unloaded += (s, e) => Stop();
    }
    public static void Start()
    {
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler((s, e) =>
        {
            var v = (ScrollViewer)s; if (v.TemplatedParent is TextBoxBase || v.ScrollableHeight <= 0 || !SystemParameters.ClientAreaAnimation || Keyboard.Modifiers != ModifierKeys.None) return;
            all.GetValue(v, x => new Glide(x)).Wheel(e.Delta); e.Handled = true;
        }));
    }
    void Wheel(int delta)
    {
        if (!moving) { at = goal = view.VerticalOffset; pull = 0; last = TimeSpan.Zero; }
        int lines = SystemParameters.WheelScrollLines; double step = -delta / 120.0 * (lines < 0 ? view.ViewportHeight * .9 : lines * 36);
        double want = goal + step; goal = Math.Max(0, Math.Min(view.ScrollableHeight, want)); pull = Math.Max(-26, Math.Min(26, pull + (goal - want) * .16));
        if (moving) return; moving = true; CompositionTarget.Rendering += Frame;
    }
    void Frame(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return;   // WPF can raise this twice for one frame
        double dt = last == TimeSpan.Zero ? .008 : Math.Min(.05, (now - last).TotalSeconds); last = now;
        goal = Math.Min(goal, view.ScrollableHeight); at = Near(at, goal, dt, 11); pull = Near(pull, 0, dt, 9);
        view.ScrollToVerticalOffset(at);
        var c = view.Content as FrameworkElement; if (c != null) c.IsHitTestVisible = Math.Abs(goal - at) < 12;   // no buttons lighting up as they pass under the cursor
        var frame = c == null ? null : VisualTreeHelper.GetParent(c) as UIElement; if (frame != null) { give.Y = pull; if (frame.RenderTransform != give) frame.RenderTransform = give; }
        if (Math.Abs(goal - at) < .4 && Math.Abs(pull) < .3) { view.ScrollToVerticalOffset(goal); Stop(); }
    }
    void Stop()
    {
        if (!moving) return; moving = false; CompositionTarget.Rendering -= Frame; give.Y = pull = 0;
        var c = view.Content as UIElement; if (c != null) c.IsHitTestVisible = true;
    }
    // a step towards the goal that looks the same at 60 and at 144 frames a second
    internal static double Near(double x, double goal, double dt, double speed) { return goal + (x - goal) * Math.Exp(-speed * dt); }
}
