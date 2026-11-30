using System.Globalization;
using System.Text;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.Common.Commands;

/// <summary>
///     Rebuilds the command line a player entered (root + sub command path + argument values) so it can be shown to that
///     player and written to the mod log. The text is RECONSTRUCTED from the registered path and the parsed arguments, not
///     the raw typed text: spacing and quoting can differ, and optional arguments that were left out show their default.
/// </summary>
public static class CommandEcho {
    public static string Line(string root, string path, TextCommandCallingArgs args) {
        var sb = new StringBuilder(root).Append(' ').Append(path);

        for (int i = 0; i < args.Parsers.Count; i++) {
            string? text = Format(args[i]);
            if (!string.IsNullOrEmpty(text)) sb.Append(' ').Append(text);
        }

        return sb.ToString();
    }

    /// <summary>
    ///     Runs a command handler, writes "who ran: command" to the mod log and puts the echo line in front of the
    ///     result text. The result goes to the caller only, so nobody else sees the echo.
    /// </summary>
    public static TextCommandResult Run(ModLog log, string root, string path, TextCommandCallingArgs args,
        System.Func<TextCommandResult> handler) {
        string line = Line(root, path, args);
        log.Info($"{args.Caller.Player?.PlayerName ?? "console"} ran: {line}");
        return Prefix(line, handler());
    }

    private static string? Format(object? value) => value switch {
        null => null,
        bool b => b ? "on" : "off",
        System.IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    /// <summary>
    ///     Returns the result with the echo line in front of its text. Results without text (and deferred results) are
    ///     returned unchanged.
    /// </summary>
    public static TextCommandResult Prefix(string line, TextCommandResult result) {
        if (string.IsNullOrEmpty(result.StatusMessage)) return result;

        // No angle brackets in chat text: the chat treats them as markup.
        string text = Msg.T("command-echo", line) + "\n" + result.StatusMessage;
        return result.Status switch {
            EnumCommandStatus.Success => TextCommandResult.Success(text),
            EnumCommandStatus.Error => TextCommandResult.Error(text),
            _ => result
        };
    }
}
