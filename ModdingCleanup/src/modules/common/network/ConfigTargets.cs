namespace ModdingCleanup.modules.common.network;

/// <summary>
///     Which config file a config packet is about. An empty target means "server" (the original behavior), so the
///     field can be left out by simple callers.
/// </summary>
public static class ConfigTargets {
    public const string Server = "server";
    public const string Rules = "rules";

    /// <summary>Apply only: reload both files.</summary>
    public const string All = "all";

    /// <summary>Returns the canonical target, or null when the text is not a known target.</summary>
    public static string? Normalize(string? target) {
        if (string.IsNullOrEmpty(target)) return Server;

        return target switch {
            Server => Server,
            Rules => Rules,
            All => All,
            _ => null
        };
    }
}
