namespace ModdingCleanup.modules.server.controllers;

public enum AutofireState {
    Idle,
    WaitingForScan,
    Planning,
    Running,
    Paused,
    Finished,
    Failed,
    WaitingForBackup
}

/// <summary>Plain snapshot of the autofire run for commands and the progress packet.</summary>
public sealed class AutofireStatus {
    public AutofireState State {
        get;
        init;
    }
    public string Message {
        get;
        init;
    } = "";
    public long ColumnsTotal {
        get;
        init;
    }
    public long ColumnsDone {
        get;
        init;
    }
    public long BatchesDone {
        get;
        init;
    }
    public long BlocksRemoved {
        get;
        init;
    }
    public long BlocksReplaced {
        get;
        init;
    }
    public long ItemsRemoved {
        get;
        init;
    }
    public long ItemsReplaced {
        get;
        init;
    }
    public long Skipped {
        get;
        init;
    }
    public long Stale {
        get;
        init;
    }
    public long Errors {
        get;
        init;
    }
    public int CurrentCx {
        get;
        init;
    }
    public int CurrentCz {
        get;
        init;
    }
    public double AvgBatchMs {
        get;
        init;
    }
    public bool BackingOff {
        get;
        init;
    }
}
