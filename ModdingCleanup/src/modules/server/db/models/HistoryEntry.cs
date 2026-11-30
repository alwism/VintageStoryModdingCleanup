namespace ModdingCleanup.modules.server.db.models;

/// <summary>
///     One change this mod made to the save. OldValue / NewValue are JSON text with everything needed to
///     restore the old state later (see FUTURE LIST: undo / restore).
/// </summary>
public sealed class HistoryEntry {
    public long Id {
        get;
        set;
    }
    public long TsUtc {
        get;
        set;
    }
    public string Actor {
        get;
        set;
    } = "";

    /// <summary>Permanent player id of the actor. Empty for system actions (autofire).</summary>
    public string ActorUid {
        get;
        set;
    } = "";

    /// <summary>remove_block, replace_block, remove_item, replace_item, count_item.</summary>
    public string Action {
        get;
        set;
    } = "";

    /// <summary>block | item</summary>
    public string TargetKind {
        get;
        set;
    } = "";

    public int? X {
        get;
        set;
    }
    public int? Y {
        get;
        set;
    }
    public int? Z {
        get;
        set;
    }
    public int? SlotIndex {
        get;
        set;
    }
    public string OldValue {
        get;
        set;
    } = "";
    public string NewValue {
        get;
        set;
    } = "";
    public string Rule {
        get;
        set;
    } = "";
    public string Details {
        get;
        set;
    } = "";
}
