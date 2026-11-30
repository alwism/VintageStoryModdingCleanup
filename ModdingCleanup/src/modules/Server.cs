using System;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server;
using ModdingCleanup.modules.server.controllers;
using ModdingCleanup.modules.server.network;
using ModdingCleanup.Scanning;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules;

/// <summary>
///     Server half of the mod: config, privilege, network channel, commands, scanner, autofire.
///     This class only starts and stops things; behavior lives in the controllers, handlers and commands.
/// </summary>
public sealed class Server : IDisposable {
    private readonly ServerContext ctx;
    private readonly ModLog log;
    private readonly string modVersion;
    private readonly ICoreServerAPI sapi;

    public Server(ICoreServerAPI sapi, string modVersion) {
        this.sapi = sapi;
        this.modVersion = modVersion;
        log = new ModLog(sapi.Logger, "server");
        var config = new ConfigFileManager<ServerConfig>(
            sapi, log, ModConstants.ServerConfigFile, ConfigValidator.Validate, ServerConfig.CurrentVersion);
        var rules = new ConfigFileManager<RulesConfig>(
            sapi, log, ModConstants.RulesConfigFile, ConfigValidator.ValidateRules, RulesConfig.CurrentVersion);
        ctx = new ServerContext(sapi, log, modVersion, config, rules);
    }

    public ConfigFileManager<ServerConfig> Config => ctx.Config;

    public void Dispose() {
        sapi.Event.PlayerDisconnect -= OnPlayerDisconnect;
        sapi.Event.PlayerReady -= OnPlayerReady;
        ctx.Limiter.Clear();
        ctx.Gate.Clear();
        ctx.Autofire?.Dispose();
        ctx.History.Stop();
        ctx.Scan?.Dispose();
    }

    public void Start() {
        ConfigResult loaded = ctx.Config.LoadAtStartup();
        log.Info(loaded.Success
            ? $"Config loaded from {ctx.Config.FilePath} (revision {ctx.Config.Revision})."
            : "Config invalid, running with built-in defaults (see errors above).");

        ConfigResult rulesLoaded = ctx.RulesConfig.LoadAtStartup();
        log.Info(rulesLoaded.Success
            ? $"Rules loaded from {ctx.RulesConfig.FilePath} (revision {ctx.RulesConfig.Revision})."
            : "Rules file invalid, running without rules (see errors above).");

        // Rules that still live in an older server config move into the rules file (once).
        RulesMigration.Run(ctx.Config.Current, ctx.RulesConfig, log);

        // The new-defaults prompt: what changed since this config last answered it.
        ctx.Defaults.Initialize();
        ctx.Config.Applied += _ => ctx.Defaults.Refresh();
        if (ctx.Defaults.UndecidedCount > 0)
            log.Info(
                $"{ctx.Defaults.UndecidedCount} new default setting(s) wait for an answer (config dialog or '/mcl config defaults list').");

        // adminAutoGrant = true: admin roles receive the privilege automatically.
        // Grant it to other players or roles with the server's player/role commands.
        sapi.Permissions.RegisterPrivilege(
            ModConstants.PrivilegeCode,
            "Use the Modding Cleanup tools (scanner, ESP, cache viewer, container view). Server admins always have access.");

        ServerNetwork.Register(ctx);
        sapi.Event.PlayerDisconnect += OnPlayerDisconnect;
        sapi.Event.PlayerReady += OnPlayerReady;
        Commands.Register(ctx);

        // Scanner, cache and autofire start when all blocks and items are registered.
        sapi.Event.ServerRunPhase(EnumServerRunPhase.RunGame, StartScanAndAutofire);

        log.Info(
            $"Started. Version {modVersion}, protocol {ModConstants.ProtocolVersion}, privilege '{ModConstants.PrivilegeCode}', command /{ModConstants.CommandRoot}.");
    }

    private void StartScanAndAutofire() {
        var scan = new ScanService(sapi, log, ctx.Config);
        ctx.Scan = scan;
        scan.Initialize();
        if (!scan.Ready) return;

        ctx.Rules.Rebuild();
        ctx.RulesConfig.Applied += _ => ctx.Rules.Rebuild();

        var autofire = new AutofireController(sapi, log, ctx.Config, scan, ctx.Cache, ctx.History, ctx.Rules);
        autofire.Initialize();
        ctx.Autofire = autofire;
        ctx.Container = new ContainerController(sapi, log, ctx.Config, scan, ctx.Cache, ctx.History);
        ctx.History.StartPurgeTimer();
    }

    private void OnPlayerDisconnect(IServerPlayer player) {
        ctx.Limiter.Remove(player.PlayerUID);
        ctx.Gate.Remove(player.PlayerUID);
    }

    /// <summary>
    ///     Tells an admin once per join that new default settings wait for an answer. PlayerReady is the game's "player is
    ///     now ready to play" event: it comes after the client finished loading and after any character selection, so it
    ///     does not depend on timing (many mods make joins slower).
    /// </summary>
    private void OnPlayerReady(IServerPlayer player) {
        int waiting = ctx.Defaults.UndecidedCount;
        if (waiting == 0 || !AccessPolicy.CanEditServerConfig(player)) return;

        player.SendMessage(GlobalConstants.GeneralChatGroup, ModConstants.LogPrefix + Msg.T("defaults-join", waiting),
            EnumChatType.Notification);
        log.Info($"Told {player.PlayerName} about {waiting} new default setting(s).");
    }
}
