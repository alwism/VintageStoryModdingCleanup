using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp;

public static class Toggle {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        ctx.Esp.Toggle();
        return TextCommandResult.Success();
    }
}
