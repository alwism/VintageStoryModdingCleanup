using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.server;

/// <summary>
///     The three reload actions (server settings, rules, both). Used by the commands and the network handlers so both
///     behave the same. The caller has already checked the permission.
/// </summary>
public static class ConfigReloader {
    public static ConfigResult ReloadServer(ServerContext ctx, string who) {
        ConfigResult result = ctx.Config.Reload();
        ctx.Log.Info($"Server config reload by {who}: {(result.Success ? "ok" : "rejected")}.");
        if (!result.Success) return result;

        // A config from an older version may still carry the rules; move them over once.
        ConfigResult? migration = RulesMigration.Run(ctx.Config.Current, ctx.RulesConfig, ctx.Log);
        if (migration == null) return result;

        return migration.Success
            ? ConfigResult.Ok(result.Message + " " + migration.Message)
            : ConfigResult.Fail(result.Message + " The rules could not be moved: " + migration.Message,
                migration.Errors);
    }

    public static ConfigResult ReloadRules(ServerContext ctx, string who) {
        ConfigResult result = ctx.RulesConfig.Reload();
        ctx.Log.Info($"Rules reload by {who}: {(result.Success ? "ok" : "rejected")}.");
        if (!result.Success) return result;

        // Rules that are valid as text but unusable in this game (unknown replacement) are reported, not fatal.
        return ConfigResult.Ok($"{result.Message} {ctx.Rules.Rules.Rules.Count} rule(s) active.",
            ctx.Rules.LastProblems);
    }

    /// <summary>Master reload: both files, independently. One failing does not stop the other.</summary>
    public static ConfigResult ReloadAll(ServerContext ctx, string who) {
        ConfigResult server = ReloadServer(ctx, who);
        ConfigResult rules = ReloadRules(ctx, who);

        string message = $"Server config: {server.Message} Rules: {rules.Message}";
        var details = new List<string>();
        foreach (string e in server.Errors) details.Add("Server config: " + e);
        foreach (string e in rules.Errors) details.Add("Rules: " + e);

        return server.Success && rules.Success
            ? ConfigResult.Ok(message, details)
            : ConfigResult.Fail(message, details);
    }

    /// <summary>Reloads what <paramref name="target" /> names (a canonical ConfigTargets value).</summary>
    public static ConfigResult Reload(ServerContext ctx, string target, string who) => target switch {
        ConfigTargets.Rules => ReloadRules(ctx, who),
        ConfigTargets.All => ReloadAll(ctx, who),
        _ => ReloadServer(ctx, who)
    };
}
