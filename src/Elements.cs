using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// The periodic table: all 118 elements, kept in the app. Masses are the usual rounded ones; in brackets, the longest-lived kind of an element that has no stable one.
static class Elements
{
    public class El { public int No, Column, Row, Kind; public string Sign, Name, Mass; public int[] Shells; }   // Row 8 and 9: the two long rows shown below
    const string data = "H Hydrogen 1.008,He Helium 4.0026,Li Lithium 6.94,Be Beryllium 9.0122,B Boron 10.81,C Carbon 12.011,N Nitrogen 14.007,O Oxygen 15.999,F Fluorine 18.998,Ne Neon 20.180,Na Sodium 22.990,Mg Magnesium 24.305,Al Aluminium 26.982,Si Silicon 28.085,P Phosphorus 30.974,S Sulfur 32.06,Cl Chlorine 35.45,Ar Argon 39.95,K Potassium 39.098,Ca Calcium 40.078,Sc Scandium 44.956,Ti Titanium 47.867,V Vanadium 50.942,Cr Chromium 51.996,Mn Manganese 54.938,Fe Iron 55.845,Co Cobalt 58.933,Ni Nickel 58.693,Cu Copper 63.546,Zn Zinc 65.38,Ga Gallium 69.723,Ge Germanium 72.630,As Arsenic 74.922,Se Selenium 78.971,Br Bromine 79.904,Kr Krypton 83.798,Rb Rubidium 85.468,Sr Strontium 87.62,Y Yttrium 88.906,Zr Zirconium 91.224,Nb Niobium 92.906,Mo Molybdenum 95.95,Tc Technetium (97),Ru Ruthenium 101.07,Rh Rhodium 102.91,Pd Palladium 106.42,Ag Silver 107.87,Cd Cadmium 112.41,In Indium 114.82,Sn Tin 118.71,Sb Antimony 121.76,Te Tellurium 127.60,I Iodine 126.90,Xe Xenon 131.29,Cs Caesium 132.91,Ba Barium 137.33,La Lanthanum 138.91,Ce Cerium 140.12,Pr Praseodymium 140.91,Nd Neodymium 144.24,Pm Promethium (145),Sm Samarium 150.36,Eu Europium 151.96,Gd Gadolinium 157.25,Tb Terbium 158.93,Dy Dysprosium 162.50,Ho Holmium 164.93,Er Erbium 167.26,Tm Thulium 168.93,Yb Ytterbium 173.05,Lu Lutetium 174.97,Hf Hafnium 178.49,Ta Tantalum 180.95,W Tungsten 183.84,Re Rhenium 186.21,Os Osmium 190.23,Ir Iridium 192.22,Pt Platinum 195.08,Au Gold 196.97,Hg Mercury 200.59,Tl Thallium 204.38,Pb Lead 207.2,Bi Bismuth 208.98,Po Polonium (209),At Astatine (210),Rn Radon (222),Fr Francium (223),Ra Radium (226),Ac Actinium (227),Th Thorium 232.04,Pa Protactinium 231.04,U Uranium 238.03,Np Neptunium (237),Pu Plutonium (244),Am Americium (243),Cm Curium (247),Bk Berkelium (247),Cf Californium (251),Es Einsteinium (252),Fm Fermium (257),Md Mendelevium (258),No Nobelium (259),Lr Lawrencium (262),Rf Rutherfordium (267),Db Dubnium (268),Sg Seaborgium (269),Bh Bohrium (270),Hs Hassium (269),Mt Meitnerium (277),Ds Darmstadtium (281),Rg Roentgenium (282),Cn Copernicium (285),Nh Nihonium (286),Fl Flerovium (290),Mc Moscovium (290),Lv Livermorium (293),Ts Tennessine (294),Og Oganesson (294)";
    public static readonly string[] Kinds = { "Other nonmetals", "Noble gases", "Alkali metals", "Alkaline earth metals", "Metalloids", "Halogens", "Post-transition metals", "Transition metals", "Lanthanides", "Actinides" };
    // the ones that do not fill in the plain order
    static readonly Dictionary<int, string> odd = new Dictionary<int, string> { { 24, "2 8 13 1" }, { 29, "2 8 18 1" }, { 41, "2 8 18 12 1" }, { 42, "2 8 18 13 1" }, { 44, "2 8 18 15 1" }, { 45, "2 8 18 16 1" }, { 46, "2 8 18 18" }, { 47, "2 8 18 18 1" }, { 57, "2 8 18 18 9 2" }, { 58, "2 8 18 19 9 2" }, { 64, "2 8 18 25 9 2" }, { 78, "2 8 18 32 17 1" }, { 79, "2 8 18 32 18 1" }, { 89, "2 8 18 32 18 9 2" }, { 90, "2 8 18 32 18 10 2" }, { 91, "2 8 18 32 20 9 2" }, { 92, "2 8 18 32 21 9 2" }, { 93, "2 8 18 32 22 9 2" }, { 96, "2 8 18 32 25 9 2" }, { 103, "2 8 18 32 32 8 3" } };
    static readonly int[] noble = { 0, 2, 10, 18, 36, 54, 86, 118 }; public static readonly El[] All = data.Split(',').Select((s, i) => Make(i + 1, s.Split(' '))).ToArray();
    static El Make(int z, string[] p)
    {
        int row = 1; while (z > noble[row]) row++; int at = z - noble[row - 1], len = noble[row] - noble[row - 1], col = len == 2 ? at == 1 ? 1 : 18 : len == 8 ? at < 3 ? at : at + 10 : len == 18 ? at : at < 3 ? at : at < 18 ? 0 : at - 14, show = row; if (len == 32 && col == 0) { show = row + 2; col = at; }   // La to Lu and Ac to Lr stand below, under columns 3 to 17
        int kind = show == 8 ? 8 : show == 9 ? 9 : col == 18 ? 1 : col == 1 && z > 1 ? 2 : col == 2 ? 3 : new[] { 5, 14, 32, 33, 51, 52 }.Contains(z) ? 4 : col == 17 ? 5 : new[] { 1, 6, 7, 8, 15, 16, 34 }.Contains(z) ? 0 : col >= 13 || col == 12 ? 6 : 7; if (col == 12 && show < 8) kind = 7; return new El { No = z, Sign = p[0], Name = p[1], Mass = p[2], Row = show, Column = col, Kind = kind, Shells = Shells(z) };
    }
    internal static int[] Shells(int z) { string s; if (odd.TryGetValue(z, out s)) return s.Split(' ').Select(int.Parse).ToArray(); var r = new int[8]; int left = z; foreach (string o in "1s 2s 2p 3s 3p 4s 3d 4p 5s 4d 5p 6s 4f 5d 6p 7s 5f 6d 7p".Split(' ')) { int most = o[1] == 's' ? 2 : o[1] == 'p' ? 6 : o[1] == 'd' ? 10 : 14, n = Math.Min(left, most); r[o[0] - '1'] += n; left -= n; if (left == 0) break; } return r.TakeWhile(n => n > 0).ToArray(); }
    public static El Find(string q) { q = q.Trim(); int n; if (int.TryParse(q, out n)) return n > 0 && n <= All.Length ? All[n - 1] : null; string t = q.ToLowerInvariant(); t = t == "aluminum" ? "aluminium" : t == "sulphur" ? "sulfur" : t == "cesium" ? "caesium" : t; return All.FirstOrDefault(e => e.Name.ToLowerInvariant() == t) ?? All.FirstOrDefault(e => e.Sign.ToLowerInvariant() == t) ?? (t.Length > 2 ? All.FirstOrDefault(e => e.Name.ToLowerInvariant().StartsWith(t)) : null); }
    // H2O, Ca(OH)2, CuSO4.5H2O: the mass of one mole, or 0 when it isn't a formula. As it is written: Co is cobalt, CO is carbon monoxide
    public static double Mole(string s) { double all = 0; foreach (string part in Regex.Replace(s, "[\u2080-\u2089]", m => ((char)('0' + m.Value[0] - '\u2080')).ToString()).Split('.', '\u00B7')) { var m = Regex.Match(part, "^(\\d{0,3})(.+)$"); if (!m.Success) return 0; int i = 0; string b = m.Groups[2].Value; double v = Group(b, ref i, 0); if (v <= 0 || i < b.Length) return 0; all += v * (m.Groups[1].Value.Length > 0 ? int.Parse(m.Groups[1].Value) : 1); } return all; }
    static double Group(string s, ref int i, int deep) { double sum = 0; if (deep > 8) return -1; while (i < s.Length && s[i] != ')') { double one; if (s[i] == '(') { i++; one = Group(s, ref i, deep + 1); if (one <= 0 || i >= s.Length) return -1; i++; } else { var m = Regex.Match(s.Substring(i), "^[A-Z][a-z]?"); if (!m.Success) return -1; var e = All.FirstOrDefault(x => x.Sign == m.Value); if (e == null) return -1; i += m.Length; one = double.Parse(e.Mass.Trim('(', ')'), CultureInfo.InvariantCulture); } int n = 0, from = i; while (i < s.Length && char.IsDigit(s[i]) && i - from < 4) n = n * 10 + s[i++] - '0'; sum += one * (i == from ? 1 : n); } return deep == 0 && i < s.Length ? -1 : sum; }
    public static List<Orders.Order> Say(string q)
    {
        var l = new List<Orders.Order>(); q = q.Trim(); if (Regex.IsMatch(q, "^(periodic table|elements?|periodic|chemistry)$", RegexOptions.IgnoreCase)) { l.Add(new Orders.Order { Glyph = "\uE9F5", Text = "Periodic table", Kind = "118 elements", Act = () => App.Open(new ElementsPanel(null)) }); return l; }
        var m = Regex.Match(q, "^(?:molar mass|mass|mole|mol)(?: of)? (\\S+)$", RegexOptions.IgnoreCase); if (m.Success) { double v = Mole(m.Groups[1].Value); if (v > 0) { string r = v.ToString("0.###", CultureInfo.InvariantCulture); l.Add(new Orders.Order { Glyph = "\uE8EF", Text = r + " g/mol", Kind = m.Groups[1].Value + ", Enter copies", Act = () => Quick.Copy(r, false) }); } return l; }
        m = Regex.Match(q, "^element (.+)$", RegexOptions.IgnoreCase); var e = m.Success ? Find(m.Groups[1].Value) : All.FirstOrDefault(x => x.Name.Equals(q, StringComparison.OrdinalIgnoreCase)); if (e != null) l.Add(new Orders.Order { Glyph = "\uE9F5", Text = e.Name + " (" + e.Sign + "), number " + e.No, Kind = "Mass " + e.Mass, Act = () => App.Open(new ElementsPanel(e)) }); return l;
    }
}

