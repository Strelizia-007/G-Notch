using System;
using System.Collections.Generic;
using System.Linq;

static class SourcesTest
{
    public static void Run(Action<string, bool> check)
    {
        var none = new string[0]; Func<string, string, string, string[], string, string> pick = (follow, now, open, hidden, plays) => Sources.Pick(follow, now, open.Split(' '), hidden, x => x == plays) ?? "none";
        check("players: Windows' own choice unless you chose or hid one", pick("", "a", "a b", none, "b") == "a" && pick("b", "a", "a b", none, "a") == "b" && pick("c", "a", "a b", none, "b") == "a" && pick("", null, "", none, "") == "none");
        check("players: a hidden one never shows, the one that plays comes first", pick("", "a", "a b c", new[] { "a" }, "c") == "c" && pick("", "a", "a b c", new[] { "a" }, "a") == "b" && pick("a", "a", "a b", new[] { "a" }, "a") == "b" && pick("", "a", "a", new[] { "a" }, "a") == "none" && pick("", "b", "a b", new[] { "a" }, "a") == "b");
        check("players: ids that say nothing are noticed", Sources.Odd("308046B0AF4A39CB") && Sources.Odd("Chrome._crx_kjgfgldnnf") && !Sources.Odd("Spotify.exe") && !Sources.Odd("MSEdge"));

        // points as x, y, one every 10 ms
        Func<IEnumerable<int[]>, int, bool> shaken = (pts, ms) => { var h = new Shake.Hand(); int t = int.MaxValue - 300; foreach (var p in pts) { if (h.Move(p[0], p[1], t)) return true; t = unchecked(t + ms); } return false; };
        Func<double, double, double, int, IEnumerable<int[]>> wave = (wide, tall, turn, n) => Enumerable.Range(0, n).Select(i => new[] { 900 + (int)(wide * Math.Sin(i * turn)), 500 + (int)(tall * Math.Cos(i * turn)) });
        check("shake: quick strokes from side to side count, also when the clock starts over", shaken(wave(90, 8, .2, 90), 10));
        check("shake: slow, tiny, up and down, round and straight drags don't", !shaken(wave(90, 8, .2, 90), 30) && !shaken(wave(20, 2, .2, 200), 10) && !shaken(wave(5, 120, .2, 200), 10) && !shaken(wave(90, 90, .2, 200), 10) && !shaken(Enumerable.Range(0, 200).Select(i => new[] { i * 8, 300 + i }), 10) && !shaken(Enumerable.Range(0, 60).Select(i => new[] { i < 30 ? i * 10 : 600 - i * 10, 300 }), 10));

        var ids = Enumerable.Range(0, 3).Select(i => new Guid(i + 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11)).ToArray(); var all = ids.SelectMany(g => g.ToByteArray()).ToArray();
        check("desktops: place and id from Windows' raw bytes", Desktops.Index(all, ids[2].ToByteArray()) == 2 && Desktops.Index(all, ids[0].ToByteArray()) == 0 && Desktops.Id(ids[0].ToByteArray()) == "{00000001-0002-0003-0405-060708090A0B}");
        check("desktops: missing or broken bytes are nothing", Desktops.Index(all, new byte[16]) == -1 && Desktops.Index(null, new byte[16]) == -1 && Desktops.Index(all, null) == -1 && Desktops.Index(new byte[17], new byte[16]) == -1 && Desktops.Id(new byte[3]) == null && Desktops.Id(null) == null);
        check("desktops: names", Desktops.Says(null, 1) == "Desktop 2" && Desktops.Says(" ", 0) == "Desktop 1" && Desktops.Says("Work", 3) == "Work" && Desktops.Says(new string('a', 40), 0).Length == 26);
    }
}
