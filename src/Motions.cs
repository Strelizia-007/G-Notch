using System;
using System.Windows;
using System.Windows.Media.Animation;

// How things move, for the whole app. Full: springs with weight. Calm: the same things without overshoot or wobble, and where something would fly or hop, a short plain fade.
// Windows' own "Animation effects" switched off is stronger than both: then everything is simply there.
static class Motions
{
    public static bool Calm { get; private set; }   // kept, not looked up: springs ask for it hundreds of times a second
    static Motions() { Calm = Settings.Bool("motion.calm", false); Settings.Changed += () => Calm = Settings.Bool("motion.calm", false); }
    public static bool Any { get { return SystemParameters.ClientAreaAnimation; } }
    public static bool Full { get { return Any && !Calm; } }   // may it fly, hop and overshoot?
    // a spring's brake; in Calm at least so strong that it can't swing past its goal
    public static double Brake(double stiff, double brake) { return Calm ? Math.Max(brake, 2 * Math.Sqrt(stiff)) : brake; }
    static readonly IEasingFunction plain = Plain(); static IEasingFunction Plain() { var e = new CubicEase { EasingMode = EasingMode.EaseOut }; e.Freeze(); return e; }
    public static IEasingFunction Ease(IEasingFunction lively) { return Calm ? plain : lively; }
    // Calm's way in and out, for what springs in Full. Does nothing otherwise
    public static void FadeIn(UIElement e, int ms = 160) { if (!Calm || !Any) return; e.Opacity = 1; e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { FillBehavior = FillBehavior.Stop }); }
    public static void FadeOut(UIElement e, Action then) { if (!Calm || !Any) { then(); return; } var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(130)); a.Completed += (s, x) => then(); e.BeginAnimation(UIElement.OpacityProperty, a); }

    // for the settings page: a tile that goes over to the other side the way everything will move
    internal static FrameworkElement Sample(out Action<bool> show)
    {
        var tile = new System.Windows.Controls.Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(6), Background = Skin.Pick, HorizontalAlignment = HorizontalAlignment.Left }; var at = new System.Windows.Media.TranslateTransform(4, 0); tile.RenderTransform = at; bool right = false;
        var x = new KeyCaps.Spring(4, 260, 18); var run = new SpringRun(dt => { for (double left = dt; left > 0; left -= .004) x.Step(Math.Min(.004, left)); bool rests = x.Rests; if (rests) x.Land(); at.X = x.Is; return !rests; });
        show = calm => { right = !right; x.To = right ? 36 : 4; if (!calm) { run.Go(); return; } run.Stop(); x.Land(); FadeOut(tile, () => { at.X = x.Is; FadeIn(tile); }); };
        tile.Unloaded += (s, e) => run.Stop(); return new System.Windows.Controls.Border { Width = 60, Height = 26, CornerRadius = new CornerRadius(9), Background = Skin.Line, Child = tile, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
    }
    // the same keycaps at the same moments: Full above, Calm below
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6 }; bool was = Calm;
        foreach (bool calm in new[] { false, true }) foreach (double at in new[] { .04, .08, .12, .18, .26, .5 })
        {
            Calm = calm; var k = new KeyCaps(46, true, true); k.Measure(new Size(180, 90)); k.Arrange(new Rect(0, 0, 180, 60)); k.Hold(new[] { "Ctrl", "Z" }, "Z"); for (double t = 0; t < at; t += .004) k.Step(.004); g.Children.Add(new System.Windows.Controls.Border { Background = App.Dusk_, Margin = new Thickness(3), Padding = new Thickness(0, 26, 0, 20), Child = k });
        }
        Calm = was; return new Window { Content = g };
    }
    internal static void Test(Action<string, bool> check)
    {
        Func<double> most = () => { var s = new KeyCaps.Spring(0, 420, 15) { To = 1 }; double top = 0, p = 0, v = 0; for (int i = 0; i < 500; i++) { s.Step(.004); Notch.Step(ref p, ref v, 1, .004, 330, 13); top = Math.Max(top, Math.Max(s.Is, p)); } return Math.Abs(s.Is - 1) < .01 && Math.Abs(p - 1) < .01 ? top : 9; };
        bool was = Calm; try { Calm = false; double full = most(); Calm = true; double calm = most(); check("calm movement: no spring swings past its goal, and all arrive", full > 1.1 && full < 2 && calm <= 1.001 && !Full && Brake(100, 50) == 50); } finally { Calm = was; }
    }
}
