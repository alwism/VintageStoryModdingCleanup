using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.controllers;

namespace ModdingCleanup.modules.server.views;

public static class AutofireStatusView {
    public static string Render(AutofireStatus s) =>
        Msg.T("autofire-status",
            s.State,
            s.ColumnsDone, s.ColumnsTotal,
            s.BatchesDone,
            s.BlocksRemoved, s.BlocksReplaced, s.ItemsRemoved, s.ItemsReplaced,
            s.Skipped, s.Stale, s.Errors,
            s.BackingOff ? Msg.T("autofire-backing-off") : "");
}
