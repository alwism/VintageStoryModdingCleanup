using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModdingCleanup.Common.Commands;

public static class Helpers {
    public static string YesNo(bool value) => value ? "yes" : "no";

    public static TextCommandResult Denied(bool adminOnly) =>
        TextCommandResult.Error(adminOnly
            ? Msg.T("admin-only")
            : Msg.T("no-permission", ModConstants.PrivilegeCode));

    /// <summary>
    ///     Prüft, ob der Aufrufer die nötigen Rechte besitzt. Konsolen-Aufrufe werden automatisch erlaubt.
    /// </summary>
    public static bool CallerAllowed(TextCommandCallingArgs args, bool adminOnly) {
        if (args.Caller.Player is IServerPlayer player) {
            return adminOnly ? AccessPolicy.IsAdmin(player) : AccessPolicy.IsAuthorized(player);
        }

        return args.Caller.Type == EnumCallerType.Console;
    }

    /// <summary>Like <see cref="CallerAllowed" /> for changing a config file; see AccessPolicy.CanEdit.</summary>
    public static bool CallerCanEdit(TextCommandCallingArgs args, string target) {
        if (args.Caller.Player is IServerPlayer player) return AccessPolicy.CanEdit(target, player);

        return args.Caller.Type == EnumCallerType.Console;
    }

    public static string CallerName(TextCommandCallingArgs args) => args.Caller.Player?.PlayerName ?? "console";
}
