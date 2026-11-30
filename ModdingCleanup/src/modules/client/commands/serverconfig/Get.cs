using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.serverconfig;

public static class Get {
    public static TextCommandResult Execute(TextCommandCallingArgs args, IClientNetworkChannel channel) {
        if (!channel.Connected) return TextCommandResult.Error(Msg.T("client-not-connected"));

        channel.SendPacket(new ConfigGetRequest());
        return TextCommandResult.Success(Msg.T("client-request-sent"));
    }
}
