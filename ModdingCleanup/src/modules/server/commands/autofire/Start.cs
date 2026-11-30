using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.autofire;

public static class Start {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (ctx.Autofire == null) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        bool force = (args[0] as string ?? "") == "force";
        string actor = args.Caller.Player?.PlayerName ?? "console";
        return TextCommandResult.Success(ctx.Autofire.Start(actor, force));
    }
}
