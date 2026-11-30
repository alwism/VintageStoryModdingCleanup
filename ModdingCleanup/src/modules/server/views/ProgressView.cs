using System;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.controllers;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.Scanning;

namespace ModdingCleanup.modules.server.views;

public static class ProgressView {
    public static ProgressResponse Build(ScanProgress scan, AutofireStatus af, CacheStats? stats, double avgBatchMs,
        int batchSize, bool isAdmin, bool armed = false) {
        long remainingColumns = Math.Max(0, af.ColumnsTotal - af.ColumnsDone);
        long etaSeconds = af.State == AutofireState.Running && af.AvgBatchMs > 0
            ? (long) (remainingColumns * af.AvgBatchMs / 1000.0)
            : 0;

        return new ProgressResponse {
            Ok = true,
            ScanState = scan.State,
            ScanColumnsDone = scan.ColumnsDone,
            ScanColumnsTotal = scan.ColumnsTotal,
            ScanColumnsPerSecond = scan.ColumnsPerSecond,
            ScanEtaSeconds = scan.EtaSeconds,
            ScanBacklog = scan.Backlog,
            ScanInFlight = scan.InFlight,
            AutofireState = af.State.ToString(),
            AutofirePhase = af.Message,
            AutofireBatchIndex = af.BatchesDone,
            AutofireBatchTotal = 0,
            AutofireColumnsPlanned = af.ColumnsTotal,
            AutofireColumnsDone = af.ColumnsDone,
            AutofireChangesPlanned = 0,
            AutofireChangesDone = af.BlocksRemoved + af.BlocksReplaced + af.ItemsRemoved + af.ItemsReplaced,
            AutofireChangesSkipped = af.Skipped + af.Stale,
            AutofireChangesFailed = af.Errors,
            AutofireEtaSeconds = etaSeconds,
            CacheMissingBlocks = stats?.MissingBlocks ?? 0,
            CacheBrokenSlots = stats?.BrokenSlots ?? 0,
            IsAdmin = isAdmin,
            AutofireArmed = armed
        };
    }
}
