namespace ModdingCleanup.modules.server.db.models;

/// <summary>One slot of a container that holds an item or block of a missing (removed) mod.</summary>
public sealed record ContainerItemRow(
    int X,
    int Y,
    int Z,
    string ContainerType,
    int SlotIndex,
    string ItemCode,
    int ItemClass, // 0 = block, 1 = item (EnumItemClass)
    string ModId,
    int StackSize);
