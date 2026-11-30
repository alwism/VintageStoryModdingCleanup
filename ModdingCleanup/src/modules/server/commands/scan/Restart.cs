using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.scan;

public static class Restart {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ScanService? scan) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        return TextCommandResult.Success(scan?.Restart() ?? Msg.T("scan-not-ready"));
    }
}
