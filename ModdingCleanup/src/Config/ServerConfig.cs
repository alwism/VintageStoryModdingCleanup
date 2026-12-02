using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;

namespace ModdingCleanup.Config;

// ---------------------------------------------------------------------------------------------
// Server configuration: file "ModConfig/moddingcleanup-server.json" in the VintagestoryData folder.
//
// Rules for this file's classes:
//  * Never give a collection property a NON-EMPTY default. Newtonsoft appends deserialized items
//    to a pre-filled list, which would duplicate the defaults on every load.
//  * Every value is range-checked by ServerConfigValidator on load and on apply.
//  * Sections for later stages (Autofire, SearchAndDestroy, History, Cache) exist already so the
//    file layout does not change between stages. The engines that consume them arrive later.
// ---------------------------------------------------------------------------------------------

public sealed class ServerConfig : IVersionedConfig {
    /// <summary>Bump when the file layout changes. Older files are rewritten (new keys added) on load.</summary>
    public const int CurrentVersion = 9;

    public ScannerSettings Scanner {
        get;
        set;
    } = new();
    public CacheSettings Cache {
        get;
        set;
    } = new();
    public HistorySettings History {
        get;
        set;
    } = new();
    public AutofireSettings Autofire {
        get;
        set;
    } = new();
    public SearchAndDestroySettings SearchAndDestroy {
        get;
        set;
    } = new();
    public NetworkSettings Network {
        get;
        set;
    } = new();
    public DiagnosticsSettings Diagnostics {
        get;
        set;
    } = new();

    /// <summary>
    ///     The defaults revision (see DefaultChanges) this file has acknowledged. A new file starts at the current
    ///     revision; a file without the key counts as 0. Managed by the "new defaults" prompt, not meant for hand edits.
    /// </summary>
    public int DefaultsVersion {
        get;
        set;
    } = DefaultChanges.Current;

    /// <summary>A file that lacks the key has not acknowledged any revision: start from 0 before it is read.</summary>
    [OnDeserializing]
    private void ResetDefaultsVersion(StreamingContext context) => DefaultsVersion = 0;

    public int ConfigVersion {
        get;
        set;
    } = CurrentVersion;
}

/// <summary>Automatic slow-down when the server tick time rises. Shared by scanner and autofire.</summary>
public sealed class BackoffSettings {
    public bool Enabled {
        get;
        set;
    } = true;

    /// <summary>
    ///     Back-off starts when the measured server tick interval exceeds the idle baseline (the lowest
    ///     recently measured interval) by more than this many ms. Then the cooldown is stretched.
    /// </summary>
    public double TickTimeThresholdMs {
        get;
        set;
    } = 30.0;

    /// <summary>Factor applied to the cooldown while backing off.</summary>
    public double CooldownMultiplier {
        get;
        set;
    } = 4.0;

    /// <summary>Upper limit for the stretched cooldown (ms).</summary>
    public int MaxCooldownMs {
        get;
        set;
    } = 10000;
}

/// <summary>
///     Adaptive parallelism of the whole-map scan: the number of columns read at the same time grows while the server tick
///     stays calm and shrinks as soon as the tick falls behind or reads get close to the timeout.
///     Scanner.ChunksPerBatch is the starting value (and the fixed value when this is disabled).
/// </summary>
public sealed class AdaptiveSettings {
    public bool Enabled {
        get;
        set;
    } = true;

    public int MinInFlight {
        get;
        set;
    } = 4;
    public int MaxInFlight {
        get;
        set;
    } = 48;

    /// <summary>
    ///     Allowed tick overhead (ms above the idle tick interval). Above this the window shrinks; below 60 % of it the
    ///     window may grow.
    /// </summary>
    public double TargetTickOverheadMs {
        get;
        set;
    } = 8.0;

