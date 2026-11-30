using System;
using System.Collections.Generic;
using System.Linq;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ModdingCleanup.modules.server;

public enum DefaultDecision {
    Undecided = 0,
    Apply = 1,
    Keep = 2
}

/// <summary>A changed default whose current value differs from the new default, with the admin's staged answer.</summary>
public sealed record PendingDefault(DefaultChange Change, string Current, string NewValue, bool Customized,
    DefaultDecision Decision);

/// <summary>
///     The "new defaults" prompt. When a release changes defaults (see DefaultChanges), an existing server config keeps
///     its old values. This service lists the changes the admin has not answered yet, collects the answers (use the
///     new default / keep the current value, per setting or all at once) and, once every entry is answered, writes
///     the chosen values plus the new defaults revision to the config file in one save and applies it. Answers are
///     staged in memory only: nothing is written until the last one is given, so a restart in between just asks again.
///     Settings that already equal the new default are never listed. All calls come from the main thread
///     (commands and network handlers); the lock is only a guard.
/// </summary>
public sealed class DefaultsService {
    private readonly ConfigFileManager<ServerConfig> _config;
    private readonly ModLog _log;
    private readonly object _sync = new();
    private List<PendingDefault> _pending = new();

    public DefaultsService(ConfigFileManager<ServerConfig> config, ModLog log) {
        _config = config;
        _log = log;
    }

    public int UndecidedCount {
        get {
            lock (_sync) return _pending.Count(p => p.Decision == DefaultDecision.Undecided);
        }
    }

    public IReadOnlyList<PendingDefault> Snapshot() {
        lock (_sync) return _pending.ToList();
    }

    /// <summary>
    ///     Startup: builds the pending list. When nothing is pending but the file is behind the current revision
    ///     (for example a config created before this feature), the revision is recorded silently.
    /// </summary>
    public void Initialize() {
        Refresh();
        lock (_sync) {
            if (_config.UsingFallbackDefaults || _pending.Count > 0) return;
            if (_config.Current.DefaultsVersion >= DefaultChanges.Current) return;

            ConfigResult stamped = Commit("startup");
            if (!stamped.Success) _log.Warn("Could not record the defaults revision: " + stamped.Message);
        }
    }

    /// <summary>Recomputes the pending list from the live config. Staged answers of still pending entries stay.</summary>
    public void Refresh() {
        lock (_sync) {
            Dictionary<string, DefaultDecision> staged = _pending.ToDictionary(p => p.Change.Path, p => p.Decision);
            _pending = Compute(staged);
        }
    }

    /// <summary>Stages an answer for one path (null or empty = every undecided entry) and commits when all are answered.</summary>
    public ConfigResult Decide(string? path, bool apply, string who) {
        lock (_sync) {
            if (_pending.Count == 0) return ConfigResult.Fail(Msg.T("defaults-none"));

            bool all = string.IsNullOrWhiteSpace(path);
            int touched = 0;
            for (int i = 0; i < _pending.Count; i++) {
                PendingDefault item = _pending[i];
                if (item.Decision != DefaultDecision.Undecided) continue;
                if (!all && !string.Equals(item.Change.Path, path!.Trim(), StringComparison.OrdinalIgnoreCase))
                    continue;

                _pending[i] = item with {
                    Decision = apply ? DefaultDecision.Apply : DefaultDecision.Keep
                };
                touched++;
            }

            if (touched == 0)
                return ConfigResult.Fail(all
                    ? Msg.T("defaults-none")
                    : Msg.T("defaults-unknown", path!.Trim()));

            int left = _pending.Count(p => p.Decision == DefaultDecision.Undecided);
            if (left > 0) return ConfigResult.Ok(Msg.T("defaults-decided-partial", touched, left));

            return Commit(who);
        }
    }

    // ------------------------------------------------------------------------------------------

    private List<PendingDefault> Compute(Dictionary<string, DefaultDecision> staged) {
        var result = new List<PendingDefault>();
        // A config that failed to load is built-in defaults only: the file is not ours to judge until it is fixed.
        if (_config.UsingFallbackDefaults) return result;

        ServerConfig config = _config.Current;
        JObject root = JObject.FromObject(config);
        foreach (DefaultChange change in DefaultChanges.All) {
            if (change.Version <= config.DefaultsVersion) continue;

            JToken? current = root.SelectToken(change.Path);
            if (current == null) {
                _log.Error($"Defaults table: unknown setting '{change.Path}', entry ignored.");
                continue;
            }

            JToken newDefault = JToken.FromObject(change.NewDefault);
            if (JToken.DeepEquals(current, newDefault)) continue;

            bool customized = !JToken.DeepEquals(current, JToken.FromObject(change.OldDefault));
            result.Add(new PendingDefault(change, Display(current), Display(newDefault), customized,
                staged.TryGetValue(change.Path, out DefaultDecision d) ? d : DefaultDecision.Undecided));
        }

        return result;
    }

    private static string Display(JToken token) =>
        token.Type == JTokenType.String ? token.Value<string>() ?? "" : token.ToString(Formatting.None);

    /// <summary>Writes the chosen new defaults and the new revision to the file and applies it. Caller holds the lock.</summary>
    private ConfigResult Commit(string who) {
        var applied = new List<string>();
        var kept = new List<string>();

        try {
            JObject root = JObject.FromObject(_config.Current);
            foreach (PendingDefault item in _pending) {
                if (item.Decision == DefaultDecision.Apply) {
                    JToken? token = root.SelectToken(item.Change.Path);
                    if (token == null) continue;

                    token.Replace(JToken.FromObject(item.Change.NewDefault));
                    applied.Add(item.Change.Path);
                } else kept.Add(item.Change.Path);
            }

            root["DefaultsVersion"] = DefaultChanges.Current;
            ServerConfig? edited = root.ToObject<ServerConfig>();
            if (edited == null) return ConfigResult.Fail(Msg.T("defaults-failed", "empty config"));

            ConfigResult saved = _config.Save(edited);
            if (!saved.Success) return Failed(saved);

            ConfigResult reloaded = _config.Reload();
            if (!reloaded.Success) return Failed(reloaded);
        } catch (JsonException ex) {
            return ConfigResult.Fail(Msg.T("defaults-failed", ex.Message));
        }

        _pending = Compute(new Dictionary<string, DefaultDecision>());
        if (applied.Count + kept.Count > 0)
            _log.Info(
                $"New defaults answered by {who}: applied [{string.Join(", ", applied)}], kept [{string.Join(", ", kept)}]. Defaults revision is now {DefaultChanges.Current}.");
        else _log.Info($"Defaults revision recorded: {DefaultChanges.Current}.");

        return ConfigResult.Ok(Msg.T("defaults-committed", applied.Count, kept.Count, _config.Revision));
    }

    private static ConfigResult Failed(ConfigResult inner) =>
        ConfigResult.Fail(Msg.T("defaults-failed", inner.Message), inner.Errors);
}
