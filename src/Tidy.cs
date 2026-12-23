using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Puts the loose files of Downloads into folders by kind. You see how many go where first, and Undo brings all back, also after a restart.
static class Tidy
{
    public class Kind { public string Name; public int Look; public string[] Ends; }
    public static readonly Kind[] Kinds =
    {
        new Kind { Name = "Pictures", Look = 0x1F5BC, Ends = "jpg jpeg png gif webp bmp svg heic tif tiff ico psd raw".Split(' ') }, new Kind { Name = "Videos", Look = 0x1F3AC, Ends = "mp4 mkv mov avi wmv webm m4v flv ts".Split(' ') }, new Kind { Name = "Music", Look = 0x1F3A7, Ends = "mp3 wav flac m4a aac ogg opus wma mid".Split(' ') },
        new Kind { Name = "Documents", Look = 0x1F4C4, Ends = "pdf doc docx xls xlsx ppt pptx txt rtf odt ods odp csv epub md pages".Split(' ') }, new Kind { Name = "Archives", Look = 0x1F4E6, Ends = "zip rar 7z tar gz tgz bz2 xz iso".Split(' ') }, new Kind { Name = "Programs", Look = 0x2699, Ends = "exe msi msix appx apk dmg deb jar".Split(' ') },
        new Kind { Name = "Code", Look = 0x1F4BB, Ends = "py js ts html css json xml c cpp h cs java go rs php sh bat ps1 sql ipynb yml yaml".Split(' ') }
    };
    internal static int Of(string file) { string e = Path.GetExtension(file).TrimStart('.').ToLowerInvariant(); return e.Length == 0 ? -1 : Array.FindIndex(Kinds, k => k.Ends.Contains(e)); }
    // Left alone: what is still coming, hidden or system files, links, what an app has open, and whatever came in the last ten minutes.
    internal static List<string> Loose(string dir, DateTime now) { try { return new DirectoryInfo(dir).GetFiles().Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0 && f.Extension.ToLowerInvariant() != ".lnk" && Of(f.Name) >= 0 && now - f.CreationTime > TimeSpan.FromMinutes(10) && now - f.LastWriteTime > TimeSpan.FromMinutes(1)).Select(f => f.FullName).ToList(); } catch (IOException) { return new List<string>(); } catch (UnauthorizedAccessException) { return new List<string>(); } }
    static string Free(string dir, string name) { string p = Path.Combine(dir, name); for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name)); return p; }
    internal static List<string[]> Move(IEnumerable<string> files) { var done = new List<string[]>(); foreach (var f in files) try { string to = Path.Combine(Path.GetDirectoryName(f), Kinds[Of(f)].Name); Directory.CreateDirectory(to); to = Free(to, Path.GetFileName(f)); File.Move(f, to); done.Add(new[] { f, to }); } catch (Exception e) { App.Log("tidy: " + Path.GetExtension(f) + ": " + e.Message); } return done; }
    internal static int Back(IEnumerable<string[]> l) { int n = 0; foreach (var m in l.Reverse()) try { if (!File.Exists(m[1])) continue; File.Move(m[1], File.Exists(m[0]) ? Free(Path.GetDirectoryName(m[0]), Path.GetFileName(m[0])) : m[0]); n++; string d = Path.GetDirectoryName(m[1]); if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (Exception e) { App.Log("tidy back: " + e.Message); } return n; }
    static readonly string File_ = Path.Combine(Settings.DataDir, "tidied.txt"); public static List<string[]> Last { get { return Settings.Lines(File_).Select(l => l.Split('\t')).Where(p => p.Length == 2).ToList(); } }
    public static void Go(List<string> files) { var done = Move(files); if (done.Count == 0) { Osd.Show("\uE783", "Nothing could be moved", -1); return; } Settings.Write(File_, done.Select(d => d[0] + "\t" + d[1])); foreach (var d in done) { int n = Shelf.Items.FindIndex(x => string.Equals(x, d[0], StringComparison.OrdinalIgnoreCase)); if (n >= 0) Shelf.Items[n] = d[1]; } Notify.Own("germu.rename", done.Count + (done.Count == 1 ? " file" : " files") + " put away", "Downloads is tidy.", Tuple.Create<string, Action>("Undo", Undo)); }
    public static void Undo() { int n = Back(Last); Settings.Write(File_, new string[0]); Osd.Show("\uE7A7", n == 1 ? "One file is back" : n + " files are back", -1); }
}

