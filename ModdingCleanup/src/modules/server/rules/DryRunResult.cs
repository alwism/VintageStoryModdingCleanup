using System.Collections.Generic;

namespace ModdingCleanup.modules.server.rules;

/// <summary>Result of a dry run. Nothing is changed in the save to produce it.</summary>
public sealed class DryRunResult {
    public long BlocksTotal {
        get;
        set;
    }
    public long ItemsTotal {
        get;
        set;
    }
    public long Unmatched {
        get;
        set;
    }
    public long Skipped {
        get;
        set;
    }
    public long ColumnsWithFindings {
        get;
        set;
    }
    public long EstimatedBatches {
        get;
        set;
    }
    public double EstimatedSeconds {
        get;
        set;
    }
    public bool EstimateIsMeasured {
        get;
        set;
    }

    /// <summary>Entries per rule text (Describe()).</summary>
    public Dictionary<string, long> PerRule {
        get;
    } = new();

    /// <summary>Entries per mod id.</summary>
    public Dictionary<string, long> PerMod {
        get;
    } = new();

    /// <summary>Entries per action (Remove / Replace / Skip).</summary>
    public Dictionary<string, long> PerAction {
        get;
    } = new();

    public long Actionable => PerAction.GetValueOrDefault("Remove") + PerAction.GetValueOrDefault("Replace");
}
