using System.Text;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.server.commands.config;

public static class Show {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ConfigFileManager<ServerConfig> config,
        ConfigFileManager<RulesConfig> rules) {
        if (!Helpers.CallerAllowed(args, true)) return Helpers.Denied(true);

        ServerConfig c = config.Current;
        var sb = new StringBuilder();
        sb.AppendLine(Msg.T("config-show-header", config.Revision, Helpers.YesNo(config.UsingFallbackDefaults)));
        sb.AppendLine(Msg.T("config-show-file", config.FilePath));
        sb.AppendLine(Msg.T("config-show-rules", rules.FilePath, rules.Revision, rules.Current.Rules.Count,
            Helpers.YesNo(rules.UsingFallbackDefaults)));
        sb.AppendLine(
            $"Scanner: enabled={Helpers.YesNo(c.Scanner.Enabled)}, budget={c.Scanner.TimeBudgetMsPerTick} ms/tick, chunksPerBatch={c.Scanner.ChunksPerBatch} (adaptive={Helpers.YesNo(c.Scanner.Adaptive.Enabled)}, {c.Scanner.Adaptive.MinInFlight}-{c.Scanner.Adaptive.MaxInFlight}, target tick overhead {c.Scanner.Adaptive.TargetTickOverheadMs} ms), cooldown={c.Scanner.CooldownBetweenBatchesMs} ms, statusLogInterval={c.Scanner.StatusLogIntervalMinutes} min");
        sb.AppendLine($"Scan area: radius={c.Scanner.ScanAreaRadiusBlocks}, max={c.Scanner.ScanAreaMaxRadiusBlocks}");
        sb.AppendLine(
            $"Autofire: enabled={Helpers.YesNo(c.Autofire.Enabled)}, batchSize={c.Autofire.BatchSize}, cooldown={c.Autofire.CooldownBetweenBatchesMs} ms");
        sb.AppendLine(
            $"History: retentionDays={c.History.RetentionDays}, retentionMaxRows={c.History.RetentionMaxRows}");
        sb.Append($"Network: maxRequestsPerSecondPerPlayer={c.Network.MaxRequestsPerSecondPerPlayer}");
        return TextCommandResult.Success(sb.ToString());
    }
}
