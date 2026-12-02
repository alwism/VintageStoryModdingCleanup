using System;
using System.Linq;
using System.Reflection;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Newtonsoft.Json;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client;

/*
 * Optional bridge to Config Lib / ConfigKit for the PERSONAL (client) settings only.
 * Both mods expose RegisterCustomManagedConfig(string domain, object config, string path, Action, Action<string>, Action)
 * (checked in the DLLs). It is called by reflection, so there is no hard dependency; any failure is logged and ignored.
 * The server config is NOT registered: it needs the explicit "Save and apply" step in the hub.
 *
 * ConfigKit's "AutoConfigs" cannot see this mod's config, because ConfigFileManager<T> calls LoadModConfig with an
 * open generic type. This bridge replaces that.
 *
 * Timing: the Config Lib guide says configs must be registered in StartPre/Start, before assets load. A client mod's
 * StartClientSide runs much later (after joining the world), and a registration made then is accepted but the settings
 * screen does not list it. So the registration is done in StartPre (see ModdingCleanup.cs).
 */
public static class ConfigBridge {
    private static readonly string[] Targets = ["ConfigKit.ConfigKitModSystem", "ConfigLib.ConfigLibModSystem"];

    private static ConfigFileManager<ClientConfig>? _manager;

    /// <summary>Set by the client module once it exists: re-applies the config file after a save from outside.</summary>
    public static Action? AfterSave { get; set; }

    public static bool Registered { get; private set; }

    /// <summary>
    ///     The game cannot unload a mod assembly, so static state survives leaving a world and joining another one in the
    ///     same game session. Called from Dispose so the next StartPre registers again with a fresh manager.
    /// </summary>
    public static void Reset() {
        Registered = false;
        AfterSave = null;
        _manager = null;
    }

    public static void Register(ICoreAPI api) {
        if (Registered) return;
        var log = new ModLog(api.Logger, "client");

        try {
            _manager = new ConfigFileManager<ClientConfig>(api, log, ModConstants.ClientConfigFile,
                ConfigValidator.Validate, ClientConfig.CurrentVersion);
            ConfigResult loaded = _manager.LoadAtStartup();
            if (!loaded.Success) {
                log.Warn("Config bridge: client config is not valid, not registering. " + loaded.Message);
                return;
            }
        } catch (Exception ex) {
            log.Warn("Config bridge: could not read the client config: " + ex.Message);
            return;
        }

        foreach (string typeName in Targets) {
            try {
                ModSystem? system = api.ModLoader.Systems.FirstOrDefault(s => s.GetType().FullName == typeName);
                if (system == null) continue;

                MethodInfo? method = system.GetType().GetMethod("RegisterCustomManagedConfig");
                if (method == null) {
                    log.Warn($"{typeName} found, but it has no RegisterCustomManagedConfig. Skipped.");
                    continue;
                }

                // Own copy: ConfigKit edits this object, the live config is never mutated.
                ClientConfig? copy = JsonConvert.DeserializeObject<ClientConfig>(JsonConvert.SerializeObject(_manager.Current));
                if (copy == null) continue;

                ParameterInfo[] ps = method.GetParameters();
                var args = new object?[ps.Length];
                for (int i = 0; i < ps.Length; i++) {
                    Type t = ps[i].ParameterType;
                    if (t == typeof(string)) args[i] = i == 0 ? ModConstants.ModId : _manager.FileName;
                    else if (t == typeof(object)) args[i] = copy;
                    else if (t == typeof(Action)) args[i] = i == ps.Length - 1 ? new Action(() => OnSaved(log, copy)) : new Action(() => { });
                    else if (t == typeof(Action<string>)) args[i] = new Action<string>(_ => { });
                    else args[i] = null;
                }

                method.Invoke(system, args);
                Registered = true;
                log.Info($"Client settings registered with {typeName} (StartPre).");
                return;
            } catch (Exception ex) {
                Exception inner = ex is TargetInvocationException { InnerException: not null } tie ? tie.InnerException! : ex;
                log.Warn($"Could not register with {typeName}: {inner.GetType().Name}: {inner.Message}");
            }
        }

        log.Info("Config bridge: no Config Lib / ConfigKit registered (not installed or registration failed).");
    }

    // ConfigKit may or may not have written the file itself: write our copy (validated), then tell the client module.
    private static void OnSaved(ModLog log, ClientConfig edited) {
        try {
            if (_manager == null) return;
            ConfigResult saved = _manager.Save(edited);
            if (!saved.Success) {
                log.Warn("Settings from Config Lib / ConfigKit were rejected: " + saved.Message);
                return;
            }

            AfterSave?.Invoke();
        } catch (Exception ex) {
            log.Warn("Applying settings from Config Lib / ConfigKit failed: " + ex.Message);
        }
    }
}
