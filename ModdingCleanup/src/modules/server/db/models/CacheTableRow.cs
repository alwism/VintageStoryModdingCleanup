namespace ModdingCleanup.modules.server.db.models;

/// <summary>One line of the unified cache table: a missing block (Kind 0) or a broken container slot (Kind 1).</summary>
public sealed record CacheTableRow(
    int Kind,
    int X,
    int Y,
    int Z,
    string Code,
    string ModId,
    string ContainerType,
    int Slot,
    int StackSize,
    int ItemClass);
