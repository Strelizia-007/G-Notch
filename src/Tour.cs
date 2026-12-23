using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The show: the notch does its best tricks by itself, with a line under each, on a plain ground that covers your windows. Made to be filmed: "demo reel" records it as a phone-shaped video. Nothing of yours is in it: made-up pictures, and no notifications come in meanwhile.
class Tour : Window
{
    static Tour open; public static bool On { get { return open != null; } }
    readonly Grid room = new Grid(); readonly StackPanel words = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }, lines = new StackPanel { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center }; readonly bool film; bool over; readonly string halo;
    public static void Start(bool film) { if (open != null) { open.End(); return; } open = new Tour(film); open.Closed += (s, e) => open = null; open.Show(); }
    Tour(bool film)
    {
        this.film = film; Title = "G-Notch demo"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H - 1; Background = Brushes.Black; Cursor = Cursors.None; Card.For(this);   // one point short: a full-screen window would send the notch away
        halo = Settings.Get("halo.style", ""); room.Children.Add(new Image { Source = HoldUp.Paint(Color.FromRgb(0x3B, 0x34, 0xA8), 1920, 1080), Stretch = Stretch.UniformToFill }); room.Children.Add(new System.Windows.Shapes.Rectangle { VerticalAlignment = VerticalAlignment.Bottom, Height = Scr.H * .5, Fill = new LinearGradientBrush(Color.FromArgb(0, 8, 6, 28), Color.FromArgb(0xC8, 8, 6, 28), 90) }); room.Children.Add(lines); Content = room;
        KeyDown += (s, e) => End(); MouseDown += (s, e) => End(); Deactivated += async (s, e) => { await Task.Delay(200); if (film && front && !Ours()) End(); };   // another app came in front Closed += (s, e) => { over = true; Settings.Hold("halo.style", halo.Length > 0 ? halo : "Ripple"); ShotLine.Clear(); }; Loaded += async (s, e) => { Activate(); Play(); await Task.Delay(700); front = Ours(); };
    }
    // the film ends first and this ground goes after it, or your windows would be in the last pictures
    async void End() { if (over) return; over = true; if (film && Recorder.On) { Recorder.Reel(); for (int i = 0; i < 100 && Recorder.On; i++) await Task.Delay(50); } Close(); }
    bool front; static bool Ours() { uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); return pid == 0 || pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }
    class Left_ : Exception { }
    async Task Wait(int ms) { await Task.Delay(ms); if (over) throw new Left_(); }

    // the words come up one after another
    internal static string[] Rows(string s, int most) { var rows = new List<string>(); string now = ""; foreach (string w in s.Split(' ')) { if (now.Length > 0 && now.Length + 1 + w.Length > most) { rows.Add(now); now = ""; } now += (now.Length > 0 ? " " : "") + w; } if (now.Length > 0) rows.Add(now); return rows.ToArray(); }
    void Say(string s, double high = .70)
    {
        lines.Margin = new Thickness(0, Scr.H * high, 0, 0);
        lines.Children.Clear(); int n = 0; foreach (string r in Rows(s, 19))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; foreach (string w in r.Split(' '))
            {
                var t = new TextBlock { Text = w, FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"), FontSize = 42, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(6, 0, 6, 0), Opacity = 0 }; var up = new TranslateTransform(0, 26); t.RenderTransform = up; var at = TimeSpan.FromMilliseconds(90 * n++);
                t.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { BeginTime = at }); up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(26, 0, TimeSpan.FromMilliseconds(480)) { BeginTime = at, EasingFunction = new BackEase { Amplitude = .7, EasingMode = EasingMode.EaseOut } }); row.Children.Add(t);
            }
            lines.Children.Add(row);
        }
    }
    static void Fade(UIElement e, double to, int ms) { e.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms))); }

    async void Play()
    {
        try
        {
            PhoneShow.Warm("Saucer"); if (film) { Recorder.Reel(); for (int i = 0; i < 80 && !Recorder.Rolling; i++) await Wait(100); await Wait(350); }
            Settings.Hold("halo.style", "Rainbow"); Say("My PC is not normal anymore"); await Wait(350); Halo.Flash(true); await Wait(2500);
            // the pup
            var pup = new Pup { Width = 330, Height = 272, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, Margin = new Thickness(0, 0, 0, 60) }; room.Children.Add(pup); pup.Show(Mood.Idle, 0, Mascot.On.Any); Fade(pup, 1, 260); Say("A pup lives in the notch"); foreach (var m in new[] { Mood.Blink, Mood.Idle, Mood.Tilt, Mood.Happy, Mood.Love }) { await Wait(m == Mood.Blink ? 700 : m == Mood.Idle ? 180 : 750); pup.Show(m, 0, Mascot.On.Any); } await Wait(1300); Fade(pup, 0, 220); await Wait(240); room.Children.Remove(pup);
            // a photo from the phone
            Say("A photo from my phone?"); await Wait(700); PhoneFx.Play(HoldUp.Paint(Color.FromRgb(0xFF, 0x7A, 0x59), 960, 640), "Saucer"); await Wait(1000); Say("A UFO delivers it", .875); for (int i = 0; i < 70 && PhoneFx.Busy; i++) await Wait(100);
            // screenshots
            Say("Screenshots hang on a line"); var c = new[] { Color.FromRgb(0xF2, 0x5C, 0x9A), Color.FromRgb(0x2F, 0xB5, 0xA6), Color.FromRgb(0xF5, 0xB0, 0x3C) }; ShotLine.Middle = true; for (int i = 0; i < 3; i++) { ShotLine.Hang(HoldUp.Paint(c[i], 480, 300), null); await Wait(650); } await Wait(1100); ShotLine.Clear(); ShotLine.Middle = false;
            // wallpapers: only Bing's daily photos, never your own
            var files = Directory.GetFiles(Path.Combine(Wallpaper.Root, "wallpapers", "pool"), "bing-*.jpg").Take(16).ToArray(); if (files.Length >= 6) { var stage = new Stage_ { Opacity = 0, Style = 8 }; room.Children.Insert(1, stage); stage.Add(files.Select(f => new Walls.Item { File = f })); var pics = await Task.Run(() => files.Select(f => WallShow.Open(f, 640)).ToArray()); for (int i = 0; i < pics.Length; i++) { stage.Tiles[i].Small = pics[i]; stage.Tiles[i].Asked = true; } stage.Goal = 4; stage.Go(); Fade(stage, 1, 260); Say("Wallpapers in eleven styles"); foreach (int style in new[] { 4, 10, 9, 5 }) { await Wait(1050); stage.To(style); stage.Goal++; stage.Go(); } await Wait(1200); stage.Fill(); await Wait(900); Fade(stage, 0, 260); await Wait(280); room.Children.Remove(stage); }
            // the end
            Settings.Hold("halo.style", "Neon"); var logo = UI.PrismLogo(150); logo.HorizontalAlignment = HorizontalAlignment.Center; logo.VerticalAlignment = VerticalAlignment.Center; logo.Margin = new Thickness(0, 0, 0, 60); room.Children.Add(logo); Mat.Pop(logo, 0); Say("G-Notch for Windows"); Halo.Flash(true); await Wait(3000); End();
        }
        catch (Left_) { }
        catch (Exception e) { App.Log("demo: " + e); End(); }
    }
    public static IEnumerable<Orders.Order> Say_(string q) { var m = Regex.Match(q, "^(?:g-?notch )?demo( reel| video)?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; yield return new Orders.Order { Glyph = "\uE768", Text = "Play the demo", Kind = "The notch shows what it can do. Any key ends it", Act = () => Start(false) }; yield return new Orders.Order { Glyph = "\uE714", Text = "Film the demo as a reel", Kind = "About 30 seconds, 1080 \u00D7 1920, into Videos, G-Notch", Act = () => Start(true) }; }
}
