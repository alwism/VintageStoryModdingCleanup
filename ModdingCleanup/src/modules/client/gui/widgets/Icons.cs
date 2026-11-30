using System;
using Cairo;
using ModdingCleanup.modules.client.esp;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.widgets;

public enum IconKind {
    Person,
    Gear,
    Pin,
    Block,
    Item,
    Check,
    Circle,
    Cross,
    Swap,
    Pencil,
    Plus,
    Minus,
    ArrowUp,
    ArrowDown,
    Trash,
    Refresh,
    Info,
    Warning,
    List,
    Play,
    Stop,
    Pause,
    Eye,
    Clock,
    Falx,
    Cube,
    Server,
    Monitor,
    Question,
    ArrowRight
}

/// <summary>
///     Small vector icons drawn with Cairo (the game ships no icon set for these). Every icon is drawn into a square
///     (or any rectangle, it uses the smaller side) with one color. Used for buttons, table cells and status marks.
/// </summary>
public static class Icons {
    public static readonly double[] White = { 0.92, 0.92, 0.92, 1 };
    public static readonly double[] Grey = { 0.55, 0.55, 0.55, 1 };
    public static readonly double[] Green = { 0.40, 0.80, 0.35, 1 };
    public static readonly double[] Red = { 0.90, 0.30, 0.25, 1 };
    public static readonly double[] Orange = { 1.00, 0.55, 0.10, 1 };
    public static readonly double[] Yellow = { 0.95, 0.85, 0.20, 1 };
    public static readonly double[] Blue = { 0.35, 0.60, 0.95, 1 };

    public static double[] Hex(string hex) => ColourHelper.ToDoubles(hex);

    /// <summary>Static icon inside the given bounds (add it AFTER the button it sits on).</summary>
    public static GuiComposer AddIcon(this GuiComposer c, IconKind kind, ElementBounds bounds, double[] color) =>
        c.AddStaticCustomDraw(bounds, (cr, _, b) => {
            Gfx.Begin(cr, b);
            Draw(cr, kind, Gfx.W(b), Gfx.H(b), color);
            Gfx.End(cr);
        });

    /// <summary>Draws one icon with its top-left corner at (x, y).</summary>
    public static void Draw(Context cr, IconKind kind, double w, double h, double[] color, double x, double y) {
        cr.Save();
        cr.Translate(x, y);
        Draw(cr, kind, w, h, color);
        cr.Restore();
    }

