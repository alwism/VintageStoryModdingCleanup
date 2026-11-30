using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.controllers;
using ModdingCleanup.Scanning;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server;

/// <summary>
///     Everything the server side shares: API, config, controllers. Passed to commands and network handlers
///     so they stay thin. Controllers that need the scanner (autofire, container, map layer) exist after the
///     RunGame phase; check <see cref="Ready" /> before using them.
/// </summary>
public sealed class ServerContext {
    public ServerContext(ICoreServerAPI sapi, ModLog log, string modVersion, ConfigFileManager<ServerConfig> config,
        ConfigFileManager<RulesConfig> rulesConfig) {
        Sapi = sapi;
        Log = log;
        ModVersion = modVersion;
        Config = config;
        RulesConfig = rulesConfig;
        Defaults = new DefaultsService(config, log);

        Cache = new CacheController(() => Scan?.Cache);
        History = new HistoryController(sapi, log, () => Scan?.History, () => config.Current.History);
        Rules = new RuleController(sapi, log, config, rulesConfig, Cache);
    }

    public ICoreServerAPI Sapi {
        get;
    }
    public ModLog Log {
        get;
    }
    public string ModVersion {
        get;
    }
    public ConfigFileManager<ServerConfig> Config {
        get;
    }

    public ConfigFileManager<RulesConfig> RulesConfig {
        get;
    }

    public DefaultsService Defaults {
        get;
    }

    public RateLimiter Limiter {
        get;
    } = new();
    public IntervalGate Gate {
        get;
    } = new();
    public IServerNetworkChannel Channel {
        get;
        set;
    } = null!;

    public CacheController Cache {
        get;
    }
    public HistoryController History {
        get;
    }
    public RuleController Rules {
        get;
    }

    public ScanService? Scan {
        get;
        set;
    }
    public AutofireController? Autofire {
        get;
        set;
    }
    public ContainerController? Container {
        get;
        set;
    }

    /// <summary>Scanner, cache and all controllers are up.</summary>
    public bool Ready => Scan is { Ready: true } && Autofire != null && Container != null;
}
