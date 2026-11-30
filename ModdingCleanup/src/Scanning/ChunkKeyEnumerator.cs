using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.db.repositories;

namespace ModdingCleanup.Scanning;

/// <summary>
///     Lists the chunk columns that exist in the world save, WITHOUT loading anything into the game.
///     The server API has no call to list stored chunks, so this reads ONLY the key column of the
///     "mapchunk" table of the world's .vcdbs file (one row per generated chunk column; see
///     wiki Modding:VCDBS_format) through a separate read-only SQLite connection on a background thread.
///     Safety for the running game:
///     * Each page of keys is its own short query (keyset pagination, no long-lived read transaction),
///     so the game's own writes are never blocked for long.
///     * If the file is busy the page is retried; if it stays busy the enumeration reports an error.
///     * Only the key column is read. Chunk data is never decoded here.
///     Key layout (wiki, least significant bit first): chunkX 21 bits, guard 1, dimension-low 5,
///     chunkZ 21, guard 1, dimension-high 5, chunkY 9, reserved 1. World coordinates are non-negative.
///     Only dimension 0 is scanned. The guard bits are ignored because the wiki does not say what they hold.
///     A sanity check against the world size aborts the scan if the decoding does not match.
/// </summary>
public sealed class ChunkKeyEnumerator : IDisposable {
    private const int PageSize = 2000;
    private const int MaxQueued = 10000;
    private readonly CacheDatabase cache;
    private readonly ModLog log;
    private readonly int mapChunksX;
    private readonly int mapChunksZ;
    private readonly ConcurrentQueue<long> queue = new();

    private readonly string worldDbPath;

    /// <summary>True when the save file contains no chunk columns yet (for example a brand-new world).</summary>
    public volatile bool EmptySave;

    /// <summary>Set when the enumeration failed. The scan cannot continue.</summary>
    public volatile string? Error;

    /// <summary>True after the last key was read (the queue may still hold unprocessed columns).</summary>
    public volatile bool Finished;
    private long alreadyScanned;
    private volatile bool stop;

    private Thread? thread;
    private long totalColumns;

    public ChunkKeyEnumerator(string worldDbPath, CacheDatabase cache, int mapChunksX, int mapChunksZ, ModLog log) {
        this.worldDbPath = worldDbPath;
        this.cache = cache;
        this.mapChunksX = mapChunksX;
        this.mapChunksZ = mapChunksZ;
        this.log = log;
    }

    /// <summary>Total number of columns in the save (-1 while still being counted).</summary>
    public long TotalColumns => Interlocked.Read(ref totalColumns);

    /// <summary>Columns skipped because the cache already marks them as scanned.</summary>
    public long AlreadyScanned => Interlocked.Read(ref alreadyScanned);

    public int QueuedCount => queue.Count;

    public void Dispose() {
        stop = true;
        thread?.Join(3000);
    }

    public bool TryDequeue(out int cx, out int cz) {
        if (queue.TryDequeue(out long key)) {
            cx = ColumnKey.X(key);
            cz = ColumnKey.Z(key);
            return true;
        }

        cx = cz = 0;
        return false;
    }

    public void Start() {
        Interlocked.Exchange(ref totalColumns, -1);
        thread = new Thread(Run) {
            IsBackground = true,
            Name = "moddingcleanup-key-enumerator"
        };
        thread.Start();
    }

    public void Stop() {
        stop = true;
    }

    // ------------------------------------------------------------------------------ thread

    private void Run() {
        try {
            using SqliteConnection cacheConn = cache.OpenReadConnection();
            var seen = new List<long>(PageSize);
            using SqliteConnection conn = OpenWorldDb();

            long total = ScalarWithRetry(conn, "SELECT COUNT(*) FROM mapchunk");
            Interlocked.Exchange(ref totalColumns, total);
            log.Info($"Save file lists {total} chunk columns.");

            if (total == 0) {
                // Not an error: a new world has nothing in the save file until the first autosave.
                // Columns that are loaded right now are covered by the incremental updates.
                EmptySave = true;
                Finished = true;
                return;
            }

            long last = long.MinValue;
            int sanityChecked = 0;
            int sanityBad = 0;
            var page = new List<long>(PageSize);

            while (!stop) {
                while (!stop && queue.Count > MaxQueued) Thread.Sleep(100);
                if (stop) break;

                page.Clear();
                ReadPage(conn, last, page);
                if (page.Count == 0) break;

                seen.Clear();
                foreach (long raw in page) {
                    ulong key = unchecked((ulong) raw);
                    int cx = (int) (key & 0x1FFFFF);
                    int cz = (int) (key >> 27 & 0x1FFFFF);
                    int dim = (int) (key >> 22 & 0x1F | (key >> 49 & 0x1F) << 5);

                    if (dim != 0) continue;

                    if (sanityChecked < 200) {
                        sanityChecked++;
                        if (cx >= mapChunksX || cz >= mapChunksZ) sanityBad++;
                        if (sanityChecked == 50 && sanityBad == 50) {
                            Error =
                                $"Chunk key decoding does not match the world size (first key 0x{raw:X}). Aborting the scan.";
                            return;
                        }
                    }

                    if (cx >= mapChunksX || cz >= mapChunksZ) continue;

                    seen.Add(ColumnKey.Pack(cx, cz));

                    if (ChunkStatusRepository.IsColumnScanned(cacheConn, cx, cz)) {
                        Interlocked.Increment(ref alreadyScanned);
                        continue;
                    }

                    queue.Enqueue(ColumnKey.Pack(cx, cz));
                }

                // Register every column known from the save as "pending" so the map layer can show it as not scanned.
                if (seen.Count > 0) cache.Enqueue(new ColumnsSeenOp(seen.ToArray()));

                last = page[page.Count - 1];
            }

            Finished = !stop;
        } catch (Exception ex) {
            Error = ex.Message;
            log.Error("Chunk key enumeration failed: " + ex);
        }
    }

    private SqliteConnection OpenWorldDb() {
        // Read-only: this mod never writes to the save file.
        var conn = new SqliteConnection($"Data Source={worldDbPath};Mode=ReadOnly;Pooling=False");
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA busy_timeout=2000";
        cmd.ExecuteNonQuery();
        return conn;
    }

    private void ReadPage(SqliteConnection conn, long afterKey, List<long> target) {
        for (int attempt = 1;; attempt++) {
            try {
                using SqliteCommand cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT position FROM mapchunk WHERE position > @last ORDER BY position LIMIT @n";
                cmd.Parameters.AddWithValue("@last", afterKey);
                cmd.Parameters.AddWithValue("@n", PageSize);
                using SqliteDataReader r = cmd.ExecuteReader();
                while (r.Read()) target.Add(r.GetInt64(0));
                return;
            } catch (SqliteException ex) when (IsBusy(ex) && attempt < 20 && !stop) {
                target.Clear();
                Thread.Sleep(500);
            }
        }
    }

    private long ScalarWithRetry(SqliteConnection conn, string sql) {
        for (int attempt = 1;; attempt++) {
            try {
                using SqliteCommand cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                return Convert.ToInt64(cmd.ExecuteScalar());
            } catch (SqliteException ex) when (IsBusy(ex) && attempt < 20 && !stop) {
                Thread.Sleep(500);
            }
        }
    }

    // SQLITE_BUSY = 5, SQLITE_LOCKED = 6
    private static bool IsBusy(SqliteException ex) => ex.SqliteErrorCode == 5 || ex.SqliteErrorCode == 6;
}
