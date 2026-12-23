using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

// The pages of the settings: one column in a normal window, two when there is room, such as in full screen. A heading and what belongs to it stay together, and the order is kept: down the left side, then down the right.
class Spread : StackPanel
{
    const double Gap = 30, Two = 1100, One = 860, Most = 1640; int cut = -1, count; double cutFor;   // cut: the first part of the right column
    // where to cut so that both columns are about as long
    internal static int Cut(IList<double> parts) { double all = parts.Sum(), left = 0, best = double.MaxValue; int at = parts.Count; for (int i = 1; i < parts.Count; i++) { left += parts[i - 1]; double most = Math.Max(left, all - left); if (most < best - .5) { best = most; at = i; } } return at; }
    List<List<UIElement>> Parts(out int top)
    {
        var l = InternalChildren.Cast<UIElement>().ToList(); top = Math.Min(2, l.Count); var parts = new List<List<UIElement>>(); bool heads = l.Skip(top).Count(x => Set.IsHead(x)) > 1; foreach (var x in l.Skip(top)) { if (parts.Count == 0 || !heads || Set.IsHead(x)) parts.Add(new List<UIElement>()); parts[parts.Count - 1].Add(x); } return parts;
    }
    bool Wide(double w, int parts) { return w >= Two && parts > 1; }
    protected override Size MeasureOverride(Size room)
    {
        if (double.IsInfinity(room.Width)) return base.MeasureOverride(room); int top; var parts = Parts(out top); double w = Math.Min(room.Width, Most), h = 0; bool two = Wide(room.Width, parts.Count); double col = two ? (w - Gap) / 2 : Math.Min(One, room.Width); for (int i = 0; i < top; i++) { InternalChildren[i].Measure(new Size(two ? w : col, double.PositiveInfinity)); h += InternalChildren[i].DesiredSize.Height; } var sizes = parts.Select(p => p.Sum(x => { x.Measure(new Size(col, double.PositiveInfinity)); return x.DesiredSize.Height; })).ToList();
        if (!two) { cut = -1; return new Size(room.Width, h + sizes.Sum()); } int n = InternalChildren.Count; double a = cut < 0 ? 0 : sizes.Take(cut).Sum(), all = sizes.Sum(); if (cut < 0 || cut >= parts.Count || n != count || Math.Abs(cutFor - room.Width) > 1 || Math.Max(a, all - a) > all * .72) { cut = Cut(sizes); count = n; cutFor = room.Width; a = sizes.Take(cut).Sum(); }   // a row that opens does not send the others across
        return new Size(room.Width, h + Math.Max(a, all - a));
    }
    protected override Size ArrangeOverride(Size room)
    {
        int top; var parts = Parts(out top); bool two = cut > 0; double w = two ? Math.Min(room.Width, Most) : Math.Min(One, room.Width), x = Math.Floor((room.Width - w) / 2), col = two ? (w - Gap) / 2 : w, y = 0; Action<UIElement, double, double, double> put = (e, ex, ey, ew) => e.Arrange(new Rect(ex, ey, ew, e.DesiredSize.Height)); for (int i = 0; i < top; i++) { put(InternalChildren[i], x, y, w); y += InternalChildren[i].DesiredSize.Height; } double l = y, r = y; for (int i = 0; i < parts.Count; i++) foreach (var e in parts[i]) if (!two || i < cut) { put(e, x, l, col); l += e.DesiredSize.Height; } else { put(e, x + col + Gap, r, col); r += e.DesiredSize.Height; } return room;
    }
}
