using System.Linq;

namespace ModdingCleanup.modules.client.gui.hub;

public enum FieldKind {
    Bool,
    Int,
    Double,
    Color,
    Choice
}

/// <summary>One editable setting: JSON path, kind and the allowed range (the same ranges the validators enforce).</summary>
public sealed record FieldDef(string Path, FieldKind Kind, double Min, double Max, double Step) {
    /// <summary>Lang keys: cfg-&lt;path&gt; and cfg-&lt;path&gt;-hint (path lower case, '.' replaced by '-').</summary>
    public string LabelKey => "cfg-" + Path.ToLowerInvariant().Replace('.', '-');
    public string HintKey => LabelKey + "-hint";
}

/// <summary>Which settings the Config tab shows in which sub-tab. Generated from the field table (do not reorder keys).</summary>
public static class SettingsSchema {
    public static readonly FieldDef[] Scanner = {
        new("Scanner.Enabled", FieldKind.Bool, 0, 0, 0),
        new("Scanner.StartOnServerStart", FieldKind.Bool, 0, 0, 0),
        new("Scanner.TimeBudgetMsPerTick", FieldKind.Double, 0.1, 20, 0.5),
        new("Scanner.ChunksPerBatch", FieldKind.Int, 1, 512, 1),
        new("Scanner.CooldownBetweenBatchesMs", FieldKind.Int, 0, 60000, 100),
        new("Scanner.StatusLogIntervalMinutes", FieldKind.Int, 1, 1440, 1),
        new("Scanner.PeekTimeoutSeconds", FieldKind.Int, 5, 3600, 5),
        new("Scanner.ScanAreaRadiusBlocks", FieldKind.Int, 1, 2048, 8),
        new("Scanner.ScanAreaMaxRadiusBlocks", FieldKind.Int, 1, 2048, 8),
        new("Scanner.Adaptive.Enabled", FieldKind.Bool, 0, 0, 0),
        new("Scanner.Adaptive.MinInFlight", FieldKind.Int, 1, 256, 1),
        new("Scanner.Adaptive.MaxInFlight", FieldKind.Int, 1, 512, 1),
        new("Scanner.Adaptive.TargetTickOverheadMs", FieldKind.Double, 0.5, 200, 0.5),
        new("Scanner.Adaptive.MaxPeekLatencyMs", FieldKind.Int, 500, 600000, 500),
        new("Scanner.Adaptive.StepUp", FieldKind.Int, 1, 64, 1),
        new("Scanner.Adaptive.IntervalMs", FieldKind.Int, 500, 60000, 500),
        new("Scanner.Backoff.Enabled", FieldKind.Bool, 0, 0, 0),
        new("Scanner.Backoff.TickTimeThresholdMs", FieldKind.Double, 5, 1000, 5),
        new("Scanner.Backoff.CooldownMultiplier", FieldKind.Double, 1, 100, 0.5),
        new("Scanner.Backoff.MaxCooldownMs", FieldKind.Int, 0, 600000, 500)
    };

    public static readonly FieldDef[] Autofire = {
        new("Autofire.Enabled", FieldKind.Bool, 0, 0, 0),
        new("Autofire.AutoStartAfterScan", FieldKind.Bool, 0, 0, 0),
        new("Autofire.BatchSize", FieldKind.Int, 1, 10000, 10),
        new("Autofire.CooldownBetweenBatchesMs", FieldKind.Int, 0, 60000, 100),
        new("Autofire.TimeBudgetMsPerTick", FieldKind.Double, 0.1, 20, 0.5),
        new("Autofire.ColumnLoadTimeoutSeconds", FieldKind.Int, 5, 3600, 5),
        new("Autofire.SaveWorldWhenFinished", FieldKind.Bool, 0, 0, 0),
        new("Autofire.BackupBeforeRun", FieldKind.Bool, 0, 0, 0),
        new("Autofire.BackupTimeoutSeconds", FieldKind.Int, 10, 86400, 30),
        new("Autofire.ContinueWithoutBackup", FieldKind.Bool, 0, 0, 0),
        new("Autofire.Backoff.Enabled", FieldKind.Bool, 0, 0, 0),
        new("Autofire.Backoff.TickTimeThresholdMs", FieldKind.Double, 5, 1000, 5),
        new("Autofire.Backoff.CooldownMultiplier", FieldKind.Double, 1, 100, 0.5),
        new("Autofire.Backoff.MaxCooldownMs", FieldKind.Int, 0, 600000, 500)
    };

