using System;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands;

public static class Ping {
    public static TextCommandResult Execute(TextCommandCallingArgs args) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);

        return TextCommandResult.Success(Msg.T("ping-pong",
            DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"), ModConstants.ProtocolVersion));
    }
}
