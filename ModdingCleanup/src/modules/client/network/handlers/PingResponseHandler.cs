using System;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class PingResponseHandler {
    public static void Handle(ClientContext ctx, PingResponse response) {
        long rtt = Environment.TickCount64 - response.ClientTimeMs;
        ctx.ServerAuthorized = response.Authorized;
        ctx.ServerIsAdmin = response.IsAdmin;
        ctx.Say(Msg.T("client-ping-result", rtt, response.ProtocolVersion, YesNo(response.Authorized),
            YesNo(response.IsAdmin)));
        ProtocolCheck.Warn(ctx, response.ProtocolVersion);
    }

    internal static string YesNo(bool v) => v ? "yes" : "no";
}

public static class ProtocolCheck {
    public static void Warn(ClientContext ctx, int serverProtocol) {
        if (serverProtocol != ModConstants.ProtocolVersion)
            ctx.Say(Msg.T("client-protocol-mismatch", ModConstants.ProtocolVersion, serverProtocol));
    }
}
