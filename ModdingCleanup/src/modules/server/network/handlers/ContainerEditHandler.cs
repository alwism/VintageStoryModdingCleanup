using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

public static class ContainerEditHandler {
    private const int MaxCodeLength = 200;
    private const int MaxCount = 9999;

    public static void Handle(ServerContext ctx, IServerPlayer from, ContainerEditRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, false, "container edit",
            ctx.Config.Current.SearchAndDestroy.ContainerEditMinIntervalMs);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(ContainerView.EditError(request, Guard.DeniedText(false)), from);
            return;
        }

        if (!ctx.Ready) {
            ctx.Channel.SendPacket(ContainerView.EditError(request, Msg.T("scan-not-ready")), from);
            return;
        }

        if ((request.Code ?? "").Length > MaxCodeLength || request.Count is < 0 or > MaxCount) {
            ctx.Channel.SendPacket(ContainerView.EditError(request, Msg.T("container-bad-request")), from);
            return;
        }

        if (!ctx.Container!.InsideWorld(request.X, request.Y, request.Z) ||
            !ctx.Container.IsInPlayerArea(from, request.X, request.Z)) {
            ctx.Channel.SendPacket(ContainerView.EditError(request, Msg.T("container-out-of-range")), from);
            return;
        }

        ctx.Channel.SendPacket(ctx.Container.Edit(from, request), from);
    }
}
