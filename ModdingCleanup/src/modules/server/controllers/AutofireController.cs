using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.db.repositories;
using ModdingCleanup.modules.server.rules;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.controllers;

/// <summary>
///     Automatic mode. A run works through every scanned chunk column that has findings:
///     one column at a time, in batches of at most Autofire.BatchSize changes, with a cooldown between batches,
///     a per-tick time budget and an automatic slow-down when the server tick rises.
///     Everything is applied on the main thread through the normal block accessor / inventory slots; every change is
///     written to the history table and removed from the cache.
/// </summary>
public sealed class AutofireController {
    private readonly CacheController _cache;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Queue<long> _columns = new();
    private readonly ConfigFileManager<ServerConfig> _config;
    private readonly List<long> _doneKeys = new();
    private readonly HistoryController _history;
    private readonly ModLog _log;
    private readonly TickMonitor _monitor = new();
    private readonly RuleController _rules;

    private readonly BackupService _backup;
    private readonly ICoreServerAPI _sapi;
    private readonly ScanService _scan;
    private readonly List<WorkItem> _work = new();
    private string _actor = HistoryController.ActorAutofire;
    private bool _autoTried;
    private long _countAtFinish = -1;
    private long _nextWatchMs;
    private object? _rulesAtFinish;
    private bool _watchBusy;
    private double _avgBatchMs;
    private bool _backingOff;
    private int _batchCount;
    private long _batchStartedMs;
    private long _blocksRemoved, _blocksReplaced, _itemsRemoved, _itemsReplaced, _skipped, _stale, _errors;
    private int _chunkSize;
    private bool _columnLoading;
    private bool _columnReady;
    private long _columnRequestedMs;
    private long _columnsTotal, _columnsDone, _batchesDone;
    private long _currentKey = -1;
    private long _listenerId;
    private string _message = "";
    private long _nextBatchAtMs;
    private int _planGeneration;

    private int _workIndex;

    public AutofireController(
        ICoreServerAPI sapi, ModLog log, ConfigFileManager<ServerConfig> config, ScanService scan,
        CacheController cache, HistoryController history, RuleController rules) {
        _sapi = sapi;
        _log = log;
        _config = config;
        _scan = scan;
        _cache = cache;
        _history = history;
        _rules = rules;
        _backup = new BackupService(sapi, log);
    }

    public AutofireState State {
        get;
        private set;
    } = AutofireState.Idle;

    public void Initialize() {
        _chunkSize = _sapi.WorldManager.ChunkSize;
        _listenerId = _sapi.Event.RegisterGameTickListener(OnTick, 20);
    }

    public void Dispose() {
        if (_listenerId != 0) _sapi.Event.UnregisterGameTickListener(_listenerId);
        _listenerId = 0;
    }

    public AutofireStatus Snapshot() => new() {
        State = State,
        Message = _message,
        ColumnsTotal = _columnsTotal,
        ColumnsDone = _columnsDone,
        BatchesDone = _batchesDone,
        BlocksRemoved = _blocksRemoved,
        BlocksReplaced = _blocksReplaced,
        ItemsRemoved = _itemsRemoved,
        ItemsReplaced = _itemsReplaced,
        Skipped = _skipped,
        Stale = _stale,
        Errors = _errors,
        CurrentCx = _currentKey < 0 ? 0 : ColumnKey.X(_currentKey),
        CurrentCz = _currentKey < 0 ? 0 : ColumnKey.Z(_currentKey),
        AvgBatchMs = _avgBatchMs,
        BackingOff = _backingOff
    };

    // ------------------------------------------------------------------ control