    /// <summary>
    ///     Reads that take longer than this (ms) shrink the window, and the window only grows while reads are below half of
    ///     it.
    ///     The engine reads columns at a fixed speed, so more parallel requests only make every single read slower.
    ///     The age of the OLDEST read still waiting is used, so a stall is noticed before any read completes.
    /// </summary>
    public int MaxPeekLatencyMs {
        get;
        set;
    } = 10000;

    /// <summary>Columns added to the window per evaluation while the server is calm.</summary>
    public int StepUp {
        get;
        set;
    } = 2;

    /// <summary>Time between two evaluations (ms).</summary>
    public int IntervalMs {
        get;
        set;
    } = 2000;
}

public sealed class ScannerSettings {
    public bool Enabled {
        get;
        set;
    } = true;

    /// <summary>Start (or resume) the whole-map scan automatically when the world has loaded.</summary>
    public bool StartOnServerStart {
        get;
        set;
    } = true;

    /// <summary>Maximum time the scanner may use per server tick (ms).</summary>
    public double TimeBudgetMsPerTick {
        get;
        set;
    } = 2.0;

    /// <summary>Columns read at the same time (starting value when Adaptive is enabled).</summary>
    public int ChunksPerBatch {
        get;
        set;
    } = 8;

    public AdaptiveSettings Adaptive {
        get;
        set;
    } = new();

    /// <summary>Pause between two batches (ms).</summary>
    public int CooldownBetweenBatchesMs {
        get;
        set;
    } = 500;

    public BackoffSettings Backoff {
        get;
        set;
    } = new();

    /// <summary>Scan status is logged this often (minutes) until the scan is finished.</summary>
    public int StatusLogIntervalMinutes {
        get;
        set;
    } = 5;

    /// <summary>A chunk column read that has not answered after this many seconds is marked failed.</summary>
    public int PeekTimeoutSeconds {
        get;
        set;
    } = 60;

    /// <summary>Default radius (blocks) of "scan this area".</summary>
    public int ScanAreaRadiusBlocks {
        get;
        set;
    } = 64;

    /// <summary>Server-side cap (blocks) for the scan-area radius, regardless of what a client asks for.</summary>
    public int ScanAreaMaxRadiusBlocks {
        get;
        set;
    } = 256;
}

public sealed class CacheSettings {
    /// <summary>Update the cache on block place/break, container interaction and chunk load/unload.</summary>
    public bool IncrementalUpdates {
        get;
        set;
    } = true;

    /// <summary>How often queued cache writes are flushed to SQLite (ms).</summary>
    public int FlushIntervalMs {
        get;
        set;
    } = 2000;

    /// <summary>Maximum cache write operations (one per scanned chunk column) per SQLite transaction.</summary>
    public int MaxBatchSize {
        get;
        set;
    } = 500;

    /// <summary>
    ///     Delay (ms) between a block place/break/use or chunk load and the re-scan of that chunk column,
    ///     so bursts of events cause one scan.
    /// </summary>
    public int IncrementalDelayMs {
        get;
        set;
    } = 2000;
}

public sealed class HistorySettings {
    /// <summary>History rows older than this many days are purged. 0 = keep forever.</summary>
    public int RetentionDays {
        get;
        set;
    } = 90;

    /// <summary>Oldest rows are purged when the table exceeds this many rows. 0 = unlimited.</summary>
    public int RetentionMaxRows {
        get;
        set;
    } = 1_000_000;

    /// <summary>How often the retention purge runs (minutes).</summary>
    public int PurgeIntervalMinutes {
        get;
        set;
    } = 60;
}

public sealed class AutofireSettings {
    /// <summary>Autofire is OFF by default. Nothing is changed in the save until an admin enables it.</summary>
    public bool Enabled {
        get;
        set;
    } = false;

    public int BatchSize {
        get;
        set;
    } = 50;
    public int CooldownBetweenBatchesMs {
        get;
        set;
    } = 1000;
    public double TimeBudgetMsPerTick {
        get;
        set;
    } = 2.0;
    public BackoffSettings Backoff {
        get;
        set;
    } = new();

