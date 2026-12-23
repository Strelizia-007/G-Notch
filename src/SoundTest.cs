using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// --selftest for the sound output, the clipboard panel and saved texts: only pure logic and reading, nothing on this PC changes
static class SoundTest
{
    public static void Run(Action<string, bool> check)
    {
        var s = Outputs.Sample(); Func<string, int, string> say = (n, k) => { var d = Outputs.Say("x", n, k); return d.Name + "/" + d.More + "/" + d.Words.Split('|')[0]; };
        check("sound outputs: the name a person knows comes first", s[0].Name == "WH-1000XM4" && s[1].Name == "LG ULTRAGEAR" && s[2].Name == "Speakers" && say("Speakers (Realtek(R) Audio)", 1) == "Speakers/Realtek(R) Audio/speakers" && say("Headphones (Realtek(R) Audio)", 3) == "Headphones/Realtek(R) Audio/headphones"
            && say("Headset (Buds Hands-Free AG Audio)", 5) == "Buds/Headset/headphones" && say("My cans (WH-1000XM4 Stereo)", 3) == "My cans/WH-1000XM4/headphones" && say("Speakers (2- USB Audio)", 1) == "Speakers/USB Audio/speakers" && say("", 1) == "Sound output//speakers" && say("Odd (", 1) == "Odd (//speakers");
        Func<string, string, string> find = (now, q) => string.Join("", Outputs.Find(s, now, q).Select(d => d.Id));
        check("sound outputs: found by what they are and by name, the one in use last", find("a", "headph") == "a" && find("c", "output") == "abc" && find("a", "output") == "bca" && find("a", "speak") == "c" && find("a", "ultra") == "b" && find("a", "wh-1000") == "a" && find("a", "sp") == "" && find("a", "volume") == "");
        check("sound outputs: next goes round", Outputs.After(s, "a").Id == "b" && Outputs.After(s, "c").Id == "a" && Outputs.After(s, "gone").Id == "a" && Outputs.After(s.Take(1).ToList(), "a") == null);
        string id; bool read; try { var all = Outputs.Read(out id); read = Outputs.Ready() && all.All(d => d.Id.Length > 0 && d.Name.Length > 0) && (all.Count == 0 || all.Any(d => d.Id == id)); } catch (System.Runtime.InteropServices.COMException) { id = ""; read = true; /* a machine without a sound system */ } check("sound outputs: this PC's can be read, and Windows has the switch", read);
        Func<string, bool, ClipHistory.Entry> clip = (t, p) => new ClipHistory.Entry { Text = t, Pinned = p, At = new DateTime(2026, 1, 2) }; var pic = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 1, 2, 3, 255, 4, 5, 6, 255 }, 8); pic.Freeze();
        var kept = new List<ClipHistory.Entry> { clip("one\r\ntwo \u0D05\t", true), new ClipHistory.Entry { Image = pic, Pinned = true } }; var salt = new byte[] { 7 }; byte[] plain = ClipPins.Pack(kept), locked = System.Security.Cryptography.ProtectedData.Protect(plain, salt, System.Security.Cryptography.DataProtectionScope.CurrentUser); var back = ClipPins.Unpack(System.Security.Cryptography.ProtectedData.Unprotect(locked, salt, System.Security.Cryptography.DataProtectionScope.CurrentUser)); bool cut = false; try { ClipPins.Unpack(plain.Take(plain.Length - 3).ToArray()); } catch (System.IO.EndOfStreamException) { cut = true; }
        check("clipboard pins: encrypted, and read back the same", back.Count == 2 && back[0].Text == kept[0].Text && back[0].Pinned && back[0].At == kept[0].At && back[1].Image.PixelWidth == 2 && !System.Text.Encoding.UTF8.GetString(locked).Contains("one") && cut);
        var raw = new byte[1000 * 600 * 4]; for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(i % 4 == 3 ? 255 : i / 997); var full = BitmapSource.Create(1000, 600, 96, 96, PixelFormats.Bgra32, null, raw, 4000); full.Freeze(); var shot = new ClipHistory.Entry { Image = full }; shot.Shrink().Wait(); var again = new byte[raw.Length]; new FormatConvertedBitmap(shot.Image, PixelFormats.Bgra32, null, 0).CopyPixels(again, 4000, 0);
        check("clipboard history: a packed picture comes back the same, and the list has a small one", !ReferenceEquals(shot.Image, full) && again.SequenceEqual(raw) && shot.Face.PixelHeight == 186);
        var hist = new List<ClipHistory.Entry> { clip("Big red dog", false), clip("small dog", true), kept[1] }; Func<string, string> hit = q => string.Join(",", ClipPins.Find(hist, q).Select(e => e.Text ?? "pic")); check("clipboard search: every word counts, pinned ones first", hit("") == "small dog,pic,Big red dog" && hit("dog") == "small dog,Big red dog" && hit("DOG big") == "Big red dog" && hit("picture") == "pic" && hit("cat") == "");
        var sh = new Shreds(pic, 340, 50, 3); int falls = 0; while (sh.Step(.016) && falls < 400) falls++; check("clipboard: a deleted row is gone quickly", falls > 15 && falls < 45);
        var saved = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("sig", "Kind regards,\r\nStefan\t\\x"), new KeyValuePair<string, string>("address", "Harbour Street 14") }; var keyed = new List<MyKeys.Item> { new MyKeys.Item { Kind = "text", Arg = "Thank you", Mods = 3, Vk = 0x4B } }; string did = ""; Action<string, string> keep = (k, t) => did += k + ":" + (t ?? "gone") + ";"; Func<string, List<Orders.Order>> ask = q => Snippets.Read(q, saved, keyed, "a\nb", keep);
        check("saved texts: read back the same, and found by name", Snippets.Parse(saved.Select(Snippets.Line).Concat(new[] { "broken", "" })).SequenceEqual(saved) && ask(";sig").Count == 1 && ask(";").Count == 3 && ask(";ad")[0].Text.StartsWith(";address") && ask(";thank").Single().Kind == "Ctrl+Alt+K" && ask(";nothing").Single().Act == null);
        foreach (var o in new[] { ask(";new = Hello = you")[0], ask(";sig =")[0], ask(";sig =")[1] }) o.Act(); check("saved texts: saved, taken from what you copied, forgotten, with a warning", did == "new:Hello = you;sig:a\nb;sig:gone;" && ask(";SIG = x").Single().Text == "Change ;SIG" && ask(";a = b")[0].Kind.Contains("not for passwords") && Snippets.Read(";a = b", saved, keyed, null, null).Count == 0);
        var b = new OutputBalls(); b.Go(s[0], s[1], true); int steps = 0; while (b.Step(.016) && steps < 400) steps++; check("sound outputs: the balls come to rest", !SystemParameters.ClientAreaAnimation || steps > 40 && steps < 110);
    }
}
static class SoundPictures
{
    public static void Make(string dir, Action<Window, double, string> snap)
    {
        Action<Window, double, string> to = (w, d, f) => snap(w, d, System.IO.Path.Combine(dir, f + ".png")); var real = Outputs.Now; string cur = Outputs.Current;
        Outputs.Now = Outputs.Sample(); Outputs.Current = "c"; to(OutputBalls.Film(), 820, "strip-output"); to(new ControlCenter(), 376, "output-cc");
        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; foreach (double t in new[] { 0, .06, .12, .2, .5 }) { var l = new OutputList(230); l.Try("c", .01); l.Try("a", t); row.Children.Add(new Border { Background = UI.Panel, CornerRadius = new CornerRadius(18), Padding = new Thickness(10, 0, 10, 10), Margin = new Thickness(5), Child = l }); } to(new Window { Content = row }, 1310, "strip-output-list");
        foreach (var q in new[] { "headphones", "output" }) { var o = new SearchPanel(); o.Try(q); to(o, 736, "output-ask-" + q); }
        foreach (var q in new[] { ";", ";sig = Kind regards, Stefan" }) { var o = new SearchPanel(); Snippets.Demo = true; o.Try(q); Snippets.Demo = false; to(o, 736, q.Length == 1 ? "snippets" : "snippets-save"); }
        to(Outputs.Fill(new PopMenu(300, 300).Header("Sound")).Item("\uE74F", "Mute", null), 250, "output-menu"); Outputs.Now = real; Outputs.Current = cur;
        var had = ClipHistory.Items.ToList(); ClipHistory.Items.Clear(); to(new ClipboardPanel(), 412, "clip-empty"); foreach (var t in new[] { "Kind regards,\nStefan", "https://github.com/xJoyal/G-Notch", "Meeting moved to Thursday 14:30, room 2. Please bring the numbers from last week and the new plan for the shop.", "#BA6633", "Harbour Street 14, 2nd floor" }) ClipHistory.Items.Add(new ClipHistory.Entry { Text = t, Pinned = ClipHistory.Items.Count == 0 }); var logo = Set.Load(System.IO.Directory.GetFiles(System.IO.Path.Combine(Wallpaper.Root, "thumbs"), "*.jpg").First(), 300); ClipHistory.Items.Insert(2, new ClipHistory.Entry { Image = (BitmapSource)logo });
        var p1 = new ClipboardPanel(); p1.Try("", 1); to(p1, 400, "clip"); var p2 = new ClipboardPanel(); p2.Try("ha", 0); to(p2, 400, "clip-search"); ClipHistory.Items.Clear(); ClipHistory.Items.AddRange(had);
        var g = new GlassRow(new TextBlock { Text = "Meeting moved to Thursday 14:30, room 2. Please bring the numbers from last week.", Foreground = UI.White, FontFamily = UI.Font, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(13, 9, 13, 10) }, 13, true, null, null) { Width = 330 }; g.Measure(new Size(330, 200)); g.Arrange(new Rect(0, 0, 330, g.DesiredSize.Height)); g.UpdateLayout(); var shot = new RenderTargetBitmap(660, (int)(g.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); shot.Render(g); shot.Freeze();
        var film = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; foreach (double t in new[] { 0, .06, .12, .18, .25, .33 }) { var s = new Shreds(shot, 330, g.ActualHeight, 5) { VerticalAlignment = VerticalAlignment.Top }; for (double x = 0; x < t; x += .01) s.Step(.01); film.Children.Add(new Border { Background = UI.Panel, CornerRadius = new CornerRadius(18), Width = 370, Height = 150, Padding = new Thickness(20, 18, 20, 0), Margin = new Thickness(4), Child = s }); } to(new Window { Content = film }, 1140, "strip-shred");
    }
}
