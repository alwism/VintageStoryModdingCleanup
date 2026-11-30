using System;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands;

public static class CacheStats {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (!ctx.Cache.Available) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        try {
            long history = ctx.History.Available ? ctx.History.Count() : 0;
            return TextCommandResult.Success(CacheStatsView.Render(ctx.Cache.Stats(), ctx.Cache.Database.DatabasePath,
                history));
        } catch (Exception ex) {
            return TextCommandResult.Error(Msg.T("cache-stats-failed", ex.Message));
        }
    }
}
