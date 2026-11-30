using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.history;

/// <summary>/mcl history purge: applies the retention settings now (older than RetentionDays, more than RetentionMaxRows).</summary>
public static class Purge {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, true)) return Helpers.Denied(true);
        if (!ctx.History.Available) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        ctx.History.PurgeNow();
        return TextCommandResult.Success(Msg.T("history-purge-queued"));
    }
}
