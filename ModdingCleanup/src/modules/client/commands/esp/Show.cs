using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp;

public static class Show {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        EspSettings s = ctx.Config.Current.Esp;
        return TextCommandResult.Success(Msg.T("esp-show", ctx.Esp.Enabled ? "on" : "off", s.Mode, s.ShowBlocks,
            s.ShowItems,
            s.MaxDistanceBlocks, s.MaxHighlights, s.CodeFilter, string.Join(",", s.ModIdFilter), ctx.Esp.TotalReceived,
            ctx.Esp.Visible.Count));
    }
}