// An atom as it is drawn at school: the electrons of each shell on a ring, going round, the outer ones slower.
class AtomView : FrameworkElement
{
    readonly double size; Elements.El e; double t, born, last; readonly SpringRun run; static readonly Pen ring = new Pen(Mat.S(Color.FromArgb(0x3C, 255, 255, 255)), 1);
    public AtomView(double size) { this.size = size; Width = Height = size; run = new SpringRun(dt => { t += dt; born += dt; last += dt; if (last > 1 / 40.0) { last = 0; InvalidateVisual(); } return born < 1.2 || Motions.Full && IsVisible; }); Loaded += (s, a) => { if (Motions.Any) run.Go(); }; Unloaded += (s, a) => run.Stop(); }
    public void Show(Elements.El x) { e = x; born = Motions.Any ? 0 : 9; if (IsLoaded && Motions.Any) run.Go(); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        if (e == null) return; var c = new Point(size / 2, size / 2); var tone = ElementsPanel.Tone(e.Kind); double p = Math.Min(1, born / 1.1), k = 1 - Math.Exp(-7 * p) * Math.Cos(9 * p); d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x55, tone.R, tone.G, tone.B), Color.FromArgb(0, tone.R, tone.G, tone.B)), null, c, size / 2, size / 2); int n = e.Shells.Length; double first = size * .15, gap = (size * .47 - first) / Math.Max(n - 1, 3);
        var dot = Mat.S(Theme.Shade(tone, .55, 255)); for (int i = 0; i < n; i++) { double r = (first + i * gap) * k; if (r <= 0) continue; d.DrawEllipse(null, ring, c, r, r); int many = e.Shells[i]; double v = (i % 2 == 0 ? 1 : -1) * 1.1 / (1 + i * .45), z = many > 18 ? 1.7 : many > 8 ? 2.2 : 2.9; for (int j = 0; j < many; j++) { double a = t * v + j * 6.28319 / many + i; d.DrawEllipse(dot, null, new Point(c.X + Math.Cos(a) * r, c.Y + Math.Sin(a) * r), z, z); } }
        d.DrawEllipse(new RadialGradientBrush(Theme.Shade(tone, .45, 255), tone) { GradientOrigin = new Point(.35, .3) }, null, c, size * .085 * k, size * .085 * k); var f = new FormattedText(e.Sign, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size * .075, Brushes.White); d.DrawText(f, new Point(c.X - f.Width / 2, c.Y - f.Height / 2));
    }
}

