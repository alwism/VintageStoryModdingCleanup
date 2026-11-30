using System;
using System.Text;
using System.Text.Json;
using ModdingCleanup.Common.Commands;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.config;

public static class Show {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ConfigFileManager<ClientConfig> config) {
        string format = args.Parsers.Count > 0 ? (string) args[0] : "normal";

        if (format.Equals("json", StringComparison.OrdinalIgnoreCase)) {
            string json = JsonSerializer.Serialize(config.Current, new JsonSerializerOptions {
                WriteIndented = true
            });
            return TextCommandResult.Success(json);
        }

        ClientConfig c = config.Current;
        var sb = new StringBuilder();
        sb.AppendLine(Msg.T("config-show-header", config.Revision, Helpers.YesNo(config.UsingFallbackDefaults)));
        sb.AppendLine(Msg.T("config-show-file", config.FilePath));
        sb.AppendLine(
            $"Colors: container={c.Colors.ContainerWithMissingItems}, block={c.Colors.MissingBlock}, brokenSlot={c.Colors.BrokenSlot}");
        sb.Append(
            $"ESP: enabled={Helpers.YesNo(c.Esp.Enabled)}, maxHighlights={c.Esp.MaxHighlights}, maxDistance={c.Esp.MaxDistanceBlocks}");
        return TextCommandResult.Success(sb.ToString());
    }
}
