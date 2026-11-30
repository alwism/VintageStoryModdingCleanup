using System;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

public static class ProgressHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, ProgressRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, false, "progress", 100);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(new ProgressResponse {
                Ok = false,
                Message = Guard.DeniedText(false)
            }, from);
            return;
        }

        if (!ctx.Ready) {
            ctx.Channel.SendPacket(new ProgressResponse {
                Ok = false,
                Message = "Scanner is not ready."
            }, from);
            return;
        }

        CacheStats? counts = null;
        try {
            counts = ctx.Cache.Counts();
        } catch (Exception ex) {
            ctx.Log.Debug("Progress counts failed: " + ex.Message);
        }

        ctx.Channel.SendPacket(
            ProgressView.Build(ctx.Scan!.Progress(), ctx.Autofire!.Snapshot(), counts, 0,
                ctx.Config.Current.Autofire.BatchSize, AccessPolicy.IsAdmin(from), ctx.Autofire!.Armed),
            from);
    }
}
