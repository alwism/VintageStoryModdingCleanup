using System;
using System.Collections.Generic;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.db;

// All write operations of cache.sqlite. They are plain data; the SQL is in the repositories.

public abstract class CacheOp : DbOp { }

/// <summary>Replaces everything cached for one chunk column and records its scan status.</summary>
public sealed class ColumnWriteOp : CacheOp {
    public int Cx {
        get;
        init;
    }
    public int Cz {
        get;
        init;
    }
    public int State {
        get;
        init;
    }
    public long ScannedUtcSeconds {
        get;
        init;
    }
    public IReadOnlyList<MissingBlockRow> Blocks {
        get;
        init;
    } = Array.Empty<MissingBlockRow>();
    public IReadOnlyList<ContainerItemRow> Items {
        get;
        init;
    } = Array.Empty<ContainerItemRow>();

    /// <summary>When true (failed scan) existing rows of the column are kept and only the status is written.</summary>
    public bool KeepExistingRows {
        get;
        init;
    }
}

/// <summary>Deletes all scan results and column statuses (used when the set of missing mods changed).</summary>
public sealed class ResetOp : CacheOp { }

public sealed class MetaOp : CacheOp {
    public MetaOp(string key, string value) {
        Key = key;
        Value = value;
    }

    public string Key {
        get;
    }
    public string Value {
        get;
    }
}

/// <summary>Columns found in the save file (state 0 = pending) so the map layer can show "not scanned".</summary>
public sealed class ColumnsSeenOp : CacheOp {
    public ColumnsSeenOp(IReadOnlyList<long> keys) {
        Keys = keys;
    }

    public IReadOnlyList<long> Keys {
        get;
    }
}

public sealed class DeleteBlocksOp : CacheOp {
    public DeleteBlocksOp(IReadOnlyList<(int X, int Y, int Z)> positions) {
        Positions = positions;
    }

    public IReadOnlyList<(int X, int Y, int Z)> Positions {
        get;
    }
}

public sealed class DeleteItemsOp : CacheOp {
    public DeleteItemsOp(IReadOnlyList<(int X, int Y, int Z, int Slot)> slots) {
        Slots = slots;
    }

    public IReadOnlyList<(int X, int Y, int Z, int Slot)> Slots {
        get;
    }
}

/// <summary>Replaces all cached slot rows of ONE container (after the container was opened or edited).</summary>
public sealed class UpsertContainerOp : CacheOp {
    public int X {
        get;
        init;
    }
    public int Y {
        get;
        init;
    }
    public int Z {
        get;
        init;
    }
    public int Cx {
        get;
        init;
    }
    public int Cz {
        get;
        init;
    }
    public long UtcSeconds {
        get;
        init;
    }
    public IReadOnlyList<ContainerItemRow> Items {
        get;
        init;
    } = Array.Empty<ContainerItemRow>();
}

/// <summary>Sets chunk_status.autofire for a list of columns (AutofireColumnState).</summary>
public sealed class SetAutofireStateOp : CacheOp {
    public SetAutofireStateOp(IReadOnlyList<long> keys, int state) {
        Keys = keys;
        State = state;
    }

    public IReadOnlyList<long> Keys {
        get;
    }
    public int State {
        get;
    }
}

/// <summary>Sets chunk_status.autofire = 0 for every column.</summary>
public sealed class ClearAutofireOp : CacheOp { }

/// <summary>Recomputes missing_blocks / broken_slots of a column from the tables.</summary>
public sealed class RecountColumnOp : CacheOp {
    public RecountColumnOp(int cx, int cz) {
        Cx = cx;
        Cz = cz;
    }

    public int Cx {
        get;
    }
    public int Cz {
        get;
    }
}

// ------------------------------------------------------------------------------ history.sqlite

public abstract class HistoryOp : DbOp { }

public sealed class HistoryInsertOp : HistoryOp {
    public HistoryInsertOp(IReadOnlyList<HistoryEntry> entries) {
        Entries = entries;
    }

    public IReadOnlyList<HistoryEntry> Entries {
        get;
    }
}

/// <summary>Deletes rows older than the retention limits. 0 = limit not used.</summary>
public sealed class HistoryPurgeOp : HistoryOp {
    public int RetentionDays {
        get;
        init;
    }
    public int RetentionMaxRows {
        get;
        init;
    }
    public long NowUtcSeconds {
        get;
        init;
    }
}
