using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.config;

/// <summary>Reloads the server settings file only. Rules have their own reload ('/mcl rules reload').</summary>
public static class Reload {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerCanEdit(args, ConfigTargets.Server)) return Helpers.Denied(true);

        ConfigResult result = ConfigReloader.ReloadServer(ctx, Helpers.CallerName(args));
        return result.Success
            ? TextCommandResult.Success(Msg.T("config-reload-ok", result.Message))
            : TextCommandResult.Error(Msg.T("config-reload-failed", result.Message));
    }
}
