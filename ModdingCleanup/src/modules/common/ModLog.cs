using Vintagestory.API.Common;

namespace ModdingCleanup.modules.common;

/// <summary>Thin logger wrapper. Always passes text as an argument so braces in messages are safe.</summary>
public sealed class ModLog {
    private readonly ILogger _logger;
    private readonly string _side;

    public ModLog(ILogger logger, string side) {
        _logger = logger;
        _side = side;
    }

    private string Format(string message) => ModConstants.LogPrefix + _side + ": " + message;

    public void Info(string message) => _logger.Notification("{0}", Format(message));
    public void Warn(string message) => _logger.Warning("{0}", Format(message));
    public void Error(string message) => _logger.Error("{0}", Format(message));
    public void Debug(string message) => _logger.Debug("{0}", Format(message));
}
