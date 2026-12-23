using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// Makes something you can click work without a mouse too: Tab reaches it with a ring around it, Space or Enter presses it, the arrow keys
// move a slider, and a screen reader hears its name, what it is and its state.
class Hands
{
    public Action Press; public Func<bool> On;   // On: it is a switch, or one of several to choose from
    public Func<double> Value; public Action<double> To; public double Min, Max = 1, Step = .05;   // a slider

    public void Give(FrameworkElement e, double round, SolidColorBrush ring)
    {
        e.Focusable = true; e.FocusVisualStyle = null;
        e.PreviewGotKeyboardFocus += (s, a) => { if (a.NewFocus == e) e.FocusVisualStyle = Ring(round, ring.Color); };   // Windows shows it only when the keyboard was used last
        e.KeyDown += (s, a) =>
        {
            if (a.OriginalSource != e) return; int way = a.Key == Key.Right || a.Key == Key.Up ? 1 : a.Key == Key.Left || a.Key == Key.Down ? -1 : 0;
            if (To != null && way != 0) { a.Handled = true; To(Value() + way * Step); }
            else if (Press != null && (a.Key == Key.Space || a.Key == Key.Enter)) { a.Handled = true; if (!a.IsRepeat) Do(e); }
        };
    }
    // the key is for the button that has the focus, not for the panel's own shortcut
    internal static bool Has(KeyEventArgs e) { return (e.Key == Key.Enter || e.Key == Key.Space) && (e.OriginalSource is Tap || e.OriginalSource is GlassRow || e.OriginalSource is SoundTile); }
    internal void Do(FrameworkElement e)
    {
        bool was = On != null && On(); Press(); var p = On == null || On() == was ? null : UIElementAutomationPeer.FromElement(e);
        if (p != null) p.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, was ? ToggleState.On : ToggleState.Off, was ? ToggleState.Off : ToggleState.On);
    }
    // a copy of the colour: a style freezes the brush it is given
    internal static Style Ring(double round, Color c)
    {
        var r = new FrameworkElementFactory(typeof(Rectangle)); r.SetValue(Shape.StrokeProperty, new SolidColorBrush(c)); r.SetValue(Shape.StrokeThicknessProperty, 2.0); r.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
        r.SetValue(Rectangle.RadiusXProperty, round + 3); r.SetValue(Rectangle.RadiusYProperty, round + 3); var s = new Style(typeof(Control)); s.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = r })); return s;
    }

    internal static void Test(Action<string, bool> check)
    {
        string bad = ""; int all = 0; var seen = new HashSet<string>();
        foreach (var make in new Func<Window>[] { () => new ControlCenter(), () => new ToolsPanel(), () => new TodayPanel(), () => new FocusPanel(), () => new MixerPanel(), () => new ScreenTimePanel(), () => new ClipboardPanel(), () => new ShelfPanel(), () => new BgApps(), () => new DaysPanel(""),
            () => new CardsPanel(), () => new QuizPanel(Polished.Sample(), true), () => new WeekPanel(), () => new MusicPanel(MyMusic.Sample()), () => new TextPanel("one"), () => new ConvertPanel(), () => new PrompterPanel(), () => new TimetablePanel(), () => new WorkspacePanel(), () => new RecapPanel(), () => new SearchPanel(), () => new ClaudePanel() })
        {
            var w = make(); foreach (var x in All(w)) { all++; if (NameOf(x).Length == 0) bad += " " + w.GetType().Name; } App.Drop(w);
        }
        check("keyboard and screen reader: everything in the panels has a name" + bad, bad.Length == 0 && all > 60);
        bool on = false; int n = 0; var sw = (Tap)global::Set.Switch(false, v => on = v); var slide = (StackPanel)global::Set.Slide(5, 0, 10, 1, v => v + "", v => n = (int)v, v => { }); Call(sw, "Rain"); Call(slide, "Size");
        var p = UIElementAutomationPeer.CreatePeerForElement(sw); sw.Hands.Do(sw); var line = (IRangeValueProvider)UIElementAutomationPeer.CreatePeerForElement(slide.Children[0]).GetPattern(PatternInterface.RangeValue); ((Tap)slide.Children[0]).Hands.To(99);
        check("keyboard and screen reader: a switch tells its name and state, a slider its value", on && p.GetName() == "Rain" && ((IToggleProvider)p.GetPattern(PatternInterface.Toggle)).ToggleState == ToggleState.On && p.GetPattern(PatternInterface.Invoke) == null && line.Value == 10 && line.Maximum == 10 && n == 10);
    }

    static IEnumerable<DependencyObject> Inside(DependencyObject d) { foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) { yield return c; foreach (var x in Inside(c)) yield return x; } }
    internal static IEnumerable<FrameworkElement> All(DependencyObject d) { return Inside(d).OfType<FrameworkElement>().Where(x => x is Tap || x is BarSlider || x is GlassRow || x is SoundTile || x is TextBox).Where(x => x.Focusable); }
    // the name it was given, else the words in it, else its tooltip
    internal static string NameOf(FrameworkElement e)
    {
        string n = AutomationProperties.GetName(e); if (n.Length > 0) return n;
        n = string.Join(" ", Inside(e).OfType<TextBlock>().Where(t => t.Visibility == Visibility.Visible).Select(t => new string(t.Text.Where(c => c < '\uE000' || c > '\uF8FF').ToArray()).Trim()).Where(t => t.Length > 0));
        return n.Length > 0 ? n : e.ToolTip as string ?? "";
    }
    // what stands on the right of a settings row and has no words of its own is called like the row
    internal static void Call(DependencyObject right, string name)
    {
        foreach (var x in new[] { right }.Concat(Inside(right)).OfType<FrameworkElement>()) { var t = x as Tap; if (x is TextBox || t != null && (t.Hands.To != null || NameOf(t).Length == 0)) AutomationProperties.SetName(x, name); }
    }
}

