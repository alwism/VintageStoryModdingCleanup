using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp.filter;

public static class SetMax {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        int max = (int) args[0];
        return EspSetting.Change(ctx, s => s.MaxHighlights = max);
    }
}
