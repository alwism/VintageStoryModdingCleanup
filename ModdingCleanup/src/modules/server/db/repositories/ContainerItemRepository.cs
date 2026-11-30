using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.db.repositories;

public static class ContainerItemRepository {
    private const string Select =
        "SELECT x, y, z, container_type, slot_index, item_code, item_class, mod_id, stack_size FROM container_item";
    // ------------------------------------------------------------------ writes

    public static void DeleteChunk(SqliteConnection conn, SqliteTransaction tx, int cx, int cz) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM container_item WHERE chunk_x = $cx AND chunk_z = $cz";
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        cmd.ExecuteNonQuery();
    }

    public static void InsertMany(SqliteConnection conn, SqliteTransaction tx, int cx, int cz,
        IReadOnlyList<ContainerItemRow> rows, long utc) {
        if (rows.Count == 0) return;

        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            @"INSERT OR REPLACE INTO container_item(x, y, z, chunk_x, chunk_z, container_type, slot_index, item_code, item_class, mod_id, stack_size, seen_utc)
VALUES($x, $y, $z, $cx, $cz, $type, $slot, $code, $class, $mod, $size, $ts)";
        SqliteParameter px = cmd.Parameters.Add("$x", SqliteType.Integer);
        SqliteParameter py = cmd.Parameters.Add("$y", SqliteType.Integer);
        SqliteParameter pz = cmd.Parameters.Add("$z", SqliteType.Integer);
        SqliteParameter ptype = cmd.Parameters.Add("$type", SqliteType.Text);
        SqliteParameter pslot = cmd.Parameters.Add("$slot", SqliteType.Integer);
        SqliteParameter pcode = cmd.Parameters.Add("$code", SqliteType.Text);
        SqliteParameter pclass = cmd.Parameters.Add("$class", SqliteType.Integer);
        SqliteParameter pmod = cmd.Parameters.Add("$mod", SqliteType.Text);
        SqliteParameter psize = cmd.Parameters.Add("$size", SqliteType.Integer);
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        cmd.Parameters.AddWithValue("$ts", utc);
        foreach (ContainerItemRow row in rows) {
            px.Value = row.X;
            py.Value = row.Y;
            pz.Value = row.Z;
            ptype.Value = row.ContainerType;
            pslot.Value = row.SlotIndex;
            pcode.Value = row.ItemCode;
            pclass.Value = row.ItemClass;
            pmod.Value = row.ModId;
            psize.Value = row.StackSize;
            cmd.ExecuteNonQuery();
        }
    }

    public static void Delete(SqliteConnection conn, SqliteTransaction tx,
        IReadOnlyList<(int X, int Y, int Z, int Slot)> slots) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM container_item WHERE x = $x AND y = $y AND z = $z AND slot_index = $s";
        SqliteParameter px = cmd.Parameters.Add("$x", SqliteType.Integer);
        SqliteParameter py = cmd.Parameters.Add("$y", SqliteType.Integer);
        SqliteParameter pz = cmd.Parameters.Add("$z", SqliteType.Integer);
        SqliteParameter ps = cmd.Parameters.Add("$s", SqliteType.Integer);
        foreach ((int x, int y, int z, int s) in slots) {
            px.Value = x;
            py.Value = y;
            pz.Value = z;
            ps.Value = s;
            cmd.ExecuteNonQuery();
        }
    }

    public static void ReplaceContainer(SqliteConnection conn, SqliteTransaction tx, UpsertContainerOp u) {
        using (SqliteCommand cmd = conn.CreateCommand()) {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM container_item WHERE x = $x AND y = $y AND z = $z";
            cmd.Parameters.AddWithValue("$x", u.X);
            cmd.Parameters.AddWithValue("$y", u.Y);
            cmd.Parameters.AddWithValue("$z", u.Z);
            cmd.ExecuteNonQuery();
        }

        InsertMany(conn, tx, u.Cx, u.Cz, u.Items, u.UtcSeconds);
    }

    // ------------------------------------------------------------------ reads

    public static List<ContainerItemRow> ListChunk(SqliteConnection conn, int cx, int cz) {
        var list = new List<ContainerItemRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = Select + " WHERE chunk_x = $cx AND chunk_z = $cz ORDER BY x, y, z, slot_index";
        cmd.Parameters.AddWithValue("$cx", cx);
        cmd.Parameters.AddWithValue("$cz", cz);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(Read(r));
        return list;
    }

    /// <summary>One summary row per container inside a chunk rectangle (inclusive). Used by the ESP.</summary>
    public static List<ContainerSummaryRow> SummariesInRect(SqliteConnection conn, int minCx, int minCz, int maxCx,
        int maxCz, int limit) {
        var list = new List<ContainerSummaryRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT x, y, z, MIN(container_type), group_concat(DISTINCT mod_id), MIN(item_code), COUNT(*)
FROM container_item WHERE chunk_x BETWEEN $a AND $b AND chunk_z BETWEEN $c AND $d GROUP BY x, y, z LIMIT $lim";
        cmd.Parameters.AddWithValue("$a", minCx);
        cmd.Parameters.AddWithValue("$b", maxCx);
        cmd.Parameters.AddWithValue("$c", minCz);
        cmd.Parameters.AddWithValue("$d", maxCz);
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new ContainerSummaryRow(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3),
                r.GetString(4), r.GetString(5), r.GetInt32(6)));
        return list;
    }

    public static List<ItemGroupRow> GroupByCode(SqliteConnection conn) {
        var list = new List<ItemGroupRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText =
            "SELECT item_code, item_class, mod_id, COUNT(*) FROM container_item GROUP BY item_code, item_class, mod_id ORDER BY mod_id, item_code";
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new ItemGroupRow(0, 0, r.GetString(0), r.GetInt32(1), r.GetString(2), r.GetInt64(3)));
        return list;
    }

    public static List<(string ModId, long Count)> TopMods(SqliteConnection conn, int limit) {
        var list = new List<(string, long)>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT mod_id, COUNT(*) c FROM container_item GROUP BY mod_id ORDER BY c DESC LIMIT $lim";
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetString(0), r.GetInt64(1)));
        return list;
    }

    private static ContainerItemRow Read(SqliteDataReader r) =>
        new(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), r.GetInt32(4), r.GetString(5), r.GetInt32(6),
            r.GetString(7), r.GetInt32(8));
}
