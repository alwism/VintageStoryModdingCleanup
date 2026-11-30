using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.commands.rules;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands;

/// <summary>Master reload: the server settings and the rules, each validated on its own.</summary>
public static class ReloadAll {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerCanEdit(args, ConfigTargets.All)) return Helpers.Denied(true);

        ConfigResult result = ConfigReloader.ReloadAll(ctx, Helpers.CallerName(args));
        return result.Success
            ? TextCommandResult.Success(Msg.T("reload-all-ok", ReloadRules.Describe(result)))
            : TextCommandResult.Error(Msg.T("reload-all-failed", ReloadRules.Describe(result)));
    }
}
