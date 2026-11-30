using System.Text;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.config;

/// <summary>'/mcl config defaults list | apply [setting] | keep [setting]': the new-defaults prompt as commands.</summary>
public static class DefaultsCommands {
    public static TextCommandResult List(TextCommandCallingArgs args, ServerContext ctx) {
        if (!Helpers.CallerCanEdit(args, ConfigTargets.Server)) return Helpers.Denied(true);

        var pending = ctx.Defaults.Snapshot();
        if (pending.Count == 0) return TextCommandResult.Success(Msg.T("defaults-none"));

        var sb = new StringBuilder(Msg.T("defaults-header", pending.Count));
        foreach (PendingDefault p in pending) {
            string notes = (p.Customized ? Msg.T("defaults-note-changed") : "") + p.Decision switch {
                DefaultDecision.Apply => Msg.T("defaults-note-apply"),
                DefaultDecision.Keep => Msg.T("defaults-note-keep"),
                _ => ""
            };
            sb.Append('\n').Append(Msg.T("defaults-line", p.Change.Path, p.Current, p.NewValue, notes));
        }

        return TextCommandResult.Success(sb.ToString());
    }

    /// <summary>Apply (use the new default) or keep (leave the current value) one setting, or all when no name is given.</summary>
    public static TextCommandResult Decide(TextCommandCallingArgs args, ServerContext ctx, bool apply) {
        if (!Helpers.CallerCanEdit(args, ConfigTargets.Server)) return Helpers.Denied(true);

        string path = args[0] as string ?? "";
        ConfigResult result = ctx.Defaults.Decide(path, apply, Helpers.CallerName(args));
        string text = result.Message;
        foreach (string error in result.Errors) text += "\n" + error;
        return result.Success ? TextCommandResult.Success(text) : TextCommandResult.Error(text);
    }
}
