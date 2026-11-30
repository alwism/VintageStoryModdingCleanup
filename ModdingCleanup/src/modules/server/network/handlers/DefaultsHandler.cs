using System.Linq;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>The new-defaults prompt for the config dialog. Same permission as the server config.</summary>
public static class DefaultsHandler {
    public static void Get(ServerContext ctx, IServerPlayer from) {
        Guard.Result gate = Guard.Check(ctx, from, AccessPolicy.CanEditServerConfig, true, "defaults get");
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            Send(ctx, from, "get", false, Guard.DeniedText(true), false);
            return;
        }

        Send(ctx, from, "get", true, "", false);
    }

    public static void Decide(ServerContext ctx, IServerPlayer from, DefaultsDecideRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, AccessPolicy.CanEditServerConfig, true, "defaults decide", 200);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            Send(ctx, from, "decide", false, Guard.DeniedText(true), false);
            return;
        }

        string path = request.Path ?? "";
        if (path.Length > 200) {
            Send(ctx, from, "decide", false, "Setting path is too long.", false);
            return;
        }

        int before = ctx.Defaults.UndecidedCount;
        ConfigResult result = ctx.Defaults.Decide(path, request.Apply, from.PlayerName);
        // Done = nothing undecided any more after a successful answer.
        bool committed = result.Success && ctx.Defaults.UndecidedCount == 0 && before > 0;
        string message = result.Message + (result.Errors.Count > 0 ? " " + string.Join(" ", result.Errors) : "");
        Send(ctx, from, "decide", result.Success, message, committed);
    }

    private static void Send(ServerContext ctx, IServerPlayer to, string operation, bool ok, string message,
        bool committed) {
        var response = new DefaultsResponse {
            Operation = operation,
            Ok = ok,
            Message = message,
            Committed = committed
        };
        if (ok) {
            response.Items.AddRange(ctx.Defaults.Snapshot().Select(p => new DefaultsItemDto {
                Path = p.Change.Path,
                Current = p.Current,
                NewDefault = p.NewValue,
                Customized = p.Customized,
                Decision = (int) p.Decision
            }));
        }

        ctx.Channel.SendPacket(response, to);
    }
}
