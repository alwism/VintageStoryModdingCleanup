using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.server.db.models;
using ModdingCleanup.modules.server.db.repositories;
using ModdingCleanup.modules.server.rules;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.controllers;

/// <summary>Owns the active rule set (rebuilt on every config apply) and computes dry runs.</summary>
public sealed class RuleController {
    private readonly CacheController _cache;
    private readonly ConfigFileManager<ServerConfig> _config;
    private readonly ConfigFileManager<RulesConfig> _rulesConfig;
    private readonly ModLog _log;
    private readonly ICoreServerAPI _sapi;
    private volatile RuleSet _rules = RuleSet.Empty;

    public RuleController(ICoreServerAPI sapi, ModLog log, ConfigFileManager<ServerConfig> config,
        ConfigFileManager<RulesConfig> rulesConfig, CacheController cache) {
        _sapi = sapi;
        _log = log;
        _config = config;
        _rulesConfig = rulesConfig;
        _cache = cache;
    }

    public RuleSet Rules => _rules;

    /// <summary>Rules that were left out by the last <see cref="Rebuild" /> (unknown replacement codes and the like).</summary>
    public IReadOnlyList<string> LastProblems {
        get;
        private set;
    } = new List<string>();

    /// <summary>Last average batch duration measured by autofire (ms). 0 = nothing measured yet.</summary>
    public double MeasuredBatchMs {
        get;
        set;
    }

    /// <summary>Rebuilds the active rule set. Call on startup and after every config apply. Main thread.</summary>
    public List<string> Rebuild() {
        (List<AutofireRule> usable, List<string> problems) =
            RuleValidator.CheckAgainstRegistry(_rulesConfig.Current.Rules, _sapi.World);
        _rules = new RuleSet(usable);

        LastProblems = problems;
        foreach (string problem in problems) _log.Warn(problem);
        _log.Info($"{_rules.Rules.Count} autofire rule(s) active.");
        return problems;
    }

    /// <summary>
    ///     Counts what autofire would change with the current rules. Reads the cache only; safe on a worker thread
    ///     (the rule set is immutable, the cache connection is private to the call).
    /// </summary>
    public DryRunResult DryRun() {
        RuleSet rules = _rules;
        AutofireSettings settings = _config.Current.Autofire;
        var result = new DryRunResult();

        List<BlockGroupRow> blocks = _cache.Read(MissingBlockRepository.GroupByCode);
        List<ItemGroupRow> items = _cache.Read(ContainerItemRepository.GroupByCode);
        result.ColumnsWithFindings = _cache.Read(c => ChunkStatusRepository.ListColumnsWithFindings(c).Count);

        foreach (BlockGroupRow g in blocks) {
            result.BlocksTotal += g.Count;
            Add(result, rules.Decide(RuleTarget.Block, g.Code, g.ModId), g.ModId, g.Count);
        }

        foreach (ItemGroupRow g in items) {
            result.ItemsTotal += g.Count;
            Add(result, rules.Decide(RuleTarget.Item, g.Code, g.ModId), g.ModId, g.Count);
        }

        // Estimate: one batch = BatchSize actionable entries of one column, then the cooldown. A column never shares a
        // batch with another one, so there are at least as many batches as columns that contain something to do.
        long actionable = result.Actionable;
        int batchSize = Math.Max(1, settings.BatchSize);
        long batches = actionable == 0
            ? 0
            : Math.Max(Math.Min(result.ColumnsWithFindings, actionable), (actionable + batchSize - 1) / batchSize);
        double batchMs = MeasuredBatchMs > 0 ? MeasuredBatchMs : 250.0;
        result.EstimatedBatches = batches;
        result.EstimateIsMeasured = MeasuredBatchMs > 0;
        result.EstimatedSeconds = batches * (settings.CooldownBetweenBatchesMs + batchMs) / 1000.0;
        return result;
    }

    private static void Add(DryRunResult r, RuleDecision? decision, string modId, long count) {
        if (decision == null) {
            r.Unmatched += count;
            return;
        }

        r.PerAction[decision.Action.ToString()] = r.PerAction.GetValueOrDefault(decision.Action.ToString()) + count;

        // Every rule that matched is listed (a Skip rule too, so it is visible that it did catch something).
        string text = decision.RuleText;
        r.PerRule[text] = r.PerRule.GetValueOrDefault(text) + count;

        if (decision.Action == RuleAction.Skip) {
            r.Skipped += count;
            return;
        }

        // Per mod: only entries that autofire would really change.
        r.PerMod[modId] = r.PerMod.GetValueOrDefault(modId) + count;
    }
}
