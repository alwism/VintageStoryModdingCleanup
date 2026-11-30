using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.db.repositories;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.Scanning;

/// <summary>Plain snapshot of the whole-map scan.</summary>
public sealed class ScanProgress {
    public string State {
        get;
        init;
    } = "";
    public long ColumnsDone {
        get;
        init;
    }
    public long ColumnsTotal {
        get;
        init;
    }
    public double ColumnsPerSecond {
        get;
        init;
    }
    public long EtaSeconds {
        get;
        init;
    }
    public long Backlog {
        get;
        init;
    }
    public int InFlight {
        get;
        init;
    }
    public bool BackingOff {
        get;
        init;
    }
}

public enum ScanState {
    /// <summary>Not scanning (never started, or stopped by an admin).</summary>
    Idle,

    Running,

    /// <summary>The whole-map scan finished. Incremental updates continue.</summary>
    Done,

    /// <summary>The scan cannot run (database or save file problem). See LastError.</summary>
    Failed
}

/// <summary>
///     Server-side scanner and incremental cache updater (Stage 2).
///     WHOLE-MAP SCAN
///     * Chunk columns are listed from the save file by ChunkKeyEnumerator (background thread).
///     * Columns that are currently loaded are read from memory; all others are read from the save with
///     IWorldManagerAPI.LoadChunkColumnPriority(KeepLoaded = false): the engine loads the SAVED column, we read it and the
///     engine unloads it again later. (PeekChunkColumn is NOT usable: it generates the chunk from scratch, it never returns saved data.)
///     * Sliding window: at most `window` columns in flight (Scanner.ChunksPerBatch, or adapted automatically between
///     Scanner.Adaptive.MinInFlight and MaxInFlight from the measured server tick, see Adapt); every dispatch round is
///     followed by a cooldown
///     (Scanner.CooldownBetweenBatchesMs, stretched automatically while the server is overloaded).
///     A slow or lost peek only blocks its own slot, not the whole scan.
///     * A failed peek (timeout, no data, exception) is retried up to MaxRetries times. Retries go to the END of the work
///     (after the whole-map queue is exhausted); only after the last retry the column is marked FAILED.
///     Result processing on the server thread is limited to Scanner.TimeBudgetMsPerTick per tick.
///     * Results are written to SQLite by CacheDatabase's own thread.
///     INCREMENTAL UPDATES (Cache.IncrementalUpdates)
///     * chunk column loaded, block placed/broken/used: the column is re-scanned after
///     Cache.IncrementalDelayMs (debounced).
///     * chunk column unloaded: scanned immediately from memory when cheap, otherwise re-read from the save.
///     All state in this class is touched on the server main thread only. Other threads (peek callbacks,
///     the key enumerator) communicate through concurrent queues.
/// </summary>
public sealed class ScanService : IDisposable {
    private const int MaxPendingCacheOps = 5000;
    private const int MaxUnloadScansPerTick = 4;
    private const int MaxRetries = 3;
    private readonly Dictionary<long, int> attempts = new();
    private readonly ConfigFileManager<ServerConfig> config;
    private readonly ConcurrentDictionary<long, long> dirty = new();

    /// <summary>Columns this scanner asked the engine to load (key -> time until which load/unload events are ignored).</summary>
    private readonly ConcurrentDictionary<long, long> ownLoads = new();
    private readonly Dictionary<long, InFlight> inFlight = new();
    private readonly ModLog log;
    private readonly TickMonitor monitor = new();

    private readonly Queue<ColumnJob> priority = new();
    private readonly HashSet<long> priorityKeys = new();

    private readonly ConcurrentQueue<object> results = new();
    private readonly Queue<ColumnJob> retryQueue = new();

    private readonly ICoreServerAPI sapi;
    private readonly ConcurrentQueue<long> stale = new();
    private bool backingOff;
    private long blocksFoundThisRun;
    private int chunkYCount = 8;
    private ChunkKeyEnumerator? enumerator;
    private long failedThisRun;
    private long lastAdaptMs;
    private long lastErrorLogMs;
    private long lastQueueSampleMs;
    private long lastQueueSampleTotal = -1;
    private long lastRetryLogMs;
    private long lastStatusLogMs;
    private int mainThreadId;

    private long nextBatchAtMs;
    private long oldestPeekAgeMs;
    private double peekLatencyEmaMs;
    private long retriedThisRun;
    private long runStartedMs;

    // Counters of the current run (since Start), main thread only.
    private long scannedThisRun;
    private long skippedThisRun;
    private long slotsFoundThisRun;

    private long tickListenerId = -1;
    private int unloadScansThisTick;
    /// <summary>
    ///     Whole-map columns finished this run (scanned, failed or skipped). Priority jobs (incremental, area) are not
    ///     counted, so done never exceeds total.
    /// </summary>
    private long wholeMapFinished;
    /// <summary>
    ///     Whole-map columns handed out by the enumerator and not yet finished (in flight or waiting for a retry). The
    ///     scan is complete when this is 0 and the enumerator is exhausted; incremental work does not matter.
    /// </summary>
    private long wholeMapOutstanding;
    private double window;

