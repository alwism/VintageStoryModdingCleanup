using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     Buttons of the progress dialog. Known actions: scan-start, scan-stop, scan-restart, scan-area,
///     autofire-start, autofire-stop, autofire-pause, autofire-resume. Same permission as the matching commands.
/// </summary>
public static class ActionHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, ActionRequest request) {
        string action = (request.Action ?? "").Trim().ToLowerInvariant();
        Guard.Result gate = Guard.Check(ctx, from, false, "action", 500);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            Reply(ctx, from, action, false, Guard.DeniedText(false));
            return;
        }

        if (!ctx.Ready) {
            Reply(ctx, from, action, false, Msg.T("scan-not-ready"));
            return;
        }

        string message;
        switch (action) {
            case "scan-start": message = ctx.Scan!.Start(); break;
            case "scan-stop": message = ctx.Scan!.Stop(); break;
            case "scan-restart": message = ctx.Scan!.Restart(); break;

            case "scan-area": {
                BlockPos pos = from.Entity.Pos.AsBlockPos;
                message = ctx.Scan!.QueueArea(pos.X, pos.Z, ctx.Config.Current.Scanner.ScanAreaRadiusBlocks);
                break;
            }

            case "autofire-start": message = ctx.Autofire!.Start(from.PlayerName, false); break;
            case "autofire-stop": message = ctx.Autofire!.Stop(); break;
            case "autofire-pause": message = ctx.Autofire!.Pause(); break;
            case "autofire-resume": message = ctx.Autofire!.Resume(); break;
            default:
                Reply(ctx, from, action, false, "Unknown action.");
                return;
        }

        ctx.Log.Info($"{from.PlayerName} used action '{action}'.");
        Reply(ctx, from, action, true, message);
    }

    private static void Reply(ServerContext ctx, IServerPlayer to, string action, bool ok, string message) =>
        ctx.Channel.SendPacket(new ActionResponse {
            Action = action,
            Ok = ok,
            Message = message
        }, to);
}