    /// <summary>Starts a run. Requires a finished whole-map scan unless force is true. Returns a user message.</summary>
    public string Start(string actor, bool force) {
        if (State is AutofireState.Running or AutofireState.Planning or AutofireState.Paused
            or AutofireState.WaitingForBackup)
            return Msg.T("autofire-already-running");
        if (!_cache.Available) return Msg.T("scan-not-ready");
        if (_rules.Rules.IsEmpty) return Msg.T("autofire-no-rules");
        if (!force && !_scan.WholeMapComplete) {
            State = AutofireState.WaitingForScan;
            _message = Msg.T("autofire-waiting-scan");
            return _message;
        }

        _actor = string.IsNullOrWhiteSpace(actor) ? HistoryController.ActorAutofire : actor;
        BeginPlanning();
        return Msg.T("autofire-planning");
    }

    public string Stop() {
        if (State is AutofireState.Idle or AutofireState.Finished or AutofireState.Failed)
            return Msg.T("autofire-not-running");

        _planGeneration++;
        _backup.Cancel();
        _columns.Clear();
        _work.Clear();
        FinishCurrentColumnState(false);
        State = AutofireState.Idle;
        _message = Msg.T("autofire-stopped");
        return _message;
    }

    public string Pause() {
        if (State != AutofireState.Running) return Msg.T("autofire-not-running");

        State = AutofireState.Paused;
        return Msg.T("autofire-paused");
    }

    public string Resume() {
        if (State != AutofireState.Paused) return Msg.T("autofire-not-paused");

        State = AutofireState.Running;
        return Msg.T("autofire-resumed");
    }

    // ------------------------------------------------------------------ planning

    private void BeginPlanning() {
        State = AutofireState.Planning;
        _message = Msg.T("autofire-planning");
        _columnsTotal = _columnsDone = _batchesDone = 0;
        _blocksRemoved = _blocksReplaced = _itemsRemoved = _itemsReplaced = _skipped = _stale = _errors = 0;
        _columns.Clear();
        _work.Clear();
        _doneKeys.Clear();
        _currentKey = -1;
        _columnLoading = _columnReady = false;
        _avgBatchMs = 0;
        int generation = ++_planGeneration;

        Task.Run(() => {
            try {
                List<long> keys = _cache.Read(ChunkStatusRepository.ListColumnsWithFindings);
                _sapi.Event.EnqueueMainThreadTask(() => PlanReady(generation, keys), "moddingcleanup-autofire-plan");
            } catch (Exception ex) {
                _sapi.Event.EnqueueMainThreadTask(() => Fail("Planning failed: " + ex.Message),
                    "moddingcleanup-autofire-planfail");
            }
        });
    }

    private void PlanReady(int generation, List<long> keys) {
        if (generation != _planGeneration || State != AutofireState.Planning) return;

        _cache.ClearAutofireState();
        foreach (long key in keys) _columns.Enqueue(key);
        _columnsTotal = keys.Count;
        _cache.SetAutofireState(keys, AutofireColumnState.Planned);

        if (keys.Count == 0) {
            Finish();
            return;
        }

        if (_config.Current.Autofire.BackupBeforeRun) {
            State = AutofireState.WaitingForBackup;
            _message = Msg.T("autofire-backup-waiting");
            _backup.Begin(_clock.ElapsedMilliseconds, _config.Current.Autofire.BackupTimeoutSeconds);
            _log.Info($"Autofire by {_actor}: {keys.Count} chunk column(s) planned, waiting for the backup.");
            return;
        }

        StartRunning(keys.Count);
    }

    private void StartRunning(int columns) {
        State = AutofireState.Running;
        _message = Msg.T("autofire-running");
        _nextBatchAtMs = _clock.ElapsedMilliseconds;
        _log.Info($"Autofire started by {_actor}: {columns} chunk column(s) planned.");
    }

    /// <summary>Waits for the backup; starts the run when it is done, or cancels / continues when it failed.</summary>
    private void PollBackup() {
        BackupState state = _backup.Poll(_clock.ElapsedMilliseconds);
        if (state == BackupState.Running) return;

        if (state == BackupState.Done) {
            _log.Info(_backup.Message);
            StartRunning((int) _columnsTotal);
            return;
        }

        if (_config.Current.Autofire.ContinueWithoutBackup) {
            _log.Warn("Backup failed, continuing because Autofire.ContinueWithoutBackup is on: " + _backup.Message);
            StartRunning((int) _columnsTotal);
            return;
        }

        _columns.Clear();
        _work.Clear();
        _cache.ClearAutofireState();
        Fail(Msg.T("autofire-backup-failed", _backup.Message));
    }

