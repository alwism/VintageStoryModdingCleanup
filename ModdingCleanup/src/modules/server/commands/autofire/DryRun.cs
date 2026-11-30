using System;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.rules;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.autofire;

/// <summary>Shows what autofire would change and how long it would take. Changes nothing.</summary>
public static class DryRun {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (!ctx.Cache.Available) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        try {
            DryRunResult result = ctx.Rules.DryRun();
            return TextCommandResult.Success(string.Join("\n", DryRunView.Lines(result)));
        } catch (Exception ex) {
            return TextCommandResult.Error(ex.Message);
        }
    }
}
