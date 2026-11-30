using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.db.repositories;

public static class HistoryRepository {
    public static void Insert(SqliteConnection conn, SqliteTransaction tx, IReadOnlyList<HistoryEntry> entries) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            @"INSERT INTO history(ts_utc, actor, actor_uid, action, target_kind, x, y, z, slot_index, old_value, new_value, rule, details)
VALUES($ts, $actor, $uid, $action, $kind, $x, $y, $z, $slot, $old, $new, $rule, $details)";
        SqliteParameter pts = cmd.Parameters.Add("$ts", SqliteType.Integer);
        SqliteParameter pactor = cmd.Parameters.Add("$actor", SqliteType.Text);
        SqliteParameter puid = cmd.Parameters.Add("$uid", SqliteType.Text);
        SqliteParameter paction = cmd.Parameters.Add("$action", SqliteType.Text);
        SqliteParameter pkind = cmd.Parameters.Add("$kind", SqliteType.Text);
        SqliteParameter px = cmd.Parameters.Add("$x", SqliteType.Integer);
        SqliteParameter py = cmd.Parameters.Add("$y", SqliteType.Integer);
        SqliteParameter pz = cmd.Parameters.Add("$z", SqliteType.Integer);
        SqliteParameter pslot = cmd.Parameters.Add("$slot", SqliteType.Integer);
        SqliteParameter pold = cmd.Parameters.Add("$old", SqliteType.Text);
        SqliteParameter pnew = cmd.Parameters.Add("$new", SqliteType.Text);
        SqliteParameter prule = cmd.Parameters.Add("$rule", SqliteType.Text);
        SqliteParameter pdetails = cmd.Parameters.Add("$details", SqliteType.Text);
        foreach (HistoryEntry e in entries) {
            pts.Value = e.TsUtc;
            pactor.Value = e.Actor;
            puid.Value = e.ActorUid.Length == 0 ? DBNull.Value : e.ActorUid;
            paction.Value = e.Action;
            pkind.Value = e.TargetKind;
            px.Value = (object?) e.X ?? DBNull.Value;
            py.Value = (object?) e.Y ?? DBNull.Value;
            pz.Value = (object?) e.Z ?? DBNull.Value;
            pslot.Value = (object?) e.SlotIndex ?? DBNull.Value;
            pold.Value = e.OldValue;
            pnew.Value = e.NewValue;
            prule.Value = e.Rule;
            pdetails.Value = e.Details;
            cmd.ExecuteNonQuery();
        }
    }

    public static void Purge(SqliteConnection conn, SqliteTransaction tx, HistoryPurgeOp op) {
        if (op.RetentionDays > 0) {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM history WHERE ts_utc < $limit";
            cmd.Parameters.AddWithValue("$limit", op.NowUtcSeconds - op.RetentionDays * 86400L);
            cmd.ExecuteNonQuery();
        }

        if (op.RetentionMaxRows > 0) {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM history WHERE id <= (SELECT MAX(id) FROM history) - $max";
            cmd.Parameters.AddWithValue("$max", op.RetentionMaxRows);
            cmd.ExecuteNonQuery();
        }
    }

    public static long Count(SqliteConnection conn) => SqliteDatabase.Scalar(conn, "SELECT COUNT(*) FROM history");

    private const string Columns =
        "id, ts_utc, actor, action, target_kind, x, y, z, slot_index, old_value, new_value, rule, details, actor_uid";

    /// <summary>Newest first. Empty actor / rule = no filter.</summary>
    public static List<HistoryEntry> Query(SqliteConnection conn, int limit, string actor, string rule) {
        var list = new List<HistoryEntry>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + Columns +
                          " FROM history WHERE ($actor = '' OR actor = $actor) AND ($rule = '' OR rule = $rule) ORDER BY id DESC LIMIT $lim";
        cmd.Parameters.AddWithValue("$actor", actor);
        cmd.Parameters.AddWithValue("$rule", rule);
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadEntry(r));
        return list;
    }

    /// <summary>
    ///     ORDER BY text for the history table. Only these fixed strings are ever used (never client text).
    ///     Column 0 = time: newest first (the view shows the rows of the page oldest first).
    /// </summary>
    private static string OrderBy(int column, bool descending) {
        string dir = descending ? "DESC" : "ASC";
        return column switch {
            1 => $"lower(actor) {dir}, id DESC",
            2 => $"action {dir}, id DESC",
            3 => $"x {dir}, y {dir}, z {dir}, id DESC",
            4 => $"lower(ifnull(old_value, '')) {dir}, id DESC",
            _ => "id DESC"
        };
    }

    /// <summary>
    ///     One page for the history table. Filter = case-insensitive "contains" on actor, action, rule and old/new
    ///     value; empty = no filter. offset 0 = first page of the chosen order. Returns the rows and the total.
    /// </summary>
    public static (List<HistoryEntry> Rows, long Total) Page(SqliteConnection conn, int offset, int limit,
        string filter, int sortColumn, bool descending) {
        const string where = @"WHERE ($f = '' OR instr(lower(actor), $f) > 0 OR instr(lower(action), $f) > 0
   OR instr(lower(ifnull(rule, '')), $f) > 0 OR instr(lower(ifnull(old_value, '')), $f) > 0
   OR instr(lower(ifnull(new_value, '')), $f) > 0)";
        string f = filter.ToLowerInvariant();
        long total;
        using (SqliteCommand count = conn.CreateCommand()) {
            count.CommandText = "SELECT COUNT(*) FROM history " + where;
            count.Parameters.AddWithValue("$f", f);
            total = Convert.ToInt64(count.ExecuteScalar());
        }

        var list = new List<HistoryEntry>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT " + Columns + " FROM history " + where + " ORDER BY " +
                          OrderBy(sortColumn, descending) + " LIMIT $lim OFFSET $off";
        cmd.Parameters.AddWithValue("$f", f);
        cmd.Parameters.AddWithValue("$lim", limit);
        cmd.Parameters.AddWithValue("$off", offset);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadEntry(r));
        return (list, total);
    }

    /// <summary>Every distinct actor, action and rule text (for the filter suggestions).</summary>
    public static List<string> DistinctLabels(SqliteConnection conn, int limit) {
        var list = new List<string>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT v FROM (
    SELECT actor AS v FROM history GROUP BY actor
    UNION SELECT action FROM history GROUP BY action
    UNION SELECT rule FROM history WHERE rule IS NOT NULL AND rule <> '' GROUP BY rule
) ORDER BY v LIMIT $lim";
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    private static HistoryEntry ReadEntry(SqliteDataReader r) => new() {
        Id = r.GetInt64(0),
        TsUtc = r.GetInt64(1),
        Actor = r.GetString(2),
        Action = r.GetString(3),
        TargetKind = r.GetString(4),
        X = r.IsDBNull(5) ? null : r.GetInt32(5),
        Y = r.IsDBNull(6) ? null : r.GetInt32(6),
        Z = r.IsDBNull(7) ? null : r.GetInt32(7),
        SlotIndex = r.IsDBNull(8) ? null : r.GetInt32(8),
        OldValue = r.IsDBNull(9) ? "" : r.GetString(9),
        NewValue = r.IsDBNull(10) ? "" : r.GetString(10),
        Rule = r.IsDBNull(11) ? "" : r.GetString(11),
        Details = r.IsDBNull(12) ? "" : r.GetString(12),
        ActorUid = r.IsDBNull(13) ? "" : r.GetString(13)
    };

    /// <summary>Counts per action for the history summary.</summary>
    public static List<(string Action, long Count)> CountByAction(SqliteConnection conn) {
        var list = new List<(string, long)>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT action, COUNT(*) FROM history GROUP BY action ORDER BY 2 DESC";
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetString(0), r.GetInt64(1)));
        return list;
    }
}
