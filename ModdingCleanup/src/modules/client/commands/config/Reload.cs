using System.Text;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.config;

public static class Reload {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ConfigFileManager<ClientConfig> config) {
        ConfigResult result = config.Reload();
        return result.Success
            ? TextCommandResult.Success(Msg.T("config-reload-ok", result.Message))
            : TextCommandResult.Error(Msg.T("config-reload-failed", ServerFormat(result)));
    }

    private static string ServerFormat(ConfigResult result) {
        var sb = new StringBuilder(result.Message);
        foreach (string error in result.Errors) sb.Append('\n').Append(error);
        return sb.ToString();
    }
}
