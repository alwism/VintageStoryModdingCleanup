using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ModdingCleanup.Config;

/// <summary>Range / consistency checks. Returns human-readable error lines; empty list = valid.</summary>
public static class ConfigValidator {
    private static readonly Regex ColorRegex = new("^#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?$", RegexOptions.Compiled);

    private static readonly Regex ModIdRegex = new("^[a-z0-9_\\-]+$", RegexOptions.Compiled);
    private static readonly Regex CodeRegex = new("^[a-z0-9_\\-]+:[a-z0-9_\\-/.]+$", RegexOptions.Compiled);

    // ------------------------------------------------------------------ server

    public static List<string> Validate(ServerConfig? c) {
        var e = new List<string>();
        if (c == null) {
            e.Add("Config is empty.");
            return e;
        }

        if (c.ConfigVersion < 1 || c.ConfigVersion > ServerConfig.CurrentVersion)
            e.Add($"ConfigVersion: {c.ConfigVersion} is not supported (expected 1..{ServerConfig.CurrentVersion}).");
        if (c.DefaultsVersion < 0) e.Add("DefaultsVersion: must not be negative.");

        if (c.Scanner == null) e.Add("Scanner: section is missing or null.");
        else {
            ScannerSettings s = c.Scanner;
            Dbl(e, "Scanner.TimeBudgetMsPerTick", s.TimeBudgetMsPerTick, 0.1, 20);
            Int(e, "Scanner.ChunksPerBatch", s.ChunksPerBatch, 1, 512);
            Int(e, "Scanner.CooldownBetweenBatchesMs", s.CooldownBetweenBatchesMs, 0, 60000);
            Backoff(e, "Scanner.Backoff", s.Backoff);
            Adaptive(e, "Scanner.Adaptive", s.Adaptive);
            Int(e, "Scanner.StatusLogIntervalMinutes", s.StatusLogIntervalMinutes, 1, 1440);
            Int(e, "Scanner.PeekTimeoutSeconds", s.PeekTimeoutSeconds, 5, 3600);
            Int(e, "Scanner.ScanAreaMaxRadiusBlocks", s.ScanAreaMaxRadiusBlocks, 1, 2048);
            Int(e, "Scanner.ScanAreaRadiusBlocks", s.ScanAreaRadiusBlocks, 1, 2048);
            if (s.ScanAreaRadiusBlocks > s.ScanAreaMaxRadiusBlocks)
                e.Add("Scanner.ScanAreaRadiusBlocks: must not exceed Scanner.ScanAreaMaxRadiusBlocks.");
        }

        if (c.Cache == null) e.Add("Cache: section is missing or null.");
        else {
            Int(e, "Cache.FlushIntervalMs", c.Cache.FlushIntervalMs, 100, 60000);
            Int(e, "Cache.MaxBatchSize", c.Cache.MaxBatchSize, 1, 10000);
            Int(e, "Cache.IncrementalDelayMs", c.Cache.IncrementalDelayMs, 0, 60000);
        }

        if (c.History == null) e.Add("History: section is missing or null.");
        else {
            Int(e, "History.RetentionDays", c.History.RetentionDays, 0, 36500);
            Int(e, "History.RetentionMaxRows", c.History.RetentionMaxRows, 0, 100_000_000);
            Int(e, "History.PurgeIntervalMinutes", c.History.PurgeIntervalMinutes, 1, 10080);
        }

        if (c.Autofire == null) e.Add("Autofire: section is missing or null.");
        else {
            AutofireSettings a = c.Autofire;
            Int(e, "Autofire.BatchSize", a.BatchSize, 1, 10000);
            Int(e, "Autofire.CooldownBetweenBatchesMs", a.CooldownBetweenBatchesMs, 0, 60000);
            Dbl(e, "Autofire.TimeBudgetMsPerTick", a.TimeBudgetMsPerTick, 0.1, 20);
            Backoff(e, "Autofire.Backoff", a.Backoff);
            Int(e, "Autofire.ColumnLoadTimeoutSeconds", a.ColumnLoadTimeoutSeconds, 5, 3600);
            Int(e, "Autofire.BackupTimeoutSeconds", a.BackupTimeoutSeconds, 10, 86400);
        }

        if (c.SearchAndDestroy == null) e.Add("SearchAndDestroy: section is missing or null.");
        else {
            SearchAndDestroySettings d = c.SearchAndDestroy;
            Int(e, "SearchAndDestroy.EspMaxEntriesPerClient", d.EspMaxEntriesPerClient, 1, 50000);
            Int(e, "SearchAndDestroy.EspMaxEntriesPerPacket", d.EspMaxEntriesPerPacket, 1, 2000);
            Int(e, "SearchAndDestroy.EspMinIntervalMs", d.EspMinIntervalMs, 100, 60000);
            Int(e, "SearchAndDestroy.CachePageSizeMax", d.CachePageSizeMax, 1, 2000);
            Int(e, "SearchAndDestroy.RemoteOpenMinIntervalMs", d.RemoteOpenMinIntervalMs, 0, 60000);
            Int(e, "SearchAndDestroy.ContainerEditMinIntervalMs", d.ContainerEditMinIntervalMs, 0, 60000);
            Int(e, "SearchAndDestroy.ContainerMaxSlots", d.ContainerMaxSlots, 1, 4096);
        }

        if (c.Network == null) e.Add("Network: section is missing or null.");
        else Int(e, "Network.MaxRequestsPerSecondPerPlayer", c.Network.MaxRequestsPerSecondPerPlayer, 1, 100);

        if (c.Diagnostics == null) e.Add("Diagnostics: section is missing or null.");

        return e;
    }

