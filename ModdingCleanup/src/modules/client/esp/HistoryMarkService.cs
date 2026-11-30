using System.Collections.Generic;
using System.Linq;
using ModdingCleanup.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModdingCleanup.modules.client.esp;

/*
 * History ESP
 */
public sealed class HistoryMarkService(ClientContext ctx) : IRenderer {
    private readonly List<BlockPos> _marks = [];

    public int Count => _marks.Count;

    public double RenderOrder => 0.91;
    public int RenderRange => 999;

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage) {
        if (_marks.Count == 0) return;

        int color = ColourHelper.ToArgb(ctx.Config.Current.Colors.HistoryMark);
        IRenderAPI render = ctx.Capi.Render;
        IBlockAccessor accessor = ctx.Capi.World.BlockAccessor;

        render.GlToggleBlend(true);
        try {
            foreach (BlockPos pos in _marks) {
                if (accessor.GetChunkAtBlockPos(pos) == null) continue;

                EspRenderer.DrawBox(render, pos.X, pos.Y, pos.Z, color);
            }
        } finally {
            render.GlToggleBlend(true);
        }
    }

    public void Dispose() { }

    public void Start() => ctx.Capi.Event.RegisterRenderer(this, EnumRenderStage.AfterBlit, "mcl-marks");

    /*
     * Adds a marker. Returns false when the limit is reached; an existing marker is not added twice.
     */
    public bool Add(int x, int y, int z) {
        if (_marks.Any(p => p.X == x && p.Y == y && p.Z == z)) {
            return true;
        }

        if (_marks.Count >= ctx.Config.Current.Esp.MaxHighlights) return false;

        _marks.Add(new BlockPos(x, y, z));
        return true;
    }

    public bool Has(int x, int y, int z) => _marks.Any(p => p.X == x && p.Y == y && p.Z == z);

    /// <summary>Removes the marker at the position. Returns false when there was none.</summary>
    public bool Remove(int x, int y, int z) => _marks.RemoveAll(p => p.X == x && p.Y == y && p.Z == z) > 0;

    public void Clear() => _marks.Clear();
}
