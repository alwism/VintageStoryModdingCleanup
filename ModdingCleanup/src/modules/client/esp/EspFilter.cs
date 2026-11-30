using System;
using ModdingCleanup.Config;

namespace ModdingCleanup.modules.client.esp;

/*
 * Client-side ESP filters: blocks / items / mod ids / code text / distance.
 * Runs for every entry about once a second, so it allocates nothing.
 */
public static class EspFilter {
    public static bool Pass(EspEntry e, EspSettings s, double distanceSquared) {
        switch (e.Kind) {
            case EspEntry.KindBlock when !s.ShowBlocks:
            case EspEntry.KindContainer when !s.ShowItems:
                return false;
        }

        if (s.MaxDistanceBlocks > 0 && distanceSquared > (double) s.MaxDistanceBlocks * s.MaxDistanceBlocks)
            return false;

        if (!string.IsNullOrEmpty(s.CodeFilter) &&
            e.Code.IndexOf(s.CodeFilter, StringComparison.OrdinalIgnoreCase) < 0) return false;

        if (s.ModIdFilter.Count == 0) return true;

        // A container entry carries a list of the broken mod ids in it; one match is enough.
        foreach (string mod in e.ModIds)
            foreach (string wanted in s.ModIdFilter)
                if (string.Equals(mod, wanted.Trim(), StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }
}