    // ------------------------------------------------------------------ tick

    private void OnTick(float dt) {
        _monitor.Tick();
        AutofireSettings s = _config.Current.Autofire;

        if (State == AutofireState.Idle && !_autoTried && s.Enabled && s.AutoStartAfterScan &&
            _scan.WholeMapComplete && !_rules.Rules.IsEmpty) {
            // Autofire is enabled in the config and the whole-map scan is complete: start once per server run.
            _autoTried = true;
            _actor = HistoryController.ActorAutofire;
            BeginPlanning();
            return;
        }

        if (State == AutofireState.WaitingForScan) {
            if (s.Enabled && _scan.WholeMapComplete && !_rules.Rules.IsEmpty) {
                _actor = HistoryController.ActorAutofire;
                BeginPlanning();
            }

            return;
        }

        if (State == AutofireState.WaitingForBackup) {
            PollBackup();
            return;
        }

        if (State == AutofireState.Finished) Watch(s);

        if (State != AutofireState.Running) return;

        _backingOff = s.Backoff.Enabled && _monitor.IsOverloaded(s.Backoff.TickTimeThresholdMs);
        long now = _clock.ElapsedMilliseconds;
        if (now < _nextBatchAtMs) return;

        try {
            Step(s, now);
        } catch (Exception ex) {
            _errors++;
            _log.Error("Autofire step failed: " + ex);
            SkipCurrentColumn();
        }
    }

    /// <summary>
    ///     Armed: autofire is on, has rules, and will fix what the scanner or players' container use find from now on.
    ///     After a finished run it checks the cache counters every few seconds; when there are new findings (or the rules
    ///     changed) it plans a new run by itself, so nothing waits for the next restart or manual start.
    /// </summary>
    public bool Armed => _config.Current.Autofire.Enabled && _config.Current.Autofire.AutoStartAfterScan &&
                         !_rules.Rules.IsEmpty;

    /// <summary>
    ///     "Planned" (yellow in the ESP): rules exist and autofire is switched on in the config OR a run was started by hand
    ///     (waiting, planning, running, paused). It does not depend on the current batch.
    /// </summary>
    public bool PlanningActive => _config.Current.Autofire.Enabled || State is AutofireState.WaitingForScan
        or AutofireState.Planning or AutofireState.Running or AutofireState.Paused or AutofireState.WaitingForBackup;

    private const long WatchIntervalMs = 10_000;

    private void Watch(AutofireSettings s) {
        long now = _clock.ElapsedMilliseconds;
        if (_watchBusy || now < _nextWatchMs || !s.Enabled || !s.AutoStartAfterScan || _rules.Rules.IsEmpty ||
            !_cache.Available) return;

        _nextWatchMs = now + WatchIntervalMs;
        _watchBusy = true;
        Task.Run(() => {
            long total = -1;
            try {
                CacheStats stats = _cache.Counts();
                total = stats.MissingBlocks + stats.BrokenSlots;
            } catch (Exception ex) {
                _log.Warn("Autofire watch failed: " + ex.Message);
            }

            _sapi.Event.EnqueueMainThreadTask(() => {
                _watchBusy = false;
                if (State != AutofireState.Finished || total < 0) return;

                if (_countAtFinish < 0) {
                    // first look after a run: remember what is left (entries the rules skip stay in the cache)
                    _countAtFinish = total;
                    _rulesAtFinish = _rules.Rules;
                    return;
                }

                if (total > 0 && (total != _countAtFinish || !ReferenceEquals(_rulesAtFinish, _rules.Rules))) {
                    _log.Info("Autofire: new findings or changed rules, planning another run.");
                    _actor = HistoryController.ActorAutofire;
                    BeginPlanning();
                }
            }, "moddingcleanup-autofire-watch");
        });
    }

