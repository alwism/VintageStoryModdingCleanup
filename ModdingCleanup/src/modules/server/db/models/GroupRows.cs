namespace ModdingCleanup.modules.server.db.models;

/// <summary>Missing blocks grouped by code (and chunk column when Cx/Cz are used). Used by dry run and planning.</summary>
public sealed record BlockGroupRow(int Cx, int Cz, string Code, string ModId, long Count);

/// <summary>Missing items in containers grouped by code (and chunk column when Cx/Cz are used).</summary>
public sealed record ItemGroupRow(int Cx, int Cz, string Code, int ItemClass, string ModId, long Count);

/// <summary>One container for the ESP: position, type, the mod ids and the first broken item code.</summary>
public sealed record ContainerSummaryRow(
    int X, int Y, int Z, string ContainerType, string ModIds, string FirstCode, int Slots);
