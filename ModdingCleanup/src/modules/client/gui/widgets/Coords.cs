using System;
using ModdingCleanup.Config;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     In-game coordinates (what the player sees on the F3 screen and the map: X and Z relative to the world spawn, Y
///     as is) and absolute world coordinates (what the save and the server use).
/// </summary>
public static class Coords {
    public static (int X, int Y, int Z) InGame(ClientContext ctx, int x, int y, int z) {
        var spawn = ctx.Capi.World.DefaultSpawnPosition;
        return (x - (int) Math.Floor(spawn.X), y, z - (int) Math.Floor(spawn.Z));
    }

    public static string Text(ClientContext ctx, int x, int y, int z, bool absolute) {
        if (absolute) return $"{x}, {y}, {z}";

        (int ix, int iy, int iz) = InGame(ctx, x, y, z);
        return $"{ix}, {iy}, {iz}";
    }
}
