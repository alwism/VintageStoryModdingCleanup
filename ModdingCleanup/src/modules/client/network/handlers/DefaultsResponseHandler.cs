using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class DefaultsResponseHandler {
    public static void Handle(ClientContext ctx, DefaultsResponse response) {
        if (response.Operation == "decide" && !string.IsNullOrEmpty(response.Message)) ctx.Say(response.Message);
        ctx.Dialogs.Hub.Config.OnDefaults(response);
    }
}