class TidyPanel : DropPanel
{
    readonly HashSet<int> off = new HashSet<int>(); readonly StackPanel list = new StackPanel(); List<string> all; readonly Border go; readonly TextBlock says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); readonly string dir;
    public TidyPanel(string dir) : base(400)
    {
        this.dir = dir; Title = "Tidy Downloads"; Body.Children.Add(Kit.Title(Title)); all = Tidy.Loose(dir, DateTime.Now); says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(3, 0, 0, 10); Body.Children.Add(says); Body.Children.Add(list); var foot = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; go = Kit.Pill("", () => { var l = Chosen; if (l.Count == 0) return; Close(); Tidy.Go(l); }); go.Background = UI.Accent; ((TextBlock)go.Child).Foreground = UI.OnAccent; foot.Children.Add(go); if (Tidy.Last.Count > 0) foot.Children.Add(Kit.Pill("Undo the last time", () => { Close(); Tidy.Undo(); })); foot.Children.Add(Kit.Pill("Find duplicates", () => App.Open(new TwinsPanel()))); Body.Children.Add(foot); Fill();
    }
    List<string> Chosen { get { return all.Where(f => !off.Contains(Tidy.Of(f))).ToList(); } }
    void Fill()
    {
        list.Children.Clear(); says.Text = all.Count == 0 ? "Nothing lies around in Downloads." : "Loose files go into folders inside Downloads. Click a kind to leave it where it is. Folders and new files are not touched."; int j = 0;
        foreach (var x in all.GroupBy(Tidy.Of).OrderByDescending(g => g.Count())) { int k = x.Key; bool on = !off.Contains(k); var d = new DockPanel { Margin = new Thickness(12, 9, 14, 9) }; d.Children.Add(Emoji.Picture(Tidy.Kinds[k].Look, 22)); long size = x.Sum(f => { try { return new FileInfo(f).Length; } catch (IOException) { return 0; } }); var c = UI.Text(x.Count() + (x.Count() == 1 ? " file, " : " files, ") + Space.Says(size), 12.5, UI.Grey, FontWeights.Normal); c.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); var n = UI.Text(Tidy.Kinds[k].Name, 14, UI.White, FontWeights.SemiBold); n.Margin = new Thickness(12, 0, 0, 0); n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); var b = UI.Clickable(d, 16, () => { if (!off.Remove(k)) off.Add(k); Fill(); }, on ? "Leave these" : "Take these too"); b.Background = UI.Tile; b.Opacity = on ? 1 : .4; b.Margin = new Thickness(0, 0, 0, 6); list.Children.Add(b); if (Motions.Any && !IsLoaded) Mat.Pop(b, 60 + j++ * 40); if (!on) b.Opacity = .4; }
        int many = Chosen.Count; ((TextBlock)go.Child).Text = many == 1 ? "Put 1 file away" : "Put " + many + " files away"; go.Visibility = many > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}

