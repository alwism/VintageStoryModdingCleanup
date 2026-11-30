using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

public static class ConfigApplyHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, ConfigApplyRequest request) {
        string? target = ConfigTargets.Normalize(request.Target);
        if (target == null) {
            ConfigResults.Send(ctx, from, ConfigTargets.Server, "apply", ConfigResult.Fail("Unknown config target."));
            return;
        }

        Guard.Result gate = Guard.Check(ctx, from, p => AccessPolicy.CanEdit(target, p), true, "config apply");
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ConfigResults.Send(ctx, from, target, "apply", ConfigResult.Fail(Guard.DeniedText(true)));
            return;
        }

        ConfigResult result = ConfigReloader.Reload(ctx, target, from.PlayerName);
        ConfigResults.Send(ctx, from, target, "apply", result);
    }
}

/// <summary>Shared by the save and apply handlers.</summary>
public static class ConfigResults {
    public static void Send(ServerContext ctx, IServerPlayer to, string target, string operation,
        ConfigResult result) {
        var response = new ConfigResultResponse {
            Target = target,
            Operation = operation,
            Ok = result.Success,
            Message = result.Message,
            Revision = target == ConfigTargets.Rules ? ctx.RulesConfig.Revision : ctx.Config.Revision
        };
        response.Errors.AddRange(result.Errors);
        ctx.Channel.SendPacket(response, to);
    }
}