// a Border itself is invisible to a screen reader
class Tap : Border { public readonly Hands Hands = new Hands(); protected override AutomationPeer OnCreateAutomationPeer() { return new HandsPeer(this, Hands); } }

class HandsPeer : FrameworkElementAutomationPeer, IInvokeProvider, IToggleProvider, IRangeValueProvider
{
    readonly FrameworkElement el; readonly Hands h;
    public HandsPeer(FrameworkElement el, Hands h) : base(el) { this.el = el; this.h = h; }
    protected override string GetNameCore() { return Hands.NameOf(el); }
    protected override AutomationControlType GetAutomationControlTypeCore() { return h.To != null ? AutomationControlType.Slider : h.On != null ? AutomationControlType.CheckBox : h.Press != null ? AutomationControlType.Button : AutomationControlType.Group; }
    protected override string GetClassNameCore() { return el.GetType().Name; }
    protected override List<AutomationPeer> GetChildrenCore() { var all = base.GetChildrenCore(); return h.Press == null || all == null ? all : all.Where(p => !(p is TextBlockAutomationPeer)).ToList(); }   // its words are its name already
    public override object GetPattern(PatternInterface p) { return p == PatternInterface.Toggle && h.On != null || p == PatternInterface.Invoke && h.Press != null && h.On == null || p == PatternInterface.RangeValue && h.To != null ? this : base.GetPattern(p); }

    void Later(Action a) { if (!IsEnabled()) throw new ElementNotEnabledException(); el.Dispatcher.BeginInvoke(a); }   // a reader must not wait for what the click opens
    void IInvokeProvider.Invoke() { Later(() => h.Press()); }
    void IToggleProvider.Toggle() { Later(() => h.Do(el)); }
    ToggleState IToggleProvider.ToggleState { get { return h.On() ? ToggleState.On : ToggleState.Off; } }
    void IRangeValueProvider.SetValue(double v) { Later(() => h.To(v)); }
    double IRangeValueProvider.Value { get { return h.Value(); } }
    double IRangeValueProvider.Minimum { get { return h.Min; } }
    double IRangeValueProvider.Maximum { get { return h.Max; } }
    double IRangeValueProvider.SmallChange { get { return h.Step; } }
    double IRangeValueProvider.LargeChange { get { return h.Step * 4; } }
    bool IRangeValueProvider.IsReadOnly { get { return false; } }
}
