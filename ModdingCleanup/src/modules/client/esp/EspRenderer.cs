using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;

namespace ModdingCleanup.modules.client.esp;

/*
 * Render ESP (wireframe mode).
 *
 * Every line is one draw call, so a full box (12 lines) times 1000 entries was 12000 calls per frame. Now:
 *  - entries behind the camera are skipped,
 *  - level of detail by distance: near = full box (12 lines), far = the player's choice (setting Esp.FarStyle):
 *    Dot (1 short line), Line (1 tall line), Cross (2 lines facing the camera) or Box (full block),
 *  - colors are parsed once (not per frame), and no objects are created per frame.
 */
public sealed class EspRenderer(ClientContext ctx) : IRenderer {
    private readonly BlockPos _origin = new(0, 0, 0);
    private int _blockColor, _containerColor, _plannedColor;
    private string _blockHex = "", _containerHex = "", _plannedHex = "";

    public double RenderOrder => 0.9;
    public int RenderRange => 999;

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage) {
        ClientConfig config = ctx.Config.Current;
        if (!ctx.Esp.Enabled || config.Esp.Mode != "Lines") return;

        IReadOnlyList<EspEntry> visible = ctx.Esp.Visible;
        if (visible.Count == 0) return;

        var player = ctx.Capi.World.Player?.Entity;
        if (player == null) return;

        if (!ReferenceEquals(_blockHex, config.Colors.MissingBlock)) {
            _blockHex = config.Colors.MissingBlock;
            _blockColor = ColourHelper.ToArgb(_blockHex);
        }

        if (!ReferenceEquals(_containerHex, config.Colors.ContainerWithMissingItems)) {
            _containerHex = config.Colors.ContainerWithMissingItems;
            _containerColor = ColourHelper.ToArgb(_containerHex);
        }

        if (!ReferenceEquals(_plannedHex, config.Colors.PlannedByAutofire)) {
            _plannedHex = config.Colors.PlannedByAutofire;
            _plannedColor = ColourHelper.ToArgb(_plannedHex);
        }

        double ex = player.Pos.X, ey = player.Pos.Y + player.LocalEyePos.Y, ez = player.Pos.Z;
        Vec3f view = player.Pos.GetViewVector();
        double fullSq = (double) config.Esp.FullBoxDistance * config.Esp.FullBoxDistance;
        string far = config.Esp.FarStyle;

        // "facing the camera": the horizontal line of the cross is perpendicular to the view direction
        double rx = -view.Z, rz = view.X, rl = Math.Sqrt(rx * rx + rz * rz);
        if (rl < 1e-4) {
            rx = 1;
            rz = 0;
        } else {
            rx /= rl;
            rz /= rl;
        }

        float hx = (float) (rx * 0.5), hz = (float) (rz * 0.5);
        IRenderAPI render = ctx.Capi.Render;

        render.GlToggleBlend(true);
        try {
            for (int i = 0; i < visible.Count; i++) {
                EspEntry e = visible[i];
                double dx = e.X + 0.5 - ex, dy = e.Y + 0.5 - ey, dz = e.Z + 0.5 - ez;
                if (dx * view.X + dy * view.Y + dz * view.Z < -2) continue; // behind the camera

                double d = dx * dx + dy * dy + dz * dz;
                int color = e.Planned ? _plannedColor : e.Kind == EspEntry.KindContainer ? _containerColor : _blockColor;
                _origin.Set(e.X, e.Y, e.Z);
                if (d < fullSq) {
                    Box(render, _origin, color);
                    continue;
                }

                switch (far) {
                    case "Dot":
                        render.RenderLine(_origin, 0.5f, 0.4f, 0.5f, 0.5f, 0.6f, 0.5f, color);
                        break;
                    case "Cross":
                        render.RenderLine(_origin, 0.5f - hx, 0.5f, 0.5f - hz, 0.5f + hx, 0.5f, 0.5f + hz, color);
                        render.RenderLine(_origin, 0.5f, 0f, 0.5f, 0.5f, 1f, 0.5f, color);
                        break;
                    case "Box":
                        Box(render, _origin, color);
                        break;
                    default: // "Line"
                        render.RenderLine(_origin, 0.5f, -0.25f, 0.5f, 0.5f, 1.25f, 0.5f, color);
                        break;
                }
            }
        } finally {
            render.GlToggleBlend(true);
        }
    }

    /*
     * Cleanup
     */
    public void Dispose() { }

    /*
     * Draw Wireframe esp (other overlays like the history marks use this too)
     */
    public static void DrawBox(IRenderAPI render, int x, int y, int z, int color) =>
        Box(render, new BlockPos(x, y, z), color);

    private static void Box(IRenderAPI render, BlockPos origin, int color) {
        const float a = -0.02f, b = 1.02f;

        render.RenderLine(origin, a, a, a, b, a, a, color);
        render.RenderLine(origin, b, a, a, b, a, b, color);
        render.RenderLine(origin, b, a, b, a, a, b, color);
        render.RenderLine(origin, a, a, b, a, a, a, color);
        render.RenderLine(origin, a, b, a, b, b, a, color);
        render.RenderLine(origin, b, b, a, b, b, b, color);
        render.RenderLine(origin, b, b, b, a, b, b, color);
        render.RenderLine(origin, a, b, b, a, b, a, color);
        render.RenderLine(origin, a, a, a, a, b, a, color);
        render.RenderLine(origin, b, a, a, b, b, a, color);
        render.RenderLine(origin, b, a, b, b, b, b, color);
        render.RenderLine(origin, a, a, b, a, b, b, color);
    }
}