    /// <summary>
    ///     Validation of the rules file: structural rule checks only (no registry needed). Whether a replacement block /
    ///     item really exists is checked by RuleValidator at apply time, because the registry is only known to the
    ///     running game.
    /// </summary>
    public static List<string> ValidateRules(RulesConfig? c) {
        var e = new List<string>();
        if (c == null) {
            e.Add("Rules config is empty.");
            return e;
        }

        Rules(e, c.Rules);
        return e;
    }

    /// <summary>Text-level validation of a rule list (used by '/mcl rules validate').</summary>
    public static List<string> RuleProblems(List<AutofireRule>? rules) {
        var problems = new List<string>();
        Rules(problems, rules);
        return problems;
    }

    private static void Rules(List<string> e, List<AutofireRule>? rules) {
        if (rules == null) {
            e.Add("Rules: must be a list (use [] for none).");
            return;
        }

        if (rules.Count > 2000) e.Add("Rules: more than 2000 rules.");

        var seen = new HashSet<string>();
        for (int i = 0; i < rules.Count; i++) {
            AutofireRule? rule = rules[i];
            string path = $"Rules[{i}]";
            if (rule == null) {
                e.Add($"{path}: is null.");
                continue;
            }

            string value = (rule.Value ?? "").Trim();
            if (value.Length == 0) e.Add($"{path}.Value: must not be empty.");
            else if (rule.Match == RuleMatch.ModId && !ModIdRegex.IsMatch(value))
                e.Add($"{path}.Value: \"{value}\" is not a mod id (lower case letters, digits, '_' and '-').");
            else if (rule.Match == RuleMatch.ExactCode && !CodeRegex.IsMatch(value))
                e.Add($"{path}.Value: \"{value}\" is not a code like domain:path (lower case).");

            string replacement = (rule.ReplaceWith ?? "").Trim();
            if (rule.Action == RuleAction.Replace) {
                if (replacement.Length == 0) e.Add($"{path}.ReplaceWith: required for action Replace.");
                else if (!CodeRegex.IsMatch(replacement))
                    e.Add($"{path}.ReplaceWith: \"{replacement}\" is not a code like domain:path (lower case).");
            } else if (replacement.Length > 0) {
                e.Add($"{path}.ReplaceWith: must be empty unless the action is Replace.");
            }

            if (rule.Enabled && !seen.Add($"{rule.Target}|{rule.Match}|{value.ToLowerInvariant()}"))
                e.Add($"{path}: duplicate enabled rule for {rule.Target} {rule.Match} \"{value}\".");
        }
    }

