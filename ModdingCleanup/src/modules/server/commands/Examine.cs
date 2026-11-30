using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.commands;

public static class Examine {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ICoreServerAPI sapi, ScanService? scan) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (scan?.Detector == null) return TextCommandResult.Error(Msg.T("scan-not-ready"));
        if (args.Caller.Player is not IServerPlayer player) return TextCommandResult.Error(Msg.T("player-only"));

        return TextCommandResult.Success(Probe.Describe(player, scan.Detector, sapi));
    }
}
