using System;
using System.Collections.Generic;
using System.Linq;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.rules;

namespace ModdingCleanup.modules.server.views;

/// <summary>
///     ESP entry kinds: 0 = missing block (orange), 1 = container with missing items (cyan).
///     The server sends the entries nearest to the player first, capped at maxEntries, split into small packets.
/// </summary>
public static class EspView {
    public const int KindBlock = 0;
    public const int KindContainer = 1;

    public static List<EspResponse> Build(
        List<MissingBlockRow> blocks, List<ContainerSummaryRow> containers,
        double playerX, double playerY, double playerZ, int maxEntries, int perPacket, int sequence,
        RuleSet? rules = null) {
        var all = new List<(double Dist, EspEntryDto Entry)>(blocks.Count + containers.Count);
        foreach (MissingBlockRow b in blocks) {
            all.Add((Dist(b.X, b.Y, b.Z, playerX, playerY, playerZ),
                new EspEntryDto {
                    X = b.X,
                    Y = b.Y,
                    Z = b.Z,
                    Kind = KindBlock,
                    ModId = b.ModId,
                    Code = b.BlockCode,
                    Planned = IsPlanned(rules, RuleTarget.Block, b.BlockCode, b.ModId)
                }));
        }
        foreach (ContainerSummaryRow c in containers) {
            all.Add((Dist(c.X, c.Y, c.Z, playerX, playerY, playerZ),
                new EspEntryDto {
                    X = c.X,
                    Y = c.Y,
                    Z = c.Z,
                    Kind = KindContainer,
                    ModId = c.ModIds,
                    Code = c.FirstCode,
                    Planned = IsPlanned(rules, RuleTarget.Item, c.FirstCode, c.ModIds)
                }));
        }

        bool truncated = all.Count > maxEntries;
        List<EspEntryDto> chosen = all.OrderBy(e => e.Dist).Take(maxEntries).Select(e => e.Entry).ToList();

        var packets = new List<EspResponse>();
        int size = Math.Max(1, perPacket);
        for (int offset = 0; offset < chosen.Count || packets.Count == 0; offset += size) {
            var packet = new EspResponse {
                Sequence = sequence,
                Ok = true,
                First = packets.Count == 0
            };
            packet.Entries.AddRange(chosen.Skip(offset).Take(size));
            packets.Add(packet);
            if (chosen.Count == 0) break;
        }

        packets[^1].Last = true;
        packets[^1].Truncated = truncated;
        return packets;
    }

    /// <summary>
    ///     Planned = a rule would remove or replace it (null rules = autofire is off, nothing is planned). Containers
    ///     carry a comma separated list of mod ids; one matching mod is enough.
    /// </summary>
    private static bool IsPlanned(RuleSet? rules, RuleTarget target, string code, string modIds) {
        if (rules == null || rules.IsEmpty) return false;

        foreach (string mod in modIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            RuleDecision? d = rules.Decide(target, code, mod);
            if (d != null && d.Action != RuleAction.Skip) return true;
        }

        return false;
    }

    private static double Dist(int x, int y, int z, double px, double py, double pz) {
        double dx = x + 0.5 - px, dy = y + 0.5 - py, dz = z + 0.5 - pz;
        return dx * dx + dy * dy + dz * dz;
    }
}
