using System;
using Microsoft.Data.Sqlite;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db.repositories;

namespace ModdingCleanup.modules.server.db;

/// <summary>
///     cache.sqlite: everything the scanner found. It can be deleted at any time; the mod rebuilds it.
///     This class owns the file, the schema and the writer thread. SQL lives in the repositories.
/// </summary>
public sealed class CacheDatabase : SqliteDatabase {
    public const string FileName = "cache.sqlite";

    private const string V1 = @"
CREATE TABLE meta (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

-- One row per chunk column known from the save. state: 0 pending, 1 scanned, 2 failed.
CREATE TABLE chunk_status (
    chunk_x      INTEGER NOT NULL,
    chunk_z      INTEGER NOT NULL,
    state        INTEGER NOT NULL,
    scanned_utc  INTEGER NOT NULL,
    missing_blocks INTEGER NOT NULL DEFAULT 0,
    broken_slots   INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY (chunk_x, chunk_z)
) WITHOUT ROWID;

CREATE TABLE missing_block (
    id         INTEGER PRIMARY KEY AUTOINCREMENT,
    x          INTEGER NOT NULL,
    y          INTEGER NOT NULL,
    z          INTEGER NOT NULL,
    chunk_x    INTEGER NOT NULL,
    chunk_z    INTEGER NOT NULL,
    block_code TEXT NOT NULL,
    mod_id     TEXT NOT NULL,
    seen_utc   INTEGER NOT NULL
);
CREATE UNIQUE INDEX ux_missing_block_pos   ON missing_block (x, y, z);
CREATE INDEX        ix_missing_block_chunk ON missing_block (chunk_x, chunk_z);
CREATE INDEX        ix_missing_block_mod   ON missing_block (mod_id, block_code);

CREATE TABLE container_item (
    id             INTEGER PRIMARY KEY AUTOINCREMENT,
    x              INTEGER NOT NULL,
    y              INTEGER NOT NULL,
    z              INTEGER NOT NULL,
    chunk_x        INTEGER NOT NULL,
    chunk_z        INTEGER NOT NULL,
    container_type TEXT NOT NULL,
    slot_index     INTEGER NOT NULL,
    item_code      TEXT NOT NULL,
    item_class     INTEGER NOT NULL,        -- 0 block, 1 item
    mod_id         TEXT NOT NULL,
    stack_size     INTEGER NOT NULL,
    seen_utc       INTEGER NOT NULL
);
CREATE UNIQUE INDEX ux_container_item_slot  ON container_item (x, y, z, slot_index);
CREATE INDEX        ix_container_item_chunk ON container_item (chunk_x, chunk_z);
CREATE INDEX        ix_container_item_mod   ON container_item (mod_id, item_code);

CREATE TABLE leftover_entity (
    id             INTEGER PRIMARY KEY AUTOINCREMENT,
    entity_id      INTEGER NOT NULL,
    x              REAL NOT NULL,
    y              REAL NOT NULL,
    z              REAL NOT NULL,
    chunk_x        INTEGER NOT NULL,
    chunk_z        INTEGER NOT NULL,
    entity_code    TEXT NOT NULL,
    mod_id         TEXT NOT NULL,
    held_item_code TEXT NULL,
    seen_utc       INTEGER NOT NULL
);
CREATE INDEX ix_leftover_entity_chunk ON leftover_entity (chunk_x, chunk_z);
CREATE INDEX ix_leftover_entity_mod   ON leftover_entity (mod_id, entity_code);
";

    // V2: entities were dropped from the project (user decision 2026-10-27). Remove the unused table.
    private const string V2 = @"
DROP TABLE IF EXISTS leftover_entity;
";

    // V3: autofire progress per chunk column for the admin map layer (0 none, 1 planned, 2 current, 3 done).
    private const string V3 = @"
ALTER TABLE chunk_status ADD COLUMN autofire INTEGER NOT NULL DEFAULT 0;
";

    // APPEND future schema changes here (index 3 = version 3 -> 4, ...). Never edit an existing entry.
    private static readonly string[] Migrations = {
        V1, V2, V3
    };

    public CacheDatabase(string folder, ModLog log, Func<CacheSettings> settings)
        : base(folder, FileName, "Cache", log, Migrations, () => settings().MaxBatchSize,
            () => settings().FlushIntervalMs) { }

    protected override void Apply(SqliteConnection conn, SqliteTransaction tx, DbOp op) {
        switch (op) {
            case ColumnWriteOp w:
                ChunkStatusRepository.WriteColumn(conn, tx, w);
                break;
            case ResetOp:
                ChunkStatusRepository.ResetAll(conn, tx);
                break;
            case MetaOp m:
                MetaRepository.Set(conn, tx, m.Key, m.Value);
                break;
            case ColumnsSeenOp seen:
                ChunkStatusRepository.MarkSeen(conn, tx, seen.Keys);
                break;
            case DeleteBlocksOp d:
                MissingBlockRepository.Delete(conn, tx, d.Positions);
                break;
            case DeleteItemsOp d:
                ContainerItemRepository.Delete(conn, tx, d.Slots);
                break;
            case UpsertContainerOp u:
                ContainerItemRepository.ReplaceContainer(conn, tx, u);
                ChunkStatusRepository.Recount(conn, tx, u.Cx, u.Cz);
                break;
            case SetAutofireStateOp s:
                ChunkStatusRepository.SetAutofire(conn, tx, s.Keys, s.State);
                break;
            case ClearAutofireOp:
                ChunkStatusRepository.ClearAutofire(conn, tx);
                break;
            case RecountColumnOp r:
                ChunkStatusRepository.Recount(conn, tx, r.Cx, r.Cz);
                break;
        }
    }
}
