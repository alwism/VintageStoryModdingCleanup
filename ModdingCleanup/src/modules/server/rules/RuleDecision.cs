using ModdingCleanup.Config;

namespace ModdingCleanup.modules.server.rules;

/// <summary>Outcome of matching one cache entry against the rule set.</summary>
public sealed record RuleDecision(RuleAction Action, string ReplaceWith, AutofireRule Rule) {
    public string RuleText => Rule.Describe();
}