    /// <summary>Draws one icon into the rectangle 0,0 - w,h of the current transform.</summary>
    public static void Draw(Context cr, IconKind kind, double w, double h, double[] color) {
        double s = Math.Min(w, h);
        cr.NewPath(); // a path left over from an earlier draw would show up as a stray line
        cr.Save();
        cr.Translate((w - s) / 2, (h - s) / 2);
        cr.SetSourceRGBA(color[0], color[1], color[2], color.Length > 3 ? color[3] : 1);
        cr.LineWidth = Math.Max(1.5, s / 9);
        cr.LineCap = LineCap.Round;
        cr.LineJoin = LineJoin.Round;
        double m = s * 0.2; // margin
        double a = s - m; // far edge
        double mid = s / 2;

        switch (kind) {
            case IconKind.Person:
                cr.Arc(mid, s * 0.32, s * 0.17, 0, Math.PI * 2);
                cr.Fill();
                cr.MoveTo(m, a);
                cr.CurveTo(m, s * 0.5, a, s * 0.5, a, a);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.Gear: {
                cr.Arc(mid, mid, s * 0.24, 0, Math.PI * 2);
                cr.Stroke();
                for (int i = 0; i < 8; i++) {
                    double ang = i * Math.PI / 4;
                    cr.MoveTo(mid + Math.Cos(ang) * s * 0.30, mid + Math.Sin(ang) * s * 0.30);
                    cr.LineTo(mid + Math.Cos(ang) * s * 0.42, mid + Math.Sin(ang) * s * 0.42);
                    cr.Stroke();
                }

                cr.Arc(mid, mid, s * 0.08, 0, Math.PI * 2);
                cr.Fill();
                break;
            }

            case IconKind.Pin:
                cr.Arc(mid, s * 0.36, s * 0.20, 0, Math.PI * 2);
                cr.Fill();
                cr.MoveTo(mid - s * 0.14, s * 0.46);
                cr.LineTo(mid, s * 0.88);
                cr.LineTo(mid + s * 0.14, s * 0.46);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.Block:
                cr.Rectangle(m, m, a - m, a - m);
                cr.Stroke();
                cr.MoveTo(m, mid);
                cr.LineTo(a, mid);
                cr.MoveTo(mid, m);
                cr.LineTo(mid, a);
                cr.Stroke();
                break;

            case IconKind.Item: // a small bag
                cr.MoveTo(mid - s * 0.12, m);
                cr.LineTo(mid + s * 0.12, m);
                cr.Stroke();
                cr.MoveTo(mid - s * 0.12, m);
                cr.CurveTo(m, s * 0.42, m - s * 0.04, a, mid, a);
                cr.CurveTo(a + s * 0.04, a, a, s * 0.42, mid + s * 0.12, m);
                cr.Stroke();
                break;

            case IconKind.Check:
                cr.MoveTo(m, mid);
                cr.LineTo(s * 0.43, a - s * 0.05);
                cr.LineTo(a, m + s * 0.02);
                cr.Stroke();
                break;

            case IconKind.Circle:
                cr.SetDash(new[] { s * 0.12, s * 0.12 }, 0);
                cr.Arc(mid, mid, s * 0.30, 0, Math.PI * 2);
                cr.Stroke();
                break;

            case IconKind.Cross:
                cr.MoveTo(m, m);
                cr.LineTo(a, a);
                cr.MoveTo(a, m);
                cr.LineTo(m, a);
                cr.Stroke();
                break;

            case IconKind.Swap:
                cr.MoveTo(m, s * 0.38);
                cr.LineTo(a, s * 0.38);
                cr.LineTo(a - s * 0.14, s * 0.26);
                cr.MoveTo(a, s * 0.38);
                cr.LineTo(a - s * 0.14, s * 0.50);
                cr.MoveTo(a, s * 0.64);
                cr.LineTo(m, s * 0.64);
                cr.LineTo(m + s * 0.14, s * 0.52);
                cr.MoveTo(m, s * 0.64);
                cr.LineTo(m + s * 0.14, s * 0.76);
                cr.Stroke();
                break;

            case IconKind.Pencil:
                cr.MoveTo(m, a);
                cr.LineTo(m + s * 0.04, a - s * 0.18);
                cr.LineTo(a - s * 0.12, m + s * 0.04);
                cr.LineTo(a, m + s * 0.16);
                cr.LineTo(m + s * 0.18, a - s * 0.04);
                cr.ClosePath();
                cr.Stroke();
                break;

            case IconKind.Plus:
                cr.MoveTo(m, mid);
                cr.LineTo(a, mid);
                cr.MoveTo(mid, m);
                cr.LineTo(mid, a);
                cr.Stroke();
                break;

            case IconKind.Minus:
                cr.MoveTo(m, mid);
                cr.LineTo(a, mid);
                cr.Stroke();
                break;

            case IconKind.ArrowUp:
                cr.MoveTo(m, s * 0.62);
                cr.LineTo(mid, s * 0.34);
                cr.LineTo(a, s * 0.62);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.ArrowDown:
                cr.MoveTo(m, s * 0.38);
                cr.LineTo(mid, s * 0.66);
                cr.LineTo(a, s * 0.38);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.Trash:
                cr.MoveTo(m, m + s * 0.08);
                cr.LineTo(a, m + s * 0.08);
                cr.MoveTo(mid - s * 0.10, m + s * 0.08);
                cr.LineTo(mid - s * 0.10, m);
                cr.LineTo(mid + s * 0.10, m);
                cr.LineTo(mid + s * 0.10, m + s * 0.08);
                cr.MoveTo(m + s * 0.06, m + s * 0.08);
                cr.LineTo(m + s * 0.10, a);
                cr.LineTo(a - s * 0.10, a);
                cr.LineTo(a - s * 0.06, m + s * 0.08);
                cr.Stroke();
                break;

            case IconKind.Refresh:
                cr.Arc(mid, mid, s * 0.28, Math.PI * 0.2, Math.PI * 1.75);
                cr.Stroke();
                cr.MoveTo(mid + s * 0.28, mid - s * 0.28);
                cr.LineTo(mid + s * 0.30, mid - s * 0.02);
                cr.LineTo(mid + s * 0.04, mid - s * 0.12);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.Info:
                cr.Arc(mid, mid, s * 0.36, 0, Math.PI * 2);
                cr.Stroke();
                cr.Arc(mid, s * 0.32, s * 0.045, 0, Math.PI * 2);
                cr.Fill();
                cr.MoveTo(mid, s * 0.45);
                cr.LineTo(mid, s * 0.70);
                cr.Stroke();
                break;

            case IconKind.Warning:
                cr.MoveTo(mid, m * 0.8);
                cr.LineTo(a + s * 0.05, a);
                cr.LineTo(m - s * 0.05, a);
                cr.ClosePath();
                cr.Stroke();
                cr.MoveTo(mid, s * 0.40);
                cr.LineTo(mid, s * 0.60);
                cr.Stroke();
                cr.Arc(mid, s * 0.71, s * 0.03, 0, Math.PI * 2);
                cr.Fill();
                break;

            case IconKind.List:
                for (int i = 0; i < 3; i++) {
                    double y = s * (0.30 + i * 0.20);
                    cr.Arc(m + s * 0.03, y, s * 0.03, 0, Math.PI * 2);
                    cr.Fill();
                    cr.MoveTo(m + s * 0.16, y);
                    cr.LineTo(a, y);
                    cr.Stroke();
                }

                break;

            case IconKind.Play:
                cr.MoveTo(m + s * 0.06, m);
                cr.LineTo(a, mid);
                cr.LineTo(m + s * 0.06, a);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.Stop:
                cr.Rectangle(m, m, a - m, a - m);
                cr.Fill();
                break;

            case IconKind.Pause:
                cr.Rectangle(m + s * 0.02, m, s * 0.17, a - m);
                cr.Rectangle(a - s * 0.19, m, s * 0.17, a - m);
                cr.Fill();
                break;

            case IconKind.Clock:
                cr.Arc(mid, mid, s * 0.36, 0, Math.PI * 2);
                cr.Stroke();
                cr.MoveTo(mid, mid - s * 0.22);
                cr.LineTo(mid, mid);
                cr.LineTo(mid + s * 0.16, mid + s * 0.10);
                cr.Stroke();
                break;

            case IconKind.Eye:
                cr.MoveTo(m - s * 0.08, mid);
                cr.CurveTo(s * 0.35, m, s * 0.65, m, a + s * 0.08, mid);
                cr.CurveTo(s * 0.65, a, s * 0.35, a, m - s * 0.08, mid);
                cr.Stroke();
                cr.Arc(mid, mid, s * 0.09, 0, Math.PI * 2);
                cr.Fill();
                break;

            case IconKind.Falx: // curved blade on a short handle (item marker)
                cr.MoveTo(s * 0.20, s * 0.86);
                cr.LineTo(s * 0.42, s * 0.60);
                cr.Stroke();
                cr.MoveTo(s * 0.34, s * 0.62);
                cr.CurveTo(s * 0.18, s * 0.28, s * 0.50, s * 0.06, s * 0.88, s * 0.20);
                cr.CurveTo(s * 0.62, s * 0.24, s * 0.50, s * 0.40, s * 0.52, s * 0.66);
                cr.ClosePath();
                cr.Fill();
                break;

            case IconKind.Cube: // small isometric cube (block marker)
                cr.MoveTo(mid, s * 0.10);
                cr.LineTo(s * 0.88, s * 0.30);
                cr.LineTo(s * 0.88, s * 0.70);
                cr.LineTo(mid, s * 0.90);
                cr.LineTo(s * 0.12, s * 0.70);
                cr.LineTo(s * 0.12, s * 0.30);
                cr.ClosePath();
                cr.Stroke();
                cr.MoveTo(s * 0.12, s * 0.30);
                cr.LineTo(mid, s * 0.50);
                cr.LineTo(s * 0.88, s * 0.30);
                cr.MoveTo(mid, s * 0.50);
                cr.LineTo(mid, s * 0.90);
                cr.Stroke();
                break;

            case IconKind.Server: // two stacked boxes with a light each
                for (int i = 0; i < 2; i++) {
                    double top = s * (0.14 + i * 0.38);
                    cr.Rectangle(s * 0.14, top, s * 0.72, s * 0.30);
                    cr.Stroke();
                    cr.Arc(s * 0.28, top + s * 0.15, s * 0.04, 0, Math.PI * 2);
                    cr.Fill();
                }

                cr.MoveTo(mid, s * 0.88);
                cr.LineTo(mid, s * 0.94);
                cr.Stroke();
                break;

            case IconKind.Monitor: // screen on a foot (this computer)
                cr.Rectangle(s * 0.10, s * 0.16, s * 0.80, s * 0.54);
                cr.Stroke();
                cr.MoveTo(mid, s * 0.70);
                cr.LineTo(mid, s * 0.84);
                cr.MoveTo(s * 0.30, s * 0.86);
                cr.LineTo(s * 0.70, s * 0.86);
                cr.Stroke();
                break;

            case IconKind.ArrowRight:
                cr.MoveTo(s * 0.10, mid);
                cr.LineTo(s * 0.80, mid);
                cr.Stroke();
                cr.MoveTo(s * 0.58, s * 0.28);
                cr.LineTo(s * 0.88, mid);
                cr.LineTo(s * 0.58, s * 0.72);
                cr.Stroke();
                break;

            case IconKind.Question:
                cr.Arc(mid, s * 0.34, s * 0.20, Math.PI, Math.PI * 2.6);
                cr.LineTo(mid, s * 0.60);
                cr.Stroke();
                cr.Arc(mid, s * 0.82, s * 0.05, 0, Math.PI * 2);
                cr.Fill();
                break;
        }

        cr.NewPath();
        cr.Restore();
    }
}
