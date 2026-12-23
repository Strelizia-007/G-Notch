using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// What fills a drive, as a map: the bigger a tile, the more it takes. Only looks, never deletes; a click goes into a folder, a right click shows it in Explorer.
class SpaceNode { public string Name, Path; public long Size; public int Files; public bool Folder; public List<SpaceNode> Kids; public SpaceNode Up; }

static class Space
{
    // Files that only live in the cloud take nothing here; links are left out, or their target would count twice.
    const FileAttributes Cloud = (FileAttributes)0x400000 | (FileAttributes)0x40000 | FileAttributes.Offline;
    public static SpaceNode Scan(string root, CancellationToken stop, Action<long, string> tell) { long sum = 0; var n = new SpaceNode { Name = root.Length <= 3 ? root : System.IO.Path.GetFileName(root), Path = root, Folder = true }; Walk(n, stop, (b, p) => tell(Interlocked.Add(ref sum, b), p), 0); return n; }
    static void Walk(SpaceNode n, CancellationToken stop, Action<long, string> tell, int deep)
    {
        n.Kids = new List<SpaceNode>(); if (stop.IsCancellationRequested) return; long here = 0; var folders = new List<SpaceNode>();
        try
        {
            foreach (var e in new DirectoryInfo(n.Path).EnumerateFileSystemInfos())
            {
                if (stop.IsCancellationRequested) return; if ((e.Attributes & FileAttributes.ReparsePoint) != 0 && (e.Attributes & Cloud) == 0 && e is DirectoryInfo) continue; var f = e as FileInfo;
                if (f == null) { var k = new SpaceNode { Name = e.Name, Path = e.FullName, Folder = true, Up = n }; folders.Add(k); continue; }
                long size; try { size = (f.Attributes & Cloud) != 0 ? 0 : f.Length; } catch (IOException) { continue; } here += size; n.Files++; if (size > 0) n.Kids.Add(new SpaceNode { Name = f.Name, Path = f.FullName, Size = size, Files = 1, Up = n });
            }
        }
        catch (UnauthorizedAccessException) { } catch (IOException) { } catch (System.Security.SecurityException) { }   // Windows keeps some folders to itself
        tell(here, n.Path); if (n.Kids.Count > 60) { var small = n.Kids.OrderByDescending(k => k.Size).Skip(50).ToList(); n.Kids = n.Kids.Except(small).ToList(); n.Kids.Add(new SpaceNode { Name = small.Count + " smaller files", Path = n.Path, Size = small.Sum(k => k.Size), Files = small.Count, Up = n }); }
        if (deep < 2) Parallel.ForEach(folders, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k => Walk(k, stop, tell, deep + 1)); else foreach (var k in folders) Walk(k, stop, tell, deep + 1);
        n.Kids.AddRange(folders.Where(k => k.Size > 0)); n.Size = here + folders.Sum(k => k.Size); n.Files += folders.Sum(k => k.Files); n.Kids = n.Kids.OrderByDescending(k => k.Size).ToList(); if (deep > 6) foreach (var k in n.Kids) if (!k.Folder && k.Size < 1000000) k.Path = n.Path;
    }
    public static string Says(long b) { return b >= 1L << 30 ? (b / 1073741824.0).ToString(b >= 100L << 30 ? "0" : "0.0") + " GB" : b >= 1 << 20 ? (b / 1048576.0).ToString("0") + " MB" : Math.Max(b > 0 ? 1 : 0, b >> 10) + " KB"; }

    // Squarified: rows of tiles that stay as close to a square as they can. Sizes come sorted, biggest first.
    internal static List<Rect> Lay(IList<double> sizes, Rect r)
    {
        var to = new List<Rect>(); double all = sizes.Sum(); if (all <= 0 || r.Width <= 0 || r.Height <= 0) return to; double k = r.Width * r.Height / all; int i = 0;
        while (i < sizes.Count)
        {
            bool tall = r.Width >= r.Height; double side = Math.Max(.01, tall ? r.Height : r.Width), sum = 0, worst = double.MaxValue; int n = i;
            while (n < sizes.Count) { double s = sum + sizes[n] * k, big = sizes[i] * k, small = Math.Max(1e-9, sizes[n] * k), w = Math.Max(side * side * big / (s * s), s * s / (side * side * small)); if (w > worst) break; worst = w; sum = s; n++; }
            double thick = Math.Min(sum / side, tall ? r.Width : r.Height), at = 0; for (; i < n; i++) { double len = sizes[i] * k / Math.Max(1e-9, sum) * side; to.Add(tall ? new Rect(r.X, r.Y + at, thick, len) : new Rect(r.X + at, r.Y, len, thick)); at += len; }
            r = tall ? new Rect(r.X + thick, r.Y, Math.Max(0, r.Width - thick), r.Height) : new Rect(r.X, r.Y + thick, r.Width, Math.Max(0, r.Height - thick));
        }
        return to;
    }
}

