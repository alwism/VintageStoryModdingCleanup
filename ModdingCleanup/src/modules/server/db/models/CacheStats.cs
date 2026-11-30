using System.Collections.Generic;

namespace ModdingCleanup.modules.server.db.models;

/// <summary>Counters shown by "/mcl cache stats" and the progress UI.</summary>
public sealed class CacheStats {
    public long PendingColumns {
        get;
        set;
    }
    public long ScannedColumns {
        get;
        set;
    }
    public long FailedColumns {
        get;
        set;
    }
    public long MissingBlocks {
        get;
        set;
    }
    public long ContainersWithMissingItems {
        get;
        set;
    }
    public long BrokenSlots {
        get;
        set;
    }
    public long DistinctModIds {
        get;
        set;
    }
    public List<(string ModId, long Count)> TopBlockMods {
        get;
    } = new();
    public List<(string ModId, long Count)> TopItemMods {
        get;
    } = new();
}
