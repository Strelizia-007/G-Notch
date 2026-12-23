using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Reads sums with functions and one unknown, x: 2x^2 - 3, sin(x)/x, sqrt(9 - x²), e^-x, 5!, sin 30°
class Formula
{
    static readonly Dictionary<string, Func<double, double>> known = new Dictionary<string, Func<double, double>> { { "sin", Math.Sin }, { "cos", Math.Cos }, { "tan", Math.Tan }, { "asin", Math.Asin }, { "acos", Math.Acos }, { "atan", Math.Atan }, { "sinh", Math.Sinh }, { "cosh", Math.Cosh }, { "tanh", Math.Tanh }, { "sqrt", Math.Sqrt }, { "cbrt", v => Math.Sign(v) * Math.Pow(Math.Abs(v), 1 / 3.0) }, { "ln", Math.Log }, { "log", Math.Log10 }, { "exp", Math.Exp }, { "abs", Math.Abs }, { "floor", Math.Floor }, { "ceil", Math.Ceiling }, { "round", Math.Round }, { "sign", v => double.IsNaN(v) ? v : Math.Sign(v) } };
    static readonly string[] names = known.Keys.OrderByDescending(k => k.Length).ToArray();
    readonly string s; int i, deep; bool x, called;
    Formula(string s) { this.s = s; }
    // null: not a formula. unknown: it has an x in it; fancy: it uses a function, a root or the like
    public static Func<double, double> Read(string text, out bool unknown, out bool fancy)
    {
        unknown = fancy = false; string t = Regex.Replace(text.ToLowerInvariant(), @"\s+", " ").Trim().Replace("\u00B2", "^2").Replace("\u00B3", "^3").Replace("\u00D7", "*").Replace("\u00F7", "/").Replace("\u2212", "-").Replace("**", "^").Replace("\u03C0", "pi").Replace("\u221A", "sqrt"); if (t.Length == 0 || t.Length > 200) return null; var f = new Formula(t);
        try { var r = f.Plus(); f.Skip(); if (f.i < t.Length) return null; unknown = f.x; fancy = f.called; return r; } catch (FormatException) { return null; }
    }
    void Skip() { while (i < s.Length && s[i] == ' ') i++; } char Next { get { Skip(); return i < s.Length ? s[i] : '\0'; } } bool Take(char c) { if (Next != c) return false; i++; return true; }
    Func<double, double> Plus() { if (++deep > 60) throw new FormatException(); var a = Times(); while (true) { if (Take('+')) { var p = a; var b = Times(); a = v => p(v) + b(v); } else if (Take('-')) { var p = a; var b = Times(); a = v => p(v) - b(v); } else { deep--; return a; } } }
    Func<double, double> Times() { var a = Minus(); while (true) { char c = Next; if (Take('*')) { var p = a; var b = Minus(); a = v => p(v) * b(v); } else if (Take('/')) { var p = a; var b = Minus(); a = v => p(v) / b(v); } else if (c == '(' || char.IsLetter(c)) { var p = a; var b = Power(); a = v => p(v) * b(v); } else return a; } }   // 2x, 3 sin x and (a)(b) are products
    Func<double, double> Minus() { if (++deep > 60) throw new FormatException(); Func<double, double> r; if (Take('-')) { var a = Minus(); r = v => -a(v); } else if (Take('+')) r = Minus(); else r = Power(); deep--; return r; }
    Func<double, double> Power() { var a = After(); if (!Take('^')) return a; var b = Minus(); return v => Pow(a(v), b(v)); }   // -x^2 is -(x^2), 2^3^2 is 2^9
    internal static double Pow(double a, double b) { if (a < 0 && b != Math.Floor(b)) { double n = 1 / b; if (Math.Abs(n - Math.Round(n)) < 1e-9 && Math.Round(n) % 2 != 0) return -Math.Pow(-a, b); } return Math.Pow(a, b); }   // x^(1/3) has a left half too
    Func<double, double> After() { var a = One(); while (true) { if (Take('!')) { called = true; var p = a; a = v => Factorial(p(v)); } else if (Take('\u00B0')) { called = true; var p = a; a = v => p(v) * Math.PI / 180; } else return a; } }
    static double Factorial(double n) { if (n < 0 || n > 170 || n != Math.Floor(n)) return double.NaN; double r = 1; for (int k = 2; k <= n; k++) r *= k; return r; }
    Func<double, double> One()
    {
        char c = Next; if (Take('(')) { var a = Plus(); if (!Take(')') && Next != '\0') throw new FormatException(); return a; } if (Take('|')) { var a = Plus(); if (!Take('|')) throw new FormatException(); called = true; return v => Math.Abs(a(v)); }
        if (char.IsDigit(c) || c == '.') { int from = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; double n; if (!double.TryParse(s.Substring(from, i - from), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n)) throw new FormatException(); return v => n; }
        foreach (string k in names) if (string.CompareOrdinal(s, i, k, 0, k.Length) == 0) { i += k.Length; called = true; var f = known[k]; Func<double, double> a; if (Next == '^') { i++; var up = One(); var of = Power(); return v => Math.Pow(f(of(v)), up(v)); } a = Next == '(' ? One() : Arg(); return v => f(a(v)); }   // sin^2 x, sin(x), sin 2x
        if (string.CompareOrdinal(s, i, "pi", 0, 2) == 0) { i += 2; called = true; return v => Math.PI; } if (Take('x')) { x = true; return v => v; } if (Take('e')) { called = true; return v => Math.E; } throw new FormatException();
    }
    Func<double, double> Arg() { var a = Power(); while (Next == 'x' || Next == 'p') { var p = a; var b = Power(); a = v => p(v) * b(v); } return a; }
    public static string Tidy(double v) { double r = Math.Round(v, 10); if (Math.Abs(v) > 0 && (Math.Abs(v) < 1e-6 || Math.Abs(v) >= 1e15)) return v.ToString("0.#######E+0", CultureInfo.InvariantCulture); return (r == 0 ? 0 : r).ToString("0.##########", CultureInfo.InvariantCulture); }
    // where a curve meets zero between two places, by halving
    internal static List<double> Zeros(Func<double, double> f, double from, double to) { var l = new List<double>(); const int n = 800; double step = (to - from) / n, a = from, fa = f(a); for (int k = 1; k <= n && l.Count < 12; k++) { double b = from + k * step, fb = f(b); if (fa == 0) l.Add(a); else if (fa * fb < 0 && !double.IsInfinity(fa) && !double.IsInfinity(fb)) { double p = a, q = b, fp = fa; for (int j = 0; j < 60; j++) { double m = (p + q) / 2, fm = f(m); if (fp * fm <= 0) q = m; else { p = m; fp = fm; } } double z = (p + q) / 2; if (Math.Abs(f(z)) < Math.Max(1e-6, (Math.Abs(fa) + Math.Abs(fb)) * .01)) l.Add(z); } a = b; fa = fb; } return l; }
    public static List<Orders.Order> Say(string q)
    {
        var l = new List<Orders.Order>(); bool x, fancy; var m = Regex.Match(q, @"^(?:plot|graph|draw|y ?=|f\(x\) ?=)\s*(.+)$", RegexOptions.IgnoreCase); if (m.Success) { string t = m.Groups[1].Value; if (Split(t).All(k => Read(k, out x, out fancy) != null)) l.Add(new Orders.Order { Glyph = "\uE9D9", Text = "Plot " + t, Kind = "Graph", Act = () => App.Open(new PlotPanel(t)) }); return l; }
        if (Regex.IsMatch(q, "^(plot|graph|graphs|grapher)$", RegexOptions.IgnoreCase)) { l.Add(new Orders.Order { Glyph = "\uE9D9", Text = "Graphs", Kind = "Such as plot sin(x)", Act = () => App.Open(new PlotPanel(null)) }); return l; }
        if (!Regex.IsMatch(q, @"\d|pi|\u03C0")) return l; var f = Read(q, out x, out fancy); if (f == null || x || !fancy) return l; double v = f(0); if (double.IsNaN(v) || double.IsInfinity(v)) return l; string r = Tidy(v); l.Add(new Orders.Order { Glyph = "\uE8EF", Text = r, Kind = Regex.IsMatch(q, "sin|cos|tan", RegexOptions.IgnoreCase) && !q.Contains("\u00B0") ? "In radians. Add \u00B0 for degrees" : "Enter copies", Act = () => Quick.Copy(r, false) }); return l;
    }
    internal static string[] Split(string t) { return t.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(k => Regex.Replace(k.Trim(), @"^(y|f\(x\)) ?= ?", "", RegexOptions.IgnoreCase)).Where(k => k.Length > 0).Take(4).ToArray(); }
}