class SpaceMap : FrameworkElement
{
    public Action<SpaceNode> Into, Menu; public Action<SpaceNode> Over; SpaceNode node; List<SpaceNode> kids = new List<SpaceNode>(); List<Rect> spots = new List<Rect>(); int over = -1; Rect from; double t = 1; readonly SpringRun run; double v;
    static readonly Color[] tones = { Color.FromRgb(0x5B, 0x8D, 0xEF), Color.FromRgb(0x9A, 0x6B, 0xE8), Color.FromRgb(0xE8, 0x6B, 0x9A), Color.FromRgb(0xF0, 0x8A, 0x4B), Color.FromRgb(0xE3, 0xB3, 0x41), Color.FromRgb(0x4F, 0xB8, 0x7A), Color.FromRgb(0x3F, 0xB4, 0xC4), Color.FromRgb(0x7F, 0x8A, 0xA3) }; static readonly Brush[] fills = tones.Select(c => Mat.Down(Color.FromArgb(0xE0, c.R, c.G, c.B), Color.FromArgb(0xA0, (byte)(c.R * .7), (byte)(c.G * .7), (byte)(c.B * .7)))).ToArray(); static readonly Brush file = Mat.Down(Color.FromArgb(0x50, 255, 255, 255), Color.FromArgb(0x26, 255, 255, 255)), shine = Mat.Down(Color.FromArgb(0x46, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
    public SpaceMap(double w, double h) { Width = w; Height = h; ClipToBounds = true; run = new SpringRun(dt => { v += ((1 - t) * 120 - v * Motions.Brake(120, 18)) * dt; t += v * dt; bool more = Math.Abs(1 - t) + Math.Abs(v) > .002; if (!more) { t = 1; v = 0; } InvalidateVisual(); return more; }); Unloaded += (s, e) => run.Stop(); MouseMove += (s, e) => { int n = At(e.GetPosition(this)); if (n == over) return; over = n; Cursor = n >= 0 && kids[n].Folder ? Cursors.Hand : null; if (Over != null) Over(n < 0 ? node : kids[n]); InvalidateVisual(); }; MouseLeave += (s, e) => { over = -1; if (Over != null) Over(node); InvalidateVisual(); };
        MouseLeftButtonUp += (s, e) => { int n = At(e.GetPosition(this)); if (n >= 0 && kids[n].Folder && Into != null) { from = spots[n]; Into(kids[n]); } }; MouseRightButtonUp += (s, e) => { int n = At(e.GetPosition(this)); e.Handled = true; if (n >= 0 && Menu != null) Menu(kids[n]); }; }
    int At(Point p) { return spots.FindIndex(r => r.Contains(p)); }
    // it opens out of the tile that was clicked; going up it closes in from outside
    public void Show(SpaceNode n, bool up)
    {
        node = n; double min = n.Size * .0012; kids = n.Kids.Where(k => k.Size > min).Take(70).ToList(); spots = Space.Lay(kids.Select(k => (double)k.Size).ToList(), new Rect(0, 0, Width, Height)); over = -1; if (up) from = new Rect(-Width * .25, -Height * .25, Width * 1.5, Height * 1.5); else if (from.Width <= 0) from = new Rect(Width / 2, Height / 2, 1, 1); t = Motions.Full ? 0 : 1; v = 0; if (t < 1) run.Go(); InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); double k = t; var o = new Rect(from.X * (1 - k), from.Y * (1 - k), Math.Max(1, from.Width + (Width - from.Width) * k), Math.Max(1, from.Height + (Height - from.Height) * k)); double sx = o.Width / Width, sy = o.Height / Height;
        for (int i = 0; i < spots.Count; i++)
        {
            var s = spots[i]; var r = new Rect(o.X + s.X * sx + 1.5, o.Y + s.Y * sy + 1.5, Math.Max(0, s.Width * sx - 3), Math.Max(0, s.Height * sy - 3)); if (r.Width < 1 || r.Height < 1) continue; double c = Math.Min(9, Math.Min(r.Width, r.Height) / 3); d.DrawRoundedRectangle(kids[i].Folder ? fills[i % fills.Length] : file, i == over ? new Pen(Brushes.White, 2) : null, r, c, c); if (r.Height > 16 && r.Width > 16) d.DrawRoundedRectangle(shine, null, new Rect(r.X + 1.5, r.Y + 1.5, r.Width - 3, Math.Min(r.Height * .4, 26)), c, c);
            if (r.Width < 54 || r.Height < 24 || t < .6) continue; var f = new FormattedText(kids[i].Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, Brushes.White, 1.25) { MaxTextWidth = r.Width - 14, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; d.DrawText(f, new Point(r.X + 8, r.Y + 5)); if (r.Height > 42) d.DrawText(new FormattedText(Space.Says(kids[i].Size), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 11, UI.B(0xD0FFFFFF), 1.25), new Point(r.X + 8, r.Y + 21));
        }
    }
}

class SpacePanel : DropPanel
{
    const double W = 620; readonly SpaceMap map = new SpaceMap(W, 350); readonly TextBlock says = UI.Text("", 13, UI.White, FontWeights.SemiBold), more = UI.Text("", 12, UI.Grey, FontWeights.Normal); readonly WrapPanel ways = new WrapPanel(), places = new WrapPanel(); CancellationTokenSource stop; SpaceNode now; long seen; string at = "";
    public SpacePanel() : base(W + 48)
    {
        Title = "What takes the space"; Body.Children.Add(Kit.Title(Title)); Body.Children.Add(places); var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); Action<string, string> place = (name, path) => { if (Directory.Exists(path)) places.Children.Add(Kit.Pill(name, () => Look(path))); };
        place("Your files", home); place("Downloads", Native.Downloads); foreach (var x in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed || x.DriveType == DriveType.Removable)) try { if (x.IsReady) place(x.Name.TrimEnd('\\') + "  " + Space.Says(x.AvailableFreeSpace) + " free", x.Name); } catch (IOException) { }
        ways.Margin = new Thickness(0, 4, 0, 6); Body.Children.Add(ways); Body.Children.Add(new Border { Height = 350, Child = map }); var foot = new DockPanel { Margin = new Thickness(3, 10, 3, 0) }; DockPanel.SetDock(more, Dock.Right); foot.Children.Add(more); says.TextTrimming = TextTrimming.CharacterEllipsis; foot.Children.Add(says); Body.Children.Add(foot); says.Text = "Choose a place. Looking changes nothing.";
        map.Into = n => { now = n; Paint(false); }; map.Over = n => { if (n != null) Tell(n); }; map.Menu = n => { Hold = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true, Owner = this }.Header(n.Name + ", " + Space.Says(n.Size)).Item("\uE838", "Show in folder", () => { Close(); if (File.Exists(n.Path) || n.Path.Length > 3) WinTools.ShowInFolder(n.Path); else System.Diagnostics.Process.Start("explorer.exe", n.Path); }).Item("\uE8C8", "Copy its path", () => Quick.Copy(n.Path, false)); m.Closed += (s, e) => { Hold = false; Dispatcher.BeginInvoke(new Action(() => { if (IsLoaded) if (Ours(Native.GetForegroundWindow())) Activate(); else Leave(); }), System.Windows.Threading.DispatcherPriority.Background); }; m.Show(); };
        Closed += (s, e) => { if (stop != null) stop.Cancel(); };
    }
    void Tell(SpaceNode n) { says.Text = n.Name + "   " + Space.Says(n.Size); more.Text = n.Folder ? n.Files.ToString("#,0") + (n.Files == 1 ? " file" : " files") + (now != null && n != now && now.Size > 0 ? ", " + Math.Round(100.0 * n.Size / now.Size) + "%" : "") : now != null && now.Size > 0 ? Math.Round(100.0 * n.Size / now.Size) + "%" : ""; }
    internal async void Look(string path)
    {
        if (stop != null) stop.Cancel(); var mine = stop = new CancellationTokenSource(); ways.Children.Clear(); seen = 0; now = null; says.Text = "Looking\u2026"; more.Text = ""; var tick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; tick.Tick += (s, e) => { says.Text = Space.Says(Interlocked.Read(ref seen)) + " so far"; more.Text = MyKeys.Short(at); }; tick.Start();
        SpaceNode n = null; try { n = await Task.Run(() => Space.Scan(path, mine.Token, (b, p) => { Interlocked.Exchange(ref seen, b); at = p; })); } catch (Exception e) { App.Log("space: " + e.Message); } tick.Stop(); if (mine.IsCancellationRequested) return; if (n == null || n.Size == 0) { says.Text = "Nothing to see here"; more.Text = ""; return; } now = n; Paint(false);
    }
    void Paint(bool up)
    {
        map.Show(now, up); Tell(now); ways.Children.Clear(); var l = new List<SpaceNode>(); for (var n = now; n != null; n = n.Up) l.Insert(0, n);
        foreach (var x in l) { var n = x; var t = UI.Text((ways.Children.Count > 0 ? "\u203A  " : "") + n.Name, 12.5, n == now ? UI.White : UI.Grey, FontWeights.SemiBold); t.Margin = new Thickness(5, 3, 5, 3); ways.Children.Add(UI.Clickable(t, 8, () => { if (n == now) return; now = n; Paint(true); }, null)); }
    }
}
