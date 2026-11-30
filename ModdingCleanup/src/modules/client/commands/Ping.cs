using System;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands;

public static class Ping {
    public static TextCommandResult Execute(TextCommandCallingArgs args, IClientNetworkChannel channel) {
        if (!channel.Connected) return TextCommandResult.Error(Msg.T("client-not-connected"));

        channel.SendPacket(new PingRequest {
            ClientTimeMs = Environment.TickCount64,
            ProtocolVersion = ModConstants.ProtocolVersion
        });
        return TextCommandResult.Success(Msg.T("client-ping-sent"));
    }
}
