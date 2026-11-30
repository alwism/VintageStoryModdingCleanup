using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     History dialog: one read-only page of the history table. Same permission as the cache viewer (admin or the
///     'cleanup' privilege). Nothing here changes anything.
/// </summary>
public static class HistoryPageHandler {
    private const int MaxFilterLength = 64;
    private const int MinIntervalMs = 100;

    public static void Handle(ServerContext ctx, IServerPlayer from, HistoryPageRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, false, "history page", MinIntervalMs);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(HistoryPageView.Error(Guard.DeniedText(false)), from);
            return;
        }

        if (!ctx.History.Available) {
            ctx.Channel.SendPacket(HistoryPageView.Error(Msg.T("history-not-ready")), from);
            return;
        }

        SearchAndDestroySettings s = ctx.Config.Current.SearchAndDestroy;
        if (request.SortColumn is < 0 or > 4) {
            ctx.Channel.SendPacket(HistoryPageView.Error("Bad request."), from);
            return;
        }

        int pageSize = Math.Clamp(request.PageSize <= 0 ? 14 : request.PageSize, 1, s.CachePageSizeMax);
        long offsetLong = (long) Math.Max(0, request.Page) * pageSize;
        if (offsetLong > int.MaxValue) {
            ctx.Channel.SendPacket(HistoryPageView.Error("Page out of range."), from);
            return;
        }

        try {
            (List<HistoryEntry> rows, long total) = ctx.History.Page((int) offsetLong, pageSize,
                Clean(request.Filter), request.SortColumn, request.SortDescending);
            ctx.Channel.SendPacket(HistoryPageView.Page(Math.Max(0, request.Page), pageSize, total, rows,
                ctx.History.CurrentName), from);
        } catch (Exception ex) {
            ctx.Log.Warn("History page failed: " + ex.Message);
            ctx.Channel.SendPacket(HistoryPageView.Error(ex.Message), from);
        }
    }

    private static string Clean(string? text) {
        string value = (text ?? "").Trim();
        return value.Length > MaxFilterLength ? value.Substring(0, MaxFilterLength) : value;
    }
}
