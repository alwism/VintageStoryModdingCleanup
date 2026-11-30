using System.Collections.Generic;
using ModdingCleanup.modules.common;
using Newtonsoft.Json;

namespace ModdingCleanup.Config;

/// <summary>
///     One-time move of autofire rules from the old place (Autofire.Rules in the server config, version 5 and older)
///     into the rules file. Runs after the server config and the rules file are loaded; it only acts when the server
///     config still carries legacy rules AND the rules file holds none, so it can never overwrite rules.
/// </summary>
public static class RulesMigration {
    /// <summary>Returns null when there was nothing to migrate, otherwise the outcome.</summary>
    public static ConfigResult? Run(ServerConfig server, ConfigFileManager<RulesConfig> rules, ModLog log) {
        List<AutofireRule> legacy = server.Autofire.LegacyRules;
        // A rules file that exists but is unusable is never overwritten.
        if (legacy.Count == 0 || rules.Current.Rules.Count > 0 || rules.UsingFallbackDefaults) return null;

        var moved = new RulesConfig {
            Rules = new List<AutofireRule>(legacy)
        };
        ConfigResult saved = rules.Save(moved);
        if (!saved.Success) {
            // The server config file was already rewritten without the rules; keep a copy where the admin can find it.
            log.Error(
                $"Could not move {legacy.Count} autofire rule(s) into '{rules.FileName}': {saved.Message} Create the rules by hand from this copy:");
            foreach (string error in saved.Errors) log.Error("  " + error);
            log.Error(JsonConvert.SerializeObject(moved, Formatting.Indented));
            return saved;
        }

        ConfigResult applied = rules.Reload();
        if (!applied.Success) {
            log.Error($"Moved the rules into '{rules.FileName}' but could not apply them: {applied.Message}");
            return applied;
        }

        log.Info($"Migrated {legacy.Count} autofire rule(s) from the server config into '{rules.FileName}'.");
        return ConfigResult.Ok($"Moved {legacy.Count} rule(s) into {rules.FileName}.");
    }
}
