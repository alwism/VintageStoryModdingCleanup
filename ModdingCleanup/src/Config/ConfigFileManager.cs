using System;
using System.Collections.Generic;
using System.IO;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.Config;

public interface IVersionedConfig {
    int ConfigVersion {
        get;
        set;
    }
}

/// <summary>
///     Loads, validates, saves and "applies" one JSON config file via the standard game helpers
///     (ICoreAPICommon.LoadModConfig / StoreModConfig, stored in VintagestoryData/ModConfig).
///     Semantics:
///     * Current       = the live, validated configuration. Consumers must read it fresh on each use
///     and must never mutate it.
///     * Reload()      = "Apply": re-reads the file, validates, and only on success swaps Current.
///     On any error the previous live configuration stays active.
///     * Save(cfg)     = validates and writes the file. Does NOT change Current (that is Reload()).
/// </summary>
public sealed class ConfigFileManager<T> where T : class, IVersionedConfig, new() {
    private readonly ICoreAPI _api;
    private readonly int _currentVersion;
    private readonly ModLog _log;
    private readonly object _sync = new();
    private readonly System.Func<T, List<string>> _validate;

    private volatile T _current = new();

    public ConfigFileManager(ICoreAPI api, ModLog log, string fileName, System.Func<T, List<string>> validate,
        int currentVersion) {
        _api = api;
        _log = log;
        FileName = fileName;
        _validate = validate;
        _currentVersion = currentVersion;
        FilePath = Path.Combine(api.GetOrCreateDataPath("ModConfig"), fileName);
    }

    public string FileName {
        get;
    }

    /// <summary>Full path of the config file (for display only).</summary>
    public string FilePath {
        get;
    }

    public T Current => _current;

    /// <summary>Starts at 0, becomes 1 after the initial load, +1 for every successful apply.</summary>
    public int Revision {
        get;
        private set;
    }

    public DateTime? LastAppliedUtc {
        get;
        private set;
    }

    /// <summary>True when the file was invalid at startup and built-in defaults are live instead.</summary>
    public bool UsingFallbackDefaults {
        get;
        private set;
    }

    /// <summary>Raised after Current was replaced by a successful apply (also for the initial load).</summary>
    public event Action<T>? Applied;

    /// <summary>
    ///     Initial load at startup. Never throws. If the file is unusable, defaults go live and the
    ///     file is left untouched so the user can fix it and run reload.
    /// </summary>
    public ConfigResult LoadAtStartup() {
        lock (_sync) {
            ConfigResult result = ReadAndValidate(out T? loaded, true);
            if (result.Success && loaded != null) {
                Swap(loaded);
                UsingFallbackDefaults = false;
                return result;
            }

            _log.Error(
                $"Config '{FileName}' is invalid, built-in defaults are active. The file was NOT changed. Fix it and run the reload command.");
            foreach (string err in result.Errors) _log.Error("  " + err);
            if (result.Errors.Count == 0) _log.Error("  " + result.Message);

            Swap(new T());
            UsingFallbackDefaults = true;
            return result;
        }
    }

    /// <summary>Apply: re-read the file; swap only if it is valid.</summary>
    public ConfigResult Reload() {
        lock (_sync) {
            ConfigResult result = ReadAndValidate(out T? loaded, true);
            if (!result.Success || loaded == null) {
                _log.Warn($"Reload of '{FileName}' rejected, previous configuration stays active.");
                return result;
            }

            Swap(loaded);
            UsingFallbackDefaults = false;
            _log.Info($"Config '{FileName}' applied (revision {Revision}).");
            return ConfigResult.Ok($"Applied revision {Revision}.");
        }
    }

    /// <summary>Validate and write to file. Does not apply.</summary>
    public ConfigResult Save(T config) {
        lock (_sync) {
            List<string> errors = _validate(config);
            if (errors.Count > 0) return ConfigResult.Fail("Not saved: configuration is invalid.", errors);

            try {
                config.ConfigVersion = _currentVersion;
                _api.StoreModConfig(config, FileName);
            } catch (Exception ex) {
                return ConfigResult.Fail("Not saved: " + ex.Message);
            }

            return ConfigResult.Ok("Saved to " + FilePath + ". Run reload to apply.");
        }
    }

    // ------------------------------------------------------------------------------------------

    private void Swap(T config) {
        _current = config;
        Revision++;
        LastAppliedUtc = DateTime.UtcNow;
        Applied?.Invoke(config);
    }

    private ConfigResult ReadAndValidate(out T? config, bool createIfMissing) {
        config = null;
        T? loaded;

        try {
            loaded = _api.LoadModConfig<T>(FileName);
        } catch (Exception ex) {
            return ConfigResult.Fail($"The file could not be parsed: {ex.Message}");
        }

        bool needsWrite = false;

        if (loaded == null) {
            if (!createIfMissing) return ConfigResult.Fail("The config file does not exist.");
            loaded = new T();
            needsWrite = true;
            _log.Info($"Config '{FileName}' not found, creating it with defaults at {FilePath}");
        }

        List<string> errors = _validate(loaded);
        if (errors.Count > 0) return ConfigResult.Fail("The configuration is invalid.", errors);

        // Older file layout: rewrite so newly added keys appear in the file.
        if (loaded.ConfigVersion < _currentVersion) {
            loaded.ConfigVersion = _currentVersion;
            needsWrite = true;
        }

        if (needsWrite) {
            try {
                _api.StoreModConfig(loaded, FileName);
            } catch (Exception ex) {
                // The loaded values are valid, so keep going; only the write failed.
                _log.Warn($"Could not write '{FileName}': {ex.Message}");
            }
        }

        config = loaded;
        return ConfigResult.Ok("Loaded.");
    }
}