    public ScanService(ICoreServerAPI sapi, ModLog log, ConfigFileManager<ServerConfig> config) {
        this.sapi = sapi;
        this.log = log;
        this.config = config;
    }

    public ScanState State {
        get;
        private set;
    } = ScanState.Idle;
    public string? LastError {
        get;
        private set;
    }
    public MissingDetector? Detector {
        get;
        private set;
    }

    public CacheDatabase? Cache {
        get;
        private set;
    }

    public HistoryDatabase? History {
        get;
        private set;
    }

    public bool Ready => Cache != null && Detector != null;

    /// <summary>True when the whole-map scan finished (this run or an earlier one) and the save was not empty.</summary>
    public bool WholeMapComplete => State == ScanState.Done && !(enumerator?.EmptySave ?? false);

    public void Dispose() {
        if (tickListenerId >= 0) sapi.Event.UnregisterGameTickListener(tickListenerId);
        tickListenerId = -1;

        sapi.Event.ChunkColumnLoaded -= OnColumnLoaded;
        sapi.Event.ChunkColumnUnloaded -= OnColumnUnloaded;
        sapi.Event.DidPlaceBlock -= OnBlockPlaced;
        sapi.Event.DidBreakBlock -= OnBlockBroken;
        sapi.Event.DidUseBlock -= OnBlockUsed;

        enumerator?.Dispose();
        Cache?.Flush(10000);
        Cache?.Dispose();
    }

    // ======================================================================== lifecycle

    /// <summary>Called once when the server reaches the RunGame phase (all blocks and items are registered).</summary>
    public void Initialize() {
        mainThreadId = Environment.CurrentManagedThreadId;

        try {
            string folder = StoragePaths.ForWorld(sapi);
            Cache = new CacheDatabase(folder, log, () => config.Current.Cache);
            History = new HistoryDatabase(folder, log, () => config.Current.Cache);
        } catch (Exception ex) {
            Fail("Could not open the SQLite databases: " + ex.Message);
            log.Error(ex.ToString());
            return;
        }

        try {
            Detector = MissingDetector.Build(sapi, log);
        } catch (Exception ex) {
            Fail("Could not build the list of missing blocks and items: " + ex.Message);
            log.Error(ex.ToString());
            return;
        }

        chunkYCount = Math.Max(1, sapi.WorldManager.MapSizeY / sapi.WorldManager.ChunkSize);

        // If the set of loaded / missing content changed since the last run, old results are stale.
        string? storedFingerprint = SafeGetMeta("fingerprint");
        if (storedFingerprint != Detector.Fingerprint) {
            if (storedFingerprint != null)
                log.Info(
                    "The set of loaded mods or missing content changed since the last scan. Cache is reset and the map will be scanned again.");

            Cache.Enqueue(new ResetOp());
            Cache.Enqueue(new MetaOp("fingerprint", Detector.Fingerprint));
            Cache.Enqueue(new MetaOp("scan_complete", "0"));
            if (!Cache.Flush(15000)) log.Warn("The cache reset did not finish within 15 s. Continuing anyway.");
        }

        sapi.Event.ChunkColumnLoaded += OnColumnLoaded;
        sapi.Event.ChunkColumnUnloaded += OnColumnUnloaded;
        sapi.Event.DidPlaceBlock += OnBlockPlaced;
        sapi.Event.DidBreakBlock += OnBlockBroken;
        sapi.Event.DidUseBlock += OnBlockUsed;
        tickListenerId = sapi.Event.RegisterGameTickListener(OnTick, 10);

        bool completedBefore = storedFingerprint == Detector.Fingerprint && SafeGetMeta("scan_complete") == "1";
        if (completedBefore) {
            State = ScanState.Done;
            log.Info(
                "Whole-map scan was completed earlier. Incremental updates are active. Use '/mcl scan restart' to scan again.");
        } else if (config.Current.Scanner.Enabled && config.Current.Scanner.StartOnServerStart) {
            Start();
        } else {
            log.Info("Scanner is idle (not started automatically). Use '/mcl scan start'.");
        }
    }

    // ======================================================================== control

    public string Start() {
        if (!Ready) return Msg.T("scan-not-ready");
        if (State == ScanState.Running) return Msg.T("scan-already-running");

        enumerator?.Dispose();
        enumerator = new ChunkKeyEnumerator(
            sapi.WorldManager.CurrentWorldFilepath, Cache!,
            sapi.WorldManager.MapSizeX / sapi.WorldManager.ChunkSize,
            sapi.WorldManager.MapSizeZ / sapi.WorldManager.ChunkSize,
            log);
        enumerator.Start();

        scannedThisRun = failedThisRun = skippedThisRun = blocksFoundThisRun = slotsFoundThisRun = retriedThisRun = 0;
        wholeMapFinished = 0;
        wholeMapOutstanding = 0;
        window = 0;
        peekLatencyEmaMs = 0;
        retryQueue.Clear();
        attempts.Clear();

        // Whole-map work left over from an earlier (stopped) run is dropped; its late results are ignored.
        List<long>? leftover = null;
        foreach (KeyValuePair<long, InFlight> pair in inFlight) {
            if (pair.Value.Job.WholeMap) (leftover ??= new List<long>()).Add(pair.Key);
        }
        if (leftover != null)
            foreach (long leftoverKey in leftover)
                inFlight.Remove(leftoverKey);
        runStartedMs = lastStatusLogMs = Environment.TickCount64;
        nextBatchAtMs = 0;
        LastError = null;
        State = ScanState.Running;

        Cache!.Enqueue(new MetaOp("scan_complete", "0"));
        Cache.Enqueue(new MetaOp("scan_started_utc", UtcSeconds().ToString()));
        log.Info("Whole-map scan started.");
        return Msg.T("scan-started");
    }

