using System.Text;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.views;

public static class CacheStatsView {
    public static string Render(CacheStats stats, string databasePath, long historyRows) {
        var sb = new StringBuilder();
        sb.AppendLine(Msg.T("cache-stats-header", databasePath));
        sb.AppendLine(Msg.T("cache-stats-columns", stats.ScannedColumns, stats.FailedColumns));
        sb.AppendLine(Msg.T("cache-stats-found", stats.MissingBlocks, stats.ContainersWithMissingItems,
            stats.BrokenSlots, stats.DistinctModIds));
        if (stats.TopBlockMods.Count > 0)
            sb.AppendLine(Msg.T("cache-stats-top-blocks",
                string.Join(", ", stats.TopBlockMods.ConvertAll(m => m.ModId + " (" + m.Count + ")"))));
        if (stats.TopItemMods.Count > 0)
            sb.AppendLine(Msg.T("cache-stats-top-items",
                string.Join(", ", stats.TopItemMods.ConvertAll(m => m.ModId + " (" + m.Count + ")"))));
        sb.Append(Msg.T("cache-stats-history", historyRows));
        return sb.ToString();
    }
}