    /// <summary>Start autofire automatically when the whole-map scan has finished (only if Enabled is true).</summary>
    public bool AutoStartAfterScan {
        get;
        set;
    } = true;

    /// <summary>A chunk column that is not loaded yet must report back within this many seconds, otherwise it is skipped.</summary>
    public int ColumnLoadTimeoutSeconds {
        get;
        set;
    } = 60;

    /// <summary>
    ///     Make a world backup (the game's own /genbackup, file in the Backups folder) before every run that changes
    ///     something. The run waits until the backup file is complete.
    /// </summary>
    public bool BackupBeforeRun {
        get;
        set;
    } = true;

    /// <summary>The backup must be finished within this many seconds, otherwise the run is cancelled (see ContinueWithoutBackup).</summary>
    public int BackupTimeoutSeconds {
        get;
        set;
    } = 900;

    /// <summary>When the backup cannot be made (hosted mode, timeout) run anyway. Off = the run is cancelled and nothing is changed.</summary>
    public bool ContinueWithoutBackup {
        get;
        set;
    } = false;

    /// <summary>Ask the engine to save the world when an autofire run has finished (makes sure the changes are on disk).</summary>
    public bool SaveWorldWhenFinished {
        get;
        set;
    } = true;

    /// <summary>
    ///     LEGACY: rules used to live here (config version 5 and older). They are read once so the server can move them
    ///     into the rules file (see RulesMigration) and are never written back. Do not use.
    /// </summary>
    [JsonProperty("Rules")]
    public List<AutofireRule> LegacyRules {
        get;
        set;
    } = new();

    public bool ShouldSerializeLegacyRules() => false;
}

public sealed class SearchAndDestroySettings {
    /// <summary>Upper bound of ESP entries the server sends to one client for its loaded area.</summary>
    public int EspMaxEntriesPerClient {
        get;
        set;
    } = 5000;

    /// <summary>Upper bound of entries in a single ESP packet.</summary>
    public int EspMaxEntriesPerPacket {
        get;
        set;
    } = 200;

    /// <summary>Minimum time between two ESP updates to the same client (ms).</summary>
    public int EspMinIntervalMs {
        get;
        set;
    } = 1000;

    /// <summary>Largest page (rows) a client may request for the cache and history tables.</summary>
    public int CachePageSizeMax {
        get;
        set;
    } = 500;

    /// <summary>Minimum time between two remote container-open requests from one player (ms).</summary>
    public int RemoteOpenMinIntervalMs {
        get;
        set;
    } = 500;

    /// <summary>Minimum time between two container edits from one player (ms).</summary>
    public int ContainerEditMinIntervalMs {
        get;
        set;
    } = 100;

    /// <summary>Containers with more slots than this are refused by the admin container view.</summary>
    public int ContainerMaxSlots {
        get;
        set;
    } = 256;

    /// <summary>
    ///     True: the remote hotkey opens ANY container in range (line of sight). False: only containers that hold
    ///     missing items (i.e. that are in the cache) can be opened remotely.
    /// </summary>
    public bool RemoteOpenAnyContainer {
        get;
        set;
    } = true;
}

public sealed class NetworkSettings {
    /// <summary>Generic per-player limit for incoming packets of this mod (per second).</summary>
    public int MaxRequestsPerSecondPerPlayer {
        get;
        set;
    } = 10;

    /// <summary>
    ///     While an authorized admin is working in this mod's windows, the server's AFK timer
    ///     (KickClientsAfterAfkSeconds in serverconfig.json) is reset, so setting up rules does not get you kicked.
    /// </summary>
    public bool KeepAliveWhileUiOpen {
        get;
        set;
    } = true;
}

public sealed class DiagnosticsSettings {
    public bool VerboseLogging {
        get;
        set;
    } = false;
}