    public string Stop() {
        if (State != ScanState.Running) return Msg.T("scan-not-running");

        enumerator?.Stop();
        State = ScanState.Idle;
        DropWholeMapRetries();
        log.Info("Whole-map scan stopped. Progress is kept; '/mcl scan start' continues.");
        return Msg.T("scan-stopped");
    }

    /// <summary>Clears all cached results and scans the whole map again.</summary>
    public string Restart() {
        if (!Ready) return Msg.T("scan-not-ready");

        if (State == ScanState.Running) {
            enumerator?.Stop();
            State = ScanState.Idle;
        }

        // Drop everything still in flight so old results cannot be written after the reset.
        inFlight.Clear();
        while (results.TryDequeue(out _)) { }
        priority.Clear();
        priorityKeys.Clear();
        retryQueue.Clear();
        attempts.Clear();

        Cache!.Enqueue(new ResetOp());
        Cache.Enqueue(new MetaOp("fingerprint", Detector!.Fingerprint));
        // The key enumerator reads chunk_status on its own thread: the reset must be committed before it starts,
        // otherwise it would skip columns that are about to be deleted.
        if (!Cache.Flush(15000)) log.Warn("The cache reset did not finish within 15 s. Continuing anyway.");
        log.Info("Cache reset by request. Scanning the whole map again.");
        return Start();
    }

    /// <summary>
    ///     "Scan this area": refreshes the cache for the chunk columns within the radius around a position.
    ///     The radius is capped by Scanner.ScanAreaMaxRadiusBlocks regardless of what was requested.
    /// </summary>
    public string QueueArea(int centerBlockX, int centerBlockZ, int requestedRadius) {
        if (!Ready) return Msg.T("scan-not-ready");

        ScannerSettings s = config.Current.Scanner;
        if (!s.Enabled) return Msg.T("scan-disabled");

        int radius = Math.Clamp(requestedRadius, 1, s.ScanAreaMaxRadiusBlocks);
        int size = sapi.WorldManager.ChunkSize;
        int maxCx = sapi.WorldManager.MapSizeX / size - 1;
        int maxCz = sapi.WorldManager.MapSizeZ / size - 1;

        int minCx = Math.Max(0, Math.Max(0, centerBlockX - radius) / size);
        int minCz = Math.Max(0, Math.Max(0, centerBlockZ - radius) / size);
        int hiCx = Math.Min(maxCx, Math.Max(0, centerBlockX + radius) / size);
        int hiCz = Math.Min(maxCz, Math.Max(0, centerBlockZ + radius) / size);

        int queued = 0;
        for (int cz = minCz; cz <= hiCz; cz++) {
            for (int cx = minCx; cx <= hiCx; cx++) {
                long key = ColumnKey.Pack(cx, cz);
                if (!priorityKeys.Add(key)) continue;
                priority.Enqueue(new ColumnJob(cx, cz, true));
                queued++;
            }
        }

        log.Info($"Scan area queued: {queued} chunk columns within {radius} blocks of {centerBlockX}, {centerBlockZ}.");
        string note = radius != requestedRadius ? Msg.T("scan-area-capped", requestedRadius, radius) + " " : "";
        return note + Msg.T("scan-area-queued", queued, radius);
    }

    // ======================================================================== tick

    private void OnTick(float unusedDeltaSeconds) {
        monitor.Tick();
        unloadScansThisTick = 0;

        if (Cache == null || Detector == null) return;

        ServerConfig cfg = config.Current;
        ScannerSettings s = cfg.Scanner;
        if (!s.Enabled) return;

        long now = Environment.TickCount64;
        var sw = Stopwatch.StartNew();
        double budgetMs = s.TimeBudgetMsPerTick;

        backingOff = s.Backoff.Enabled && monitor.IsOverloaded(s.Backoff.TickTimeThresholdMs);

        DrainResults(sw, budgetMs);
        CheckTimeouts(now, s);

        if (cfg.Cache.IncrementalUpdates) {
            PromoteStale();
            ProcessDirty(now, sw, budgetMs);
        }

        TryDispatchBatch(now, sw, budgetMs, s);
        CheckEnumerator();
        CheckCompletion();
        LogStatusIfDue(now, s);
    }

