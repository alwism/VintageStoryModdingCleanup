using System;
using System.Collections.Generic;
using ModdingCleanup.Config;

namespace ModdingCleanup.modules.server.rules;

/// <summary>
///     Immutable, indexed copy of the enabled autofire rules. Lookup order: EXACT-CODE rule first, then MOD-ID rule,
///     otherwise no decision (the entry is left alone). If two enabled rules have the same key the first one wins
///     (the validator rejects such duplicates, so this only matters for hand-edited files while the server runs).
/// </summary>
public sealed class RuleSet {
    public static readonly RuleSet Empty = new(Array.Empty<AutofireRule>());

    private readonly Dictionary<(RuleTarget, string), AutofireRule> _exact = new();
    private readonly Dictionary<(RuleTarget, string), AutofireRule> _mod = new();

    public RuleSet(IEnumerable<AutofireRule> rules) {
        var all = new List<AutofireRule>();
        foreach (AutofireRule rule in rules) {
            if (!rule.Enabled) continue;

            all.Add(rule);
            (RuleTarget Target, string Value) key = (rule.Target, rule.Value);
            Dictionary<(RuleTarget, string), AutofireRule> map = rule.Match == RuleMatch.ExactCode ? _exact : _mod;
            map.TryAdd(key, rule);
        }

        Rules = all;
    }

    /// <summary>Enabled rules in file order.</summary>
    public IReadOnlyList<AutofireRule> Rules {
        get;
    }

    public bool IsEmpty => _exact.Count == 0 && _mod.Count == 0;

    public RuleDecision? Decide(RuleTarget target, string code, string modId) {
        if (_exact.TryGetValue((target, code), out AutofireRule? rule) ||
            _mod.TryGetValue((target, modId), out rule))
            return new RuleDecision(rule.Action, rule.Action == RuleAction.Replace ? rule.ReplaceWith : "", rule);

        return null;
    }
}
