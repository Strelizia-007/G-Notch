using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Devices.Radios;

// Dark tinted glass card that drops from the notch and closes when you click elsewhere.
class DropPanel : Window
{
    // Clicking the button that opened a panel first takes focus from the panel, which closes it; the click then
    // lands on the button. Open() uses this to treat that click as "close", not "open again".
    public static Type LastClosed; public static DateTime LastClosedAt;
    protected readonly StackPanel Body = new StackPanel();
    readonly Border card;
    bool closing; protected bool Hold;   // Hold: a menu of its own is open in front of it

    public DropPanel(double width)
    {
        UI.Overlay(this, false);
        SizeToContent = SizeToContent.Height; Width = width;
        Left = Scr.Mid - width / 2; Top = Scr.T + 44;
        card = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(26), Padding = new Thickness(18), Child = Body, BorderBrush = Edge(), BorderThickness = new Thickness(1), Margin = new Thickness(6) };
        Content = card;
        Opacity = 0;
        System.Windows.Input.KeyboardNavigation.SetDirectionalNavigation(Body, System.Windows.Input.KeyboardNavigationMode.Contained);
        Loaded += (s, e) => { if (string.IsNullOrEmpty(Title)) Title = LogicalTreeHelper.GetChildren(Body).OfType<TextBlock>().Select(t => t.Text).FirstOrDefault() ?? GetType().Name; if (!App.Shooting) Activate(); UI.Animate(this, OpacityProperty, 1, 180); if (Springs) Arrive(); };
        Closing += (s, e) => closing = true;   // closed from code: don't close again when the deactivation that follows arrives
        Deactivated += (s, e) => { if (App.Tracing) App.Log(GetType() + " lost the keyboard to " + Native.GetForegroundWindow() + " loaded " + IsLoaded); if (!closing && !Hold) Leave(); };
        Closed += (s, e) => { LastClosed = GetType(); LastClosedAt = DateTime.Now; };
        KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) Leave(); };
        IntPtr fg = Native.GetForegroundWindow(); if (!Ours(fg)) { before = fg; own = false; } else if (Application.Current != null && Application.Current.Windows.OfType<ConfigWindow>().Any(w => w.IsActive)) own = true; Closed += (s, e) => Dispatcher.BeginInvoke(new Action(GiveBack), DispatcherPriority.Background);
    }
    // It springs out of where it was opened from, what is in it follows row by row, and it goes back there when you leave it.
    // Closed from code it is gone at once: a screenshot or the colour picker may come next.
    protected virtual bool Springs { get { return true; } }
    protected virtual Point Origin { get { return new Point(.5, 0); } }
    readonly ScaleTransform size = new ScaleTransform(1, 1); readonly TranslateTransform drop = new TranslateTransform();
    static DoubleAnimation Go(double from, double to, int ms, int wait, IEasingFunction ease) { return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(wait), FillBehavior = FillBehavior.HoldEnd }; }
    void Arrive()
    {
        if (!Motions.Full) return; var o = Origin; card.RenderTransform = new TransformGroup { Children = { size, drop } }; card.RenderTransformOrigin = o; var ease = new BackEase { Amplitude = .38, EasingMode = EasingMode.EaseOut };
        size.BeginAnimation(ScaleTransform.ScaleXProperty, Go(.8, 1, 360, 0, ease)); size.BeginAnimation(ScaleTransform.ScaleYProperty, Go(.66, 1, 400, 0, ease)); drop.BeginAnimation(TranslateTransform.YProperty, Go((o.Y - .5) * 28, 0, 340, 0, ease));
        int i = 0; foreach (var el in Body.Children.OfType<FrameworkElement>().ToList())
        {
            if (el.RenderTransform != Transform.Identity || i > 9) continue; var mine = new TranslateTransform(); el.RenderTransform = mine; var row = el; var a = Go((o.Y - .5) * 32, 0, 380, 28 * i++, ease); a.Completed += (s, e) => { if (row.RenderTransform == mine) row.RenderTransform = Transform.Identity; };
            mine.Y = (o.Y - .5) * 32; mine.BeginAnimation(TranslateTransform.YProperty, a);
        }
    }
    protected virtual void Leaving() { }   // what a panel lets go of while it closes
    internal void Leave()
    {
        if (closing) return; closing = true; LastClosed = GetType(); LastClosedAt = DateTime.Now; Leaving(); if (!Springs || !SystemParameters.ClientAreaAnimation || !IsVisible) { Close(); return; } if (Motions.Calm) { IsHitTestVisible = false; Motions.FadeOut(this, () => { try { Close(); } catch (InvalidOperationException) { } }); return; }
        IsHitTestVisible = false; card.RenderTransform = new TransformGroup { Children = { size, drop } }; card.RenderTransformOrigin = Origin; var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        size.BeginAnimation(ScaleTransform.ScaleXProperty, Go(size.ScaleX, .86, 160, 0, ease)); size.BeginAnimation(ScaleTransform.ScaleYProperty, Go(size.ScaleY, .72, 160, 0, ease)); drop.BeginAnimation(TranslateTransform.YProperty, Go(drop.Y, (Origin.Y - .5) * 24, 160, 0, ease));
        var fade = Go(Opacity, 0, 160, 0, ease); fade.Completed += (s, e) => { try { Close(); } catch (InvalidOperationException) { } }; BeginAnimation(OpacityProperty, fade);
    }
    // light falls on the upper edge, as on glass
    static Brush Edge() { var b = new LinearGradientBrush(Color.FromArgb(0x5A, 255, 255, 255), Color.FromArgb(0x12, 255, 255, 255), 90); b.Freeze(); return b; }
    // Windows hands the keyboard to the notch or the dock when a panel closes, and those take no typing: it goes back to the app you were in
    static IntPtr before; static bool own;   // own: it was opened from the settings window
    internal static IntPtr Before { get { return own || Native.IsIconic(before) ? IntPtr.Zero : before; } }   // where a text goes that you choose in a panel
    protected static bool Ours(IntPtr h) { uint pid; Native.GetWindowThreadProcessId(h, out pid); return pid == System.Diagnostics.Process.GetCurrentProcess().Id; }
    static void GiveBack() { IntPtr fg = Native.GetForegroundWindow(); if (App.Tracing) App.Log("focus after a panel: " + fg + " " + Ours(fg) + " " + Native.GetWindowLong(fg, -20).ToString("x")); if (fg != IntPtr.Zero && (!Ours(fg) || (Native.GetWindowLong(fg, -20) & 0x08000000) == 0) || before == IntPtr.Zero || Native.IsIconic(before)) return; Native.SetForegroundWindow(before); }

    // Background see-through amount (Control Center's transparency slider). 1 = solid.
    protected void SetGlass(double opacity)
    {
        var c = UI.Panel.Color;
        card.Background = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Max(0.4, Math.Min(1, opacity))), c.R, c.G, c.B));
    }

    protected static Border Card(UIElement child)
    {
        return new Border { Background = UI.Tile, CornerRadius = new CornerRadius(18), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 10), Child = child };
    }
}

