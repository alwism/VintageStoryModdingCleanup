using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Data.Sqlite;
using ModdingCleanup.modules.common;

namespace ModdingCleanup.modules.server.db;

/// <summary>Base class of everything the writer thread executes.</summary>
public abstract class DbOp { }

/// <summary>Completes when everything queued before it is committed.</summary>
public sealed class FlushOp : DbOp {
    public ManualResetEventSlim Done {
        get;
    } = new(false);
}

// ---------------------------------------------------------------------------------------------
// Shared SQLite plumbing (the "database" part of the MVC split; SQL itself lives in repositories).
//
// THREADING (TPS protection): the server thread never talks to SQLite for writes. It enqueues
// operations; ONE background thread applies them in batched transactions. Reads use their own
// short-lived connections (WAL mode allows readers while the writer works).
// ---------------------------------------------------------------------------------------------
public abstract class SqliteDatabase : IDisposable {
    private readonly Func<int> _flushIntervalMs;
    private readonly string _label;
    private readonly Func<int> _maxBatchSize;
    private readonly ConcurrentQueue<DbOp> _queue = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly Thread _worker;
    private volatile string? _lastError;
    private int _pending;
    private volatile bool _stopping;
    private long _writeErrors;

    protected SqliteDatabase(
        string folder,
        string fileName,
        string label,
        ModLog log,
        IReadOnlyList<string> migrations,
        Func<int> maxBatchSize,
        Func<int> flushIntervalMs
    ) {
        Log = log;
        _label = label;
        _maxBatchSize = maxBatchSize;
        _flushIntervalMs = flushIntervalMs;

        Directory.CreateDirectory(folder);
        DatabasePath = Path.Combine(folder, fileName);

        using (SqliteConnection conn = OpenConnection(readOnly: false)) {
            Exec(conn, "PRAGMA journal_mode=WAL");
            int version = SqliteMigrator.Migrate(conn, migrations);
            log.Info($"{label} database ready: {DatabasePath} (schema version {version}).");
        }

        _worker = new Thread(WorkerLoop) {
            IsBackground = true,
            Name = "moddingcleanup-" + label.ToLowerInvariant() + "-writer"
        };
        _worker.Start();
    }

    protected ModLog Log {
        get;
    }

    public string DatabasePath {
        get;
    }

    /// <summary>Operations queued but not yet committed. Producers pause when this gets large.</summary>
    public int PendingOps => Volatile.Read(ref _pending);

    public long WriteErrors => Interlocked.Read(ref _writeErrors);
    public string? LastError => _lastError;

    public void Dispose() {
        if (_stopping) return;

        _stopping = true;
        _signal.Set();
        if (!_worker.Join(15000)) Log.Warn($"{_label} writer thread did not finish within 15 s.");
        _signal.Dispose();
    }

    // ------------------------------------------------------------------------------ writing

    public void Enqueue(DbOp op) {
        if (_stopping) return;

        _queue.Enqueue(op);
        int count = Interlocked.Increment(ref _pending);
        if (count >= _maxBatchSize()) _signal.Set();
    }

    /// <summary>Blocks until everything queued so far is committed (or the timeout passes).</summary>
    public bool Flush(int timeoutMs) {
        var op = new FlushOp();
        Enqueue(op);
        _signal.Set();
        return op.Done.Wait(timeoutMs);
    }

    /// <summary>Executes one queued operation inside the writer's transaction. Runs on the writer thread.</summary>
    protected abstract void Apply(SqliteConnection conn, SqliteTransaction tx, DbOp op);

    private void WorkerLoop() {
        SqliteConnection? conn = null;
        try {
            conn = OpenConnection(readOnly: false);
            Exec(conn, "PRAGMA synchronous=NORMAL");

            var batch = new List<DbOp>();
            while (true) {
                int max = Math.Max(1, _maxBatchSize());
                if (!_stopping) _signal.WaitOne(Math.Max(100, _flushIntervalMs()));

                batch.Clear();
                while (batch.Count < max && _queue.TryDequeue(out DbOp? op)) batch.Add(op);

                if (batch.Count == 0) {
                    if (_stopping && _queue.IsEmpty) break;
                    continue;
                }

                ExecuteBatch(conn, batch);
                Interlocked.Add(ref _pending, -batch.Count);

                if (!_queue.IsEmpty) _signal.Set();
            }
        } catch (Exception ex) {
            _lastError = ex.Message;
            Log.Error($"{_label} writer thread stopped: {ex}");
        } finally {
            conn?.Dispose();
        }
    }

    private void ExecuteBatch(SqliteConnection conn, List<DbOp> batch) {
        for (int attempt = 1; attempt <= 3; attempt++) {
            try {
                using (SqliteTransaction tx = conn.BeginTransaction()) {
                    foreach (DbOp op in batch) {
                        if (op is not FlushOp)
                            Apply(conn, tx, op);
                    }
                    tx.Commit();
                }

                SignalFlushes(batch);
                return;
            } catch (SqliteException ex) {
                _lastError = ex.Message;
                if (attempt < 3) Thread.Sleep(250);
                else {
                    Interlocked.Increment(ref _writeErrors);
                    Log.Error(
                        $"{_label} batch of {batch.Count} operations could not be written and was dropped: {ex.Message}");
                }
            }
        }

        SignalFlushes(batch);
    }

    private static void SignalFlushes(List<DbOp> batch) {
        foreach (DbOp op in batch) {
            if (op is FlushOp flush)
                flush.Done.Set();
        }
    }

    // ------------------------------------------------------------------------------ plumbing

    /// <summary>Opens a short-lived read-only connection. Caller disposes it.</summary>
    public SqliteConnection OpenReadConnection() => OpenConnection(readOnly: true);

    /// <summary>Runs a query on a short-lived read connection.</summary>
    public T OpenReadConnectionScope<T>(Func<SqliteConnection, T> query) {
        using SqliteConnection conn = OpenConnection(readOnly: true);
        return query(conn);
    }

    private SqliteConnection OpenConnection(bool readOnly) {
        string mode = readOnly ? ";Mode=ReadOnly" : "";
        var conn = new SqliteConnection($"Data Source={DatabasePath};Pooling=False{mode}");
        conn.Open();
        Exec(conn, "PRAGMA busy_timeout=5000");
        return conn;
    }

    internal static void Exec(SqliteConnection conn, string sql) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    internal static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    internal static long Scalar(SqliteConnection conn, string sql) {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        object? value = cmd.ExecuteScalar();
        return value == null || value is DBNull ? 0 : Convert.ToInt64(value);
    }
}
