using System.Text;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.rules;

/// <summary>Reloads the rules file only.</summary>
public static class ReloadRules {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerCanEdit(args, ConfigTargets.Rules)) return Helpers.Denied(true);

        ConfigResult result = ConfigReloader.ReloadRules(ctx, Helpers.CallerName(args));
        if (!result.Success) return TextCommandResult.Error(Msg.T("rules-reload-failed", Describe(result)));

        return TextCommandResult.Success(Msg.T("rules-reload-ok", Describe(result)));
    }

    internal static string Describe(ConfigResult result) {
        var sb = new StringBuilder(result.Message);
        foreach (string line in result.Errors) sb.Append('\n').Append(line);
        return sb.ToString();
    }
}
