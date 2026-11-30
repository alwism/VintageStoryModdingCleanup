using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace ModdingCleanup.modules.server.db;

/// <summary>
///     Minimal schema migration helper based on "PRAGMA user_version".
///     migrations[i] upgrades schema version i to i + 1. To change a schema later, APPEND a new entry;
///     never edit an entry that has shipped.
/// </summary>
public static class SqliteMigrator {
    public static int Migrate(SqliteConnection connection, IReadOnlyList<string> migrations) {
        int version = GetUserVersion(connection);

        if (version > migrations.Count)
            throw new InvalidOperationException(
                $"The database has schema version {version}, this mod only knows version {migrations.Count}. It was written by a newer version of the mod.");

        for (int i = version; i < migrations.Count; i++) {
            using SqliteTransaction tx = connection.BeginTransaction();

            using (SqliteCommand cmd = connection.CreateCommand()) {
                cmd.Transaction = tx;
                cmd.CommandText = migrations[i];
                cmd.ExecuteNonQuery();
            }

            using (SqliteCommand cmd = connection.CreateCommand()) {
                cmd.Transaction = tx;
                cmd.CommandText = "PRAGMA user_version = " + (i + 1);
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
        }

        return migrations.Count;
    }

    public static int GetUserVersion(SqliteConnection connection) {
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}