class ControlCenter : DropPanel
{
    DateTime lastBright;

    // Every block of the Control Center, in its default order. Small ones sit two to a row; wide ones take a full row.
    static readonly string[] DefaultOrder = { "wifi", "bt", "dark", "power", "airplane", "mic", "night", "focus", "display", "sound", "media", "gear" };
    static readonly Dictionary<string, string> Names = new Dictionary<string, string> {
        { "wifi", "Wi-Fi" }, { "bt", "Bluetooth" }, { "dark", "Dark mode" }, { "power", "Power mode" }, { "airplane", "Airplane" }, { "mic", "Microphone" },
        { "night", "Night light" }, { "focus", "Focus" }, { "display", "Display" }, { "sound", "Sound" }, { "media", "Now playing" }, { "gear", "Device batteries" } };
    static bool Wide(string id) { return id == "display" || id == "sound" || id == "media" || id == "gear"; }
    const double Inner = 324;   // room for the tiles; the panel is sized from it

    bool editing;
    readonly WrapPanel blocks = new WrapPanel { Width = Inner + 8, Margin = new Thickness(0, 0, -8, 0) };

    static List<string> Order()
    {
        var saved = Settings.CcOrder.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Where(DefaultOrder.Contains).ToList();
        foreach (var id in DefaultOrder) if (!saved.Contains(id)) saved.Add(id);   // blocks added in later versions appear at the end
        return saved;
    }
    static List<string> Hidden() { return Settings.CcHidden.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); }

    public ControlCenter() : base(Inner + 52)   // 2 x (6 margin + 18 padding + 1 edge) around the tiles, so both columns fit
    {
        SetGlass(Settings.CcGlass);
        Build();
    }

    public static ControlCenter InEditMode() { var c = new ControlCenter(); c.editing = true; c.Build(); return c; }   // for --render

    void Build()
    {
        Body.Children.Clear(); blocks.Children.Clear();
        var hidden = Hidden();
        foreach (var id in Order())
        {
            if (hidden.Contains(id)) continue;
            var el = Make(id);
            if (el == null) continue;
            var fe = (FrameworkElement)el;
            fe.Margin = new Thickness(0, 0, 8, Wide(id) ? 10 : 8);
            fe.Width = Wide(id) ? Inner : (Inner - 8) / 2;
            blocks.Children.Add(editing ? Editable(id, fe) : fe);
        }
        Body.Children.Add(blocks);
        if (editing) EditTools(hidden); else Footer();
    }

    // mouse, keyboard, controller, headphones: only there when one of them says how full it is
    UIElement Batteries()
    {
        if (Gear.Now.Count == 0) return null; var rows = new StackPanel();
        foreach (var d in Gear.Now)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; var n = UI.Text(d.Battery + "%", 12.5, d.Battery <= 15 ? UI.B(0xFFFF6B5E) : UI.White, FontWeights.SemiBold); DockPanel.SetDock(n, Dock.Right); row.Children.Add(n);
            var name = UI.Text(d.Name, 12.5, UI.White, FontWeights.Normal); name.TextTrimming = TextTrimming.CharacterEllipsis; row.Children.Add(name); rows.Children.Add(row);
        }
        var c = Card(rows); return c;
    }

    UIElement Make(string id)
    {
        switch (id)
        {
            case "gear": return Batteries();
            case "wifi": return RadioTile("\uE701", "Wi-Fi", RadioKind.WiFi);
            case "bt": return RadioTile("\uE702", "Bluetooth", RadioKind.Bluetooth);
            case "dark": return Toggle("\uE708", "Dark mode", DarkMode.On, on => DarkMode.On = on);
            case "power": return Kit.Action("\uE945", "Power mode", () => PowerMode.Name(PowerMode.Current), () => PowerMode.Next());
            case "airplane": return Kit.Action("\uE709", "Airplane", () => "All radios off/on", () => Airplane());
            case "mic": return Kit.Action("\uE720", "Microphone", () => Mic.Muted ? "Muted" : "On", Mic.Toggle);
            // shortcut: Windows has no public API for night light or Focus/Do Not Disturb, so these open their Settings page
            case "night": return Kit.Action("\uE793", "Night light", () => "Open settings", () => { Close(); Process.Start(new ProcessStartInfo("ms-settings:nightlight") { UseShellExecute = true }); });
            case "focus": return Kit.Action("\uE7F6", "Focus", () => "Open settings", () => { Close(); Process.Start(new ProcessStartInfo("ms-settings:focus") { UseShellExecute = true }); });
            case "display":
                int b = Brightness.Get();
                if (b < 0) return null;
                var bright = new BarSlider("\uE706") { Value = b / 100.0 };
                bright.Changed += v => { if (DateTime.Now - lastBright > TimeSpan.FromMilliseconds(90)) { lastBright = DateTime.Now; Brightness.Set((int)Math.Round(v * 100)); } };
                bright.MouseLeftButtonUp += (s, e) => Brightness.Set((int)Math.Round(bright.Value * 100));
                return Labeled("Display", bright);
            case "sound":
                var volume = new BarSlider("\uE767") { Value = Audio.Muted ? 0 : Audio.Volume };
                volume.Icon = Audio.Muted ? "\uE74F" : "\uE767";
                volume.Changed += v => { Audio.Volume = v; volume.Icon = "\uE767"; };
                volume.IconClick = () => { bool m = !Audio.Muted; Audio.Muted = m; volume.Icon = m ? "\uE74F" : "\uE767"; volume.Value = m ? 0 : Audio.Volume; };
                var per = Kit.Pill("Each app", () => { Close(); App.Open(new MixerPanel()); }); per.HorizontalAlignment = HorizontalAlignment.Left; per.Margin = new Thickness(0, 8, 0, 0);
                return Labeled("Sound", new StackPanel { Children = { volume, new OutputList(Inner - 28, volume), per } });
            default: // media
                if (!Media.HasSession) return null;
                var row = new DockPanel();
                var art = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Media.Art != null ? (Brush)new ImageBrush(Media.Art) { Stretch = Stretch.UniformToFill } : UI.AccentSoft };
                DockPanel.SetDock(art, Dock.Left); row.Children.Add(art);
                var ctl = new StackPanel { Orientation = Orientation.Horizontal };
                ctl.Children.Add(UI.IconButton("\uE892", 12, Media.Previous, "Previous"));
                ctl.Children.Add(UI.IconButton(Media.Playing ? "\uE769" : "\uE768", 14, Media.PlayPause, "Play / pause"));
                ctl.Children.Add(UI.IconButton("\uE893", 12, Media.Next, "Next"));
                DockPanel.SetDock(ctl, Dock.Right); row.Children.Add(ctl);
                var names = new StackPanel { Margin = new Thickness(10, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
                names.Children.Add(UI.Text(Media.Title, 13, UI.White, FontWeights.SemiBold)); names.Children.Add(UI.Text(Media.Artist, 12, UI.Grey, FontWeights.Normal));
                row.Children.Add(names);
                return Card(row);
        }
    }

    // Edit mode: a cover over each block stops it from acting, lets you drag it to a new place, and carries the "−" badge.
    UIElement Editable(string id, FrameworkElement block)
    {
        var host = new Grid { Width = block.Width, Margin = block.Margin, AllowDrop = true };
        block.Margin = new Thickness(0);
        host.Children.Add(block);
        var cover = new Border { Background = UI.B(0x01000000), Cursor = Cursors.SizeAll, CornerRadius = new CornerRadius(18), BorderBrush = UI.B(0x55FFFFFF), BorderThickness = new Thickness(1) };
        cover.MouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragDrop.DoDragDrop(cover, id, DragDropEffects.Move); };
        host.Children.Add(cover);
        var minus = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = UI.B(0xFFE24B4A), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 5, 0, 0), Cursor = Cursors.Hand, Child = UI.Glyph("\uE738", 10, UI.White), ToolTip = "Hide " + Names[id] };
        minus.MouseLeftButtonUp += (s, e) => { e.Handled = true; var h = Hidden(); h.Add(id); Settings.Set("cc.hidden", string.Join(",", h)); Build(); };
        host.Children.Add(minus);
        host.Drop += (s, e) =>
        {
            string dragged = e.Data.GetData(typeof(string)) as string;
            if (dragged == null || dragged == id) return;
            var order = Order(); order.Remove(dragged); order.Insert(order.IndexOf(id), dragged);
            Settings.Set("cc.order", string.Join(",", order)); Build();
        };
        return host;
    }

    void EditTools(List<string> hidden)
    {
        if (hidden.Count > 0)
        {
            Body.Children.Add(Kit.Title("Hidden · tap to add back"));
            var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var id in hidden.Where(Names.ContainsKey))
            {
                string h = id;
                var pill = Kit.Pill("+  " + Names[h], () => { var l = Hidden(); l.Remove(h); Settings.Set("cc.hidden", string.Join(",", l)); Build(); });
                pill.Margin = new Thickness(0, 0, 8, 8); wrap.Children.Add(pill);
            }
            Body.Children.Add(wrap);
        }
        Body.Children.Add(Kit.Title("Transparency"));
        var glass = new BarSlider("\uE790") { Value = (1 - Settings.CcGlass) / 0.5, Margin = new Thickness(0, 0, 0, 12) };
        glass.Changed += v => SetGlass(1 - v * 0.5);
        glass.MouseLeftButtonUp += (s, e) => Settings.Set("cc.glass", Math.Round(1 - glass.Value * 0.5, 2));
        Body.Children.Add(glass);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var reset = Kit.Pill("Reset", () => { Settings.Set("cc.order", ""); Settings.Set("cc.hidden", ""); Settings.Set("cc.glass", 0.93); SetGlass(0.93); Build(); });
        reset.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(reset);
        var done = Kit.Pill("Done", () => { editing = false; Build(); }); done.Background = UI.Accent; ((TextBlock)done.Child).Foreground = UI.OnAccent; row.Children.Add(done);
        Body.Children.Add(row);
    }

    void Footer()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        row.Children.Add(UI.IconButton("\uE70F", 14, () => { editing = true; Build(); }, "Edit Control Center"));
        row.Children.Add(UI.IconButton("\uE72E", 14, () => { Close(); SessionCmd.Lock(); }, "Lock"));
        row.Children.Add(UI.IconButton("\uE7E8", 14, () => { Close(); SessionCmd.Sleep(); }, "Sleep"));
        row.Children.Add(UI.IconButton("\uE924", 14, () => { Close(); Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); }, "Screenshot"));
        row.Children.Add(UI.IconButton("\uE9D9", 14, () => { Close(); WinTools.TaskManager(); }, "Task Manager (Ctrl+Shift+Esc)"));
        row.Children.Add(UI.IconButton("\uE713", 14, () => { Close(); App.ShowConfig(); }, "Settings"));
        Body.Children.Add(row);
    }

    static async void Airplane()
    {
        var all = new System.Collections.Generic.List<Radio>();
        foreach (var k in new[] { RadioKind.WiFi, RadioKind.Bluetooth, RadioKind.MobileBroadband }) { var r = await Radios.Find(k); if (r != null) all.Add(r); }
        bool anyOn = all.Exists(r => r.State == RadioState.On);
        foreach (var r in all) await Radios.Set(r, !anyOn);
        Osd.Show("\uE709", anyOn ? "Airplane mode on" : "Airplane mode off", -1);
    }

    static UIElement Labeled(string label, UIElement child)
    {
        var p = new StackPanel(); var t = UI.Text(label, 12, UI.Grey, FontWeights.SemiBold); t.Margin = new Thickness(4, 0, 0, 6);
        p.Children.Add(t); p.Children.Add(child);
        return Card(p);
    }

    // Round icon (accent when on) + label + state, like the reel's Control Center.
    Border Toggle(string glyph, string label, bool initial, Action<bool> set)
    {
        bool on = initial;
        var circle = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18) };
        var g = UI.Glyph(glyph, 15, UI.White); circle.Child = g;
        var state = UI.Text("", 11, UI.Grey, FontWeights.Normal);
        Action paint = () => { circle.Background = on ? (Brush)UI.Accent : UI.Tile; g.Foreground = on ? UI.OnAccent : UI.White; state.Text = label == "Settings" ? "Open" : on ? "On" : "Off"; };
        paint();
        var names = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(UI.Text(label, 13, UI.White, FontWeights.SemiBold)); names.Children.Add(state);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) }; row.Children.Add(circle); row.Children.Add(names);
        var tile = UI.Clickable(row, 18, () => { if (label != "Settings") on = !on; set(on); paint(); }, null);
        tile.Background = UI.Tile; tile.Margin = new Thickness(0, 0, 8, 8);
        tile.Tag = (Action<bool>)(v => { on = v; paint(); });
        return tile;
    }

    Border RadioTile(string glyph, string label, RadioKind kind)
    {
        Radio radio = null;
        Border tile = null;
        tile = Toggle(glyph, label, false, async on =>
        {
            if (radio == null || !await Radios.Set(radio, on)) ((Action<bool>)tile.Tag)(radio != null && radio.State == RadioState.On);
        });
        Radios.Find(kind).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
        {
            radio = t.Result;
            ((Action<bool>)tile.Tag)(radio != null && radio.State == RadioState.On);
            if (radio == null) tile.Opacity = 0.45;
        })));
        return tile;
    }
}