    private void Step(AutofireSettings s, long now) {
        // 1. Make sure a column is current and loaded.
        if (_currentKey < 0) {
            if (_columns.Count == 0) {
                Finish();
                return;
            }

            _currentKey = _columns.Dequeue();
            _columnLoading = false;
            _columnReady = false;
            _work.Clear();
            _workIndex = 0;
            _cache.SetAutofireState(new[] {
                _currentKey
            }, AutofireColumnState.Current);
        }

        int cx = ColumnKey.X(_currentKey), cz = ColumnKey.Z(_currentKey);

        if (!_columnReady) {
            if (IsLoaded(cx, cz)) {
                _columnReady = true;
            } else if (!_columnLoading) {
                _columnLoading = true;
                _columnRequestedMs = now;
                _sapi.WorldManager.LoadChunkColumnPriority(cx, cz, new ChunkLoadOptions {
                    KeepLoaded = false,
                    OnLoaded = () => _columnReady = true
                });
                return;
            } else if (now - _columnRequestedMs > s.ColumnLoadTimeoutSeconds * 1000L) {
                _log.Warn(
                    $"Autofire: chunk column {cx},{cz} did not load within {s.ColumnLoadTimeoutSeconds} s, skipped.");
                _errors++;
                SkipCurrentColumn();
                return;
            } else {
                return;
            }
        }

        // 2. Build the work list of this column from the cache (small, indexed query).
        if (_work.Count == 0 && _workIndex == 0) {
            BuildWork(cx, cz);
            if (_work.Count == 0) {
                CompleteColumn();
                return;
            }
        }

        // 3. Apply up to BatchSize changes within the per-tick budget.
        if (_batchCount == 0) _batchStartedMs = now;

        var budget = Stopwatch.StartNew();
        int batchSize = Math.Max(1, s.BatchSize);
        double budgetMs = Math.Max(0.1, s.TimeBudgetMsPerTick);
        var historyEntries = new List<HistoryEntry>();
        var removedBlocks = new List<(int, int, int)>();
        var removedItems = new List<(int, int, int, int)>();

        while (_workIndex < _work.Count && _batchCount < batchSize && budget.Elapsed.TotalMilliseconds < budgetMs) {
            WorkItem item = _work[_workIndex++];
            _batchCount++;
            if (item.Target == RuleTarget.Block) ApplyBlock(item, historyEntries, removedBlocks);
            else ApplyItem(item, historyEntries, removedItems);
        }

        _history.Record(historyEntries);
        _cache.ForgetBlocks(removedBlocks, removedBlocks.Count > 0
            ? new[] {
                _currentKey
            }
            : Array.Empty<long>());
        _cache.ForgetItems(removedItems, removedItems.Count > 0
            ? new[] {
                _currentKey
            }
            : Array.Empty<long>());

        bool columnDone = _workIndex >= _work.Count;
        if (columnDone || _batchCount >= batchSize) {
            _batchesDone++;
            double took = _clock.ElapsedMilliseconds - _batchStartedMs;
            _avgBatchMs = _avgBatchMs == 0 ? took : _avgBatchMs * 0.8 + took * 0.2;
            _rules.MeasuredBatchMs = _avgBatchMs;
            _batchCount = 0;

            double cooldown = s.CooldownBetweenBatchesMs;
            if (_backingOff) cooldown = Math.Min(cooldown * s.Backoff.CooldownMultiplier, s.Backoff.MaxCooldownMs);
            _nextBatchAtMs = _clock.ElapsedMilliseconds + (long) cooldown;

            if (columnDone) CompleteColumn();
        }
    }

