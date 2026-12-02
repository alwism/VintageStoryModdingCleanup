using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     ESP data for the area this client has loaded: the chunk rectangle around the player with radius
///     IServerPlayer.CurrentChunkSentRadius. Nearest entries first, capped, split into small packets.
///     The client polls (Esp.RefreshSeconds); the server enforces EspMinIntervalMs per player.
/// </summary>
public static class EspHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, EspRequest request) {
        SearchAndDestroySettings s = ctx.Config.Current.SearchAndDestroy;
        Guard.Result gate = Guard.Check(ctx, from, false, "esp", s.EspMinIntervalMs);
        if (gate != Guard.Result.Ok) {
            if (gate == Guard.Result.Denied)
                ctx.Channel.SendPacket(new EspResponse {
                    Sequence = request.Sequence,
                    Ok = false,
                    First = true,
                    Last = true
                }, from);
            return;
        }

        if (!ctx.Cache.Available || from.Entity == null) {
            ctx.Channel.SendPacket(new EspResponse {
                Sequence = request.Sequence,
                Ok = false,
                First = true,
                Last = true
            }, from);
            return;
        }

        try {
            int size = ctx.Sapi.WorldManager.ChunkSize;
            EntityPos pos = from.Entity.Pos;
            int radius = Math.Max(1, from.CurrentChunkSentRadius);
            int pcx = (int) pos.X / size, pcz = (int) pos.Z / size;
            int maxCx = ctx.Sapi.WorldManager.MapSizeX / size - 1;
            int maxCz = ctx.Sapi.WorldManager.MapSizeZ / size - 1;

            // The reads are capped at the per-client limit; the nearest part of what remains is sent.
            int limit = s.EspMaxEntriesPerClient * 2;
            (List<MissingBlockRow> blocks, List<ContainerSummaryRow> containers) = ctx.Cache.EspRect(
                Math.Max(0, pcx - radius), Math.Max(0, pcz - radius), Math.Min(maxCx, pcx + radius),
                Math.Min(maxCz, pcz + radius), limit);

            foreach (EspResponse packet in EspView.Build(blocks, containers, pos.X, pos.Y, pos.Z,
                         s.EspMaxEntriesPerClient, s.EspMaxEntriesPerPacket, request.Sequence,
                         ctx.Autofire?.PlanningActive == true ? ctx.Rules.Rules : null))
                ctx.Channel.SendPacket(packet, from);
        } catch (Exception ex) {
            ctx.Log.Warn("ESP data failed: " + ex.Message);
            ctx.Channel.SendPacket(new EspResponse {
                Sequence = request.Sequence,
                Ok = false,
                First = true,
                Last = true
            }, from);
        }
    }
}
