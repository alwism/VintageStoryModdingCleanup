using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands;

public static class Status {
    public static TextCommandResult Execute(TextCommandCallingArgs args, string modVersion,
        ConfigFileManager<ServerConfig> config, ScanService? scan) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);

        string text = Msg.T("status-line",
            modVersion, ModConstants.ProtocolVersion, config.Revision, Helpers.YesNo(config.UsingFallbackDefaults));
        if (scan != null && scan.Ready) text += "\nScan: " + scan.BuildStatusLine();
        return TextCommandResult.Success(text);
    }
}
