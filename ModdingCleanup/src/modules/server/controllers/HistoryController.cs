using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Data.Sqlite;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.db.repositories;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.controllers;

/// <summary>
///     Writes and reads the history table and runs the retention purge.
///     Every change this mod makes to the save is recorded here (autofire and admin container edits).
///     Old and new values are JSON with the full stack bytes (base64) so a future undo can restore them.
/// </summary>
public sealed class HistoryController {
    public const string ActorAutofire = "autofire";
    private readonly Func<HistoryDatabase?> _db;
    private readonly ModLog _log;

    private readonly ICoreServerAPI _sapi;
    private readonly Func<HistorySettings> _settings;
    private long _listenerId;
    private List<string>? _labels;
    private DateTime _labelsAtUtc = DateTime.MinValue;

    private DateTime _nextPurgeUtc = DateTime.MinValue;

    public HistoryController(ICoreServerAPI sapi, ModLog log, Func<HistoryDatabase?> db,
        Func<HistorySettings> settings) {
        _sapi = sapi;
        _log = log;
        _db = db;
        _settings = settings;
    }

    public bool Available => _db() != null;

    public void StartPurgeTimer() {
        // Purge once shortly after start, then at the configured interval (re-read every run).
        _sapi.Event.RegisterCallback(_ => PurgeNow(), 30000);
        _listenerId = _sapi.Event.RegisterGameTickListener(_ => OnTick(), 60000);
    }

    public void Stop() {
        if (_listenerId != 0) _sapi.Event.UnregisterGameTickListener(_listenerId);
        _listenerId = 0;
    }

    private void OnTick() {
        if (DateTime.UtcNow < _nextPurgeUtc) return;

        _nextPurgeUtc = DateTime.UtcNow.AddMinutes(Math.Max(1, _settings().PurgeIntervalMinutes));
        PurgeNow();
    }

    public void PurgeNow() {
        HistoryDatabase? db = _db();
        if (db == null) return;

        HistorySettings s = _settings();
        db.Enqueue(new HistoryPurgeOp {
            RetentionDays = s.RetentionDays,
            RetentionMaxRows = s.RetentionMaxRows,
            NowUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        });
    }

    // ------------------------------------------------------------------ record

    public void Record(HistoryEntry entry) => Record(new[] {
        entry
    });

