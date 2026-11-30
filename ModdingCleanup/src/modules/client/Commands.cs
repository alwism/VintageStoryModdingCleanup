using ModdingCleanup.Common.Commands;
using ModdingCleanup.modules.client.commands;
using ModdingCleanup.modules.client.commands.config;
using ModdingCleanup.modules.client.commands.esp.filter;
using ModdingCleanup.modules.client.commands.esp.render;
using ModdingCleanup.modules.client.commands.serverconfig;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;
using EspCommands = ModdingCleanup.modules.client.commands.esp;
using UiCommands = ModdingCleanup.modules.client.commands.ui;

namespace ModdingCleanup.modules.client;

/*
 * Manage Client Commands
 */
public static class Commands {
    // Register client commands 
    public static void Register(ClientContext ctx) {
        CommandArgumentParsers parsers = ctx.Capi.ChatCommands.Parsers;
        // Root Command .mcl (help)
        IChatCommand root = ctx.Capi.ChatCommands
            .Create("mcl")
            .WithDescription("Modding Cleanup (client side): ESP, cache viewer, progress, config, container view.");
        // .mcl ping
        root.BeginSubCommand("ping")
            .WithDescription("Send a ping over the mod's network channel and show the round-trip time.")
            .HandleWith(args => Logged(ctx, "ping", args, Ping.Execute(args, ctx.Channel)))
            .EndSubCommand();
        // .mcl status
        root.BeginSubCommand("status")
            .WithDescription("Ask the server for the mod status and your permission state.")
            .HandleWith(args => Logged(ctx, "status", args, Status.Execute(args, ctx.Channel)))
            .EndSubCommand();
        // .mcl open
        // Note: intentionally NOT wrapped in Handle(...), so it is neither echoed nor logged.
        root.BeginSubCommand("open")
            .WithDescription("Open the container you target (ESP first, then line of sight).")
            .HandleWith(args => UiCommands.OpenContainer.Execute(args, ctx))
            .EndSubCommand();
        /*
         * Command groups
         */
        //------------------------------------------------------------------------------------------------
        // .mcl ui
            IChatCommand ui = root.BeginSubCommand("ui")
                .WithDescription("UI to open mod interfaces");
            // .mcl ui cache
                ui.BeginSubCommand("cache")
                    .WithDescription("Open the cache viewer (whole map).")
                    .HandleWith(args => Logged(ctx, "cache", args, UiCommands.OpenCache.Execute(args, ctx)))
                    .EndSubCommand();
            // .mcl ui progress
                ui.BeginSubCommand("progress")
                    .WithDescription("Open the scan and autofire progress dialog.")
                    .HandleWith(args => Logged(ctx, "progress", args, UiCommands.OpenProgress.Execute(args, ctx)))
                    .EndSubCommand();
            // .mcl ui history
                ui.BeginSubCommand("history")
                    .WithDescription("Open the history (what this mod changed in the save).")
                    .HandleWith(args => Logged(ctx, "history", args, UiCommands.OpenHistory.Execute(args, ctx)))
                    .EndSubCommand();
            // .mcl ui config
                ui.BeginSubCommand("config")
                    .WithDescription("Open the config editor (admins).")
                    .HandleWith(args => Logged(ctx, "ui", args, UiCommands.OpenConfig.Execute(args, ctx)))
                    .EndSubCommand();
            ui.EndSubCommand();
        //------------------------------------------------------------------------------------------------
        // .mcl config
            IChatCommand config = root.BeginSubCommand("config")
                .WithDescription("Client config (personal preferences).");
            // .mcl config show
                config.BeginSubCommand("show")
                    .WithDescription("Show the client config summary and the config file path.")
                    .HandleWith(args => Logged(ctx, "config show", args, Show.Execute(args, ctx.Config)))
                    .EndSubCommand();
            // .mcl config reload
                config.BeginSubCommand("reload")
                    .WithDescription("Re-read the client config file, validate it and apply it.")
                    .HandleWith(args => Logged(ctx, "config reload", args, Reload.Execute(args, ctx.Config)))
                    .EndSubCommand();
            config.EndSubCommand();
        //------------------------------------------------------------------------------------------------
        // .mcl serverconfig (admin only)
            IChatCommand serverConfig = root.BeginSubCommand("serverconfig")
                .WithDescription("Server config over the network (server admin only, enforced by the server).");
            // .mcl serverconfig get
                serverConfig.BeginSubCommand("get")
                    .WithDescription("Fetch the live server config JSON (also written to the client log).")
                    .HandleWith(args => Logged(ctx, "serverconfig get", args, Get.Execute(args, ctx.Channel)))
                    .EndSubCommand();
            // .mcl serverconfig save-last
                serverConfig.BeginSubCommand("save-last")
                    .WithDescription(
                        "Send the JSON fetched with 'get' back to the server to be validated and saved (not applied).")
                    .HandleWith(args => Logged(ctx, "serverconfig save-last",
                        args, SaveLast.Execute(args, ctx.Channel, ctx.LastServerConfigJson)))
                    .EndSubCommand();
            // .mcl serverconfig apply
                serverConfig.BeginSubCommand("apply")
                    .WithDescription("Ask the server to re-read its config file and apply it.")
                    .HandleWith(args => Logged(ctx, "serverconfig apply", args, Apply.Execute(args, ctx.Channel)))
                    .EndSubCommand();
            serverConfig.EndSubCommand();
        //------------------------------------------------------------------------------------------------
        // .mcl esp
            IChatCommand esp = root.BeginSubCommand("esp")
                .WithDescription("ESP (block overlay).");
            // .mcl esp show
                esp.BeginSubCommand("show")
                    .WithDescription("Show the ESP state and filters.")
                    .HandleWith(args => Logged(ctx, "esp show", args, EspCommands.Show.Execute(args, ctx)))
                    .EndSubCommand();
            // .mcl esp toggle
                esp.BeginSubCommand("toggle")
                    .WithDescription("Switch the ESP on or off.")
                    .HandleWith(args => Logged(ctx, "esp toggle", args, EspCommands.Toggle.Execute(args, ctx)))
                    .EndSubCommand();
            // .mcl esp render
                IChatCommand render = root.BeginSubCommand("render")
                    .WithDescription("Render Options");
                // .mcl esp render mode
                    render.BeginSubCommand("mode")
                        .WithDescription("Lines (through walls) or Highlight (engine highlights, hidden behind blocks).")
                        .WithArgs(parsers.Word("mode"))
                        .HandleWith(args => Logged(ctx, "esp render mode", args, SetMode.Execute(args, ctx)))
                        .EndSubCommand();
                // .mcl esp render blocks
                    render.BeginSubCommand("blocks")
                        .WithDescription("Show missing blocks (on/off).")
                        .WithArgs(parsers.Bool("on"))
                        .HandleWith(args => Logged(ctx, "esp blocks", args, SetBlocks.Execute(args, ctx)))
                        .EndSubCommand();
                // .mcl esp render items
                    render.BeginSubCommand("items")
                        .WithDescription("Show containers with missing items (on/off).")
                        .WithArgs(parsers.Bool("on"))
                        .HandleWith(args => Logged(ctx, "esp items", args, SetItems.Execute(args, ctx)))
                        .EndSubCommand();
                render.EndSubCommand();
            // .mcl esp filter
                IChatCommand filter = root.BeginSubCommand("filter")
                    .WithDescription("filter Options");
                // .mcl esp filter mod
                    filter.BeginSubCommand("mod")
                        .WithDescription("Toggle a mod id in the filter, or 'clear'.")
                        .WithArgs(parsers.Word("modid"))
                        .HandleWith(args => Logged(ctx, "esp filter mod", args, SetMod.Execute(args, ctx)))
                        .EndSubCommand();
                // .mcl esp filter code
                    filter.BeginSubCommand("code")
                        .WithDescription("Only codes containing this text, or 'clear'.")
                        .WithArgs(parsers.Word("text"))
                        .HandleWith(args => Logged(ctx, "esp filter code", args, SetCode.Execute(args, ctx)))
                        .EndSubCommand();
                // .mcl esp filter distance
                    filter.BeginSubCommand("distance")
                        .WithDescription("Maximum distance in blocks (0 = unlimited).")
                        .WithArgs(parsers.Int("blocks"))
                        .HandleWith(args => Logged(ctx, "esp filter distance", args, SetDistance.Execute(args, ctx)))
                        .EndSubCommand();
                // .mcl esp filter max
                    filter.BeginSubCommand("max")
                        .WithDescription("Maximum simultaneous highlights.")
                        .WithArgs(parsers.Int("count"))
                        .HandleWith(args => Logged(ctx, "esp filter max", args, SetMax.Execute(args, ctx)))
                        .EndSubCommand();
                filter.EndSubCommand();
        esp.EndSubCommand();
    }

    // ------------------------------------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------------------------------------
    private static TextCommandResult Logged(ClientContext ctx, string path, TextCommandCallingArgs args,
        TextCommandResult result) {
        string line = CommandEcho.Line("." + ModConstants.CommandRoot, path, args);
        ctx.Log.Info("Command: " + line);
        if (string.IsNullOrEmpty(result.StatusMessage)) return result;

        // Only this player sees the echo: it is client chat.
        string text = Msg.T("command-echo", line) + "\n" + result.StatusMessage;
        if (result.Status != EnumCommandStatus.Success) return TextCommandResult.Error(text);

        ctx.Say(text);
        ctx.Log.Info("Command output: " + result.StatusMessage);
        return TextCommandResult.Success();
    }
}
