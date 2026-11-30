using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class StatusResponseHandler {
    public static void Handle(ClientContext ctx, StatusResponse response) {
        ProtocolCheck.Warn(ctx, response.ProtocolVersion);
        ctx.ServerAuthorized = response.Authorized;
        ctx.ServerIsAdmin = response.IsAdmin;

        if (!response.Authorized) {
            ctx.Say(Msg.T("client-status-denied", ModConstants.PrivilegeCode));
            return;
        }

        ctx.Say(Msg.T("client-status-ok", response.ModVersion, response.ProtocolVersion, response.ConfigRevision,
            PingResponseHandler.YesNo(response.ConfigUsingFallbackDefaults),
            PingResponseHandler.YesNo(response.IsAdmin)));
    }
}
