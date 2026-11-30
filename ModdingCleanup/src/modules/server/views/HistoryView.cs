using System.Collections.Generic;
using System.Text;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.controllers;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.views;

public static class HistoryView {
    public static string Render(HistoryController history, List<HistoryEntry> entries, long total) {
        var sb = new StringBuilder();
        sb.AppendLine(Msg.T("history-header", entries.Count, total));
        // The query returns the newest rows first. Print them oldest to newest so the newest line is the last one in chat.
        for (int i = entries.Count - 1; i >= 0; i--) sb.AppendLine(history.Format(entries[i]));
        return sb.ToString().TrimEnd();
    }
}
