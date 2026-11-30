using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.commands;
using ModdingCleanup.modules.server.commands.config;
using ModdingCleanup.modules.server.commands.scan;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using AutofireCommands = ModdingCleanup.modules.server.commands.autofire;
using HistoryCommands = ModdingCleanup.modules.server.commands.history;
using RulesCommands = ModdingCleanup.modules.server.commands.rules;
using Status = ModdingCleanup.modules.server.commands.Status;

namespace ModdingCleanup.modules.server;

/// <summary>Builds the /mcl command tree. One class per command in commands/..., this file only wires them.</summary>
public static class Commands {
    public static void Register(ServerContext ctx) {
        ICoreServerAPI sapi = ctx.Sapi;
        ConfigFileManager<ServerConfig> config = ctx.Config;

        sapi.ChatCommands
            .Create(ModConstants.CommandRoot)
            .WithDescription("Modding Cleanup: find and clean up leftovers of removed mods.")
            .RequiresPrivilege(Privilege.chat)
            .BeginSubCommand("perm")
            .WithDescription("Show your own permission state for this mod.")
            .HandleWith(args => Echo(ctx, "perm", args, () => Perm.Execute(args)))
            .EndSubCommand()
            .BeginSubCommand("status")
            .WithDescription("Show mod status (server admin or 'cleanup' privilege).")
            .HandleWith(args => Echo(ctx, "status", args, () => Status.Execute(args, ctx.ModVersion, config, ctx.Scan)))
            .EndSubCommand()
            .BeginSubCommand("ping")
            .WithDescription("Check that the command handler responds (server admin or 'cleanup' privilege).")
            .HandleWith(args => Echo(ctx, "ping", args, () => Ping.Execute(args)))
            .EndSubCommand()
            .BeginSubCommand("config")
            .WithDescription("Server configuration (server admin only).")
            .BeginSubCommand("show")
            .WithDescription("Show the live configuration summary and the config file path.")
            .HandleWith(args => Echo(ctx, "config show", args, () => Show.Execute(args, config, ctx.RulesConfig)))
            .EndSubCommand()
            .BeginSubCommand("reload")
            .WithDescription("Re-read the server settings file, validate it and apply it (rules: /mcl rules reload).")
            .HandleWith(args => Echo(ctx, "config reload", args, () => Reload.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("defaults")
            .WithDescription("New default settings of this version: list them, use them or keep your values (server admin only).")
            .BeginSubCommand("list")
            .WithDescription("Show the default settings that wait for an answer.")
            .HandleWith(args => Echo(ctx, "config defaults list", args, () => DefaultsCommands.List(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("apply")
            .WithDescription("Use the new default for one setting, or for every undecided one when no setting is given.")
            .WithArgs(sapi.ChatCommands.Parsers.OptionalWord("setting"))
            .HandleWith(args => Echo(ctx, "config defaults apply", args, () => DefaultsCommands.Decide(args, ctx, true)))
            .EndSubCommand()
            .BeginSubCommand("keep")
            .WithDescription("Keep your current value for one setting, or for every undecided one when no setting is given.")
            .WithArgs(sapi.ChatCommands.Parsers.OptionalWord("setting"))
            .HandleWith(args => Echo(ctx, "config defaults keep", args, () => DefaultsCommands.Decide(args, ctx, false)))
            .EndSubCommand()
            .EndSubCommand()
            .EndSubCommand()
            .BeginSubCommand("reload")
            .WithDescription("Master reload: server settings and rules, each on its own (server admin only).")
            .HandleWith(args => Echo(ctx, "reload", args, () => ReloadAll.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("scan")
            .WithDescription("Whole-map scan and cache (server admin or 'cleanup' privilege).")
            .BeginSubCommand("status")
            .WithDescription("Show the scan progress.")
            .HandleWith(args => Echo(ctx, "scan status", args, () => commands.scan.Status.Execute(args, ctx.Scan)))
            .EndSubCommand()
            .BeginSubCommand("start")
            .WithDescription("Start or resume the whole-map scan.")
            .HandleWith(args => Echo(ctx, "scan start", args, () => Start.Execute(args, ctx.Scan)))
            .EndSubCommand()
            .BeginSubCommand("stop")
            .WithDescription("Stop the whole-map scan. Progress is kept.")
            .HandleWith(args => Echo(ctx, "scan stop", args, () => Stop.Execute(args, ctx.Scan)))
            .EndSubCommand()
            .BeginSubCommand("restart")
            .WithDescription("Clear the cache and scan the whole map again.")
            .HandleWith(args => Echo(ctx, "scan restart", args, () => Restart.Execute(args, ctx.Scan)))
            .EndSubCommand()
            .BeginSubCommand("area")
            .WithDescription(
                "Re-scan the chunk columns around you. Optional radius in blocks (capped by the server config).")
            .WithArgs(sapi.ChatCommands.Parsers.OptionalInt("radius"))
            .HandleWith(args => Echo(ctx, "scan area", args, () => Area.Execute(args, config, ctx.Scan)))
            .EndSubCommand()
            .BeginSubCommand("verify")
            .WithDescription(
                "Check that the scanner reads the SAVED chunk data (compares one cached column with a fresh read).")
            .HandleWith(args => Echo(ctx, "scan verify", args, () => Verify.Execute(args, ctx)))
            .EndSubCommand()
            .EndSubCommand()
            .BeginSubCommand("cache")
            .WithDescription("Cache database (server admin or 'cleanup' privilege).")
            .BeginSubCommand("stats")
            .WithDescription("Show how much the scanner has found so far.")
            .HandleWith(args => Echo(ctx, "cache stats", args, () => CacheStats.Execute(args, ctx)))
            .EndSubCommand()
            .EndSubCommand()
            .BeginSubCommand("autofire")
            .WithDescription("Automatic cleanup by rules (server admin or 'cleanup' privilege).")
            .BeginSubCommand("status")
            .WithDescription("Show the autofire run.")
            .HandleWith(args => Echo(ctx, "autofire status", args, () => AutofireCommands.Status.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("dryrun")
            .WithDescription("Show what autofire would change and how long it would take. Changes nothing.")
            .HandleWith(args => Echo(ctx, "autofire dryrun", args, () => AutofireCommands.DryRun.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("start")
            .WithDescription(
                "Start autofire. Needs a finished whole-map scan; add 'force' to start on the partial cache.")
            .WithArgs(sapi.ChatCommands.Parsers.OptionalWord("force"))
            .HandleWith(args => Echo(ctx, "autofire start", args, () => AutofireCommands.Start.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("stop")
            .WithDescription("Stop autofire. Changes already made stay.")
            .HandleWith(args => Echo(ctx, "autofire stop", args, () => AutofireCommands.Stop.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("pause")
            .WithDescription("Pause autofire.")
            .HandleWith(args => Echo(ctx, "autofire pause", args, () => AutofireCommands.Pause.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("resume")
            .WithDescription("Resume a paused autofire run.")
            .HandleWith(args => Echo(ctx, "autofire resume", args, () => AutofireCommands.Resume.Execute(args, ctx)))
            .EndSubCommand()
            .EndSubCommand()
            .BeginSubCommand("rules")
            .WithDescription("Autofire rules (file moddingcleanup-rules.json, or the config dialog).")
            .BeginSubCommand("list")
            .WithDescription("List the configured rules.")
            .HandleWith(args => Echo(ctx, "rules list", args, () => RulesCommands.ListRules.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("reload")
            .WithDescription("Re-read the rules file, validate it and apply it.")
            .HandleWith(args => Echo(ctx, "rules reload", args, () => RulesCommands.ReloadRules.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("validate")
            .WithDescription("Validate the live rules against the running game.")
            .HandleWith(args => Echo(ctx, "rules validate", args, () => RulesCommands.Validate.Execute(args, ctx)))
            .EndSubCommand()
            .EndSubCommand()
            .BeginSubCommand("history")
            .WithDescription("Every change this mod made to the save.")
            .BeginSubCommand("show")
            .WithDescription("Show the newest history rows. Optional: count and actor ('autofire' or an admin name).")
            .WithArgs(sapi.ChatCommands.Parsers.OptionalInt("count", 15),
                sapi.ChatCommands.Parsers.OptionalWord("actor"))
            .HandleWith(args => Echo(ctx, "history show", args, () => HistoryCommands.Show.Execute(args, ctx)))
            .EndSubCommand()
            .BeginSubCommand("purge")
            .WithDescription("Apply the history retention settings now (server admin only).")
            .HandleWith(args => Echo(ctx, "history purge", args, () => HistoryCommands.Purge.Execute(args, ctx)))
            .EndSubCommand()
            .EndSubCommand()
            .BeginSubCommand("probe")
            .WithDescription("Diagnostic: show how the block you look at and the item in your hand are classified.")
            .HandleWith(args => Echo(ctx, "probe", args, () => Examine.Execute(args, sapi, ctx.Scan)))
            .EndSubCommand();
    }

    /// <summary>Wraps a handler so the caller sees (and the log records) the command they entered.</summary>
    private static TextCommandResult Echo(ServerContext ctx, string path, TextCommandCallingArgs args,
        System.Func<TextCommandResult> handler) =>
        CommandEcho.Run(ctx.Log, "/" + ModConstants.CommandRoot, path, args, handler);
}
