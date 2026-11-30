using ModdingCleanup.modules.common.network;
using Newtonsoft.Json;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

public static class ConfigGetHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, ConfigGetRequest request) {
        string? target = ConfigTargets.Normalize(request.Target);
        // "all" only exists for apply; reading always names one file.
        if (target == null || target == ConfigTargets.All) {
            ctx.Channel.SendPacket(new ConfigGetResponse {
                Ok = false,
                Target = ConfigTargets.Server,
                Message = "Unknown config target."
            }, from);
            return;
        }

        Guard.Result gate = Guard.Check(ctx, from, p => AccessPolicy.CanEdit(target, p), true, "config get");
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ctx.Channel.SendPacket(new ConfigGetResponse {
                Ok = false,
                Target = target,
                Message = Guard.DeniedText(true)
            }, from);
            return;
        }

        bool rules = target == ConfigTargets.Rules;
        ctx.Channel.SendPacket(new ConfigGetResponse {
            Ok = true,
            Target = target,
            Message = "OK",
            Revision = rules ? ctx.RulesConfig.Revision : ctx.Config.Revision,
            Json = rules
                ? JsonConvert.SerializeObject(ctx.RulesConfig.Current, Formatting.Indented)
                : JsonConvert.SerializeObject(ctx.Config.Current, Formatting.Indented)
        }, from);
    }
}
