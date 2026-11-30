using ModdingCleanup.modules.common;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network;

/// <summary>
///     The single entry check of every network handler, in this order:
///     1. per-second rate limit (cheap drop of spam), 2. permission, 3. optional minimum interval for this request kind.
///     Bounds and target validation follow in the handler itself. The client is never trusted.
/// </summary>
public static class Guard {
    public enum Result {
        Ok,
        RateLimited,
        Denied
    }

    public static Result Check(ServerContext ctx, IServerPlayer from, bool adminOnly, string kind,
        int minIntervalMs = 0) =>
        Check(ctx, from, adminOnly ? AccessPolicy.IsAdmin : AccessPolicy.IsAuthorized, adminOnly, kind, minIntervalMs);

    /// <summary>
    ///     Same checks with an explicit permission test (for requests that have their own permission, like the rules
    ///     file). <paramref name="adminLike" /> only selects the wording of the denial text.
    /// </summary>
    public static Result Check(ServerContext ctx, IServerPlayer from, System.Func<IServerPlayer, bool> isAllowed,
        bool adminLike, string kind, int minIntervalMs = 0) {
        if (!ctx.Limiter.TryAcquire(from.PlayerUID, ctx.Config.Current.Network.MaxRequestsPerSecondPerPlayer)) {
            if (ctx.Config.Current.Diagnostics.VerboseLogging)
                ctx.Log.Debug($"Rate limit hit by {from.PlayerName} ({kind}), packet dropped.");
            return Result.RateLimited;
        }

        if (!isAllowed(from)) {
            ctx.Log.Warn($"Denied '{kind}' for {from.PlayerName} ({(adminLike ? "not an admin" : "no permission")}).");
            return Result.Denied;
        }

        if (minIntervalMs > 0 && !ctx.Gate.TryPass(from.PlayerUID, kind, minIntervalMs)) return Result.RateLimited;

        return Result.Ok;
    }

    public static string DeniedText(bool adminOnly) =>
        adminOnly ? Msg.T("admin-only") : Msg.T("no-permission", ModConstants.PrivilegeCode);
}
