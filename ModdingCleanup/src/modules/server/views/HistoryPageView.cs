using System.Collections.Generic;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.controllers;
using ModdingCleanup.modules.server.db.models;

namespace ModdingCleanup.modules.server.views;

/// <summary>History rows as packets for the history dialog.</summary>
public static class HistoryPageView {
    public static HistoryPageResponse Error(string message) => new() {
        Ok = false,
        Message = message
    };

    /// <summary>
    ///     The rows exactly as the query returned them (time order = newest first). A row is a "system" row only when
    ///     its actor is the autofire; rows written before the actor id was recorded (empty id) but with a player name
    ///     are player rows with an unknown id.
    /// </summary>
    public static HistoryPageResponse Page(int page, int pageSize, long total, List<HistoryEntry> rows,
        System.Func<string, string> currentName) {
        var response = new HistoryPageResponse {
            Ok = true,
            Page = page,
            PageSize = pageSize,
            Total = total
        };
        foreach (HistoryEntry e in rows) {
            response.Rows.Add(new HistoryRowDto {
                Id = e.Id,
                TsUtc = e.TsUtc,
                Actor = e.Actor,
                ActorUid = e.ActorUid,
                ActorCurrentName = currentName(e.ActorUid),
                IsSystem = e.ActorUid.Length == 0 &&
                           string.Equals(e.Actor, HistoryController.ActorAutofire, System.StringComparison.OrdinalIgnoreCase),
                Action = e.Action,
                HasPosition = e.X != null && e.Y != null && e.Z != null,
                X = e.X ?? 0,
                Y = e.Y ?? 0,
                Z = e.Z ?? 0,
                Slot = e.SlotIndex ?? -1,
                Was = HistoryController.Describe(e.OldValue),
                Now = HistoryController.Describe(e.NewValue),
                Rule = e.Rule
            });
        }

        return response;
    }
}
