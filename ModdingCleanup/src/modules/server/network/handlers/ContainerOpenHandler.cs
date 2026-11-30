using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     Remote container view. The client sends the position and what it targeted (0 = ESP, 1 = line of sight), but the
///     server re-validates everything and never trusts the choice: permission, world bounds, that the position lies inside
///     the area this player's client has been sent, that a container really exists there, rate limit.
/// </summary>
public static class ContainerOpenHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, ContainerOpenRequest request) {
        int x = request.X, y = request.Y, z = request.Z;
        Guard.Result gate = Guard.Check(ctx, from, false, "container open",
            ctx.Config.Current.SearchAndDestroy.RemoteOpenMinIntervalMs);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(ContainerView.OpenError(x, y, z, Guard.DeniedText(false)), from);
            return;
        }

        if (!ctx.Ready) {
            ctx.Channel.SendPacket(ContainerView.OpenError(x, y, z, Msg.T("scan-not-ready")), from);
            return;
        }

        if (request.TargetType is < 0 or > 1) {
            ctx.Channel.SendPacket(ContainerView.OpenError(x, y, z, Msg.T("container-bad-target")), from);
            return;
        }

        if (!ctx.Container!.InsideWorld(x, y, z) || !ctx.Container.IsInPlayerArea(from, x, z)) {
            ctx.Channel.SendPacket(ContainerView.OpenError(x, y, z, Msg.T("container-out-of-range")), from);
            return;
        }

        if (!ctx.Config.Current.SearchAndDestroy.RemoteOpenAnyContainer && !ctx.Container.HasBrokenItems(x, y, z)) {
            ctx.Channel.SendPacket(ContainerView.OpenError(x, y, z, Msg.T("container-no-broken-items")), from);
            return;
        }

        ctx.Channel.SendPacket(ctx.Container.Open(x, y, z), from);
        if (ctx.Config.Current.Diagnostics.VerboseLogging)
            ctx.Log.Debug($"{from.PlayerName} opened container {x},{y},{z} (target type {request.TargetType}).");
    }
}
