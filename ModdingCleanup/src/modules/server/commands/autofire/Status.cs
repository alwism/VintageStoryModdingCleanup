using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.autofire;

public static class Status {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (ctx.Autofire == null) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        return TextCommandResult.Success(AutofireStatusView.Render(ctx.Autofire.Snapshot()));
    }
}
