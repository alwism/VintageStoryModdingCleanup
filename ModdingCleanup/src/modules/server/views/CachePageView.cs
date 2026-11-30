using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.rules;

namespace ModdingCleanup.modules.server.views;

/// <summary>Unified cache table (blocks and broken slots in one list) as a packet.</summary>
public static class CachePageView {
    public static CachePageResponse Page(int page, int pageSize, long total,
        List<(CacheTableRow Row, RuleDecision? Rule)> rows) {
        var r = new CachePageResponse {
            Ok = true,
            Page = page,
            PageSize = pageSize,
            Total = total
        };
        foreach ((CacheTableRow row, RuleDecision? rule) in rows)
            r.Rows.Add(new CacheRowDto {
                Kind = row.Kind,
                X = row.X,
                Y = row.Y,
                Z = row.Z,
                Code = row.Code,
                ModId = row.ModId,
                ContainerType = row.ContainerType,
                Slot = row.Slot,
                StackSize = row.StackSize,
                ItemClass = row.ItemClass,
                RuleAction = rule == null ? "" : rule.Action.ToString(),
                RuleText = rule == null ? "" : Describe(rule)
            });
        return r;
    }

    /// <summary>"ModId stairs: Replace -> game:rock-granite" (plain text, safe for the GUI).</summary>
    public static string Describe(RuleDecision rule) {
        string text = $"{rule.Rule.Match} {rule.Rule.Value}: {rule.Action}";
        return rule.Action == RuleAction.Replace ? text + " -> " + rule.ReplaceWith : text;
    }

    public static CachePageResponse Error(string message) => new() {
        Ok = false,
        Message = message
    };
}
