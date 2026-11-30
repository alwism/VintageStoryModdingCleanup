using System.Collections.Generic;

namespace ModdingCleanup.Config;

/// <summary>
///     The autofire rules, kept in their own file "ModConfig/moddingcleanup-rules.json" so they can be saved, applied and
///     (later) permitted separately from the server settings.
///     Never give the list a non-empty default: Newtonsoft appends deserialized items to a pre-filled list.
/// </summary>
public sealed class RulesConfig : IVersionedConfig {
    public const int CurrentVersion = 1;

    /// <summary>EXACT-CODE rules override MOD-ID rules. Anything without a matching rule is left alone.</summary>
    public List<AutofireRule> Rules {
        get;
        set;
    } = new();

    public int ConfigVersion {
        get;
        set;
    } = CurrentVersion;
}
