using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// The big search capsule in the middle of the screen: it widens as you type. Apps, recent files, sums of units, then the web.
class SearchPanel : DropPanel
{
    const double Small = 420, Big = 640;
    readonly TextBox box; readonly StackPanel list = new StackPanel { Width = Big }; readonly Border capsule; readonly List<Action> acts = new List<Action>(); int at; bool wide;
    // Reading the app list and the recent files takes a moment, so it happens beside the window; until it is done the lists of last time are used.
    static List<AppCatalog.Entry> apps; static List<string> recent; System.Threading.Thread load;
    void Load()
    {
        load = new System.Threading.Thread(() => { try { apps = AppCatalog.All(); recent = AppCatalog.RecentFiles(40); } catch (Exception e) { App.Log("search lists: " + e.Message); } Dispatcher.BeginInvoke(new Action(() => { load = null; if (IsLoaded && at == 0) Fill(); })); });
        load.SetApartmentState(System.Threading.ApartmentState.STA); load.IsBackground = true; load.Start();
    }
    void Ready() { var l = load; if (apps != null && recent != null || l == null) return; l.Join(3000); Fill(); }   // Enter right after the very first letters

    public SearchPanel() : base(Big + 96)
    {
        Top = Scr.T + Scr.H * .24;
        ((Border)Content).Background = Brushes.Transparent; ((Border)Content).BorderThickness = new Thickness(0);
        box = new TextBox { FontSize = 20, Background = Brushes.Transparent, Foreground = UI.White, CaretBrush = UI.White, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(box, "Search, or say what to do");
        var hint = UI.Text("Search, or say what to do", 20, UI.Grey, FontWeights.Normal); hint.VerticalAlignment = VerticalAlignment.Center; hint.Margin = new Thickness(3, 0, 0, 1); hint.IsHitTestVisible = false;
        var g = UI.Glyph("\uE721", 20, UI.Accent); g.Margin = new Thickness(22, 0, 14, 0); var row = new DockPanel(); row.Children.Add(g); row.Children.Add(new Grid { Children = { hint, box }, Margin = new Thickness(0, 0, 20, 0) });
        capsule = new Border { Width = Small, Height = 60, CornerRadius = new CornerRadius(30), Background = UI.Panel, BorderBrush = UI.B(0x33FFFFFF), BorderThickness = new Thickness(1), Child = row };
        Body.Children.Add(capsule);
        Body.Children.Add(new Border { Child = list });
        box.TextChanged += (s, e) => { hint.Visibility = box.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; Widen(box.Text.Length > 0); Fill(); };
        Load(); Closed += (s, e) => Words.Quiet();
        box.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter) Ready();
            if (e.Key == Key.Enter && at < acts.Count) { e.Handled = true; if (acts[at] == null) return; Close(); acts[at](); e.Handled = true; }
            if ((e.Key == Key.Down || e.Key == Key.Up) && acts.Count > 0) { at = (at + (e.Key == Key.Down ? 1 : acts.Count - 1)) % acts.Count; Mark(); e.Handled = true; }
        };
        Loaded += (s, e) => { Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); box.Focus(); };
    }

    void Widen(bool on)
    {
        if (on == wide) return; wide = on;
        capsule.BeginAnimation(WidthProperty, new DoubleAnimation(on ? Big : Small, TimeSpan.FromMilliseconds(340)) { EasingFunction = Motions.Ease(new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut }) });
    }

    internal static IEnumerable<AppCatalog.Entry> Apps(IEnumerable<AppCatalog.Entry> all, string q)
    {
        return all.Where(a => a.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(a => a.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1).ThenBy(a => a.Name);
    }

    void Fill()
    {
        list.Children.Clear(); acts.Clear(); at = 0; string q = box.Text.Trim(); if (q.Length == 0) return;
        var card = new StackPanel(); list.Children.Add(new Border { Background = UI.Panel, CornerRadius = new CornerRadius(26), BorderBrush = UI.B(0x22FFFFFF), BorderThickness = new Thickness(1), Padding = new Thickness(10), Margin = new Thickness(0, 10, 0, 0), Child = card });
        foreach (var o in Orders.Read(q, () => { if (IsLoaded && box.Text.Trim() == q) Fill(); })) Row(card, null, o.Glyph, o.Text, o.Kind, o.Act, o.Emoji);
        if (q[0] == ';') { Mark(); return; }   // your saved texts: nothing of them goes to a web search
        foreach (var a in Apps(apps ?? new List<AppCatalog.Entry>(), q).Take(6)) { string key = a.Key; Row(card, key, null, a.Name, "App", () => AppId.Launch(key)); }
        string low = q.ToLowerInvariant(); if (!Outputs.Meant(low)) foreach (var o in Outputs.Read(low)) Row(card, null, o.Glyph, o.Text, o.Kind, o.Act);
        foreach (var f in (recent ?? new List<string>()).Where(f => Path.GetFileName(f).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(3)) { string p = f; Row(card, p, null, Path.GetFileName(p), "Recent file", () => AppId.Launch(p)); }
        Row(card, null, "\uE8B7", "Search files for \u201C" + q + "\u201D", "File Explorer", () => AppId.Launch("search-ms:query=" + Uri.EscapeDataString(q)));
        Row(card, null, "\uE774", "Search the web for \u201C" + q + "\u201D", "Google", () => AppId.Launch("https://www.google.com/search?q=" + Uri.EscapeDataString(q)));
        Mark();
    }
    void Row(StackPanel card, string iconOf, string glyph, string text, string kind, Action act, int emoji = 0)
    {
        var d = new DockPanel { Margin = new Thickness(12, 8, 12, 8) }; UIElement pic;
        if (emoji != 0) pic = Emoji.Picture(emoji, 26); else if (glyph != null) pic = UI.Glyph(glyph, 18, UI.Accent);
        else { var img = new Image(); Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => { if (img.IsLoaded) img.Source = ShellIcon.Get(iconOf, 56); })); pic = img; }
        var slot = new Border { Width = 28, Height = 28, Child = pic, Margin = new Thickness(0, 0, 12, 0) }; d.Children.Add(slot);
        var k = UI.Text(kind, 12, UI.Grey, FontWeights.Normal); k.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(k, Dock.Right); d.Children.Add(k);
        var t = UI.Text(text, 14.5, UI.White, FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(t);
        acts.Add(act); card.Children.Add(new Border { CornerRadius = new CornerRadius(14), Child = UI.Clickable(d, 14, () => { if (act == null) return; Close(); act(); }, null) });
    }
    void Mark()
    {
        var card = (StackPanel)((Border)list.Children[0]).Child; for (int i = 0; i < card.Children.Count; i++) ((Border)card.Children[i]).Background = i == at ? UI.Tile : Brushes.Transparent;
    }
    public void Say(string q) { box.Text = q; box.CaretIndex = q.Length; }
    internal void Try(string q) { box.Text = q; Ready(); capsule.BeginAnimation(WidthProperty, null); capsule.Width = Big; }   // for the pictures --render makes
}
