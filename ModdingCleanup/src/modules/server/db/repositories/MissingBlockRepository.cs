using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.db.repositories;

public static class MissingBlockRepository {
    // ------------------------------------------------------------------ writes

    public static void DeleteChunk(SqliteConnection conn, SqliteTransaction tx, int cx, int cz) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM missing_block WHERE chunk_x = $cx AND chunk_z = $cz";
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        cmd.ExecuteNonQuery();
    }

    public static void InsertMany(SqliteConnection conn, SqliteTransaction tx, int cx, int cz,
        IReadOnlyList<MissingBlockRow> rows, long utc) {
        if (rows.Count == 0) return;

        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            @"INSERT OR REPLACE INTO missing_block(x, y, z, chunk_x, chunk_z, block_code, mod_id, seen_utc)
VALUES($x, $y, $z, $cx, $cz, $code, $mod, $ts)";
        SqliteParameter px = cmd.Parameters.Add("$x", SqliteType.Integer);
        SqliteParameter py = cmd.Parameters.Add("$y", SqliteType.Integer);
        SqliteParameter pz = cmd.Parameters.Add("$z", SqliteType.Integer);
        SqliteParameter pcode = cmd.Parameters.Add("$code", SqliteType.Text);
        SqliteParameter pmod = cmd.Parameters.Add("$mod", SqliteType.Text);
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        cmd.Parameters.AddWithValue("$ts", utc);
        foreach (MissingBlockRow row in rows) {
            px.Value = row.X;
            py.Value = row.Y;
            pz.Value = row.Z;
            pcode.Value = row.BlockCode;
            pmod.Value = row.ModId;
            cmd.ExecuteNonQuery();
        }
    }

    public static void Delete(SqliteConnection conn, SqliteTransaction tx,
        IReadOnlyList<(int X, int Y, int Z)> positions) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM missing_block WHERE x = $x AND y = $y AND z = $z";
        SqliteParameter px = cmd.Parameters.Add("$x", SqliteType.Integer);
        SqliteParameter py = cmd.Parameters.Add("$y", SqliteType.Integer);
        SqliteParameter pz = cmd.Parameters.Add("$z", SqliteType.Integer);
        foreach ((int x, int y, int z) in positions) {
            px.Value = x;
            py.Value = y;
            pz.Value = z;
            cmd.ExecuteNonQuery();
        }
    }

    // ------------------------------------------------------------------ reads

    public static List<MissingBlockRow> ListChunk(SqliteConnection conn, int cx, int cz) {
        var list = new List<MissingBlockRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText =
            "SELECT x, y, z, block_code, mod_id FROM missing_block WHERE chunk_x = $cx AND chunk_z = $cz ORDER BY y, x, z";
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(Read(r));
        return list;
    }

    /// <summary>All missing blocks inside a chunk rectangle (inclusive). Used by the ESP.</summary>
    public static List<MissingBlockRow> ListRect(SqliteConnection conn, int minCx, int minCz, int maxCx, int maxCz,
        int limit) {
        var list = new List<MissingBlockRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT x, y, z, block_code, mod_id FROM missing_block
WHERE chunk_x BETWEEN $a AND $b AND chunk_z BETWEEN $c AND $d LIMIT $lim";
        cmd.Parameters.AddWithValue("$a", minCx);
        cmd.Parameters.AddWithValue("$b", maxCx);
        cmd.Parameters.AddWithValue("$c", minCz);
        cmd.Parameters.AddWithValue("$d", maxCz);
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(Read(r));
        return list;
    }

    /// <summary>Groups by chunk, code and mod for one column (autofire planning / dry run).</summary>
    public static List<BlockGroupRow> GroupByCode(SqliteConnection conn) {
        var list = new List<BlockGroupRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText =
            "SELECT block_code, mod_id, COUNT(*) FROM missing_block GROUP BY block_code, mod_id ORDER BY mod_id, block_code";
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new BlockGroupRow(0, 0, r.GetString(0), r.GetString(1), r.GetInt64(2)));
        return list;
    }

    public static List<(string ModId, long Count)> TopMods(SqliteConnection conn, int limit) {
        var list = new List<(string, long)>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT mod_id, COUNT(*) c FROM missing_block GROUP BY mod_id ORDER BY c DESC LIMIT $lim";
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetString(0), r.GetInt64(1)));
        return list;
    }

    public static List<string> DistinctModIds(SqliteConnection conn) {
        var list = new List<string>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT mod_id FROM missing_block ORDER BY mod_id";
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    private static MissingBlockRow Read(SqliteDataReader r) =>
        new(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), r.GetString(4));
}