    private void DrainResults(Stopwatch sw, double budgetMs) {
        while (Cache!.PendingOps < MaxPendingCacheOps
               && sw.Elapsed.TotalMilliseconds < budgetMs
               && results.TryDequeue(out object? item)) {
            switch (item) {
                case ExistsDone ed:
                    HandleExists(ed);
                    break;
                case LoadedDone ld:
                    HandleLoaded(ld);
                    break;
            }
        }
    }

    private void DropWholeMapRetries() {
        int count = retryQueue.Count;
        for (int i = 0; i < count; i++) {
            ColumnJob job = retryQueue.Dequeue();
            if (job.WholeMap) attempts.Remove(ColumnKey.Pack(job.Cx, job.Cz));
            else retryQueue.Enqueue(job);
        }
    }

    /// <summary>
    ///     A peek failed. Queue the column for another attempt at the end of the work (up to MaxRetries times),
    ///     otherwise mark it FAILED in the cache.
    /// </summary>
    private void FailOrRetry(ColumnJob job, string reason) {
        long key = ColumnKey.Pack(job.Cx, job.Cz);
        attempts.TryGetValue(key, out int used);

        if (used < MaxRetries) {
            attempts[key] = used + 1;
            retryQueue.Enqueue(job);
            retriedThisRun++;

            long now = Environment.TickCount64;
            if (now - lastRetryLogMs > 10000) {
                lastRetryLogMs = now;
                log.Warn(
                    $"Scan of chunk column {job.Cx},{job.Cz} failed ({reason}). Retry {used + 1}/{MaxRetries} is queued at the end of the scan.");
            }
            return;
        }

        attempts.Remove(key);
        FailColumn(job.Cx, job.Cz, $"{reason} (gave up after {MaxRetries} retries)");
        JobFinished(job);
    }

    private void JobFinished(in ColumnJob job) {
        if (job.WholeMap) {
            wholeMapFinished++;
            wholeMapOutstanding--;
        }
    }

    private void HandleExists(ExistsDone ed) {
        long key = ColumnKey.Pack(ed.Job.Cx, ed.Job.Cz);
        if (!inFlight.TryGetValue(key, out InFlight? entry)) return; // timed out or reset meanwhile

        if (!ed.Exists) {
            inFlight.Remove(key);
            skippedThisRun++;
            JobFinished(ed.Job);
            return;
        }

        entry.StartedMs = Environment.TickCount64;
        StartPeek(ed.Job);
    }

    private void HandleLoaded(LoadedDone ld) {
        long key = ColumnKey.Pack(ld.Job.Cx, ld.Job.Cz);
        if (!inFlight.Remove(key, out InFlight? finished)) {
            ownLoads.TryRemove(key, out _); // timed out or reset meanwhile
            return;
        }

        double latency = Environment.TickCount64 - finished.StartedMs;
        peekLatencyEmaMs = peekLatencyEmaMs <= 0 ? latency : peekLatencyEmaMs * 0.9 + latency * 0.1;

        // Ignore the engine's own load event for this column for a short while (it would only mark it dirty again).
        ownLoads[key] = Environment.TickCount64 + 5000;

        if (!IsLoaded(ld.Job.Cx, ld.Job.Cz)) {
            ownLoads.TryRemove(key, out _);
            FailOrRetry(ld.Job, "the column was already unloaded again when it was read");
            return;
        }

        attempts.Remove(key);
        ScanLoaded(ld.Job.Cx, ld.Job.Cz);
        JobFinished(ld.Job);
    }

    private void CheckTimeouts(long now, ScannerSettings s) {
        if (inFlight.Count == 0) return;

        long limit = s.PeekTimeoutSeconds * 1000L;
        List<long>? expired = null;
        foreach (KeyValuePair<long, InFlight> pair in inFlight) {
            if (now - pair.Value.StartedMs > limit) (expired ??= new List<long>()).Add(pair.Key);
        }

        if (expired == null) return;

        foreach (long key in expired) {
            if (!inFlight.Remove(key, out InFlight? expiredEntry)) continue;
            ownLoads.TryRemove(key, out _);
            FailOrRetry(expiredEntry.Job, $"no answer within {s.PeekTimeoutSeconds} s");
        }
    }

    private void TryDispatchBatch(long now, Stopwatch sw, double budgetMs, ScannerSettings s) {
        if (now < nextBatchAtMs) return;
        if (Cache!.PendingOps >= MaxPendingCacheOps) return;
        if (results.Count > 0) return;

        Adapt(now, s);
        int free = EffectiveWindow(s) - inFlight.Count;
        if (free <= 0) return;

        int started = 0;
        while (started < free
               && sw.Elapsed.TotalMilliseconds < budgetMs
               && TryNextJob(out ColumnJob job)) {
            Dispatch(job, now);
            started++;
        }

        if (started > 0) nextBatchAtMs = now + EffectiveCooldownMs(s);
    }

    private int EffectiveWindow(ScannerSettings s) {
        if (!s.Adaptive.Enabled) return s.ChunksPerBatch;
        return (int) Math.Clamp(window <= 0 ? s.ChunksPerBatch : window, s.Adaptive.MinInFlight,
            s.Adaptive.MaxInFlight);
    }

