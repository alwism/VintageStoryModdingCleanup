using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.db.repositories;

/// <summary>All SQL touching chunk_status (and the per-column replace of the row tables).</summary>
public static class ChunkStatusRepository {
    // ------------------------------------------------------------------ writes (writer thread)

    public static void WriteColumn(SqliteConnection conn, SqliteTransaction tx, ColumnWriteOp w) {
        if (!w.KeepExistingRows) {
            MissingBlockRepository.DeleteChunk(conn, tx, w.Cx, w.Cz);
            ContainerItemRepository.DeleteChunk(conn, tx, w.Cx, w.Cz);
            MissingBlockRepository.InsertMany(conn, tx, w.Cx, w.Cz, w.Blocks, w.ScannedUtcSeconds);
            ContainerItemRepository.InsertMany(conn, tx, w.Cx, w.Cz, w.Items, w.ScannedUtcSeconds);
        }

        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
INSERT INTO chunk_status(chunk_x, chunk_z, state, scanned_utc, missing_blocks, broken_slots)
VALUES($cx, $cz, $state, $ts,
        (SELECT COUNT(*) FROM missing_block WHERE chunk_x = $cx AND chunk_z = $cz),
        (SELECT COUNT(*) FROM container_item WHERE chunk_x = $cx AND chunk_z = $cz))
ON CONFLICT(chunk_x, chunk_z) DO UPDATE SET
    state = excluded.state,
    scanned_utc = excluded.scanned_utc,
    missing_blocks = excluded.missing_blocks,
    broken_slots = excluded.broken_slots";
        cmd.Parameters.AddWithValue("$cx", w.Cx);
        cmd.Parameters.AddWithValue("$cz", w.Cz);
        cmd.Parameters.AddWithValue("$state", w.State);
        cmd.Parameters.AddWithValue("$ts", w.ScannedUtcSeconds);
        cmd.ExecuteNonQuery();
    }

    public static void ResetAll(SqliteConnection conn, SqliteTransaction tx) {
        SqliteDatabase.Exec(conn, tx, "DELETE FROM missing_block");
        SqliteDatabase.Exec(conn, tx, "DELETE FROM container_item");
        SqliteDatabase.Exec(conn, tx, "DELETE FROM chunk_status");
    }

    public static void MarkSeen(SqliteConnection conn, SqliteTransaction tx, IReadOnlyList<long> keys) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            "INSERT OR IGNORE INTO chunk_status(chunk_x, chunk_z, state, scanned_utc) VALUES($cx, $cz, 0, 0)";
        SqliteParameter pcx = cmd.Parameters.Add("$cx", SqliteType.Integer);
        SqliteParameter pcz = cmd.Parameters.Add("$cz", SqliteType.Integer);
        foreach (long key in keys) {
            pcx.Value = ColumnKey.X(key);
            pcz.Value = ColumnKey.Z(key);
            cmd.ExecuteNonQuery();
        }
    }

    public static void SetAutofire(SqliteConnection conn, SqliteTransaction tx, IReadOnlyList<long> keys, int state) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE chunk_status SET autofire = $s WHERE chunk_x = $cx AND chunk_z = $cz";
        cmd.Parameters.AddWithValue("$s", state);
        SqliteParameter pcx = cmd.Parameters.Add("$cx", SqliteType.Integer);
        SqliteParameter pcz = cmd.Parameters.Add("$cz", SqliteType.Integer);
        foreach (long key in keys) {
            pcx.Value = ColumnKey.X(key);
            pcz.Value = ColumnKey.Z(key);
            cmd.ExecuteNonQuery();
        }
    }

    public static void ClearAutofire(SqliteConnection conn, SqliteTransaction tx) =>
        SqliteDatabase.Exec(conn, tx, "UPDATE chunk_status SET autofire = 0 WHERE autofire <> 0");

    public static void Recount(SqliteConnection conn, SqliteTransaction tx, int cx, int cz) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
UPDATE chunk_status SET
    missing_blocks = (SELECT COUNT(*) FROM missing_block WHERE chunk_x = $cx AND chunk_z = $cz),
    broken_slots   = (SELECT COUNT(*) FROM container_item WHERE chunk_x = $cx AND chunk_z = $cz)
WHERE chunk_x = $cx AND chunk_z = $cz";
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        cmd.ExecuteNonQuery();
    }

    // ------------------------------------------------------------------ reads

    public static bool IsColumnScanned(SqliteConnection conn, int cx, int cz) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT state FROM chunk_status WHERE chunk_x = $cx AND chunk_z = $cz";
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        object? v = cmd.ExecuteScalar();
        return v != null && Convert.ToInt32(v) == ColumnState.Scanned;
    }

    /// <summary>Counts of columns per state: pending, scanned, failed.</summary>
    public static (long Pending, long Scanned, long Failed) CountByState(SqliteConnection conn) {
        long p = 0, s = 0, f = 0;
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT state, COUNT(*) FROM chunk_status GROUP BY state";
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) {
            int state = r.GetInt32(0);
            long n = r.GetInt64(1);
            if (state == ColumnState.Pending) p = n;
            else if (state == ColumnState.Scanned) s = n;
            else if (state == ColumnState.Failed) f = n;
        }

        return (p, s, f);
    }

    /// <summary>All scanned columns that contain at least one missing block or broken slot (autofire work list).</summary>
    public static List<long> ListColumnsWithFindings(SqliteConnection conn) {
        var list = new List<long>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText =
            "SELECT chunk_x, chunk_z FROM chunk_status WHERE state = 1 AND (missing_blocks > 0 OR broken_slots > 0) ORDER BY chunk_x, chunk_z";
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ColumnKey.Pack(r.GetInt32(0), r.GetInt32(1)));
        return list;
    }

    /// <summary>Rows of chunk_status inside a chunk rectangle (inclusive), for the map layer.</summary>
    public static CacheStats GetStats(SqliteConnection conn) {
        var stats = new CacheStats();
        (stats.PendingColumns, stats.ScannedColumns, stats.FailedColumns) = CountByState(conn);
        stats.MissingBlocks = SqliteDatabase.Scalar(conn, "SELECT COUNT(*) FROM missing_block");
        stats.ContainersWithMissingItems = SqliteDatabase.Scalar(conn,
            "SELECT COUNT(*) FROM (SELECT 1 FROM container_item GROUP BY x, y, z)");
        stats.BrokenSlots = SqliteDatabase.Scalar(conn, "SELECT COUNT(*) FROM container_item");
        stats.DistinctModIds = SqliteDatabase.Scalar(conn,
            "SELECT COUNT(*) FROM (SELECT mod_id FROM missing_block UNION SELECT mod_id FROM container_item)");
        stats.TopBlockMods.AddRange(MissingBlockRepository.TopMods(conn, 5));
        stats.TopItemMods.AddRange(ContainerItemRepository.TopMods(conn, 5));
        return stats;
    }
}
