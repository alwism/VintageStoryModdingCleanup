using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp.filter;

public static class SetCode {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        string text = (string) args[0];
        if (text == "clear") text = "";
        return EspSetting.Change(ctx, s => s.CodeFilter = text);
    }
}
