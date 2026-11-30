using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.controllers;

/// <summary>
///     Admin container view logic. Works directly on the server-side inventory data:
///     * reading: slot contents are read from the block entity's inventory;
///     * editing: slot.Itemstack is assigned directly and BlockEntity.MarkDirty(true) persists/syncs it.
///     slot.MarkDirty() / TryPutInto / TakeOut are NOT used because those fire the inventory's slot-modified
///     events that other mods can subscribe to. See docs/API_RISKS.md for what still remains observable.
///     Every edit is written to the history table and the container's cache entry is refreshed.
/// </summary>
public sealed class ContainerController {
    private readonly CacheController _cache;
    private readonly ConfigFileManager<ServerConfig> _config;
    private readonly HistoryController _history;
    private readonly ModLog _log;
    private readonly ICoreServerAPI _sapi;
    private readonly ScanService _scan;

    public ContainerController(
        ICoreServerAPI sapi, ModLog log, ConfigFileManager<ServerConfig> config, ScanService scan,
        CacheController cache, HistoryController history) {
        _sapi = sapi;
        _log = log;
        _config = config;
        _scan = scan;
        _cache = cache;
        _history = history;
    }

    /// <summary>
    ///     True when the position lies inside the area this player's client has been sent
    ///     (chunk distance to the player's chunk is at most CurrentChunkSentRadius).
    /// </summary>
    public bool IsInPlayerArea(IServerPlayer player, int x, int z) {
        int size = _sapi.WorldManager.ChunkSize;
        EntityPos? pos = player.Entity?.Pos;
        if (pos == null) return false;

        int radius = Math.Max(1, player.CurrentChunkSentRadius);
        int dx = Math.Abs(x / size - (int) pos.X / size);
        int dz = Math.Abs(z / size - (int) pos.Z / size);
        return dx <= radius && dz <= radius;
    }

    /// <summary>True when the cache holds a container with missing items at this exact position.</summary>
    public bool HasBrokenItems(int x, int y, int z) {
        int size = _sapi.WorldManager.ChunkSize;
        int cx = x / size, cz = z / size;
        var (_, containers) = _cache.EspRect(cx, cz, cx, cz, 100000);
        foreach (ContainerSummaryRow c in containers)
            if (c.X == x && c.Y == y && c.Z == z) return true;
        return false;
    }

    public bool InsideWorld(int x, int y, int z) =>
        x >= 0 && z >= 0 && y >= 0 &&
        x < _sapi.WorldManager.MapSizeX && y < _sapi.WorldManager.MapSizeY && z < _sapi.WorldManager.MapSizeZ;

    /// <summary>Finds the container at a position. Returns null (with a reason key) when there is none.</summary>
    public (BlockEntity? Entity, IInventory? Inventory, string Error) Find(int x, int y, int z) {
        if (!InsideWorld(x, y, z)) return (null, null, Msg.T("container-out-of-world"));
        if (_sapi.WorldManager.GetChunk(x / _sapi.WorldManager.ChunkSize, y / _sapi.WorldManager.ChunkSize,
                z / _sapi.WorldManager.ChunkSize) == null)
            return (null, null, Msg.T("container-chunk-not-loaded"));

        BlockEntity? entity = _sapi.World.BlockAccessor.GetBlockEntity(new BlockPos(x, y, z));
        IInventory? inventory = (entity as IBlockEntityContainer)?.Inventory;
        if (entity == null || inventory == null) return (null, null, Msg.T("container-none-here"));

        int max = _config.Current.SearchAndDestroy.ContainerMaxSlots;
        if (inventory.Count > max) return (null, null, Msg.T("container-too-many-slots", inventory.Count, max));

        return (entity, inventory, "");
    }

    public ContainerOpenResponse Open(int x, int y, int z) {
        (BlockEntity? entity, IInventory? inventory, string error) = Find(x, y, z);
        if (entity == null || inventory == null)
            return new ContainerOpenResponse {
                Ok = false,
                Message = error,
                X = x,
                Y = y,
                Z = z
            };

        var response = new ContainerOpenResponse {
            Ok = true,
            X = x,
            Y = y,
            Z = z,
            ContainerType = entity.GetType().Name
        };
        for (int i = 0; i < inventory.Count; i++) response.Slots.Add(DescribeSlot(inventory[i] ?? throw new InvalidOperationException(), i));

        RefreshCache(entity, inventory, x, y, z);
        return response;
    }