class Widgets : DropPanel
{
    readonly StackPanel weather = new StackPanel();
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };

    public Widgets() : base(760)
    {
        var row = new UniformGrid { Columns = 3 };
        var rows = new WorldRows(); var strip = new DayStrip(rows.MoveTo) { Margin = new Thickness(0, 14, 0, 0) };
        var title = Header("World clock"); row.Children.Add(Pad(Card(new StackPanel { Children = { title, rows, strip } })));
        var everyone = Zones.Mine; if (everyone.Count > 0)
        {
            everyone.Add(Zones.Home); int from; string says = Zones.Meet(everyone, DateTime.Today, out from); var t = UI.Text(says, 11.5, from < 0 ? UI.Grey : UI.White, FontWeights.SemiBold); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(6, 4, 6, 4); int at = from;
            var line = UI.Clickable(t, 9, () => { if (at >= 0) strip.Set(at); }, at >= 0 ? "Your time. Click to see it on the clocks" : null); line.Margin = new Thickness(-6, 5, -6, -6); ((StackPanel)title.Parent).Children.Add(line);
        }
        var cal = Pad(Card(Calendar())); cal.Cursor = System.Windows.Input.Cursors.Hand; cal.ToolTip = "Open the calendar"; cal.MouseLeftButtonUp += (s, e) => App.Open(new CalendarPanel()); row.Children.Add(cal);
        row.Children.Add(Pad(Card(weather)));
        Body.Children.Add(row);
        Body.Margin = new Thickness(0, 0, -10, -10);
        FillWeather();
        timer.Tick += (s, e) => { rows.Shift = strip.Tick(); rows.Look(); }; timer.Start();
        Weather.Changed += FillWeather;
        Closed += (s, e) => { timer.Stop(); Weather.Changed -= FillWeather; };
        Weather.RefreshIfOld();
    }

    static Border Pad(Border b) { b.Margin = new Thickness(0, 0, 10, 10); b.MinHeight = 214; return b; }

    static UIElement Calendar()
    {
        var p = new StackPanel();
        var today = DateTime.Today;
        p.Children.Add(Header(today.ToString("MMMM yyyy")));
        var grid = new UniformGrid { Columns = 7, Margin = new Thickness(0, 6, 0, 0) };
        var names = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;
        int first = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        for (int i = 0; i < 7; i++) grid.Children.Add(Cell(names[(first + i) % 7], UI.Grey, null));
        var d1 = new DateTime(today.Year, today.Month, 1);
        int lead = ((int)d1.DayOfWeek - first + 7) % 7;
        for (int i = 0; i < lead; i++) grid.Children.Add(new Border());
        for (int d = 1; d <= DateTime.DaysInMonth(today.Year, today.Month); d++)
            grid.Children.Add(Cell(d.ToString(), d == today.Day ? UI.OnAccent : UI.White, d == today.Day ? UI.Accent : null));
        p.Children.Add(grid);
        if (BigDays.Line.Length > 0) { var big = UI.Text(BigDays.Line, 12, UI.Accent, FontWeights.SemiBold); big.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(big); }
        return p;
    }

    static UIElement Cell(string s, Brush fg, Brush bg)
    {
        var t = UI.Text(s, 12, fg, bg != null ? FontWeights.Bold : FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Child = t, Background = bg, CornerRadius = new CornerRadius(11), Height = 22, Margin = new Thickness(1) };
    }

    void FillWeather()
    {
        weather.Children.Clear();
        weather.Children.Add(Header(Weather.City.Length > 0 ? Weather.City : "Weather"));
        if (double.IsNaN(Weather.Temp)) { weather.Children.Add(UI.Text("Loading…", 13, UI.Grey, FontWeights.Normal)); return; }
        var now = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var icon = UI.Glyph(Weather.Icon(Weather.Code), 30, UI.Accent); DockPanel.SetDock(icon, Dock.Right); now.Children.Add(icon);
        now.Children.Add(UI.Text(Math.Round(Weather.Temp) + "°", 40, UI.White, FontWeights.Light));
        weather.Children.Add(now);
        weather.Children.Add(UI.Text(Weather.Describe(Weather.Code) + "  ·  H " + Math.Round(Weather.Max) + "°  L " + Math.Round(Weather.Min) + "°", 12, UI.Grey, FontWeights.Normal));
        var days = new UniformGrid { Rows = 1, Margin = new Thickness(0, 12, 0, 0) };
        for (int i = 1; i < Weather.Days.Count; i++)
        {
            var d = Weather.Days[i]; var c = new StackPanel();
            var n = UI.Text(d.Item1.ToString("ddd"), 11, UI.Grey, FontWeights.Normal); n.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(n);
            var g = UI.Glyph(Weather.Icon(d.Item2), 14, UI.White); g.Margin = new Thickness(0, 4, 0, 4); c.Children.Add(g);
            var t = UI.Text(Math.Round(d.Item3) + "°", 12, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(t);
            days.Children.Add(c);
        }
        weather.Children.Add(days);
        var air = Air.Row(200); if (air != null) weather.Children.Add(air);
    }

    static TextBlock Header(string s) { var t = UI.Text(s, 13, UI.Accent, FontWeights.SemiBold); t.Margin = new Thickness(0, 0, 0, 2); return t; }
}
