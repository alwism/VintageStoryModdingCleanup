using System.Text;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class ConfigResultResponseHandler {
    public static void Handle(ClientContext ctx, ConfigResultResponse response) {
        string target = ConfigTargets.Normalize(response.Target) ?? ConfigTargets.Server;
        var sb = new StringBuilder();
        sb.Append(Msg.T(response.Ok ? "client-config-op-ok" : "client-config-op-failed",
            Msg.T("config-target-" + target), response.Operation, response.Message, response.Revision));
        foreach (string error in response.Errors) sb.Append("\n  ").Append(error);
        ctx.Say(sb.ToString());
        ctx.Dialogs.Hub.Config.OnResult(response);
    }
}
