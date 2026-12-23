using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

// A panel that comes out of the dock, from whichever edge the dock is on, and goes back into it.
abstract class DockPop : DropPanel
{
    readonly bool beside = DockBar.TakeBeside(); readonly double cx, bottom; bool leaving, gone;
    readonly ScaleTransform size = new ScaleTransform(1, 1); readonly TranslateTransform move = new TranslateTransform();
    protected override bool Springs { get { return false; } }   // it has its own way in and out, from the icon
    static bool Lively { get { return Motions.Full; } }

    protected DockPop(double width, double cx, double bottom) : base(width)
    {
        this.cx = cx; this.bottom = bottom;
        var el = (FrameworkElement)Content; el.RenderTransform = new TransformGroup { Children = { size, move } };
        SizeChanged += (s, e) => Place();
        Loaded += (s, e) =>
        {
            Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);   // the dock never takes focus: without this a click elsewhere wouldn't close the panel
            Place(); if (!Lively) return;
            var from = From; el.RenderTransformOrigin = new Point(from.X / Math.Max(1, ActualWidth), from.Y / Math.Max(1, ActualHeight));
            var ease = new BackEase { Amplitude = .32, EasingMode = EasingMode.EaseOut }; var t = TimeSpan.FromMilliseconds(340);
            size.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.72, 1, t) { EasingFunction = ease }); size.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.72, 1, t) { EasingFunction = ease });
            Slide(24, 0, t, ease); Out(from);
        };
        // everything inside flies back into the clicked point, the last one first, and the panel follows
        Closing += (s, e) =>
        {
            if (gone || !Motions.Any || !IsLoaded) return; e.Cancel = true; if (!Lively) { if (!leaving) { leaving = true; Motions.FadeOut(this, () => { gone = true; Close(); }); } return; } if (leaving) return; leaving = true; IsHitTestVisible = false;   // a second click on the way out must not cut it short
            var from = From; ((FrameworkElement)Content).RenderTransformOrigin = new Point(from.X / Math.Max(1, ActualWidth), from.Y / Math.Max(1, ActualHeight)); int wait = In(from);
            var t = TimeSpan.FromMilliseconds(200); var at = TimeSpan.FromMilliseconds(wait); var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            foreach (var d in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) size.BeginAnimation(d, new DoubleAnimation(.3, t) { BeginTime = at, EasingFunction = ease });
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)) { BeginTime = at + TimeSpan.FromMilliseconds(90) });
            var end = new System.Windows.Threading.DispatcherTimer { Interval = at + t }; end.Tick += (a, b) => { end.Stop(); gone = true; Close(); }; end.Start();
        };
    }
    // the point of the panel nearest to what was clicked in the dock
    Point From
    {
        get
        {
            int side = beside ? Settings.DockSide : 0; var r = DockBar.AnchorRect;
            return side == 0 ? new Point(Math.Max(0, Math.Min(ActualWidth, cx - Left)), ActualHeight) : new Point(side == 1 ? 0 : ActualWidth, Math.Max(0, Math.Min(ActualHeight, r.Top + r.Height / 2 - Top)));
        }
    }
    void Slide(double from, double to, TimeSpan t, IEasingFunction ease)
    {
        int side = beside ? Settings.DockSide : 0, way = side == 1 ? -1 : 1;   // towards the dock
        move.BeginAnimation(side == 0 ? TranslateTransform.YProperty : TranslateTransform.XProperty, new DoubleAnimation(from * way, to * way, t) { EasingFunction = ease });
    }
    void Place()
    {
        if (beside) { DockBar.PlaceBeside(this); if (App.Tracing) App.Log("pop: " + GetType().Name + " anchor " + DockBar.AnchorRect + " size " + ActualWidth + "x" + ActualHeight + " at " + Left + "," + Top); return; }
        Left = Math.Max(Scr.L + 4, Math.Min(Scr.R - ActualWidth - 4, cx - ActualWidth / 2)); Top = Math.Max(Scr.T + 4, bottom - ActualHeight);
    }
    // the parts inside fly out of the clicked point to their places, one after the other
    protected readonly List<FrameworkElement> Parts = new List<FrameworkElement>();
    protected void Out(Point from)
    {
        if (!Lively) return; var root = (FrameworkElement)Content; int i = 0;
        foreach (var p in Parts)
        {
            var at = p.TranslatePoint(new Point(p.ActualWidth / 2, p.ActualHeight / 2), root); var wait = TimeSpan.FromMilliseconds(30 + 20 * Math.Min(i, 14)); var t = TimeSpan.FromMilliseconds(400);
            var ease = new BackEase { Amplitude = .4, EasingMode = EasingMode.EaseOut }; var sc = new ScaleTransform(1, 1); var tr = new TranslateTransform(); var ro = new RotateTransform(); p.RenderTransformOrigin = new Point(.5, .5); p.RenderTransform = new TransformGroup { Children = { sc, ro, tr } };
            Action<Animatable, DependencyProperty, double, double> go = (o, d, a, b) => { ((Animatable)o).BeginAnimation(d, new DoubleAnimation(a, b, t) { BeginTime = wait, EasingFunction = ease, FillBehavior = FillBehavior.Stop }); };
            sc.ScaleX = sc.ScaleY = 1; go(sc, ScaleTransform.ScaleXProperty, .25, 1); go(sc, ScaleTransform.ScaleYProperty, .25, 1); go(tr, TranslateTransform.XProperty, (from.X - at.X) * .8, 0); go(tr, TranslateTransform.YProperty, (from.Y - at.Y) * .8, 0); go(ro, RotateTransform.AngleProperty, i % 2 == 0 ? 14 : -14, 0);
            p.Opacity = 0; p.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)) { BeginTime = wait }); i++;
        }
    }
    // and back; says when the panel itself may follow
    int In(Point to)
    {
        var root = (FrameworkElement)Content; int n = Parts.Count, i = 0; if (n == 0) return 0; double step = Math.Min(16, 130.0 / n);
        foreach (var p in Parts)
        {
            var at = p.TranslatePoint(new Point(p.ActualWidth / 2, p.ActualHeight / 2), root); var wait = TimeSpan.FromMilliseconds((n - 1 - i) * step); var t = TimeSpan.FromMilliseconds(210);
            var ease = new BackEase { Amplitude = .25, EasingMode = EasingMode.EaseIn }; var sc = new ScaleTransform(1, 1); var tr = new TranslateTransform(); var ro = new RotateTransform(); p.RenderTransformOrigin = new Point(.5, .5); p.RenderTransform = new TransformGroup { Children = { sc, ro, tr } };
            Action<Animatable, DependencyProperty, double> go = (o, d, v) => o.BeginAnimation(d, new DoubleAnimation(v, t) { BeginTime = wait, EasingFunction = ease });
            go(sc, ScaleTransform.ScaleXProperty, .15); go(sc, ScaleTransform.ScaleYProperty, .15); go(tr, TranslateTransform.XProperty, (to.X - at.X) * .9); go(tr, TranslateTransform.YProperty, (to.Y - at.Y) * .9); go(ro, RotateTransform.AngleProperty, i % 2 == 0 ? 16 : -16);
            p.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(80)) { BeginTime = wait + TimeSpan.FromMilliseconds(130) }); i++;
        }
        return (int)Math.Min(120, n * step * .6 + 40);
    }
    // a picture over a name; it grows a little under the cursor
    protected static StackPanel Tile(UIElement picture, string name, string says, double width)
    {
        var t = new StackPanel { Width = width, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 6, 0, 6) }; var sc = new ScaleTransform(1, 1);
        ((FrameworkElement)picture).HorizontalAlignment = HorizontalAlignment.Center; picture.RenderTransformOrigin = new Point(.5, .8); picture.RenderTransform = sc; t.Children.Add(picture);
        var n = UI.Text(name, 11, UI.White, FontWeights.Normal); n.HorizontalAlignment = HorizontalAlignment.Center; n.MaxWidth = width - 10; n.Margin = new Thickness(0, 7, 0, 0); t.Children.Add(n);
        if (says != null) { var s = UI.Text(says, 10, UI.Grey, FontWeights.Normal); s.HorizontalAlignment = HorizontalAlignment.Center; t.Children.Add(s); }
        Action<double> grow = v => { foreach (var d in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) sc.BeginAnimation(d, new DoubleAnimation(v, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 220 : 0)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .7, EasingMode = EasingMode.EaseOut }) }); };
        t.MouseEnter += (s, e) => grow(1.16); t.MouseLeave += (s, e) => grow(1); return t;
    }
    // where the next menu goes: at the cursor, inside the screen
    protected static PopMenu MenuHere() { double k = Scr.K; var p = System.Windows.Forms.Control.MousePosition; return new PopMenu(p.X / k, p.Y / k + 4); }
}

