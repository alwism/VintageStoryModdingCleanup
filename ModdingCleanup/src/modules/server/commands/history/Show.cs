using System;
using System.Collections.Generic;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.history;

/// <summary>/mcl history show [count] [actor]: the newest history rows, printed oldest to newest.</summary>
public static class Show {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (!ctx.History.Available) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        int count = (int) args[0];
        string actor = args[1] as string ?? "";
        try {
            List<HistoryEntry> rows = ctx.History.Query(count <= 0 ? 15 : count, actor, "");
            return TextCommandResult.Success(HistoryView.Render(ctx.History, rows, ctx.History.Count()));
        } catch (Exception ex) {
            return TextCommandResult.Error(ex.Message);
        }
    }
}
