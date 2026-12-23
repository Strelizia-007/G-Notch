using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

// Pictures and small checks of the quiz cards, big days, focus sounds, script progress, air and the small cards.
static class Polished
{
    internal static List<Cards.Card> Sample() { return new[] { "serendipity|a happy find by chance", "chat|cat", "2^10|1024" }.Select(x => new Cards.Card { Front = x.Split('|')[0], Back = x.Split('|')[1] }).ToList(); }
    internal static void Test(Action<string, bool> check)
    {
        check("air scale: every step is as wide as the others, and it ends at the end", AirSky.Part(0, 0, 50, 100, 150) == 0 && AirSky.Part(50, 0, 50, 100, 150) == 1 / 3.0 && AirSky.Part(125, 0, 50, 100, 150) == 2.5 / 3 && AirSky.Part(900, 0, 50, 100, 150) == 1);
        Func<Func<double, bool>, bool> rests = step => { for (int i = 0; i < 1000; i++) if (!step(.01)) return true; return false; };
        var deck = new CardDeck(Sample()); deck.Lay(Sample()[0], false, 2); deck.Turn(); bool a = rests(deck.Step); deck.Away(false, true); deck.Lay(Sample()[1], false, 2); a &= rests(deck.Step); deck.Away(true, true); deck.End("a", "b"); a &= rests(deck.Step);
        var block = new TearOff(80, 5); block.Play(5, .1); var tube = new GlassTube(46, 11, UI.Accent); tube.To(.4); a &= rests(block.Step) && rests(tube.Step) && Math.Abs(tube.Shown - .4) < .001; tube.To(-1); a &= rests(tube.Step);
        foreach (OsdAct x in new OsdAct[] { new TubeDone(.5, "a", ""), new LanguageKey("ENG", "MAL", "b") }) { Func<double, bool> step = x is TubeDone ? (Func<double, bool>)((TubeDone)x).Step : ((LanguageKey)x).Step; x.Go(); a &= rests(step); x.Gather(); a &= rests(step); }
        check("cards, calendar, tube and key: all come to rest, so nothing runs afterwards", a);
    }
    // a card as the notch shows it
    internal static UIElement Pill(FrameworkElement art, string title, string body)
    {
        art.VerticalAlignment = VerticalAlignment.Center; var words = new StackPanel { Margin = new Thickness(12, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Children = { UI.Text(title, 13.5, UI.White, FontWeights.SemiBold), UI.Text(body, 12, UI.Grey, FontWeights.Normal) } };
        return new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(0, 0, 27, 27), Margin = new Thickness(6), Height = 54, ClipToBounds = true, Child = new DockPanel { Margin = new Thickness(14, 0, 10, 0), Children = { art, words } } };
    }
    internal static UIElement Pill(FrameworkElement act, double wide, double tall = 54) { act.HorizontalAlignment = HorizontalAlignment.Center; return new Border { Background = UI.B(0xFF0B0B0F), CornerRadius = new CornerRadius(0, 0, tall / 2, tall / 2), Margin = new Thickness(6), Width = wide, Height = tall, Child = act }; }
    internal static void Make(string dir, Action<Window, double, string> snap)
    {
        Func<string, string> to = n => Path.Combine(dir, n + ".png"); var cards = Sample();
        snap(CardDeck.Film(), 4 * 392, to("film-quiz")); snap(new QuizPanel(cards.ToList(), false), 420, to("quiz")); snap(new QuizPanel(cards.ToList(), true), 420, to("quiz-open")); snap(new QuizPanel(new List<Cards.Card>(), false), 420, to("quiz-end"));
        if (BigDays.All.Count == 0) foreach (var d in new[] { Tuple.Create("Mia's birthday", 0), Tuple.Create("Final exam", 12), Tuple.Create("Trip to Lisbon", 143), Tuple.Create("Concert", -3) }) BigDays.All.Add(new BigDays.Day { Name = d.Item1, On = DateTime.Today.AddDays(d.Item2) });   // not saved
        snap(new DaysPanel(""), 400, to("days")); BigDays.All.RemoveAll(d => d.On == DateTime.Today); snap(new DaysPanel(""), 400, to("days-next")); snap(TearOff.Film(), 8 * 150, to("film-days")); snap(DayParty.Film(), 2 * 420, to("film-dayparty"));
        snap(SoundTile.Film(), 6 * 140, to("film-sounds")); snap(new FocusPanel(), 360, to("focus"));
        snap(TubeDone.Fill(), 6 * 90, to("film-tube")); snap(TubeDone.Film(), 4 * 200, to("film-done")); snap(LanguageKey.Film(), 4 * 240, to("film-language")); snap(LowCell.Film(), 2 * 330, to("film-battery"));
        snap(AirSky.Film(), 5 * 234, to("film-air")); snap(AirSky.Cards_(), 2 * 420, to("film-aircard")); Air.Pretend(168, 8.6); snap(new Widgets(), 760, to("widgets"));
        foreach (var q in new[] { "Backup|60|42 of 70 files", "Build|25|", "Upload|90|" }) { var w = q.Split('|'); ScriptShow.Heard(ScriptShow.Parse(new[] { "--show", w[0], "--progress", w[1], "--text", w[2] })); Notch.Closed_(dir, "scripts" + ScriptShow.Now.Count, (a, b, c) => snap(a, b, c)); } ScriptShow.Now.Clear();
    }
}
