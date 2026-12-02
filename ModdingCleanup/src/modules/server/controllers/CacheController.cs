using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using ModdingCleanup.Config;
using ModdingCleanup.modules.server.db;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.db.repositories;
using ModdingCleanup.modules.server.rules;

namespace ModdingCleanup.modules.server.controllers;

/// <summary>
///     Logic in front of cache.sqlite. Everything that reads or changes cache rows goes through here
///     (commands, network handlers and autofire never touch SQL).
///     Reads open a short-lived connection; writes are queued for the writer thread.
/// </summary>
public sealed class CacheController {
    private readonly Func<CacheDatabase?> _db;
    private List<string>? _labels;
    private DateTime _labelsAtUtc = DateTime.MinValue;

    public CacheController(Func<CacheDatabase?> db) {
        _db = db;
    }

    public bool Available => _db() != null;
    public CacheDatabase Database => _db() ?? throw new InvalidOperationException("The cache database is not open.");

    public T Read<T>(Func<SqliteConnection, T> query) {
        using SqliteConnection conn = Database.OpenReadConnection();
        return query(conn);
    }

    // ------------------------------------------------------------------ queries

    /// <summary>Cheap counters for the progress dialog (no GROUP BY).</summary>
    public CacheStats Counts() => Read(c => new CacheStats {
        MissingBlocks = SqliteDatabase.Scalar(c, "SELECT COUNT(*) FROM missing_block"),
        BrokenSlots = SqliteDatabase.Scalar(c, "SELECT COUNT(*) FROM container_item")
    });

    public CacheStats Stats() => Read(ChunkStatusRepository.GetStats);

    /// <summary>
    ///     One page of the unified cache table. Each row carries the rule that would handle it (if any), computed
    ///     with the active rule set; the rule state is also what the "rule" sort column sorts on.
    /// </summary>
    public (List<(CacheTableRow Row, RuleDecision? Rule)> Rows, long Total) TablePage(RuleSet rules, int kinds,
        string filter, int sortColumn, bool descending, int offset, int limit) {
        var blockCodes = new List<string>();
        var blockMods = new List<string>();
        var itemCodes = new List<string>();
        var itemMods = new List<string>();
        foreach (AutofireRule rule in rules.Rules) {
            List<string> list = (rule.Target, rule.Match) switch {
                (RuleTarget.Block, RuleMatch.ExactCode) => blockCodes,
                (RuleTarget.Block, _) => blockMods,
                (_, RuleMatch.ExactCode) => itemCodes,
                _ => itemMods
            };
            list.Add(rule.Value);
        }

        var keys = new CacheTableRepository.RuleKeys(blockCodes, blockMods, itemCodes, itemMods);
        (List<CacheTableRow> rows, long total) = Read(c =>
            CacheTableRepository.Page(c, kinds, filter, sortColumn, descending, keys, offset, limit));
        var result = new List<(CacheTableRow, RuleDecision?)>(rows.Count);
        foreach (CacheTableRow row in rows)
            result.Add((row, rules.Decide(row.Kind == 0 ? RuleTarget.Block : RuleTarget.Item, row.Code, row.ModId)));
        return (result, total);
    }

    /// <summary>Filter suggestions (codes, mod ids, container types). The list is cached for a short time.</summary>
    public List<string> Suggest(string text, int max) {
        if (_labels == null || DateTime.UtcNow - _labelsAtUtc > TimeSpan.FromSeconds(5)) {
            _labels = Read(c => CacheTableRepository.DistinctLabels(c, 5000));
            _labelsAtUtc = DateTime.UtcNow;
        }

        return Suggestions.Match(_labels, text, max);
    }

    /// <summary>Distinct missing block / item codes with counts (see CacheTableRepository.MissingCodes).</summary>
    public List<MissingCodeRow> MissingCodes(int limitPerKind) =>
        Read(c => CacheTableRepository.MissingCodes(c, limitPerKind));

    public List<MissingBlockRow> BlocksInChunk(int cx, int cz) =>
        Read(c => MissingBlockRepository.ListChunk(c, cx, cz));

    /// <summary>Everything the ESP needs for a chunk rectangle: missing blocks and containers with broken slots.</summary>
    public (List<MissingBlockRow> Blocks, List<ContainerSummaryRow> Containers) EspRect(int minCx, int minCz, int maxCx,
        int maxCz, int limit) =>
        Read(c => (MissingBlockRepository.ListRect(c, minCx, minCz, maxCx, maxCz, limit),
            ContainerItemRepository.SummariesInRect(c, minCx, minCz, maxCx, maxCz, limit)));

    public List<string> ModIds() => Read(c => {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string id in MissingBlockRepository.DistinctModIds(c)) set.Add(id);
        foreach ((string modId, long _) in ContainerItemRepository.TopMods(c, 10000)) set.Add(modId);
        return new List<string>(set);
    });

    // ------------------------------------------------------------------ writes

    /// <summary>Replaces the cached broken slots of one container (after it was opened or edited).</summary>
    public void UpsertContainer(int x, int y, int z, int chunkSize, IReadOnlyList<ContainerItemRow> rows) {
        Database.Enqueue(new UpsertContainerOp {
            X = x,
            Y = y,
            Z = z,
            Cx = x / chunkSize,
            Cz = z / chunkSize,
            UtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Items = rows
        });
    }

    public void ForgetBlocks(IReadOnlyList<(int X, int Y, int Z)> positions, IEnumerable<long> columns) {
        if (positions.Count > 0) Database.Enqueue(new DeleteBlocksOp(positions));
        foreach (long key in columns) Database.Enqueue(new RecountColumnOp(ColumnKey.X(key), ColumnKey.Z(key)));
    }

    public void ForgetItems(IReadOnlyList<(int X, int Y, int Z, int Slot)> slots, IEnumerable<long> columns) {
        if (slots.Count > 0) Database.Enqueue(new DeleteItemsOp(slots));
        foreach (long key in columns) Database.Enqueue(new RecountColumnOp(ColumnKey.X(key), ColumnKey.Z(key)));
    }

    public void SetAutofireState(IReadOnlyList<long> columns, int state) {
        if (columns.Count > 0) Database.Enqueue(new SetAutofireStateOp(columns, state));
    }

    public void ClearAutofireState() => Database.Enqueue(new ClearAutofireOp());
}
