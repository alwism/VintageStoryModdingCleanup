using System.Collections.Generic;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.rules;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.rules;

/// <summary>
///     Validates the rules of the CURRENT live rules: text-level rules and that replacement codes exist in this
///     game.
/// </summary>
public static class Validate {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);

        List<string> problems = ConfigValidator.RuleProblems(ctx.RulesConfig.Current.Rules);
        (_, List<string> registry) =
            RuleValidator.CheckAgainstRegistry(ctx.RulesConfig.Current.Rules, ctx.Sapi.World);
        problems.AddRange(registry);

        return problems.Count == 0
            ? TextCommandResult.Success(Msg.T("rules-valid"))
            : TextCommandResult.Error(Msg.T("rules-invalid", string.Join("\n", problems)));
    }
}
