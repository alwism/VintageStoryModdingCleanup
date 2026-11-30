using System.Collections.Generic;

namespace ModdingCleanup.Config;

/// <summary>Outcome of a config load / save / apply.</summary>
public sealed class ConfigResult {
    private ConfigResult(bool success, string message, IReadOnlyList<string> errors) {
        Success = success;
        Message = message;
        Errors = errors;
    }

    public bool Success {
        get;
    }
    public string Message {
        get;
    }
    public IReadOnlyList<string> Errors {
        get;
    }

    /// <summary>Success. <paramref name="notes" /> are warnings shown next to the message (the result still counts as ok).</summary>
    public static ConfigResult Ok(string message, IReadOnlyList<string>? notes = null) =>
        new(true, message, notes ?? new List<string>());

    public static ConfigResult Fail(string message, IReadOnlyList<string>? errors = null) =>
        new(false, message, errors ?? new List<string>());
}
