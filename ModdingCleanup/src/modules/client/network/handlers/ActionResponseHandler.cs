using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class ActionResponseHandler {
    public static void Handle(ClientContext ctx, ActionResponse response) {
        ctx.Say(response.Message);
        ctx.Dialogs.Hub.Overview.Refresh();
    }
}
