using System.Diagnostics;

namespace ModdingCleanup.Scanning;

/// <summary>
///     Measures the interval between server ticks (our own tick listener is called once per server tick,
///     so the time between calls is the tick interval) and tells whether the server is overloaded.
///     The nominal tick interval of a server is not assumed. The "idle baseline" is the lowest recently
///     measured (smoothed) interval; it drifts slowly upward so a legitimately slower server adapts.
///     Overloaded = smoothed interval exceeds baseline + threshold. Main thread only.
/// </summary>
public sealed class TickMonitor {
    private bool _initialized;
    private long _lastTimestamp = Stopwatch.GetTimestamp();

    public double SmoothedMs {
        get;
        private set;
    }

    public double BaselineMs {
        get;
        private set;
    }

    public void Tick() {
        long now = Stopwatch.GetTimestamp();
        double ms = (now - _lastTimestamp) * 1000.0 / Stopwatch.Frequency;
        _lastTimestamp = now;

        if (ms <= 0) return;

        if (!_initialized) {
            SmoothedMs = ms;
            BaselineMs = ms;
            _initialized = true;
            return;
        }

        SmoothedMs = SmoothedMs * 0.9 + ms * 0.1;

        if (SmoothedMs < BaselineMs) BaselineMs = SmoothedMs;
        else BaselineMs += (SmoothedMs - BaselineMs) * 0.0005;
    }

    public bool IsOverloaded(double thresholdMs) => _initialized && SmoothedMs > BaselineMs + thresholdMs;
}