// Drag to move, wheel to zoom at the cursor, look along a curve by hovering. Drawn only when something moves.
class PlotView : FrameworkElement
{
    static readonly int[] tones = { 0xFFB34D, 0x5CC8FF, 0xFF7FA8, 0x8BE28B }; public static Color Tone(int i) { int c = tones[i % 4]; return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    readonly double w, h; double cx, cy, span = 20, wantX, wantY, wantSpan = 20, vx, vy, drawn; Point? held, at; Func<double, double>[] f = new Func<double, double>[0]; List<double>[] zeros = new List<double>[0]; readonly SpringRun run;
    static readonly Pen thin = new Pen(Mat.S(Color.FromArgb(0x16, 255, 255, 255)), 1), axis = new Pen(Mat.S(Color.FromArgb(0x70, 255, 255, 255)), 1.3); static readonly Brush under = Mat.S(Color.FromArgb(0x60, 0, 0, 0)), grey = Mat.S(Color.FromArgb(0x9A, 255, 255, 255));
    public PlotView(double w, double h)
    {
        this.w = w; this.h = h; Width = w; Height = h; ClipToBounds = true; Cursor = Cursors.Cross;
        run = new SpringRun(dt => { drawn = Math.Min(1, drawn + dt / .9); if (held == null) { wantX += vx * dt; wantY += vy * dt; double slow = Math.Pow(.0008, dt); vx *= slow; vy *= slow; if (Math.Abs(vx) + Math.Abs(vy) < span * .004) vx = vy = 0; } double k = Motions.Any ? 1 - Math.Exp(-18 * dt) : 1; cx += (wantX - cx) * k; cy += (wantY - cy) * k; span *= Math.Exp(Math.Log(wantSpan / span) * k); bool still = drawn >= 1 && vx == 0 && vy == 0 && Math.Abs(wantX - cx) + Math.Abs(wantY - cy) < span * 1e-4 && Math.Abs(wantSpan / span - 1) < 1e-4; if (still) { cx = wantX; cy = wantY; span = wantSpan; Find(); } InvalidateVisual(); return !still; }); Unloaded += (s, e) => run.Stop();
        MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { Home(); return; } held = e.GetPosition(this); vx = vy = 0; CaptureMouse(); Cursor = Cursors.SizeAll; e.Handled = true; }; MouseLeftButtonUp += (s, e) => { ReleaseMouseCapture(); }; LostMouseCapture += (s, e) => { held = null; Cursor = Cursors.Cross; run.Go(); };
        int last = 0; MouseMove += (s, e) => { var p = e.GetPosition(this); at = p; if (held != null) { double k = span / w, dx = (held.Value.X - p.X) * k, dy = (p.Y - held.Value.Y) * k; wantX += dx; wantY += dy; double dt = Math.Max(.008, (e.Timestamp - last) / 1000.0); vx = vx * .6 + dx / dt * .4; vy = vy * .6 + dy / dt * .4; held = p; run.Go(); } last = e.Timestamp; InvalidateVisual(); }; MouseLeave += (s, e) => { at = null; InvalidateVisual(); };
        MouseWheel += (s, e) => { e.Handled = true; Zoom(Math.Pow(.83, e.Delta / 120.0), e.GetPosition(this)); };
    }
    public void Zoom(double by, Point p) { double was = wantSpan; wantSpan = Math.Max(1e-4, Math.Min(1e7, wantSpan * by)); double k = (was - wantSpan) / w; wantX += (p.X - w / 2) * k; wantY -= (p.Y - h / 2) * k; run.Go(); }
    public void Home() { wantX = wantY = vx = vy = 0; wantSpan = 20; run.Go(); }
    public void Show(Func<double, double>[] l) { f = l; drawn = Motions.Any ? 0 : 1; Find(); run.Go(); InvalidateVisual(); }
    void Find() { zeros = f.Select(k => Formula.Zeros(k, cx - span / 2, cx + span / 2)).ToArray(); }
    Point To(double x, double y) { return new Point(w / 2 + (x - cx) / span * w, h / 2 - (y - cy) / span * w); }
    internal static double Nice(double raw) { double p = Math.Pow(10, Math.Floor(Math.Log10(raw))), m = raw / p; return p * (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10); }
    static string Num(double v, double step) { int n = Math.Max(0, Math.Min(8, (int)Math.Ceiling(-Math.Log10(step) - 1e-9))); return Math.Abs(v) >= 1e6 ? v.ToString("0.##E+0", CultureInfo.InvariantCulture) : Math.Round(v, n).ToString("0.########", CultureInfo.InvariantCulture); }
    static void Tag(DrawingContext d, string s, double x, double y, Brush b, double size, bool plate, double w, double h) { var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), size, b); x = Math.Max(4, Math.Min(w - t.Width - 8, x)); y = Math.Max(3, Math.Min(h - t.Height - 3, y)); if (plate) d.DrawRoundedRectangle(under, null, new Rect(x - 6, y - 3, t.Width + 12, t.Height + 6), 7, 7); d.DrawText(t, new Point(x, y)); }
    protected override void OnRender(DrawingContext d)
    {
        d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 18, 18)); d.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0x66, 0x1C, 0x24, 0x38), Color.FromArgb(0x88, 0x0A, 0x0C, 0x14), 70), null, new Rect(0, 0, w, h)); double step = Nice(span / 9), half = span / 2, tall = half * h / w; var o = To(0, 0); double ax = Math.Max(0, Math.Min(w, o.X)), ay = Math.Max(0, Math.Min(h, o.Y));
        for (double x = Math.Ceiling((cx - half) / step) * step; x <= cx + half; x += step) { double px = To(x, 0).X; d.DrawLine(thin, new Point(px, 0), new Point(px, h)); if (Math.Abs(x) > step / 2) Tag(d, Num(x, step), px + 3, ay + 3, grey, 10, false, w, h); } for (double y = Math.Ceiling((cy - tall) / step) * step; y <= cy + tall; y += step) { double py = To(0, y).Y; d.DrawLine(thin, new Point(0, py), new Point(w, py)); if (Math.Abs(y) > step / 2) Tag(d, Num(y, step), ax + 5, py - 14, grey, 10, false, w, h); }
        d.DrawLine(axis, new Point(0, o.Y), new Point(w, o.Y)); d.DrawLine(axis, new Point(o.X, 0), new Point(o.X, h)); double go = 1 - Math.Pow(1 - drawn, 3);
        for (int i = 0; i < f.Length; i++)
        {
            var g = new StreamGeometry(); using (var c = g.Open()) { bool on = false; double was = 0; for (double px = 0; px <= w * go; px += .75) { double y = f[i](cx + (px / w - .5) * span), py = h / 2 - (y - cy) / span * w; if (double.IsNaN(py) || double.IsInfinity(py) || on && (was < -h && py > h || was > 2 * h && py < 0 || Math.Abs(py - was) > h * 1.5)) { on = false; was = py; continue; } py = Math.Max(-h * 3, Math.Min(h * 4, py)); if (on) c.LineTo(new Point(px, py), true, true); else { c.BeginFigure(new Point(px, py), false, false); on = true; } was = py; } } g.Freeze();   // a jump from one side to the other is a gap, as in tan x
            var tone = Tone(i); d.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb(0x30, tone.R, tone.G, tone.B)), 8) { LineJoin = PenLineJoin.Round }, g); d.DrawGeometry(null, new Pen(Mat.S(tone), 2.4) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); if (drawn >= 1 && i < zeros.Length) foreach (double z in zeros[i]) d.DrawEllipse(Brushes.White, new Pen(Mat.S(tone), 2), To(z, 0), 3.4, 3.4);
        }
        if (at != null && held == null && f.Length > 0) { double x = cx + (at.Value.X / w - .5) * span; for (int i = 0; i < f.Length; i++) foreach (double z in i < zeros.Length ? zeros[i] : new List<double>()) if (Math.Abs(To(z, 0).X - at.Value.X) < 6) x = z; double px = To(x, 0).X; d.DrawLine(new Pen(Mat.S(Color.FromArgb(0x40, 255, 255, 255)), 1) { DashStyle = DashStyles.Dash }, new Point(px, 0), new Point(px, h)); for (int i = 0; i < f.Length; i++) { double y = f[i](x); if (double.IsNaN(y) || double.IsInfinity(y)) continue; var p = To(x, y); if (p.Y < -20 || p.Y > h + 20) continue; d.DrawEllipse(Mat.S(Tone(i)), new Pen(Brushes.White, 2), p, 5, 5); Tag(d, Num(x, step / 100) + ", " + Num(y, step / 100), p.X + 11, p.Y - 26, Brushes.White, 12, true, w, h); } }
        d.DrawRoundedRectangle(null, new Pen(Mat.S(Color.FromArgb(0x30, 255, 255, 255)), 1), new Rect(.5, .5, w - 1, h - 1), 18, 18); d.Pop();
    }
}

