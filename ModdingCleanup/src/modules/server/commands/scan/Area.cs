using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.commands.scan;

public static class Area {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ConfigFileManager<ServerConfig> config,
        ScanService? scan) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (scan == null || !scan.Ready) return TextCommandResult.Error(Msg.T("scan-not-ready"));
        if (args.Caller.Player is not IServerPlayer player) return TextCommandResult.Error(Msg.T("player-only"));

        int radius = (int) args[0];
        if (radius <= 0) radius = config.Current.Scanner.ScanAreaRadiusBlocks;

        BlockPos pos = player.Entity.Pos.AsBlockPos;
        return TextCommandResult.Success(scan.QueueArea(pos.X, pos.Z, radius));
    }
}
