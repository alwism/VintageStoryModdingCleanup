using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.db.repositories;

/// <summary>
///     The unified cache table (missing blocks and broken container slots in one list) with filter, sort and
///     "has a rule" state. Everything that comes from the client is a bound parameter or a fixed ORDER BY string.
/// </summary>
public static class CacheTableRepository {
    /// <summary>Codes and mod ids of the enabled rules, per target. Used to compute the rule state in SQL.</summary>
    public sealed record RuleKeys(
        IReadOnlyList<string> BlockCodes,
        IReadOnlyList<string> BlockMods,
        IReadOnlyList<string> ItemCodes,
        IReadOnlyList<string> ItemMods);

    private static string OrderBy(int column, bool descending) {
        string d = descending ? "DESC" : "ASC";
        return column switch {
            0 => $"ruled {d}, code ASC, x ASC, y ASC, z ASC",
            1 => $"kind {d}, code ASC, x ASC, y ASC, z ASC",
            2 => $"x {d}, y {d}, z {d}, slot ASC",
            3 => $"lower(code) {d}, x ASC, y ASC, z ASC, slot ASC",
            4 => $"lower(modid) {d}, lower(code) ASC, x ASC, y ASC, z ASC",
            5 => $"slot {d}, stack {d}, x ASC, y ASC, z ASC",
            _ => "ruled ASC, code ASC, x ASC, y ASC, z ASC"
        };
    }

    /// <summary>SQL expression "1 when a rule matches this entry, else 0". Adds the bound values to the command.</summary>
    private static string RuleExpr(SqliteCommand cmd, string prefix, string codeColumn, string modColumn,
        IReadOnlyList<string> codes, IReadOnlyList<string> mods) {
        if (codes.Count == 0 && mods.Count == 0) return "0";

        var sb = new StringBuilder("CASE");
        AddIn(sb, cmd, prefix + "c", codeColumn, codes);
        AddIn(sb, cmd, prefix + "m", modColumn, mods);
        sb.Append(" ELSE 0 END");
        return sb.ToString();
    }

    private static void AddIn(StringBuilder sb, SqliteCommand cmd, string name, string column,
        IReadOnlyList<string> values) {
        if (values.Count == 0) return;

        sb.Append(" WHEN ").Append(column).Append(" IN (");
        for (int i = 0; i < values.Count; i++) {
            if (i > 0) sb.Append(',');

            string p = "$" + name + i;
            sb.Append(p);
            cmd.Parameters.AddWithValue(p, values[i]);
        }

        sb.Append(") THEN 1");
    }

    /// <summary>kinds: 0 all, 1 blocks, 2 items.</summary>
    public static (List<CacheTableRow> Rows, long Total) Page(SqliteConnection conn, int kinds, string filter,
        int sortColumn, bool descending, RuleKeys rules, int offset, int limit) {
        string f = filter.ToLowerInvariant();

        string Source(SqliteCommand cmd) {
            string ruleBlock = RuleExpr(cmd, "b", "block_code", "mod_id", rules.BlockCodes, rules.BlockMods);
            string ruleItem = RuleExpr(cmd, "i", "item_code", "mod_id", rules.ItemCodes, rules.ItemMods);
            return $@"SELECT 0 AS kind, x, y, z, block_code AS code, mod_id AS modid, '' AS ctype, -1 AS slot,
       0 AS stack, 0 AS iclass, {ruleBlock} AS ruled FROM missing_block
UNION ALL
SELECT 1, x, y, z, item_code, mod_id, container_type, slot_index, stack_size, item_class, {ruleItem} FROM container_item";
        }

        const string where = @"WHERE ($kinds = 0 OR ($kinds = 1 AND kind = 0) OR ($kinds = 2 AND kind = 1))
  AND ($f = '' OR instr(lower(code), $f) > 0 OR instr(lower(modid), $f) > 0 OR instr(lower(ctype), $f) > 0)";

        long total;
        using (SqliteCommand count = conn.CreateCommand()) {
            count.CommandText = "SELECT COUNT(*) FROM (" + Source(count) + ") " + where;
            count.Parameters.AddWithValue("$kinds", kinds);
            count.Parameters.AddWithValue("$f", f);
            total = Convert.ToInt64(count.ExecuteScalar());
        }

        var list = new List<CacheTableRow>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT kind, x, y, z, code, modid, ctype, slot, stack, iclass FROM (" + Source(cmd) + ") " +
                          where + " ORDER BY " + OrderBy(sortColumn, descending) + " LIMIT $lim OFFSET $off";
        cmd.Parameters.AddWithValue("$kinds", kinds);
        cmd.Parameters.AddWithValue("$f", f);
        cmd.Parameters.AddWithValue("$lim", limit);
        cmd.Parameters.AddWithValue("$off", offset);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new CacheTableRow(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetString(4),
                r.GetString(5), r.GetString(6), r.GetInt32(7), r.GetInt32(8), r.GetInt32(9)));
        return (list, total);
    }

    /// <summary>Distinct codes and mod ids of the cache (filter suggestions), capped.</summary>
    public static List<string> DistinctLabels(SqliteConnection conn, int limit) {
        var list = new List<string>();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT v FROM (
    SELECT block_code AS v FROM missing_block GROUP BY block_code
    UNION SELECT mod_id FROM missing_block GROUP BY mod_id
    UNION SELECT item_code FROM container_item GROUP BY item_code
    UNION SELECT mod_id FROM container_item GROUP BY mod_id
    UNION SELECT container_type FROM container_item GROUP BY container_type
) WHERE v <> '' ORDER BY v LIMIT $lim";
        cmd.Parameters.AddWithValue("$lim", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    /// <summary>Distinct missing block codes and item codes with their counts, most frequent first, capped per kind.</summary>
    public static List<MissingCodeRow> MissingCodes(SqliteConnection conn, int limitPerKind) {
        var list = new List<MissingCodeRow>();
        (int Kind, string Sql)[] queries = {
            (0, "SELECT block_code, mod_id, COUNT(*) AS n FROM missing_block GROUP BY block_code, mod_id ORDER BY n DESC, block_code LIMIT $lim"),
            (1, "SELECT item_code, mod_id, COUNT(*) AS n FROM container_item GROUP BY item_code, mod_id ORDER BY n DESC, item_code LIMIT $lim")
        };
        foreach ((int kind, string sql) in queries) {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("$lim", limitPerKind);
            using SqliteDataReader r = cmd.ExecuteReader();
            while (r.Read()) list.Add(new MissingCodeRow(kind, r.GetString(0), r.GetString(1), r.GetInt64(2)));
        }

        return list;
    }
}