// Horizon's dock: the apps running in the background, icons and names only, like Windows' own hidden icons.
class TrayPop : DockPop
{
    const double W = 74; static double Size { get { return Math.Max(18, Math.Min(26, Settings.DockIcon * .8)); } }   // a little under the dock's own icons
    public TrayPop(List<BgApps.App_> apps, double cx, double bottom) : base(Math.Max(3, Math.Min(5, (int)Math.Ceiling(Math.Sqrt(apps.Count * 1.4)))) * W + 50, cx, bottom)
    {
        var grid = new WrapPanel(); Body.Children.Add(apps.Count == 0 ? (UIElement)UI.Text("Nothing runs in the background.", 12.5, UI.Grey, FontWeights.Normal) : grid);
        foreach (var a in apps.GroupBy(a => a.Name).Select(g => g.First()).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var app = a; var t = Tile(new Image { Source = BgApps.Icon(a), Width = Size, Height = Size }, a.Name, null, W); t.ToolTip = "Open " + a.Name; Parts.Add(t); grid.Children.Add(t);
            t.MouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); BgApps.Open(app); };
            t.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true; var m = MenuHere().Header(app.Name).Item("\uE8A7", "Open", () => BgApps.Open(app));
                if (File.Exists(app.Path)) m.Item("\uE838", "Open file location", () => WinTools.ShowInFolder(app.Path));
                m.Line().Item("\uE711", "End", () => MenuHere().Header("Unsaved work in it is lost").Item("\uE711", "End " + app.Name, () => BgApps.End(app.Exe, null)).Show()).Show();
            };
        }
    }
}

