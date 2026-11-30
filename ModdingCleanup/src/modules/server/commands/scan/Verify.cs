using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.commands.scan;

/// <summary>/mcl scan verify: proves (or disproves) that PeekChunkColumn returns the saved data.</summary>
public static class Verify {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (ctx.Scan == null || !ctx.Scan.Ready) return TextCommandResult.Error(Msg.T("scan-not-ready"));

        var player = args.Caller.Player as IServerPlayer;
        string started = ctx.Scan.Verify(text => {
            ctx.Log.Info(text);
            if (player != null)
                player.SendMessage(GlobalConstants.GeneralChatGroup, ModConstants.LogPrefix + text,
                    EnumChatType.CommandSuccess);
        });
        return TextCommandResult.Success(started);
    }
}