    public static readonly FieldDef[] Search = {
        new("SearchAndDestroy.EspMaxEntriesPerClient", FieldKind.Int, 1, 50000, 100),
        new("SearchAndDestroy.EspMaxEntriesPerPacket", FieldKind.Int, 1, 2000, 10),
        new("SearchAndDestroy.EspMinIntervalMs", FieldKind.Int, 100, 60000, 100),
        new("SearchAndDestroy.CachePageSizeMax", FieldKind.Int, 1, 2000, 10),
        new("SearchAndDestroy.RemoteOpenMinIntervalMs", FieldKind.Int, 0, 60000, 50),
        new("SearchAndDestroy.ContainerEditMinIntervalMs", FieldKind.Int, 0, 60000, 50),
        new("SearchAndDestroy.ContainerMaxSlots", FieldKind.Int, 1, 4096, 16),
        new("SearchAndDestroy.RemoteOpenAnyContainer", FieldKind.Bool, 0, 0, 0)
    };

    public static readonly FieldDef[] Storage = {
        new("Cache.IncrementalUpdates", FieldKind.Bool, 0, 0, 0),
        new("Cache.FlushIntervalMs", FieldKind.Int, 100, 60000, 100),
        new("Cache.MaxBatchSize", FieldKind.Int, 1, 10000, 50),
        new("Cache.IncrementalDelayMs", FieldKind.Int, 0, 60000, 100),
        new("History.RetentionDays", FieldKind.Int, 0, 36500, 1),
        new("History.RetentionMaxRows", FieldKind.Int, 0, 100000000, 10000),
        new("History.PurgeIntervalMinutes", FieldKind.Int, 1, 10080, 1)
    };

    public static readonly FieldDef[] General = {
        new("Network.MaxRequestsPerSecondPerPlayer", FieldKind.Int, 1, 100, 1),
        new("Network.KeepAliveWhileUiOpen", FieldKind.Bool, 0, 0, 0),
        new("Diagnostics.VerboseLogging", FieldKind.Bool, 0, 0, 0)
    };

    /// <summary>The rarely changed server settings on one page (search, storage, general), shown as a paged list.</summary>
    public static readonly FieldDef[] Advanced = Search.Concat(Storage).Concat(General).ToArray();

    /// <summary>The allowed values of the choice settings (stored ids). Labels: cfg-&lt;path&gt;-&lt;id lower case&gt;.</summary>
    public static readonly System.Collections.Generic.Dictionary<string, string[]> Choices = new() {
        ["Esp.FarStyle"] = new[] { "Dot", "Line", "Cross", "Box" }
    };

    public static readonly FieldDef[] Client = {
        new("Esp.FarStyle", FieldKind.Choice, 0, 0, 0),
        new("Esp.FullBoxDistance", FieldKind.Int, 0, 512, 4),
        new("Colors.ContainerWithMissingItems", FieldKind.Color, 0, 0, 0),
        new("Colors.MissingBlock", FieldKind.Color, 0, 0, 0),
        new("Colors.PlannedByAutofire", FieldKind.Color, 0, 0, 0),
        new("Colors.HistoryMark", FieldKind.Color, 0, 0, 0),
        new("Colors.BrokenSlot", FieldKind.Color, 0, 0, 0),
        new("Ui.AbsoluteCoordinates", FieldKind.Bool, 0, 0, 0),
        new("Ui.Scale", FieldKind.Double, 0.5, 1.5, 0.1),
        new("Ui.AutoFit", FieldKind.Bool, 0, 0, 0)
    };
}
