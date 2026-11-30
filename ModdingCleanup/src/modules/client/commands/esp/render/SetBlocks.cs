using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp.render;

public static class SetBlocks {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        bool on = (bool) args[0];
        return EspSetting.Change(ctx, s => s.ShowBlocks = on);
    }
}
