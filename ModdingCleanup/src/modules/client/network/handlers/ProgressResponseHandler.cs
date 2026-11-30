using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client.network.handlers;

public static class ProgressResponseHandler {
    public static void Handle(ClientContext ctx, ProgressResponse response) {
        ProgressResponse? before = ctx.LastProgress;
        ctx.LastProgress = response;
        ctx.Dialogs.Hub.OnProgress(response);

        // The cache changed under an open cache table (autofire, scan): reload it so the page numbers stay true.
        if (before != null && response.Ok &&
            (before.CacheMissingBlocks != response.CacheMissingBlocks ||
             before.CacheBrokenSlots != response.CacheBrokenSlots))
            ctx.Dialogs.Hub.Cache.OnCacheChanged();
    }
}
