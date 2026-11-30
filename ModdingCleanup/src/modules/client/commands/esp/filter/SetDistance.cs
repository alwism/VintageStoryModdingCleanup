using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp.filter;

public static class SetDistance {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        int blocks = (int) args[0];
        return EspSetting.Change(ctx, s => s.MaxDistanceBlocks = blocks);
    }
}
