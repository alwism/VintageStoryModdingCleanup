using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModdingCleanup.Scanning;

/// <summary>
///     "/mcl probe": read-only diagnostic. Shows how the engine represents the block you look at and the
///     item in your hand (code, domain, IsMissing) and what the mod's detector decides about them.
///     It exists to verify, in game, the assumptions listed in docs/STAGE2_RESEARCH.md. It changes nothing.
///     Output is deliberately plain English diagnostics and is not translated.
/// </summary>
public static class Probe {
    private const int MaxSlotsShown = 16;

    public static string Describe(IServerPlayer player, MissingDetector detector, ICoreServerAPI sapi) {
        var sb = new StringBuilder();

        sb.AppendLine(
            $"Registry: {detector.LoadedModCount} loaded mods, {detector.MissingBlockIdCount} missing block ids, {detector.MissingItemIdCount} missing item ids.");
        AppendSample(sb, "Missing blocks", detector.MissingBlockCodes);
        AppendSample(sb, "Missing items", detector.MissingItemCodes);

        // ---- targeted block
        BlockSelection? selection = player.CurrentBlockSelection;
        if (selection?.Position == null) {
            sb.AppendLine("Block: none targeted (look at a block).");
        } else {
            BlockPos pos = selection.Position;
            IBlockAccessor accessor = sapi.World.BlockAccessor;
            Block block = accessor.GetBlock(pos);

            string code = block.Code?.ToString() ?? "(no code)";
            string domain = block.Code?.Domain ?? "(none)";
            sb.AppendLine(
                $"Block at {pos.X},{pos.Y},{pos.Z}: id={block.Id}, code={code}, domain={domain} (loaded mod: {YesNo(detector.IsModLoaded(domain))}), IsMissing={block.IsMissing}, detector says missing={detector.IsBlockIdMissing(block.Id)}");

            BlockEntity? entity = accessor.GetBlockEntity(pos);
            if (entity == null) {
                sb.AppendLine("Block entity: none.");
            } else if (entity is IBlockEntityContainer container && container.Inventory != null) {
                IInventory inventory = container.Inventory;
                sb.AppendLine($"Block entity: {entity.GetType().Name}, container with {inventory.Count} slots.");

                int shown = 0;
                for (int i = 0; i < inventory.Count && shown < MaxSlotsShown; i++) {
                    ItemStack? stack = inventory[i]?.Itemstack;
                    if (stack == null) continue;

                    shown++;
                    bool missing =
                        detector.IsStackMissing(stack, sapi.World, out string stackCode, out string stackMod);
                    sb.AppendLine(
                        $"  slot {i}: {stackCode} x{stack.StackSize} (mod {stackMod}), class={stack.Class}, collectible resolved={YesNo(stack.Collectible != null)}, detector says missing={missing}");
                }

                if (shown == 0) sb.AppendLine("  all slots empty.");
            } else {
                sb.AppendLine($"Block entity: {entity.GetType().Name} (not a container).");
            }
        }

        // ---- held item
        ItemStack? held = player.InventoryManager?.ActiveHotbarSlot?.Itemstack;
        if (held == null) {
            sb.Append("Held item: none.");
        } else {
            bool missing = detector.IsStackMissing(held, sapi.World, out string heldCode, out string heldMod);
            sb.Append(
                $"Held item: {heldCode} (mod {heldMod}), class={held.Class}, id={held.Id}, collectible resolved={YesNo(held.Collectible != null)}, IsMissing={held.Collectible?.IsMissing}, detector says missing={missing}");
        }

        return sb.ToString();
    }

    private static void AppendSample(StringBuilder sb, string title, IReadOnlyList<string> codes) {
        if (codes.Count == 0) return;

        int take = Math.Min(5, codes.Count);
        sb.AppendLine($"{title} (first {take}): {string.Join(", ", codes.Take(take))}");
    }

    private static string YesNo(bool value) => value ? "yes" : "no";
}
