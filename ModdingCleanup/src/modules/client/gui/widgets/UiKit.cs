using System;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>Small helpers every hub tab uses to build rows (buttons with icons, hover texts, pagers).</summary>
public static class UiKit {
    public const double RowH = 26;

    public static CairoFont Font => UiScale.Font(CairoFont.WhiteSmallText());
    public static CairoFont Dim => UiScale.Font(CairoFont.WhiteSmallText().WithColor(new[] { 0.65, 0.65, 0.65, 1.0 }));

    public static CairoFont Colored(double[] color) => UiScale.Font(CairoFont.WhiteSmallText().WithColor(color));

    /// <summary>A game font made bigger or smaller by the player's interface scale.</summary>
    public static CairoFont Scaled(CairoFont font) => UiScale.Font(font);

    /// <summary>
    ///     Every element gets its own bounds object (a bounds object must not be shared between elements). The numbers
    ///     are design units; they are multiplied by the player's interface scale here (the title bar keeps its size).
    /// </summary>
    public static ElementBounds R(double x, double y, double w, double h) =>
        ElementBounds.Fixed(UiScale.S(x), UiScale.Y(y), UiScale.S(w), UiScale.S(h));

    /// <summary>
    ///     Small button. At the default scale this is the game's own small button; at another scale the same button with
    ///     a font of the matching size (the game's button font does not follow our scale by itself).
    /// </summary>
    public static GuiComposer Btn(this GuiComposer c, string text, ActionConsumable onClick, ElementBounds bounds,
        EnumButtonStyle style = EnumButtonStyle.Normal, string? key = null) =>
        UiScale.IsScaled
            ? c.AddButton(text, onClick, bounds, UiScale.Font(CairoFont.SmallButtonText()), style, key)
            : c.AddSmallButton(text, onClick, bounds, style, key);

    /// <summary>On/off switch of the design size (30 x 30) at the interface scale.</summary>
    public static GuiComposer Switch(this GuiComposer c, Action<bool> onToggle, double x, double y, string key) =>
        UiScale.IsScaled
            ? c.AddSwitch(onToggle, R(x, y, 30, 30), key, UiScale.S(30))
            : c.AddSwitch(onToggle, R(x, y, 30, 30), key);

    /// <summary>
    ///     The game's text elements (static text, dynamic text, tooltips) read "&lt;" and "&gt;" as markup tags and log a
    ///     client error for a lone one. Everything shown through them goes through this escape.
    /// </summary>
    public static string Esc(string? text) =>
        string.IsNullOrEmpty(text) ? "" : text.Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Static text (escaped).</summary>
    public static GuiComposer Txt(this GuiComposer c, string text, CairoFont font, ElementBounds bounds,
        string? key = null) => c.AddStaticText(Esc(text), font, bounds, key);

    /// <summary>Text that can be changed later with <see cref="SetDyn" /> (escaped).</summary>
    public static GuiComposer Dyn(this GuiComposer c, string text, CairoFont font, ElementBounds bounds, string key) =>
        c.AddDynamicText(Esc(text), font, bounds, key);

    /// <summary>Changes the text of a dynamic text element (escaped). Does nothing when it does not exist.</summary>
    public static void SetDyn(GuiComposer? c, string key, string text) =>
        c?.GetDynamicText(key)?.SetNewText(Esc(text));

    /// <summary>Tooltip over a rectangle. Empty text adds nothing.</summary>
    public static GuiComposer Hover(this GuiComposer c, string text, double x, double y, double w, double h,
        int width = 280) {
        if (text.Length == 0) return c;

        return c.AddHoverText(Esc(text), Font, width, R(x, y, w, h));
    }

    /// <summary>A button that shows only an icon; the tooltip tells what it does.</summary>
    public static GuiComposer IconButton(this GuiComposer c, double x, double y, double w, double h, IconKind icon,
        double[] color, string hover, ActionConsumable onClick, EnumButtonStyle style = EnumButtonStyle.Normal) {
        c.Btn("", onClick, R(x, y, w, h), style);
        c.AddIcon(icon, R(x + 3, y + 3, w - 6, h - 6), color);
        return c.Hover(hover, x, y, w, h);
    }

    /// <summary>A text button with a tooltip.</summary>
    public static GuiComposer TextButton(this GuiComposer c, double x, double y, double w, double h, string text,
        string hover, ActionConsumable onClick, EnumButtonStyle style = EnumButtonStyle.Normal) {
        c.Btn(text, onClick, R(x, y, w, h), style);
        return c.Hover(hover, x, y, w, h);
    }

    /// <summary>Text clipped to a maximum number of characters (the full text goes into a tooltip).</summary>
    public static string Clip(string text, int max) =>
        text.Length <= max ? text : text.Substring(0, Math.Max(1, max - 1)) + "…";

    /// <summary>Pager with a previous and a next button. <paramref name="go" /> gets the page delta (-1 / +1).</summary>
    public static GuiComposer Pager(this GuiComposer c, double x, double y, double w, string info,
        System.Func<int, bool> go) {
        c.Btn("<", () => go(-1), R(x, y, 44, 26));
        c.Txt(info, Font, R(x + 54, y + 4, w - 108, 22));
        c.Btn(">", () => go(1), R(x + w - 44, y, 44, 26));
        return c;
    }

    public static string Duration(long seconds) {
        TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (t.TotalHours >= 1) return $"{(int) t.TotalHours}h {t.Minutes}m";
        return t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds}s" : $"{t.Seconds}s";
    }

    /// <summary>Plain, bordered box (inset) for grouping controls.</summary>
    public static GuiComposer Box(this GuiComposer c, double x, double y, double w, double h) =>
        c.AddInset(R(x, y, w, h), 3, 0.45f);

    public static string T(string key, params object[] args) => Msg.T(key, args);
}
