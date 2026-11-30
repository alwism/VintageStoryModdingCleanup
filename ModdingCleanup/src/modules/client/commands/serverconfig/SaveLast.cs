using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.serverconfig;

public static class SaveLast {
    public static TextCommandResult Execute(TextCommandCallingArgs args, IClientNetworkChannel channel,
        string? lastServerConfigJson) {
        if (!channel.Connected) return TextCommandResult.Error(Msg.T("client-not-connected"));
        if (string.IsNullOrEmpty(lastServerConfigJson)) return TextCommandResult.Error(Msg.T("client-nothing-to-save"));

        channel.SendPacket(new ConfigSaveRequest {
            Json = lastServerConfigJson
        });
        return TextCommandResult.Success(Msg.T("client-request-sent"));
    }
}