    /// <summary>
    ///     Adaptive concurrency. Every Adaptive.IntervalMs:
    ///     * shrink (x0.7) when the tick overhead exceeds the target, when back-off is active, or when reads are slow:
    ///     the age of the OLDEST read still waiting (or the average finished read) exceeds Adaptive.MaxPeekLatencyMs;
    ///     (x0.5 when the oldest read is older than half of the peek timeout);
    ///     * grow by StepUp when the window is full, the tick overhead is below 60 % of the target and reads are younger
    ///     than half of MaxPeekLatencyMs;
    ///     * otherwise hold.
    ///     Why latency matters: the engine reads columns at a roughly fixed speed (about 1 per second, measured), so more
    ///     parallel requests only make each one slower and finally run into the timeout.
    /// </summary>
    private void Adapt(long now, ScannerSettings s) {
        AdaptiveSettings a = s.Adaptive;
        if (!a.Enabled) return;

        if (window <= 0) window = Math.Clamp(s.ChunksPerBatch, a.MinInFlight, a.MaxInFlight);
        window = Math.Clamp(window, a.MinInFlight, a.MaxInFlight);

        if (now - lastAdaptMs < a.IntervalMs) return;
        lastAdaptMs = now;

        double overhead = monitor.SmoothedMs - monitor.BaselineMs;
        double timeoutMs = s.PeekTimeoutSeconds * 1000.0;
        double limitMs = a.MaxPeekLatencyMs;

        long oldestAge = 0;
        foreach (InFlight entry in inFlight.Values) {
            long age = now - entry.StartedMs;
            if (age > oldestAge) oldestAge = age;
        }
        oldestPeekAgeMs = oldestAge;

        double slowest = Math.Max(oldestAge, peekLatencyEmaMs);

        if (oldestAge > timeoutMs * 0.5) {
            window = Math.Max(a.MinInFlight, window * 0.5);
        } else if (overhead > a.TargetTickOverheadMs || backingOff || slowest > limitMs) {
            window = Math.Max(a.MinInFlight, window * 0.7);
        } else if (overhead < a.TargetTickOverheadMs * 0.6
                   && slowest < limitMs * 0.5
                   && inFlight.Count >= (int) window - 1) {
            window = Math.Min(a.MaxInFlight, window + a.StepUp);
        }
    }

    private long EffectiveCooldownMs(ScannerSettings s) {
        double cooldown = s.CooldownBetweenBatchesMs;
        if (backingOff)
            cooldown = Math.Min(cooldown * s.Backoff.CooldownMultiplier, s.Backoff.MaxCooldownMs);
        return (long) cooldown;
    }

    private bool TryNextJob(out ColumnJob job) {
        if (priority.Count > 0) {
            job = priority.Dequeue();
            priorityKeys.Remove(ColumnKey.Pack(job.Cx, job.Cz));
            return true;
        }

        if (State == ScanState.Running && enumerator != null && enumerator.TryDequeue(out int cx, out int cz)) {
            job = new ColumnJob(cx, cz, false, true);
            wholeMapOutstanding++;
            return true;
        }

        // Retries come last: after the whole-map queue is exhausted (or when no whole-map scan is running).
        bool wholeMapQueueDone = State != ScanState.Running || enumerator == null
                                                            || enumerator.Finished && enumerator.QueuedCount == 0;
        if (wholeMapQueueDone && retryQueue.Count > 0) {
            job = retryQueue.Dequeue();
            return true;
        }

        job = default;
        return false;
    }

    private void Dispatch(ColumnJob job, long now) {
        if (IsLoaded(job.Cx, job.Cz)) {
            ScanLoaded(job.Cx, job.Cz);
            JobFinished(job);
            return;
        }

        long key = ColumnKey.Pack(job.Cx, job.Cz);
        inFlight[key] = new InFlight(job, now);

        try {
            if (job.CheckExists) {
                sapi.WorldManager.TestMapChunkExists(job.Cx, job.Cz,
                    exists => results.Enqueue(new ExistsDone(job, exists)));
            } else {
                StartPeek(job);
            }
        } catch (Exception ex) {
            inFlight.Remove(key);
            FailOrRetry(job, ex.Message);
        }
    }

    /// <summary>
    ///     Asks the engine to load the SAVED chunk column (KeepLoaded = false: the engine unloads it again when nobody needs
    ///     it). The method name is kept from the old PeekChunkColumn version, which could only see generated terrain.
    /// </summary>
    private void StartPeek(ColumnJob job) {
        long key = ColumnKey.Pack(job.Cx, job.Cz);
        try {
            ownLoads[key] = long.MaxValue;

            // The callback may run on another thread: it only enqueues. Processing happens on the server thread.
            sapi.WorldManager.LoadChunkColumnPriority(job.Cx, job.Cz, new ChunkLoadOptions {
                KeepLoaded = false,
                OnLoaded = () => results.Enqueue(new LoadedDone(job))
            });
        } catch (Exception ex) {
            ownLoads.TryRemove(key, out _);
            inFlight.Remove(key);
            FailOrRetry(job, ex.Message);
        }
    }

    // ======================================================================== verification

