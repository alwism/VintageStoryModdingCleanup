using System;

namespace ModdingCleanup.modules.client.esp;

/*
 * One ESP entry received from the server
 */
public sealed class EspEntry(int x, int y, int z, int kind, string modId, string code, bool planned = false) {
    public const int KindBlock = 0;
    public const int KindContainer = 1;

    private string[]? _modIds;

    public int X { get; } = x;
    public int Y { get; } = y;
    public int Z { get; } = z;
    public int Kind { get; } = kind;
    public string ModId { get; } = modId;
    public string Code { get; } = code;

    /// <summary>True when an autofire rule would remove or replace this entry (drawn in the "planned" colour).</summary>
    public bool Planned { get; } = planned;

    /// <summary>The mod ids of the entry (a container carries a comma separated list). Split once, not per filter pass.</summary>
    public string[] ModIds => _modIds ??= ModId.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
