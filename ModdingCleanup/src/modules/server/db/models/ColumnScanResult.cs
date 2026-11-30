using System.Collections.Generic;

namespace ModdingCleanup.modules.server.db.models;

/// <summary>Result of scanning one chunk column (all chunks with the same chunk X/Z).</summary>
public sealed class ColumnScanResult {
    public List<MissingBlockRow> Blocks {
        get;
    } = new();
    public List<ContainerItemRow> Items {
        get;
    } = new();
}