    private void BuildWork(int cx, int cz) {
        RuleSet rules = _rules.Rules;
        List<MissingBlockRow> blocks = _cache.BlocksInChunk(cx, cz);
        List<ContainerItemRow> items = _cache.Read(c => ContainerItemRepository.ListChunk(c, cx, cz));

        foreach (MissingBlockRow b in blocks) {
            RuleDecision? d = rules.Decide(RuleTarget.Block, b.BlockCode, b.ModId);
            if (d == null || d.Action == RuleAction.Skip) {
                _skipped++;
                continue;
            }

            _work.Add(new WorkItem {
                Target = RuleTarget.Block,
                X = b.X,
                Y = b.Y,
                Z = b.Z,
                Code = b.BlockCode,
                ModId = b.ModId,
                Decision = d
            });
        }

        foreach (ContainerItemRow i in items) {
            RuleDecision? d = rules.Decide(RuleTarget.Item, i.ItemCode, i.ModId);
            if (d == null || d.Action == RuleAction.Skip) {
                _skipped++;
                continue;
            }

            _work.Add(new WorkItem {
                Target = RuleTarget.Item,
                X = i.X,
                Y = i.Y,
                Z = i.Z,
                Slot = i.SlotIndex,
                Code = i.ItemCode,
                ModId = i.ModId,
                Decision = d
            });
        }
    }

    // ------------------------------------------------------------------ apply one change

    private void ApplyBlock(WorkItem item, List<HistoryEntry> history, List<(int, int, int)> forget) {
        var pos = new BlockPos(item.X, item.Y, item.Z);
        IBlockAccessor accessor = _sapi.World.BlockAccessor;
        Block current = accessor.GetBlock(pos);

        // Verify the cache is still true: the block must still be the missing block we recorded.
        MissingDetector? detector = _scan.Detector;
        if (detector == null || !detector.IsBlockIdMissing(current.Id) ||
            detector.DescribeBlock(current.Id).Code != item.Code) {
            _stale++;
            forget.Add((item.X, item.Y, item.Z));
            return;
        }

        // Snapshot the inventory first: it is gone once the block is changed.
        string oldValue = HistoryController.BlockValue(item.Code, current.Id,
            HistoryController.SnapshotInventory(accessor.GetBlockEntity(pos)));
        string newValue;
        string action;

        if (item.Decision.Action == RuleAction.Replace) {
            Block? replacement = _sapi.World.GetBlock(new AssetLocation(item.Decision.ReplaceWith));
            if (replacement == null || replacement.Id == 0) {
                _errors++;
                return;
            }

            accessor.SetBlock(replacement.Id, pos);
            newValue = HistoryController.BlockValue(item.Decision.ReplaceWith, replacement.Id);
            action = "replace_block";
            _blocksReplaced++;
        } else {
            accessor.SetBlock(0, pos);
            newValue = HistoryController.BlockValue("air", 0);
            action = "remove_block";
            _blocksRemoved++;
        }

        // Make sure the chunk is written to the save (SetBlock marks it modified; this is belt and braces).
        accessor.MarkBlockModified(pos);

        forget.Add((item.X, item.Y, item.Z));
        history.Add(new HistoryEntry {
            Actor = HistoryController.ActorAutofire, // always "autofire"; who pressed Start is only in the log
            Action = action,
            TargetKind = "block",
            X = item.X,
            Y = item.Y,
            Z = item.Z,
            OldValue = oldValue,
            NewValue = newValue,
            Rule = item.Decision.RuleText,
            Details = "mod=" + item.ModId
        });
    }

