using System;
using System.Globalization;

namespace ModdingCleanup.modules.client.esp;

public static class ColourHelper {
    /*
     * Convert Hex colour to Float colour
     */
    public static double[] ToDoubles(string hex) {
        try {
            string h = hex.TrimStart('#');
            double r = int.Parse(h.Substring(0, 2), NumberStyles.HexNumber) / 255.0;
            double g = int.Parse(h.Substring(2, 2), NumberStyles.HexNumber) / 255.0;
            double b = int.Parse(h.Substring(4, 2), NumberStyles.HexNumber) / 255.0;
            double a = h.Length >= 8 ? int.Parse(h.Substring(6, 2), NumberStyles.HexNumber) / 255.0 : 1.0;
            return new[] {
                r, g, b, a
            };
        } catch (Exception) {
            return new[] {
                1.0, 1.0, 1.0, 1.0
            };
        }
    }

    /*
     * Convert colour to engine format
     */
    public static int ToArgb(string hex) {
        double[] c = ToDoubles(hex);
        // The engine wants A, B, G, R (like ColorUtil.ToRgba). Packing ARGB swapped red and blue in-game.
        return (int) (c[3] * 255) << 24 | (int) (c[2] * 255) << 16 | (int) (c[1] * 255) << 8 | (int) (c[0] * 255);
    }
}