// Files that are the same to the last byte. The first one stays; the others can go to the Recycle Bin, never further.
static class Twins
{
    public class Set { public List<string> Files; public long Size; }
    static string Hash(string f, int most) { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16)) using (var h = SHA256.Create()) { if (most <= 0) return BitConverter.ToString(h.ComputeHash(s)); var b = new byte[most]; int n = 0, k; while (n < most && (k = s.Read(b, n, most - n)) > 0) n += k; return BitConverter.ToString(h.ComputeHash(b, 0, n)); } }
    // by size, then the first 64 KB, then the whole: most files are never read to the end
    internal static List<Set> Find(string root, CancellationToken stop, Action<string> tell)
    {
        var all = new List<FileInfo>(); Action<DirectoryInfo> walk = null; walk = d => { if (stop.IsCancellationRequested) return; tell(d.FullName); try { foreach (var e in d.EnumerateFileSystemInfos()) { if ((e.Attributes & (FileAttributes.System | FileAttributes.Hidden | (FileAttributes)0x400000 | (FileAttributes)0x40000 | FileAttributes.Offline)) != 0) continue; var f = e as FileInfo; if (f != null) { if (f.Length > 20000) all.Add(f); } else if ((e.Attributes & FileAttributes.ReparsePoint) == 0 && e.Name != "node_modules" && e.Name != ".git") walk((DirectoryInfo)e); } } catch (UnauthorizedAccessException) { } catch (IOException) { } }; walk(new DirectoryInfo(root));
        var to = new List<Set>(); Func<IEnumerable<FileInfo>, int, IEnumerable<List<FileInfo>>> split = (l, most) => l.Select(f => { if (stop.IsCancellationRequested) return null; tell(f.FullName); try { return Tuple.Create(Hash(f.FullName, most), f); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }).Where(x => x != null).ToList().GroupBy(x => x.Item1).Where(g => g.Count() > 1).Select(g => g.Select(x => x.Item2).ToList());
        foreach (var g in all.GroupBy(f => f.Length).Where(g => g.Count() > 1)) foreach (var a in split(g, 65536)) foreach (var b in g.Key <= 65536 ? new[] { a } : split(a, 0)) to.Add(new Set { Size = g.Key, Files = b.OrderBy(f => System.Text.RegularExpressions.Regex.IsMatch(f.Name, @"( \(\d+\)| - copy.*)\.[^.]*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? 1 : 0).ThenBy(f => f.CreationTimeUtc).Select(f => f.FullName).ToList() }); return stop.IsCancellationRequested ? new List<Set>() : to.OrderByDescending(s => s.Size * (s.Files.Count - 1)).ToList();
    }
}

class TwinsPanel : DropPanel
{
    readonly StackPanel list = new StackPanel(); readonly TextBlock says = UI.Text("Choose where to look. Only files that are the same to the last byte count.", 12.5, UI.Grey, FontWeights.Normal); CancellationTokenSource stop; List<Twins.Set> found = new List<Twins.Set>(); readonly HashSet<string> pick = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly Border go; string at = "";
    public TwinsPanel() : base(500)
    {
        Title = "Duplicate files"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title(Title)); var row = new WrapPanel(); foreach (var p in new[] { new[] { "Downloads", Native.Downloads }, new[] { "Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }, new[] { "Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }, new[] { "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }, new[] { "Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) } }) { string dir = p[1]; if (Directory.Exists(dir)) row.Children.Add(Kit.Pill(p[0], () => Look(dir))); } Body.Children.Add(row);
        says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(3, 6, 0, 8); Body.Children.Add(says); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); go = Kit.Pill("", Go); go.Background = UI.Accent; ((TextBlock)go.Child).Foreground = UI.OnAccent; go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 8, 0, 0); go.Visibility = Visibility.Collapsed; Body.Children.Add(go); Closed += (s, e) => { if (stop != null) stop.Cancel(); };
    }
    internal async void Look(string dir)
    {
        if (stop != null) stop.Cancel(); var mine = stop = new CancellationTokenSource(); list.Children.Clear(); pick.Clear(); go.Visibility = Visibility.Collapsed; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; t.Tick += (s, e) => says.Text = "Looking at " + MyKeys.Short(Path.GetFileName(at)); t.Start(); List<Twins.Set> l = null; try { l = await Task.Run(() => Twins.Find(dir, mine.Token, p => at = p)); } catch (Exception e) { App.Log("duplicates: " + e.Message); } t.Stop(); if (mine.IsCancellationRequested) return; found = l ?? new List<Twins.Set>(); foreach (var s in found) foreach (var f in s.Files.Skip(1)) pick.Add(f); Fill();
    }
    void Fill()
    {
        list.Children.Clear(); long much = found.Sum(s => s.Size * s.Files.Count(f => pick.Contains(f))); int n = pick.Count; says.Text = found.Count == 0 ? "No duplicates there." : "The ticked ones go to the Recycle Bin. One of each always stays."; go.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; ((TextBlock)go.Child).Text = "Move " + n + (n == 1 ? " file" : " files") + " to the Recycle Bin, " + Space.Says(much);
        foreach (var x in found.Take(80))
        {
            var s = x; var p = new StackPanel { Margin = new Thickness(12, 9, 10, 9) }; var h = new DockPanel { Margin = new Thickness(0, 0, 0, 4) }; h.Children.Add(new Image { Width = 26, Height = 26, Source = ShellIcon.Get(s.Files[0], 52), Margin = new Thickness(0, 0, 10, 0) }); var z = UI.Text(Space.Says(s.Size) + " each", 12, UI.Grey, FontWeights.Normal); z.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(z, Dock.Right); h.Children.Add(z); var t = UI.Text(Path.GetFileName(s.Files[0]), 13.5, UI.White, FontWeights.SemiBold); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; h.Children.Add(t); p.Children.Add(h);
            foreach (var y in s.Files) { string f = y; bool on = pick.Contains(f); var r = TodayPanel.TaskRow(Path.GetFileName(f) + "   in " + Path.GetFileName(Path.GetDirectoryName(f)), on, () => { if (on) pick.Remove(f); else if (s.Files.Count(q => !pick.Contains(q)) > 1) pick.Add(f); else { Osd.Show("\uE783", "One of them has to stay", -1); return; } Fill(); }, null); r.ToolTip = f; r.MouseRightButtonUp += (a, e) => { e.Handled = true; WinTools.ShowInFolder(f); }; foreach (var b in r.Children.OfType<TextBlock>()) { b.TextDecorations = null; b.TextTrimming = TextTrimming.CharacterEllipsis; } p.Children.Add(r); } list.Children.Add(new Border { Background = UI.Tile, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 6, 7), Child = p });
        }
    }
    void Go() { var l = found.Where(s => s.Files.Any(f => !pick.Contains(f) && File.Exists(f))).SelectMany(s => s.Files).Where(f => pick.Contains(f) && File.Exists(f)).ToArray(); if (l.Length == 0) return; Close(); Bin.Take(l); }   // only where the one that stays is really still there
}