// A folder in the dock: its newest files fly out of the icon. Click opens one, and they can be dragged straight out.
class FolderPop : DockPop
{
    const int Most = 12; const double W = 92;
    public FolderPop(string folder, double cx, double bottom) : base(4 * W + 50, cx, bottom)
    {
        Tag = folder;
        var head = new DockPanel { Margin = new Thickness(6, 0, 0, 4) }; var open = Kit.Pill("Open folder", () => { Close(); Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true }); }); open.Margin = new Thickness(0); DockPanel.SetDock(open, Dock.Right); head.Children.Add(open);
        var name = UI.Text(ShellIcon.Name(folder), 14, UI.White, FontWeights.SemiBold); head.Children.Add(name); Body.Children.Add(head);
        var files = Newest(folder, Most); var grid = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; Body.Children.Add(files.Count == 0 ? (UIElement)new Border { Padding = new Thickness(6, 10, 0, 6), Child = UI.Text("This folder is empty.", 12.5, UI.Grey, FontWeights.Normal) } : grid);
        var pictures = new List<Tuple<string, Image>>();
        foreach (var f in files)
        {
            string path = f.FullName; var img = new Image { Width = 52, Height = 52, Source = ShellIcon.Get(path, 65) }; pictures.Add(Tuple.Create(path, img));
            var t = Tile(img, f.Name, global::Notch.Ago(DateTime.Now - When(f)), W); t.ToolTip = f.Name; Parts.Add(t); grid.Children.Add(t); Point start = new Point(); bool dragged = false;
            t.MouseLeftButtonDown += (s, e) => { start = e.GetPosition(t); dragged = false; };
            t.MouseMove += (s, e) => { if (e.LeftButton != MouseButtonState.Pressed || dragged || (e.GetPosition(t) - start).Length < 6) return; dragged = true; DragDrop.DoDragDrop(t, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); };
            t.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (dragged) return; Close(); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); };
            t.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuHere().Header(Path.GetFileName(path)).Item("\uE8A7", "Open", () => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })).Item("\uE838", "Show in folder", () => WinTools.ShowInFolder(path)).Item("\uE7B8", "Put on the shelf", () => Shelf.Add(new[] { path })).Show(); };
        }
        // icons are there at once, pictures of photos, videos and PDFs follow
        Task.Run(() => { foreach (var p in pictures) { var img = p.Item2; var pic = ShellIcon.Thumb(p.Item1, 130); if (pic != null) App.UI.BeginInvoke(new Action(() => img.Source = pic)); } });
    }
    static DateTime When(FileSystemInfo f) { return f.LastWriteTime > f.CreationTime ? f.LastWriteTime : f.CreationTime; }
    internal static List<FileSystemInfo> Newest(string folder, int most)
    {
        try { return new DirectoryInfo(folder).EnumerateFileSystemInfos().Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !new[] { ".crdownload", ".tmp", ".part" }.Contains(f.Extension.ToLowerInvariant())).OrderByDescending(When).Take(most).ToList(); }
        catch (Exception e) { App.Log("folder: " + e.Message); return new List<FileSystemInfo>(); }
    }
}

