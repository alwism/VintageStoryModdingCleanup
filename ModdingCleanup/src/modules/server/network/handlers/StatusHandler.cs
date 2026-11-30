using System;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

public static class StatusHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, StatusRequest request) {
        if (!ctx.Limiter.TryAcquire(from.PlayerUID, ctx.Config.Current.Network.MaxRequestsPerSecondPerPlayer)) return;

        bool authorized = AccessPolicy.IsAuthorized(from);
        var response = new StatusResponse {
            ProtocolVersion = ModConstants.ProtocolVersion,
            Authorized = authorized,
            IsAdmin = AccessPolicy.IsAdmin(from)
        };

        if (authorized) {
            response.ModVersion = ctx.ModVersion;
            response.ConfigRevision = ctx.Config.Revision;
            response.ConfigUsingFallbackDefaults = ctx.Config.UsingFallbackDefaults;
            DateTime? applied = ctx.Config.LastAppliedUtc;
            response.ConfigLastAppliedUtcMs = applied == null
                ? 0
                : new DateTimeOffset(DateTime.SpecifyKind(applied.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        }

        ctx.Channel.SendPacket(response, from);
    }
}