    public ContainerEditResponse Edit(IServerPlayer actor, ContainerEditRequest request) {
        int x = request.X, y = request.Y, z = request.Z;
        (BlockEntity? entity, IInventory? inventory, string error) = Find(x, y, z);
        if (entity == null || inventory == null) return Fail(request, error);
        if (request.SlotIndex < 0 || request.SlotIndex >= inventory.Count)
            return Fail(request, Msg.T("container-bad-slot"));

        ItemSlot slot = inventory[request.SlotIndex] ?? throw new InvalidOperationException();
        ItemStack? before = slot.Itemstack;
        MissingDetector? detector = _scan.Detector;
        string beforeCode = before == null ? "" : CodeOf(before);
        string beforeValue = HistoryController.StackValue(before, beforeCode);
        string action;
        ItemStack? after;

        switch (request.Operation) {
            case "remove":
                if (before == null) return Fail(request, Msg.T("container-slot-empty"));
                after = null;
                action = "remove_item";
                break;

            case "replace": {
                after = CreateStack(request.Code, request.Count > 0 ? request.Count : before?.StackSize ?? 1);
                if (after == null) return Fail(request, Msg.T("container-unknown-code", request.Code));
                if (after.StackSize > after.Collectible.MaxStackSize) after.StackSize = after.Collectible.MaxStackSize;
                action = "replace_item";
                break;
            }

            case "count": {
                if (before == null) return Fail(request, Msg.T("container-slot-empty"));
                if (request.Count < 1) return Fail(request, Msg.T("container-bad-count"));
                // A stack of a missing collectible has no usable MaxStackSize; allow up to 999 there.
                int limit = detector != null && detector.IsStackMissing(before, _sapi.World, out _, out _)
                    ? 999
                    : before.Collectible.MaxStackSize;
                after = before.Clone();
                after.StackSize = Math.Min(request.Count, limit);
                action = "count_item";
                break;
            }

            default:
                return Fail(request, Msg.T("container-bad-operation", request.Operation));
        }

        // Data-level write. No slot events, no player interaction flow.
        slot.Itemstack = after;
        entity.MarkDirty(true);

        _history.Record(new HistoryEntry {
            Actor = actor.PlayerName,
            ActorUid = actor.PlayerUID,
            Action = action,
            TargetKind = "item",
            X = x,
            Y = y,
            Z = z,
            SlotIndex = request.SlotIndex,
            OldValue = beforeValue,
            NewValue = HistoryController.StackValue(after, after == null ? "" : CodeOf(after)),
            Rule = "",
            Details = "container=" + entity.GetType().Name
        });

        RefreshCache(entity, inventory, x, y, z);
        _log.Info($"{actor.PlayerName} edited container {x},{y},{z} slot {request.SlotIndex}: {action}.");

        return new ContainerEditResponse {
            Ok = true,
            X = x,
            Y = y,
            Z = z,
            Slot = DescribeSlot(slot, request.SlotIndex)
        };
    }

    /// <summary>Replaces the cache entry of this container by what is really in it now.</summary>
    public void RefreshCache(BlockEntity entity, IInventory inventory, int x, int y, int z) {
        MissingDetector? detector = _scan.Detector;
        if (detector == null || !_cache.Available) return;

        var rows = new List<ContainerItemRow>();
        string type = entity.GetType().Name;
        for (int i = 0; i < inventory.Count; i++) {
            ItemStack? stack = inventory[i]?.Itemstack;
            if (stack == null) continue;
            if (!detector.IsStackMissing(stack, _sapi.World, out string code, out string modId)) continue;

            rows.Add(new ContainerItemRow(x, y, z, type, i, code, stack.Class == EnumItemClass.Block ? 0 : 1, modId,
                stack.StackSize));
        }

        _cache.UpsertContainer(x, y, z, _sapi.WorldManager.ChunkSize, rows);
    }

    public ContainerSlotDto DescribeSlot(ItemSlot slot, int index) {
        ItemStack? stack = slot.Itemstack;
        if (stack == null)
            return new ContainerSlotDto {
                Index = index,
                Empty = true
            };

        MissingDetector? detector = _scan.Detector;
        bool missing = false;
        string code = CodeOf(stack);
        string modId = "";
        if (detector != null &&
            detector.IsStackMissing(stack, _sapi.World, out string missingCode, out string missingMod)) {
            missing = true;
            code = missingCode;
            modId = missingMod;
        } else {
            int colon = code.IndexOf(':');
            modId = colon > 0 ? code.Substring(0, colon) : "game";
        }

        return new ContainerSlotDto {
            Index = index,
            Code = code,
            ItemClass = stack.Class == EnumItemClass.Block ? 0 : 1,
            StackSize = stack.StackSize,
            ModId = modId,
            Missing = missing,
            Empty = false
        };
    }

    private static string CodeOf(ItemStack stack) => stack.Collectible?.Code?.ToString() ?? "unknown";

    private ItemStack? CreateStack(string code, int size) {
        if (string.IsNullOrWhiteSpace(code)) return null;

        var location = new AssetLocation(code);
        Item? item = _sapi.World.GetItem(location);
        if (item != null && item.Id != 0 && !item.IsMissing) return new ItemStack(item, Math.Max(1, size));

        Block? block = _sapi.World.GetBlock(location);
        return block != null && block.Id != 0 && !block.IsMissing ? new ItemStack(block, Math.Max(1, size)) : null;
    }

    private static ContainerEditResponse Fail(ContainerEditRequest r, string message) =>
        new() {
            Ok = false,
            Message = message,
            X = r.X,
            Y = r.Y,
            Z = r.Z
        };
}
