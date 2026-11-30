using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace ModdingCleanup.Config;

public enum RuleTarget {
    /// <summary>A block placed in the world (cache table missing_block).</summary>
    Block,

    /// <summary>An item or block stack inside a container (cache table container_item).</summary>
    Item
}

public enum RuleMatch {
    /// <summary>Matches every code of one mod id (domain), e.g. "stairs".</summary>
    ModId,

    /// <summary>Matches exactly one code, e.g. "stairs:woodstair-elm-steep-empty-north". Overrides ModId rules.</summary>
    ExactCode
}

public enum RuleAction {
    Skip,
    Remove,
    Replace
}

/// <summary>
///     One autofire rule. Entities are not part of the mod, so there are only block and item rules.
///     Valid combinations: Skip, Remove and Replace for both targets. Replace needs ReplaceWith.
/// </summary>
public sealed class AutofireRule {
    public bool Enabled {
        get;
        set;
    } = true;

    [JsonConverter(typeof(StringEnumConverter))]
    public RuleTarget Target {
        get;
        set;
    } = RuleTarget.Block;

    [JsonConverter(typeof(StringEnumConverter))]
    public RuleMatch Match {
        get;
        set;
    } = RuleMatch.ModId;

    /// <summary>A mod id (Match = ModId) or a full code "domain:path" (Match = ExactCode).</summary>
    public string Value {
        get;
        set;
    } = "";

    [JsonConverter(typeof(StringEnumConverter))]
    public RuleAction Action {
        get;
        set;
    } = RuleAction.Skip;

    /// <summary>Code of the replacement block or item ("domain:path"). Only used when Action is Replace.</summary>
    public string ReplaceWith {
        get;
        set;
    } = "";

    public string Comment {
        get;
        set;
    } = "";

    /// <summary>Short stable text used in the history table, logs and dry run.</summary>
    public string Describe() {
        // No '<' or '>' here: the Vintage Story chat treats them as markup and breaks the whole chat line.
        string text = $"{Target}/{Match}:{Value} [{Action}";
        return Action == RuleAction.Replace ? text + " with " + ReplaceWith + "]" : text + "]";
    }
}
