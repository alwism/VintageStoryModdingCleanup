using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.rules;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

public static class DryRunHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, DryRunRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, false, "dryrun", 2000);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(new DryRunResponse {
                Ok = false,
                Message = Guard.DeniedText(false)
            }, from);
            return;
        }

        if (!ctx.Cache.Available) {
            ctx.Channel.SendPacket(new DryRunResponse {
                Ok = false,
                Message = Msg.T("scan-not-ready")
            }, from);
            return;
        }

        string uid = from.PlayerUID;
        Task.Run(() => {
            DryRunResponse response;
            try {
                DryRunResult result = ctx.Rules.DryRun();
                response = new DryRunResponse {
                    Ok = true,
                    Message = "OK",
                    EstimatedSeconds = (long) result.EstimatedSeconds,
                    Batches = result.EstimatedBatches,
                    EstimateMeasured = result.EstimateIsMeasured,
                    Blocks = result.BlocksTotal,
                    Items = result.ItemsTotal,
                    Columns = result.ColumnsWithFindings,
                    Removes = result.PerAction.GetValueOrDefault("Remove"),
                    Replaces = result.PerAction.GetValueOrDefault("Replace"),
                    Skips = result.PerAction.GetValueOrDefault("Skip"),
                    Unmatched = result.Unmatched
                };
                response.Lines.AddRange(DryRunView.Lines(result));
            } catch (Exception ex) {
                response = new DryRunResponse {
                    Ok = false,
                    Message = ex.Message
                };
            }

            ctx.Sapi.Event.EnqueueMainThreadTask(() => {
                if (ctx.Sapi.World.PlayerByUid(uid) is IServerPlayer player) ctx.Channel.SendPacket(response, player);
            }, "moddingcleanup-dryrun-reply");
        });
    }
}