    /// <summary>
    ///     "/mcl scan verify": loads one currently unloaded column that is in the cache with findings (read from the save,
    ///     unloaded again by the engine later), scans it and compares the result with what the cache holds.
    ///     A column generated from scratch can never contain blocks of removed mods, so matching counts prove that
    ///     the column was read from the SAVE. The report is delivered on the main thread.
    /// </summary>
    public string Verify(Action<string> report) {
        if (!Ready) return "Scanner is not ready.";

        List<long> candidates = Cache!.OpenReadConnectionScope(c => ChunkStatusRepository.ListColumnsWithFindings(c));
        long key = -1;
        foreach (long candidate in candidates) {
            if (IsLoaded(ColumnKey.X(candidate), ColumnKey.Z(candidate))) continue;
            key = candidate;
            break;
        }

        if (key < 0)
            return
                "No cached column with findings that is currently unloaded. Run the scan first (or move away from the findings).";

        int cx = ColumnKey.X(key), cz = ColumnKey.Z(key);
        (int cachedBlocks, int cachedSlots) = Cache.OpenReadConnectionScope(c => (
            MissingBlockRepository.ListChunk(c, cx, cz).Count, ContainerItemRepository.ListChunk(c, cx, cz).Count));

        ownLoads[key] = Environment.TickCount64 + 30000;
        sapi.WorldManager.LoadChunkColumnPriority(cx, cz, new ChunkLoadOptions {
            KeepLoaded = false,
            OnLoaded = () => sapi.Event.EnqueueMainThreadTask(() => {
                try {
                    var array = new IServerChunk[chunkYCount];
                    for (int cy = 0; cy < chunkYCount; cy++) array[cy] = sapi.WorldManager.GetChunk(cx, cy, cz);

                    ColumnScanResult result = ColumnScanner.Scan(cx, cz,
                        new Dictionary<Vec2i, IServerChunk[]> { [new Vec2i(cx, cz)] = array }, Detector!, sapi.World);
                    bool same = result.Blocks.Count == cachedBlocks && result.Items.Count == cachedSlots;
                    report(
                        $"Verify column {cx},{cz}: cache has {cachedBlocks} missing blocks / {cachedSlots} slots, the saved column has {result.Blocks.Count} / {result.Items.Count}. " +
                        (same
                            ? "MATCH: columns are read from the saved data."
                            : "DIFFERENT: the column changed since it was scanned (or it could not be read). Run it again."));
                } catch (Exception ex) {
                    report("Verify failed: " + ex.Message);
                }
            }, "moddingcleanup-verify")
        });

        return $"Verifying column {cx},{cz} (loading it from the save) ... the result follows in a moment.";
    }

    // ======================================================================== scanning

    private bool IsLoaded(int cx, int cz) => sapi.WorldManager.GetChunk(cx, 0, cz) != null;

    private void ScanLoaded(int cx, int cz) {
        var array = new IServerChunk[chunkYCount];
        for (int cy = 0; cy < chunkYCount; cy++) array[cy] = sapi.WorldManager.GetChunk(cx, cy, cz);
        ScanAndStore(cx, cz, new Dictionary<Vec2i, IServerChunk[]> { [new Vec2i(cx, cz)] = array });
    }

    private void ScanAndStore(int cx, int cz, Dictionary<Vec2i, IServerChunk[]> chunks) {
        ColumnScanResult result;
        try {
            result = ColumnScanner.Scan(cx, cz, chunks, Detector!, sapi.World);
        } catch (Exception ex) {
            FailColumn(cx, cz, ex.Message);
            return;
        }

        scannedThisRun++;
        blocksFoundThisRun += result.Blocks.Count;
        slotsFoundThisRun += result.Items.Count;

        Cache!.Enqueue(new ColumnWriteOp {
            Cx = cx,
            Cz = cz,
            State = ColumnState.Scanned,
            ScannedUtcSeconds = UtcSeconds(),
            Blocks = result.Blocks,
            Items = result.Items
        });
    }

    private void FailColumn(int cx, int cz, string reason) {
        failedThisRun++;

        long now = Environment.TickCount64;
        if (now - lastErrorLogMs > 10000) {
            lastErrorLogMs = now;
            log.Warn($"Scan of chunk column {cx},{cz} failed: {reason}");
        }

        Cache!.Enqueue(new ColumnWriteOp {
            Cx = cx,
            Cz = cz,
            State = ColumnState.Failed,
            ScannedUtcSeconds = UtcSeconds(),
            KeepExistingRows = true
        });
    }

    // ======================================================================== completion and status

    private void CheckEnumerator() {
        if (State != ScanState.Running || enumerator == null) return;

        if (enumerator.Error != null) {
            Fail(enumerator.Error);
            enumerator.Stop();
            log.Error("Whole-map scan aborted: " + enumerator.Error);
        }
    }

