using System;
using ModdingCleanup.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     The player's own interface scale for this mod's windows, on top of the game's GUI scale. Every size that goes
///     through <see cref="UiKit.R" /> / <c>CleanupDialog.R</c> (bounds) and every font made by <see cref="UiKit.Font" />
///     is multiplied by <see cref="Current" />, and the custom draws scale their context with it (see <see cref="Gfx" />),
///     so a whole window gets smaller or bigger as one piece.
///     The value comes from the client config (<c>Ui.Scale</c>); with <c>Ui.AutoFit</c> it is reduced when the window
///     would not fit the screen. It is recalculated whenever a dialog is built (and so after "Save and apply").
/// </summary>
public static class UiScale {
    /// <summary>Height of the title bar. Content below it scales, the bar itself does not.</summary>
    public const double TitleH = 35;

    /// <summary>Size (fixed units, incl. frame) of the biggest window; used to decide whether it fits the screen.</summary>
    private const double RefWidth = 800;

    private const double RefHeight = 660;

    public static double Current { get; private set; } = 1;

    /// <summary>True when sizes differ from the unscaled design (then the default widgets are replaced by scaled ones).</summary>
    public static bool IsScaled => Math.Abs(Current - 1) > 0.004;

    /// <summary>Recalculates <see cref="Current" /> from the client config and the screen size.</summary>
    public static void Update(ClientContext ctx) {
        UiSettings ui = ctx.Config.Current.Ui;
        double u = Math.Clamp(ui.Scale, 0.5, 1.5);
        if (ui.AutoFit) {
            double g = Math.Max(0.1, RuntimeEnv.GUIScale);
            int fw = ctx.Capi.Render.FrameWidth;
            int fh = ctx.Capi.Render.FrameHeight;
            if (fw > 0 && fh > 0) u = Math.Min(u, Math.Min(fw * 0.96 / (RefWidth * g), fh * 0.94 / (RefHeight * g)));
        }

        u = Math.Round(Math.Clamp(u, 0.4, 1.5), 2);
        Current = Math.Abs(u - 1) < 0.01 ? 1 : u;
    }

    public static double S(double value) => value * Current;

    /// <summary>A y position inside a dialog: the part below the title bar scales, the bar's own height does not.</summary>
    public static double Y(double y) => y <= TitleH ? y : TitleH + (y - TitleH) * Current;

    /// <summary>The font with its size multiplied by the scale (fonts are created fresh per call, so this may change it).</summary>
    public static CairoFont Font(CairoFont font) =>
        IsScaled ? font.WithFontSize((float) (font.UnscaledFontsize * Current)) : font;
}
