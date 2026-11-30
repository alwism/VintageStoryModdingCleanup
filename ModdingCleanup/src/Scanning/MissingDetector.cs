using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModdingCleanup.Scanning;

/// <summary>
///     Decides what counts as "missing" and remembers the answer for every registered block id.
///     DEFINITION (see docs/STAGE2_RESEARCH.md)
///     * The engine's ID remapper registers a placeholder Block / Item for every id found in the save
///     that no loaded mod provides, and sets CollectibleObject.IsMissing = true on it (documented).
///     That flag is the authoritative signal.
///     * A block id that is not in the registry at all (or whose registry slot is null) is "unresolved"
///     and also counts as missing.
///     * The domain rule from the requirements ("domain not in the loaded mod list") is subsumed by
///     the two rules above: every non-missing registered object has, by definition, a loaded
///     provider. The loaded mod list is still built; it is used for the change fingerprint and for
///     /mcl probe. Comparing domains against mod ids alone would produce false positives, because a
///     mod may ship assets in a domain that differs from its mod id.
///     UNVERIFIED: what Code a placeholder carries (expected: the original "domain:path" from the save).
///     Use "/mcl probe" in game to confirm before trusting mod ids in the results.
/// </summary>
public sealed class MissingDetector {
    private readonly string?[] _blockCode;
    private readonly int _blockCount;
    private readonly bool[] _blockMissing;
    private readonly string?[] _blockMod;
    private readonly HashSet<string> _loadedModIds;

    private MissingDetector(
        bool[] blockMissing, string?[] blockCode, string?[] blockMod, int blockCount,
        HashSet<string> loadedModIds, List<string> missingBlockCodes, List<string> missingItemCodes) {
        _blockMissing = blockMissing;
        _blockCode = blockCode;
        _blockMod = blockMod;
        _blockCount = blockCount;
        _loadedModIds = loadedModIds;

        MissingBlockIdCount = missingBlockCodes.Count;
        MissingItemIdCount = missingItemCodes.Count;
        MissingBlockCodes = missingBlockCodes;
        MissingItemCodes = missingItemCodes;
        Fingerprint = ComputeFingerprint(loadedModIds, missingBlockCodes, missingItemCodes);
    }

    public int LoadedModCount => _loadedModIds.Count;
    public int MissingBlockIdCount {
        get;
    }
    public int MissingItemIdCount {
        get;
    }
    public IReadOnlyList<string> MissingBlockCodes {
        get;
    }
    public IReadOnlyList<string> MissingItemCodes {
        get;
    }
    public string Fingerprint {
        get;
    }

    public static MissingDetector Build(ICoreServerAPI api, ModLog log) {
        var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "game"
        };
        foreach (Mod mod in api.ModLoader.Mods) {
            string? id = mod.Info?.ModID;
            if (!string.IsNullOrEmpty(id)) loaded.Add(id);
        }

        IWorldAccessor world = api.World;
        IList<Block> blocks = world.Blocks;
        int count = blocks.Count;

        bool[] missing = new bool[count];
        string?[] codes = new string?[count];
        string?[] mods = new string?[count];
        var missingBlockCodes = new List<string>();

        for (int id = 0; id < count; id++) {
            Block? block = blocks[id];

            if (block == null) {
                // Registry hole: an id that nothing resolved.
                if (id != 0) {
                    missing[id] = true;
                    codes[id] = "unresolved-block:" + id;
                    mods[id] = "unknown";
                    missingBlockCodes.Add(codes[id]!);
                }
                continue;
            }

            string code = block.Code?.ToString() ?? "unnamed-block:" + id;
            string domain = block.Code?.Domain ?? "unknown";
            codes[id] = code;
            mods[id] = domain;

            if (block.IsMissing) {
                missing[id] = true;
                missingBlockCodes.Add(code);
            }
        }

        var missingItemCodes = new List<string>();
        IList<Item> items = world.Items;
        for (int id = 0; id < items.Count; id++) {
            Item? item = items[id];
            if (item != null && item.IsMissing)
                missingItemCodes.Add(item.Code?.ToString() ?? "unnamed-item:" + id);
        }

        missingBlockCodes.Sort(StringComparer.Ordinal);
        missingItemCodes.Sort(StringComparer.Ordinal);

        log.Info(
            $"Missing detector built: {loaded.Count} loaded mods, {count} block ids ({missingBlockCodes.Count} missing), {items.Count} item ids ({missingItemCodes.Count} missing).");
        return new MissingDetector(missing, codes, mods, count, loaded, missingBlockCodes, missingItemCodes);
    }

    public bool IsModLoaded(string modId) => _loadedModIds.Contains(modId);

    /// <summary>True when the block id is a missing / unresolved block. Air (id 0) is never missing.</summary>
    public bool IsBlockIdMissing(int blockId) {
        if (blockId <= 0) return false;
        if (blockId >= _blockCount) return true;
        return _blockMissing[blockId];
    }

    public (string Code, string ModId) DescribeBlock(int blockId) {
        if (blockId < 0 || blockId >= _blockCount)
            return ("unresolved-block:" + blockId, "unknown");

        return (_blockCode[blockId] ?? "unresolved-block:" + blockId, _blockMod[blockId] ?? "unknown");
    }

    /// <summary>
    ///     Checks one item stack. Resolves the stack first if the engine has not done so yet (stacks in
    ///     chunks that were only peeked are not initialised by the game).
    /// </summary>
    public bool IsStackMissing(ItemStack stack, IWorldAccessor world, out string code, out string modId) {
        CollectibleObject? collectible = stack.Collectible;

        if (collectible == null) {
            bool resolved;
            try {
                resolved = stack.ResolveBlockOrItem(world);
            } catch (Exception) {
                resolved = false;
            }

            collectible = resolved ? stack.Collectible : null;
        }

        if (collectible == null) {
            code = "unresolved-" + (stack.Class == EnumItemClass.Block ? "block" : "item") + ":" + stack.Id;
            modId = "unknown";
            return true;
        }

        code = collectible.Code?.ToString() ?? "unnamed:" + stack.Id;
        modId = collectible.Code?.Domain ?? "unknown";
        return collectible.IsMissing;
    }

    private static string ComputeFingerprint(HashSet<string> mods, List<string> missingBlocks,
        List<string> missingItems) {
        var sortedMods = new List<string>(mods);
        sortedMods.Sort(StringComparer.OrdinalIgnoreCase);

        var sb = new StringBuilder();
        sb.Append("mods:").AppendJoin(',', sortedMods);
        sb.Append("|blocks:").AppendJoin(',', missingBlocks);
        sb.Append("|items:").AppendJoin(',', missingItems);

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash);
    }
}
