using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.scan;

public static class Status {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ScanService? scan) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);
        if (scan == null || !scan.Ready)
            return TextCommandResult.Success(scan?.LastError != null
                ? Msg.T("scan-failed", scan.LastError)
                : Msg.T("scan-not-ready"));

        string text = scan.BuildStatusLine();
        if (scan.LastError != null) text += "\n" + Msg.T("scan-failed", scan.LastError);
        return TextCommandResult.Success(text);
    }
}
