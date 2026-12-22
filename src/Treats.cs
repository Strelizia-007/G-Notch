using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

// A task done, a focus round finished or the water goal reached gives Germu a treat. Each thing counts once a day, and nothing is ever taken back.
// Kept in data\treats.txt: the day, then a number for each treat.
static class Treats
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "treats.txt"); static string day; static HashSet<int> had;
    public static event Action<int> Given;
    static void Read() { string today = ScreenTime.Key(DateTime.Today); if (day == today) return; day = today; string[] l = File.Exists(File_) ? File.ReadAllLines(File_) : new string[0]; had = Of(l, today); }
    internal static HashSet<int> Of(string[] l, string today) { int n; return new HashSet<int>(l.Length > 0 && l[0] == today ? l.Skip(1).Where(x => int.TryParse(x, out n)).Select(int.Parse) : new int[0]); }
    public static int Today_ { get { Read(); return had.Count; } }
    public static void Give(string what)
    {
        Read(); if (!had.Add(what.GetHashCode())) return;
        try { File.WriteAllLines(File_, new[] { day }.Concat(had.Select(x => x.ToString()))); } catch (IOException e) { App.Log("treats: " + e.Message); }
        if (Given != null) Given(had.Count); Diary.Add(0, 0, 1, 0);
    }
    internal static void Pretend() { if (Given != null) Given(Today_ + 1); }   // for --trace: the hop without a treat
}

partial class Notch
{
    DateTime treatAt = DateTime.MinValue, hopEnd; bool hop; Mood hopMood;
    void HearTreats() { Action<int> given = n => { hopMood = n % 2 == 1 ? Mood.Treat : Mood.Love; treatAt = DateTime.Now; }; Treats.Given += given; Closed += (s, e) => Treats.Given -= given; }
    // Waits up to a minute until the closed notch is in sight, then she hops for a second and a half, a little smaller so the notch does not cut her ears. She steps out from behind a song for it.
    void Hop(DateTime now)
    {
        if (hop) { if (now < hopEnd) return; hop = false; treatAt = DateTime.MinValue; mascotKey = ""; mascot.RenderTransform = null; Layout(); return; }
        if (!Settings.MascotOn || !Settings.Enabled || now - treatAt > TimeSpan.FromMinutes(1)) { treatAt = DateTime.MinValue; return; }
        if (expanded || hidden || thin || game || dragOver || Settings.NotchMinimal || NoteShowing || now < osdUntil || shownLyric.Length > 0) return;
        hop = true; hopEnd = now.AddSeconds(1.5); mascotKey = ""; Layout(); UpdateMascot(now); if (!SystemParameters.ClientAreaAnimation) return;
        var size = new ScaleTransform(1, 1); var up = new TranslateTransform(); mascot.RenderTransformOrigin = new Point(.5, 1); mascot.RenderTransform = new TransformGroup { Children = { size, up } };
        up.BeginAnimation(TranslateTransform.YProperty, Keys(0, 0, .14, 1, .34, -3.5, .54, 1, .74, -2.5, .94, .5, 1.12, 0)); size.BeginAnimation(ScaleTransform.ScaleYProperty, Keys(0, 1, .14, .8, .34, .92, .54, .82, .74, .92, .94, .88, 1.12, 1)); size.BeginAnimation(ScaleTransform.ScaleXProperty, Keys(0, 1, .14, 1, .34, .9, .54, .99, .74, .9, .94, .95, 1.12, 1));
    }
    static DoubleAnimationUsingKeyFrames Keys(params double[] at)   // second, value, second, value...
    {
        var a = new DoubleAnimationUsingKeyFrames(); for (int i = 0; i < at.Length; i += 2) a.KeyFrames.Add(new EasingDoubleKeyFrame(at[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at[i])), new SineEase { EasingMode = EasingMode.EaseInOut })); Timeline.SetDesiredFrameRate(a, 30); return a;
    }
}
