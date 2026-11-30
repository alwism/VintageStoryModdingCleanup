using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>Ping is answered for everybody (rate limited): the client learns whether it is authorized.</summary>
public static class PingHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, PingRequest request) {
        if (!ctx.Limiter.TryAcquire(from.PlayerUID, ctx.Config.Current.Network.MaxRequestsPerSecondPerPlayer)) return;

        ctx.Channel.SendPacket(new PingResponse {
            ClientTimeMs = request.ClientTimeMs,
            ProtocolVersion = ModConstants.ProtocolVersion,
            Authorized = AccessPolicy.IsAuthorized(from),
            IsAdmin = AccessPolicy.IsAdmin(from)
        }, from);
    }
}
