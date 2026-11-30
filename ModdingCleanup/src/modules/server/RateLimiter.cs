using System;
using System.Collections.Generic;

namespace ModdingCleanup.modules.server;

/// <summary>
///     Fixed one-second window limiter, one counter per key (player UID).
///     Only used from the server main thread (network handlers and commands run there), so no locking.
/// </summary>
public sealed class RateLimiter {
    private readonly Dictionary<string, (long WindowStartMs, int Count)> _windows = new();

    /// <summary>Returns false when the key has used up its budget for the current second.</summary>
    public bool TryAcquire(string key, int maxPerSecond) {
        long now = Environment.TickCount64;

        if (!_windows.TryGetValue(key, out (long WindowStartMs, int Count) w) || now - w.WindowStartMs >= 1000) {
            _windows[key] = (now, 1);
            return true;
        }

        if (w.Count >= maxPerSecond) return false;

        _windows[key] = (w.WindowStartMs, w.Count + 1);
        return true;
    }

    public void Remove(string key) => _windows.Remove(key);

    public void Clear() => _windows.Clear();
}
