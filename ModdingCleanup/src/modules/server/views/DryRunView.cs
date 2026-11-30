using System;
using System.Collections.Generic;
using System.Linq;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.rules;

namespace ModdingCleanup.modules.server.views;

public static class DryRunView {
    /// <summary>Human-readable lines (chat and the client dialog use the same text).</summary>
    public static List<string> Lines(DryRunResult r) {
        var lines = new List<string> {
            Msg.T("dryrun-header"),
            Msg.T("dryrun-totals", r.BlocksTotal, r.ItemsTotal, r.ColumnsWithFindings),
            Msg.T("dryrun-actions", r.PerAction.GetValueOrDefault("Remove"), r.PerAction.GetValueOrDefault("Replace"),
                r.PerAction.GetValueOrDefault("Skip"), r.Unmatched)
        };

        if (r.PerRule.Count > 0) {
            lines.Add(Msg.T("dryrun-per-rule"));
            foreach (KeyValuePair<string, long> p in r.PerRule.OrderByDescending(p => p.Value))
                lines.Add("  " + p.Value + " x " + p.Key);
        }

        if (r.PerMod.Count > 0) {
            lines.Add(Msg.T("dryrun-per-mod"));
            foreach (KeyValuePair<string, long> p in r.PerMod.OrderByDescending(p => p.Value))
                lines.Add("  " + p.Key + ": " + p.Value);
        }

        lines.Add(Msg.T(r.EstimateIsMeasured ? "dryrun-estimate-measured" : "dryrun-estimate-default",
            r.EstimatedBatches, Duration(r.EstimatedSeconds)));
        lines.Add(Msg.T("dryrun-nothing-changed"));
        return lines;
    }

    public static string Duration(double seconds) {
        TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (t.TotalHours >= 1) return $"{(int) t.TotalHours}h {t.Minutes}m";
        return t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds}s" : $"{t.Seconds}s";
    }
}
