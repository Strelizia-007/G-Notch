using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// The newest things of the notch and the dock in every style, on a dark and on a light surface, as sheets (--render with only-sheet)
partial class Notch
{
    internal static int Face = -1;   // the surface, only for these pictures
    static readonly Tuple<int, string>[] Faces = { Tuple.Create(0, "#FF8A3D"), Tuple.Create(2, "#FFFFFF"), Tuple.Create(8, "#000000") };

    static readonly Dictionary<string, Action<Notch>> States = new Dictionary<string, Action<Notch>>
    {
        { "rest", n => { } }, { "scripts", n => { } }, { "parked", n => { } }, { "class soon", n => { } }, { "class on", n => { } }, { "sleep timer", n => { } }, { "song", n => { } }, { "everything", n => { } }, { "lyric", n => n.Sing() }, { "lyric, all", n => n.Sing() },
        { "desktops", n => { n.ShowDesks(DeskCards.Try(0, 1, 4)); n.desks.Settle(); } }, { "sound output", n => { var s = Outputs.Sample(); n.ShowOutput(s[2], s[0]); n.balls.Settle(); } },
        { "keys", n => { n.ShowKeys(new List<string> { "Ctrl", "Alt", "K" }, "Spotify"); for (int i = 0; i < 200; i++) n.osdCaps.Step(.01); } }, { "language", n => { var a = new LanguageKey("ENG", "MAL", "Malayalam (India)"); n.ShowAct(a, 60000); for (int i = 0; i < 200; i++) a.Step(.01); } },
        { "script done", n => { var a = new TubeDone(.6, "Backup", "70 files saved"); n.ShowAct(a, 60000); for (int i = 0; i < 280; i++) a.Step(.01); } }, { "reading", n => { var a = new ReadView(n.fg); n.ShowAct(a, 60000); for (int i = 0; i < 200; i++) a.Step(.01); } },
        { "battery cell", n => Notify.Show(() => new LowCell(9), "germu.gear", "MX Master 3 battery low", "9% left") }, { "break", n => n.Break("eyes") }, { "bond", n => n.Celebrate(5) }
    };
    static void World(string state)   // what is there before the notch opens its eyes
    {
        ScriptShow.Now.Clear(); Park.Pretend = null; Timetable.Try("off"); SleepTimer.Stop(); ReadAloud.Try("off"); Media.HasSession = Media.Playing = false; bool all = state == "everything" || state == "lyric, all";
        if (state == "scripts" || all) foreach (var q in new[] { "Backup|60|42 of 70 files", "Build|25|", "Upload|90|" }) { var w = q.Split('|'); ScriptShow.Heard(ScriptShow.Parse(new[] { "--show", w[0], "--progress", w[1], "--text", w[2] })); }
        if (state == "parked" || all) Park.Pretend = Enumerable.Range(0, 3).Select(i => new Park.Kept { Face = Park.Sample(320, 180, i), Exe = "" }).ToList();
        if (state.StartsWith("class")) Timetable.Try(state.Substring(6)); if (all) Timetable.Try("soon"); if (state == "sleep timer" || all) SleepTimer.Try("1500");
        if (state == "song" || state == "lyric" || all) { Media.Title = "Clair de lune"; Media.Artist = "Debussy"; Media.App = "Spotify.exe"; Media.HasSession = Media.Playing = true; } if (state == "reading") ReadAloud.Try("test");
    }
    void Sing() { shownLyric = lyricLine.Text = "Somewhere the night is singing our song"; }
    void Still_()
    {
        Bond.Pretend = 5; if (springing) { CompositionTarget.Rendering -= Spring; springing = false; } clock.Stop(); barTimer.Stop();
        pill.BeginAnimation(WidthProperty, null); pill.BeginAnimation(HeightProperty, null); pill.Width = goalW; pill.Height = goalH; if (Mini) Round(goalH); shape.Fit(goalW, goalH);
        CompositionTarget.Rendering -= SatStep; satMoving = false; satGap = satOn ? 9 : -36; sat.Visibility = satOn ? Visibility.Visible : Visibility.Collapsed;
        var on = expanded ? Mini ? open : Media.HasSession ? expandedMedia : expandedIdle : DateTime.Now < osdUntil ? osd : Caring ? careBox : NoteShowing ? note : collapsed;
        foreach (var e in new UIElement[] { collapsed, open, osd, note, strip, careBox, expandedMedia, expandedIdle }) { e.BeginAnimation(OpacityProperty, null); e.Opacity = e == on ? 1 : 0; }
        for (int k = 0; k < page.Length; k++) { page[k].BeginAnimation(OpacityProperty, null); page[k].Opacity = expanded && k == (int)tab ? 1 : 0; page[k].Effect = null; }
        if (Caring) { careShow.Stop(); careShow.At(careShow != null && noteShown.AppId == BondNote ? 1.6 : 3); foreach (FrameworkElement e in ((StackPanel)careBox.Children[1]).Children) { e.BeginAnimation(OpacityProperty, null); e.Opacity = 1; e.RenderTransform = null; } }
        foreach (var g in tubes.Values) g.Run(3); if (classLine != null) classLine.Run(3);
    }
    internal static FrameworkElement Shot(FrameworkElement e, double w, double h, string says)
    {
        e.Width = w; e.Height = h; var back = new Border { Background = App.Dusk_, Child = e }; var pic = Mat.Picture(back, w, h, 1.5); back.Child = null;
        var t = UI.Text(says, 10, UI.White, FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Bottom; t.Margin = new Thickness(6, 0, 0, 2); return new Grid { Width = w, Height = h, Margin = new Thickness(2), Children = { new Image { Source = pic, Width = w, Height = h }, t } };
    }
    static Notch Made(string state, Tab? at)
    {
        World(state); var n = new Notch(); n.weatherText.Text = "24\u00B0"; n.pill.BeginAnimation(OpacityProperty, null); if (at.HasValue || state == "big day") { n.home.Stop(); n.tab = at ?? Tab.Quick; n.tabChosen = true; n.Expand(true); n.home.Stop(); } n.Meet(DateTime.Now); n.Moon(); if (States.ContainsKey(state)) States[state](n); n.Layout();
        var c = (Grid)n.Content; c.Measure(new Size(700, 400)); n.Refit(); n.Still_(); c.Width = 640; c.UpdateLayout(); n.PlaceSat(); return n;
    }
    // the floating notch, the four sizes, the looks of the dog, the dock's menus and its preview, the settings and the welcome window
    static void More(string dir, string name, Action<Window, double, string> snap)
    {
        var g = new WrapPanel();
        Action<string, string, double> add = (s, st, tall) => { Force = s; var n = Made(st, null); var c = (Grid)n.Content; n.Content = null; g.Children.Add(Shot(c, Settings.NotchSize > 1.2 ? 940 : 640, tall, s + ", " + st + ", " + Settings.NotchSize + (Settings.NotchFloating ? ", floating" : ""))); n.Close(); };
        Settings.Floats_ = true; foreach (var s in Styles) { add(s, "everything", 66); add(s, "lyric, all", 66); add(s, "class soon", 66); } Settings.Floats_ = false;
        foreach (double z in new[] { .85, 1.15, 1.3 }) { Settings.Size_ = z; foreach (var s in Styles) { add(s, "everything", 66); add(s, "lyric, all", 66); } }
        Settings.Size_ = 0; Force = null; snap(new Window { Content = g }, 3 * 644, System.IO.Path.Combine(dir, "sheet-" + name + "-more.png"));
        var dogs = new WrapPanel { Background = UI.B(Fill(Surface())) }; foreach (var a in Mascot.DayActs.Concat(Mascot.NightActs)) dogs.Children.Add(new Image { Source = Mascot.Get(a, 0, Ground), Width = 64, Height = 53, Margin = new Thickness(4) }); snap(new Window { Content = dogs }, 14 * 72, System.IO.Path.Combine(dir, "sheet-" + name + "-dogs.png"));
        DockBar.MarkPictures(dir, (w, d, f) => { if (!f.EndsWith("dock-marks.png")) snap(w, d, System.IO.Path.Combine(dir, "sheet-" + name + "-" + System.IO.Path.GetFileName(f))); });
        var p = new Preview(); p.Self(); var face = (Canvas)p.Content; p.Content = null; face.Height = 182; face.Background = UI.Panel; snap(new Window { Content = face }, 240, System.IO.Path.Combine(dir, "sheet-" + name + "-preview.png")); p.Close();
    }
    internal static void Sheets(string dir, Action<Window, double, string> snap)
    {
        foreach (var f in Faces)
        {
            Face = f.Item1; Theme.Accent = (Color)ColorConverter.ConvertFromString(f.Item2); UI.Retint(); string name = Face == 0 ? "dark" : Face == 2 ? "light" : "peach";
            for (int half = 0; half < 2; half++)
            {
                var g = new WrapPanel(); var styles = Styles.Skip(half * 3).Take(3).ToArray();
                foreach (var st in States.Keys) foreach (var s in styles)
                {
                    Force = s; var n = Made(st, null); var c = (Grid)n.Content; n.Content = null; g.Children.Add(Shot(c, 600, n.goalH > 60 ? 108 : 66, s + ", " + st)); n.Close();
                }
                Force = null; snap(new Window { Content = g }, 3 * 604, System.IO.Path.Combine(dir, "sheet-" + name + (half + 1) + ".png"));
            }
            World("song"); snap(Sources.Menu(), 250, System.IO.Path.Combine(dir, "sheet-" + name + "-menu.png"));
            World("rest"); BigDays.Pretend("Exam"); var o = new WrapPanel(); foreach (var s in Styles) { Force = s; var n = Made("big day", s == "horizon" ? Tab.Home : (Tab?)null); var c = (Grid)n.Content; n.Content = null; o.Children.Add(Shot(c, 660, 250, s + ", big day")); n.Close(); }
            Force = null; snap(new Window { Content = o }, 3 * 664, System.IO.Path.Combine(dir, "sheet-" + name + "-open.png")); BigDays.Pretend(null); DockBar.MarkSheet(dir, name, snap); if (Face != 8) More(dir, name, snap);
        }
        World("rest"); Face = -1; Bond.Pretend = 0;
    }
    // the settings, light and with accents that are hard to read, and the welcome window in both modes (only-windows)
    internal static void Windows_(string dir, Action<Window, double, string> snap)
    {
        foreach (var a in new[] { "white", "black", "yellow" })
        {
            Theme.Accent = (Color)ColorConverter.ConvertFromString(a == "yellow" ? "#FFD800" : a); UI.Retint(); Skin.Force = false; Skin.Refresh();
            foreach (string part in new[] { "settings", "welcome" }) { string at = System.IO.Path.Combine(dir, a + "-" + part); System.IO.Directory.CreateDirectory(at); if (part == "settings") ConfigWindow.Pictures(at, (w, d, f) => { if (f.Contains("light")) snap(w, d, f); }); else Welcome.Pictures(at, snap); }
        }
    }
}

partial class DockBar
{
    // every style at the bottom, and then on the left; the marks on the first icons
    internal static void MarkSheet(string dir, string name, Action<Window, double, string> snap)
    {
        foreach (int sd in new[] { 0, 1, 2 })
        {
            Settings.Side_ = sd; var all = new WrapPanel();
            foreach (var s in global::Notch.Styles)
            {
                global::Notch.Force = s; var d = new DockBar(); d.watch.Stop(); d.poll.Stop(); var c = (Grid)d.Content; double w = s == "horizon" ? 860 : 700, tall = 110; var room = sd == 0 ? new Size(w, tall) : new Size(tall, w); if (s == "mini") { d.wantOpen = true; d.open = 1; d.ShowOpen(); }
                c.Measure(room); c.Arrange(new Rect(room)); c.UpdateLayout(); d.glass.Width = s == "horizon" ? w : d.row.ActualWidth + 4; if (s == "horizon") d.Share(w); c.UpdateLayout(); d.Spots();
                foreach (var it in d.items) { it.Center = it.View.TranslatePoint(new Point(Slot / 2, 0), d.row).X; it.Dot.Visibility = Visibility.Visible; } d.mouseX = d.items.Count > 1 ? d.items[1].Center : double.NaN; for (int i = 0; i < 90; i++) if (s == "classic") d.glass.Step(d.mouseX + 2, .016); else d.Motion(.016);
                int n = 0; foreach (var it in d.items) { n++; if (n == 1) Count(it, 3); if (n == 2) { Count(it, 12); d.Draw(it, .4, false); } if (n == 3) d.Draw(it, .4, false); if (n == 4) PinMark(it, true); if (n == 5) { Count(it, 1); PinMark(it, true); d.Draw(it, 0, true); } if (n == 6) it.Img.Opacity = .4; }
                d.Content = null; all.Children.Add(global::Notch.Shot(new Grid { Children = { c } }, room.Width, room.Height, s));
            }
            snap(new Window { Content = all }, sd == 0 ? 2 * 864 : 6 * 114, System.IO.Path.Combine(dir, "sheet-" + name + "-dock" + (sd == 0 ? "" : sd == 1 ? "-left" : "-right") + ".png")); global::Notch.Force = null;
        }
        Settings.Side_ = -1;
    }
}
