using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;
using Vintagestory.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     Resets the engine's AFK timer for a player who is working in this mod's windows.
///     The engine kicks on ConnectedClient.LastActivityTotalMs (KickClientsAfterAfkSeconds); it is only updated by
///     movement key changes, so a player who sits in a dialog would be kicked. Authorized players only, rate limited,
///     and switchable with Network.KeepAliveWhileUiOpen. Nothing else about the player is touched.
/// </summary>
public static class ActivityPingHandler {
    private const int MinIntervalMs = 10_000;

    public static void Handle(ServerContext ctx, IServerPlayer from, ActivityPingRequest request) {
        if (Guard.Check(ctx, from, false, "activity", MinIntervalMs) != Guard.Result.Ok) return;
        if (!ctx.Config.Current.Network.KeepAliveWhileUiOpen) return;

        try {
            if (ctx.Sapi.World is not ServerMain server) return;

            foreach (var pair in server.Clients) {
                ConnectedClient client = pair.Value;
                if (client.Player == null || client.Player.PlayerUID != from.PlayerUID) continue;

                client.LastActivityTotalMs = server.ElapsedMilliseconds;
                break;
            }
        } catch (System.Exception ex) {
            ctx.Log.Warn("AFK keep-alive failed (engine changed?): " + ex.Message);
        }
    }
}