    public void Record(IReadOnlyList<HistoryEntry> entries) {
        HistoryDatabase? db = _db();
        if (db == null || entries.Count == 0) return;

        foreach (HistoryEntry e in entries) {
            if (e.TsUtc == 0)
                e.TsUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        db.Enqueue(new HistoryInsertOp(entries));
    }

    // ------------------------------------------------------------------ read

    public long Count() => Read(HistoryRepository.Count);

    public List<HistoryEntry> Query(int limit, string actor, string rule) =>
        Read(c => HistoryRepository.Query(c, Math.Clamp(limit, 1, 1000), actor, rule));

    public (List<HistoryEntry> Rows, long Total) Page(int offset, int limit, string filter, int sortColumn,
        bool descending) =>
        Read(c => HistoryRepository.Page(c, offset, limit, filter, sortColumn, descending));

    /// <summary>Filter suggestions (actors, actions, rules). The distinct list is cached for a short time.</summary>
    public List<string> Suggest(string text, int max) {
        if (_labels == null || DateTime.UtcNow - _labelsAtUtc > TimeSpan.FromSeconds(30)) {
            _labels = Read(c => HistoryRepository.DistinctLabels(c, 2000));
            _labelsAtUtc = DateTime.UtcNow;
        }

        return Suggestions.Match(_labels, text, max);
    }

    /// <summary>
    ///     The name a player has NOW (for the history hover text). Empty when the id is unknown (never joined this
    ///     world under that id or the player data was removed).
    /// </summary>
    public string CurrentName(string uid) {
        if (uid.Length == 0) return "";

        try {
            return _sapi.PlayerData.GetPlayerDataByUid(uid)?.LastKnownPlayername ?? "";
        } catch (Exception) {
            return "";
        }
    }

    public List<(string Action, long Count)> CountByAction() => Read(HistoryRepository.CountByAction);

    private T Read<T>(System.Func<SqliteConnection, T> query) {
        HistoryDatabase db = _db() ?? throw new InvalidOperationException("The history database is not open.");
        using SqliteConnection conn = db.OpenReadConnection();
        return query(conn);
    }

    // ------------------------------------------------------------------ value helpers

    /// <summary>
    ///     JSON for a block: code and numeric id. Blocks of missing mods only have the code. When the block had an
    ///     inventory, <paramref name="inventory" /> holds one entry per non-empty slot (see <see cref="SnapshotInventory" />).
    /// </summary>
    public static string BlockValue(string code, int blockId, JArray? inventory = null) =>
        JsonConvert.SerializeObject(new {
            kind = "block",
            code,
            id = blockId,
            inventory
        }, new JsonSerializerSettings {
            NullValueHandling = NullValueHandling.Ignore
        });

    /// <summary>Upper bound of stacks stored in one snapshot (keeps the history row small).</summary>
    private const int MaxSnapshotSlots = 256;

    /// <summary>
    ///     Reads the inventory of the block entity at a position (call BEFORE the block is changed). Returns null when
    ///     there is no readable inventory: no block entity (the engine creates none for classes of removed mods), or one
    ///     without <see cref="IBlockEntityContainer" />. Never throws.
    /// </summary>
    public static JArray? SnapshotInventory(BlockEntity? entity) {
        try {
            IInventory? inventory = (entity as IBlockEntityContainer)?.Inventory;
            if (inventory == null) return null;

            var array = new JArray();
            for (int i = 0; i < inventory.Count && i < MaxSnapshotSlots; i++) {
                ItemStack? stack = inventory[i]?.Itemstack;
                if (stack == null) continue;

                JObject entry = JObject.Parse(StackValue(stack, stack.Collectible?.Code?.ToString() ?? "?"));
                entry["slot"] = i;
                array.Add(entry);
            }

            return array.Count == 0 ? null : array;
        } catch (Exception) {
            return null;
        }
    }

    /// <summary>JSON for an item stack: code, class, size and the full serialized stack (base64) for a later restore.</summary>
    public static string StackValue(ItemStack? stack, string code) {
        if (stack == null)
            return JsonConvert.SerializeObject(new {
                kind = "stack",
                empty = true
            });

        string? bytes = null;
        try {
            bytes = Convert.ToBase64String(stack.ToBytes());
        } catch {
            // Not fatal: code, class and size are still stored.
        }

        return JsonConvert.SerializeObject(new {
            kind = "stack",
            code,
            @class = stack.Class == EnumItemClass.Block ? "block" : "item",
            size = stack.StackSize,
            data = bytes
        });
    }

    public string Format(HistoryEntry e) {
        var sb = new StringBuilder();
        sb.Append('#').Append(e.Id).Append(' ')
            .Append(DateTimeOffset.FromUnixTimeSeconds(e.TsUtc).UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss"))
            .Append(' ').Append(e.Actor).Append(' ').Append(e.Action);
        if (e.X != null) sb.Append(" @").Append(e.X).Append(',').Append(e.Y).Append(',').Append(e.Z);
        if (e.SlotIndex != null) sb.Append(" slot ").Append(e.SlotIndex);
        string was = Describe(e.OldValue), now = Describe(e.NewValue);
        // No angle brackets or arrows here: the chat treats them as markup.
        if (was.Length > 0 || now.Length > 0) sb.Append(" | was ").Append(was.Length > 0 ? was : "-").Append(" | now ")
            .Append(now.Length > 0 ? now : "-");
        if (!string.IsNullOrEmpty(e.Rule)) sb.Append(" [").Append(e.Rule).Append(']');
        return sb.ToString();
    }

    /// <summary>Short text of a stored old/new value: block code, or item code with count, or "empty".</summary>
    public static string Describe(string json) {
        if (string.IsNullOrEmpty(json)) return "";
        try {
            JObject o = JObject.Parse(json);
            string kind = (string?) o["kind"] ?? "";
            if (kind == "stack") {
                if ((bool?) o["empty"] == true) return "empty";
                return $"{(string?) o["code"]} x{(string?) o["size"]}";
            }

            if (kind != "block") return "";
            string code = (string?) o["code"] ?? "";
            int stacks = (o["inventory"] as JArray)?.Count ?? 0;
            return stacks > 0 ? $"{code} (+{stacks} stack(s) inside)" : code;
        } catch (Exception) {
            return "";
        }
    }
}
