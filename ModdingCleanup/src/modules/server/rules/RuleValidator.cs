using System.Collections.Generic;
using ModdingCleanup.Config;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.rules;

/// <summary>
///     Registry-level rule validation. Text-level validation (format, duplicates, Replace needs ReplaceWith,
///     no entity replace because entities are not part of the mod) is in ConfigValidator and runs on load and apply.
///     This class additionally checks that replacement codes exist in the running game.
/// </summary>
public static class RuleValidator {
    /// <summary>Returns the rules that are usable plus a list of problems for the ones that are not.</summary>
    public static (List<AutofireRule> Usable, List<string> Problems) CheckAgainstRegistry(
        IEnumerable<AutofireRule> rules, IWorldAccessor world) {
        var usable = new List<AutofireRule>();
        var problems = new List<string>();

        foreach (AutofireRule rule in rules) {
            if (!rule.Enabled) continue;

            if (rule.Action == RuleAction.Replace && !ReplacementExists(rule, world)) {
                problems.Add($"Rule '{rule.Describe()}' is ignored: replacement '{rule.ReplaceWith}' does not exist.");
                continue;
            }

            usable.Add(rule);
        }

        return (usable, problems);
    }

    public static bool ReplacementExists(AutofireRule rule, IWorldAccessor world) {
        if (string.IsNullOrWhiteSpace(rule.ReplaceWith)) return false;

        var location = new AssetLocation(rule.ReplaceWith);
        if (rule.Target == RuleTarget.Block) {
            Block? block = world.GetBlock(location);
            return block != null && block.Id != 0 && !block.IsMissing;
        }

        // Item rules may replace with an item or a block (stack inside a container).
        Item? item = world.GetItem(location);
        if (item != null && item.Id != 0 && !item.IsMissing) return true;

        Block? asBlock = world.GetBlock(location);
        return asBlock != null && asBlock.Id != 0 && !asBlock.IsMissing;
    }
}