    private void CheckCompletion() {
        if (State != ScanState.Running || enumerator == null) return;
        if (!enumerator.Finished || enumerator.QueuedCount > 0) return;
        if (wholeMapOutstanding > 0) return;

        State = ScanState.Done;

        if (enumerator.EmptySave) {
            // Nothing stored yet: do not mark the scan as complete, so the next server start looks at the save again.
            log.Info(
                "The world save has no stored chunk columns yet (new world?). Nothing to scan on disk; loaded chunks are covered by incremental updates. The whole-map scan will run again on the next start.");
            return;
        }

        Cache!.Enqueue(new MetaOp("scan_complete", "1"));
        Cache.Enqueue(new MetaOp("scan_completed_utc", UtcSeconds().ToString()));
        log.Info("Whole-map scan finished. " + BuildStatusLine());
    }

    private void LogStatusIfDue(long now, ScannerSettings s) {
        if (State != ScanState.Running) return;

        long intervalMs = s.StatusLogIntervalMinutes * 60_000L;
        if (now - lastStatusLogMs < intervalMs) return;

        lastStatusLogMs = now;
        log.Info("Scan status: " + BuildStatusLine());
    }

    /// <summary>
    ///     Backlog overview: whole-map columns still waiting, retries, priority (area) jobs, dirty columns waiting for
    ///     an incremental re-scan, columns currently being read, and how the backlog changed since the last call.
    /// </summary>
    private string BuildQueueText() {
        long waiting = enumerator?.QueuedCount ?? 0;
        long backlog = waiting + retryQueue.Count + priority.Count + dirty.Count;
        long now = Environment.TickCount64;

        string trend = "";
        if (lastQueueSampleTotal >= 0 && now - lastQueueSampleMs >= 1000) {
            long delta = backlog - lastQueueSampleTotal;
            double seconds = (now - lastQueueSampleMs) / 1000.0;
            string sign = delta > 0 ? "+" : "";
            trend = $" ({sign}{delta} in {FormatDuration(seconds)})";
        }

        if (lastQueueSampleTotal < 0 || now - lastQueueSampleMs >= 1000) {
            lastQueueSampleTotal = backlog;
            lastQueueSampleMs = now;
        }

        string latency = peekLatencyEmaMs > 0 ? $", avg peek {peekLatencyEmaMs:F0} ms" : "";
        return
            $"queue: backlog {backlog}{trend} [map {waiting}, retry {retryQueue.Count}, area {priority.Count}, dirty {dirty.Count}], in flight {inFlight.Count}/{EffectiveWindow(config.Current.Scanner)}, results waiting {results.Count}{latency}, oldest read {oldestPeekAgeMs} ms";
    }

    /// <summary>Structured scan numbers for the progress packet and commands. Main thread.</summary>
    public ScanProgress Progress() {
        long total = enumerator?.TotalColumns ?? 0;
        long done = (enumerator?.AlreadyScanned ?? 0) + wholeMapFinished;
        double seconds = Math.Max(1, (Environment.TickCount64 - runStartedMs) / 1000.0);
        double rate = State == ScanState.Running ? wholeMapFinished / seconds : 0;
        long eta = rate > 0 && total > done ? (long) ((total - done) / rate) : 0;

        return new ScanProgress {
            State = State.ToString(),
            ColumnsDone = done,
            ColumnsTotal = total,
            ColumnsPerSecond = rate,
            EtaSeconds = eta,
            Backlog = enumerator?.QueuedCount ?? 0,
            InFlight = inFlight.Count,
            BackingOff = backingOff
        };
    }

    public string BuildStatusLine() {
        long total = enumerator?.TotalColumns ?? 0;
        long done = (enumerator?.AlreadyScanned ?? 0) + wholeMapFinished;
        double seconds = Math.Max(1, (Environment.TickCount64 - runStartedMs) / 1000.0);
        double rate = wholeMapFinished / seconds;

        var sb = new StringBuilder();
        sb.Append(State switch {
            ScanState.Running => backingOff ? "running (backing off, server is busy)" : "running",
            ScanState.Done => "done",
            ScanState.Failed => "FAILED",
            _ => "idle"
        });

        if (total > 0) {
            double percent = Math.Min(100.0, done * 100.0 / total);
            sb.Append($" | columns {done}/{total} ({percent:F1}%)");
        } else if (State == ScanState.Running) {
            sb.Append(" | counting columns in the save...");
        }

        sb.Append(
            $" | this run: scanned {scannedThisRun}, retried {retriedThisRun}, failed {failedThisRun}, skipped {skippedThisRun}");
        sb.Append($" | hits this run (a rescanned column counts again; /mcl cache stats shows the real totals): {blocksFoundThisRun} missing blocks, {slotsFoundThisRun} slots with missing items");

        if (State == ScanState.Running && rate > 0 && total > done) {
            double etaSeconds = (total - done) / rate;
            sb.Append($" | {rate:F1} columns/s, ETA {FormatDuration(etaSeconds)}");
        }

        sb.Append(" | ").Append(BuildQueueText());

        if (Cache != null)
            sb.Append($" | write queue {Cache.PendingOps}, write errors {Cache.WriteErrors}");

        sb.Append($" | tick {monitor.SmoothedMs:F1} ms (idle {monitor.BaselineMs:F1} ms)");
        return sb.ToString();
    }

