using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     Drawing helpers for every custom-drawn element of the hub. Two things matter here:
///     (1) all static custom draws of one dialog are painted into ONE shared Cairo context, so a path that one draw
///     leaves behind (the current point after a text, an unfinished shape) becomes a stray line in the next draw.
///     Every helper therefore starts and ends with a clean path.
///     (2) Coordinates in a custom draw are in "fixed" units (the numbers given to ElementBounds.Fixed); the helper
///     scales the context with the GUI scale so the drawing matches the elements around it at every GUI scale.
/// </summary>
public static class Gfx {
    /// <summary>Pixels per fixed unit: the game's GUI scale times the player's own scale (<see cref="UiScale" />).</summary>
    public static double Scale => Math.Max(0.1, RuntimeEnv.GUIScale) * UiScale.Current;

    /// <summary>Start of a STATIC custom draw: origin = top-left of the element, fixed units.</summary>
    public static void Begin(Context cr, ElementBounds bounds) {
        cr.NewPath();
        cr.Save();
        cr.Translate(bounds.drawX, bounds.drawY);
        cr.Scale(Scale, Scale);
    }

    /// <summary>Start of a DYNAMIC custom draw (its surface starts at the element's corner): fixed units.</summary>
    public static void BeginDynamic(Context cr) {
        cr.NewPath();
        cr.Save();
        cr.Scale(Scale, Scale);
    }

    public static void End(Context cr) {
        cr.NewPath();
        cr.Restore();
    }

    /// <summary>Width of an element in fixed units (use instead of InnerWidth inside Begin/End).</summary>
    public static double W(ElementBounds bounds) => bounds.InnerWidth / Scale;

    public static double H(ElementBounds bounds) => bounds.InnerHeight / Scale;

    // ------------------------------------------------------------------ text

    /// <summary>The font as the scaled context needs it (the font scales itself with the GUI scale, the context does too).</summary>
    private static CairoFont Fit(CairoFont font) {
        double s = Scale;
        return Math.Abs(s - 1) < 0.0001 ? font : font.Clone().WithFontSize((float) (font.UnscaledFontsize / s));
    }

    /// <summary>Width of a text in fixed units.</summary>
    public static double Width(CairoFont font, string text) =>
        text.Length == 0 ? 0 : Fit(font).GetTextExtents(text).XAdvance;

    /// <summary>Height of one line of the font (ascent + descent) in fixed units.</summary>
    public static double LineHeight(CairoFont font) {
        FontExtents fe = Fit(font).GetFontExtents();
        return fe.Ascent + fe.Descent;
    }

    /// <summary>The text cut to a pixel width, with "..." when something was removed.</summary>
    public static string Cut(CairoFont font, string text, double maxWidth) {
        if (text.Length == 0 || Width(font, text) <= maxWidth) return text;

        int lo = 0, hi = text.Length;
        while (lo < hi) {
            int mid = (lo + hi + 1) / 2;
            if (Width(font, text.Substring(0, mid) + "...") <= maxWidth) lo = mid;
            else hi = mid - 1;
        }

        return lo == 0 ? "..." : text.Substring(0, lo) + "...";
    }

    /// <summary>Text with its top edge at y (left aligned).</summary>
    public static void Text(Context cr, CairoFont font, string text, double x, double y) {
        if (text.Length == 0) return;

        CairoFont f = Fit(font);
        FontExtents fe = f.GetFontExtents();
        Show(cr, f, text, x, y + fe.Ascent);
    }

    /// <summary>Text vertically centered on cy.</summary>
    public static void TextMid(Context cr, CairoFont font, string text, double x, double cy) {
        if (text.Length == 0) return;

        CairoFont f = Fit(font);
        FontExtents fe = f.GetFontExtents();
        Show(cr, f, text, x, cy - (fe.Ascent + fe.Descent) / 2 + fe.Ascent);
    }

    /// <summary>Text cut to maxWidth, vertically centered on cy.</summary>
    public static void TextCell(Context cr, CairoFont font, string text, double x, double cy, double maxWidth) =>
        TextMid(cr, font, Cut(font, text, maxWidth), x, cy);

    private static void Show(Context cr, CairoFont f, string text, double x, double baseline) {
        cr.NewPath();
        cr.Save();
        // soft shadow so the text stays readable on the light parts of the dialog texture
        f.SetupContext(cr);
        cr.SetSourceRGBA(0, 0, 0, 0.40);
        cr.MoveTo(x + 1, baseline + 1);
        cr.ShowText(text);
        cr.NewPath();
        f.SetupContext(cr);
        cr.MoveTo(x, baseline);
        cr.ShowText(text);
        cr.NewPath();
        cr.Restore();
    }

    // ------------------------------------------------------------------ shapes

    public static void Rect(Context cr, double x, double y, double w, double h, double[] rgba) {
        cr.NewPath();
        cr.SetSourceRGBA(rgba[0], rgba[1], rgba[2], rgba.Length > 3 ? rgba[3] : 1);
        cr.Rectangle(x, y, w, h);
        cr.Fill();
        cr.NewPath();
    }

    /// <summary>Rounded rectangle path (not filled).</summary>
    public static void RoundRect(Context cr, double x, double y, double w, double h, double r) {
        cr.NewPath();
        cr.MoveTo(x + r, y);
        cr.LineTo(x + w - r, y);
        cr.Arc(x + w - r, y + r, r, -Math.PI / 2, 0);
        cr.LineTo(x + w, y + h - r);
        cr.Arc(x + w - r, y + h - r, r, 0, Math.PI / 2);
        cr.LineTo(x + r, y + h);
        cr.Arc(x + r, y + h - r, r, Math.PI / 2, Math.PI);
        cr.LineTo(x, y + r);
        cr.Arc(x + r, y + r, r, Math.PI, Math.PI * 1.5);
        cr.ClosePath();
    }
}
