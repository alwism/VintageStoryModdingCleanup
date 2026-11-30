using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModdingCleanup.modules.client.esp;

/*
 * Remote Open Targeting
 */
public static class EspTargeting {
    private const int TypeEsp = 0;
    public const int TypeLineOfSight = 1;

    public static Target? Pick(ClientContext ctx) {
        EspEntry? esp = FindEspContainer(ctx);
        if (esp != null) return new Target(esp.X, esp.Y, esp.Z, TypeEsp);

        BlockSelection? selection = ctx.Capi.World.Player?.CurrentBlockSelection;
        return selection?.Position != null ? new Target(selection.Position.X, selection.Position.Y, selection.Position.Z, TypeLineOfSight) : FarSelection(ctx);

    }
    
    /*
     * Far selection raycast
     */
    private static Target? FarSelection(ClientContext ctx) {
        EntityPlayer? player = ctx.Capi.World.Player?.Entity;
        if (player == null) return null;

        int distance = 256;
        try {
            distance = Math.Max(16, ctx.Capi.Settings.Int["viewDistance"]);
        } catch (Exception) {
            // Setting not readable: keep the default.
        }

        Vec3d from = player.Pos.XYZ.AddCopy(0, player.LocalEyePos.Y, 0);
        Vec3f view = player.Pos.GetViewVector();
        Vec3d to = from.AddCopy(view.X * distance, view.Y * distance, view.Z * distance);

        BlockSelection blockSelection = null!;
        EntitySelection entitySelection = null!;
        ctx.Capi.World.RayTraceForSelection(from, to, ref blockSelection, ref entitySelection);
        BlockPos? pos = blockSelection?.Position;
        return pos == null ? null : new Target(pos.X, pos.Y, pos.Z, TypeLineOfSight);
    }

    private static EspEntry? FindEspContainer(ClientContext ctx) {
        if (!ctx.Esp.Enabled) return null;

        EntityPlayer? player = ctx.Capi.World.Player?.Entity;
        if (player == null) return null;

        Vec3d origin = player.Pos.XYZ.AddCopy(0, player.LocalEyePos.Y, 0);
        Vec3f view = player.Pos.GetViewVector();
        double dx = view.X, dy = view.Y, dz = view.Z;

        EspEntry? best = null;
        double bestT = double.MaxValue;
        foreach (EspEntry e in ctx.Esp.Visible) {
            if (e.Kind != EspEntry.KindContainer) continue;

            double t = RayBox(origin, dx, dy, dz, e.X - 0.05, e.Y - 0.05, e.Z - 0.05, e.X + 1.05, e.Y + 1.05,
                e.Z + 1.05);
            if (t >= 0 && t < bestT) {
                bestT = t;
                best = e;
            }
        }

        return best;
    }

    /*
     * Slab test. Returns the distance along the ray or -1 for a miss.
     */
    private static double RayBox(Vec3d o, double dx, double dy, double dz,
        double minX, double minY, double minZ, double maxX, double maxY, double maxZ) {
        double tMin = 0, tMax = double.MaxValue;
        if (!Slab(o.X, dx, minX, maxX, ref tMin, ref tMax)) return -1;
        if (!Slab(o.Y, dy, minY, maxY, ref tMin, ref tMax)) return -1;
        if (!Slab(o.Z, dz, minZ, maxZ, ref tMin, ref tMax)) return -1;
        return tMin;
    }

    private static bool Slab(double origin, double dir, double min, double max, ref double tMin, ref double tMax) {
        if (Math.Abs(dir) < 1e-9) return origin >= min && origin <= max;

        double t1 = (min - origin) / dir, t2 = (max - origin) / dir;
        if (t1 > t2) (t1, t2) = (t2, t1);
        tMin = Math.Max(tMin, t1);
        tMax = Math.Min(tMax, t2);
        return tMin <= tMax;
    }

    public sealed record Target(int X, int Y, int Z, int TargetType);
}