    private static string FormatDuration(double seconds) {
        TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int) t.TotalHours}h {t.Minutes}m" : $"{t.Minutes}m {t.Seconds}s";
    }

    // ======================================================================== incremental updates

    private void MarkDirty(int cx, int cz, int delayMs) {
        if (!config.Current.Cache.IncrementalUpdates || !config.Current.Scanner.Enabled) return;
        dirty[ColumnKey.Pack(cx, cz)] = Environment.TickCount64 + delayMs;
    }

    private void OnColumnLoaded(Vec2i chunkCoord, IWorldChunk[] chunks) {
        if (!Ready) return;
        if (IsOwnLoad(ColumnKey.Pack(chunkCoord.X, chunkCoord.Y))) return; // loaded by this scanner: just scanned
        MarkDirty(chunkCoord.X, chunkCoord.Y, config.Current.Cache.IncrementalDelayMs);
    }

    private bool IsOwnLoad(long key) {
        if (!ownLoads.TryGetValue(key, out long until)) return false;
        if (until > Environment.TickCount64) return true;
        ownLoads.TryRemove(key, out _);
        return false;
    }

    private void OnColumnUnloaded(Vec3i chunkCoord) {
        if (!Ready || !config.Current.Cache.IncrementalUpdates || !config.Current.Scanner.Enabled) return;

        // Fires for every loaded column on shutdown (tens of thousands of times). Skip then.
        if (sapi.Server.IsShuttingDown) return;

        int cx = chunkCoord.X;
        int cz = chunkCoord.Z;
        long key = ColumnKey.Pack(cx, cz);
        dirty.TryRemove(key, out _);

        // A column this scanner loaded itself was scanned right after loading. Do not scan it again on unload.
        if (ownLoads.TryRemove(key, out _)) return;

        // Scan from memory right now (the chunk is about to disappear) while that is cheap.
        // Otherwise the column is re-read from the save a little later.
        bool onMainThread = Environment.CurrentManagedThreadId == mainThreadId;
        if (onMainThread && unloadScansThisTick < MaxUnloadScansPerTick && IsLoaded(cx, cz)) {
            unloadScansThisTick++;
            ScanLoaded(cx, cz);
        } else {
            stale.Enqueue(key);
        }
    }

    private void OnBlockPlaced(IServerPlayer byPlayer, int oldBlockId, BlockSelection blockSel,
        ItemStack withItemStack) =>
        MarkDirtyAt(blockSel, config.Current.Cache.IncrementalDelayMs);

    private void OnBlockBroken(IServerPlayer byPlayer, int oldBlockId, BlockSelection blockSel) =>
        MarkDirtyAt(blockSel, config.Current.Cache.IncrementalDelayMs);

    // Container use: the player may keep moving items for a while, so wait a little longer.
    private void OnBlockUsed(IServerPlayer byPlayer, BlockSelection blockSel) =>
        MarkDirtyAt(blockSel, config.Current.Cache.IncrementalDelayMs + 3000);

    private void MarkDirtyAt(BlockSelection? selection, int delayMs) {
        if (!Ready || selection?.Position == null) return;

        int size = sapi.WorldManager.ChunkSize;
        BlockPos pos = selection.Position;
        MarkDirty(pos.X / size, pos.Z / size, delayMs);
    }

    private void PromoteStale() {
        while (stale.TryDequeue(out long key)) {
            if (priorityKeys.Add(key))
                priority.Enqueue(new ColumnJob(ColumnKey.X(key), ColumnKey.Z(key), false));
        }
    }

    private void ProcessDirty(long now, Stopwatch sw, double budgetMs) {
        if (dirty.IsEmpty) return;

        foreach (KeyValuePair<long, long> pair in dirty) {
            if (sw.Elapsed.TotalMilliseconds >= budgetMs) return;
            if (Cache!.PendingOps >= MaxPendingCacheOps) return;
            if (pair.Value > now) continue;
            if (!dirty.TryRemove(pair.Key, out _)) continue;

            int cx = ColumnKey.X(pair.Key);
            int cz = ColumnKey.Z(pair.Key);
            if (IsLoaded(cx, cz)) ScanLoaded(cx, cz);
            else stale.Enqueue(pair.Key);
        }
    }

    // ======================================================================== helpers

    private void Fail(string message) {
        State = ScanState.Failed;
        LastError = message;
    }

    private string? SafeGetMeta(string key) {
        try {
            if (Cache == null) return null;
            using SqliteConnection conn = Cache.OpenReadConnection();
            return MetaRepository.Get(conn, key);
        } catch (Exception ex) {
            log.Warn($"Could not read '{key}' from the cache: {ex.Message}");
            return null;
        }
    }

    private static long UtcSeconds() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private readonly record struct ColumnJob(int Cx, int Cz, bool CheckExists, bool WholeMap = false);

    private sealed class InFlight {
        public InFlight(ColumnJob job, long startedMs) {
            Job = job;
            StartedMs = startedMs;
        }

        public ColumnJob Job {
            get;
        }
        public long StartedMs {
            get;
            set;
        }
    }

    private sealed record ExistsDone(ColumnJob Job, bool Exists);

    private sealed record LoadedDone(ColumnJob Job);
}