class PlotPanel : DropPanel
{
    static readonly string[] some = { "sin(x)", "x^2 - 4", "e^(-x^2/8) * cos(3x)", "tan(x)", "sin(x)/x", "x^3 - 4x" };
    readonly PlotView view = new PlotView(560, 340); readonly TextBox box = Kit.Input("A formula with x. A comma adds another"); readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    public PlotPanel(string text) : base(608)
    {
        Title = "Graphs"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var home = Kit.Pill("Back to the middle", view.Home); DockPanel.SetDock(home, Dock.Right); head.Children.Add(home); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); box.Margin = new Thickness(0, 0, 0, 10); Body.Children.Add(box); Body.Children.Add(view); var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; foreach (string x in some) { string t = x; row.Children.Add(Kit.Pill(t, () => { box.Text = t; box.CaretIndex = t.Length; })); } Body.Children.Add(row); says.Margin = new Thickness(4, 8, 0, 0); says.TextWrapping = TextWrapping.Wrap; Body.Children.Add(says);
        box.TextChanged += (s, e) => Draw(); box.Text = text ?? Settings.Get("plot.last", some[0]); Loaded += (s, e) => { box.Focus(); box.CaretIndex = box.Text.Length; }; Closed += (s, e) => { if (Read().Length > 0) Settings.Set("plot.last", box.Text.Trim()); };
    }
    Func<double, double>[] Read() { bool a, b; var l = Formula.Split(box.Text).Select(k => Formula.Read(k, out a, out b)).ToArray(); return l.Any(k => k == null) ? new Func<double, double>[0] : l; }
    // half a formula while typing: the last whole one stays
    void Draw() { var l = Read(); bool none = l.Length == 0; says.Text = none && box.Text.Trim().Length > 0 ? "Not a formula yet. It knows + - * / ^, sin, cos, tan, sqrt, ln, log, abs, pi and e." : "Drag to move, scroll to zoom, hover to read a point. White dots are where it meets zero."; if (!none) view.Show(l); }
}
