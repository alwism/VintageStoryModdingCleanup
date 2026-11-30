using System;
using Cairo;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     A row of tabs drawn as ONE custom element, with its own hit test. The dialog forwards mouse clicks to
///     <see cref="HitTest" />. The selected tab is raised and merges with the line under the strip; the others sit lower
///     and are dimmed. Text is vertically centered from the font metrics, tabs have no bottom edge.
/// </summary>
public sealed class TabStrip {
    private static readonly double[] Line = { 0.62, 0.50, 0.32, 0.95 };
    private static readonly double[] FillActive = { 0.45, 0.33, 0.18, 1 };
    private static readonly double[] FillIdle = { 0.17, 0.13, 0.09, 0.95 };
    private static readonly double[] TextIdle = { 0.80, 0.76, 0.70, 1 };

    private readonly double _gap;
    private readonly double _height;
    private readonly IconKind?[] _icons;
    private readonly string[] _labels;
    private readonly double _tabW;
    private readonly double _width;

    public TabStrip(string[] labels, IconKind?[] icons, double width, double height, double tabWidth, double gap) {
        _labels = labels;
        _icons = icons;
        _width = width;
        _height = height;
        _tabW = tabWidth;
        _gap = gap;
    }

    public int Selected { get; set; }

    /// <summary>Bounds of the strip (null until <see cref="Add" /> ran).</summary>
    public ElementBounds? Bounds { get; private set; }

    /// <summary>Adds the strip to the composer. The bounds object is created here, one per build.</summary>
    public void Add(GuiComposer c, double x, double y) {
        Bounds = UiKit.R(x, y, _width, _height);
        c.AddStaticCustomDraw(Bounds, Draw);
    }

    /// <summary>Index of the tab under the mouse (screen pixels), or -1.</summary>
    public int HitTest(double mouseX, double mouseY) {
        ElementBounds? b = Bounds;
        if (b == null || !b.PointInside((int) mouseX, (int) mouseY)) return -1;

        double s = Gfx.Scale;
        double local = (mouseX - b.absX) / s;
        int index = (int) Math.Floor(local / (_tabW + _gap));
        if (index < 0 || index >= _labels.Length) return -1;

        return local - index * (_tabW + _gap) <= _tabW ? index : -1;
    }

    private void Draw(Context cr, ImageSurface surface, ElementBounds bounds) {
        Gfx.Begin(cr, bounds);
        bool big = _height >= 32;
        double radius = big ? 7 : 5;
        Gfx.Rect(cr, 0, _height - 2, _width, 2, Line);

        CairoFont idleFont = UiKit.Colored(TextIdle);
        CairoFont activeFont = UiKit.Font;

        for (int i = 0; i < _labels.Length; i++) {
            bool active = i == Selected;
            double x = i * (_tabW + _gap);
            double top = active ? 0 : 4;
            double bottom = active ? _height : _height - 2;

            // body (no bottom edge: the open path is closed implicitly for the fill, the stroke leaves it open)
            cr.NewPath();
            cr.MoveTo(x, bottom);
            cr.LineTo(x, top + radius);
            cr.Arc(x + radius, top + radius, radius, Math.PI, Math.PI * 1.5);
            cr.LineTo(x + _tabW - radius, top);
            cr.Arc(x + _tabW - radius, top + radius, radius, Math.PI * 1.5, Math.PI * 2);
            cr.LineTo(x + _tabW, bottom);
            double[] fill = active ? FillActive : FillIdle;
            cr.SetSourceRGBA(fill[0], fill[1], fill[2], fill[3]);
            cr.FillPreserve();
            cr.SetSourceRGBA(Line[0], Line[1], Line[2], Line[3]);
            cr.LineWidth = 1.5;
            cr.Stroke();
            cr.NewPath();

            double cy = top + (bottom - top) / 2 - (active ? 0 : 0.5);
            double textX = x + 10;
            if (_icons[i] is { } icon) {
                double size = big ? 18 : 14;
                Icons.Draw(cr, icon, size, size, active ? Icons.White : Icons.Grey, x + 10, cy - size / 2);
                textX = x + 10 + size + 8;
            }

            string label = Gfx.Cut(active ? activeFont : idleFont, _labels[i], x + _tabW - 6 - textX);
            Gfx.TextMid(cr, active ? activeFont : idleFont, label, textX, cy);
        }

        Gfx.End(cr);
    }
}
