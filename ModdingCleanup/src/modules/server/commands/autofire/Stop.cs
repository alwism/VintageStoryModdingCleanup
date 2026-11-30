using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.autofire;

public static class Stop {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (ctx.Autofire == null) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        return TextCommandResult.Success(ctx.Autofire.Stop());
    }
}
