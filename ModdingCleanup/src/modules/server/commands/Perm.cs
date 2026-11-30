using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.commands;

public static class Perm {
    public static TextCommandResult Execute(TextCommandCallingArgs args) {
        if (args.Caller.Player is not IServerPlayer player)
            return TextCommandResult.Success(Msg.T("perm-console"));

        bool admin = AccessPolicy.IsAdmin(player);
        bool privilege = player.HasPrivilege(ModConstants.PrivilegeCode);
        bool authorized = AccessPolicy.IsAuthorized(player);
        return TextCommandResult.Success(
            Msg.T("perm-state", player.PlayerName, Helpers.YesNo(admin), ModConstants.PrivilegeCode,
                Helpers.YesNo(privilege), Helpers.YesNo(authorized)));
    }
}
