using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server;

/// <summary>
///     The single place that decides who may use the mod. Every command and every network handler
///     goes through here. Never decide permissions anywhere else and never trust the client.
///     * IsAuthorized : server admin OR holder of the "cleanup" privilege (client features, status).
///     * IsAdmin      : server admin only (privilege "controlserver"). Used for changing or reloading
///     the server config. See the open question in docs/PROGRESS.md.
/// </summary>
public static class AccessPolicy {
    public static bool IsAdmin(IServerPlayer player) => player.HasPrivilege(Privilege.controlserver);

    /// <summary>May read, save and apply the server settings. Admin only.</summary>
    public static bool CanEditServerConfig(IServerPlayer player) => IsAdmin(player);

    /// <summary>
    ///     May read, save and apply the autofire rules. Admin only for now; kept separate so it can get its own
    ///     privilege later without touching the callers.
    /// </summary>
    public static bool CanEditRules(IServerPlayer player) => IsAdmin(player);

    /// <summary>Permission for a config target (see ConfigTargets); "all" needs both.</summary>
    public static bool CanEdit(string target, IServerPlayer player) => target switch {
        ConfigTargets.Server => CanEditServerConfig(player),
        ConfigTargets.Rules => CanEditRules(player),
        ConfigTargets.All => CanEditServerConfig(player) && CanEditRules(player),
        _ => false
    };

    public static bool IsAuthorized(IServerPlayer player) =>
        IsAdmin(player) || player.HasPrivilege(ModConstants.PrivilegeCode);
}
