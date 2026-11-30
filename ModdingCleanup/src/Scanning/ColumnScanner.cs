using System;
using System.Collections.Generic;
using ModdingCleanup.modules.server.db.models;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.Scanning;

/// <summary>
///     Pure scanning logic for ONE chunk column (all chunks with the same chunk X/Z, Y = 0..N-1).
///     Works on loaded chunks and on peeked chunks alike. Never modifies anything.
///     Stage 2 finds: (a) missing blocks, (b) container slots holding missing items.
///     Leftover entities are intentionally NOT scanned (user decision, see docs/STAGE2_RESEARCH.md).
/// </summary>
public static class ColumnScanner {
    private const int ChunkSize = 32;
    private const int ChunkVolume = ChunkSize * ChunkSize * ChunkSize;

    public static ColumnScanResult Scan(
        int cx, int cz,
        Dictionary<Vec2i, IServerChunk[]> chunks,
        MissingDetector detector,
        IWorldAccessor world) {
        var result = new ColumnScanResult();
        var ids = new List<int>(64);

        foreach (KeyValuePair<Vec2i, IServerChunk[]> pair in chunks) {
            Vec2i coord = pair.Key;
            IServerChunk[]? chunkArray = pair.Value;
            if (chunkArray == null) continue;

            for (int cy = 0; cy < chunkArray.Length; cy++) {
                IWorldChunk? chunk = chunkArray[cy];
                if (chunk == null || chunk.Disposed) continue;

                ScanBlocks(coord.X, cy, coord.Y, chunk, detector, ids, result);
                ScanContainers(chunk, detector, world, result);
            }
        }

        return result;
    }

    private static void ScanBlocks(
        int cx, int cy, int cz, IWorldChunk chunk, MissingDetector detector, List<int> ids, ColumnScanResult result) {
        // Block data may be compressed. The read-only variant must not be used for writing.
        chunk.Unpack_ReadOnly();

        IChunkBlocks data = chunk.Data;
        if (data == null) return;

        // Fast pre-check on the chunk palette: most chunks contain no missing id at all.
        ids.Clear();
        data.FuzzyListBlockIds(ids);

        bool anyMissing = false;
        foreach (int id in ids) {
            if (detector.IsBlockIdMissing(id)) {
                anyMissing = true;
                break;
            }
        }

        if (!anyMissing) return;

        int length = Math.Min(data.Length, ChunkVolume);
        for (int index = 0; index < length; index++) {
            int blockId = data[index];
            if (!detector.IsBlockIdMissing(blockId)) continue;

            (string code, string modId) = detector.DescribeBlock(blockId);

            // index = (y * 32 + z) * 32 + x
            int lx = index & 31;
            int lz = index >> 5 & 31;
            int ly = index >> 10;

            result.Blocks.Add(new MissingBlockRow(
                cx * ChunkSize + lx,
                cy * ChunkSize + ly,
                cz * ChunkSize + lz,
                code, modId));
        }
    }

    private static void ScanContainers(
        IWorldChunk chunk, MissingDetector detector, IWorldAccessor world, ColumnScanResult result) {
        Dictionary<BlockPos, BlockEntity>? blockEntities = chunk.BlockEntities;
        if (blockEntities == null || blockEntities.Count == 0) return;

        foreach (KeyValuePair<BlockPos, BlockEntity> pair in blockEntities) {
            if (pair.Value is not IBlockEntityContainer container) continue;

            IInventory? inventory = container.Inventory;
            if (inventory == null) continue;

            BlockPos pos = pair.Key;
            string containerType = pair.Value.GetType().Name;
            int slotCount = inventory.Count;

            for (int slotIndex = 0; slotIndex < slotCount; slotIndex++) {
                ItemStack? stack = inventory[slotIndex]?.Itemstack;
                if (stack == null) continue;

                if (!detector.IsStackMissing(stack, world, out string code, out string modId)) continue;

                result.Items.Add(new ContainerItemRow(
                    pos.X, pos.Y, pos.Z,
                    containerType,
                    slotIndex,
                    code,
                    stack.Class == EnumItemClass.Block ? 0 : 1,
                    modId,
                    stack.StackSize));
            }
        }
    }
}