    private void ApplyItem(WorkItem item, List<HistoryEntry> history, List<(int, int, int, int)> forget) {
        var pos = new BlockPos(item.X, item.Y, item.Z);
        BlockEntity? entity = _sapi.World.BlockAccessor.GetBlockEntity(pos);
        IInventory? inventory = (entity as IBlockEntityContainer)?.Inventory;
        MissingDetector? detector = _scan.Detector;

        if (inventory == null || detector == null || item.Slot < 0 || item.Slot >= inventory.Count) {
            _stale++;
            forget.Add((item.X, item.Y, item.Z, item.Slot));
            return;
        }

        ItemSlot slot = inventory[item.Slot] ?? throw new InvalidOperationException();
        ItemStack? stack = slot?.Itemstack;
        if (stack == null || !detector.IsStackMissing(stack, _sapi.World, out string code, out _) ||
            code != item.Code) {
            _stale++;
            forget.Add((item.X, item.Y, item.Z, item.Slot));
            return;
        }

        string oldValue = HistoryController.StackValue(stack, code);
        string newValue;
        string action;

        if (item.Decision.Action == RuleAction.Replace) {
            ItemStack? replacement = CreateStack(item.Decision.ReplaceWith, stack.StackSize);
            if (replacement == null) {
                _errors++;
                return;
            }

            slot?.Itemstack = replacement;
            newValue = HistoryController.StackValue(replacement, item.Decision.ReplaceWith);
            action = "replace_item";
            _itemsReplaced++;
        } else {
            slot?.Itemstack = null;
            newValue = HistoryController.StackValue(null, "");
            action = "remove_item";
            _itemsRemoved++;
        }

        // Data-level persist: the block entity is saved with its chunk when it is marked dirty.
        entity!.MarkDirty(true);

        forget.Add((item.X, item.Y, item.Z, item.Slot));
        history.Add(new HistoryEntry {
            Actor = HistoryController.ActorAutofire, // always "autofire"; who pressed Start is only in the log
            Action = action,
            TargetKind = "item",
            X = item.X,
            Y = item.Y,
            Z = item.Z,
            SlotIndex = item.Slot,
            OldValue = oldValue,
            NewValue = newValue,
            Rule = item.Decision.RuleText,
            Details = "mod=" + item.ModId
        });
    }

    private ItemStack? CreateStack(string code, int size) {
        var location = new AssetLocation(code);
        Item? item = _sapi.World.GetItem(location);
        if (item != null && item.Id != 0) return new ItemStack(item, size);

        Block? block = _sapi.World.GetBlock(location);
        return block != null && block.Id != 0 ? new ItemStack(block, size) : null;
    }

    // ------------------------------------------------------------------ column bookkeeping

    private bool IsLoaded(int cx, int cz) => _sapi.WorldManager.GetChunk(cx, 0, cz) != null;

    private void CompleteColumn() {
        FinishCurrentColumnState(true);
    }

    private void SkipCurrentColumn() {
        FinishCurrentColumnState(false);
    }

    private void FinishCurrentColumnState(bool done) {
        if (_currentKey >= 0) {
            _cache.SetAutofireState(new[] {
                _currentKey
            }, done ? AutofireColumnState.Done : AutofireColumnState.Planned);
            if (done) _columnsDone++;
        }

        _currentKey = -1;
        _work.Clear();
        _workIndex = 0;
        _batchCount = 0;
        _columnLoading = _columnReady = false;
    }

    private void Finish() {
        State = AutofireState.Finished;
        _countAtFinish = -1;
        _nextWatchMs = _clock.ElapsedMilliseconds + WatchIntervalMs;
        _message = Msg.T("autofire-finished");
        _currentKey = -1;
        _log.Info(
            $"Autofire finished: {_blocksRemoved} block(s) removed, {_blocksReplaced} replaced, {_itemsRemoved} item stack(s) removed, " +
            $"{_itemsReplaced} replaced, {_skipped} skipped, {_stale} stale, {_errors} error(s).");

        if (_config.Current.Autofire.SaveWorldWhenFinished) {
            // IWorldManagerAPI.SaveGame is a property (the save data), not a method, so a save cannot be triggered
            // from here. Modified chunks and block entities are written by the engine's normal autosave.
            _log.Info("Autofire changes are written by the next autosave (use /autosavenow to force it).");
        }
    }

    private void Fail(string message) {
        State = AutofireState.Failed;
        _message = message;
        _log.Error(message);
    }

    private sealed class WorkItem {
        public string Code = "";
        public RuleDecision Decision = null!;
        public string ModId = "";
        public RuleTarget Target;
        public int X, Y, Z, Slot;
    }
}