// The Recycle Bin. Windows itself asks before anything is deleted for good.
static class Bin
{
    public const string Place = "shell:RecycleBinFolder";
    [StructLayout(LayoutKind.Sequential)] struct INFO { public int cbSize; public long size, items; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string root, ref INFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBinW(IntPtr owner, string root, uint flags);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OP { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr map; public string title; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref OP op);

    public static long Count { get { var i = new INFO { cbSize = Marshal.SizeOf(typeof(INFO)) }; return SHQueryRecycleBinW(null, ref i) == 0 ? i.items : 0; } }
    // when your folder in each drive's bin last got or lost a file: far cheaper to ask than the count, which goes through everything in it
    static readonly string mine = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
    internal static string Seen() { return string.Join("|", System.IO.DriveInfo.GetDrives().Where(d => d.DriveType == System.IO.DriveType.Fixed).Select(d => System.IO.Directory.GetLastWriteTimeUtc(d.Name + @"$Recycle.Bin\" + mine).Ticks)); }
    static void Work(Action a) { var t = new System.Threading.Thread(() => { try { a(); } catch (Exception e) { App.Log("bin: " + e.Message); } if (Changed != null) App.UI.BeginInvoke(Changed); }) { IsBackground = true }; t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); }
    public static event Action Changed;
    public static void Empty(string drive = null) { Work(() => SHEmptyRecycleBinW(IntPtr.Zero, drive, 0)); }   // 0: with Windows' own question
    // FO_DELETE, FOF_ALLOWUNDO: into the bin; FOF_WANTNUKEWARNING: asks when a file is too big for it and would be gone for good
    public static void Take(string[] files) { Do(3, files, null); }
    public static void Move(string[] files, string folder) { Do(1, files, folder); }   // FO_MOVE, with Windows' own questions; Ctrl+Z in Explorer undoes it
    static void Do(uint func, string[] files, string to) { Work(() => { var op = new OP { func = func, from = string.Join("\0", files) + "\0\0", to = to == null ? null : to + "\0\0", flags = 0x40 | 0x4000 }; int r = SHFileOperationW(ref op); if (r != 0) App.Log("files: " + r); }); }
}
