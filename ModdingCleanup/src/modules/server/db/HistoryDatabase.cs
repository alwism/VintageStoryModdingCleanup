using System;
using Microsoft.Data.Sqlite;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db.repositories;

namespace ModdingCleanup.modules.server.db;

/// <summary>
///     history.sqlite: the permanent log of every change THIS MOD makes to the save (autofire, admin
///     container edits). old_value / new_value are JSON text so that a future undo feature (FUTURE LIST)
///     can restore them without a schema change. actor = name at the time, actor_uid = permanent player id.
/// </summary>
public sealed class HistoryDatabase : SqliteDatabase {
    public const string FileName = "history.sqlite";

    private const string V1 = @"
CREATE TABLE history (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    ts_utc      INTEGER NOT NULL,            -- unix seconds
    actor       TEXT NOT NULL,               -- admin name or 'autofire'
    action      TEXT NOT NULL,               -- remove_block, replace_block, remove_item, replace_item, count_item
    target_kind TEXT NOT NULL,               -- block | item
    x           INTEGER NULL,
    y           INTEGER NULL,
    z           INTEGER NULL,
    slot_index  INTEGER NULL,
    old_value   TEXT NULL,                   -- JSON
    new_value   TEXT NULL,                   -- JSON
    rule        TEXT NULL,                   -- rule that caused the change (autofire)
    details     TEXT NULL
);
CREATE INDEX ix_history_ts    ON history (ts_utc);
CREATE INDEX ix_history_actor ON history (actor, ts_utc);
CREATE INDEX ix_history_pos   ON history (x, y, z);
CREATE INDEX ix_history_rule  ON history (rule, ts_utc);
";

    // V2: the actor is stored twice: the name at the time of the change (actor) and the player's permanent id.
    // Player renames therefore never break the link; autofire has no id (actor_uid stays NULL).
    private const string V2 = @"
ALTER TABLE history ADD COLUMN actor_uid TEXT NULL;
CREATE INDEX ix_history_uid ON history (actor_uid);
";

    // APPEND future schema changes here.
    private static readonly string[] Migrations = {
        V1,
        V2
    };

    public HistoryDatabase(string folder, ModLog log, Func<CacheSettings> cacheSettings)
        : base(folder, FileName, "History", log, Migrations, () => cacheSettings().MaxBatchSize,
            () => cacheSettings().FlushIntervalMs) { }

    protected override void Apply(SqliteConnection conn, SqliteTransaction tx, DbOp op) {
        switch (op) {
            case HistoryInsertOp insert:
                HistoryRepository.Insert(conn, tx, insert.Entries);
                break;
            case HistoryPurgeOp purge:
                HistoryRepository.Purge(conn, tx, purge);
                break;
        }
    }
}