class ElementsPanel : DropPanel
{
    static readonly int[] tones = { 0x4FA97A, 0x8C6BD6, 0xD9584F, 0xDB8A3E, 0x3E9FA8, 0xC05C9C, 0x5B82B8, 0x4B74D6, 0xA58A3C, 0x9A6A54 }; public static Color Tone(int k) { int c = tones[k]; return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); } static readonly Brush[] fills = tones.Select((c, i) => Mat.Down(Theme.Shade(Tone(i), .16, 255), Tone(i))).ToArray();
    const double Cell = 41; readonly Canvas table = new Canvas { Width = Cell * 18, Height = Cell * 9 + 8 }; readonly List<Border> tiles = new List<Border>(); readonly AtomView atom = new AtomView(118); readonly TextBlock name = UI.Text("", 19, UI.White, FontWeights.Bold), says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); readonly TextBox find = Kit.Input("Name, sign or number"); Elements.El now;
    public ElementsPanel(Elements.El first) : base(Cell * 18 + 44)
    {
        Title = "Periodic table"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; find.Width = 220; DockPanel.SetDock(find, Dock.Right); head.Children.Add(find); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(table);
        foreach (var x in Elements.All)
        {
            var e = x; var g = new Grid(); var no = UI.Text(e.No.ToString(), 8, Mat.S(Color.FromArgb(0xC0, 255, 255, 255)), FontWeights.Normal); no.Margin = new Thickness(4, 1, 0, 0); no.VerticalAlignment = VerticalAlignment.Top; var s = UI.Text(e.Sign, 14.5, Brushes.White, FontWeights.Bold); s.HorizontalAlignment = HorizontalAlignment.Center; s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(0, 6, 0, 0); g.Children.Add(no); g.Children.Add(s);
            var b = UI.Clickable(g, 8, () => { now = e; Tell(e); }, null); b.Width = b.Height = Cell - 3; b.Background = fills[e.Kind]; b.BorderBrush = Mat.S(Color.FromArgb(0x40, 255, 255, 255)); b.BorderThickness = new Thickness(1); System.Windows.Automation.AutomationProperties.SetName(b, e.Name); b.MouseEnter += (o, a) => Tell(e); Canvas.SetLeft(b, (e.Column - 1) * Cell); Canvas.SetTop(b, (e.Row - 1) * Cell + (e.Row > 7 ? 8 : 0)); table.Children.Add(b); tiles.Add(b); if (Motions.Any) Mat.Pop(b, 30 + (e.Column + e.Row) * 14);
        }
        for (int i = 0; i < 2; i++) { var t = UI.Text(i == 0 ? "57\u201371" : "89\u2013103", 9.5, UI.Grey, FontWeights.Normal); Canvas.SetLeft(t, Cell * 2 + 5); Canvas.SetTop(t, Cell * (5 + i) + 12); table.Children.Add(t); }
        // the empty middle above the transition metals holds the element you look at
        Canvas.SetLeft(atom, Cell * 2 + 6); Canvas.SetTop(atom, 0); table.Children.Add(atom); var words = new StackPanel { Width = Cell * 7 - 6 }; words.Children.Add(name); says.TextWrapping = TextWrapping.Wrap; says.LineHeight = 18; words.Children.Add(says); Canvas.SetLeft(words, Cell * 5 + 8); Canvas.SetTop(words, 6); table.Children.Add(words); table.MouseLeave += (s, a) => Tell(now);
        find.TextChanged += (s, a) => { string q = find.Text.Trim(); var hit = q.Length == 0 ? null : Elements.Find(q); if (hit != null) { now = hit; Tell(hit); } for (int i = 0; i < tiles.Count; i++) tiles[i].Opacity = hit == null || Elements.All[i] == hit ? 1 : .35; }; Loaded += (s, a) => find.Focus(); now = first ?? Elements.All[Quick.Any(Elements.All.Length)]; Tell(now);
    }
    Elements.El told; void Tell(Elements.El e) { if (e == told) return; told = e; atom.Show(e); name.Text = e.Name; says.Text = "Number " + e.No + " \u00B7 mass " + e.Mass + "\n" + Elements.Kinds[e.Kind] + (e.Row < 8 ? " \u00B7 group " + e.Column : "") + " \u00B7 period " + (e.Row > 7 ? e.Row - 2 : e.Row) + "\nElectrons " + string.Join(", ", e.Shells); }
}
