using System;
using System.Collections.Generic;
using System.Globalization;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     Form controls of the config and ESP tabs: number selector (- / value / +), choice selector and color picker.
///     Controls cannot be given a value before the dialog is composed, so each one registers the action that sets its
///     start value in <paramref name="post" />; the tab runs those right after Compose.
/// </summary>
public static class FormWidgets {
    public const double NumberWidth = 168;

    /// <summary>Number selector: [-] [value] [+]. Typing is allowed; the buttons step and clamp to min/max.</summary>
    public static GuiComposer AddNumber(this GuiComposer c, List<Action<GuiComposer>> post, string key, double x,
        double y, string value, double min, double max, double step, bool isDouble, Action<string> changed) {
        string current = value;

        bool Step(double delta) {
            double parsed = double.TryParse(current, NumberStyles.Float, CultureInfo.InvariantCulture, out double p)
                ? p
                : min;
            double next = Math.Clamp(Math.Round(parsed + delta, 3), min, max);
            current = isDouble
                ? next.ToString("0.###", CultureInfo.InvariantCulture)
                : ((long) Math.Round(next)).ToString(CultureInfo.InvariantCulture);
            c.GetNumberInput(key)?.SetValue(current);
            changed(current);
            return true;
        }

        c.Btn("", () => Step(-step), UiKit.R(x, y, 30, 28));
        c.AddIcon(IconKind.Minus, UiKit.R(x + 5, y + 5, 20, 18), Icons.White);
        c.AddNumberInput(UiKit.R(x + 34, y, 100, 28), t => {
            current = t.Trim();
            changed(current);
        }, UiKit.Font, key);
        c.Btn("", () => Step(step), UiKit.R(x + 138, y, 30, 28));
        c.AddIcon(IconKind.Plus, UiKit.R(x + 143, y + 5, 20, 18), Icons.White);
        post.Add(composer => composer.GetNumberInput(key)?.SetValue(value));
        return c;
    }

    /// <summary>Choice selector (drop-down). <paramref name="values" /> are the stored ids, <paramref name="names" /> the translated texts.</summary>
    public static GuiComposer AddChoice(this GuiComposer c, string key, double x, double y, double w,
        string[] values, string[] names, string current, Action<string> changed) {
        int index = Math.Max(0, Array.IndexOf(values, current));
        return c.AddDropDown(values, names, index, (code, _) => changed(code), UiKit.R(x, y, w, 28), key);
    }

    /// <summary>
    ///     Color picker: swatch with live preview, hex box and red / green / blue sliders. Value format "#RRGGBB"
    ///     (an existing alpha part is kept).
    /// </summary>
    public static GuiComposer AddColor(this GuiComposer c, List<Action<GuiComposer>> post, string key, double x,
        double y, string hex, Action<string> changed) {
        var state = new ColorState(hex);
        string swatchKey = key + "-swatch";
        string hexKey = key + "-hex";

        c.AddDynamicCustomDraw(UiKit.R(x, y, 44, 28), (cr, _, _) => {
            Gfx.BeginDynamic(cr);
            Gfx.Rect(cr, 0, 0, 44, 28, new[] { 0.1, 0.1, 0.1, 1.0 });
            double[] rgb = state.Rgb;
            Gfx.Rect(cr, 2, 2, 40, 24, new[] { rgb[0], rgb[1], rgb[2], 1.0 });
            Gfx.End(cr);
        }, swatchKey);

        c.AddTextInput(UiKit.R(x + 52, y, 110, 28), t => {
            if (!state.TryParse(t.Trim())) return;

            Refresh(c, state, key);
            changed(state.Hex);
        }, UiKit.Font, hexKey);

        string[] names = { Msg.T("color-red"), Msg.T("color-green"), Msg.T("color-blue") };
        for (int i = 0; i < 3; i++) {
            int channel = i;
            double sx = x + 176 + i * 104;
            string hoverKey = key + "-h" + i;
            c.Txt("RGB"[i].ToString(), UiKit.Font, UiKit.R(sx, y + 4, 14, 22));
            c.AddSlider(value => {
                state.SetChannel(channel, value);
                Refresh(c, state, key, true);
                // tooltip: the channel's name and its value, e.g. "Red (128)"
                c.GetHoverText(hoverKey)?.SetNewText(UiKit.Esc($"{names[channel]} ({state.Channel(channel)})"));
                changed(state.Hex);
                return true;
            }, UiKit.R(sx + 16, y + 4, 80, 20), key + "-s" + i);
            c.AddHoverText(UiKit.Esc($"{names[i]} ({state.Channel(i)})"), UiKit.Font, 160,
                UiKit.R(sx, y + 4, 96, 22), hoverKey);
        }

        post.Add(composer => {
            composer.GetTextInput(hexKey)?.SetValue(state.Hex);
            for (int i = 0; i < 3; i++)
                composer.GetSlider(key + "-s" + i)?.SetValues(state.Channel(i), 0, 255, 1, "");
        });
        return c;
    }

    private static void Refresh(GuiComposer c, ColorState state, string key, bool fromSlider = false) {
        (c.GetElement(key + "-swatch") as GuiElementCustomDraw)?.Redraw();
        if (fromSlider) c.GetTextInput(key + "-hex")?.SetValue(state.Hex);
        else
            for (int i = 0; i < 3; i++)
                c.GetSlider(key + "-s" + i)?.SetValues(state.Channel(i), 0, 255, 1, "");
    }

    private sealed class ColorState {
        private readonly int[] _rgb = { 255, 255, 255 };
        private string _alpha = "";

        public ColorState(string hex) {
            TryParse(hex);
        }

        public double[] Rgb => new[] { _rgb[0] / 255.0, _rgb[1] / 255.0, _rgb[2] / 255.0 };

        public string Hex => $"#{_rgb[0]:X2}{_rgb[1]:X2}{_rgb[2]:X2}{_alpha}";

        public int Channel(int i) => _rgb[i];

        public void SetChannel(int i, int value) => _rgb[i] = Math.Clamp(value, 0, 255);

        public bool TryParse(string text) {
            string h = text.TrimStart('#');
            if (h.Length != 6 && h.Length != 8) return false;
            if (!int.TryParse(h.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
                return false;

            _rgb[0] = rgb >> 16 & 255;
            _rgb[1] = rgb >> 8 & 255;
            _rgb[2] = rgb & 255;
            _alpha = h.Length == 8 ? h.Substring(6, 2).ToUpperInvariant() : "";
            return true;
        }
    }
}
