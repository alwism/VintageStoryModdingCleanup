using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;
using Newtonsoft.Json;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network.handlers;

/// <summary>
///     Validates and writes the server config FILE or the rules FILE. Changes go live only through
///     ConfigApplyHandler.
/// </summary>
public static class ConfigSaveHandler {
    public static void Handle(ServerContext ctx, IServerPlayer from, ConfigSaveRequest request) {
        string? target = ConfigTargets.Normalize(request.Target);
        if (target == null || target == ConfigTargets.All) {
            ConfigResults.Send(ctx, from, ConfigTargets.Server, "save", ConfigResult.Fail("Unknown config target."));
            return;
        }

        Guard.Result gate = Guard.Check(ctx, from, p => AccessPolicy.CanEdit(target, p), true, "config save");
        if (gate == Guard.Result.RateLimited) return;
        if (gate == Guard.Result.Denied) {
            ConfigResults.Send(ctx, from, target, "save", ConfigResult.Fail(Guard.DeniedText(true)));
            return;
        }

        string json = request.Json ?? "";
        if (json.Length == 0 || json.Length > PacketRegistry.MaxConfigJsonLength) {
            ConfigResults.Send(ctx, from, target, "save", ConfigResult.Fail("Config JSON is empty or too large."));
            return;
        }

        ConfigResult result;
        try {
            result = target == ConfigTargets.Rules ? SaveRules(ctx, json) : SaveServer(ctx, json);
        } catch (JsonException ex) {
            ConfigResults.Send(ctx, from, target, "save", ConfigResult.Fail("Invalid JSON: " + ex.Message));
            return;
        }

        ctx.Log.Info($"{(target == ConfigTargets.Rules ? "Rules" : "Config")} save by {from.PlayerName}: {(result.Success ? "ok" : "rejected")}.");
        if (!result.Success) {
            ctx.Log.Warn($"Save rejected: {result.Message}");
            foreach (string error in result.Errors) ctx.Log.Warn("  " + error);
        }

        ConfigResults.Send(ctx, from, target, "save", result);
    }

    // Unknown keys are an error, so a typo is reported instead of silently dropped.
    private static readonly JsonSerializerSettings Strict = new() {
        MissingMemberHandling = MissingMemberHandling.Error
    };

    private static ConfigResult SaveServer(ServerContext ctx, string json) {
        ServerConfig? parsed = JsonConvert.DeserializeObject<ServerConfig>(json, Strict);
        return parsed == null ? ConfigResult.Fail("Config JSON is empty.") : ctx.Config.Save(parsed);
    }

    private static ConfigResult SaveRules(ServerContext ctx, string json) {
        RulesConfig? parsed = JsonConvert.DeserializeObject<RulesConfig>(json, Strict);
        return parsed == null ? ConfigResult.Fail("Rules JSON is empty.") : ctx.RulesConfig.Save(parsed);
    }
}
