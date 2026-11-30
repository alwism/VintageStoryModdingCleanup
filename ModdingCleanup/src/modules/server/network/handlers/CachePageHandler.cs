using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.rules;
using ModdingCleanup.modules.server.views;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>Cache table: one sorted and filtered page of the complete cache (blocks and broken slots together).</summary>
public static class CachePageHandler {
    private const int MaxFilterLength = 64;
    private const int MinIntervalMs = 100;
    private const int DefaultPageSize = 14;

    public static void Handle(ServerContext ctx, IServerPlayer from, CachePageRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, false, "cache page", MinIntervalMs);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(CachePageView.Error(Guard.DeniedText(false)), from);
            return;
        }

        if (request.Kinds is < 0 or > 2 || request.SortColumn is < 0 or > 5) {
            ctx.Channel.SendPacket(CachePageView.Error("Bad request."), from);
            return;
        }

        if (!ctx.Cache.Available) {
            ctx.Channel.SendPacket(CachePageView.Error(Msg.T("scan-not-ready")), from);
            return;
        }

        SearchAndDestroySettings s = ctx.Config.Current.SearchAndDestroy;
        int pageSize = Math.Clamp(request.PageSize <= 0 ? DefaultPageSize : request.PageSize, 1, s.CachePageSizeMax);
        int page = Math.Max(0, request.Page);
        long offsetLong = (long) page * pageSize;
        if (offsetLong > int.MaxValue) {
            ctx.Channel.SendPacket(CachePageView.Error("Page out of range."), from);
            return;
        }

        string filter = (request.Filter ?? "").Trim();
        if (filter.Length > MaxFilterLength) filter = filter.Substring(0, MaxFilterLength);

        try {
            (List<(CacheTableRow, RuleDecision?)> rows, long total) = ctx.Cache.TablePage(ctx.Rules.Rules,
                request.Kinds, filter, request.SortColumn, request.SortDescending, (int) offsetLong, pageSize);
            if (rows.Count == 0 && total > 0 && page > 0) {
                // The cache shrank (autofire, rescans) since the client asked: answer with the last page instead.
                page = (int) Math.Max(0, (total - 1) / pageSize);
                (rows, total) = ctx.Cache.TablePage(ctx.Rules.Rules, request.Kinds, filter, request.SortColumn,
                    request.SortDescending, page * pageSize, pageSize);
            }

            ctx.Channel.SendPacket(CachePageView.Page(page, pageSize, total, rows), from);
        } catch (Exception ex) {
            ctx.Log.Warn("Cache page failed: " + ex.Message);
            ctx.Channel.SendPacket(CachePageView.Error(ex.Message), from);
        }
    }
}
