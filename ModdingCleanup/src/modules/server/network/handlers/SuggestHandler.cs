using System;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>Autocomplete for the cache / history filter field (scope 0 = cache, 1 = history). Read only.</summary>
public static class SuggestHandler {
    private const int MaxItems = 8;
    private const int MaxTextLength = 64;
    private const int MinIntervalMs = 120;

    public static void Handle(ServerContext ctx, IServerPlayer from, SuggestRequest request) {
        Guard.Result gate = Guard.Check(ctx, from, false, "suggest", MinIntervalMs);
        if (gate != Guard.Result.Ok) return;

        string text = (request.Text ?? "").Trim();
        if (text.Length > MaxTextLength) text = text.Substring(0, MaxTextLength);

        var response = new SuggestResponse {
            Scope = request.Scope,
            Text = text
        };
        try {
            if (request.Scope == 0 && ctx.Cache.Available) response.Items.AddRange(ctx.Cache.Suggest(text, MaxItems));
            else if (request.Scope == 1 && ctx.History.Available)
                response.Items.AddRange(ctx.History.Suggest(text, MaxItems));
        } catch (Exception ex) {
            ctx.Log.Warn("Suggest failed: " + ex.Message);
        }

        ctx.Channel.SendPacket(response, from);
    }
}
