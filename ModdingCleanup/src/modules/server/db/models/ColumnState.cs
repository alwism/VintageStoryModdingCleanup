namespace ModdingCleanup.modules.server.db.models;

/// <summary>Values of chunk_status.state.</summary>
public static class ColumnState {
    /// <summary>Known from the save file, not scanned yet.</summary>
    public const int Pending = 0;

    public const int Scanned = 1;
    public const int Failed = 2;
}

/// <summary>Values of chunk_status.autofire.</summary>
public static class AutofireColumnState {
    public const int None = 0;
    public const int Planned = 1;
    public const int Current = 2;
    public const int Done = 3;
}