    private static void Adaptive(List<string> e, string path, AdaptiveSettings? a) {
        if (a == null) {
            e.Add($"{path}: section is missing or null.");
            return;
        }
        Int(e, path + ".MinInFlight", a.MinInFlight, 1, 256);
        Int(e, path + ".MaxInFlight", a.MaxInFlight, 1, 512);
        if (a.MaxInFlight < a.MinInFlight) e.Add($"{path}.MaxInFlight: must not be smaller than MinInFlight.");
        Dbl(e, path + ".TargetTickOverheadMs", a.TargetTickOverheadMs, 0.5, 200);
        Int(e, path + ".MaxPeekLatencyMs", a.MaxPeekLatencyMs, 500, 600000);
        Int(e, path + ".StepUp", a.StepUp, 1, 64);
        Int(e, path + ".IntervalMs", a.IntervalMs, 500, 60000);
    }

    private static void Backoff(List<string> e, string path, BackoffSettings? b) {
        if (b == null) {
            e.Add($"{path}: section is missing or null.");
            return;
        }
        Dbl(e, path + ".TickTimeThresholdMs", b.TickTimeThresholdMs, 5, 1000);
        Dbl(e, path + ".CooldownMultiplier", b.CooldownMultiplier, 1, 100);
        Int(e, path + ".MaxCooldownMs", b.MaxCooldownMs, 0, 600000);
    }

    // ------------------------------------------------------------------ client

    public static List<string> Validate(ClientConfig? c) {
        var e = new List<string>();
        if (c == null) {
            e.Add("Config is empty.");
            return e;
        }

        if (c.ConfigVersion < 1 || c.ConfigVersion > ClientConfig.CurrentVersion)
            e.Add($"ConfigVersion: {c.ConfigVersion} is not supported (expected 1..{ClientConfig.CurrentVersion}).");

        if (c.Colors == null) e.Add("Colors: section is missing or null.");
        else {
            Color(e, "Colors.ContainerWithMissingItems", c.Colors.ContainerWithMissingItems);
            Color(e, "Colors.MissingBlock", c.Colors.MissingBlock);
            Color(e, "Colors.BrokenSlot", c.Colors.BrokenSlot);
            Color(e, "Colors.PlannedByAutofire", c.Colors.PlannedByAutofire);
            Color(e, "Colors.HistoryMark", c.Colors.HistoryMark);
        }

        if (c.Esp == null) e.Add("Esp: section is missing or null.");
        else {
            Int(e, "Esp.MaxHighlights", c.Esp.MaxHighlights, 1, 20000);
            Int(e, "Esp.MaxDistanceBlocks", c.Esp.MaxDistanceBlocks, 0, 100000);
            Int(e, "Esp.RefreshSeconds", c.Esp.RefreshSeconds, 1, 600);
            Int(e, "Esp.FullBoxDistance", c.Esp.FullBoxDistance, 0, 512);
            if (c.Esp.FarStyle is not ("Dot" or "Line" or "Cross" or "Box"))
                e.Add("Esp.FarStyle: must be \"Dot\", \"Line\", \"Cross\" or \"Box\".");
            if (c.Esp.Mode != "Lines" && c.Esp.Mode != "Highlight")
                e.Add("Esp.Mode: must be \"Lines\" or \"Highlight\".");
            if (c.Esp.CodeFilter == null) e.Add("Esp.CodeFilter: must not be null (use \"\").");
            if (c.Esp.ModIdFilter == null) e.Add("Esp.ModIdFilter: must be a list (use [] for none).");
        }

        if (c.Ui == null) e.Add("Ui: section is missing or null.");
        else Dbl(e, "Ui.Scale", c.Ui.Scale, 0.5, 1.5);

        return e;
    }

    // ------------------------------------------------------------------ helpers

    private static void Int(List<string> e, string path, int value, int min, int max) {
        if (value < min || value > max) e.Add($"{path}: {value} is out of range ({min}..{max}).");
    }

    private static void Dbl(List<string> e, string path, double value, double min, double max) {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max)
            e.Add($"{path}: {value} is out of range ({min}..{max}).");
    }

    private static void Color(List<string> e, string path, string? value) {
        if (value == null || !ColorRegex.IsMatch(value))
            e.Add($"{path}: \"{value}\" is not a color like #RRGGBB or #RRGGBBAA.");
    }
}
