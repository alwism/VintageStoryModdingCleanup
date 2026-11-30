using ModdingCleanup.modules.client.gui;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class ConfigGetResponseHandler {
    public static void Handle(ClientContext ctx, ConfigGetResponse response) {
        string target = ConfigTargets.Normalize(response.Target) ?? ConfigTargets.Server;
        string label = Msg.T("config-target-" + target);

        if (!response.Ok) {
            ctx.Say(Msg.T("client-config-get-failed", label, response.Message));
            ctx.Dialogs.Hub.Config.OnConfig(response);
            return;
        }

        // The "save last fetched" command only handles the server settings.
        if (target == ConfigTargets.Server) ctx.LastServerConfigJson = response.Json;
        ctx.Log.Info($"{label} JSON (revision {response.Revision}):\n{response.Json}");
        ctx.Dialogs.Hub.Config.OnConfig(response);
        if (!ctx.Dialogs.Hub.IsShowing(HubTab.Config))
            ctx.Say(Msg.T("client-config-get-ok", label, response.Revision, response.Json.Length));
    }
}
