using System;
using System.Collections.Generic;

namespace ModdingCleanup.modules.server;

/// <summary>
///     "At most one request per N ms" per player and request kind. Main thread only (network handlers and
///     commands run there), so no locking.
/// </summary>
public sealed class IntervalGate {
    private readonly Dictionary<string, Dictionary<string, long>> _last = new();

    public bool TryPass(string playerUid, string kind, int minIntervalMs) {
        long now = Environment.TickCount64;
        if (!_last.TryGetValue(playerUid, out Dictionary<string, long>? kinds)) {
            kinds = new Dictionary<string, long>();
            _last[playerUid] = kinds;
        }

        if (kinds.TryGetValue(kind, out long last) && now - last < minIntervalMs) return false;

        kinds[kind] = now;
        return true;
    }

    public void Remove(string playerUid) => _last.Remove(playerUid);

    public void Clear() => _last.Clear();
}
