using System.Collections.Generic;
using System.Text;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.rules;

public static class ListRules {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerAllowed(args, false)) return Helpers.Denied(false);

        List<AutofireRule> configured = ctx.RulesConfig.Current.Rules;
        var sb = new StringBuilder();
        sb.AppendLine(Msg.T("rules-header", configured.Count, ctx.Rules.Rules.Rules.Count));
        int i = 1;
        foreach (AutofireRule rule in configured)
            sb.AppendLine(
                $"{i++}. {(rule.Enabled ? "" : "[off] ")}{rule.Describe()}{(string.IsNullOrEmpty(rule.Comment) ? "" : "  // " + rule.Comment)}");
        return TextCommandResult.Success(sb.ToString().TrimEnd());
    }
}
