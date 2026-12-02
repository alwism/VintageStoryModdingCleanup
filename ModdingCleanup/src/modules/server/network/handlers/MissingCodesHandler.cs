using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.rules;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     "Suggest replacements": the missing block and item codes of the cache that no enabled rule handles yet, most
///     frequent first. Rules can only be edited by admins, so this is admin only too. Read only.
/// </summary>
public static class MissingCodesHandler {
    private const int LimitPerKind = 1500;
    private const int MinIntervalMs = 500;

    public static void Handle(ServerContext ctx, IServerPlayer from, MissingCodesRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, AccessPolicy.CanEditRules, true, "missing codes", MinIntervalMs);
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(new MissingCodesResponse {
                Ok = false,
                Message = Guard.DeniedText(true)
            }, from);
            return;
        }

        if (!ctx.Cache.Available) {
            ctx.Channel.SendPacket(new MissingCodesResponse {
                Ok = false,
                Message = Msg.T("scan-not-ready")
            }, from);
            return;
        }

        try {
            RuleSet rules = ctx.Rules.Rules;
            var response = new MissingCodesResponse { Ok = true };
            List<MissingCodeRow> rows = ctx.Cache.MissingCodes(LimitPerKind);
            foreach (MissingCodeRow row in rows) {
                if (rules.Decide(row.Kind == 0 ? RuleTarget.Block : RuleTarget.Item, row.Code, row.ModId) != null)
                    continue;

                response.Codes.Add(new MissingCodeDto {
                    Kind = row.Kind,
                    Code = row.Code,
                    ModId = row.ModId,
                    Count = row.Count
                });
            }

            response.Truncated = rows.Count >= LimitPerKind;
            ctx.Channel.SendPacket(response, from);
        } catch (Exception ex) {
            ctx.Log.Warn("Missing codes failed: " + ex.Message);
            ctx.Channel.SendPacket(new MissingCodesResponse {
                Ok = false,
                Message = ex.Message
            }, from);
        }
    }
}
